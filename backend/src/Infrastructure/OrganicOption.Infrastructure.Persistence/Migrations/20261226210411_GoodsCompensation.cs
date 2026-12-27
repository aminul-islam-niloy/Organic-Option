using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GoodsCompensation : Migration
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

            migrationBuilder.DropCheckConstraint(
                name: "CK_GoodsReturns_Status",
                schema: "delivery",
                table: "GoodsReturns");

            migrationBuilder.AddColumn<string>(
                name: "RiderReason",
                schema: "delivery",
                table: "GoodsReturns",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "GoodsCompensations",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    GoodsReturnId = table.Column<Guid>(type: "uuid", nullable: false),
                    Proposed = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DecidedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsCompensations", x => x.Id);
                    table.CheckConstraint("CK_GoodsCompensations_Amount", "\"Amount\" >= 0 AND \"Amount\" <= \"Proposed\"");
                    table.ForeignKey(
                        name: "FK_GoodsCompensations_GoodsReturns_GoodsReturnId",
                        column: x => x.GoodsReturnId,
                        principalSchema: "delivery",
                        principalTable: "GoodsReturns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus', 'cash_kept', 'trip_pay', 'goods_compensation')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended', 'return_trip_new', 'return_trip_assigned', 'goods_coming_back', 'goods_back', 'failed_trip_paid', 'pickup_reminder', 'rider_too_slow', 'order_taken_back', 'work_waiting', 'complaint_to_answer', 'certificate_to_check', 'certificate_approved', 'certificate_rejected', 'profile_change_to_check', 'profile_change_approved', 'profile_change_rejected', 'deliver_again', 'goods_to_confirm', 'comment_new', 'comment_answered', 'goods_loss_paid')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GoodsReturns_RiderReason",
                schema: "delivery",
                table: "GoodsReturns",
                sql: "\"RiderReason\" IN ('accident', 'wrong_product', 'items_lost')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GoodsReturns_Status",
                schema: "delivery",
                table: "GoodsReturns",
                sql: "\"Status\" IN ('waiting_for_rider', 'to_fetch', 'on_the_way', 'back_in_shop', 'cancelled', 'lost')");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsCompensations_GoodsReturnId",
                schema: "finance",
                table: "GoodsCompensations",
                column: "GoodsReturnId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GoodsCompensations",
                schema: "finance");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GoodsReturns_RiderReason",
                schema: "delivery",
                table: "GoodsReturns");

            migrationBuilder.DropCheckConstraint(
                name: "CK_GoodsReturns_Status",
                schema: "delivery",
                table: "GoodsReturns");

            migrationBuilder.DropColumn(
                name: "RiderReason",
                schema: "delivery",
                table: "GoodsReturns");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus', 'cash_kept', 'trip_pay')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended', 'return_trip_new', 'return_trip_assigned', 'goods_coming_back', 'goods_back', 'failed_trip_paid', 'pickup_reminder', 'rider_too_slow', 'order_taken_back', 'work_waiting', 'complaint_to_answer', 'certificate_to_check', 'certificate_approved', 'certificate_rejected', 'profile_change_to_check', 'profile_change_approved', 'profile_change_rejected', 'deliver_again', 'goods_to_confirm', 'comment_new', 'comment_answered')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_GoodsReturns_Status",
                schema: "delivery",
                table: "GoodsReturns",
                sql: "\"Status\" IN ('waiting_for_rider', 'to_fetch', 'on_the_way', 'back_in_shop', 'cancelled')");
        }
    }
}
