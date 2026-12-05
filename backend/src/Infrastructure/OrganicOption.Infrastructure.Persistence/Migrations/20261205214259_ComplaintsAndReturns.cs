using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ComplaintsAndReturns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Wallets_OwnerType",
                schema: "finance",
                table: "Wallets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<bool>(
                name: "IsReturnable",
                schema: "catalog",
                table: "ProductCategories",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "OrderComplaints",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopOrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Reason = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ClaimAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ShopAnswer = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    ShopNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ShopAnsweredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Fault = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    RefundAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ShopAction = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    FineAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ReturnCharge = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DecisionNote = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    DecidedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "text", nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderComplaints", x => x.Id);
                    table.CheckConstraint("CK_OrderComplaints_Fault", "\"Fault\" IN ('platform', 'shop', 'rider', 'customer')");
                    table.CheckConstraint("CK_OrderComplaints_Kind", "\"Kind\" IN ('complaint', 'return')");
                    table.CheckConstraint("CK_OrderComplaints_Reason", "\"Reason\" IN ('damaged', 'not_fresh', 'wrong_item', 'missing_item', 'short_weight', 'other')");
                    table.CheckConstraint("CK_OrderComplaints_ShopAction", "\"ShopAction\" IN ('none', 'warning', 'fine')");
                    table.CheckConstraint("CK_OrderComplaints_ShopAnswer", "\"ShopAnswer\" IN ('accepted', 'disputed')");
                    table.CheckConstraint("CK_OrderComplaints_Status", "\"Status\" IN ('open', 'shop_answered', 'awaiting_return', 'resolved', 'rejected')");
                    table.ForeignKey(
                        name: "FK_OrderComplaints_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderComplaints_ShopOrders_ShopOrderId",
                        column: x => x.ShopOrderId,
                        principalSchema: "sales",
                        principalTable: "ShopOrders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderComplaintItems",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ComplaintId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderComplaintItems", x => x.Id);
                    table.CheckConstraint("CK_OrderComplaintItems_Quantity", "\"Quantity\" > 0");
                    table.ForeignKey(
                        name: "FK_OrderComplaintItems_OrderComplaints_ComplaintId",
                        column: x => x.ComplaintId,
                        principalSchema: "sales",
                        principalTable: "OrderComplaints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderComplaintItems_OrderItems_OrderItemId",
                        column: x => x.OrderItemId,
                        principalSchema: "sales",
                        principalTable: "OrderItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderComplaintPhotos",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ComplaintId = table.Column<Guid>(type: "uuid", nullable: false),
                    Url = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderComplaintPhotos", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderComplaintPhotos_OrderComplaints_ComplaintId",
                        column: x => x.ComplaintId,
                        principalSchema: "sales",
                        principalTable: "OrderComplaints",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Complaint.FinesBeforeSuspension", "Fines within the fine window that suspend a shop (0 = never)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "3", "integer" },
                    { "Complaint.FineWindowDays", "Days counted for the fines that suspend a shop", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "90", "integer" },
                    { "Complaint.WindowHours", "Hours after delivery a complaint or return can be filed", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "24", "integer" }
                });

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000001"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000002"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000003"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000004"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000005"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000006"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000007"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000008"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000009"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000010"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000011"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.UpdateData(
                schema: "catalog",
                table: "ProductCategories",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0001-000000000012"),
                column: "IsReturnable",
                value: false);

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Wallets_OwnerType",
                schema: "finance",
                table: "Wallets",
                sql: "\"OwnerType\" IN ('farmer', 'rider', 'platform', 'customer')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended')");

            migrationBuilder.CreateIndex(
                name: "IX_OrderComplaintItems_ComplaintId",
                schema: "sales",
                table: "OrderComplaintItems",
                column: "ComplaintId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderComplaintItems_OrderItemId",
                schema: "sales",
                table: "OrderComplaintItems",
                column: "OrderItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderComplaintPhotos_ComplaintId",
                schema: "sales",
                table: "OrderComplaintPhotos",
                column: "ComplaintId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderComplaints_CustomerId_CreatedDateTime",
                schema: "sales",
                table: "OrderComplaints",
                columns: new[] { "CustomerId", "CreatedDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderComplaints_OrderId",
                schema: "sales",
                table: "OrderComplaints",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderComplaints_ShopId_Status",
                schema: "sales",
                table: "OrderComplaints",
                columns: new[] { "ShopId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderComplaints_Status_CreatedDateTime",
                schema: "sales",
                table: "OrderComplaints",
                columns: new[] { "Status", "CreatedDateTime" });

            migrationBuilder.CreateIndex(
                name: "UX_OrderComplaints_ShopOrderId_Open",
                schema: "sales",
                table: "OrderComplaints",
                column: "ShopOrderId",
                unique: true,
                filter: "\"Status\" IN ('open', 'shop_answered', 'awaiting_return')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OrderComplaintItems",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "OrderComplaintPhotos",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "OrderComplaints",
                schema: "sales");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Wallets_OwnerType",
                schema: "finance",
                table: "Wallets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Complaint.FinesBeforeSuspension");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Complaint.FineWindowDays");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Complaint.WindowHours");

            migrationBuilder.DropColumn(
                name: "IsReturnable",
                schema: "catalog",
                table: "ProductCategories");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Wallets_OwnerType",
                schema: "finance",
                table: "Wallets",
                sql: "\"OwnerType\" IN ('farmer', 'rider', 'platform')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended')");
        }
    }
}
