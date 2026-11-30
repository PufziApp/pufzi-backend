using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pufzi.Data.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationDeliveries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NotificationDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NotificationId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserDeviceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AvailableAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ProviderMessageId = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LockId = table.Column<Guid>(type: "uuid", nullable: true),
                    LockedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationDeliveries", x => x.Id);
                    table.CheckConstraint("CK_NotificationDeliveries_AttemptCount", "\"AttemptCount\" >= 0");
                    table.CheckConstraint("CK_NotificationDeliveries_CompletedState", "(\r\n    \"Status\" = 1\r\n    AND \"CompletedAt\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"Status\" IN (2, 3, 4)\r\n    AND \"CompletedAt\" IS NOT NULL\r\n    AND \"LockId\" IS NULL\r\n    AND \"LockedUntil\" IS NULL\r\n)");
                    table.CheckConstraint("CK_NotificationDeliveries_Lock", "(\r\n    \"LockId\" IS NULL\r\n    AND \"LockedUntil\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"LockId\" IS NOT NULL\r\n    AND \"LockedUntil\" IS NOT NULL\r\n)");
                    table.CheckConstraint("CK_NotificationDeliveries_Status", "\"Status\" IN (1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_NotificationDeliveries_Notifications_NotificationId",
                        column: x => x.NotificationId,
                        principalTable: "Notifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_NotificationDeliveries_UserDevices_UserDeviceId",
                        column: x => x.UserDeviceId,
                        principalTable: "UserDevices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveries_CompletedAt",
                table: "NotificationDeliveries",
                column: "CompletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveries_NotificationId_UserDeviceId",
                table: "NotificationDeliveries",
                columns: new[] { "NotificationId", "UserDeviceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveries_Pending",
                table: "NotificationDeliveries",
                columns: new[] { "AvailableAt", "LockedUntil" },
                filter: "\"Status\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_NotificationDeliveries_UserDeviceId_Status",
                table: "NotificationDeliveries",
                columns: new[] { "UserDeviceId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NotificationDeliveries");
        }
    }
}
