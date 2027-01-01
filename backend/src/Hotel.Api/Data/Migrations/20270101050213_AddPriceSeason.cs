using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace Hotel.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPriceSeason : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PriceSeason",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    Name = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false),
                    StartDate = table.Column<DateTime>(type: "date", nullable: false),
                    EndDate = table.Column<DateTime>(type: "date", nullable: false),
                    IsIncrease = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Unit = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    Value = table.Column<decimal>(type: "decimal(18,0)", precision: 18, scale: 0, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceSeason", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PriceSeasonTier",
                columns: table => new
                {
                    PriceSeasonId = table.Column<long>(type: "bigint", nullable: false),
                    RoomTierId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PriceSeasonTier", x => new { x.PriceSeasonId, x.RoomTierId });
                    table.ForeignKey(
                        name: "FK_PriceSeasonTier_PriceSeason_PriceSeasonId",
                        column: x => x.PriceSeasonId,
                        principalTable: "PriceSeason",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PriceSeasonTier_RoomTier_RoomTierId",
                        column: x => x.RoomTierId,
                        principalTable: "RoomTier",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_PriceSeason_Name",
                table: "PriceSeason",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PriceSeasonTier_RoomTierId",
                table: "PriceSeasonTier",
                column: "RoomTierId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PriceSeasonTier");

            migrationBuilder.DropTable(
                name: "PriceSeason");
        }
    }
}
