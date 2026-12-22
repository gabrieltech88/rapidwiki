using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GmudParticipantes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ResponsavelUsuarioId",
                table: "GmudPassos",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.CreateTable(
                name: "GmudGestoresEnvolvidos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    GmudId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UsuarioId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GmudGestoresEnvolvidos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GmudGestoresEnvolvidos_Gmuds_GmudId",
                        column: x => x.GmudId,
                        principalTable: "Gmuds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GmudGestoresEnvolvidos_Usuarios_UsuarioId",
                        column: x => x.UsuarioId,
                        principalTable: "Usuarios",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_GmudPassos_ResponsavelUsuarioId",
                table: "GmudPassos",
                column: "ResponsavelUsuarioId");

            migrationBuilder.CreateIndex(
                name: "IX_GmudGestoresEnvolvidos_GmudId_UsuarioId",
                table: "GmudGestoresEnvolvidos",
                columns: new[] { "GmudId", "UsuarioId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GmudGestoresEnvolvidos_UsuarioId",
                table: "GmudGestoresEnvolvidos",
                column: "UsuarioId");

            migrationBuilder.AddForeignKey(
                name: "FK_GmudPassos_Usuarios_ResponsavelUsuarioId",
                table: "GmudPassos",
                column: "ResponsavelUsuarioId",
                principalTable: "Usuarios",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GmudPassos_Usuarios_ResponsavelUsuarioId",
                table: "GmudPassos");

            migrationBuilder.DropTable(
                name: "GmudGestoresEnvolvidos");

            migrationBuilder.DropIndex(
                name: "IX_GmudPassos_ResponsavelUsuarioId",
                table: "GmudPassos");

            migrationBuilder.DropColumn(
                name: "ResponsavelUsuarioId",
                table: "GmudPassos");
        }
    }
}
