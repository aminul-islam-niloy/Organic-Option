using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CommissionAndAgreements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AgreementPausedAt",
                schema: "shop",
                table: "Shops",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CommissionPercent",
                schema: "sales",
                table: "ShopOrders",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RiderSharePercent",
                schema: "delivery",
                table: "Deliveries",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "AgreementTexts",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Party = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    TitleEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TitleBn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BodyEn = table.Column<string>(type: "text", nullable: false),
                    BodyBn = table.Column<string>(type: "text", nullable: false),
                    PublishedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ValidFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgreementTexts", x => x.Id);
                    table.CheckConstraint("CK_AgreementTexts_Party", "\"Party\" IN ('farmer', 'rider')");
                    table.CheckConstraint("CK_AgreementTexts_Published", "(\"PublishedAt\" IS NULL) = (\"ValidFrom\" IS NULL)");
                });

            migrationBuilder.CreateTable(
                name: "CommissionTerms",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: true),
                    RiderId = table.Column<Guid>(type: "uuid", nullable: true),
                    Percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    ValidFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    WithdrawnAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionTerms", x => x.Id);
                    table.CheckConstraint("CK_CommissionTerms_Owner", "num_nonnulls(\"ShopId\", \"RiderId\") = 1");
                    table.CheckConstraint("CK_CommissionTerms_Percent", "\"Percent\" BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_CommissionTerms_RiderProfiles_RiderId",
                        column: x => x.RiderId,
                        principalSchema: "delivery",
                        principalTable: "RiderProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CommissionTerms_Shops_ShopId",
                        column: x => x.ShopId,
                        principalSchema: "shop",
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SignedAgreements",
                schema: "finance",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    ShopId = table.Column<Guid>(type: "uuid", nullable: true),
                    RiderId = table.Column<Guid>(type: "uuid", nullable: true),
                    TextId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    PercentFrom = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Locale = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "text", nullable: false),
                    BusinessName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SignerName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    SignedBy = table.Column<Guid>(type: "uuid", nullable: false),
                    SignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    SignatureUrl = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignedAgreements", x => x.Id);
                    table.CheckConstraint("CK_SignedAgreements_Owner", "num_nonnulls(\"ShopId\", \"RiderId\") = 1");
                    table.ForeignKey(
                        name: "FK_SignedAgreements_AgreementTexts_TextId",
                        column: x => x.TextId,
                        principalSchema: "content",
                        principalTable: "AgreementTexts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SignedAgreements_RiderProfiles_RiderId",
                        column: x => x.RiderId,
                        principalSchema: "delivery",
                        principalTable: "RiderProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SignedAgreements_Shops_ShopId",
                        column: x => x.ShopId,
                        principalSchema: "shop",
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SignedAgreements_UserProfiles_SignedBy",
                        column: x => x.SignedBy,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "content",
                table: "AgreementTexts",
                columns: new[] { "Id", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "LastModifiedBy", "LastModifiedDateTime", "Party", "PublishedAt", "TitleBn", "TitleEn", "ValidFrom", "Version" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0023-000000000001"), "**এটি একটি নমুনা। ব্যবহারের আগে নিজের চুক্তির লেখা বসান এবং একজন আইনজীবীকে দিয়ে যাচাই করিয়ে নিন।**\n\nএই চুক্তি অর্গানিক অপশন এবং {business} দোকানের মালিক {name}-এর মধ্যে। চুক্তির তারিখ {date}।\n\n## ১. বিক্রি\n- বিক্রেতা নিজের উৎপাদিত, তৈরি বা সংরক্ষিত পণ্য সঠিক বিবরণ, দাম ও এককসহ বিক্রি করবেন।\n- বিক্রেতা সময়মতো প্রতিটি অর্ডার গ্রহণ বা বাতিল করবেন এবং তাজা, পরিষ্কার ও সম্পূর্ণ পণ্য রাইডারের হাতে দেবেন।\n- আইনে নিষিদ্ধ কোনো পণ্য বিক্রি করা যাবে না।\n\n## ২. কমিশন\n- ছাড় বাদে ক্রেতা পণ্যের জন্য যে দাম দেন, তার {percent}% অর্গানিক অপশন কমিশন হিসেবে রাখবে। ডেলিভারি চার্জ এর মধ্যে পড়ে না।\n- বাকি টাকা অর্ডার ডেলিভারি হলে বিক্রেতার ওয়ালেটে জমা হবে।\n- অর্গানিক অপশন কমিশনের হার বদলাতে পারে। হার বাড়লে অ্যাপে আগে জানানো হবে, আর আগে ডেলিভারি হওয়া অর্ডারে তা কখনো প্রযোজ্য হবে না।\n\n## ৩. টাকা পরিশোধ\n- বিক্রেতা ওয়ালেটের টাকা মোবাইল অ্যাকাউন্ট বা ব্যাংক অ্যাকাউন্টে তুলতে পারবেন। সর্বনিম্ন পরিমাণ অ্যাপে দেখানো থাকে।\n- ভুল, খারাপ বা কম পণ্যের জন্য রিফান্ড ও জরিমানা ওয়ালেট থেকে কাটা হবে।\n\n## ৪. মান ও অভিযোগ\n- বিক্রেতা অ্যাপে ক্রেতার অভিযোগের উত্তর দেবেন। দুই পক্ষ একমত না হলে অর্গানিক অপশন সিদ্ধান্ত দেবে।\n- বারবার অভিযোগ এলে অর্গানিক অপশন দোকান সাময়িকভাবে বন্ধ করতে পারে।\n\n## ৫. চুক্তির সমাপ্তি\n- যেকোনো পক্ষ যেকোনো সময় এই চুক্তি শেষ করতে পারে। তার আগে চলমান অর্ডার শেষ করা হবে এবং ওয়ালেটের টাকা পরিশোধ করা হবে।\n\n## ৬. আইন\n- এই চুক্তিতে বাংলাদেশের আইন প্রযোজ্য।", "**Sample text. Replace it with your own agreement and have a lawyer check it before you use it.**\n\nThis agreement is between Organic Option and {name}, owner of the shop {business}. It is made on {date}.\n\n## 1. Selling\n- The seller offers goods that the seller grows, makes or keeps, with a correct description, price and unit.\n- The seller accepts or rejects each order in time and hands the goods to the rider fresh, clean and complete.\n- Goods that the law forbids are not offered.\n\n## 2. Commission\n- Organic Option keeps {percent}% of the price the customer pays for the goods, after discounts. The delivery charge is not part of it.\n- The rest is added to the seller's wallet when the order is delivered.\n- Organic Option may change the percent. A higher percent begins only after notice in the app, and it never applies to orders that were delivered before.\n\n## 3. Payment\n- The seller can withdraw the wallet balance to a mobile account or bank account. The smallest amount is shown in the app.\n- Refunds and fines for wrong, bad or missing goods are taken from the wallet.\n\n## 4. Quality and complaints\n- The seller answers customer complaints in the app. Organic Option decides when the two sides do not agree.\n- After repeated complaints Organic Option may pause the shop.\n\n## 5. End of the agreement\n- Each side can end this agreement at any time. Open orders are finished first, and the wallet balance is paid out.\n\n## 6. Law\n- The law of Bangladesh applies to this agreement.", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, "farmer", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "বিক্রেতার চুক্তিপত্র", "Seller agreement", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 },
                    { new Guid("00000000-0000-0000-0023-000000000002"), "**এটি একটি নমুনা। ব্যবহারের আগে নিজের চুক্তির লেখা বসান এবং একজন আইনজীবীকে দিয়ে যাচাই করিয়ে নিন।**\n\nএই চুক্তি অর্গানিক অপশন এবং রাইডার {name}-এর মধ্যে। চুক্তির তারিখ {date}।\n\n## ১. ডেলিভারি\n- কখন অনলাইনে আসবেন এবং কোন অফার নেবেন, তা রাইডার নিজেই ঠিক করবেন।\n- গ্রহণ করা ডেলিভারি সুবিধাজনক সবচেয়ে ছোট পথে ক্রেতার কাছে পৌঁছাতে হবে। পণ্য পরিষ্কার, শুকনো ও ঠান্ডা রাখতে হবে।\n- রাইডার ট্রাফিক আইন মেনে চলবেন। মোটরযানের জন্য বৈধ ড্রাইভিং লাইসেন্স ও কাগজপত্র থাকতে হবে।\n\n## ২. আয়\n- প্রতিটি ডেলিভারি হওয়া অর্ডারের ডেলিভারি চার্জের {percent}% রাইডার পাবেন। অফার নেওয়ার আগেই অ্যাপে টাকার পরিমাণ দেখানো হয়।\n- অর্ডার ডেলিভারি হলে টাকা রাইডারের ওয়ালেটে জমা হবে।\n- অর্গানিক অপশন এই হার বদলাতে পারে। হার কমলে অ্যাপে আগে জানানো হবে, আর আগে নেওয়া ডেলিভারিতে তা কখনো প্রযোজ্য হবে না।\n\n## ৩. নগদ টাকা\n- ক্রেতার দেওয়া নগদ টাকা অর্গানিক অপশনের। রাইডার সময়মতো তা জমা দেবেন এবং অ্যাপে দেখানো সীমার বেশি নিজের কাছে রাখবেন না।\n\n## ৪. ক্ষতি ও নিরাপত্তা\n- দুর্ঘটনা, হারানো বা নষ্ট পণ্যের কথা রাইডার সঙ্গে সঙ্গে অ্যাপে জানাবেন।\n- রাইডারের নিজের দোষে পণ্য বা টাকা হারালে তার দায় রাইডারের।\n\n## ৫. চুক্তির সমাপ্তি\n- যেকোনো পক্ষ যেকোনো সময় এই চুক্তি শেষ করতে পারে। তার আগে নগদ টাকা জমা দিতে হবে এবং ওয়ালেটের টাকা পরিশোধ করা হবে।\n\n## ৬. আইন\n- এই চুক্তিতে বাংলাদেশের আইন প্রযোজ্য।", "**Sample text. Replace it with your own agreement and have a lawyer check it before you use it.**\n\nThis agreement is between Organic Option and the rider {name}. It is made on {date}.\n\n## 1. Deliveries\n- The rider decides when to go online and which offers to take.\n- An accepted delivery is brought to the customer on the shortest sensible way, and the goods are kept clean, dry and cool.\n- The rider follows the traffic law and has a valid driving licence and papers for a motor vehicle.\n\n## 2. Pay\n- The rider receives {percent}% of the delivery charge of each delivered order. The app shows the amount before the rider accepts.\n- The amount is added to the rider's wallet when the order is delivered.\n- Organic Option may change the percent. A lower percent begins only after notice in the app, and it never applies to deliveries that were already taken.\n\n## 3. Cash\n- Money that customers pay in cash belongs to Organic Option. The rider deposits it on time and does not keep more than the limit shown in the app.\n\n## 4. Damage and safety\n- The rider reports an accident, a loss or damaged goods in the app at once.\n- The rider answers for goods and cash that are lost through the rider's own fault.\n\n## 5. End of the agreement\n- Each side can end this agreement at any time. The cash is handed over first, and the wallet balance is paid out.\n\n## 6. Law\n- The law of Bangladesh applies to this agreement.", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, null, "rider", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "রাইডারের চুক্তিপত্র", "Rider agreement", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), 1 }
                });

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Commission.FarmerPercent",
                column: "Description",
                value: "Commission a new shop starts with, on the sale after discount (%); change it per shop afterwards");

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Commission.RiderSharePercent",
                column: "Description",
                value: "Share of the delivery charge a new rider starts with (%); change it per rider afterwards");

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Agreement.NoticeDays", "Days between telling and starting a higher commission, a lower rider share or a new agreement text", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "7", "integer" },
                    { "Agreement.Required", "Farmers must sign the agreement before they sell and riders before they go online", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "true", "boolean" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned')");

            migrationBuilder.CreateIndex(
                name: "IX_AgreementTexts_Party_Version",
                schema: "content",
                table: "AgreementTexts",
                columns: new[] { "Party", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionTerms_RiderId_ValidFrom",
                schema: "finance",
                table: "CommissionTerms",
                columns: new[] { "RiderId", "ValidFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionTerms_ShopId_ValidFrom",
                schema: "finance",
                table: "CommissionTerms",
                columns: new[] { "ShopId", "ValidFrom" });

            migrationBuilder.CreateIndex(
                name: "IX_SignedAgreements_RiderId_SignedAt",
                schema: "finance",
                table: "SignedAgreements",
                columns: new[] { "RiderId", "SignedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SignedAgreements_ShopId_SignedAt",
                schema: "finance",
                table: "SignedAgreements",
                columns: new[] { "ShopId", "SignedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SignedAgreements_SignedBy",
                schema: "finance",
                table: "SignedAgreements",
                column: "SignedBy");

            migrationBuilder.CreateIndex(
                name: "IX_SignedAgreements_TextId",
                schema: "finance",
                table: "SignedAgreements",
                column: "TextId");

            // Shops and riders that exist already start with the percent of the settings, the one used until now.
            migrationBuilder.Sql("""
                INSERT INTO finance."CommissionTerms" ("ShopId", "Percent", "ValidFrom", "CreatedBy", "CreatedDateTime")
                SELECT s."Id", (SELECT "Value"::numeric FROM config."PlatformSettings" WHERE "Key" = 'Commission.FarmerPercent'), s."CreatedDateTime", 'SYSTEM', now()
                FROM shop."Shops" s;
                INSERT INTO finance."CommissionTerms" ("RiderId", "Percent", "ValidFrom", "CreatedBy", "CreatedDateTime")
                SELECT r."Id", (SELECT "Value"::numeric FROM config."PlatformSettings" WHERE "Key" = 'Commission.RiderSharePercent'), r."CreatedDateTime", 'SYSTEM', now()
                FROM delivery."RiderProfiles" r;
                UPDATE sales."ShopOrders" SET "CommissionPercent" = round("CommissionAmount" * 100 / nullif("Subtotal" - "DiscountTotal", 0), 2) WHERE "Status" = 'delivered';
                UPDATE delivery."Deliveries" SET "RiderSharePercent" = coalesce(round("RiderEarning" * 100 / nullif("DeliveryFee", 0), 2), 100);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommissionTerms",
                schema: "finance");

            migrationBuilder.DropTable(
                name: "SignedAgreements",
                schema: "finance");

            migrationBuilder.DropTable(
                name: "AgreementTexts",
                schema: "content");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Agreement.NoticeDays");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Agreement.Required");

            migrationBuilder.DropColumn(
                name: "AgreementPausedAt",
                schema: "shop",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "CommissionPercent",
                schema: "sales",
                table: "ShopOrders");

            migrationBuilder.DropColumn(
                name: "RiderSharePercent",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Commission.FarmerPercent",
                column: "Description",
                value: "Platform commission on product subtotal (%)");

            migrationBuilder.UpdateData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Commission.RiderSharePercent",
                column: "Description",
                value: "Share of the delivery charge paid to the rider (%)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'support_answered', 'support_waiting', 'support_assigned')");
        }
    }
}
