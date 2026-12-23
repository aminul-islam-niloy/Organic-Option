using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class HelpContentModerationAndTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BlogPosts_Category",
                schema: "content",
                table: "BlogPosts");

            migrationBuilder.AddColumn<int>(
                name: "MutedNotificationGroups",
                schema: "identity",
                table: "UserProfiles",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "ExpiryReminderHours",
                schema: "shop",
                table: "Shops",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Notice",
                schema: "shop",
                table: "Shops",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BlockReason",
                schema: "catalog",
                table: "Products",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Color",
                schema: "catalog",
                table: "Products",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExpiryReminderSentAt",
                schema: "catalog",
                table: "Products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FlaggedTerms",
                schema: "catalog",
                table: "Products",
                type: "character varying(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ReviewedAt",
                schema: "catalog",
                table: "Products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReviewedBy",
                schema: "catalog",
                table: "Products",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "NearbyNotifiedAt",
                schema: "delivery",
                table: "Deliveries",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Branch",
                schema: "content",
                table: "BlogPosts",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AgriInputPrices",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Type = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Branch = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    NameEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    NameBn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    UnitEn = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    UnitBn = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    MinPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    MaxPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NoteEn = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    NoteBn = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    Source = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    EffectiveDate = table.Column<DateOnly>(type: "date", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgriInputPrices", x => x.Id);
                    table.CheckConstraint("CK_AgriInputPrices_Branch", "\"Branch\" IN ('crops', 'vegetables', 'fruits', 'fisheries', 'livestock', 'poultry', 'dairy', 'beekeeping', 'other')");
                    table.CheckConstraint("CK_AgriInputPrices_Price", "\"MinPrice\" >= 0 AND \"MaxPrice\" >= \"MinPrice\"");
                    table.CheckConstraint("CK_AgriInputPrices_Type", "\"Type\" IN ('crop_medicine', 'fertilizer', 'seed', 'feed', 'animal_medicine', 'tool', 'machine_rent', 'service', 'other')");
                });

            migrationBuilder.CreateTable(
                name: "ContentPages",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Slug = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Audience = table.Column<int>(type: "integer", nullable: false),
                    TitleEn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    TitleBn = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    BodyEn = table.Column<string>(type: "text", nullable: false),
                    BodyBn = table.Column<string>(type: "text", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ContentPages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FaqItems",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    Audience = table.Column<int>(type: "integer", nullable: false),
                    Topic = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    QuestionEn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    QuestionBn = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    AnswerEn = table.Column<string>(type: "text", nullable: false),
                    AnswerBn = table.Column<string>(type: "text", nullable: false),
                    IsPublished = table.Column<bool>(type: "boolean", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FaqItems", x => x.Id);
                    table.CheckConstraint("CK_FaqItems_Topic", "\"Topic\" IN ('account', 'orders', 'delivery', 'payments', 'returns', 'wallet', 'shop', 'safety', 'other')");
                });

            migrationBuilder.InsertData(
                schema: "content",
                table: "ContentPages",
                columns: new[] { "Id", "Audience", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "Slug", "SortOrder", "TitleBn", "TitleEn" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0020-000000000001"), 1, "## আমরা কারা\nঅর্গানিক অপশন আপনাকে সরাসরি স্থানীয় কৃষকদের সাথে যুক্ত করে। প্রতিটি দোকান চালান সংশ্লিষ্ট কৃষক; অ্যাপ, পেমেন্ট ও নিজস্ব রাইডার সেবা দিই আমরা।\n\n## আপনার অ্যাকাউন্ট\n- আসল নাম ও সচল ফোন নম্বর ব্যবহার করুন — ডেলিভারির সময় রাইডার এই নম্বরে ফোন করেন।\n- পাসওয়ার্ড গোপন রাখুন। আপনার অ্যাকাউন্ট থেকে দেওয়া অর্ডারের দায় আপনার।\n\n## অর্ডার\n- একটি অর্ডারে কয়েকটি দোকানের পণ্য থাকতে পারে। প্রতিটি দোকান নিজের অংশ প্যাক করে এবং ডেলিভারি চার্জ দোকানপ্রতি হিসাব হয়।\n- দোকান কয়েক মিনিটের মধ্যে অর্ডার নিশ্চিত না করলে অর্ডারটি বাতিল হয়, কোনো টাকা কাটা হয় না।\n- দাম ঠিক করে দোকান। সব দাম টাকায় (৳), ছাড়সহ দেখানো হয়; চেকআউটে আপনি যে মোট টাকা নিশ্চিত করেন সেটিই চূড়ান্ত।\n\n## বাতিল করা\n- দোকান নিশ্চিত করার আগ পর্যন্ত আপনি সরাসরি বাতিল করতে পারেন।\n- এরপর বাতিলের অনুরোধ পাঠাতে পারেন; দোকান বা আমাদের টিম সিদ্ধান্ত নেয়।\n- রাইডার অর্ডারটি নেওয়ার পর আর বাতিল করা যায় না।\n\n## ডেলিভারি\n- পণ্য হাতে পাওয়ার পরই অর্ডারে দেখানো ডেলিভারি কোডটি রাইডারকে দিন।\n- দরজায় দাঁড়িয়েই তাজা পণ্য দেখে নিন। কোনো সমস্যা হলে ২৪ ঘণ্টার মধ্যে অর্ডার থেকে জানান।\n\n## পেমেন্ট\nক্যাশ অন ডেলিভারি বা কার্ড। কার্ড পেমেন্ট আমাদের পেমেন্ট পার্টনার প্রসেস করে; আমরা আপনার কার্ড নম্বর দেখি না, সংরক্ষণও করি না।\n\n## ন্যায্য ব্যবহার\nভুয়া অর্ডার, রাইডার বা কৃষকের সাথে খারাপ আচরণ কিংবা অফারের অপব্যবহার করবেন না। এমন হলে আমরা অ্যাকাউন্ট স্থগিত করতে পারি।\n\n## পরিবর্তন\nআমরা এই শর্তাবলি হালনাগাদ করতে পারি; সর্বশেষ পরিবর্তনের তারিখ এই পাতায় দেখানো হয়। প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।", "## Who we are\nOrganic Option connects you directly with local farmers. Each shop is run by its farmer; we provide the app, the payments and our own riders.\n\n## Your account\n- Use your real name and a phone number you can be reached on — riders call it during delivery.\n- Keep your password private. You are responsible for orders placed from your account.\n\n## Orders\n- An order can contain products from several shops. Each shop packs its own part, and the delivery charge is counted per shop.\n- A shop has a few minutes to confirm your order. If it does not, the order is cancelled and nothing is charged.\n- Shops set their own prices. All prices are in Taka (৳) and include discounts; the total you confirm at checkout is final.\n\n## Cancelling\n- You can cancel freely until a shop confirms the order.\n- After that you can ask for a cancellation; the shop or our team decides.\n- Once a rider has taken the order it can no longer be cancelled.\n\n## Delivery\n- Give the rider the delivery code shown in your order only after you have the goods in hand.\n- Check fresh goods at the door. If something is wrong, report it from the order within 24 hours.\n\n## Payment\nCash on delivery or card. Card payments are processed by our payment partner; we never see or store your card number.\n\n## Fair use\nDo not place fake orders, abuse riders or farmers, or misuse offers. We may suspend accounts that do.\n\n## Changes\nWe may update these terms; the date of the last change is shown on this page. Questions: Help centre → Contact us.", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "terms", 1, "শর্তাবলি", "Terms and conditions" },
                    { new Guid("00000000-0000-0000-0020-000000000002"), 2, "## অর্গানিক অপশনে বিক্রি\n- আসল নাম, জাতীয় পরিচয়পত্র (এনআইডি) ও খামারের তথ্য দিয়ে নিবন্ধন করুন। দোকান চালুর আগে আমাদের টিম এগুলো যাচাই করে।\n- একজন কৃষকের একটি দোকান। দোকানের ঠিকানা ও ম্যাপের পিন সঠিক রাখুন — রাইডার সেখান থেকেই পণ্য নেন।\n\n## পণ্য\n- শুধু নিজের উৎপাদিত বা তৈরি পণ্য বিক্রি করুন — সঠিক বর্ণনা, আসল ছবি ও সঠিক একক (কেজি, পিস, ডজন …) দিয়ে।\n- অবৈধ বা নিষিদ্ধ পণ্য বিক্রি করা যাবে না: মাদক, মদ, বন্যপ্রাণী ও এর মাংস বা অংশ, মাছ ধরার নিষেধাজ্ঞার আওতায় থাকা মাছ (যেমন জাটকা) এবং আইনে নিষিদ্ধ যেকোনো কিছু। এমন পণ্য আমরা ব্লক করি এবং দোকান বন্ধও করতে পারি।\n- আমাদের টিম পণ্যের নাম, বিবরণ বা ক্যাটাগরি সংশোধন করতে পারে; প্রতিটি পরিবর্তন আপনাকে জানানো হয়।\n\n## অর্ডার\n- প্রতিটি নতুন অর্ডার সময়মতো গ্রহণ বা বাতিল করুন; উত্তর না দিলে অর্ডার বাতিল হয়ে যায়।\n- তাজা ও ঠান্ডা পণ্য দ্রুত প্যাক করে অর্ডারে দেখানো সময়ের মধ্যে রাইডারকে দিন।\n- যা অর্ডার হয়েছে ঠিক তা-ই দিন। কোনো পণ্য শেষ হয়ে গেলে কম না পাঠিয়ে অর্ডারটি বাতিল করুন।\n\n## অভিযোগ ও জরিমানা\n- ডেলিভারির ২৪ ঘণ্টার মধ্যে ক্রেতা সমস্যা জানাতে পারেন। প্রতিটি অভিযোগের সৎ উত্তর দিন।\n- দোকানের দোষ হলে আমাদের টিম দোকানের আয় থেকে ক্রেতাকে টাকা ফেরত দিতে ও জরিমানা করতে পারে। বারবার জরিমানা হলে দোকান স্থগিত হয়।\n\n## টাকা\n- অর্ডার ডেলিভারি হলে প্ল্যাটফর্ম কমিশন (যদি থাকে) বাদে আপনার আয় ওয়ালেটে জমা হয়।\n- বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তুলুন; আমাদের টিম প্রতিটি অনুরোধ যাচাই করে পরিশোধ করে।\n\n## পরিবর্তন\nআমরা এই শর্তাবলি হালনাগাদ করতে পারি এবং অ্যাপে জানিয়ে দেব। প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।", "## Selling on Organic Option\n- Sign up with your real name, your National ID (NID) and your farm details. Our team checks them before your shop goes live.\n- One shop per farmer. Keep the shop's address and map pin correct — riders pick up there.\n\n## Products\n- Sell only what you grow or make yourself, honestly described, with real photos and the correct unit (kg, piece, dozen …).\n- Illegal or restricted goods are not allowed: drugs, alcohol, wildlife and its meat or parts, fish under a fishing ban (such as jatka), and anything else the law forbids. We block such listings and may close the shop.\n- Our team may correct a listing's title, description or category; you are notified of every change.\n\n## Orders\n- Accept or reject each new order in time; orders without an answer are cancelled.\n- Pack fresh and cold goods quickly and hand them to the rider by the time shown on the order.\n- Hand over exactly what was ordered. If something has run out, reject the order instead of sending less.\n\n## Complaints and fines\n- Customers can report problems within 24 hours of delivery. Answer every complaint honestly.\n- Where the shop is at fault, our team can refund the customer from the shop's earnings and add a fine. Repeated fines suspend the shop.\n\n## Money\n- Your earning for an order (after the platform commission, if any) reaches your wallet when the order is delivered.\n- Withdraw to bKash, Nagad, Rocket or a bank account; our team reviews and pays each request.\n\n## Changes\nWe may update these terms and will tell you in the app. Questions: Help centre → Contact us.", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "terms", 1, "কৃষকদের জন্য শর্তাবলি", "Terms for farmers" },
                    { new Guid("00000000-0000-0000-0020-000000000003"), 4, "## অর্গানিক অপশনে রাইডার হিসেবে কাজ\n- আসল নাম, জাতীয় পরিচয়পত্র, জন্মতারিখ এবং মোটরযানের ক্ষেত্রে বৈধ ড্রাইভিং লাইসেন্স দিয়ে নিবন্ধন করুন। অনলাইন হওয়ার আগে আমাদের টিম এগুলো যাচাই করে।\n- শিফট শুরুর সময় যে যানবাহন, ব্যাগ ও কোল্ড বক্স (থাকলে) উল্লেখ করেন, সেগুলো সঙ্গে রাখুন।\n\n## শিফট ও অফার\n- শুধু ডেলিভারি করতে পারলেই অনলাইন হোন। অনলাইন থাকার সময় কাছের অর্ডার দিতে আপনার অবস্থান আমাদের সাথে, আর ডেলিভারির সময় সংশ্লিষ্ট ক্রেতার সাথে শেয়ার হয়।\n- অফার অল্প সময়ের জন্য থাকে। এখনই পিকআপ করতে পারলে তবেই গ্রহণ করুন — ফিরিয়ে দেওয়া সমস্যা নয়, গ্রহণ করে ডেলিভারি না করা সমস্যা।\n\n## পিকআপ ও ডেলিভারি\n- দোকান থেকে রওনা দেওয়ার আগে অর্ডারের সাথে পণ্য মিলিয়ে নিন।\n- অর্ডার শুধু ক্রেতা (বা তাঁর নির্ধারিত ব্যক্তি)-কে দিন এবং তাঁর অ্যাপে দেখানো ডেলিভারি কোডটি নিন।\n- ঠান্ডা পণ্য কোল্ড বক্সে রাখুন, তাজা পণ্য পথে কোথাও না থেমে পৌঁছে দিন।\n\n## ক্যাশ অন ডেলিভারি\nঅ্যাপে দেখানো সঠিক পরিমাণ টাকা নিন। সংগ্রহ করা টাকা আপনার হাতে থাকা নগদ হিসেবে গণ্য হয়; নগদের সীমায় পৌঁছানোর আগে অ্যাপের নির্দেশমতো জমা দিন, নইলে নতুন অফার বন্ধ হয়ে যাবে।\n\n## সমস্যা হলে\nডেলিভারি শেষ করতে না পারলে **ডেলিভারি বাতিল** থেকে সঠিক কারণ (দুর্ঘটনা, ভুল পণ্য, পণ্য হারানো) দিন। মিথ্যা কারণ দিলে জরিমানা বা অ্যাকাউন্ট বন্ধ হতে পারে।\n\n## আয়\nঅর্ডার ডেলিভারি হলে আপনার ডেলিভারি আয় ওয়ালেটে জমা হয়। বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তুলুন।\n\n## নিরাপত্তা\nট্রাফিক আইন মানুন, মোটরবাইকে হেলমেট পরুন এবং চালানোর সময় ফোন ব্যবহার করবেন না। যেকোনো ডেলিভারির চেয়ে আপনার নিরাপত্তা বেশি জরুরি।", "## Riding with Organic Option\n- Sign up with your real name, National ID, date of birth and, for motor vehicles, a valid driving licence. Our team checks them before you can go online.\n- Keep the vehicle, bag and cold box (if any) you declare when you start a shift.\n\n## Shifts and offers\n- Go online only when you can deliver. While you are online your location is shared with us to offer you nearby orders, and with the customer while you deliver their order.\n- An offer waits only a short time. Accept it only if you can pick it up now — declining is fine, accepting and then not delivering is not.\n\n## Pickup and delivery\n- At the shop, check the items against the order before you leave.\n- Hand the order only to the customer (or the person they name) and ask for the delivery code shown in their app.\n- Keep cold goods in the cold box and deliver fresh goods without detours.\n\n## Cash on delivery\nCollect the exact amount shown. Cash you collect counts as cash in hand; deposit it as asked in the app before you reach your cash limit, or new offers stop.\n\n## Problems\nIf you cannot finish a delivery, use **Cancel delivery** with the true reason (accident, wrong product, items lost). False reasons can lead to fines or the end of your account.\n\n## Earnings\nYour delivery earnings reach your wallet when the order is delivered. Withdraw to bKash, Nagad, Rocket or a bank account.\n\n## Safety\nFollow traffic laws, wear a helmet on a motorbike and never ride while using the phone. Your safety comes before any delivery.", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "terms", 1, "রাইডারদের জন্য শর্তাবলি", "Terms for riders" },
                    { new Guid("00000000-0000-0000-0020-000000000004"), 7, "## আমরা কী তথ্য সংগ্রহ করি\n- অ্যাকাউন্ট: নাম, ফোন নম্বর, ই-মেইল, ভাষা এবং প্রোফাইল ছবি (যদি দেন)।\n- অর্ডার: ম্যাপ পিনসহ ডেলিভারির ঠিকানা, অর্ডারের ইতিহাস, রিভিউ ও অভিযোগ (আপনার দেওয়া ছবিসহ)।\n- কৃষক ও রাইডার: যাচাই ও পেমেন্টের জন্য জাতীয় পরিচয়পত্র, জন্মতারিখ, ড্রাইভিং লাইসেন্স ও টাকা তোলার তথ্য। পরিচয়পত্রের নম্বর এনক্রিপ্ট করে রাখা হয় এবং শুধু আমাদের যাচাই টিম দেখতে পায়।\n- অবস্থান: কাছের দোকান দেখাতে ক্রেতার অবস্থান (শুধু অ্যাপ খোলা থাকলে); রাইডারের অবস্থান অনলাইন থাকার সময়।\n\n## আমরা কীভাবে ব্যবহার করি\n- অর্ডার পরিচালনায়: দোকান পণ্য ও ডেলিভারির এলাকা দেখে, রাইডার ওই ডেলিভারির জন্য আপনার নাম, ফোন ও ঠিকানা দেখেন, আর অর্ডার পথে থাকার সময় ক্রেতা রাইডারের অবস্থান দেখেন।\n- পেমেন্ট পার্টনারের মাধ্যমে টাকা নেওয়া ও ফেরত দিতে। আমরা কখনো কার্ড নম্বর সংরক্ষণ করি না।\n- বাজার নিরাপদ রাখতে: যাচাই, প্রতারণা রোধ, অভিযোগ নিষ্পত্তি ও আইনি দায়িত্ব পালনে।\n- আপনার ভাষায় নোটিফিকেশন ও ই-মেইলে অর্ডারের খবর জানাতে।\n\n## যা আমরা কখনো করি না\nআমরা আপনার তথ্য বিক্রি করি না এবং ডেলিভারির প্রয়োজনের বাইরে অন্য ব্যবহারকারীকে দেখাই না।\n\n## কতদিন রাখি\nঅর্ডার ও পেমেন্টের রেকর্ড আইনে যতদিন রাখা বাধ্যতামূলক ততদিন রাখা হয়। নোটিফিকেশন কিছুদিন পর মুছে ফেলা হয়। অ্যাকাউন্ট বন্ধ করলে প্রোফাইল নিষ্ক্রিয় হয়, আর আইনে রাখা বাধ্যতামূলক নয় এমন ব্যক্তিগত তথ্য মুছে ফেলার অনুরোধ আমাদের করতে পারেন।\n\n## আপনার নিয়ন্ত্রণ\nযেকোনো সময় প্রোফাইল, ঠিকানা ও ভাষা বদলাতে পারেন, ফোনের সেটিংস থেকে লোকেশন বন্ধ করতে পারেন এবং অ্যাকাউন্ট → অ্যাকাউন্ট বন্ধ করুন থেকে অ্যাকাউন্ট বন্ধ করতে পারেন।\n\n## যোগাযোগ\nআপনার তথ্য নিয়ে প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।", "## What we collect\n- Account: name, phone number, e-mail, language and a profile photo if you add one.\n- Orders: delivery addresses with map pins, order history, reviews and complaints (with any photos you upload).\n- Farmers and riders: National ID, date of birth, driving licence and payout details, for verification and payments. ID numbers are stored encrypted and only our verification team sees them.\n- Location: a customer's location to show nearby shops (only while the app is open); a rider's location while they are online.\n\n## How we use it\n- To run orders: the shop sees the items and the delivery area, the rider sees your name, phone and address for that delivery, and the customer sees the rider's position while the order is on its way.\n- To take payments and refunds through our payment partners. We never store card numbers.\n- To keep the market safe: verification, fraud checks, complaints and our legal duties.\n- To send order updates by notification and e-mail in your language.\n\n## What we never do\nWe do not sell your data, and we do not show it to other users beyond what a delivery needs.\n\n## How long we keep it\nOrder and payment records are kept as long as the law requires. Notifications are removed after a while. When you close your account your profile is deactivated, and you can ask us to delete personal data the law does not require us to keep.\n\n## Your choices\nYou can change your profile, addresses and language at any time, turn off location in your phone's settings, and close your account under Account → Close account.\n\n## Contact\nQuestions about your data: Help centre → Contact us.", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "privacy", 2, "গোপনীয়তা নীতি", "Privacy policy" },
                    { new Guid("00000000-0000-0000-0020-000000000005"), 1, "## তাজা পণ্য (সবজি, ফল, মাছ, মাংস, দুধ, ডিম …)\nতাজা পণ্য ফেরত নেওয়া হয় না। পণ্য নষ্ট, ভুল বা কম এলে ডেলিভারির ২৪ ঘণ্টার মধ্যে ছবিসহ অর্ডার থেকে জানান। দোকানের দোষ হলে ওই পণ্যের টাকা ফেরত পাবেন।\n\n## দীর্ঘদিন ভালো থাকে এমন পণ্য (শস্য, মধু ও তেল, মসলা)\nএগুলো না খুলে ডেলিভারির ২৪ ঘণ্টার মধ্যে ফেরতও পাঠানো যায়। আমরা পণ্য নিয়ে আসার ব্যবস্থা করি এবং দোকান ফেরত পাওয়া নিশ্চিত করলে টাকা ফেরত দিই।\n\n## কীভাবে টাকা ফেরত দেওয়া হয়\n- ক্যাশ অন ডেলিভারি: টাকা আপনার অর্গানিক অপশন ওয়ালেটে জমা হয় (অ্যাকাউন্ট → ওয়ালেট)।\n- কার্ড: কার্ডে বা আপনার ওয়ালেটে — আপনার সাথে কথা বলে আমাদের টিম সিদ্ধান্ত নেয়।\n\n## বাতিল অর্ডার\nডেলিভারির আগে বাতিল হওয়া অর্ডারের জন্য কোনো টাকা কাটা হয় না। কার্ডে পরিশোধ করে থাকলে টাকা ফেরত দেওয়া হয়।\n\n## প্রশ্ন থাকলে\nঅর্ডার খুলে **সমস্যা জানান** চাপুন, অথবা সহায়তা কেন্দ্র → যোগাযোগ করুন।", "## Fresh goods (vegetables, fruit, fish, meat, dairy, eggs …)\nFresh goods are not taken back. If something arrives spoiled, wrong or short, report it from the order within 24 hours with a photo. When the shop is at fault you get your money back for those items.\n\n## Shelf-stable goods (grains, honey and oil, spices)\nThese can also be sent back unopened within 24 hours of delivery. We arrange the pickup and refund you once the shop confirms it has them back.\n\n## How refunds are paid\n- Cash on delivery: the amount is credited to your Organic Option wallet (Account → Wallet).\n- Card: back to the card or to your wallet — our team decides with you.\n\n## Cancelled orders\nOrders cancelled before delivery are never charged. If you paid by card, the payment is refunded.\n\n## Questions\nOpen the order and tap **Report a problem**, or use Help centre → Contact us.", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "refund-policy", 3, "ফেরত ও রিফান্ড নীতি", "Returns and refunds" },
                    { new Guid("00000000-0000-0000-0020-000000000006"), 7, "## খামার থেকে সরাসরি তাজা খাবার\nঅর্গানিক অপশন এমন একটি বাজার যেখানে বাংলাদেশের কৃষকেরা নিজেদের উৎপাদিত পণ্য সরাসরি আপনার কাছে বিক্রি করেন — সবজি, ফল, মাছ, মাংস, দুধ, মধু, মসলা ও আরও অনেক কিছু।\n\n## কীভাবে কাজ করে\n- কৃষকেরা যাচাইকৃত দোকান খোলেন এবং নিজেরাই দাম ঠিক করেন।\n- আপনি কাছের দোকান থেকে অর্ডার করেন; প্রতিটি দোকান অর্ডারের নিজের অংশ প্যাক করে।\n- আমাদের নিজস্ব রাইডার খামার থেকে পণ্য নিয়ে আপনার দরজায় পৌঁছে দেন, ঠান্ডা পণ্যের জন্য কোল্ড বক্সসহ।\n\n## কেন জরুরি\nমাঝের লোক ভাগ না নিলে কৃষকের আয় বাড়ে, আর আপনি পান কয়েক দিন নয়, কয়েক ঘণ্টা আগে তোলা খাবার।", "## Fresh food, straight from the farm\nOrganic Option is a marketplace where Bangladeshi farmers sell their own produce directly to you — vegetables, fruit, fish, meat, dairy, honey, spices and more.\n\n## How it works\n- Farmers open a verified shop and set their own prices.\n- You order from shops near you; every shop packs its part of the order.\n- Our own riders collect from the farms and bring it to your door, with cold boxes for chilled goods.\n\n## Why it matters\nFarmers earn more when no middlemen take a share, and you get food harvested hours — not days — ago.", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "about", 4, "অর্গানিক অপশন সম্পর্কে", "About Organic Option" }
                });

            migrationBuilder.InsertData(
                schema: "content",
                table: "FaqItems",
                columns: new[] { "Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0021-000000000001"), "না। অ্যাকাউন্ট ছাড়াই পণ্য দেখতে ও কার্টে রাখতে পারেন। শুধু অর্ডার দেওয়ার সময় লগইন করতে হয়, তখন কার্টটি আপনার অ্যাকাউন্টে চলে আসে।", "No. You can browse and fill your cart as a guest. You log in only to place the order, and your cart moves into your account.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "কেনাকাটার জন্য কি অ্যাকাউন্ট লাগবে?", "Do I need an account to shop?", 1, "orders" },
                    { new Guid("00000000-0000-0000-0021-000000000002"), "প্রতিটি দোকান নতুন অর্ডার নিশ্চিত করার জন্য কয়েক মিনিট সময় পায়। দোকান সাড়া না দিলে বা পণ্য না থাকলে অর্ডার বাতিল হয় এবং কোনো টাকা কাটা হয় না। নোটিফিকেশনে কারণ জানানো হয়।", "Each shop has a few minutes to confirm a new order. If it does not answer, or the goods are not available, the order is cancelled and you are not charged. The notification tells you the reason.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "আমার অর্ডার কেন বাতিল হলো?", "Why was my order cancelled?", 2, "orders" },
                    { new Guid("00000000-0000-0000-0021-000000000003"), "প্রতিটি দোকান থেকে আপনার ঠিকানার দূরত্ব অনুযায়ী, অর্ডারের প্রতিটি দোকানের জন্য একবার। নিশ্চিত করার আগেই চেকআউটে সঠিক চার্জ দেখানো হয়।", "By the distance from each shop to your address, once per shop in the order. Checkout shows the exact charge before you confirm.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "ডেলিভারি চার্জ কীভাবে হিসাব হয়?", "How is the delivery charge calculated?", 3, "delivery" },
                    { new Guid("00000000-0000-0000-0021-000000000004"), "আপনার অর্ডারে দেখানো একটি ছোট কোড। পণ্য হাতে পাওয়ার পরই কোডটি রাইডারকে দিন — এতে ডেলিভারি নিশ্চিত হয়।", "A short code in your order. Give it to the rider only after you have your goods in hand — it confirms the delivery.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "ডেলিভারি কোড কী?", "What is the delivery code?", 4, "delivery" },
                    { new Guid("00000000-0000-0000-0021-000000000005"), "ক্যাশ অন ডেলিভারি ও কার্ড। বিকাশ ও নগদ শিগগিরই আসছে।", "Cash on delivery and card. bKash and Nagad are coming soon.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "কোন কোন পদ্ধতিতে পেমেন্ট করা যায়?", "Which payment methods can I use?", 5, "payments" },
                    { new Guid("00000000-0000-0000-0021-000000000006"), "ডেলিভারির ২৪ ঘণ্টার মধ্যে অর্ডারটি খুলে **সমস্যা জানান** চাপুন। পণ্য ও কারণ বেছে নিয়ে ছবি যোগ করুন। সিদ্ধান্ত অ্যাপেই দেখতে পাবেন।", "Open the order within 24 hours of delivery and tap **Report a problem**. Choose the items and the reason and add photos. You see the decision in the app.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "পণ্য নষ্ট বা কম এসেছে। কী করব?", "Something was spoiled or missing. What do I do?", 6, "returns" },
                    { new Guid("00000000-0000-0000-0021-000000000007"), "**অ্যাকাউন্ট**-এ যান: সেখানে ম্যাপ পিনসহ ঠিকানা যোগ বা সম্পাদনা করুন এবং সেখানে বা উপরের মেনু থেকে ভাষা বদলান।", "Go to **Account**: add or edit addresses with a map pin, and switch the language there or in the top bar menu.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "ঠিকানা বা ভাষা কীভাবে বদলাব?", "How do I change my address or language?", 7, "account" },
                    { new Guid("00000000-0000-0000-0021-000000000008"), "প্রথমে এনআইডিসহ কৃষক প্রোফাইল, তারপর ম্যাপ পিনসহ দোকানের তথ্য দিন। আমাদের টিম যাচাই করলে দোকান চালু হয় — এর মধ্যে পণ্য যোগ করে রাখতে পারেন।", "Fill in your farmer profile with your NID, then your shop details with the map pin. Our team checks them and your shop goes live — you can add products meanwhile.", 2, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "কীভাবে দোকান খুলব?", "How do I open my shop?", 8, "shop" },
                    { new Guid("00000000-0000-0000-0021-000000000009"), "নিয়ম ভাঙলে, যেমন অবৈধ বা নিষিদ্ধ পণ্য কিংবা বিভ্রান্তিকর ছবি থাকলে, আমাদের টিম পণ্যটি ব্লক করে। কারণটি পণ্যের সাথে দেখানো হয়। ভুল মনে হলে আমাদের সাথে যোগাযোগ করুন।", "Our team blocks listings that break the rules, for example illegal or restricted goods or misleading photos. The reason is shown on the product. Contact us if you think it is a mistake.", 2, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "আমার পণ্য কেন ব্লক হলো?", "Why was my product blocked?", 9, "shop" },
                    { new Guid("00000000-0000-0000-0021-000000000010"), "সময়মতো গ্রহণ না করা অর্ডার নিজে থেকেই বাতিল হয়ে যায়। দোকান খোলা থাকলে নোটিফিকেশন চালু রাখুন, না হলে দোকান বন্ধ করে দিন।", "Orders not accepted in time are cancelled automatically. Keep notifications on while your shop is open, or switch the shop to closed.", 2, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "সময়মতো অর্ডার গ্রহণ না করলে কী হয়?", "What if I don't accept an order in time?", 10, "orders" },
                    { new Guid("00000000-0000-0000-0021-000000000011"), "পণ্য যোগ বা সম্পাদনার সময় দামের গাইডে আজকের বাজারদর এবং কাছের একই রকম দোকানের দাম দেখানো হয়।", "When you add or edit a product, the price guide shows today's market rate and what similar shops nearby charge.", 2, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "ন্যায্য দাম কীভাবে ঠিক করব?", "How do I set a fair price?", 11, "shop" },
                    { new Guid("00000000-0000-0000-0021-000000000012"), "অর্ডার ডেলিভারি হলেই আপনার আয় ওয়ালেটে জমা হয়। **ওয়ালেট** থেকে বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তোলার অনুরোধ করুন।", "Your earning for an order reaches your wallet once the order is delivered. Request a withdrawal to bKash, Nagad, Rocket or a bank account from **Wallet**.", 2, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "টাকা কখন পাব?", "When do I get paid?", 12, "wallet" },
                    { new Guid("00000000-0000-0000-0021-000000000013"), "অর্ডারের আগে ক্রেতার যা জানা দরকার — ডেলিভারির দিন, সর্বনিম্ন পরিমাণ, প্যাকিংয়ের ধরন। ছোট ও ভদ্রভাবে লিখুন; অ্যাপের বাইরে বিক্রির জন্য ফোন নম্বর দেবেন না।", "Anything customers should know before ordering — delivery days, minimum quantities, how you pack. Keep it short and polite, and no phone numbers for sales outside the app.", 2, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "দোকানের নোটিশে কী লিখতে পারি?", "What can I write in the shop notice?", 13, "safety" },
                    { new Guid("00000000-0000-0000-0021-000000000014"), "যানবাহন, ব্যাগ ও কোল্ড বক্সের তথ্য দিয়ে শিফট শুরু করুন। অনলাইন থাকলে কাছের অর্ডার অফার করা হয়; প্রতিটি অফার অল্প সময় থাকে।", "Start a shift with your vehicle, bag and cold box. While you are online we offer you orders near you; each offer waits only a short time.", 4, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "কীভাবে অর্ডার পাব?", "How do I get orders?", 14, "delivery" },
                    { new Guid("00000000-0000-0000-0021-000000000015"), "ডেলিভারি স্ক্রিন থেকে ফোন করুন এবং ঠিকানায় কয়েক মিনিট অপেক্ষা করুন। তবুও ডেলিভারি না হলে কারণসহ ব্যর্থ ডেলিভারি জানান; পরবর্তী সিদ্ধান্ত আমাদের টিম নেবে।", "Call from the delivery screen and wait a few minutes at the address. If you still cannot deliver, report a failed delivery with the reason; our team decides what happens next.", 4, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "ক্রেতা ফোন ধরছেন না। এখন কী করব?", "The customer is not answering. What now?", 15, "delivery" },
                    { new Guid("00000000-0000-0000-0021-000000000016"), "সম্ভবত আপনার হাতে থাকা নগদের সীমা পূর্ণ হয়েছে। **ওয়ালেট** থেকে সংগ্রহ করা টাকা জমা দিন; নিশ্চিত হলে আবার অফার আসবে।", "You may have reached your cash-in-hand limit. Deposit the cash you collected from **Wallet**; offers start again once it is confirmed.", 4, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "নতুন অফার পাচ্ছি না কেন?", "Why don't I get new offers?", 16, "wallet" },
                    { new Guid("00000000-0000-0000-0021-000000000017"), "আগে নিজেকে নিরাপদ করুন। তারপর **দুর্ঘটনা** কারণ দিয়ে ডেলিভারি বাতিল করুন — পিকআপের আগে হলে অর্ডারটি অন্য রাইডারের কাছে যাবে এবং আপনি অফলাইন হবেন।", "Get safe first. Then cancel the delivery with the reason **Accident** — before pickup the order goes to another rider and you go offline.", 4, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "দুর্ঘটনা ঘটেছে। কী করব?", "I had an accident. What should I do?", 17, "safety" },
                    { new Guid("00000000-0000-0000-0021-000000000018"), "অর্ডার ডেলিভারি হলেই ডেলিভারির আয় ওয়ালেটে জমা হয়। **ওয়ালেট** থেকে বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তুলুন।", "Delivery earnings reach your wallet when the order is delivered. Withdraw to bKash, Nagad, Rocket or a bank account from **Wallet**.", 4, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "আয় কখন পাব?", "When are my earnings paid?", 18, "wallet" },
                    { new Guid("00000000-0000-0000-0021-000000000019"), "**অ্যাকাউন্ট** খুলে **পাসওয়ার্ড বদলান** বেছে নিন।", "Open **Account** and choose **Change password**.", 7, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "পাসওয়ার্ড কীভাবে বদলাব?", "How do I change my password?", 19, "account" },
                    { new Guid("00000000-0000-0000-0021-000000000020"), "সহায়তা কেন্দ্রের নিচে **যোগাযোগ করুন** ব্যবহার করুন। আমরা ই-মেইলে উত্তর দিই।", "Use **Contact us** at the bottom of the help centre. We answer by e-mail.", 7, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "অর্গানিক অপশনের সাথে কীভাবে যোগাযোগ করব?", "How do I contact Organic Option?", 20, "other" }
                });

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Catalog.BannedTerms", "Comma-separated words that flag a product for the admin's check (illegal or restricted goods, en + bn)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "yaba, ganja, marijuana, cannabis, weed, heroin, cocaine, phensedyl, opium, alcohol, liquor, wine, whisky, beer, tiger, deer, venison, turtle, tortoise, pangolin, ivory, monitor lizard, wildlife, jatka, ইয়াবা, গাঁজা, হেরোইন, ফেনসিডিল, আফিম, মদ, হরিণ, কচ্ছপ, বন্যপ্রাণী, জাটকা", "string" },
                    { "Catalog.ExpiryReminderHours", "Default hours before a product expires at which the farmer is reminded (shops can choose their own)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "24", "integer" },
                    { "Catalog.ProductColorEnabled", "Show the optional colour field on products (farmer form and product page)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "true", "boolean" },
                    { "Delivery.NearbyNotifyMeters", "Tell the customer the rider is close when the rider is this many metres from the delivery address", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "400", "integer" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Products_NeedsReview",
                schema: "catalog",
                table: "Products",
                columns: new[] { "CreatedDateTime", "Id" },
                descending: new[] { true, false },
                filter: "\"ReviewedAt\" IS NULL AND \"IsDeleted\" = false");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Products_Color",
                schema: "catalog",
                table: "Products",
                sql: "\"Color\" IN ('red', 'green', 'yellow', 'orange', 'purple', 'white', 'black', 'brown', 'pink', 'mixed')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BlogPosts_Branch",
                schema: "content",
                table: "BlogPosts",
                sql: "\"Branch\" IN ('crops', 'vegetables', 'fruits', 'fisheries', 'livestock', 'poultry', 'dairy', 'beekeeping', 'other')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BlogPosts_Category",
                schema: "content",
                table: "BlogPosts",
                sql: "\"Category\" IN ('farming_tips', 'farmer_aid', 'rider_guide', 'news', 'health', 'plant_disease', 'agri_inputs', 'delivery_tips', 'rider_earnings', 'offers')");

            migrationBuilder.CreateIndex(
                name: "IX_AgriInputPrices_Type_EffectiveDate",
                schema: "content",
                table: "AgriInputPrices",
                columns: new[] { "Type", "EffectiveDate" },
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_ContentPages_Slug_Audience",
                schema: "content",
                table: "ContentPages",
                columns: new[] { "Slug", "Audience" },
                unique: true,
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_FaqItems_IsPublished_Topic_SortOrder",
                schema: "content",
                table: "FaqItems",
                columns: new[] { "IsPublished", "Topic", "SortOrder" },
                filter: "\"IsDeleted\" = false");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgriInputPrices",
                schema: "content");

            migrationBuilder.DropTable(
                name: "ContentPages",
                schema: "content");

            migrationBuilder.DropTable(
                name: "FaqItems",
                schema: "content");

            migrationBuilder.DropIndex(
                name: "IX_Products_NeedsReview",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Products_Color",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BlogPosts_Branch",
                schema: "content",
                table: "BlogPosts");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BlogPosts_Category",
                schema: "content",
                table: "BlogPosts");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Catalog.BannedTerms");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Catalog.ExpiryReminderHours");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Catalog.ProductColorEnabled");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Delivery.NearbyNotifyMeters");

            migrationBuilder.DropColumn(
                name: "MutedNotificationGroups",
                schema: "identity",
                table: "UserProfiles");

            migrationBuilder.DropColumn(
                name: "ExpiryReminderHours",
                schema: "shop",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "Notice",
                schema: "shop",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "BlockReason",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "Color",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ExpiryReminderSentAt",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "FlaggedTerms",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "ReviewedBy",
                schema: "catalog",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "NearbyNotifiedAt",
                schema: "delivery",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "Branch",
                schema: "content",
                table: "BlogPosts");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BlogPosts_Category",
                schema: "content",
                table: "BlogPosts",
                sql: "\"Category\" IN ('farming_tips', 'farmer_aid', 'rider_guide', 'news', 'health')");
        }
    }
}
