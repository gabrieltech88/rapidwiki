using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddProcedureApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProcedimentoAprovacao",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ProcedimentoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Versao = table.Column<long>(type: "bigint", nullable: false),
                    SolicitanteId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    SolicitadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ReprovadoPorId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Parecer = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ReprovadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PublicadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcedimentoAprovacao", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProcedimentoAprovacao_Procedimentos_ProcedimentoId",
                        column: x => x.ProcedimentoId,
                        principalTable: "Procedimentos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ProcedimentoAprovacaoDepartamento",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    DepartamentoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    GestorId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    RoleId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Selo = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Automatica = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    DecididoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ProcedimentoAprovacaoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcedimentoAprovacaoDepartamento", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ProcedimentoAprovacaoDepartamento_ProcedimentoAprovacao_Proc~",
                        column: x => x.ProcedimentoAprovacaoId,
                        principalTable: "ProcedimentoAprovacao",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ProcedimentoAprovacao_ProcedimentoId_Versao",
                table: "ProcedimentoAprovacao",
                columns: new[] { "ProcedimentoId", "Versao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProcedimentoAprovacaoDepartamento_ProcedimentoAprovacaoId",
                table: "ProcedimentoAprovacaoDepartamento",
                column: "ProcedimentoAprovacaoId");

            migrationBuilder.Sql("""
                INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT papel.Id, 'rapidwiki:permission', 'procedimentos.aprovar'
                FROM AspNetRoles AS papel
                WHERE papel.NormalizedName IN ('GESTOR', 'ADMIN')
                  AND NOT EXISTS (
                    SELECT 1 FROM AspNetRoleClaims AS concessao
                    WHERE concessao.RoleId = papel.Id AND concessao.ClaimType = 'rapidwiki:permission'
                      AND concessao.ClaimValue = 'procedimentos.aprovar');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM AspNetRoleClaims
                WHERE ClaimType = 'rapidwiki:permission' AND ClaimValue = 'procedimentos.aprovar';
                """);

            migrationBuilder.DropTable(
                name: "ProcedimentoAprovacaoDepartamento");

            migrationBuilder.DropTable(
                name: "ProcedimentoAprovacao");
        }
    }
}
