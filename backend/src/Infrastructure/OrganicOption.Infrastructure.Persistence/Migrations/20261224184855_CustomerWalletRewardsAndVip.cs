using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CustomerWalletRewardsAndVip : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Method",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_Amounts",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_PaymentMethod",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<int>(
                name: "VipMinOrders",
                schema: "shop",
                table: "Shops",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "VipMinSpend",
                schema: "shop",
                table: "Shops",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RewardCheckedAt",
                schema: "sales",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WalletPaid",
                schema: "sales",
                table: "Orders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WalletReturnedAt",
                schema: "sales",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "VipOnly",
                schema: "sales",
                table: "Coupons",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CustomerRewards",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReferralCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    InvitedById = table.Column<Guid>(type: "uuid", nullable: true),
                    InvitedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    InviteRewardedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    InviterBonus = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    FriendBonus = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Stamps = table.Column<int>(type: "integer", nullable: false),
                    StampBonusTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerRewards", x => x.Id);
                    table.CheckConstraint("CK_CustomerRewards_Amounts", "\"InviterBonus\" >= 0 AND \"FriendBonus\" >= 0 AND \"StampBonusTotal\" >= 0 AND \"Stamps\" >= 0");
                    table.CheckConstraint("CK_CustomerRewards_NotSelf", "\"InvitedById\" IS NULL OR \"InvitedById\" <> \"CustomerId\"");
                    table.ForeignKey(
                        name: "FK_CustomerRewards_UserProfiles_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_CustomerRewards_UserProfiles_InvitedById",
                        column: x => x.InvitedById,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ShopVipCustomers",
                schema: "shop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsVip = table.Column<bool>(type: "boolean", nullable: false),
                    Note = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShopVipCustomers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ShopVipCustomers_Shops_ShopId",
                        column: x => x.ShopId,
                        principalSchema: "shop",
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ShopVipCustomers_UserProfiles_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Reward.FriendBonus", "Taka in the wallet of the invited friend after the first order; 0 = off", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "0", "decimal" },
                    { "Reward.InviteMaxPerMonth", "Invitations that give a bonus per customer and month", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "20", "integer" },
                    { "Reward.InviteMinOrder", "Goods in taka the friend's first order needs at least", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "300", "decimal" },
                    { "Reward.InviterBonus", "Taka in the wallet of a customer whose friend made a first order; 0 = off", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "0", "decimal" },
                    { "Reward.StampBonus", "Taka in the wallet for a full card; 0 = off", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "0", "decimal" },
                    { "Reward.StampMinOrder", "Goods in taka an order needs to count on the card", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "200", "decimal" },
                    { "Reward.StampOrders", "Delivered orders that fill the card for frequent orders", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "5", "integer" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Method",
                schema: "sales",
                table: "Payments",
                sql: "\"Method\" IN ('cash_on_delivery', 'card', 'mobile_banking', 'wallet')");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_DeliveredAt_ToReward",
                schema: "sales",
                table: "Orders",
                column: "DeliveredAt",
                filter: "\"Status\" = 'delivered' AND \"RewardCheckedAt\" IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_Amounts",
                schema: "sales",
                table: "Orders",
                sql: "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"DeliveryCharge\" >= 0 AND \"CouponDiscount\" >= 0 AND \"Total\" >= 0 AND \"WalletPaid\" >= 0 AND \"WalletPaid\" <= \"Total\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_PaymentMethod",
                schema: "sales",
                table: "Orders",
                sql: "\"PaymentMethod\" IN ('cash_on_delivery', 'card', 'mobile_banking', 'wallet')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Coupons_VipOnly",
                schema: "sales",
                table: "Coupons",
                sql: "NOT \"VipOnly\" OR \"PaidBy\" = 'shop'");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerRewards_CustomerId",
                schema: "sales",
                table: "CustomerRewards",
                column: "CustomerId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CustomerRewards_InvitedById_InviteRewardedAt",
                schema: "sales",
                table: "CustomerRewards",
                columns: new[] { "InvitedById", "InviteRewardedAt" },
                filter: "\"InvitedById\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CustomerRewards_ReferralCode",
                schema: "sales",
                table: "CustomerRewards",
                column: "ReferralCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShopVipCustomers_CustomerId",
                schema: "shop",
                table: "ShopVipCustomers",
                column: "CustomerId");

            migrationBuilder.CreateIndex(
                name: "IX_ShopVipCustomers_ShopId_CustomerId",
                schema: "shop",
                table: "ShopVipCustomers",
                columns: new[] { "ShopId", "CustomerId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerRewards",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "ShopVipCustomers",
                schema: "shop");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Method",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Orders_DeliveredAt_ToReward",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_Amounts",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_PaymentMethod",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Coupons_VipOnly",
                schema: "sales",
                table: "Coupons");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Reward.FriendBonus");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Reward.InviteMaxPerMonth");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Reward.InviteMinOrder");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Reward.InviterBonus");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Reward.StampBonus");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Reward.StampMinOrder");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Reward.StampOrders");

            migrationBuilder.DropColumn(
                name: "VipMinOrders",
                schema: "shop",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "VipMinSpend",
                schema: "shop",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "RewardCheckedAt",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "WalletPaid",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "WalletReturnedAt",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "VipOnly",
                schema: "sales",
                table: "Coupons");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Method",
                schema: "sales",
                table: "Payments",
                sql: "\"Method\" IN ('cash_on_delivery', 'card', 'mobile_banking')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_Amounts",
                schema: "sales",
                table: "Orders",
                sql: "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"DeliveryCharge\" >= 0 AND \"CouponDiscount\" >= 0 AND \"Total\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_PaymentMethod",
                schema: "sales",
                table: "Orders",
                sql: "\"PaymentMethod\" IN ('cash_on_delivery', 'card', 'mobile_banking')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop')");
        }
    }
}
