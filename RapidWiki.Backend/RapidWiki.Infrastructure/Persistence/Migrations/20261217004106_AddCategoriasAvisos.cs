using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCategoriasAvisos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CategoriasAvisos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Nome = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false, collation: "utf8mb4_unicode_ci")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Ativa = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CategoriasAvisos", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_CategoriasAvisos_Nome",
                table: "CategoriasAvisos",
                column: "Nome",
                unique: true);

            migrationBuilder.InsertData(
                table: "CategoriasAvisos",
                columns: new[] { "Id", "Nome", "Ativa" },
                values: new object[,]
                {
                    { new Guid("c803bd46-e8e8-43d0-ac80-b026affa181d"), "Comunicado geral", true },
                    { new Guid("859ef430-46e4-4afd-b7d0-e09d5cf78829"), "Documentação", true },
                    { new Guid("18410691-1f7d-49b6-9aeb-48ac838280a7"), "Manutenção", true }
                });

            migrationBuilder.Sql("""
                INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT r.Id, 'rapidwiki:permission', 'administracao.gerenciar-categorias-avisos'
                FROM AspNetRoles r
                WHERE r.NormalizedName = 'ADMIN' AND NOT EXISTS (
                    SELECT 1 FROM AspNetRoleClaims c
                    WHERE c.RoleId = r.Id AND c.ClaimType = 'rapidwiki:permission'
                      AND c.ClaimValue = 'administracao.gerenciar-categorias-avisos'
                )
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DELETE c FROM AspNetRoleClaims c
                INNER JOIN AspNetRoles r ON r.Id = c.RoleId
                WHERE r.NormalizedName = 'ADMIN' AND c.ClaimType = 'rapidwiki:permission'
                  AND c.ClaimValue = 'administracao.gerenciar-categorias-avisos'
                """);

            migrationBuilder.DropTable(
                name: "CategoriasAvisos");
        }
    }
}
