using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationCenter : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ReadAt",
                table: "CommunicationDeliveries",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "NotificationSessionRevocations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    ExpiresAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationSessionRevocations", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationDeliveries_UserId_Channel_Status_ReadAt",
                table: "CommunicationDeliveries",
                columns: new[] { "UserId", "Channel", "Status", "ReadAt" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationSessionRevocations_ExpiresAt",
                table: "NotificationSessionRevocations",
                column: "ExpiresAt");

            migrationBuilder.Sql("""
                INSERT INTO AspNetRoleClaims (RoleId, ClaimType, ClaimValue)
                SELECT nativeRole.Id, 'rapidwiki:permission', permission.ClaimValue
                FROM AspNetRoles AS nativeRole
                CROSS JOIN (
                    SELECT 'comunicacao.consultar-notificacoes' AS ClaimValue
                    UNION ALL SELECT 'comunicacao.marcar-notificacoes-lidas'
                    UNION ALL SELECT 'comunicacao.receber-notificacoes'
                ) AS permission
                WHERE nativeRole.NormalizedName IN ('ADMIN', 'EDITOR', 'GESTOR', 'USER')
                  AND NOT EXISTS (
                    SELECT 1 FROM AspNetRoleClaims AS existing
                    WHERE existing.RoleId = nativeRole.Id AND existing.ClaimType = 'rapidwiki:permission'
                      AND existing.ClaimValue = permission.ClaimValue
                  )
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NotificationSessionRevocations");

            migrationBuilder.DropIndex(
                name: "IX_CommunicationDeliveries_UserId_Channel_Status_ReadAt",
                table: "CommunicationDeliveries");

            migrationBuilder.DropColumn(
                name: "ReadAt",
                table: "CommunicationDeliveries");

            migrationBuilder.Sql("""
                DELETE FROM AspNetRoleClaims
                WHERE ClaimType = 'rapidwiki:permission' AND ClaimValue IN (
                    'comunicacao.consultar-notificacoes',
                    'comunicacao.marcar-notificacoes-lidas',
                    'comunicacao.receber-notificacoes'
                )
                """);
        }
    }
}
