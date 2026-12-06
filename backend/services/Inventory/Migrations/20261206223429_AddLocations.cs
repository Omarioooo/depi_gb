using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Inventory.Migrations
{
    /// <inheritdoc />
    public partial class AddLocations : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "locations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_locations", x => x.Id);
                    table.UniqueConstraint("AK_locations_Code", x => x.Code);
                });

            // Keep every location already used by stock so the new foreign key holds for existing rows.
            migrationBuilder.Sql("""
                INSERT INTO locations ("Id", "Code", "CreatedAt")
                SELECT gen_random_uuid(), "Location", now() FROM (SELECT DISTINCT "Location" FROM stock_items) s;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_stock_items_Location",
                table: "stock_items",
                column: "Location");

            migrationBuilder.AddForeignKey(
                name: "FK_stock_items_locations_Location",
                table: "stock_items",
                column: "Location",
                principalTable: "locations",
                principalColumn: "Code",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_stock_items_locations_Location",
                table: "stock_items");

            migrationBuilder.DropTable(
                name: "locations");

            migrationBuilder.DropIndex(
                name: "IX_stock_items_Location",
                table: "stock_items");
        }
    }
}
