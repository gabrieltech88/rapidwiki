using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGmudFinalAdjustments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "GmudDepartamentosImpactados",
                columns: table => new
                {
                    GmudId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    DepartamentoId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GmudDepartamentosImpactados", x => new { x.GmudId, x.DepartamentoId });
                    table.ForeignKey(
                        name: "FK_GmudDepartamentosImpactados_Departamentos_DepartamentoId",
                        column: x => x.DepartamentoId,
                        principalTable: "Departamentos",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GmudDepartamentosImpactados_Gmuds_GmudId",
                        column: x => x.GmudId,
                        principalTable: "Gmuds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "GmudTiposCatalogo",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    Nome = table.Column<string>(type: "varchar(120)", maxLength: 120, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Descricao = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Ativa = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GmudTiposCatalogo", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.InsertData(
                table: "GmudTiposCatalogo",
                columns: new[] { "Id", "Ativa", "Descricao", "Nome" },
                values: new object[,]
                {
                    { 0, true, "Mudança planejada com validação prévia.", "Normal" },
                    { 1, true, "Mudança urgente com aprovação posterior.", "Emergencial" }
                });

            migrationBuilder.Sql("""
                INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT r.Id, 'rapidwiki:permission', 'administracao.gerenciar-tipos-gmud'
                FROM AspNetRoles r
                WHERE r.NormalizedName = 'ADMIN' AND NOT EXISTS (
                    SELECT 1 FROM AspNetRoleClaims c
                    WHERE c.RoleId = r.Id AND c.ClaimType = 'rapidwiki:permission'
                        AND c.ClaimValue = 'administracao.gerenciar-tipos-gmud'
                )
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Gmuds_Tipo",
                table: "Gmuds",
                column: "Tipo");

            migrationBuilder.CreateIndex(
                name: "IX_GmudDepartamentosImpactados_DepartamentoId",
                table: "GmudDepartamentosImpactados",
                column: "DepartamentoId");

            migrationBuilder.AddForeignKey(
                name: "FK_Gmuds_GmudTiposCatalogo_Tipo",
                table: "Gmuds",
                column: "Tipo",
                principalTable: "GmudTiposCatalogo",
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
                    AND c.ClaimValue = 'administracao.gerenciar-tipos-gmud'
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_Gmuds_GmudTiposCatalogo_Tipo",
                table: "Gmuds");

            migrationBuilder.DropTable(
                name: "GmudDepartamentosImpactados");

            migrationBuilder.DropTable(
                name: "GmudTiposCatalogo");

            migrationBuilder.DropIndex(
                name: "IX_Gmuds_Tipo",
                table: "Gmuds");
        }
    }
}
