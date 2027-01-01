using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Hotel.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPolicy : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaxAdvanceDays",
                table: "Setting");

            migrationBuilder.AddColumn<int>(
                name: "CheckInHour",
                table: "ManagerSetting",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CheckOutHour",
                table: "ManagerSetting",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "DepositPercent",
                table: "ManagerSetting",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MaxAdvanceDays",
                table: "ManagerSetting",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "AspNetUsers",
                type: "datetime(6)",
                nullable: false,
                defaultValueSql: "CURRENT_TIMESTAMP(6)");

            migrationBuilder.CreateTable(
                name: "LateCheckoutFee",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    FromHour = table.Column<int>(type: "int", nullable: false),
                    ToHour = table.Column<int>(type: "int", nullable: false),
                    Percent = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LateCheckoutFee", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.InsertData(
                table: "LateCheckoutFee",
                columns: new[] { "Id", "FromHour", "Percent", "ToHour" },
                values: new object[,]
                {
                    { 1, 12, 30, 15 },
                    { 2, 15, 50, 18 },
                    { 3, 18, 100, 24 }
                });

            migrationBuilder.UpdateData(
                table: "ManagerSetting",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "CheckInHour", "CheckOutHour", "DepositPercent", "MaxAdvanceDays" },
                values: new object[] { 14, 12, 30, 90 });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LateCheckoutFee");

            migrationBuilder.DropColumn(
                name: "CheckInHour",
                table: "ManagerSetting");

            migrationBuilder.DropColumn(
                name: "CheckOutHour",
                table: "ManagerSetting");

            migrationBuilder.DropColumn(
                name: "DepositPercent",
                table: "ManagerSetting");

            migrationBuilder.DropColumn(
                name: "MaxAdvanceDays",
                table: "ManagerSetting");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "AspNetUsers");

            migrationBuilder.AddColumn<int>(
                name: "MaxAdvanceDays",
                table: "Setting",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.UpdateData(
                table: "Setting",
                keyColumn: "Id",
                keyValue: 1,
                column: "MaxAdvanceDays",
                value: 365);
        }
    }
}
