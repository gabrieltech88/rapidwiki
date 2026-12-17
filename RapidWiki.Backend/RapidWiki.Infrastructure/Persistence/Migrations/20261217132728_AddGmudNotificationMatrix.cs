using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RapidWiki.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGmudNotificationMatrix : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CommunicationOutbox_Expanded_CreatedAt",
                table: "CommunicationOutbox");

            migrationBuilder.AddColumn<DateTime>(
                name: "AvailableAt",
                table: "CommunicationOutbox",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Cancelled",
                table: "CommunicationOutbox",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "ExpiresAt",
                table: "CommunicationOutbox",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ExplicitAudience",
                table: "CommunicationOutbox",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CommunicationTargets",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommunicationTargets", x => new { x.EventId, x.UserId });
                    table.ForeignKey(
                        name: "FK_CommunicationTargets_CommunicationOutbox_EventId",
                        column: x => x.EventId,
                        principalTable: "CommunicationOutbox",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationOutbox_Expanded_Cancelled_AvailableAt",
                table: "CommunicationOutbox",
                columns: new[] { "Expanded", "Cancelled", "AvailableAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationOutbox_ResourceKind_ResourceId",
                table: "CommunicationOutbox",
                columns: new[] { "ResourceKind", "ResourceId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The previous schema cannot represent a list of recipients.
            // Remove these events and their deliveries before dropping the audience column.
            migrationBuilder.Sql("DELETE FROM CommunicationOutbox WHERE ExplicitAudience = TRUE");

            migrationBuilder.DropTable(
                name: "CommunicationTargets");

            migrationBuilder.DropIndex(
                name: "IX_CommunicationOutbox_Expanded_Cancelled_AvailableAt",
                table: "CommunicationOutbox");

            migrationBuilder.DropIndex(
                name: "IX_CommunicationOutbox_ResourceKind_ResourceId",
                table: "CommunicationOutbox");

            migrationBuilder.DropColumn(
                name: "AvailableAt",
                table: "CommunicationOutbox");

            migrationBuilder.DropColumn(
                name: "Cancelled",
                table: "CommunicationOutbox");

            migrationBuilder.DropColumn(
                name: "ExpiresAt",
                table: "CommunicationOutbox");

            migrationBuilder.DropColumn(
                name: "ExplicitAudience",
                table: "CommunicationOutbox");

            migrationBuilder.CreateIndex(
                name: "IX_CommunicationOutbox_Expanded_CreatedAt",
                table: "CommunicationOutbox",
                columns: new[] { "Expanded", "CreatedAt" });
        }
    }
}
