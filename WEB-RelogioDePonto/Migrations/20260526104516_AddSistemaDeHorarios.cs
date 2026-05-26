using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WEB_RelogioDePonto.Migrations
{
    /// <inheritdoc />
    public partial class AddSistemaDeHorarios : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BaseShifts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    StartTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    EndTime = table.Column<TimeSpan>(type: "time", nullable: false),
                    IsDayOff = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BaseShifts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BaseShifts_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "EmployeeCalendars",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: false),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    BaseShiftId = table.Column<int>(type: "int", nullable: false),
                    WorkLocationId = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeCalendars", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeCalendars_BaseShifts_BaseShiftId",
                        column: x => x.BaseShiftId,
                        principalTable: "BaseShifts",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EmployeeCalendars_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EmployeeCalendars_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_EmployeeCalendars_WorkLocations_WorkLocationId",
                        column: x => x.WorkLocationId,
                        principalTable: "WorkLocations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BaseShifts_OrganizationId",
                table: "BaseShifts",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeCalendars_BaseShiftId",
                table: "EmployeeCalendars",
                column: "BaseShiftId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeCalendars_EmployeeId",
                table: "EmployeeCalendars",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeCalendars_OrganizationId",
                table: "EmployeeCalendars",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeCalendars_WorkLocationId",
                table: "EmployeeCalendars",
                column: "WorkLocationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployeeCalendars");

            migrationBuilder.DropTable(
                name: "BaseShifts");
        }
    }
}
