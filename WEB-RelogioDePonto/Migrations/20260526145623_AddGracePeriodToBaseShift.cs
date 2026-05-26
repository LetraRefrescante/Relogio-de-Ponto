using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WEB_RelogioDePonto.Migrations
{
    /// <inheritdoc />
    public partial class AddGracePeriodToBaseShift : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "BaseShiftId",
                table: "TimeClockEntries",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DeviationMinutes",
                table: "TimeClockEntries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsCompliant",
                table: "TimeClockEntries",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<TimeSpan>(
                name: "GracePeriod",
                table: "BaseShifts",
                type: "time",
                nullable: false,
                defaultValue: new TimeSpan(0, 0, 0, 0, 0));

            migrationBuilder.CreateIndex(
                name: "IX_TimeClockEntries_BaseShiftId",
                table: "TimeClockEntries",
                column: "BaseShiftId");

            migrationBuilder.AddForeignKey(
                name: "FK_TimeClockEntries_BaseShifts_BaseShiftId",
                table: "TimeClockEntries",
                column: "BaseShiftId",
                principalTable: "BaseShifts",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TimeClockEntries_BaseShifts_BaseShiftId",
                table: "TimeClockEntries");

            migrationBuilder.DropIndex(
                name: "IX_TimeClockEntries_BaseShiftId",
                table: "TimeClockEntries");

            migrationBuilder.DropColumn(
                name: "BaseShiftId",
                table: "TimeClockEntries");

            migrationBuilder.DropColumn(
                name: "DeviationMinutes",
                table: "TimeClockEntries");

            migrationBuilder.DropColumn(
                name: "IsCompliant",
                table: "TimeClockEntries");

            migrationBuilder.DropColumn(
                name: "GracePeriod",
                table: "BaseShifts");
        }
    }
}
