using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ProductPriceHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProductPriceHistories",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Unit = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DiscountPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    EffectivePrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ChangedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProductPriceHistories", x => x.Id);
                    table.CheckConstraint("CK_ProductPriceHistories_Unit", "\"Unit\" IN ('item', 'kg', 'gram', 'liter', 'dozen')");
                    table.ForeignKey(
                        name: "FK_ProductPriceHistories_ProductCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "catalog",
                        principalTable: "ProductCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ProductPriceHistories_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "catalog",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProductPriceHistories_Shops_ShopId",
                        column: x => x.ShopId,
                        principalSchema: "shop",
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProductPriceHistories_CategoryId_Unit_ChangedAt",
                schema: "catalog",
                table: "ProductPriceHistories",
                columns: new[] { "CategoryId", "Unit", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductPriceHistories_ProductId_ChangedAt",
                schema: "catalog",
                table: "ProductPriceHistories",
                columns: new[] { "ProductId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ProductPriceHistories_ShopId",
                schema: "catalog",
                table: "ProductPriceHistories",
                column: "ShopId");

            // Backfill: every existing product starts its history with its current price (time of its last update).
            migrationBuilder.Sql("""
                INSERT INTO catalog."ProductPriceHistories"
                    ("Id", "ProductId", "ShopId", "CategoryId", "Unit", "UnitPrice", "DiscountPercent", "EffectivePrice", "ChangedAt")
                SELECT gen_random_uuid(), p."Id", p."ShopId", p."CategoryId", p."Unit", p."UnitPrice", p."DiscountPercent",
                       round(p."UnitPrice" * (1 - p."DiscountPercent" / 100), 2), COALESCE(p."LastModifiedDateTime", p."CreatedDateTime")
                FROM catalog."Products" p
                WHERE p."IsDeleted" = false;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProductPriceHistories",
                schema: "catalog");
        }
    }
}
