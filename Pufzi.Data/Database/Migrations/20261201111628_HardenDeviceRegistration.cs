using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Pufzi.Data.Database.Migrations
{
    /// <inheritdoc />
    public partial class HardenDeviceRegistration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "RegistrationVersion",
                table: "UserDevices",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_SessionId",
                table: "UserDevices",
                column: "SessionId",
                unique: true,
                filter: "\"IsActive\" = TRUE AND \"SessionId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UserDevices_UserId_SessionId_RegistrationVersion",
                table: "UserDevices",
                columns: new[] { "UserId", "SessionId", "RegistrationVersion" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserDevices_RegistrationVersion",
                table: "UserDevices",
                sql: "\"RegistrationVersion\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UserDevices_SessionId",
                table: "UserDevices");

            migrationBuilder.DropIndex(
                name: "IX_UserDevices_UserId_SessionId_RegistrationVersion",
                table: "UserDevices");

            migrationBuilder.DropCheckConstraint(
                name: "CK_UserDevices_RegistrationVersion",
                table: "UserDevices");

            migrationBuilder.DropColumn(
                name: "RegistrationVersion",
                table: "UserDevices");
        }
    }
}
