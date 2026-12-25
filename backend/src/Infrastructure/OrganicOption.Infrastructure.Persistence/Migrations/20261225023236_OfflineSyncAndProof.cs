using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OfflineSyncAndProof : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.RequireOtp");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "CustomerReceivedAt",
                schema: "sales",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeliveryReportedAt",
                schema: "sales",
                table: "Orders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsSameWay",
                schema: "delivery",
                table: "DeliveryOffers",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "MetersFromWay",
                schema: "delivery",
                table: "DeliveryOffers",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RiderCode",
                schema: "delivery",
                table: "Deliveries",
                type: "character varying(6)",
                maxLength: 6,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WrongCodeAt",
                schema: "delivery",
                table: "Deliveries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WrongCodes",
                schema: "delivery",
                table: "Deliveries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "WrongRiderCodeAt",
                schema: "delivery",
                table: "Deliveries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "WrongRiderCodes",
                schema: "delivery",
                table: "Deliveries",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "DeliveryProofs",
                schema: "delivery",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeliveryId = table.Column<Guid>(type: "uuid", nullable: false),
                    RiderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Stage = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    OperationId = table.Column<Guid>(type: "uuid", nullable: true),
                    HappenedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConfirmedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ByCustomer = table.Column<bool>(type: "boolean", nullable: false),
                    Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CodeWasRight = table.Column<bool>(type: "boolean", nullable: false),
                    CashCollected = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    Location = table.Column<Point>(type: "geography (point, 4326)", nullable: true),
                    HasPhoto = table.Column<bool>(type: "boolean", nullable: false),
                    PhotoUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PhotoAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    PhotoDeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CheckReason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CheckedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CheckedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    CheckNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DeliveryProofs", x => x.Id);
                    table.CheckConstraint("CK_DeliveryProofs_CheckReason", "\"CheckReason\" IN ('photo_only', 'wrong_code', 'order_cancelled', 'other_rider', 'delivery_closed')");
                    table.CheckConstraint("CK_DeliveryProofs_Stage", "\"Stage\" IN ('pickup', 'hand_over')");
                    table.ForeignKey(
                        name: "FK_DeliveryProofs_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_DeliveryProofs_RiderProfiles_RiderId",
                        column: x => x.RiderId,
                        principalSchema: "delivery",
                        principalTable: "RiderProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PastDeliveries",
                schema: "delivery",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    RiderId = table.Column<Guid>(type: "uuid", nullable: false),
                    EndedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PastDeliveries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PastDeliveries_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PastDeliveries_RiderProfiles_RiderId",
                        column: x => x.RiderId,
                        principalSchema: "delivery",
                        principalTable: "RiderProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SyncOperations",
                schema: "identity",
                columns: table => new
                {
                    OperationId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeviceId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReceivedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Current = table.Column<string>(type: "jsonb", nullable: true),
                    PhotoHashes = table.Column<string[]>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncOperations", x => x.OperationId);
                    table.CheckConstraint("CK_SyncOperations_Kind", "\"Kind\" IN ('product_create', 'product_update', 'product_stock', 'product_delete', 'pickup_confirm', 'delivery_confirm', 'delivery_failed', 'order_received')");
                    table.CheckConstraint("CK_SyncOperations_Status", "\"Status\" IN ('applied', 'already_applied', 'conflict', 'rejected')");
                    table.ForeignKey(
                        name: "FK_SyncOperations_UserProfiles_UserId",
                        column: x => x.UserId,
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
                    { "Delivery.ProofKeepDays", "Days the photos of a hand-over are kept", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "30", "integer" },
                    { "Delivery.ProofMode", "What a rider needs to confirm a delivery: code_or_photo (the customer's code or a photo of the goods at the door), code (only the code) or none", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "code_or_photo", "string" },
                    { "Dispatch.BatchPickupKm", "Another order also fits when its shop is at most this many km from a pickup the rider still has in front", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "1", "decimal" },
                    { "Dispatch.SameWaySeconds", "Seconds a waiting order is offered first to a rider who is already on this way (0 = off)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "20", "integer" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused')");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryProofs_DeliveryId_Stage",
                schema: "delivery",
                table: "DeliveryProofs",
                columns: new[] { "DeliveryId", "Stage" });

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryProofs_OperationId",
                schema: "delivery",
                table: "DeliveryProofs",
                column: "OperationId",
                unique: true,
                filter: "\"OperationId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryProofs_OrderId",
                schema: "delivery",
                table: "DeliveryProofs",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryProofs_OrderId_ToCheck",
                schema: "delivery",
                table: "DeliveryProofs",
                column: "OrderId",
                filter: "\"CheckReason\" IS NOT NULL AND \"CheckedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryProofs_ReceivedAt",
                schema: "delivery",
                table: "DeliveryProofs",
                column: "ReceivedAt",
                filter: "\"PhotoUrl\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryProofs_RiderId",
                schema: "delivery",
                table: "DeliveryProofs",
                column: "RiderId");

            migrationBuilder.CreateIndex(
                name: "IX_PastDeliveries_OrderId",
                schema: "delivery",
                table: "PastDeliveries",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_PastDeliveries_RiderId",
                schema: "delivery",
                table: "PastDeliveries",
                column: "RiderId");

            migrationBuilder.CreateIndex(
                name: "BRIN_SyncOperations_ReceivedAt",
                schema: "identity",
                table: "SyncOperations",
                column: "ReceivedAt")
                .Annotation("Npgsql:IndexMethod", "brin");

            migrationBuilder.CreateIndex(
                name: "IX_SyncOperations_UserId_ReceivedAt",
                schema: "identity",
                table: "SyncOperations",
                columns: new[] { "UserId", "ReceivedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DeliveryProofs",
                schema: "delivery");

            migrationBuilder.DropTable(
                name: "PastDeliveries",
                schema: "delivery");

            migrationBuilder.DropTable(
                name: "SyncOperations",
                schema: "identity");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.ProofKeepDays");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.ProofMode");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.BatchPickupKm");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Dispatch.SameWaySeconds");

            migrationBuilder.DropColumn(
                name: "CustomerReceivedAt",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "DeliveryReportedAt",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "IsSameWay",
                schema: "delivery",
                table: "DeliveryOffers");

            migrationBuilder.DropColumn(
                name: "MetersFromWay",
                schema: "delivery",
                table: "DeliveryOffers");

            migrationBuilder.DropColumn(
                name: "RiderCode",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "WrongCodeAt",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "WrongCodes",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "WrongRiderCodeAt",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "WrongRiderCodes",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[] { "Delivery.RequireOtp", "Rider must enter the customer's delivery OTP", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "false", "boolean" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'payment_risky', 'refund_refused')");
        }
    }
}
