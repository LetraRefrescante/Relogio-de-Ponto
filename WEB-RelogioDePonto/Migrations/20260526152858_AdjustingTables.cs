using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WEB_RelogioDePonto.Migrations
{
    /// <inheritdoc />
    public partial class AdjustingTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Description",
                table: "TimeOffs");

            migrationBuilder.RenameColumn(
                name: "Type",
                table: "TimeOffs",
                newName: "Status");

            migrationBuilder.AlterColumn<int>(
                name: "EmployeeId",
                table: "TimeOffs",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ManagerNotes",
                table: "TimeOffs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "OrganizationId",
                table: "TimeOffs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Reason",
                table: "TimeOffs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Anomalies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizationId = table.Column<int>(type: "int", nullable: false),
                    EmployeeId = table.Column<int>(type: "int", nullable: true),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Quantity = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Description = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Anomalies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Anomalies_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_TimeOffs_EmployeeId",
                table: "TimeOffs",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_Anomalies_EmployeeId",
                table: "Anomalies",
                column: "EmployeeId");

            migrationBuilder.AddForeignKey(
                name: "FK_TimeOffs_Employees_EmployeeId",
                table: "TimeOffs",
                column: "EmployeeId",
                principalTable: "Employees",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TimeOffs_Employees_EmployeeId",
                table: "TimeOffs");

            migrationBuilder.DropTable(
                name: "Anomalies");

            migrationBuilder.DropIndex(
                name: "IX_TimeOffs_EmployeeId",
                table: "TimeOffs");

            migrationBuilder.DropColumn(
                name: "ManagerNotes",
                table: "TimeOffs");

            migrationBuilder.DropColumn(
                name: "OrganizationId",
                table: "TimeOffs");

            migrationBuilder.DropColumn(
                name: "Reason",
                table: "TimeOffs");

            migrationBuilder.RenameColumn(
                name: "Status",
                table: "TimeOffs",
                newName: "Type");

            migrationBuilder.AlterColumn<int>(
                name: "EmployeeId",
                table: "TimeOffs",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "TimeOffs",
                type: "nvarchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");
        }
    }
}
