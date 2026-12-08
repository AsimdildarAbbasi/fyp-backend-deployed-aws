using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OBManagementAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddTripIdToTasksAndNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "TripId",
                table: "Task",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TripId",
                table: "Notification",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Task_TripId",
                table: "Task",
                column: "TripId");

            migrationBuilder.CreateIndex(
                name: "IX_Notification_TripId",
                table: "Notification",
                column: "TripId");

            // Existing outside tasks become single-task trips; notifications about
            // them inherit the trip id so the "Add my task" action keeps working.
            migrationBuilder.Sql(
                "UPDATE [Task] SET [TripId] = NEWID() WHERE [IsOutsideCampus] = 1 AND [TripId] IS NULL");

            migrationBuilder.Sql(
                "UPDATE n SET [TripId] = t.[TripId] FROM [Notification] n " +
                "INNER JOIN [Task] t ON n.[TaskId] = t.[Id] " +
                "WHERE n.[TripId] IS NULL AND t.[TripId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Task_TripId",
                table: "Task");

            migrationBuilder.DropIndex(
                name: "IX_Notification_TripId",
                table: "Notification");

            migrationBuilder.DropColumn(
                name: "TripId",
                table: "Task");

            migrationBuilder.DropColumn(
                name: "TripId",
                table: "Notification");
        }
    }
}
