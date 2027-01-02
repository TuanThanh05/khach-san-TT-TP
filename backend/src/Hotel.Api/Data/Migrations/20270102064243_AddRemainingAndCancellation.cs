using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hotel.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddRemainingAndCancellation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CollectedByName",
                table: "Payment",
                type: "varchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "CollectedByUserId",
                table: "Payment",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Purpose",
                table: "Payment",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Booking");

            migrationBuilder.AddColumn<decimal>(
                name: "ReceivedAmount",
                table: "Payment",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CancellationFee",
                table: "Booking",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "CancellationPercent",
                table: "Booking",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CancelledAt",
                table: "Booking",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RefundAmount",
                table: "Booking",
                type: "decimal(18,0)",
                precision: 18,
                scale: 0,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CollectedByName",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "CollectedByUserId",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "Purpose",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "ReceivedAmount",
                table: "Payment");

            migrationBuilder.DropColumn(
                name: "CancellationFee",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "CancellationPercent",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "CancelledAt",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "RefundAmount",
                table: "Booking");
        }
    }
}
