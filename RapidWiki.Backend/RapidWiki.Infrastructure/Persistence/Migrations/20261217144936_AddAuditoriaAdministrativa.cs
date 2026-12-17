using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditoriaAdministrativa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "VersaoAdministrativa",
                table: "GmudCatalogOptions",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "VersaoAdministrativa",
                table: "Departamentos",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "VersaoAdministrativa",
                table: "CategoriasAvisos",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.CreateTable(
                name: "AuditoriaAdministrativa",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    OperacaoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    AtorId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    DataUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Operacao = table.Column<string>(type: "varchar(12)", maxLength: 12, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Recurso = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RecursoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Antes = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Depois = table.Column<string>(type: "json", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditoriaAdministrativa", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaAdministrativa_OperacaoId",
                table: "AuditoriaAdministrativa",
                column: "OperacaoId");

            migrationBuilder.CreateIndex(
                name: "IX_AuditoriaAdministrativa_Recurso_RecursoId_DataUtc",
                table: "AuditoriaAdministrativa",
                columns: new[] { "Recurso", "RecursoId", "DataUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AuditoriaAdministrativa");

            migrationBuilder.DropColumn(
                name: "VersaoAdministrativa",
                table: "GmudCatalogOptions");

            migrationBuilder.DropColumn(
                name: "VersaoAdministrativa",
                table: "Departamentos");

            migrationBuilder.DropColumn(
                name: "VersaoAdministrativa",
                table: "CategoriasAvisos");
        }
    }
}
