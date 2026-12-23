using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Coupons : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_Amounts",
                schema: "sales",
                table: "Orders");

            migrationBuilder.AddColumn<decimal>(
                name: "CouponDiscount",
                schema: "sales",
                table: "ShopOrders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CouponCode",
                schema: "sales",
                table: "Orders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CouponDiscount",
                schema: "sales",
                table: "Orders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CouponDiscount",
                schema: "sales",
                table: "OrderItems",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "Coupons",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Title = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    TitleBn = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Value = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    MaxDiscount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    MinOrderAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: true),
                    ProductIds = table.Column<List<Guid>>(type: "uuid[]", nullable: false),
                    PaidBy = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    FirstOrderOnly = table.Column<bool>(type: "boolean", nullable: false),
                    IsPublic = table.Column<bool>(type: "boolean", nullable: false),
                    StartsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EndsAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TotalLimit = table.Column<int>(type: "integer", nullable: true),
                    PerCustomerLimit = table.Column<int>(type: "integer", nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Coupons", x => x.Id);
                    table.CheckConstraint("CK_Coupons_Kind", "\"Kind\" IN ('percent', 'amount', 'free_delivery')");
                    table.CheckConstraint("CK_Coupons_PaidBy", "\"PaidBy\" IN ('shop', 'platform')");
                    table.CheckConstraint("CK_Coupons_Payer", "\"PaidBy\" <> 'shop' OR (\"ShopId\" IS NOT NULL AND \"Kind\" <> 'free_delivery')");
                    table.CheckConstraint("CK_Coupons_Period", "\"EndsAt\" > \"StartsAt\"");
                    table.CheckConstraint("CK_Coupons_Value", "\"Value\" >= 0 AND (\"Kind\" <> 'percent' OR \"Value\" BETWEEN 1 AND 100)");
                    table.ForeignKey(
                        name: "FK_Coupons_Shops_ShopId",
                        column: x => x.ShopId,
                        principalSchema: "shop",
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CouponRedemptions",
                schema: "sales",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    CouponId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PaidBy = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    UsedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReleasedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CouponRedemptions", x => x.Id);
                    table.CheckConstraint("CK_CouponRedemptions_Amount", "\"Amount\" >= 0");
                    table.CheckConstraint("CK_CouponRedemptions_PaidBy", "\"PaidBy\" IN ('shop', 'platform')");
                    table.ForeignKey(
                        name: "FK_CouponRedemptions_Coupons_CouponId",
                        column: x => x.CouponId,
                        principalSchema: "sales",
                        principalTable: "Coupons",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CouponRedemptions_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_Amounts",
                schema: "sales",
                table: "Orders",
                sql: "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"DeliveryCharge\" >= 0 AND \"CouponDiscount\" >= 0 AND \"Total\" >= 0");

            migrationBuilder.CreateIndex(
                name: "IX_CouponRedemptions_CouponId_CustomerId",
                schema: "sales",
                table: "CouponRedemptions",
                columns: new[] { "CouponId", "CustomerId" },
                filter: "\"ReleasedAt\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CouponRedemptions_OrderId",
                schema: "sales",
                table: "CouponRedemptions",
                column: "OrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Coupons_Code",
                schema: "sales",
                table: "Coupons",
                column: "Code",
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_Coupons_ShopId_EndsAt",
                schema: "sales",
                table: "Coupons",
                columns: new[] { "ShopId", "EndsAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CouponRedemptions",
                schema: "sales");

            migrationBuilder.DropTable(
                name: "Coupons",
                schema: "sales");

            migrationBuilder.DropCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_Amounts",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CouponDiscount",
                schema: "sales",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "CouponCode",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CouponDiscount",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "CouponDiscount",
                schema: "sales",
                table: "OrderItems");

            migrationBuilder.AddCheckConstraint(
                name: "CK_WalletTransactions_Type",
                schema: "finance",
                table: "WalletTransactions",
                sql: "\"Type\" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_Amounts",
                schema: "sales",
                table: "Orders",
                sql: "\"Subtotal\" >= 0 AND \"DiscountTotal\" >= 0 AND \"DeliveryCharge\" >= 0 AND \"Total\" >= 0");
        }
    }
}
