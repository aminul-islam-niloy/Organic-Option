using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PerformanceIndexes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "IX_Products_CreatedDateTime_Id",
                schema: "catalog",
                table: "Products",
                columns: new[] { "CreatedDateTime", "Id" },
                descending: new[] { true, false },
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_DeliveredAt_Delivered",
                schema: "sales",
                table: "Orders",
                column: "DeliveredAt",
                filter: "\"Status\" = 'delivered' AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_PlacedAt_Id",
                schema: "sales",
                table: "Orders",
                columns: new[] { "PlacedAt", "Id" },
                descending: new[] { true, false },
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "TRGM_Orders_OrderNo",
                schema: "sales",
                table: "Orders",
                column: "OrderNo")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "TRGM_Orders_RecipientName",
                schema: "sales",
                table: "Orders",
                column: "RecipientName")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });

            migrationBuilder.CreateIndex(
                name: "TRGM_Orders_RecipientPhone",
                schema: "sales",
                table: "Orders",
                column: "RecipientPhone")
                .Annotation("Npgsql:IndexMethod", "gin")
                .Annotation("Npgsql:IndexOperators", new[] { "gin_trgm_ops" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Products_CreatedDateTime_Id",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Orders_DeliveredAt_Delivered",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_PlacedAt_Id",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "TRGM_Orders_OrderNo",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "TRGM_Orders_RecipientName",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "TRGM_Orders_RecipientPhone",
                schema: "sales",
                table: "Orders");
        }
    }
}
