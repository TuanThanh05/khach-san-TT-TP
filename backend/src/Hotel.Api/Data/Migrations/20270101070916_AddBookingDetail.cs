using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Hotel.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBookingDetail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RoomTierName",
                table: "BookingItem",
                type: "varchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "AmountDueNow",
                table: "Booking",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CancellationRules",
                table: "Booking",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "CheckInHour",
                table: "Booking",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "CheckOutHour",
                table: "Booking",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Booking",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContactEmail",
                table: "Booking",
                type: "varchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ContactName",
                table: "Booking",
                type: "varchar(150)",
                maxLength: 150,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ContactPhone",
                table: "Booking",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "DepositPercent",
                table: "Booking",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsForOthers",
                table: "Booking",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "LateCheckoutRules",
                table: "Booking",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "PaymentType",
                table: "Booking",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "TaxAmount",
                table: "Booking",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "TaxName",
                table: "Booking",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TaxPercent",
                table: "Booking",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalPrice",
                table: "Booking",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "BookingGuest",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    FullName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    BirthYear = table.Column<int>(type: "int", nullable: true),
                    Phone = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingGuest", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingGuest_Booking_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Booking",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "BookingNight",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    BookingId = table.Column<long>(type: "bigint", nullable: false),
                    Date = table.Column<DateTime>(type: "date", nullable: false),
                    Price = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false),
                    SeasonName = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingNight", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingNight_Booking_BookingId",
                        column: x => x.BookingId,
                        principalTable: "Booking",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Booking_Code",
                table: "Booking",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BookingGuest_BookingId",
                table: "BookingGuest",
                column: "BookingId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingNight_BookingId",
                table: "BookingNight",
                column: "BookingId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BookingGuest");

            migrationBuilder.DropTable(
                name: "BookingNight");

            migrationBuilder.DropIndex(
                name: "IX_Booking_Code",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "RoomTierName",
                table: "BookingItem");

            migrationBuilder.DropColumn(
                name: "AmountDueNow",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "CancellationRules",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "CheckInHour",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "CheckOutHour",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "ContactEmail",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "ContactName",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "ContactPhone",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "DepositPercent",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "IsForOthers",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "LateCheckoutRules",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "PaymentType",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "TaxAmount",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "TaxName",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "TaxPercent",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "TotalPrice",
                table: "Booking");
        }
    }
}
