using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GmudDocumentacoesEComunicacaoUsuario : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Documentacoes",
                table: "Gmuds",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            // GMUDs existentes recebem a coluna vazia; a lista é lida como JSON e precisa começar como [].
            migrationBuilder.Sql("UPDATE `Gmuds` SET `Documentacoes` = '[]' WHERE `Documentacoes` = '';");

            migrationBuilder.AddColumn<Guid>(
                name: "UsuarioId",
                table: "GmudComunicacoes",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.CreateIndex(
                name: "IX_GmudComunicacoes_UsuarioId",
                table: "GmudComunicacoes",
                column: "UsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_GmudComunicacoes_Usuarios_UsuarioId",
                table: "GmudComunicacoes",
                column: "UsuarioId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GmudComunicacoes_Usuarios_UsuarioId",
                table: "GmudComunicacoes");

            migrationBuilder.DropIndex(
                name: "IX_GmudComunicacoes_UsuarioId",
                table: "GmudComunicacoes");

            migrationBuilder.DropColumn(
                name: "Documentacoes",
                table: "Gmuds");

            migrationBuilder.DropColumn(
                name: "UsuarioId",
                table: "GmudComunicacoes");
        }
    }
}
