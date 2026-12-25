using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class DeliverySlotsAndPreOrder : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<DateOnly>(
                name: "AvailableFrom",
                schema: "catalog",
                table: "Products",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DispatchFrom",
                schema: "sales",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PackReminderAt",
                schema: "sales",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SlotEnd",
                schema: "sales",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "SlotSaving",
                schema: "sales",
                table: "Orders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SlotStart",
                schema: "sales",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "DeliverySlots",
                schema: "delivery",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    StartTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    EndTime = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    MaxOrders = table.Column<int>(type: "integer", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliverySlots", x => x.Id);
                    table.CheckConstraint("CK_DeliverySlots_Times", "\"EndTime\" > \"StartTime\" AND (\"MaxOrders\" IS NULL OR \"MaxOrders\" > 0)");
                });

            migrationBuilder.InsertData(
                schema: "delivery",
                table: "DeliverySlots",
                columns: new[] { "Id", "CreatedBy", "CreatedDateTime", "EndTime", "IsActive", "LastModifiedBy", "LastModifiedDateTime", "MaxOrders", "StartTime" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0009-000000000001"), "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new TimeOnly(11, 0, 0), true, null, null, null, new TimeOnly(8, 0, 0) },
                    { new Guid("00000000-0000-0000-0009-000000000002"), "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new TimeOnly(14, 0, 0), true, null, null, null, new TimeOnly(11, 0, 0) },
                    { new Guid("00000000-0000-0000-0009-000000000003"), "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new TimeOnly(18, 0, 0), true, null, null, null, new TimeOnly(15, 0, 0) },
                    { new Guid("00000000-0000-0000-0009-000000000004"), "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), new TimeOnly(21, 0, 0), true, null, null, null, new TimeOnly(18, 0, 0) }
                });

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Delivery.SlotDaysAhead", "Delivery times are offered until this many days ahead", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "3", "integer" },
                    { "Delivery.SlotDiscountPercent", "Percent off the delivery charge when the customer chooses a delivery time", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "20", "decimal" },
                    { "Delivery.SlotDispatchMinutes", "Packing and the rider search start this many minutes before the delivery time", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "60", "integer" },
                    { "Delivery.SlotLeadMinutes", "A delivery time can be chosen until this many minutes before it begins", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "120", "integer" },
                    { "Order.PreOrderMaxDays", "A product can be offered for pre-order at most this many days before it is ready", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "30", "integer" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Orders_DispatchFrom_ToPack",
                schema: "sales",
                table: "Orders",
                column: "DispatchFrom",
                filter: "\"DispatchFrom\" IS NOT NULL AND \"PackReminderAt\" IS NULL AND \"Status\" = 'placed'");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_SlotStart",
                schema: "sales",
                table: "Orders",
                column: "SlotStart",
                filter: "\"SlotStart\" IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop')");

            migrationBuilder.CreateIndex(
                name: "IX_DeliverySlots_StartTime_EndTime",
                schema: "delivery",
                table: "DeliverySlots",
                columns: new[] { "StartTime", "EndTime" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeliverySlots",
                schema: "delivery");

            migrationBuilder.DropIndex(
                name: "IX_Orders_DispatchFrom_ToPack",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_SlotStart",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.SlotDaysAhead");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.SlotDiscountPercent");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.SlotDispatchMinutes");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.SlotLeadMinutes");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Order.PreOrderMaxDays");

            migrationBuilder.DropColumn(
                name: "AvailableFrom",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "DispatchFrom",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PackReminderAt",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "SlotEnd",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "SlotSaving",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "SlotStart",
                schema: "sales",
                table: "Orders");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled')");
        }
    }
}
