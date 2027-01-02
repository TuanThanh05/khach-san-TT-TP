using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hotel.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddWalkIn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CreatedByName",
                table: "Booking",
                type: "varchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "Booking",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Web");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CreatedByName",
                table: "Booking");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "Booking");
        }
    }
}
