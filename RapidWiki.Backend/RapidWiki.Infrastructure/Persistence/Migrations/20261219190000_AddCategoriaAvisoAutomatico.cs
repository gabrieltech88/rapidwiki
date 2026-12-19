using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace RapidWiki.Infrastructure.Persistence.Migrations;

[DbContext(typeof(RapidWikiDbContext))]
[Migration("20261219190000_AddCategoriaAvisoAutomatico")]
public sealed class AddCategoriaAvisoAutomatico : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            INSERT INTO CategoriasAvisos (Id, Nome, Ativa)
            SELECT 'a31d9826-5d17-4693-8433-326ad60dbf61',
                IF(EXISTS (SELECT 1 FROM CategoriasAvisos WHERE Nome = 'Publicações automáticas'),
                    'Publicações automáticas (a31d9826-5d17-4693-8433-326ad60dbf61)', 'Publicações automáticas'),
                FALSE
            WHERE NOT EXISTS (SELECT 1 FROM CategoriasAvisos WHERE Id = 'a31d9826-5d17-4693-8433-326ad60dbf61');
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            DELETE FROM CategoriasAvisos
            WHERE Id = 'a31d9826-5d17-4693-8433-326ad60dbf61'
                AND NOT EXISTS (SELECT 1 FROM Avisos WHERE CategoriaId = 'a31d9826-5d17-4693-8433-326ad60dbf61');
            """);
}
