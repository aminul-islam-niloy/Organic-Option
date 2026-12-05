using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ShopAcceptanceAndBags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AcceptedAt",
                schema: "sales",
                table: "ShopOrders",
                type: "timestamp with time zone",
                nullable: true);

            // Orders from before shop acceptance (BR-37) count as accepted, so the new expiry job does not cancel them.
            migrationBuilder.Sql(@"UPDATE sales.""ShopOrders"" SET ""Status"" = 'preparing', ""AcceptedAt"" = ""CreatedDateTime"" WHERE ""Status"" = 'pending';");

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Dispatch.BagLargeMaxKg", "Heaviest order (kg) a large bag carries; heavier needs a container", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "20", "decimal" },
                    { "Dispatch.BagMediumMaxKg", "Heaviest order (kg) a medium bag carries", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "8", "decimal" },
                    { "Dispatch.LoadKgPerDozen", "Weight assumed per dozen when estimating an order's load (kg)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "0.75", "decimal" },
                    { "Dispatch.LoadKgPerPiece", "Weight assumed per piece when estimating an order's load (kg)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "0.5", "decimal" },
                    { "Shop.AcceptTimeoutMinutes", "Minutes a shop has to accept a new order before it is cancelled", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "10", "integer" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.BagLargeMaxKg");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.BagMediumMaxKg");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.LoadKgPerDozen");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.LoadKgPerPiece");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Shop.AcceptTimeoutMinutes");

            migrationBuilder.DropColumn(
                name: "AcceptedAt",
                schema: "sales",
                table: "ShopOrders");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended')");
        }
    }
}
