namespace SIGMPOffline.Domain.Common;

/// <summary>
/// Décompte des utilisations d'une entreprise dans les dossiers et marchés.
/// Sert à bloquer la suppression d'une entreprise encore référencée et à
/// afficher le nombre de dossiers concernés.
/// </summary>
/// <param name="Candidats">Nombre de candidatures.</param>
/// <param name="Acheteurs">Nombre d'achats de cahier des charges.</param>
/// <param name="Marches">Nombre de marchés dont l'entreprise est titulaire.</param>
/// <param name="Dossiers">Nombre de dossiers distincts concernés.</param>
public sealed record UsagesEntreprise(int Candidats, int Acheteurs, int Marches, int Dossiers)
{
    /// <summary>Nombre total de références (tous rôles confondus).</summary>
    public int Total => Candidats + Acheteurs + Marches;

    /// <summary>Vrai si l'entreprise est utilisée au moins une fois.</summary>
    public bool EstUtilisee => Total > 0;
}
