using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMuralAvisos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Avisos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    AutorId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    NivelAutor = table.Column<int>(type: "int", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Titulo = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Conteudo = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CategoriaId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CategoriaPublicada = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Prioridade = table.Column<int>(type: "int", nullable: false),
                    Geral = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    FiltrosPublico = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RecursoTipo = table.Column<int>(type: "int", nullable: true),
                    RecursoId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    AgendadoPara = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    PublicadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    FalhaAgendamento = table.Column<string>(type: "varchar(250)", maxLength: 250, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Fixado = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Avisos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Avisos_CategoriasAvisos_CategoriaId",
                        column: x => x.CategoriaId,
                        principalTable: "CategoriasAvisos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "AvisoDestinatarios",
                columns: table => new
                {
                    AvisoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UsuarioId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvisoDestinatarios", x => new { x.AvisoId, x.UsuarioId });
                    table.ForeignKey(
                        name: "FK_AvisoDestinatarios_Avisos_AvisoId",
                        column: x => x.AvisoId,
                        principalTable: "Avisos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AvisoDestinatarios_UsuarioId",
                table: "AvisoDestinatarios",
                column: "UsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_Avisos_AgendadoPara",
                table: "Avisos",
                column: "AgendadoPara");

            migrationBuilder.CreateIndex(
                name: "IX_Avisos_AutorId",
                table: "Avisos",
                column: "AutorId");

            migrationBuilder.CreateIndex(
                name: "IX_Avisos_CategoriaId",
                table: "Avisos",
                column: "CategoriaId");

            migrationBuilder.CreateIndex(
                name: "IX_Avisos_PublicadoEm",
                table: "Avisos",
                column: "PublicadoEm");

            migrationBuilder.Sql("""
                INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT DISTINCT cargo.Id, 'rapidwiki:permission', permissao.Chave
                FROM AspNetRoles AS cargo
                LEFT JOIN AspNetRoleClaims AS nivel ON nivel.RoleId = cargo.Id
                    AND nivel.ClaimType = 'rapidwiki:role-level'
                CROSS JOIN (
                    SELECT 'comunicacao.consultar-avisos' AS Chave, 0 AS NivelMinimo
                    UNION ALL SELECT 'comunicacao.criar-aviso', 1
                    UNION ALL SELECT 'comunicacao.atualizar-aviso', 1
                    UNION ALL SELECT 'comunicacao.publicar-aviso', 1
                    UNION ALL SELECT 'comunicacao.agendar-aviso', 1
                    UNION ALL SELECT 'comunicacao.fixar-aviso', 2
                ) AS permissao
                WHERE permissao.NivelMinimo <= CASE
                    WHEN cargo.NormalizedName = 'ADMIN' OR nivel.ClaimValue = 'gestor' THEN 2
                    WHEN nivel.ClaimValue = 'editor' OR
                        (nivel.ClaimValue IS NULL AND cargo.NormalizedName = 'EDITOR') THEN 1
                    ELSE 0
                  END
                  AND NOT EXISTS (
                      SELECT 1 FROM AspNetRoleClaims AS atribuida
                      WHERE atribuida.RoleId = cargo.Id AND atribuida.ClaimType = 'rapidwiki:permission'
                          AND atribuida.ClaimValue = permissao.Chave
                  );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM AspNetRoleClaims WHERE ClaimType = 'rapidwiki:permission' AND ClaimValue IN (
                    'comunicacao.consultar-avisos', 'comunicacao.criar-aviso', 'comunicacao.atualizar-aviso',
                    'comunicacao.publicar-aviso', 'comunicacao.agendar-aviso', 'comunicacao.fixar-aviso'
                );
                DELETE FROM CommunicationOutbox WHERE ResourceKind = 'AvisoManual';
                """);

            migrationBuilder.DropTable(
                name: "AvisoDestinatarios");

            migrationBuilder.DropTable(
                name: "Avisos");
        }
    }
}
