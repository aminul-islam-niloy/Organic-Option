using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ManualMobilePayment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Provider",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_PaymentStatus",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewReminderAt",
                schema: "sales",
                table: "Payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                schema: "sales",
                table: "Payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedById",
                schema: "sales",
                table: "Payments",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SenderNumber",
                schema: "sales",
                table: "Payments",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SubmittedAt",
                schema: "sales",
                table: "Payments",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Payment.BkashAccountKind", "Kind of the bKash account: personal (Send Money) or merchant (Payment)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "personal", "string" },
                    { "Payment.BkashNumber", "bKash number customers send the money to (empty = no bKash)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "", "string" },
                    { "Payment.CheckReminderHours", "Admins are reminded of a bKash payment nobody checked after (hours)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "2", "integer" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ReviewedById",
                schema: "sales",
                table: "Payments",
                column: "ReviewedById");

            migrationBuilder.CreateIndex(
                name: "IX_Payments_ToCheck",
                schema: "sales",
                table: "Payments",
                column: "SubmittedAt",
                filter: "\"SubmittedAt\" IS NOT NULL AND \"Status\" = 'pending'");

            migrationBuilder.CreateIndex(
                name: "UX_Payments_TransactionId",
                schema: "sales",
                table: "Payments",
                column: "ProviderPaymentId",
                unique: true,
                filter: "\"SubmittedAt\" IS NOT NULL AND \"Status\" <> 'failed'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Provider",
                schema: "sales",
                table: "Payments",
                sql: "\"Provider\" IN ('cash', 'stripe', 'ssl_commerz', 'bkash')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_PaymentStatus",
                schema: "sales",
                table: "Orders",
                sql: "\"PaymentStatus\" IN ('unpaid', 'paid', 'refunded', 'failed', 'refund_pending', 'checking')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected')");

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_UserProfiles_ReviewedById",
                schema: "sales",
                table: "Payments",
                column: "ReviewedById",
                principalSchema: "identity",
                principalTable: "UserProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_UserProfiles_ReviewedById",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_ReviewedById",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Payments_ToCheck",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "UX_Payments_TransactionId",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Provider",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_PaymentStatus",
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
                keyValue: "Payment.BkashAccountKind");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Payment.BkashNumber");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Payment.CheckReminderHours");

            migrationBuilder.DropColumn(
                name: "ReviewReminderAt",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "ReviewedById",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "SenderNumber",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "SubmittedAt",
                schema: "sales",
                table: "Payments");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Provider",
                schema: "sales",
                table: "Payments",
                sql: "\"Provider\" IN ('cash', 'stripe', 'ssl_commerz')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_PaymentStatus",
                schema: "sales",
                table: "Orders",
                sql: "\"PaymentStatus\" IN ('unpaid', 'paid', 'refunded', 'failed', 'refund_pending')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus')");
        }
    }
}
