using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIGMPOffline.Data.Migrations
{
    /// <summary>
    /// Introduit le référentiel unique <c>Entreprise</c> et remplace les champs
    /// société libres de <c>Candidat</c>, <c>AcheteurDAO</c> et <c>Marche</c>
    /// par des clés étrangères. Les données existantes sont reprises sans perte :
    /// les entreprises sont fusionnées sur <c>UPPER(TRIM(NumStat))</c>, puis les
    /// nouvelles clés étrangères sont renseignées avant la suppression des colonnes.
    /// </summary>
    public partial class RefactorEntrepriseReferentiel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 1. Référentiel des entreprises.
            migrationBuilder.CreateTable(
                name: "Entreprise",
                columns: table => new
                {
                    IdEntreprise = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    NumStat = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    NumNIF = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                    RaisonSociale = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                    Adresse = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                    Telephone = table.Column<string>(type: "TEXT", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Entreprise", x => x.IdEntreprise);
                });

            // 2. Reprise des entreprises existantes.
            //    - fusion sur UPPER(TRIM(NumStat)) ;
            //    - priorité au libellé / NIF / adresse de l'acheteur DAO ;
            //    - sinon, candidat le plus récent (IdCandidat le plus élevé).
            migrationBuilder.Sql(
                """
                INSERT INTO "Entreprise" ("NumStat", "NumNIF", "RaisonSociale", "Adresse")
                SELECT g."NumStat",
                       COALESCE(
                           (SELECT NULLIF(TRIM(a."NumNIF"), '')
                            FROM "AcheteurDAO" AS a
                            WHERE UPPER(TRIM(COALESCE(a."NumStat", ''))) = g."NumStat"
                              AND NULLIF(TRIM(a."NumNIF"), '') IS NOT NULL
                            ORDER BY a."IdAcheteur" DESC
                            LIMIT 1),
                           (SELECT NULLIF(TRIM(c."NumNIF"), '')
                            FROM "Candidat" AS c
                            WHERE UPPER(TRIM(COALESCE(c."NumStat", ''))) = g."NumStat"
                              AND NULLIF(TRIM(c."NumNIF"), '') IS NOT NULL
                            ORDER BY c."IdCandidat" DESC
                            LIMIT 1),
                           ''),
                       COALESCE(
                           (SELECT NULLIF(TRIM(a."RaisonSociale"), '')
                            FROM "AcheteurDAO" AS a
                            WHERE UPPER(TRIM(COALESCE(a."NumStat", ''))) = g."NumStat"
                              AND NULLIF(TRIM(a."RaisonSociale"), '') IS NOT NULL
                            ORDER BY a."IdAcheteur" DESC
                            LIMIT 1),
                           (SELECT NULLIF(TRIM(c."NomEntreprise"), '')
                            FROM "Candidat" AS c
                            WHERE UPPER(TRIM(COALESCE(c."NumStat", ''))) = g."NumStat"
                              AND NULLIF(TRIM(c."NomEntreprise"), '') IS NOT NULL
                            ORDER BY c."IdCandidat" DESC
                            LIMIT 1),
                           ''),
                       (SELECT NULLIF(TRIM(a."Adresse"), '')
                        FROM "AcheteurDAO" AS a
                        WHERE UPPER(TRIM(COALESCE(a."NumStat", ''))) = g."NumStat"
                          AND NULLIF(TRIM(a."Adresse"), '') IS NOT NULL
                        ORDER BY a."IdAcheteur" DESC
                        LIMIT 1)
                FROM (
                    SELECT DISTINCT UPPER(TRIM(COALESCE("NumStat", ''))) AS "NumStat" FROM "Candidat"
                    UNION
                    SELECT DISTINCT UPPER(TRIM(COALESCE("NumStat", ''))) AS "NumStat" FROM "AcheteurDAO"
                ) AS g;
                """);

            // 3. Candidat : nouvelle clé étrangère, reprise des données, puis
            //    suppression des anciennes colonnes société.
            migrationBuilder.AddColumn<int>(
                name: "IdEntreprise",
                table: "Candidat",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(
                """
                UPDATE "Candidat"
                SET "IdEntreprise" = (
                    SELECT e."IdEntreprise"
                    FROM "Entreprise" AS e
                    WHERE e."NumStat" = UPPER(TRIM(COALESCE("Candidat"."NumStat", '')))
                );
                """);

            migrationBuilder.DropColumn(name: "NomEntreprise", table: "Candidat");
            migrationBuilder.DropColumn(name: "NumNIF", table: "Candidat");
            migrationBuilder.DropColumn(name: "NumStat", table: "Candidat");

            // 4. Acheteur DAO : même principe. L'ancienne clé alternée NumStat
            //    disparaît avec la colonne.
            migrationBuilder.DropUniqueConstraint(
                name: "AK_AcheteurDAO_NumStat",
                table: "AcheteurDAO");

            migrationBuilder.AddColumn<int>(
                name: "IdEntreprise",
                table: "AcheteurDAO",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.Sql(
                """
                UPDATE "AcheteurDAO"
                SET "IdEntreprise" = (
                    SELECT e."IdEntreprise"
                    FROM "Entreprise" AS e
                    WHERE e."NumStat" = UPPER(TRIM(COALESCE("AcheteurDAO"."NumStat", '')))
                );
                """);

            migrationBuilder.DropColumn(name: "Adresse", table: "AcheteurDAO");
            migrationBuilder.DropColumn(name: "NumNIF", table: "AcheteurDAO");
            migrationBuilder.DropColumn(name: "NumStat", table: "AcheteurDAO");
            migrationBuilder.DropColumn(name: "RaisonSociale", table: "AcheteurDAO");

            // 5. Marché : le titulaire devient une entreprise du référentiel.
            migrationBuilder.DropForeignKey(
                name: "FK_Marche_AcheteurDAO_NumStatTitulaire",
                table: "Marche");

            migrationBuilder.DropIndex(
                name: "IX_Marche_NumStatTitulaire",
                table: "Marche");

            migrationBuilder.AddColumn<int>(
                name: "IdEntrepriseTitulaire",
                table: "Marche",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.Sql(
                """
                UPDATE "Marche"
                SET "IdEntrepriseTitulaire" = (
                    SELECT e."IdEntreprise"
                    FROM "Entreprise" AS e
                    WHERE e."NumStat" = UPPER(TRIM(COALESCE("Marche"."NumStatTitulaire", '')))
                )
                WHERE "NumStatTitulaire" IS NOT NULL
                  AND NULLIF(TRIM("NumStatTitulaire"), '') IS NOT NULL;
                """);

            migrationBuilder.DropColumn(name: "NumStatTitulaire", table: "Marche");

            // 6. Index et clés étrangères du nouveau modèle.
            migrationBuilder.CreateIndex(
                name: "IX_Candidat_IdEntreprise",
                table: "Candidat",
                column: "IdEntreprise");

            migrationBuilder.CreateIndex(
                name: "IX_Candidat_RefDossier_IdEntreprise",
                table: "Candidat",
                columns: new[] { "RefDossier", "IdEntreprise" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AcheteurDAO_IdEntreprise",
                table: "AcheteurDAO",
                column: "IdEntreprise");

            migrationBuilder.CreateIndex(
                name: "IX_AcheteurDAO_RefDossier_IdEntreprise",
                table: "AcheteurDAO",
                columns: new[] { "RefDossier", "IdEntreprise" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Marche_IdEntrepriseTitulaire",
                table: "Marche",
                column: "IdEntrepriseTitulaire");

            migrationBuilder.CreateIndex(
                name: "IX_Entreprise_NumStat",
                table: "Entreprise",
                column: "NumStat",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Entreprise_RaisonSociale",
                table: "Entreprise",
                column: "RaisonSociale");

            migrationBuilder.AddForeignKey(
                name: "FK_AcheteurDAO_Entreprise_IdEntreprise",
                table: "AcheteurDAO",
                column: "IdEntreprise",
                principalTable: "Entreprise",
                principalColumn: "IdEntreprise",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Candidat_Entreprise_IdEntreprise",
                table: "Candidat",
                column: "IdEntreprise",
                principalTable: "Entreprise",
                principalColumn: "IdEntreprise",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Marche_Entreprise_IdEntrepriseTitulaire",
                table: "Marche",
                column: "IdEntrepriseTitulaire",
                principalTable: "Entreprise",
                principalColumn: "IdEntreprise",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // SQLite ne permet pas de supprimer une colonne ni de modifier une clé
            // étrangère en place : on reconstruit explicitement les trois tables.
            // Le script s'exécute hors transaction pour pouvoir désactiver les clés
            // étrangères pendant le remplacement des tables.
            migrationBuilder.Sql(
                """
                PRAGMA foreign_keys = 0;

                BEGIN TRANSACTION;

                CREATE TABLE "Candidat_old" (
                    "IdCandidat" INTEGER NOT NULL CONSTRAINT "PK_Candidat" PRIMARY KEY AUTOINCREMENT,
                    "RefDossier" TEXT NOT NULL,
                    "NumStat" TEXT NOT NULL,
                    "NumNIF" TEXT NOT NULL,
                    "NomEntreprise" TEXT NOT NULL,
                    "MontantOffre" INTEGER NOT NULL,
                    "EstRetenu" INTEGER NOT NULL,
                    CONSTRAINT "FK_Candidat_DossierDAO_RefDossier" FOREIGN KEY ("RefDossier")
                        REFERENCES "DossierDAO" ("RefDossier") ON DELETE CASCADE
                );

                INSERT INTO "Candidat_old"
                    ("IdCandidat", "RefDossier", "NumStat", "NumNIF", "NomEntreprise", "MontantOffre", "EstRetenu")
                SELECT c."IdCandidat", c."RefDossier",
                       COALESCE(e."NumStat", ''), COALESCE(e."NumNIF", ''),
                       COALESCE(e."RaisonSociale", ''), c."MontantOffre", c."EstRetenu"
                FROM "Candidat" AS c
                LEFT JOIN "Entreprise" AS e ON e."IdEntreprise" = c."IdEntreprise";

                CREATE TABLE "AcheteurDAO_old" (
                    "IdAcheteur" INTEGER NOT NULL CONSTRAINT "PK_AcheteurDAO" PRIMARY KEY AUTOINCREMENT,
                    "RefDossier" TEXT NOT NULL,
                    "NumStat" TEXT NOT NULL,
                    "NumNIF" TEXT NOT NULL,
                    "RaisonSociale" TEXT NOT NULL,
                    "Adresse" TEXT NULL,
                    "DateAchat" TEXT NOT NULL,
                    CONSTRAINT "AK_AcheteurDAO_NumStat" UNIQUE ("NumStat"),
                    CONSTRAINT "FK_AcheteurDAO_DossierDAO_RefDossier" FOREIGN KEY ("RefDossier")
                        REFERENCES "DossierDAO" ("RefDossier") ON DELETE CASCADE
                );

                INSERT INTO "AcheteurDAO_old"
                    ("IdAcheteur", "RefDossier", "NumStat", "NumNIF", "RaisonSociale", "Adresse", "DateAchat")
                SELECT a."IdAcheteur", a."RefDossier",
                       COALESCE(e."NumStat", ''), COALESCE(e."NumNIF", ''),
                       COALESCE(e."RaisonSociale", ''), e."Adresse", a."DateAchat"
                FROM "AcheteurDAO" AS a
                LEFT JOIN "Entreprise" AS e ON e."IdEntreprise" = a."IdEntreprise";

                CREATE TABLE "Marche_old" (
                    "RefMarche" TEXT NOT NULL CONSTRAINT "PK_Marche" PRIMARY KEY,
                    "DelaiExecutionJours" INTEGER NOT NULL,
                    "IdProvince" INTEGER NULL,
                    "MontantHT" INTEGER NOT NULL,
                    "NumStatTitulaire" TEXT NULL,
                    "ObjetMarche" TEXT NOT NULL,
                    "RefDossier" TEXT NOT NULL,
                    "StatutExecution" TEXT NOT NULL,
                    CONSTRAINT "FK_Marche_AcheteurDAO_NumStatTitulaire" FOREIGN KEY ("NumStatTitulaire")
                        REFERENCES "AcheteurDAO" ("NumStat") ON DELETE SET NULL,
                    CONSTRAINT "FK_Marche_DossierDAO_RefDossier" FOREIGN KEY ("RefDossier")
                        REFERENCES "DossierDAO" ("RefDossier") ON DELETE RESTRICT,
                    CONSTRAINT "FK_Marche_Province_IdProvince" FOREIGN KEY ("IdProvince")
                        REFERENCES "Province" ("IdProvince") ON DELETE SET NULL
                );

                INSERT INTO "Marche_old"
                    ("RefMarche", "DelaiExecutionJours", "IdProvince", "MontantHT",
                     "NumStatTitulaire", "ObjetMarche", "RefDossier", "StatutExecution")
                SELECT m."RefMarche", m."DelaiExecutionJours", m."IdProvince", m."MontantHT",
                       e."NumStat", m."ObjetMarche", m."RefDossier", m."StatutExecution"
                FROM "Marche" AS m
                LEFT JOIN "Entreprise" AS e ON e."IdEntreprise" = m."IdEntrepriseTitulaire";

                DROP TABLE "Marche";
                DROP TABLE "AcheteurDAO";
                DROP TABLE "Candidat";

                ALTER TABLE "Candidat_old" RENAME TO "Candidat";
                ALTER TABLE "AcheteurDAO_old" RENAME TO "AcheteurDAO";
                ALTER TABLE "Marche_old" RENAME TO "Marche";

                DROP TABLE "Entreprise";

                CREATE INDEX "IX_Candidat_EstRetenu" ON "Candidat" ("EstRetenu");
                CREATE INDEX "IX_Candidat_RefDossier" ON "Candidat" ("RefDossier");
                CREATE INDEX "IX_AcheteurDAO_RefDossier" ON "AcheteurDAO" ("RefDossier");
                CREATE INDEX "IX_Marche_IdProvince" ON "Marche" ("IdProvince");
                CREATE INDEX "IX_Marche_NumStatTitulaire" ON "Marche" ("NumStatTitulaire");
                CREATE UNIQUE INDEX "IX_Marche_RefDossier" ON "Marche" ("RefDossier");
                CREATE INDEX "IX_Marche_StatutExecution" ON "Marche" ("StatutExecution");

                COMMIT;

                PRAGMA foreign_keys = 1;
                """,
                suppressTransaction: true);
        }
    }
}
