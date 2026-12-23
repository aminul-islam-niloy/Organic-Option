using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CartHolds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Type",
                schema: "catalog",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_CartItems_ProductId",
                schema: "sales",
                table: "CartItems");

            migrationBuilder.AddColumn<Guid>(
                name: "ClientRequestId",
                schema: "sales",
                table: "Orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "HeldSince",
                schema: "sales",
                table: "CartItems",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "HeldUntil",
                schema: "sales",
                table: "CartItems",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PriceWhenAdded",
                schema: "sales",
                table: "CartItems",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Cart.CheckoutHoldMinutes", "Minutes the whole cart is kept from the moment the customer opens the checkout", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "10", "integer" },
                    { "Cart.HoldMinutes", "Minutes a product is kept for the customer after adding it to the cart (0 = only at checkout)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "15", "integer" },
                    { "Cart.KeepDays", "Cart lines nobody touched for this many days are removed", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "30", "integer" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Type",
                schema: "catalog",
                table: "StockMovements",
                sql: "\"Type\" IN ('restock', 'sale', 'sale_cancelled', 'adjustment', 'expired', 'returned')");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CustomerId_ClientRequestId",
                schema: "sales",
                table: "Orders",
                columns: new[] { "CustomerId", "ClientRequestId" },
                unique: true,
                filter: "\"ClientRequestId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CartItems_ProductId_HeldUntil",
                schema: "sales",
                table: "CartItems",
                columns: new[] { "ProductId", "HeldUntil" })
                .Annotation("Npgsql:IndexInclude", new[] { "CustomerId", "Quantity" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_CartItems_Hold",
                schema: "sales",
                table: "CartItems",
                sql: "(\"HeldSince\" IS NULL) = (\"HeldUntil\" IS NULL)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_StockMovements_Type",
                schema: "catalog",
                table: "StockMovements");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CustomerId_ClientRequestId",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_CartItems_ProductId_HeldUntil",
                schema: "sales",
                table: "CartItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_CartItems_Hold",
                schema: "sales",
                table: "CartItems");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Cart.CheckoutHoldMinutes");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Cart.HoldMinutes");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Cart.KeepDays");

            migrationBuilder.DropColumn(
                name: "ClientRequestId",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "HeldSince",
                schema: "sales",
                table: "CartItems");

            migrationBuilder.DropColumn(
                name: "HeldUntil",
                schema: "sales",
                table: "CartItems");

            migrationBuilder.DropColumn(
                name: "PriceWhenAdded",
                schema: "sales",
                table: "CartItems");

            migrationBuilder.AddCheckConstraint(
                name: "CK_StockMovements_Type",
                schema: "catalog",
                table: "StockMovements",
                sql: "\"Type\" IN ('restock', 'sale', 'sale_cancelled', 'adjustment', 'expired')");

            migrationBuilder.CreateIndex(
                name: "IX_CartItems_ProductId",
                schema: "sales",
                table: "CartItems",
                column: "ProductId");
        }
    }
}
