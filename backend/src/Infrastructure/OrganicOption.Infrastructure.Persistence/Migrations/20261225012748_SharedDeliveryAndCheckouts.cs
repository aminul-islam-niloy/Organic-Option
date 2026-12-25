using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SharedDeliveryAndCheckouts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_DeliveryChargeRules_RuleType",
                schema: "config",
                table: "DeliveryChargeRules");

            migrationBuilder.AddColumn<Guid>(
                name: "CheckoutId",
                schema: "sales",
                table: "Payments",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CheckoutId",
                schema: "sales",
                table: "Orders",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "PartCount",
                schema: "sales",
                table: "Orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PartNumber",
                schema: "sales",
                table: "Orders",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "PaymentOrders",
                schema: "sales",
                columns: table => new
                {
                    PaymentId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RefundedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    RefundReference = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RefundNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentOrders", x => new { x.PaymentId, x.OrderId });
                    table.CheckConstraint("CK_PaymentOrders_Amount", "\"Amount\" >= 0");
                    table.ForeignKey(
                        name: "FK_PaymentOrders_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PaymentOrders_Payments_PaymentId",
                        column: x => x.PaymentId,
                        principalSchema: "sales",
                        principalTable: "Payments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                schema: "content",
                table: "ContentPages",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0020-000000000001"),
                columns: new[] { "BodyBn", "BodyEn" },
                values: new object[] { "## আমরা কারা\nঅর্গানিক অপশন আপনাকে সরাসরি স্থানীয় কৃষকদের সাথে যুক্ত করে। প্রতিটি দোকান চালান সংশ্লিষ্ট কৃষক; অ্যাপ, পেমেন্ট ও নিজস্ব রাইডার সেবা দিই আমরা।\n\n## আপনার অ্যাকাউন্ট\n- আসল নাম ও সচল ফোন নম্বর ব্যবহার করুন — ডেলিভারির সময় রাইডার এই নম্বরে ফোন করেন।\n- পাসওয়ার্ড গোপন রাখুন। আপনার অ্যাকাউন্ট থেকে দেওয়া অর্ডারের দায় আপনার।\n\n## অর্ডার\n- একসাথে কয়েকটি দোকান থেকে কিনতে পারেন। প্রতিটি দোকান নিজের অংশ প্যাক করে। কাছাকাছি দোকানের পণ্য এক ডেলিভারিতে আসে: একটি চার্জ, আর প্রতিটি বাড়তি দোকানের জন্য অল্প টাকা। দূরের দোকানের পণ্য আলাদা অর্ডার হিসেবে আসে, প্রতিটির নিজের ডেলিভারি চার্জ থাকে।\n- দোকান কয়েক মিনিটের মধ্যে অর্ডার নিশ্চিত না করলে অর্ডারটি বাতিল হয়, কোনো টাকা কাটা হয় না।\n- দাম ঠিক করে দোকান। সব দাম টাকায় (৳), ছাড়সহ দেখানো হয়; চেকআউটে আপনি যে মোট টাকা নিশ্চিত করেন সেটিই চূড়ান্ত।\n\n## বাতিল করা\n- দোকান নিশ্চিত করার আগ পর্যন্ত আপনি সরাসরি বাতিল করতে পারেন।\n- এরপর বাতিলের অনুরোধ পাঠাতে পারেন; দোকান বা আমাদের টিম সিদ্ধান্ত নেয়।\n- রাইডার অর্ডারটি নেওয়ার পর আর বাতিল করা যায় না।\n\n## ডেলিভারি\n- পণ্য হাতে পাওয়ার পরই অর্ডারে দেখানো ডেলিভারি কোডটি রাইডারকে দিন।\n- দরজায় দাঁড়িয়েই তাজা পণ্য দেখে নিন। কোনো সমস্যা হলে ২৪ ঘণ্টার মধ্যে অর্ডার থেকে জানান।\n\n## পেমেন্ট\nক্যাশ অন ডেলিভারি বা কার্ড। কার্ড পেমেন্ট আমাদের পেমেন্ট পার্টনার প্রসেস করে; আমরা আপনার কার্ড নম্বর দেখি না, সংরক্ষণও করি না।\n\n## ন্যায্য ব্যবহার\nভুয়া অর্ডার, রাইডার বা কৃষকের সাথে খারাপ আচরণ কিংবা অফারের অপব্যবহার করবেন না। এমন হলে আমরা অ্যাকাউন্ট স্থগিত করতে পারি।\n\n## পরিবর্তন\nআমরা এই শর্তাবলি হালনাগাদ করতে পারি; সর্বশেষ পরিবর্তনের তারিখ এই পাতায় দেখানো হয়। প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।", "## Who we are\nOrganic Option connects you directly with local farmers. Each shop is run by its farmer; we provide the app, the payments and our own riders.\n\n## Your account\n- Use your real name and a phone number you can be reached on — riders call it during delivery.\n- Keep your password private. You are responsible for orders placed from your account.\n\n## Orders\n- You can buy from several shops at once. Each shop packs its own part. Shops close to each other go in one delivery: one charge and a small amount for each further shop. Goods of shops far from each other come as separate orders, each with its own delivery charge.\n- A shop has a few minutes to confirm your order. If it does not, the order is cancelled and nothing is charged.\n- Shops set their own prices. All prices are in Taka (৳) and include discounts; the total you confirm at checkout is final.\n\n## Cancelling\n- You can cancel freely until a shop confirms the order.\n- After that you can ask for a cancellation; the shop or our team decides.\n- Once a rider has taken the order it can no longer be cancelled.\n\n## Delivery\n- Give the rider the delivery code shown in your order only after you have the goods in hand.\n- Check fresh goods at the door. If something is wrong, report it from the order within 24 hours.\n\n## Payment\nCash on delivery or card. Card payments are processed by our payment partner; we never see or store your card number.\n\n## Fair use\nDo not place fake orders, abuse riders or farmers, or misuse offers. We may suspend accounts that do.\n\n## Changes\nWe may update these terms; the date of the last change is shown on this page. Questions: Help centre → Contact us." });

            migrationBuilder.InsertData(
                schema: "config",
                table: "DeliveryChargeRules",
                columns: new[] { "Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue" },
                values: new object[,]
                {
                    { new Guid("000003dc-0001-0000-0000-000000000000"), 10m, null, true, false, "extra_stop", 25, 1m },
                    { new Guid("000003dc-0002-0000-0000-000000000000"), 20m, null, true, false, "extra_stop", 26, 2m },
                    { new Guid("000003dc-0003-0000-0000-000000000000"), 30m, null, true, false, "extra_stop", 27, 3m }
                });

            migrationBuilder.UpdateData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000003"),
                columns: new[] { "AnswerBn", "AnswerEn" },
                values: new object[] { "প্রতি ডেলিভারিতে একটি চার্জ: দোকান থেকে আপনার ঠিকানার দূরত্ব ও পণ্যের পরিমাণ অনুযায়ী। কাছাকাছি দোকানের পণ্য এক ডেলিভারিতে আসে, তখন প্রতিটি বাড়তি দোকানের জন্য শুধু অল্প টাকা যোগ হয়। দূরের দোকানের পণ্য আলাদা ডেলিভারিতে আসে। নিশ্চিত করার আগেই চেকআউটে সঠিক চার্জ দেখানো হয়।", "One charge for each delivery, by the distance from the shop to your address and the size of the goods. Shops close to each other go in one delivery, with only a small amount for each further shop. Shops far from each other come in separate deliveries. Checkout shows the exact charge before you confirm." });

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Delivery.MaxShopsPerDelivery", "At most this many shops in one delivery", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "3", "integer" },
                    { "Delivery.SharedDeliveryEnabled", "Shops close to each other go in one delivery with a small amount for each further shop; the others become orders of their own", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "true", "boolean" }
                });

            // Rows from before: every order was a checkout of its own, every payment paid one order.
            migrationBuilder.Sql("""
                UPDATE sales."Orders" SET "CheckoutId" = "Id", "PartNumber" = 1, "PartCount" = 1;
                UPDATE sales."Payments" SET "CheckoutId" = "OrderId";
                INSERT INTO sales."PaymentOrders" ("PaymentId", "OrderId", "Amount", "RefundedAt", "RefundReference", "RefundNote")
                SELECT "Id", "OrderId", "Amount",
                       CASE WHEN "Status" = 'refunded' THEN COALESCE("RefundedAt", "PaidAt", "CreatedDateTime") END,
                       CASE WHEN "Status" = 'refunded' THEN "RefundReference" END, CASE WHEN "Status" = 'refunded' THEN "RefundNote" END
                FROM sales."Payments";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_CheckoutId",
                schema: "sales",
                table: "Payments",
                column: "CheckoutId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_CheckoutId_PartNumber",
                schema: "sales",
                table: "Orders",
                columns: new[] { "CheckoutId", "PartNumber" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Orders_Part",
                schema: "sales",
                table: "Orders",
                sql: "\"PartNumber\" >= 1 AND \"PartNumber\" <= \"PartCount\"");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DeliveryChargeRules_RuleType",
                schema: "config",
                table: "DeliveryChargeRules",
                sql: "\"RuleType\" IN ('distance', 'quantity', 'extra_stop')");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentOrders_OrderId",
                schema: "sales",
                table: "PaymentOrders",
                column: "OrderId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PaymentOrders",
                schema: "sales");

            migrationBuilder.DropIndex(
                name: "IX_Payments_CheckoutId",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropIndex(
                name: "IX_Orders_CheckoutId_PartNumber",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Orders_Part",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DeliveryChargeRules_RuleType",
                schema: "config",
                table: "DeliveryChargeRules");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "DeliveryChargeRules",
                keyColumn: "Id",
                keyValue: new Guid("000003dc-0001-0000-0000-000000000000"));

            migrationBuilder.DeleteData(
                schema: "config",
                table: "DeliveryChargeRules",
                keyColumn: "Id",
                keyValue: new Guid("000003dc-0002-0000-0000-000000000000"));

            migrationBuilder.DeleteData(
                schema: "config",
                table: "DeliveryChargeRules",
                keyColumn: "Id",
                keyValue: new Guid("000003dc-0003-0000-0000-000000000000"));

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.MaxShopsPerDelivery");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.SharedDeliveryEnabled");

            migrationBuilder.DropColumn(
                name: "CheckoutId",
                schema: "sales",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "CheckoutId",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PartCount",
                schema: "sales",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "PartNumber",
                schema: "sales",
                table: "Orders");

            migrationBuilder.UpdateData(
                schema: "content",
                table: "ContentPages",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0020-000000000001"),
                columns: new[] { "BodyBn", "BodyEn" },
                values: new object[] { "## আমরা কারা\nঅর্গানিক অপশন আপনাকে সরাসরি স্থানীয় কৃষকদের সাথে যুক্ত করে। প্রতিটি দোকান চালান সংশ্লিষ্ট কৃষক; অ্যাপ, পেমেন্ট ও নিজস্ব রাইডার সেবা দিই আমরা।\n\n## আপনার অ্যাকাউন্ট\n- আসল নাম ও সচল ফোন নম্বর ব্যবহার করুন — ডেলিভারির সময় রাইডার এই নম্বরে ফোন করেন।\n- পাসওয়ার্ড গোপন রাখুন। আপনার অ্যাকাউন্ট থেকে দেওয়া অর্ডারের দায় আপনার।\n\n## অর্ডার\n- একটি অর্ডারে কয়েকটি দোকানের পণ্য থাকতে পারে। প্রতিটি দোকান নিজের অংশ প্যাক করে এবং ডেলিভারি চার্জ দোকানপ্রতি হিসাব হয়।\n- দোকান কয়েক মিনিটের মধ্যে অর্ডার নিশ্চিত না করলে অর্ডারটি বাতিল হয়, কোনো টাকা কাটা হয় না।\n- দাম ঠিক করে দোকান। সব দাম টাকায় (৳), ছাড়সহ দেখানো হয়; চেকআউটে আপনি যে মোট টাকা নিশ্চিত করেন সেটিই চূড়ান্ত।\n\n## বাতিল করা\n- দোকান নিশ্চিত করার আগ পর্যন্ত আপনি সরাসরি বাতিল করতে পারেন।\n- এরপর বাতিলের অনুরোধ পাঠাতে পারেন; দোকান বা আমাদের টিম সিদ্ধান্ত নেয়।\n- রাইডার অর্ডারটি নেওয়ার পর আর বাতিল করা যায় না।\n\n## ডেলিভারি\n- পণ্য হাতে পাওয়ার পরই অর্ডারে দেখানো ডেলিভারি কোডটি রাইডারকে দিন।\n- দরজায় দাঁড়িয়েই তাজা পণ্য দেখে নিন। কোনো সমস্যা হলে ২৪ ঘণ্টার মধ্যে অর্ডার থেকে জানান।\n\n## পেমেন্ট\nক্যাশ অন ডেলিভারি বা কার্ড। কার্ড পেমেন্ট আমাদের পেমেন্ট পার্টনার প্রসেস করে; আমরা আপনার কার্ড নম্বর দেখি না, সংরক্ষণও করি না।\n\n## ন্যায্য ব্যবহার\nভুয়া অর্ডার, রাইডার বা কৃষকের সাথে খারাপ আচরণ কিংবা অফারের অপব্যবহার করবেন না। এমন হলে আমরা অ্যাকাউন্ট স্থগিত করতে পারি।\n\n## পরিবর্তন\nআমরা এই শর্তাবলি হালনাগাদ করতে পারি; সর্বশেষ পরিবর্তনের তারিখ এই পাতায় দেখানো হয়। প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।", "## Who we are\nOrganic Option connects you directly with local farmers. Each shop is run by its farmer; we provide the app, the payments and our own riders.\n\n## Your account\n- Use your real name and a phone number you can be reached on — riders call it during delivery.\n- Keep your password private. You are responsible for orders placed from your account.\n\n## Orders\n- An order can contain products from several shops. Each shop packs its own part, and the delivery charge is counted per shop.\n- A shop has a few minutes to confirm your order. If it does not, the order is cancelled and nothing is charged.\n- Shops set their own prices. All prices are in Taka (৳) and include discounts; the total you confirm at checkout is final.\n\n## Cancelling\n- You can cancel freely until a shop confirms the order.\n- After that you can ask for a cancellation; the shop or our team decides.\n- Once a rider has taken the order it can no longer be cancelled.\n\n## Delivery\n- Give the rider the delivery code shown in your order only after you have the goods in hand.\n- Check fresh goods at the door. If something is wrong, report it from the order within 24 hours.\n\n## Payment\nCash on delivery or card. Card payments are processed by our payment partner; we never see or store your card number.\n\n## Fair use\nDo not place fake orders, abuse riders or farmers, or misuse offers. We may suspend accounts that do.\n\n## Changes\nWe may update these terms; the date of the last change is shown on this page. Questions: Help centre → Contact us." });

            migrationBuilder.UpdateData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000003"),
                columns: new[] { "AnswerBn", "AnswerEn" },
                values: new object[] { "প্রতিটি দোকান থেকে আপনার ঠিকানার দূরত্ব অনুযায়ী, অর্ডারের প্রতিটি দোকানের জন্য একবার। নিশ্চিত করার আগেই চেকআউটে সঠিক চার্জ দেখানো হয়।", "By the distance from each shop to your address, once per shop in the order. Checkout shows the exact charge before you confirm." });

            migrationBuilder.AddCheckConstraint(
                name: "CK_DeliveryChargeRules_RuleType",
                schema: "config",
                table: "DeliveryChargeRules",
                sql: "\"RuleType\" IN ('distance', 'quantity')");
        }
    }
}
