using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ReturnsCertificatesComments : Migration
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

            migrationBuilder.AddColumn<Guid>(
                name: "ApprovedBy",
                schema: "finance",
                table: "WithdrawalRequests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "HeldAt",
                schema: "finance",
                table: "WithdrawalRequests",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                schema: "finance",
                table: "WithdrawalRequests",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<string>(
                name: "BannerUrl",
                schema: "catalog",
                table: "SaleCampaigns",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ShopRemindedAt",
                schema: "sales",
                table: "OrderComplaints",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "FailedTripPay",
                schema: "delivery",
                table: "Deliveries",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PickupRemindedAt",
                schema: "delivery",
                table: "Deliveries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SlowToldAt",
                schema: "delivery",
                table: "Deliveries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "BlogComments",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    BlogId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    FlaggedTerms = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlogComments", x => x.Id);
                    table.CheckConstraint("CK_BlogComments_Status", "\"Status\" IN ('waiting', 'shown', 'hidden')");
                    table.ForeignKey(
                        name: "FK_BlogComments_BlogComments_ParentId",
                        column: x => x.ParentId,
                        principalSchema: "content",
                        principalTable: "BlogComments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BlogComments_BlogPosts_BlogId",
                        column: x => x.BlogId,
                        principalSchema: "content",
                        principalTable: "BlogPosts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_BlogComments_UserProfiles_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Certificates",
                schema: "catalog",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    Title = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    Issuer = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    Number = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ValidUntil = table.Column<DateOnly>(type: "date", nullable: true),
                    FileUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LinkUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ReviewNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Certificates", x => x.Id);
                    table.CheckConstraint("CK_Certificates_Status", "\"Status\" IN ('pending', 'approved', 'rejected')");
                    table.ForeignKey(
                        name: "FK_Certificates_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "catalog",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Certificates_Shops_ShopId",
                        column: x => x.ShopId,
                        principalSchema: "shop",
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GoodsReturns",
                schema: "delivery",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    ComplaintId = table.Column<Guid>(type: "uuid", nullable: true),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Way = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RiderId = table.Column<Guid>(type: "uuid", nullable: true),
                    RiderPay = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    AssignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PickedUpAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RestockWhenBack = table.Column<bool>(type: "boolean", nullable: false),
                    CanBeSold = table.Column<bool>(type: "boolean", nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RemindedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoodsReturns", x => x.Id);
                    table.CheckConstraint("CK_GoodsReturns_Kind", "\"Kind\" IN ('customer_return', 'not_delivered')");
                    table.CheckConstraint("CK_GoodsReturns_Status", "\"Status\" IN ('waiting_for_rider', 'to_fetch', 'on_the_way', 'back_in_shop', 'cancelled')");
                    table.CheckConstraint("CK_GoodsReturns_Way", "\"Way\" IN ('rider', 'customer', 'shop')");
                    table.ForeignKey(
                        name: "FK_GoodsReturns_OrderComplaints_ComplaintId",
                        column: x => x.ComplaintId,
                        principalSchema: "sales",
                        principalTable: "OrderComplaints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GoodsReturns_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GoodsReturns_RiderProfiles_RiderId",
                        column: x => x.RiderId,
                        principalSchema: "delivery",
                        principalTable: "RiderProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GoodsReturns_ShopOrders_ShopOrderId",
                        column: x => x.ShopOrderId,
                        principalSchema: "sales",
                        principalTable: "ShopOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_GoodsReturns_Shops_ShopId",
                        column: x => x.ShopId,
                        principalSchema: "shop",
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ProfileChanges",
                schema: "identity",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Party = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    NationalId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    DrivingLicenseNo = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                    VehicleType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ReviewedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    ReviewedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RejectionReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProfileChanges", x => x.Id);
                    table.CheckConstraint("CK_ProfileChanges_Party", "\"Party\" IN ('farmer', 'rider')");
                    table.CheckConstraint("CK_ProfileChanges_Status", "\"Status\" IN ('pending', 'approved', 'rejected', 'suspended')");
                    table.CheckConstraint("CK_ProfileChanges_VehicleType", "\"VehicleType\" IN ('bicycle', 'motorcycle', 'van', 'truck', 'car', 'boat', 'other')");
                    table.ForeignKey(
                        name: "FK_ProfileChanges_UserProfiles_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Commission.FarmerPercent",
                column: "Value",
                value: "5");

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Commission.RiderSharePercent",
                column: "Value",
                value: "80");

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Shop.AcceptTimeoutMinutes",
                column: "Value",
                value: "30");

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Dispatch.PickupReminderMinutes", "Minutes after which a rider who has not picked the goods up is reminded (0 = never)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "20", "integer" },
                    { "Dispatch.SlowAlertMinutes", "Minutes after which the admins are told that a rider has not picked the goods up (0 = never)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "40", "integer" },
                    { "Rider.FailedTripPercent", "Part of the rider's earning for a trip that ended without a delivery and was not the rider's fault (%)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "50", "decimal" },
                    { "Withdrawal.SecondAdminFrom", "From this amount (BDT) another admin than the one who approved marks a payout as paid (0 = never)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "5000", "decimal" },
                    { "Work.ReminderHours", "Hours after which waiting work is reported to the admins again (0 = never)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "24", "integer" }
                });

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

            migrationBuilder.CreateIndex(
                name: "IX_BlogComments_BlogId_CreatedDateTime",
                schema: "content",
                table: "BlogComments",
                columns: new[] { "BlogId", "CreatedDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_BlogComments_ParentId",
                schema: "content",
                table: "BlogComments",
                column: "ParentId");

            migrationBuilder.CreateIndex(
                name: "IX_BlogComments_Status_CreatedDateTime",
                schema: "content",
                table: "BlogComments",
                columns: new[] { "Status", "CreatedDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_BlogComments_UserId",
                schema: "content",
                table: "BlogComments",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_Certificates_ProductId",
                schema: "catalog",
                table: "Certificates",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_Certificates_ShopId_Status",
                schema: "catalog",
                table: "Certificates",
                columns: new[] { "ShopId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_Certificates_Status_CreatedDateTime",
                schema: "catalog",
                table: "Certificates",
                columns: new[] { "Status", "CreatedDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReturns_ComplaintId",
                schema: "delivery",
                table: "GoodsReturns",
                column: "ComplaintId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReturns_OrderId",
                schema: "delivery",
                table: "GoodsReturns",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReturns_RiderId_Status",
                schema: "delivery",
                table: "GoodsReturns",
                columns: new[] { "RiderId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReturns_ShopId_Status",
                schema: "delivery",
                table: "GoodsReturns",
                columns: new[] { "ShopId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_GoodsReturns_Status_CreatedDateTime",
                schema: "delivery",
                table: "GoodsReturns",
                columns: new[] { "Status", "CreatedDateTime" });

            migrationBuilder.CreateIndex(
                name: "UX_GoodsReturns_ShopOrderId_Open",
                schema: "delivery",
                table: "GoodsReturns",
                column: "ShopOrderId",
                unique: true,
                filter: "\"Status\" IN ('waiting_for_rider', 'to_fetch', 'on_the_way')");

            migrationBuilder.CreateIndex(
                name: "IX_ProfileChanges_Status_CreatedDateTime",
                schema: "identity",
                table: "ProfileChanges",
                columns: new[] { "Status", "CreatedDateTime" });

            migrationBuilder.CreateIndex(
                name: "UX_ProfileChanges_UserId_Party_Open",
                schema: "identity",
                table: "ProfileChanges",
                columns: new[] { "UserId", "Party" },
                unique: true,
                filter: "\"Status\" = 'pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BlogComments",
                schema: "content");

            migrationBuilder.DropTable(
                name: "Certificates",
                schema: "catalog");

            migrationBuilder.DropTable(
                name: "GoodsReturns",
                schema: "delivery");

            migrationBuilder.DropTable(
                name: "ProfileChanges",
                schema: "identity");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.PickupReminderMinutes");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.SlowAlertMinutes");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Rider.FailedTripPercent");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Withdrawal.SecondAdminFrom");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Work.ReminderHours");

            migrationBuilder.DropColumn(
                name: "ApprovedBy",
                schema: "finance",
                table: "WithdrawalRequests");

            migrationBuilder.DropColumn(
                name: "HeldAt",
                schema: "finance",
                table: "WithdrawalRequests");

            migrationBuilder.DropColumn(
                name: "xmin",
                schema: "finance",
                table: "WithdrawalRequests");

            migrationBuilder.DropColumn(
                name: "BannerUrl",
                schema: "catalog",
                table: "SaleCampaigns");

            migrationBuilder.DropColumn(
                name: "ShopRemindedAt",
                schema: "sales",
                table: "OrderComplaints");

            migrationBuilder.DropColumn(
                name: "FailedTripPay",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "PickupRemindedAt",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "SlowToldAt",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Commission.FarmerPercent",
                column: "Value",
                value: "0");

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Commission.RiderSharePercent",
                column: "Value",
                value: "100");

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Shop.AcceptTimeoutMinutes",
                column: "Value",
                value: "10");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus', 'cash_kept')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended')");
        }
    }
}
