using System;
using Microsoft.EntityFrameworkCore.Migrations;
using NetTopologySuite.Geometries;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class OrderRequestsAndFeaturedShops : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<DateOnly>(
                name: "FeaturedFrom",
                schema: "shop",
                table: "Shops",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FeaturedOrder",
                schema: "shop",
                table: "Shops",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "FeaturedUntil",
                schema: "shop",
                table: "Shops",
                type: "date",
                nullable: true);

            migrationBuilder.AlterColumn<Guid>(
                name: "ProductId",
                schema: "sales",
                table: "OrderItems",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<Guid>(
                name: "CategoryId",
                schema: "sales",
                table: "OrderItems",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrderRequests",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    RequestNo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ClientRequestId = table.Column<Guid>(type: "uuid", nullable: true),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RecipientName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    RecipientPhone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DeliveryLocation = table.Column<Point>(type: "geography (point, 4326)", nullable: false),
                    Note = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    EstimatedSubtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EstimatedDeliveryMin = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    EstimatedDeliveryMax = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CancelReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    AddressLine = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    Area = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    District = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Division = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PostCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Upazila = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderRequests", x => x.Id);
                    table.CheckConstraint("CK_OrderRequests_Status", "\"Status\" IN ('open', 'quoted', 'accepted', 'expired', 'cancelled')");
                    table.ForeignKey(
                        name: "FK_OrderRequests_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderRequests_Shops_ShopId",
                        column: x => x.ShopId,
                        principalSchema: "shop",
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_OrderRequests_UserProfiles_CustomerId",
                        column: x => x.CustomerId,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderRequestItems",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    OrderRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: true),
                    Unit = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 18, scale: 2, nullable: false),
                    ExpectedUnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderRequestItems", x => x.Id);
                    table.CheckConstraint("CK_OrderRequestItems_Unit", "\"Unit\" IN ('item', 'kg', 'gram', 'liter', 'dozen')");
                    table.CheckConstraint("CK_OrderRequestItems_Values", "\"Quantity\" > 0 AND \"ExpectedUnitPrice\" >= 0");
                    table.ForeignKey(
                        name: "FK_OrderRequestItems_OrderRequests_OrderRequestId",
                        column: x => x.OrderRequestId,
                        principalSchema: "sales",
                        principalTable: "OrderRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderRequestItems_ProductCategories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "catalog",
                        principalTable: "ProductCategories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderRequestQuotes",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    OrderRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DeliveryCharge = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DistanceKm = table.Column<double>(type: "double precision", nullable: false),
                    Total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    AnsweredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ValidUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderRequestQuotes", x => x.Id);
                    table.CheckConstraint("CK_OrderRequestQuotes_Amounts", "\"Subtotal\" >= 0 AND \"DeliveryCharge\" >= 0 AND \"Total\" >= 0");
                    table.CheckConstraint("CK_OrderRequestQuotes_Status", "\"Status\" IN ('sent', 'accepted', 'lost', 'expired', 'declined')");
                    table.ForeignKey(
                        name: "FK_OrderRequestQuotes_OrderRequests_OrderRequestId",
                        column: x => x.OrderRequestId,
                        principalSchema: "sales",
                        principalTable: "OrderRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderRequestQuotes_Shops_ShopId",
                        column: x => x.ShopId,
                        principalSchema: "shop",
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OrderRequestQuoteItems",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    QuoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderRequestItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    Quantity = table.Column<decimal>(type: "numeric(12,3)", precision: 18, scale: 2, nullable: false),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LineTotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderRequestQuoteItems", x => x.Id);
                    table.CheckConstraint("CK_OrderRequestQuoteItems_Values", "\"Quantity\" > 0 AND \"UnitPrice\" > 0");
                    table.ForeignKey(
                        name: "FK_OrderRequestQuoteItems_OrderRequestItems_OrderRequestItemId",
                        column: x => x.OrderRequestItemId,
                        principalSchema: "sales",
                        principalTable: "OrderRequestItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderRequestQuoteItems_OrderRequestQuotes_QuoteId",
                        column: x => x.QuoteId,
                        principalSchema: "sales",
                        principalTable: "OrderRequestQuotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OrderRequestQuoteItems_Products_ProductId",
                        column: x => x.ProductId,
                        principalSchema: "catalog",
                        principalTable: "Products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "OrderRequest.MaxLines", "Products in one request order", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "20", "integer" },
                    { "OrderRequest.MaxOpenPerCustomer", "Request orders a customer can have open at the same time", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "3", "integer" },
                    { "OrderRequest.OpenHours", "Hours in which shops can answer a customer's request order", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "24", "integer" },
                    { "OrderRequest.QuoteValidHours", "Hours a shop's offer for a request order can be accepted", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "6", "integer" },
                    { "OrderRequest.RadiusKm", "Shops this many km from the address are asked for a request order", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "7", "decimal" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Shops_FeaturedOrder",
                schema: "shop",
                table: "Shops",
                column: "FeaturedOrder",
                filter: "\"FeaturedFrom\" IS NOT NULL AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OrderItems_CategoryId",
                schema: "sales",
                table: "OrderItems",
                column: "CategoryId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled')");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequestItems_CategoryId",
                schema: "sales",
                table: "OrderRequestItems",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequestItems_OrderRequestId",
                schema: "sales",
                table: "OrderRequestItems",
                column: "OrderRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequestQuoteItems_OrderRequestItemId",
                schema: "sales",
                table: "OrderRequestQuoteItems",
                column: "OrderRequestItemId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequestQuoteItems_ProductId",
                schema: "sales",
                table: "OrderRequestQuoteItems",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequestQuoteItems_QuoteId_OrderRequestItemId",
                schema: "sales",
                table: "OrderRequestQuoteItems",
                columns: new[] { "QuoteId", "OrderRequestItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequestQuotes_OrderRequestId_ShopId",
                schema: "sales",
                table: "OrderRequestQuotes",
                columns: new[] { "OrderRequestId", "ShopId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequestQuotes_Sent",
                schema: "sales",
                table: "OrderRequestQuotes",
                column: "ValidUntil",
                filter: "\"Status\" = 'sent'");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequestQuotes_ShopId_AnsweredAt",
                schema: "sales",
                table: "OrderRequestQuotes",
                columns: new[] { "ShopId", "AnsweredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequests_CustomerId_ClientRequestId",
                schema: "sales",
                table: "OrderRequests",
                columns: new[] { "CustomerId", "ClientRequestId" },
                unique: true,
                filter: "\"ClientRequestId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequests_CustomerId_CreatedDateTime",
                schema: "sales",
                table: "OrderRequests",
                columns: new[] { "CustomerId", "CreatedDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequests_Live",
                schema: "sales",
                table: "OrderRequests",
                column: "ExpiresAt",
                filter: "\"Status\" IN ('open', 'quoted') AND \"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequests_Location_Live",
                schema: "sales",
                table: "OrderRequests",
                column: "DeliveryLocation",
                filter: "\"Status\" IN ('open', 'quoted') AND \"IsDeleted\" = false")
                .Annotation("Npgsql:IndexMethod", "gist");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequests_OrderId",
                schema: "sales",
                table: "OrderRequests",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequests_RequestNo",
                schema: "sales",
                table: "OrderRequests",
                column: "RequestNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_OrderRequests_ShopId",
                schema: "sales",
                table: "OrderRequests",
                column: "ShopId");

            migrationBuilder.AddForeignKey(
                name: "FK_OrderItems_ProductCategories_CategoryId",
                schema: "sales",
                table: "OrderItems",
                column: "CategoryId",
                principalSchema: "catalog",
                principalTable: "ProductCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_OrderItems_ProductCategories_CategoryId",
                schema: "sales",
                table: "OrderItems");

            migrationBuilder.DropTable(
                name: "OrderRequestQuoteItems",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "OrderRequestItems",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "OrderRequestQuotes",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "OrderRequests",
                schema: "sales");

            migrationBuilder.DropIndex(
                name: "IX_Shops_FeaturedOrder",
                schema: "shop",
                table: "Shops");

            migrationBuilder.DropIndex(
                name: "IX_OrderItems_CategoryId",
                schema: "sales",
                table: "OrderItems");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "OrderRequest.MaxLines");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "OrderRequest.MaxOpenPerCustomer");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "OrderRequest.OpenHours");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "OrderRequest.QuoteValidHours");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "OrderRequest.RadiusKm");

            migrationBuilder.DropColumn(
                name: "FeaturedFrom",
                schema: "shop",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "FeaturedOrder",
                schema: "shop",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "FeaturedUntil",
                schema: "shop",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                schema: "sales",
                table: "OrderItems");

            migrationBuilder.AlterColumn<Guid>(
                name: "ProductId",
                schema: "sales",
                table: "OrderItems",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned')");
        }
    }
}
