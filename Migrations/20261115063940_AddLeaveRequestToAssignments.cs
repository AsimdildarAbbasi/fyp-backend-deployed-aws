using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OBManagementAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddLeaveRequestToAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LeaveRequestId",
                table: "OfficeBoyAssignedFloors",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_OfficeBoyAssignedFloors_LeaveRequestId",
                table: "OfficeBoyAssignedFloors",
                column: "LeaveRequestId");

            migrationBuilder.AddForeignKey(
                name: "FK_OfficeBoyAssignedFloor_LeaveRequest",
                table: "OfficeBoyAssignedFloors",
                column: "LeaveRequestId",
                principalTable: "LeaveRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OfficeBoyAssignedFloor_LeaveRequest",
                table: "OfficeBoyAssignedFloors");

            migrationBuilder.DropIndex(
                name: "IX_OfficeBoyAssignedFloors_LeaveRequestId",
                table: "OfficeBoyAssignedFloors");

            migrationBuilder.DropColumn(
                name: "LeaveRequestId",
                table: "OfficeBoyAssignedFloors");
        }
    }
}
