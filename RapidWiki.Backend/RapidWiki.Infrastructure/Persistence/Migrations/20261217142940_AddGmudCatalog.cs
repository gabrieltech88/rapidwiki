using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGmudCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ImpactoOpcaoId",
                table: "Gmuds",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "ImpactoOpcaoNome",
                table: "Gmuds",
                type: "varchar(120)",
                maxLength: 120,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "GmudCatalogOptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Tipo = table.Column<int>(type: "int", nullable: false),
                    Nome = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Ativa = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    HaveraIndisponibilidade = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ImpactaClientes = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GmudCatalogOptions", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "GmudEnvironmentSelections",
                columns: table => new
                {
                    GmudId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    AmbienteId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Nome = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GmudEnvironmentSelections", x => new { x.GmudId, x.AmbienteId });
                    table.ForeignKey(
                        name: "FK_GmudEnvironmentSelections_GmudCatalogOptions_AmbienteId",
                        column: x => x.AmbienteId,
                        principalTable: "GmudCatalogOptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GmudEnvironmentSelections_Gmuds_GmudId",
                        column: x => x.GmudId,
                        principalTable: "Gmuds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "GmudCatalogOptions",
                columns: new[] { "Id", "Ativa", "HaveraIndisponibilidade", "ImpactaClientes", "Nome", "Tipo" },
                values: new object[,]
                {
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000001"), true, false, false, "COMERCIAL - PAGAMENTOS", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000002"), true, false, false, "INFRAESTRUTURA - BACKBONE", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000003"), true, false, false, "INFRAESTRUTURA - CLIENTES", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000004"), true, false, false, "INFRAESTRUTURA - POP", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000005"), true, false, false, "NOC - ATENDIMENTO", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000006"), true, false, false, "REDE INTERNA - BASE", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000007"), true, false, false, "REDE INTERNA - POP", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000008"), true, false, false, "RESIDENCIAL - CLIENTES", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000009"), true, false, false, "SERVIDORES", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000010"), true, false, false, "SISTEMA - IXC", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000011"), true, false, false, "SISTEMA - WEBCHAT", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000012"), true, false, false, "SISTEMA - TIQUETAQUE", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000013"), true, false, false, "SISTEMA - POWERBI", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000014"), true, false, false, "SISTEMA - TRELLO", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000015"), true, false, false, "SISTEMA - WIKI", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b922-000000000016"), true, false, false, "SISTEMA - ZABBIX", 1 },
                    { new Guid("4c39b6f6-5420-4e6d-b923-000000000001"), true, false, false, "Sem impacto", 2 },
                    { new Guid("4c39b6f6-5420-4e6d-b923-000000000002"), true, true, false, "Indisponibilidade", 2 },
                    { new Guid("4c39b6f6-5420-4e6d-b923-000000000003"), true, false, true, "Impacto aos clientes", 2 },
                    { new Guid("4c39b6f6-5420-4e6d-b923-000000000004"), true, true, true, "Indisponibilidade e impacto aos clientes", 2 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Gmuds_ImpactoOpcaoId",
                table: "Gmuds",
                column: "ImpactoOpcaoId");

            migrationBuilder.CreateIndex(
                name: "IX_GmudCatalogOptions_Tipo_Nome",
                table: "GmudCatalogOptions",
                columns: new[] { "Tipo", "Nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GmudEnvironmentSelections_AmbienteId",
                table: "GmudEnvironmentSelections",
                column: "AmbienteId");

            migrationBuilder.Sql("""
                INSERT INTO GmudCatalogOptions (Id, Tipo, Nome, Ativa, HaveraIndisponibilidade, ImpactaClientes)
                SELECT UUID(), 1, labels.Nome, FALSE, FALSE, FALSE
                FROM (
                    SELECT DISTINCT env.Nome
                    FROM Gmuds g
                    JOIN JSON_TABLE(g.AmbientesAfetados, '$[*]' COLUMNS (Nome VARCHAR(120) PATH '$')) env
                ) labels
                WHERE NOT EXISTS (
                    SELECT 1 FROM GmudCatalogOptions c WHERE c.Tipo = 1 AND c.Nome = labels.Nome
                )
                """);

            migrationBuilder.Sql("""
                INSERT INTO GmudEnvironmentSelections (GmudId, AmbienteId, Nome)
                SELECT g.Id, c.Id, MIN(env.Nome)
                FROM Gmuds g
                JOIN JSON_TABLE(g.AmbientesAfetados, '$[*]' COLUMNS (Nome VARCHAR(120) PATH '$')) env
                JOIN GmudCatalogOptions c ON c.Tipo = 1 AND c.Nome = env.Nome
                GROUP BY g.Id, c.Id
                """);

            migrationBuilder.Sql("""
                UPDATE Gmuds g
                JOIN GmudCatalogOptions c ON c.Tipo = 2 AND c.HaveraIndisponibilidade = g.HaveraIndisponibilidade
                    AND c.ImpactaClientes = g.ImpactaClientes
                SET g.ImpactoOpcaoId = c.Id, g.ImpactoOpcaoNome = c.Nome
                """);

            migrationBuilder.Sql("""
                INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT r.Id, 'rapidwiki:permission', p.Permission
                FROM AspNetRoles r
                CROSS JOIN (
                    SELECT 'administracao.gerenciar-ambientes-gmud' AS Permission
                    UNION ALL SELECT 'administracao.gerenciar-impactos-gmud'
                ) p
                WHERE r.NormalizedName = 'ADMIN' AND NOT EXISTS (
                    SELECT 1 FROM AspNetRoleClaims c
                    WHERE c.RoleId = r.Id AND c.ClaimType = 'rapidwiki:permission' AND c.ClaimValue = p.Permission
                )
                """);

            migrationBuilder.AddForeignKey(
                name: "FK_Gmuds_GmudCatalogOptions_ImpactoOpcaoId",
                table: "Gmuds",
                column: "ImpactoOpcaoId",
                principalTable: "GmudCatalogOptions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE c FROM AspNetRoleClaims c
                JOIN AspNetRoles r ON r.Id = c.RoleId
                WHERE r.NormalizedName = 'ADMIN' AND c.ClaimType = 'rapidwiki:permission'
                    AND c.ClaimValue IN ('administracao.gerenciar-ambientes-gmud', 'administracao.gerenciar-impactos-gmud')
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Gmuds_GmudCatalogOptions_ImpactoOpcaoId",
                table: "Gmuds");

            migrationBuilder.DropTable(
                name: "GmudEnvironmentSelections");

            migrationBuilder.DropTable(
                name: "GmudCatalogOptions");

            migrationBuilder.DropIndex(
                name: "IX_Gmuds_ImpactoOpcaoId",
                table: "Gmuds");

            migrationBuilder.DropColumn(
                name: "ImpactoOpcaoId",
                table: "Gmuds");

            migrationBuilder.DropColumn(
                name: "ImpactoOpcaoNome",
                table: "Gmuds");
        }
    }
}
