using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pufzi.Data.Database.Migrations
{
    /// <inheritdoc />
    public partial class ExtendNotificationOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_NotificationOutbox_ProcessedAt_AvailableAt",
                table: "NotificationOutbox");

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                table: "Notifications",
                type: "character varying(250)",
                maxLength: 250,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "FailedAt",
                table: "NotificationOutbox",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "LockId",
                table: "NotificationOutbox",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LockedUntil",
                table: "NotificationOutbox",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "SignalRProcessedAt",
                table: "NotificationOutbox",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_UserId_IdempotencyKey",
                table: "Notifications",
                columns: new[] { "UserId", "IdempotencyKey" },
                unique: true,
                filter: "\"IdempotencyKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationOutbox_FailedAt",
                table: "NotificationOutbox",
                column: "FailedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationOutbox_Pending",
                table: "NotificationOutbox",
                columns: new[] { "AvailableAt", "LockedUntil" },
                filter: "\"ProcessedAt\" IS NULL AND \"FailedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationOutbox_ProcessedAt",
                table: "NotificationOutbox",
                column: "ProcessedAt");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NotificationOutbox_FinalState",
                table: "NotificationOutbox",
                sql: "NOT (\r\n    \"ProcessedAt\" IS NOT NULL\r\n    AND \"FailedAt\" IS NOT NULL\r\n)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NotificationOutbox_FinalStateLock",
                table: "NotificationOutbox",
                sql: "(\r\n    \"ProcessedAt\" IS NULL\r\n    AND \"FailedAt\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"LockId\" IS NULL\r\n    AND \"LockedUntil\" IS NULL\r\n)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_NotificationOutbox_Lock",
                table: "NotificationOutbox",
                sql: "(\r\n    \"LockId\" IS NULL\r\n    AND \"LockedUntil\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"LockId\" IS NOT NULL\r\n    AND \"LockedUntil\" IS NOT NULL\r\n)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notifications_UserId_IdempotencyKey",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_NotificationOutbox_FailedAt",
                table: "NotificationOutbox");

            migrationBuilder.DropIndex(
                name: "IX_NotificationOutbox_Pending",
                table: "NotificationOutbox");

            migrationBuilder.DropIndex(
                name: "IX_NotificationOutbox_ProcessedAt",
                table: "NotificationOutbox");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NotificationOutbox_FinalState",
                table: "NotificationOutbox");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NotificationOutbox_FinalStateLock",
                table: "NotificationOutbox");

            migrationBuilder.DropCheckConstraint(
                name: "CK_NotificationOutbox_Lock",
                table: "NotificationOutbox");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "FailedAt",
                table: "NotificationOutbox");

            migrationBuilder.DropColumn(
                name: "LockId",
                table: "NotificationOutbox");

            migrationBuilder.DropColumn(
                name: "LockedUntil",
                table: "NotificationOutbox");

            migrationBuilder.DropColumn(
                name: "SignalRProcessedAt",
                table: "NotificationOutbox");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationOutbox_ProcessedAt_AvailableAt",
                table: "NotificationOutbox",
                columns: new[] { "ProcessedAt", "AvailableAt" });
        }
    }
}
