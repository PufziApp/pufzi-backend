using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pufzi.Data.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddWebPushDeliveries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "WebPushDeliveries",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    NotificationId = table.Column<Guid>(type: "uuid", nullable: false),
                    WebPushSubscriptionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SubscriptionRegistrationVersion = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    AvailableAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastHttpStatusCode = table.Column<int>(type: "integer", nullable: true),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LockId = table.Column<Guid>(type: "uuid", nullable: true),
                    LockedUntil = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebPushDeliveries", x => x.Id);
                    table.CheckConstraint("CK_WebPushDeliveries_AttemptCount", "\"AttemptCount\" >= 0");
                    table.CheckConstraint("CK_WebPushDeliveries_CompletedState", "(\r\n    \"Status\" = 1\r\n    AND \"CompletedAt\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"Status\" IN (2, 3, 4)\r\n    AND \"CompletedAt\" IS NOT NULL\r\n    AND \"LockId\" IS NULL\r\n    AND \"LockedUntil\" IS NULL\r\n)");
                    table.CheckConstraint("CK_WebPushDeliveries_HttpStatusCode", "\"LastHttpStatusCode\" IS NULL\r\nOR\r\n\"LastHttpStatusCode\" BETWEEN 100 AND 599");
                    table.CheckConstraint("CK_WebPushDeliveries_Lock", "(\r\n    \"LockId\" IS NULL\r\n    AND \"LockedUntil\" IS NULL\r\n)\r\nOR\r\n(\r\n    \"LockId\" IS NOT NULL\r\n    AND \"LockedUntil\" IS NOT NULL\r\n)");
                    table.CheckConstraint("CK_WebPushDeliveries_RegistrationVersion", "\"SubscriptionRegistrationVersion\" > 0");
                    table.CheckConstraint("CK_WebPushDeliveries_Status", "\"Status\" IN (1, 2, 3, 4)");
                    table.ForeignKey(
                        name: "FK_WebPushDeliveries_Notifications_NotificationId",
                        column: x => x.NotificationId,
                        principalTable: "Notifications",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_WebPushDeliveries_WebPushSubscriptions_WebPushSubscriptionId",
                        column: x => x.WebPushSubscriptionId,
                        principalTable: "WebPushSubscriptions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WebPushDeliveries_CompletedAt",
                table: "WebPushDeliveries",
                column: "CompletedAt");

            migrationBuilder.CreateIndex(
                name: "IX_WebPushDeliveries_NotificationId_WebPushSubscriptionId",
                table: "WebPushDeliveries",
                columns: new[] { "NotificationId", "WebPushSubscriptionId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebPushDeliveries_Pending",
                table: "WebPushDeliveries",
                columns: new[] { "AvailableAt", "LockedUntil" },
                filter: "\"Status\" = 1");

            migrationBuilder.CreateIndex(
                name: "IX_WebPushDeliveries_WebPushSubscriptionId_Status",
                table: "WebPushDeliveries",
                columns: new[] { "WebPushSubscriptionId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WebPushDeliveries");
        }
    }
}
