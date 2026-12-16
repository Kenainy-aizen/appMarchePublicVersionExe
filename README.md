# SIGMP Offline

Application **Desktop 100 % locale et hors-ligne** destinée à la **PRMP**
(Personne Responsable des Marchés Publics) pour le suivi des marchés publics.

- **Langage** : C# (.NET 9)
- **GUI** : [Avalonia UI](https://avaloniaui.net/) 12 (MVVM)
- **Base de données** : SQLite local (EF Core + `Microsoft.Data.Sqlite`)
- **Architecture** : N-Tiers / MVVM

## Prérequis

- .NET SDK **9.0** (ou 10.0, compatible pour cibler `net9.0`)
- Linux, macOS ou Windows

```bash
dotnet --version   # ≥ 9.0
```

## Solution

```
SIGMPOffline.slnx
├── src/
│   ├── SIGMPOffline.Domain/       # Entités, enums (aucune dépendance)
│   ├── SIGMPOffline.Data/         # EF Core : AppDbContext, configs, repositories, migrations
│   ├── SIGMPOffline.Services/     # Logique métier (modules PPM, Entreprises, DAO, Marché, Suivi, Dashboard, Backup)
│   └── SIGMPOffline.Desktop/      # Avalonia : Views + ViewModels + DI
├── installer/                     # Script NSIS, icône et notice de distribution
├── scripts/                       # Publication Windows (exe, zip, installateur)
└── tests/
    ├── SIGMPOffline.Domain.Tests/
    ├── SIGMPOffline.Data.Tests/
    ├── SIGMPOffline.Services.Tests/
    └── SIGMPOffline.Desktop.Tests/
```

Sens des dépendances : `Desktop → Services → Data → Domain`.

## Démarrage

```bash
dotnet restore
dotnet build
dotnet run --project src/SIGMPOffline.Desktop
```

Au premier lancement, l'application applique automatiquement les migrations puis
insère un **jeu de données de démonstration** (idempotent : rien n'est inséré si
la base contient déjà des données).

### Interface

Fenêtre unique avec **menu latéral**, une page par module :

1. **Tableau de bord** — KPI, filtres, alertes cliquables et synthèse visuelle des marchés. Il affiche aussi la consommation budgétaire (histogramme vertical par trimestre ou barres par service bénéficiaire, prévisionnel du PPM contre engagé), un anneau de ventilation par nature de marché, un anneau de répartition par statut, des colonnes d'échéances, les alertes de plafonnement des avenants (jauges verte / orange / rouge) (orange à 80 % du seuil, rouge au seuil ; seuils dans `SeuilsAvenants.cs`) et exporte une synthèse imprimable en PDF ou en Excel pour la CRM.
2. **Plan de Passation (PPM)** — liste des plans, ouverture du détail, lignes de passation et mise à jour de l'en-tête. Le détail d'un plan s'exporte en PDF (A4 paysage, au format du document officiel : en-tête, lignes avec bénéficiaires, zone de signature de la PRMP).
3. **Entreprises** — référentiel unique partagé par les provinces : recherche par raison sociale, STAT, NIF, email ou téléphone ; création, modification et suppression contrôlée par les usages.
4. **DAO & Attribution** — liste des dossiers avec compteurs, ouverture du détail, candidats et acheteurs DAO numérotés. Les entreprises sont choisies dans le référentiel et peuvent y être créées sans quitter la saisie ; les coordonnées (téléphone, email) sont affichées en lecture seule.
5. **Marchés** — liste des marchés avec compteurs, ouverture du détail et éléments du bordereau. Les unités se choisissent dans une liste, le bordereau s'exporte en Excel et les lignes peuvent être importées depuis un classeur XLSX (premier onglet : Libellé, Prix unitaire, Quantité, Unité) avec aperçu et validation. Modèle : [Bordereau-Marche-Exemple.xlsx](docs/exemples/Bordereau-Marche-Exemple.xlsx).
6. **Suivi d'exécution** — liste des marchés suivis, ouverture du détail, OS, TEF, avenants, réceptions et clôture. Un administrateur peut rouvrir un marché clôturé (déclôture) avec un motif obligatoire : la clôture est annulée, le statut est recalculé à partir des dates de suivi conservées et l'opération est tracée dans l'historique.
7. **Sauvegarde (administrateur PRMP)** — export/restauration du fichier SQLite (clé USB).

### Mode lecture seule

Les droits du compte déterminent le mode de départ pour la province choisie.
Un compte autorisé en consultation seule ne peut pas déverrouiller les écritures ;
un compte autorisé à modifier peut aussi activer le mode lecture seule manuellement.
La navigation, la recherche, les filtres et le thème restent disponibles en
consultation, mais **création, modification et suppression sont désactivées**.
Voir [docs/mode-lecture-seule.md](docs/mode-lecture-seule.md).

### Comptes et permissions

La connexion demande un **nom d'utilisateur**, un **mot de passe** et une
**province**. Au premier lancement, le nom du responsable PRMP devient
l'identifiant du compte administrateur. L'administrateur peut créer, modifier
ou supprimer les autres comptes et leur attribuer une ou plusieurs provinces,
avec un droit **consultation seule** ou **modification** pour chacune.

Lors de la mise à niveau d'une base existante, le compte administrateur reprend
le nom PRMP configuré et le mot de passe de la première province créée. Les anciens
accès par province sont conservés comme comptes `Province-<id>` avec modification
autorisée sur leur province ; les anciens accès visiteurs sont convertis en comptes
`Visiteur-<id>` en consultation seule. L'administrateur peut renommer ou réattribuer
ces comptes dans **Comptes & permissions**.

L'onglet **Historique** de **Comptes & permissions** (réservé à l'administrateur)
consigne les connexions réussies ou échouées, les changements de province et
déconnexions, ainsi que **toutes les créations, modifications et suppressions**
métier. Chaque ligne indique la date, **l'utilisateur qui a agi**, la province,
l'action, le type d'entité et la référence concernée. Les mots de passe et leurs
hachages ne sont jamais journalisés.

### Nom de la PRMP

Le nom du responsable PRMP, saisi au premier lancement, est affiché dans
l'en-tête. Le bouton crayon voisin permet de le modifier à tout moment ; la
nouvelle valeur est enregistrée dans la configuration globale de l'application
(et non dans une province). La modification est désactivée en mode lecture seule.
Cette valeur sert également d'identifiant au compte administrateur PRMP.

### Emplacement de la base

Le fichier SQLite est stocké côté utilisateur :

- Linux : `~/.local/share/SIGMPOffline/sigmp.db`
- Windows : `%LOCALAPPDATA%\SIGMPOffline\sigmp.db`

La variable d'environnement `SIGMP_CONNECTION` permet de forcer une autre chaîne
de connexion (utile pour les tests).

## Conventions d'IHM

- **Formulaires modaux** : les créations / modifications s'effectuent dans une
  fenêtre modale. Un `DialogViewModelBase` (dans
  `ViewModels/Dialogs`) expose `ValiderCommand` / `AnnulerCommand` et un
  évènement de fermeture que le `DialogService` (dans `Services/`) traduit en
  `Window.ShowDialog(owner)`.
- **Ajouter un dialogue** : créer la `Window` (dans `Views/Dialogs`), son
  ViewModel, puis l'enregistrer dans `DialogService`.
- **Dialogues réutilisables** : `DateDialogViewModel` (saisie d'une date : OS,
  réceptions, clôture), `TefDialogViewModel` et `AvenantDialogViewModel` couvrent
  le module Suivi d'Exécution.
- **Sélecteurs de fichiers** : `IFilePickerService` (implémentation basée sur le
  `StorageProvider` d'Avalonia) fournit les boîtes de dialogue natives de choix de
  dossier (clé USB) et de fichier (restauration).
- **Bindings compilés** : le projet Desktop active
  `AvaloniaUseCompiledBindingsByDefault`. Chaque vue porte un `x:DataType`, ce
  qui fait échouer la **compilation** en cas de chemin de liaison invalide.
- **Libellés d'énumérations** : centralisés dans `OptionsEnums` / `Libelles`
  (utilisés par les listes déroulantes et le convertisseur `EnumLibelle`).

## Tests

```bash
dotnet test
```

## Publication Windows

Un script unique produit les trois artefacts de distribution :

```bash
./scripts/build-windows.sh
```

| Fichier | Usage |
| --- | --- |
| `publish/win-x64/` | Version portable (dossier décompressé) |
| `publish/SIGMPOffline-<version>-win-x64.zip` | Archive portable |
| `publish/SIGMPOffline-<version>-Setup-win-x64.exe` | Installateur Windows |

L'installateur (NSIS, voir `installer/SIGMPOffline.nsi`) :

- installe l'application dans `Program Files\SIGMP Offline` pour tous les
  utilisateurs ;
- crée un raccourci **sur le Bureau** et un raccourci dans le **menu Démarrer**
  (l'application apparaît donc dans la liste des applications et dans la
  recherche Windows) ;
- ajoute une entrée dans **Applications et fonctionnalités**, avec
  désinstallation et mise à jour par réinstallation ;
- conserve les données de `%LOCALAPPDATA%\SIGMPOffline` lors d'une mise à jour
  ou d'une désinstallation.

L'icône de l'application et des raccourcis est `Assets/sigmp.ico`, également
embarquée dans l'exécutable via `ApplicationIcon`.

Prérequis de publication : SDK .NET 9 et NSIS 3 (`makensis`). Si NSIS est
installé dans un chemin non standard, exporter `NSISDIR` (dossier `share/nsis`)
et éventuellement `MAKENSIS`.

## Migrations EF Core

L'outil `dotnet-ef` est déclaré comme outil **local** (voir `dotnet-tools.json` à
la racine). Le projet *startup* est `SIGMPOffline.Data`, qui expose une
`IDesignTimeDbContextFactory`.

```bash
dotnet tool restore
dotnet ef migrations add <Nom> --project src/SIGMPOffline.Data --startup-project src/SIGMPOffline.Data
dotnet ef database update --project src/SIGMPOffline.Data --startup-project src/SIGMPOffline.Data
```

## Modules fonctionnels

1. **PPM** — liste des plans par exercice, ouverture du détail, CRUD des lignes
   (nature, objet, mode de passation, dates prévisionnelles, comptes, source de
   financement, responsable, services bénéficiaires), total du plan et mise à jour
   volontaire de l'en-tête. La date de mise à jour est saisissable et incrémente
   automatiquement le numéro de mise à jour ; la suppression est refusée si un
   dossier DAO utilise la ligne ou le plan.
   *CRUD complet (fenêtres modales).*
2. **Entreprises** — référentiel unique commun aux candidats, acheteurs DAO et
   titulaires de marchés, partagé entre les provinces. Recherche par raison sociale,
   STAT, NIF, email ou téléphone ; création / modification avec validation du STAT,
   du NIF, de l'email et des téléphones malgaches ; suppression refusée tant que
   l'entreprise est utilisée (candidature, achat ou marché). Les coordonnées sont
   reprises automatiquement dans les formulaires et listes du module DAO.
3. **DAO & Attribution** — dossiers rattachés aux lignes PPM, candidats et acheteurs.
   *Liste avec compteurs et écran de détail ; candidats et acheteurs numérotés ;
   sélection de l'entreprise dans le référentiel (avec création à la volée) ;
   un candidat est obligatoirement choisi parmi les acheteurs du dossier ;
   CRUD complet (dossiers, candidats, acheteurs) + désignation du retenu.*
4. **Marché & Bordereau** — formalisation du contrat et éléments du marché.
   *Liste avec compteurs (marchés, montant HT total, éléments) et écran de détail ;
   titulaire choisi parmi les acheteurs du dossier ; CRUD complet (marché + éléments
   du bordereau) + recalcul du montant HT.*
5. **Suivi d'Exécution** *(cœur)* — liste avec compteurs des marchés en retard et clôturés,
   puis détail du suivi : TEF, Ordre de Service, avenants, réceptions et clôture.
   *Saisies en fenêtres modales ; CRUD complet des avenants ; statut calculé.
   Déclôture réservée à l'administrateur, avec motif obligatoire et trace dans l'historique.*
6. **Tableau de bord** — KPI d'exécution, filtres par exercice,
   statut et période, alertes cliquables vers le suivi, répartition par statut
   et échéances des trois prochains mois.
7. **Utilitaire** — sauvegarde / restauration en un clic du fichier SQLite (clé USB).
   *Sélecteurs natifs (dossier/fichier) et confirmation avant restauration.*

## Documentation

- [Recherche et filtres de l'interface](docs/recherche-filtres.md)
- [Suivi métier d'un marché](docs/suivi-execution.md)
- [Tableau de bord métier](docs/tableau-de-bord.md)
- [Mode lecture seule](docs/mode-lecture-seule.md)

- [`docs/modele-donnees.md`](docs/modele-donnees.md) — schéma SQLite (tables,
  relations, index), énumérations, conventions de stockage et règles métier PPM.

## Licence

Interne — PRMP. Voir le fichier `LICENSE` le cas échéant.
