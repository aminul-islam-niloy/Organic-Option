using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GatewayRefunds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AskedAt",
                schema: "sales",
                table: "Payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRisky",
                schema: "sales",
                table: "Payments",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "PaidTwice",
                schema: "sales",
                table: "PaymentOrders",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RefundAskedAt",
                schema: "sales",
                table: "PaymentOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RefundRequestedAt",
                schema: "sales",
                table: "PaymentOrders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RefundRequestedById",
                schema: "sales",
                table: "PaymentOrders",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RefundStep",
                schema: "sales",
                table: "PaymentOrders",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ToAsk",
                schema: "sales",
                table: "Payments",
                column: "CreatedDateTime",
                filter: "\"Provider\" = 'ssl_commerz' AND \"Status\" IN ('pending', 'failed', 'cancelled')");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentOrders_RefundsOnTheirWay",
                schema: "sales",
                table: "PaymentOrders",
                column: "RefundAskedAt",
                filter: "\"RefundStep\" = 'processing' AND \"RefundedAt\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_PaymentOrders_RefundStep",
                schema: "sales",
                table: "PaymentOrders",
                sql: "\"RefundStep\" IN ('sent', 'processing', 'refused')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'payment_risky', 'refund_refused')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Payments_ToAsk",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_PaymentOrders_RefundsOnTheirWay",
                schema: "sales",
                table: "PaymentOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PaymentOrders_RefundStep",
                schema: "sales",
                table: "PaymentOrders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "AskedAt",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "IsRisky",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "PaidTwice",
                schema: "sales",
                table: "PaymentOrders");

            migrationBuilder.DropColumn(
                name: "RefundAskedAt",
                schema: "sales",
                table: "PaymentOrders");

            migrationBuilder.DropColumn(
                name: "RefundRequestedAt",
                schema: "sales",
                table: "PaymentOrders");

            migrationBuilder.DropColumn(
                name: "RefundRequestedById",
                schema: "sales",
                table: "PaymentOrders");

            migrationBuilder.DropColumn(
                name: "RefundStep",
                schema: "sales",
                table: "PaymentOrders");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered')");
        }
    }
}
