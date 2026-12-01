using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SIGMPOffline.Data.Migrations
{
    /// <inheritdoc />
    public partial class DocumentsJoints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DocumentJoint",
                columns: table => new
                {
                    IdDocument = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    IdProvince = table.Column<int>(type: "INTEGER", nullable: true),
                    TypeEntite = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    ReferenceEntite = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    NomFichier = table.Column<string>(type: "TEXT", maxLength: 255, nullable: false),
                    TypeContenu = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    TailleOctets = table.Column<long>(type: "INTEGER", nullable: false),
                    DateAjout = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Contenu = table.Column<byte[]>(type: "BLOB", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentJoint", x => x.IdDocument);
                    table.ForeignKey(
                        name: "FK_DocumentJoint_Province_IdProvince",
                        column: x => x.IdProvince,
                        principalTable: "Province",
                        principalColumn: "IdProvince",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DocumentJoint_IdProvince_TypeEntite_ReferenceEntite",
                table: "DocumentJoint",
                columns: new[] { "IdProvince", "TypeEntite", "ReferenceEntite" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DocumentJoint");
        }
    }
}
