using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCienciaAvisos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Automatico",
                table: "Avisos",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CienciaManual",
                table: "Avisos",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "VersaoAtual",
                table: "Avisos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "AvisoVersoes",
                columns: table => new
                {
                    AvisoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Numero = table.Column<int>(type: "int", nullable: false),
                    EditorId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CriadaEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Titulo = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Conteudo = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Prioridade = table.Column<int>(type: "int", nullable: false),
                    RequerCiencia = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvisoVersoes", x => new { x.AvisoId, x.Numero });
                    table.ForeignKey(
                        name: "FK_AvisoVersoes_Avisos_AvisoId",
                        column: x => x.AvisoId,
                        principalTable: "Avisos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "AvisoCiencias",
                columns: table => new
                {
                    AvisoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Versao = table.Column<int>(type: "int", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    VisualizadaEm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    VisualizacaoIp = table.Column<string>(type: "varchar(45)", maxLength: 45, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    VisualizacaoUserAgent = table.Column<string>(type: "varchar(512)", maxLength: 512, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ConfirmadaEm = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ConfirmacaoIp = table.Column<string>(type: "varchar(45)", maxLength: 45, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ConfirmacaoUserAgent = table.Column<string>(type: "varchar(512)", maxLength: 512, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvisoCiencias", x => new { x.AvisoId, x.Versao, x.UsuarioId });
                    table.ForeignKey(
                        name: "FK_AvisoCiencias_AvisoDestinatarios_AvisoId_UsuarioId",
                        columns: x => new { x.AvisoId, x.UsuarioId },
                        principalTable: "AvisoDestinatarios",
                        principalColumns: new[] { "AvisoId", "UsuarioId" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AvisoCiencias_AvisoVersoes_AvisoId_Versao",
                        columns: x => new { x.AvisoId, x.Versao },
                        principalTable: "AvisoVersoes",
                        principalColumns: new[] { "AvisoId", "Numero" },
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AvisoCiencias_AvisoId_UsuarioId",
                table: "AvisoCiencias",
                columns: new[] { "AvisoId", "UsuarioId" });

            migrationBuilder.CreateIndex(
                name: "IX_AvisoCiencias_ConfirmadaEm",
                table: "AvisoCiencias",
                column: "ConfirmadaEm");

            migrationBuilder.CreateIndex(
                name: "IX_AvisoCiencias_VisualizadaEm",
                table: "AvisoCiencias",
                column: "VisualizadaEm");

            migrationBuilder.Sql("""
                INSERT INTO AvisoVersoes (AvisoId, Numero, EditorId, CriadaEm, Titulo, Conteudo, Prioridade, RequerCiencia)
                SELECT Id, 1, AutorId, PublicadoEm, Titulo, Conteudo, Prioridade, FALSE
                FROM Avisos WHERE PublicadoEm IS NOT NULL;

                UPDATE Avisos SET VersaoAtual = 1 WHERE PublicadoEm IS NOT NULL;

                INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT cargo.Id, 'rapidwiki:permission', acao.Chave
                FROM AspNetRoles AS cargo
                CROSS JOIN (
                    SELECT 'comunicacao.confirmar-ciencia' AS Chave
                    UNION ALL SELECT 'comunicacao.consultar-indicadores-ciencia'
                    UNION ALL SELECT 'comunicacao.consultar-versoes-aviso'
                ) AS acao
                WHERE (acao.Chave = 'comunicacao.confirmar-ciencia' OR EXISTS (
                    SELECT 1 FROM AspNetRoleClaims AS edicao
                    WHERE edicao.RoleId = cargo.Id AND edicao.ClaimType = 'rapidwiki:permission'
                        AND edicao.ClaimValue = 'comunicacao.atualizar-aviso'
                ))
                AND NOT EXISTS (
                    SELECT 1 FROM AspNetRoleClaims AS atribuida
                    WHERE atribuida.RoleId = cargo.Id AND atribuida.ClaimType = 'rapidwiki:permission'
                        AND atribuida.ClaimValue = acao.Chave
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE FROM AspNetRoleClaims WHERE ClaimType = 'rapidwiki:permission' AND ClaimValue IN (
                    'comunicacao.confirmar-ciencia', 'comunicacao.consultar-indicadores-ciencia',
                    'comunicacao.consultar-versoes-aviso'
                );
                DELETE FROM CommunicationOutbox WHERE ResourceKind = 'AvisoManualRevisao';
                """);

            migrationBuilder.DropTable(
                name: "AvisoCiencias");

            migrationBuilder.DropTable(
                name: "AvisoVersoes");

            migrationBuilder.DropColumn(
                name: "Automatico",
                table: "Avisos");

            migrationBuilder.DropColumn(
                name: "CienciaManual",
                table: "Avisos");

            migrationBuilder.DropColumn(
                name: "VersaoAtual",
                table: "Avisos");
        }
    }
}
