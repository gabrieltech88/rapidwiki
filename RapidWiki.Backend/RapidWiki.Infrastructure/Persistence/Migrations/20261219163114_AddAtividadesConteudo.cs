using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAtividadesConteudo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AtividadesConteudo",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    ProcedimentoId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    MapaMentalId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    AutorId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    NivelAutor = table.Column<int>(type: "int", nullable: false),
                    NivelMinimo = table.Column<int>(type: "int", nullable: false),
                    RestritoPorId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    RevisaoId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    Versao = table.Column<long>(type: "bigint", nullable: false),
                    NumeroPublicacao = table.Column<long>(type: "bigint", nullable: true),
                    AtorId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Ator = table.Column<string>(type: "longtext", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    OcorridoEm = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Acao = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ExigeEdicao = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Metadados = table.Column<string>(type: "longtext", nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AtividadesConteudo", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "AtividadesConteudoDepartamentos",
                columns: table => new
                {
                    DepartamentoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    AtividadeId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AtividadesConteudoDepartamentos", x => new { x.AtividadeId, x.DepartamentoId });
                    table.ForeignKey(
                        name: "FK_AtividadesConteudoDepartamentos_AtividadesConteudo_Atividade~",
                        column: x => x.AtividadeId,
                        principalTable: "AtividadesConteudo",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AtividadesConteudo_MapaMentalId_Id",
                table: "AtividadesConteudo",
                columns: new[] { "MapaMentalId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AtividadesConteudo_ProcedimentoId_Id",
                table: "AtividadesConteudo",
                columns: new[] { "ProcedimentoId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AtividadesConteudoDepartamentos");

            migrationBuilder.DropTable(
                name: "AtividadesConteudo");
        }
    }
}
