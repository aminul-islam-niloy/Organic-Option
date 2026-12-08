using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ColdChainAndFreshness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "HandOverBy",
                schema: "sales",
                table: "ShopOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "HandOverReminderAt",
                schema: "sales",
                table: "ShopOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "HasColdBox",
                schema: "delivery",
                table: "RiderShifts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "HasColdBox",
                schema: "delivery",
                table: "RiderProfiles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<decimal>(
                name: "LoadKg",
                schema: "sales",
                table: "Orders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NeedsColdBox",
                schema: "sales",
                table: "Orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "RequiredBag",
                schema: "sales",
                table: "Orders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Dispatch.ColdBoxMinDistanceKm", "Cold goods travelling further than this (km, shop to customer) need a rider with a cold box", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "5", "decimal" },
                    { "Dispatch.ColdBoxSparePenaltyKm", "Cold-box riders count this many km further away for orders without cold goods (keeps them free)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1.5", "decimal" },
                    { "Shop.FreshHandOverMinutes", "Minutes after accepting an order with fresh / cold goods by which the shop hands it over", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "45", "integer" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ShopOrders_HandOverBy_Open",
                schema: "sales",
                table: "ShopOrders",
                column: "HandOverBy",
                filter: "\"HandOverBy\" IS NOT NULL AND \"HandOverReminderAt\" IS NULL AND \"ReleasedAt\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_RequiredBag",
                schema: "sales",
                table: "Orders",
                sql: "\"RequiredBag\" IN ('medium', 'large', 'container')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended')");

            migrationBuilder.CreateIndex(
                name: "UX_DeliveryOffers_RiderId_Pending",
                schema: "delivery",
                table: "DeliveryOffers",
                column: "RiderId",
                unique: true,
                filter: "\"Status\" = 'pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ShopOrders_HandOverBy_Open",
                schema: "sales",
                table: "ShopOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_RequiredBag",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "UX_DeliveryOffers_RiderId_Pending",
                schema: "delivery",
                table: "DeliveryOffers");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.ColdBoxMinDistanceKm");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.ColdBoxSparePenaltyKm");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Shop.FreshHandOverMinutes");

            migrationBuilder.DropColumn(
                name: "HandOverBy",
                schema: "sales",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "HandOverReminderAt",
                schema: "sales",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "HasColdBox",
                schema: "delivery",
                table: "RiderShifts");

            migrationBuilder.DropColumn(
                name: "HasColdBox",
                schema: "delivery",
                table: "RiderProfiles");

            migrationBuilder.DropColumn(
                name: "LoadKg",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "NeedsColdBox",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "RequiredBag",
                schema: "sales",
                table: "Orders");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended')");
        }
    }
}
