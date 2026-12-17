using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddContentAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "Versao",
                table: "Procedimentos",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "NivelAutor",
                table: "Procedimentos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "NivelMinimo",
                table: "Procedimentos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "NivelRestricao",
                table: "Procedimentos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "RestritoPorId",
                table: "Procedimentos",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<int>(
                name: "NivelAutor",
                table: "MapasMentais",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "NivelMinimo",
                table: "MapasMentais",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "NivelRestricao",
                table: "MapasMentais",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "RestritoPorId",
                table: "MapasMentais",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "AutorId",
                table: "Arquivos",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<int>(
                name: "NivelAutor",
                table: "Arquivos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "NivelMinimo",
                table: "Arquivos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "NivelRestricao",
                table: "Arquivos",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "RestritoPorId",
                table: "Arquivos",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            // A visibilidade publicada permanece aberta aos membros dos departamentos.
            // O nível de edição legado é inferido uma vez a partir do papel conhecido do autor.
            foreach (var tabela in new[] { "Procedimentos", "MapasMentais" })
            {
                migrationBuilder.Sql($"""
                    UPDATE `{tabela}` AS conteudo
                    SET NivelAutor = COALESCE((
                        SELECT MAX(CASE
                            WHEN papel.NormalizedName = 'ADMIN' THEN 3
                            WHEN nivel.ClaimValue = 'gestor' OR papel.NormalizedName = 'GESTOR' THEN 2
                            ELSE 1 END)
                        FROM AspNetUserRoles AS vinculo
                        JOIN AspNetRoles AS papel ON papel.Id = vinculo.RoleId
                        LEFT JOIN AspNetRoleClaims AS nivel ON nivel.RoleId = papel.Id
                            AND nivel.ClaimType = 'rapidwiki:role-level'
                        WHERE vinculo.UserId = conteudo.AutorId
                    ), 1)
                    """);
            }

            migrationBuilder.Sql("UPDATE Arquivos SET NivelAutor = 1");

            migrationBuilder.CreateTable(
                name: "ImagemProcedimento",
                columns: table => new
                {
                    Nome = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    EnviadoPorId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ProcedimentoId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ImagemProcedimento", x => x.Nome);
                })
                .Annotation("MySql:CharSet", "utf8mb4");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ImagemProcedimento");

            migrationBuilder.DropColumn(
                name: "Versao",
                table: "Procedimentos");

            migrationBuilder.DropColumn(
                name: "NivelAutor",
                table: "Procedimentos");

            migrationBuilder.DropColumn(
                name: "NivelMinimo",
                table: "Procedimentos");

            migrationBuilder.DropColumn(
                name: "NivelRestricao",
                table: "Procedimentos");

            migrationBuilder.DropColumn(
                name: "RestritoPorId",
                table: "Procedimentos");

            migrationBuilder.DropColumn(
                name: "NivelAutor",
                table: "MapasMentais");

            migrationBuilder.DropColumn(
                name: "NivelMinimo",
                table: "MapasMentais");

            migrationBuilder.DropColumn(
                name: "NivelRestricao",
                table: "MapasMentais");

            migrationBuilder.DropColumn(
                name: "RestritoPorId",
                table: "MapasMentais");

            migrationBuilder.DropColumn(
                name: "AutorId",
                table: "Arquivos");

            migrationBuilder.DropColumn(
                name: "NivelAutor",
                table: "Arquivos");

            migrationBuilder.DropColumn(
                name: "NivelMinimo",
                table: "Arquivos");

            migrationBuilder.DropColumn(
                name: "NivelRestricao",
                table: "Arquivos");

            migrationBuilder.DropColumn(
                name: "RestritoPorId",
                table: "Arquivos");
        }
    }
}
