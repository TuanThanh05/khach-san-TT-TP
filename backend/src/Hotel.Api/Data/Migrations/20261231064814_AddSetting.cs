using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hotel.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSetting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Setting",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    HotelName = table.Column<string>(type: "varchar(150)", maxLength: 150, nullable: false),
                    Address = table.Column<string>(type: "varchar(300)", maxLength: 300, nullable: true),
                    Phone = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    Email = table.Column<string>(type: "varchar(256)", maxLength: 256, nullable: true),
                    LogoUrl = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    TaxCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    IsBookingOpen = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    HoldMinutes = table.Column<int>(type: "int", nullable: false),
                    MaxNights = table.Column<int>(type: "int", nullable: false),
                    MaxRooms = table.Column<int>(type: "int", nullable: false),
                    MaxAdvanceDays = table.Column<int>(type: "int", nullable: false),
                    IsVnpayEnabled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    EmailSenderName = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    CheckoutReminderHours = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Setting", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.InsertData(
                table: "Setting",
                columns: new[] { "Id", "Address", "CheckoutReminderHours", "Email", "EmailSenderName", "HoldMinutes", "HotelName", "IsBookingOpen", "IsVnpayEnabled", "LogoUrl", "MaxAdvanceDays", "MaxNights", "MaxRooms", "Phone", "TaxCode" },
                values: new object[] { 1, null, 2, null, "Khách sạn TT TP", 15, "Khách sạn TT TP", true, true, null, 365, 30, 5, null, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Setting");
        }
    }
}
