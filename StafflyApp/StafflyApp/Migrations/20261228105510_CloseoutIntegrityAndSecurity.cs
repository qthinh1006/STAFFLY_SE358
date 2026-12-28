using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StafflyApp.Migrations
{
    /// <inheritdoc />
    public partial class CloseoutIntegrityAndSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FailedLoginAttempts",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ParentDepartmentID",
                table: "Departments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TransferHistories",
                columns: table => new
                {
                    TransferID = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EmployeeID = table.Column<int>(type: "int", nullable: true),
                    OldDepartmentID = table.Column<int>(type: "int", nullable: true),
                    NewDepartmentID = table.Column<int>(type: "int", nullable: true),
                    EffectiveDate = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TransferHistories", x => x.TransferID);
                    table.ForeignKey(
                        name: "FK_TransferHistories_Employees_EmployeeID",
                        column: x => x.EmployeeID,
                        principalTable: "Employees",
                        principalColumn: "EmployeeID",
                        onDelete: ReferentialAction.Restrict);
                });









            // Upgrade only unchanged legacy demo credentials; preserve passwords already changed by users.
            migrationBuilder.Sql($"UPDATE Users SET Password='{StafflyApp.Data.DemoAccounts.AdminHash}', IsDefaultPassword=1 WHERE Username='admin' AND Password='123'");
            migrationBuilder.Sql($"UPDATE Users SET Password='{StafflyApp.Data.DemoAccounts.ManagerHash}', IsDefaultPassword=1 WHERE Username='manager' AND Password='abc'");
            migrationBuilder.Sql($"UPDATE Users SET Password='{StafflyApp.Data.DemoAccounts.StaffHash}', IsDefaultPassword=1 WHERE Username='staff' AND Password='a1b2'");
            migrationBuilder.Sql("UPDATE Users SET TempPasswordPlain=NULL");
            migrationBuilder.Sql(@"EXEC(N'CREATE OR ALTER TRIGGER TR_AuditLogs_Immutable ON AuditLogs
                INSTEAD OF UPDATE, DELETE AS BEGIN SET NOCOUNT ON; THROW 51001, ''Audit logs are append-only.'', 1; END')");

            migrationBuilder.CreateIndex(
                name: "IX_Departments_ParentDepartmentID",
                table: "Departments",
                column: "ParentDepartmentID");

            migrationBuilder.CreateIndex(
                name: "IX_TransferHistories_EmployeeID",
                table: "TransferHistories",
                column: "EmployeeID");

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_Departments_ParentDepartmentID",
                table: "Departments",
                column: "ParentDepartmentID",
                principalTable: "Departments",
                principalColumn: "DepartmentID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS TR_AuditLogs_Immutable");
            migrationBuilder.DropForeignKey(
                name: "FK_Departments_Departments_ParentDepartmentID",
                table: "Departments");

            migrationBuilder.DropTable(
                name: "TransferHistories");

            migrationBuilder.DropIndex(
                name: "IX_Departments_ParentDepartmentID",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "FailedLoginAttempts",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ParentDepartmentID",
                table: "Departments");



        }
    }
}
