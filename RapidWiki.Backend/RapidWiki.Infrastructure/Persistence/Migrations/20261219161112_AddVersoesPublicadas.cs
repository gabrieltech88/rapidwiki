using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVersoesPublicadas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "NumeroPublicacao",
                table: "Procedimentos",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "VersoesPublicadas",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ProcedimentoId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    MapaMentalId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Numero = table.Column<long>(type: "bigint", nullable: false),
                    Titulo = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Descricao = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Conteudo = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AutorId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PublicadorId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    PublicadoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    NivelMinimo = table.Column<int>(type: "int", nullable: false),
                    NivelRestricao = table.Column<int>(type: "int", nullable: false),
                    RestritoPorId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    DadosAprovacao = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NomeAutor = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    NomePublicador = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VersoesPublicadas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_VersoesPublicadas_MapasMentais_MapaMentalId",
                        column: x => x.MapaMentalId,
                        principalTable: "MapasMentais",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_VersoesPublicadas_Procedimentos_ProcedimentoId",
                        column: x => x.ProcedimentoId,
                        principalTable: "Procedimentos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "VersoesPublicadasArquivos",
                columns: table => new
                {
                    VersaoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ArquivoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VersoesPublicadasArquivos", x => new { x.VersaoId, x.ArquivoId });
                    table.ForeignKey(
                        name: "FK_VersoesPublicadasArquivos_Arquivos_ArquivoId",
                        column: x => x.ArquivoId,
                        principalTable: "Arquivos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_VersoesPublicadasArquivos_VersoesPublicadas_VersaoId",
                        column: x => x.VersaoId,
                        principalTable: "VersoesPublicadas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "VersoesPublicadasDepartamentos",
                columns: table => new
                {
                    DepartamentoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    VersaoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Nome = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VersoesPublicadasDepartamentos", x => new { x.VersaoId, x.DepartamentoId });
                    table.ForeignKey(
                        name: "FK_VersoesPublicadasDepartamentos_VersoesPublicadas_VersaoId",
                        column: x => x.VersaoId,
                        principalTable: "VersoesPublicadas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_VersoesPublicadas_MapaMentalId_Numero",
                table: "VersoesPublicadas",
                columns: new[] { "MapaMentalId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VersoesPublicadas_ProcedimentoId_Numero",
                table: "VersoesPublicadas",
                columns: new[] { "ProcedimentoId", "Numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_VersoesPublicadasArquivos_ArquivoId",
                table: "VersoesPublicadasArquivos",
                column: "ArquivoId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "VersoesPublicadasArquivos");

            migrationBuilder.DropTable(
                name: "VersoesPublicadasDepartamentos");

            migrationBuilder.DropTable(
                name: "VersoesPublicadas");

            migrationBuilder.DropColumn(
                name: "NumeroPublicacao",
                table: "Procedimentos");
        }
    }
}
