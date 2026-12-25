using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RequestTimeHubShopDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<decimal>(
                name: "DeliveryEarning",
                schema: "sales",
                table: "ShopOrders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WrongCodeAt",
                schema: "sales",
                table: "ShopOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WrongCodes",
                schema: "sales",
                table: "ShopOrders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "DeliveredByShop",
                schema: "sales",
                table: "Orders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "HubId",
                schema: "sales",
                table: "OrderRequests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "OrderDirectly",
                schema: "sales",
                table: "OrderRequests",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SlotEnd",
                schema: "sales",
                table: "OrderRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SlotStart",
                schema: "sales",
                table: "OrderRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryWay",
                schema: "sales",
                table: "OrderRequestQuotes",
                type: "character varying(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "rider_picks_up");

            migrationBuilder.AddColumn<decimal>(
                name: "SlotSaving",
                schema: "sales",
                table: "OrderRequestQuotes",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[] { "Delivery.ShopCanDeliver", "A shop may bring an order itself instead of giving it to a rider", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "true", "boolean" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus', 'cash_kept')");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequests_HubId",
                schema: "sales",
                table: "OrderRequests",
                column: "HubId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderRequests_Asked",
                schema: "sales",
                table: "OrderRequests",
                sql: "(\"ShopId\" IS NULL OR \"HubId\" IS NULL) AND (NOT \"OrderDirectly\" OR \"ShopId\" IS NOT NULL) AND (\"SlotStart\" IS NULL) = (\"SlotEnd\" IS NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrderRequestQuotes_DeliveryWay",
                schema: "sales",
                table: "OrderRequestQuotes",
                sql: "\"DeliveryWay\" IN ('rider_picks_up', 'bring_to_hub', 'shop_delivers')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered')");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderRequests_Hubs_HubId",
                schema: "sales",
                table: "OrderRequests",
                column: "HubId",
                principalSchema: "shop",
                principalTable: "Hubs",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderRequests_Hubs_HubId",
                schema: "sales",
                table: "OrderRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropIndex(
                name: "IX_OrderRequests_HubId",
                schema: "sales",
                table: "OrderRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderRequests_Asked",
                schema: "sales",
                table: "OrderRequests");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrderRequestQuotes_DeliveryWay",
                schema: "sales",
                table: "OrderRequestQuotes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.ShopCanDeliver");

            migrationBuilder.DropColumn(
                name: "DeliveryEarning",
                schema: "sales",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "WrongCodeAt",
                schema: "sales",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "WrongCodes",
                schema: "sales",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "DeliveredByShop",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "HubId",
                schema: "sales",
                table: "OrderRequests");

            migrationBuilder.DropColumn(
                name: "OrderDirectly",
                schema: "sales",
                table: "OrderRequests");

            migrationBuilder.DropColumn(
                name: "SlotEnd",
                schema: "sales",
                table: "OrderRequests");

            migrationBuilder.DropColumn(
                name: "SlotStart",
                schema: "sales",
                table: "OrderRequests");

            migrationBuilder.DropColumn(
                name: "DeliveryWay",
                schema: "sales",
                table: "OrderRequestQuotes");

            migrationBuilder.DropColumn(
                name: "SlotSaving",
                schema: "sales",
                table: "OrderRequestQuotes");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub')");
        }
    }
}
