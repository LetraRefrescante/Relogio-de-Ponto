using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WEB_RelogioDePonto.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendanceReview : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TimeClockEntries_Employees_EmployeeId",
                table: "TimeClockEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_TimeClockEntries_Organizations_OrganizationId",
                table: "TimeClockEntries");

            migrationBuilder.CreateTable(
                name: "AttendanceReviews",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TimeClockEntryId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ManagerNotes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValidatedByUserId = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValidatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceReviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceReviews_TimeClockEntries_TimeClockEntryId",
                        column: x => x.TimeClockEntryId,
                        principalTable: "TimeClockEntries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceReviews_TimeClockEntryId",
                table: "AttendanceReviews",
                column: "TimeClockEntryId");

            // --- ALTERAÇÕES AQUI ---
            migrationBuilder.AddForeignKey(
                name: "FK_TimeClockEntries_Employees_EmployeeId",
                table: "TimeClockEntries",
                column: "EmployeeId",
                principalTable: "Employees",
                principalColumn: "Id",
                onDelete: ReferentialAction.NoAction); // Alterado de Cascade para NoAction

            migrationBuilder.AddForeignKey(
                name: "FK_TimeClockEntries_Organizations_OrganizationId",
                table: "TimeClockEntries",
                column: "OrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id",
                onDelete: ReferentialAction.NoAction); // Alterado de Cascade para NoAction
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TimeClockEntries_Employees_EmployeeId",
                table: "TimeClockEntries");

            migrationBuilder.DropForeignKey(
                name: "FK_TimeClockEntries_Organizations_OrganizationId",
                table: "TimeClockEntries");

            migrationBuilder.DropTable(
                name: "AttendanceReviews");

            migrationBuilder.AddForeignKey(
                name: "FK_TimeClockEntries_Employees_EmployeeId",
                table: "TimeClockEntries",
                column: "EmployeeId",
                principalTable: "Employees",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_TimeClockEntries_Organizations_OrganizationId",
                table: "TimeClockEntries",
                column: "OrganizationId",
                principalTable: "Organizations",
                principalColumn: "Id");
        }
    }
}