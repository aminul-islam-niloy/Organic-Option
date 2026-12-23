using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace OrganicOption.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SupportDesk : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.RenameColumn(
                name: "Title",
                schema: "content",
                table: "BlogPosts",
                newName: "TitleEn");

            migrationBuilder.RenameColumn(
                name: "Summary",
                schema: "content",
                table: "BlogPosts",
                newName: "SummaryEn");

            migrationBuilder.RenameColumn(
                name: "Content",
                schema: "content",
                table: "BlogPosts",
                newName: "ContentEn");

            migrationBuilder.CreateSequence(
                name: "SupportTicketNoSeq",
                schema: "content");

            migrationBuilder.AddColumn<string>(
                name: "Locale",
                schema: "content",
                table: "Feedbacks",
                type: "character varying(5)",
                maxLength: 5,
                nullable: false,
                defaultValue: "en");

            migrationBuilder.AlterColumn<Guid>(
                name: "AuthorId",
                schema: "content",
                table: "BlogPosts",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "ContentBn",
                schema: "content",
                table: "BlogPosts",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SummaryBn",
                schema: "content",
                table: "BlogPosts",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "TitleBn",
                schema: "content",
                table: "BlogPosts",
                type: "character varying(250)",
                maxLength: 250,
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateTable(
                name: "SupportTickets",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TicketNo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    PhoneNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    App = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Topic = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Subject = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Priority = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignedToId = table.Column<Guid>(type: "uuid", nullable: true),
                    Locale = table.Column<string>(type: "character varying(5)", maxLength: 5, nullable: false),
                    AccessKey = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    LastMessageAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UnreadForUser = table.Column<int>(type: "integer", nullable: false),
                    UnreadForSupport = table.Column<int>(type: "integer", nullable: false),
                    FirstAnsweredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Rating = table.Column<int>(type: "integer", nullable: true),
                    RatingNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastModifiedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastModifiedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    DeletedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportTickets", x => x.Id);
                    table.CheckConstraint("CK_SupportTickets_App", "\"App\" IN ('customer', 'farmer', 'rider', 'admin')");
                    table.CheckConstraint("CK_SupportTickets_Priority", "\"Priority\" IN ('low', 'normal', 'high', 'urgent')");
                    table.CheckConstraint("CK_SupportTickets_Rating", "\"Rating\" IS NULL OR \"Rating\" BETWEEN 1 AND 5");
                    table.CheckConstraint("CK_SupportTickets_Status", "\"Status\" IN ('open', 'answered', 'resolved', 'closed')");
                    table.CheckConstraint("CK_SupportTickets_Topic", "\"Topic\" IN ('account', 'orders', 'delivery', 'payments', 'returns', 'wallet', 'shop', 'safety', 'other')");
                    table.ForeignKey(
                        name: "FK_SupportTickets_Orders_OrderId",
                        column: x => x.OrderId,
                        principalSchema: "sales",
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SupportTickets_UserProfiles_AssignedToId",
                        column: x => x.AssignedToId,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_SupportTickets_UserProfiles_UserId",
                        column: x => x.UserId,
                        principalSchema: "identity",
                        principalTable: "UserProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "SupportMessages",
                schema: "content",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                    TicketId = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AuthorId = table.Column<Guid>(type: "uuid", nullable: true),
                    AuthorName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Body = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    PhotoUrl = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    CreatedDateTime = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SupportMessages", x => x.Id);
                    table.CheckConstraint("CK_SupportMessages_Kind", "\"Kind\" IN ('user', 'support', 'note')");
                    table.ForeignKey(
                        name: "FK_SupportMessages_SupportTickets_TicketId",
                        column: x => x.TicketId,
                        principalSchema: "content",
                        principalTable: "SupportTickets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "content",
                table: "BlogPosts",
                columns: new[] { "Id", "Audience", "AuthorId", "Branch", "Category", "ContentBn", "ContentEn", "CoverImageUrl", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "LastModifiedBy", "LastModifiedDateTime", "PublishedAt", "Slug", "Status", "SummaryBn", "SummaryEn", "TitleBn", "TitleEn", "ViewCount" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0022-000000000001"), 1, null, null, "news", "এখানে প্রতিটি দোকান একজন কৃষকের। আপনার খাবার কে ফলান, খামার কোথায় এবং অন্য ক্রেতারা কী বলছেন, সব দেখতে পাবেন।\n\n## যেভাবে কাজ করে\n- এক বা একাধিক দোকান থেকে পণ্য বাছাই করুন।\n- দোকান অর্ডার নিশ্চিত করে প্যাক করে।\n- আমাদের নিজস্ব রাইডার পণ্য নিয়ে আসেন। ম্যাপে রাইডারকে দেখতে পাবেন।\n- পণ্য হাতে পেলে তবেই ডেলিভারি কোড দিন।\n\n## কোনো সমস্যা হলে\n২৪ ঘণ্টার মধ্যে অর্ডারটি খুলে **সমস্যা জানান** চাপুন। ছবি দিলে সিদ্ধান্ত দ্রুত হয়।", "Every shop here belongs to one farmer. You see who grows your food, where the farm is and what other customers say.\n\n## How it works\n- Choose products from one or more shops.\n- The shop confirms your order and packs it.\n- One of our own riders picks it up. You follow the rider on the map.\n- Give the delivery code only when the goods are in your hands.\n\n## If something is wrong\nOpen the order within 24 hours and tap **Report a problem**. Add a photo, it makes the decision faster.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "welcome-to-organic-option", "published", "মাঠ থেকে আপনার দরজা পর্যন্ত একটি অর্ডার কীভাবে আসে।", "How an order travels from the field to your door.", "স্বাগতম: সরাসরি কৃষকের কাছ থেকে কিনুন", "Welcome: buy straight from the farmer", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000002"), 1, null, null, "news", "কার্টে রাখা পণ্য এখন কয়েক মিনিট আপনার জন্য ধরে রাখা হয়। কত সময় বাকি, কার্টেই দেখা যায়।\n\n- সময় শেষ হলেও পণ্য কার্টে থাকে। তখনও পাওয়া গেলে **আবার রেখে দিন** চাপুন।\n- চেকআউট খুললে অর্ডার শেষ করার জন্য সময় পাবেন।\n- শেষ পণ্যগুলো অন্য কারও কার্টে থাকলে কয়েক মিনিট পরে আবার দেখুন। তখন পাওয়া যেতে পারে।\n\nকার্টে রাখার পর দাম বদলালে আগের ও নতুন দাম দুটোই দেখানো হয়।", "Products in your cart are now kept for you for some minutes. The cart shows how much time is left.\n\n- When the time is over, the products stay in your cart. Tap **Keep for me again** if they are still free.\n- When you open the checkout you get time to finish your order.\n- If somebody else has the last ones, look again a few minutes later. They may be free again.\n\nIf a price changed since you added a product, the cart shows the old and the new price.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 11, 23, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "your-cart-now-keeps-your-products", "published", "আপনি কেনাকাটা করার সময় শেষ কেজিটি আর কেউ নিয়ে যেতে পারবে না।", "Nobody can buy the last kilo away while you are still shopping.", "নতুন: কার্ট এখন আপনার জন্য পণ্য ধরে রাখে", "New: your cart keeps your products for you", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000003"), 1, null, null, "offers", "## ১. বিক্রির সময় শেষের দিকে\nযে ভালো পণ্য তাড়াতাড়ি খেতে হবে, কৃষকেরা সেগুলোর দাম কমিয়ে দেন। **অফার** অংশে দেখুন এবং আজ বা কাল রান্না করুন।\n\n## ২. কাছের দোকান\nডেলিভারি চার্জ দূরত্বের ওপর নির্ভর করে। সব মিলিয়ে কাছের দোকানই অনেক সময় সবচেয়ে সাশ্রয়ী।\n\n## ৩. এক দোকান, এক ডেলিভারি\nচার্জ দোকানপ্রতি হিসাব হয়। একই দোকান থেকে বেশি কিনলে দ্বিতীয় চার্জ বাঁচে।\n\nপ্রতিটি পণ্যে কত সাশ্রয় হলো, কার্টেই দেখা যায়।", "## 1. Selling time ends soon\nFarmers lower the price of good products that must be eaten soon. Look under **Offers** and cook them today or tomorrow.\n\n## 2. Shops near you\nThe delivery charge depends on the distance. A shop close to you is often the cheapest choice in total.\n\n## 3. One shop, one trip\nThe charge is counted per shop. Buying more from the same shop saves a second delivery charge.\n\nYour cart shows how much you save on every product.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 11, 24, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "how-to-find-the-best-offers", "published", "একই তাজা খাবার কম দামে পাওয়ার তিনটি জায়গা।", "Three places where you pay less for the same fresh food.", "সেরা অফার কীভাবে খুঁজে পাবেন", "How to find the best offers", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000004"), 1, null, null, "health", "- **শাক:** হলুদ পাতা ফেলে শুকনো কাপড় বা কাগজে মুড়ে ফ্রিজে রাখুন। রান্নার ঠিক আগে ধুয়ে নিন।\n- **আলু, পেঁয়াজ, রসুন:** ফ্রিজে নয়, শুকনো, অন্ধকার ও বাতাস চলাচল করে এমন জায়গায়। আলু ও পেঁয়াজ আলাদা রাখুন।\n- **টমেটো:** পাকা পর্যন্ত ফ্রিজের বাইরে রাখুন।\n- **ধনেপাতা, পুদিনা:** অল্প পানিসহ গ্লাসে দাঁড় করিয়ে রাখুন।\n- **মাছ ও মাংস:** সঙ্গে সঙ্গে ফ্রিজে রাখুন, অথবা এক বেলার মতো ভাগ করে ডিপ ফ্রিজে রাখুন।\n\nখাওয়ার আগে সব ফল ও সবজি প্রবহমান পানিতে ধুয়ে নিন, খোসা ছাড়ালেও।", "- **Leafy greens:** remove yellow leaves, wrap in a dry cloth or paper, keep in the fridge. Wash just before cooking.\n- **Potatoes, onions, garlic:** a dry, dark and airy place, not the fridge. Keep potatoes and onions apart.\n- **Tomatoes:** outside the fridge until ripe.\n- **Herbs:** stand them in a glass with a little water.\n- **Fish and meat:** put into the fridge at once, or freeze in portions for one meal.\n\nWash all fruit and vegetables under running water before you eat them, also those you peel.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 11, 25, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "keep-vegetables-fresh-longer", "published", "খাবার ও টাকা বাঁচানোর সহজ কিছু অভ্যাস।", "Simple storage habits that save food and money.", "শাকসবজি বেশি দিন তাজা রাখুন", "Keep vegetables fresh longer", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000005"), 1, null, null, "news", "মৌসুমের খাবারের স্বাদ ভালো, দামও সাধারণত কম।\n\n- **সবজি:** ফুলকপি, বাঁধাকপি, টমেটো, গাজর, শিম, মুলা, পালংশাক, লাউ, নতুন আলু।\n- **ফল:** পেয়ারা, বরই, পেঁপে, কলা।\n- **বিশেষ:** শীতের সকালের খেজুরের রস ও খেজুরের গুড়।\n\nকাঁচা খেজুরের রসে নিপাহ ভাইরাস থাকতে পারে। রস ভালো করে ফুটিয়ে খান, অথবা গুড় বেছে নিন।", "Food in season tastes better and usually costs less.\n\n- **Vegetables:** cauliflower, cabbage, tomato, carrot, beans, radish, spinach, bottle gourd, new potatoes.\n- **Fruit:** guava, jujube (boroi), papaya, banana.\n- **Specials:** date palm juice and khejur gur from the winter mornings.\n\nRaw date palm juice can carry the Nipah virus. Please drink it only after boiling, or choose gur.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 11, 26, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "what-is-in-season-in-winter", "published", "বাংলাদেশে সবজির সবচেয়ে ভালো সময় শীতকাল।", "Winter is the best time for vegetables in Bangladesh.", "এই শীতে কী কী পাওয়া যায়", "What is in season this winter", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000006"), 2, null, "vegetables", "plant_disease", "## লক্ষণ\n- পাতায় কালচে, ভেজা ভেজা দাগ, বেশির ভাগ সময় কিনারা থেকে শুরু।\n- সকালে পাতার নিচে সাদা আস্তরণ।\n- কয়েক দিনেই গাছ ঢলে পড়ে, আলু ও ফল বাদামি হয়ে যায়।\n\n## করণীয়\n- আক্রান্ত গাছ তুলে মাটিতে পুঁতে বা পুড়িয়ে ফেলুন। জমিতে ফেলে রাখবেন না।\n- সন্ধ্যায় সেচ দেবেন না। মাটি ভেজা থাকবে, তবে পানি জমবে না।\n- আগামী মৌসুমে সুস্থ, প্রত্যয়িত বীজ নিন এবং এই জমিতে অন্য ফসল করুন।\n- পাতা ভেজা থাকলে জমিতে কাজ করবেন না।\n\n## ওষুধ\nএখন কোন ছত্রাকনাশক কতটুকু লাগবে, **উপজেলা কৃষি অফিসে** জেনে নিন। মাস্ক ও গ্লাভস পরুন, আর ফসল তোলার আগে নির্ধারিত দিন অপেক্ষা করুন।", "## Signs\n- Dark, wet-looking spots on the leaves, often from the edge.\n- White growth under the leaf in the morning.\n- Plants collapse within days, tubers and fruit turn brown.\n\n## What to do\n- Take out sick plants and bury or burn them. Do not leave them in the field.\n- Stop watering in the evening. Keep the soil moist, not wet.\n- Use healthy, certified seed next season and change the crop on this land.\n- Do not work in the field while the leaves are wet.\n\n## Medicine\nAsk your **Upazila Agriculture Office** which fungicide is right now and how much. Wear a mask and gloves, and keep the waiting days before harvest.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 11, 27, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "late-blight-of-potato-and-tomato", "published", "কুয়াশা ও ঠান্ডায় এই রোগ ছড়ায়। প্রতিদিন সকালে জমি দেখুন।", "Foggy, cool days help this disease. Look at your field every morning.", "আলু ও টমেটোর নাবি ধসা রোগ", "Late blight of potato and tomato", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000007"), 2, null, "crops", "plant_disease", "## লক্ষণ\n- চোখের মতো দাগ: মাঝখানে ছাই রঙের, কিনারা বাদামি।\n- পরে শিষের গোড়া কালো হয়ে যায় এবং ধান চিটা হয়।\n\n## করণীয়\n- বেশি ইউরিয়া দেবেন না। কয়েক কিস্তিতে অল্প অল্প করে দিন।\n- জমিতে কিছু পানি ধরে রাখুন, শুকনো জমিতে ব্লাস্ট বাড়ে।\n- ব্লাস্ট সহনশীল জাতের বীজ নিন। আপনার এলাকার তালিকা কৃষি অফিসে পাবেন।\n- দিনে গরম, রাতে ঠান্ডা ও শিশির পড়লে জমির দিকে বেশি খেয়াল রাখুন।\n\nদাগ দেখামাত্র উপসহকারী কৃষি কর্মকর্তাকে জানান। শিষের গোড়া আক্রান্ত হলে প্রায়ই দেরি হয়ে যায়।", "## Signs\n- Spots like an eye: grey in the middle, brown at the edge.\n- Later the neck of the panicle turns dark and the grains stay empty.\n\n## What to do\n- Do not give too much urea. Split it into several small doses.\n- Keep some water in the field, a dry field makes blast worse.\n- Use seed of a variety that resists blast. Your agriculture office has the list for your area.\n- Watch the field closely when days are warm and nights are cool with dew.\n\nCall the block supervisor as soon as you see the spots. At the neck stage it is often too late.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 11, 28, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "rice-blast-early-signs", "published", "পাতায় চোখের মতো দাগই প্রথম সতর্কতা।", "Eye-shaped spots on the leaf are the first warning.", "ধানের ব্লাস্ট রোগ: আগেই চিনুন", "Rice blast: see it early", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000008"), 2, null, "fisheries", "farmer_aid", "- পানি ঠান্ডা থাকলে **খাবার কম দিন**, এবং দুপুরে দিন। বেঁচে যাওয়া খাবার তুলে ফেলুন।\n- প্রতি সপ্তাহে **মাছ দেখুন**। লাল দাগ, ঘা বা ধীরে চলাফেরা রোগের লক্ষণ।\n- **বেশি মাছ রাখবেন না।** সবচেয়ে ঠান্ডা সময়ের আগে কিছু মাছ বিক্রি করুন।\n- **চুন** রোগ কমায়, তবে পরিমাণ মাটি ও পানির ওপর নির্ভর করে। আগে উপজেলা মৎস্য অফিসে জেনে নিন।\n- যে ডালপালা পানিতে রোদ আসতে দেয় না, সেগুলো ছেঁটে দিন।\n\nসকালে মাছ পানির ওপরে ভেসে খাবি খেলে অক্সিজেনের অভাব। সঙ্গে সঙ্গে নতুন পানি দিন বা পানি নাড়ুন।", "- **Feed less** when the water is cold, and feed at midday. Remove what is left over.\n- **Check the fish** every week. Red spots, wounds or slow swimming are signs of disease.\n- **Do not overstock.** Sell part of the fish before the coldest weeks.\n- **Lime** helps against disease, but the amount depends on the soil and water. Ask the Upazila Fisheries Office first.\n- Cut branches that keep the sun away from the water.\n\nFish that come to the surface in the morning need air: add fresh water or move the water at once.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 11, 29, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "fish-pond-care-in-winter", "published", "ঠান্ডা পানিতে মাছ কম খায়। বেশি খাবার পুকুর নষ্ট করে।", "Fish eat less in cold water. Too much feed spoils the pond.", "শীতকালে মাছের পুকুরের যত্ন", "Care for your fish pond in winter", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000009"), 2, null, "poultry", "plant_disease", "## লক্ষণ\nমুরগি খাওয়া বন্ধ করে, শ্বাসকষ্ট হয়, সবুজ পায়খানা করে বা ঘাড় বেঁকে যায়। কয়েক দিনে অনেক মুরগি মারা যায়।\n\n## খামার রক্ষা\n- সময়মতো টিকা দিন। উপজেলা প্রাণিসম্পদ অফিস টিকার সূচি ও টিকা দেয়।\n- নতুন মুরগি দুই সপ্তাহ আলাদা রাখুন।\n- খামারের জন্য আলাদা জুতা রাখুন এবং প্রতিদিন খাবারের পাত্র পরিষ্কার করুন।\n- বুনো পাখি ও বাইরের মানুষ ঢুকতে দেবেন না।\n\n## মুরগি অসুস্থ হলে\nসঙ্গে সঙ্গে আলাদা করুন, মৃত মুরগি গভীরে পুঁতে ফেলুন এবং প্রাণিসম্পদ অফিসে জানান। **অসুস্থ মুরগি কখনো বিক্রি করবেন না।** অর্গানিক অপশনে এটি নিষিদ্ধ এবং এতে রোগ ছড়ায়।", "## Signs\nBirds stop eating, breathe with difficulty, have green droppings or a twisted neck. Many die within days.\n\n## Protect the flock\n- Vaccinate on time. The Upazila Livestock Office gives the plan and the vaccine.\n- Keep new birds apart for two weeks.\n- Use separate shoes for the shed and clean feeders every day.\n- Keep wild birds and visitors out.\n\n## When birds fall ill\nSeparate them at once, bury dead birds deep and call the livestock office. **Never sell sick birds.** It is forbidden on Organic Option and it spreads the disease.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 11, 30, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "protect-poultry-from-newcastle", "published", "এর চিকিৎসা নেই, তবে টিকা দিলে খামার নিরাপদ থাকে।", "There is no cure, but a vaccine protects the flock.", "হাঁস-মুরগিকে রানীক্ষেত রোগ থেকে বাঁচান", "Protect your poultry from Newcastle disease", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000010"), 2, null, "vegetables", "farming_tips", "- রোদ বাড়ার আগে, ভোরে ফসল তুলুন।\n- তোলার পরই ছায়ায় রাখুন। বন্ধ বস্তায় রোদে ফেলে রাখবেন না।\n- বাছাই করুন: একটি নষ্ট টমেটো পুরো ব্যাগ নষ্ট করে।\n- ক্রেট বা ছিদ্রযুক্ত কাগজের ব্যাগ ব্যবহার করুন। ভারী জিনিস নিচে, নরম জিনিস ওপরে।\n- প্রতিটি ব্যাগে অর্ডার নম্বর লিখুন।\n- দেওয়ার আগে আবার ওজন করুন। যতটুকু অর্ডার, ঠিক ততটুকুই দিন।\n\nঅর্ডারে দেখানো সময়ের আগেই তাজা ও ঠান্ডা পণ্য রাইডারের হাতে দিন।", "- Harvest early in the morning, before the sun is strong.\n- Put the goods into the shade at once. Never leave them in a closed sack in the sun.\n- Sort: one bad tomato spoils the whole bag.\n- Use crates or paper bags with holes. Heavy goods go below, soft ones on top.\n- Write the order number on every bag.\n- Weigh again before you hand it over. Give exactly what was ordered.\n\nHand fresh and cold goods to the rider before the time shown on the order.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 12, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "harvest-and-pack-for-delivery", "published", "ভালো প্যাকিং মানে ভালো রিভিউ আর কম অভিযোগ।", "Good packing means better reviews and fewer complaints.", "তাজা পৌঁছানোর জন্য ফসল তোলা ও প্যাকিং", "Harvest and pack so that it arrives fresh", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000011"), 2, null, null, "farming_tips", "## ছবি\n- দিনের আলো, পরিষ্কার পটভূমি, ফ্ল্যাশ ছাড়া।\n- আজকের আসল পণ্যের ছবি দিন। ইন্টারনেটের ছবি দিলে অভিযোগ আসে এবং পণ্য ব্লক হতে পারে।\n- একটি কাছ থেকে, আরেকটি হাত বা বাটির পাশে তুলুন, যাতে আকার বোঝা যায়।\n\n## দাম\n- পণ্যের ফর্মে আজকের বাজারদরসহ **দামের নির্দেশনা** দেখা যায়।\n- বিক্রির সময় শেষ হয়ে এলে অল্প ছাড় দিন। ফেলে দেওয়ার চেয়ে কমে বিক্রি ভালো।\n- স্টক ঠিক রাখুন। তাহলে যা আছে তার বেশি কখনো বিক্রি হবে না।", "## Photo\n- Daylight, a clean background, no flash.\n- Show the real goods of today. A photo from the internet leads to complaints and may be blocked.\n- Take one photo near and one with your hand or a bowl, so that the size is clear.\n\n## Price\n- The product form shows a **price guide** with today's market price.\n- Give a small discount when the selling time ends soon. Selling cheaper is better than throwing away.\n- Keep your stock right. The app then never sells more than you have.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 12, 2, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "photos-and-prices-that-sell", "published", "ক্রেতা পণ্য ছুঁয়ে দেখতে পারেন না। ছবি ও দামই আপনার হয়ে কথা বলে।", "Customers cannot touch your goods. The photo and the price speak for you.", "যে ছবি ও দামে বিক্রি বাড়ে", "Photos and prices that sell", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000012"), 2, null, "crops", "agri_inputs", "১. ছায়াযুক্ত উঁচু জায়গা বাছাই করুন, যেখানে পানি জমে না।\n২. স্তর করুন: শুকনো খড় ও পাতা, তারপর সবুজ বর্জ্য ও গোবর, তারপর অল্প মাটি।\n৩. নিংড়ানো কাপড়ের মতো ভেজা রাখুন, বেশি ভেজা নয়। বৃষ্টি থেকে ঢেকে রাখুন।\n৪. ১০ থেকে ১৫ দিন পর পর উল্টে দিন।\n৫. দুই থেকে তিন মাসে সার কালচে, ঝুরঝুরে হয় এবং মাটির মতো গন্ধ আসে। তখন ব্যবহার করা যায়।\n\nরোগাক্রান্ত গাছ, প্লাস্টিক বা মাছ-মাংসের বর্জ্য দেবেন না। কম্পোস্ট সব সারের বিকল্প নয়: আপনার জমিতে কী দরকার, কৃষি অফিসে মাটি পরীক্ষা করলে জানা যায়।", "1. Choose a shady, raised place that does not flood.\n2. Make layers: dry straw and leaves, then green waste and cow dung, then a little soil.\n3. Keep it moist like a squeezed cloth, not wet. Cover it against rain.\n4. Turn the heap every 10 to 15 days.\n5. After two to three months it is dark, loose and smells like earth. Now it is ready.\n\nDo not put in sick plants, plastic, or meat and fish waste. Compost does not replace every fertilizer: a soil test at the agriculture office shows what your land needs.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 12, 3, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "compost-from-farm-waste", "published", "বিনা খরচের সার, যা মাটিকে প্রাণবন্ত রাখে।", "Free fertilizer that keeps your soil alive.", "খামারের বর্জ্য থেকে কম্পোস্ট সার", "Make compost from farm waste", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000013"), 4, null, null, "delivery_tips", "- পিকআপ নিশ্চিত করার আগে দোকানে ব্যাগ গুনে অর্ডারের সাথে মিলিয়ে নিন।\n- ভারী জিনিস নিচে, ডিম ও নরম ফল ওপরে রাখুন।\n- মাছ, মাংস ও দুধ সবজি থেকে আলাদা রাখুন, কোল্ড বক্স থাকলে তাতে রাখুন।\n- ব্যাগ ভালো করে বন্ধ করুন, রোদ ও ধুলায় খাবার দ্রুত নষ্ট হয়।\n- স্পিড ব্রেকার ও ভাঙা রাস্তায় ধীরে চালান।\n\nকিছু নষ্ট হলে ক্রেতাকে সত্যি কথা বলুন এবং ডেলিভারিতে লিখুন। লুকাবেন না।", "- Count the bags at the shop and compare them with the order before you confirm the pickup.\n- Heavy goods below, eggs and soft fruit on top.\n- Keep fish, meat and milk apart from vegetables, in the cold box if you have one.\n- Close the bag well, sun and dust spoil food quickly.\n- Drive slowly over speed breakers and broken roads.\n\nIs something damaged? Tell the customer honestly and write it in the delivery. Do not hide it.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 12, 4, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "carry-fresh-food-safely", "published", "কিছু অভ্যাস, যা আপনার রেটিং ভালো রাখে।", "A few habits that keep your rating high.", "তাজা খাবার অক্ষত রেখে পৌঁছান", "Carry fresh food without damage", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000014"), 4, null, null, "rider_guide", "- সব সময় হেলমেট পরুন এবং ফিতা লাগান।\n- কুয়াশায় দিনেও লাইট জ্বালান। উজ্জ্বল রঙের পোশাক পরুন।\n- সামনের গাড়ি থেকে দ্বিগুণ দূরত্ব রাখুন। ভেজা রাস্তায় ব্রেক দেরিতে কাজ করে।\n- চালানোর সময় ফোন ব্যবহার করবেন না। ম্যাপ দেখতে রাস্তার পাশে থামুন।\n- শিফট শুরুর আগে ব্রেক, টায়ার ও লাইট দেখে নিন।\n\n## দুর্ঘটনা ঘটলে\nআগে নিজেকে নিরাপদ করুন এবং **৯৯৯**-এ ফোন করুন। তারপর **দুর্ঘটনা** কারণ দিয়ে ডেলিভারি বাতিল করুন। পিকআপের আগে হলে অর্ডার অন্য রাইডারের কাছে যায়।", "- Always wear a helmet and close the strap.\n- Switch on the light in fog, also during the day. Wear something bright.\n- Double your distance to the vehicle in front. Brakes work later on wet roads.\n- Do not use the phone while driving. Stop at the side to look at the map.\n- Check brakes, tyres and lights before the shift.\n\n## If there is an accident\nGet safe first and call **999**. Then cancel the delivery with the reason **Accident**. Before the pickup the order goes to another rider.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 12, 5, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "ride-safely-in-fog-and-rain", "published", "কোনো ডেলিভারিই দুর্ঘটনার চেয়ে বড় নয়।", "No delivery is worth an accident.", "কুয়াশা ও বৃষ্টিতে নিরাপদে চালান", "Ride safely in fog and rain", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000015"), 4, null, null, "rider_earnings", "- **দোকানের কাছে অপেক্ষা করুন।** কাছের খালি রাইডারই আগে অফার পান।\n- **রান্নার সময় অনলাইনে থাকুন।** সকাল ও শেষ বিকেলে সবচেয়ে বেশি অর্ডার আসে।\n- **ঠিক ব্যাগ নিন।** বড় ব্যাগে ভারী অর্ডারও পাবেন, কোল্ড বক্স থাকলে মাছ, মাংস ও দুধ পাবেন।\n- **অফারে সঙ্গে সঙ্গে সাড়া দিন।** সময় প্রায় এক মিনিট।\n- **সময়মতো নগদ টাকা জমা দিন।** ওয়ালেটে দেখানো সীমার বেশি নগদ থাকলে নতুন অফার আসে না।\n- **ভদ্র থাকুন।** ভালো রেটিং আপনার মান বাড়ায়।", "- **Wait near shops.** The nearest free rider gets the offer first.\n- **Go online when people cook.** The morning and the late afternoon are the busiest.\n- **Take the right bag.** A large bag gets heavy orders too, a cold box gets fish, meat and milk.\n- **Answer offers at once.** You have about a minute.\n- **Deposit your cash in time.** Above the limit in your wallet you get no new offers.\n- **Be polite.** Good ratings bring better standing.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 12, 6, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "earn-more-with-every-shift", "published", "কোথায় ও কখন অনলাইনে আসছেন, সেটাই পার্থক্য গড়ে।", "Where and when you go online makes the difference.", "প্রতি শিফটে বেশি আয় করুন", "Earn more with every shift", 0 },
                    { new Guid("00000000-0000-0000-0022-000000000016"), 4, null, null, "rider_guide", "১. ডেলিভারিতে সঠিক টাকার পরিমাণ দেখা যায়। ফোন করার সময় ক্রেতাকে জানান।\n২. পণ্য দিন এবং ক্রেতাকে দেখে নিতে দিন।\n৩. ক্রেতার সামনে টাকা গুনুন।\n৪. অ্যাপ চাইলে ডেলিভারি কোড নিন, তারপর নিশ্চিত করুন।\n৫. টাকাটি এখন ওয়ালেটের **হাতে নগদ** অংশে।\n৬. টাকা জমা দিয়ে ওয়ালেট থেকে রেফারেন্স পাঠান। আমাদের টিম নিশ্চিত করবে।\n\nঅ্যাপে যা দেখায় তার বেশি নেবেন না। বকশিশ দিলে নিতে পারেন, কিন্তু কখনো চাইবেন না।", "1. The delivery shows the exact amount. Tell it to the customer when you call.\n2. Hand over the goods and let the customer look at them.\n3. Count the money in front of the customer.\n4. Ask for the delivery code if the app wants one, then confirm.\n5. The amount is now in **Cash in hand** in your wallet.\n6. Deposit it and send the reference from the wallet. Our team confirms it.\n\nNever take more than the app shows. Tips are fine, but never ask for them.", null, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, null, null, new DateTimeOffset(new DateTime(2026, 12, 7, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "cash-on-delivery-step-by-step", "published", "গুনুন, নিশ্চিত করুন, জমা দিন। হিসাব সব সময় ঠিক থাকবে।", "Count, confirm, deposit. So your account is always right.", "ক্যাশ অন ডেলিভারি, ধাপে ধাপে", "Cash on delivery, step by step", 0 }
                });

            migrationBuilder.InsertData(
                schema: "content",
                table: "ContentPages",
                columns: new[] { "Id", "Audience", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "Slug", "SortOrder", "TitleBn", "TitleEn" },
                values: new object[] { new Guid("00000000-0000-0000-0020-000000000007"), 1, "## আমরা কোথায় পৌঁছে দিই\nপ্রতিটি দোকান কত দূরে, তা দেখানো হয়। নিরাপদে পৌঁছানোর জন্য দোকান বেশি দূরে হলে সেখান থেকে অর্ডার করা যায় না।\n\n## খরচ কত\n- চার্জ দোকান থেকে আপনার ঠিকানার দূরত্বের ওপর নির্ভর করে এবং দোকানপ্রতি একবার হিসাব হয়।\n- বড় বা জীবন্ত পণ্য বহনের খরচ বেশি হতে পারে।\n- প্রতিটি পণ্যের **ডেলিভারি** অংশে চার্জের তালিকা আছে, আর অর্ডারের আগেই চেকআউটে সঠিক চার্জ দেখা যায়।\n\n## কত সময় লাগে\nদোকান আগে অর্ডার নিশ্চিত করে প্যাক করে, তারপর কাছের খালি রাইডার নিয়ে আসেন। অর্ডারে সম্ভাব্য সময় দেখা যায় এবং ম্যাপে রাইডারকে দেখতে পাবেন।\n\n## আপনার দরজায়\n- ফোন চালু রাখুন। কাছে এলে রাইডার ফোন করেন।\n- পণ্য দেখে নিন, তারপর ডেলিভারি কোড দিন এবং নগদ বেছে নিলে টাকা দিন।\n\n## বাসায় কেউ না থাকলে\nরাইডার ফোন করার চেষ্টা করেন। অর্ডার দেওয়া না গেলে ডেলিভারি ব্যর্থ হয় এবং আমাদের টিম যোগাযোগ করে। তাজা পণ্য দ্বিতীয়বারের জন্য রাখা যায় না।", "## Where we deliver\nA shop shows how far away it is. If a shop is too far for a safe delivery, you cannot order from it.\n\n## What it costs\n- The charge depends on the distance from the shop to your address and is counted once per shop.\n- Large or living goods can cost more to carry.\n- You see the price table under **Delivery** on every product, and the exact charge at checkout before you order.\n\n## How long it takes\nThe shop first confirms and packs your order, then the nearest free rider picks it up. You see the expected time on the order and follow the rider on the map.\n\n## At your door\n- Please keep your phone on. The rider calls when they are near.\n- Look at the goods, then give the delivery code and pay if you chose cash.\n\n## If nobody is at home\nThe rider tries to call you. If the order cannot be handed over, the delivery fails and our team contacts you. Fresh goods cannot be stored for a second try.", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "delivery-policy", 5, "ডেলিভারি নীতি", "Delivery policy" });

            migrationBuilder.UpdateData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000020"),
                columns: new[] { "AnswerBn", "AnswerEn" },
                values: new object[] { "যেকোনো পাতার উপরে **সহায়তা** আইকন চেপে **আমাদের লিখুন** বেছে নিন। একই কথোপকথনে আমাদের উত্তর দেখতে পাবেন এবং নোটিফিকেশন পাবেন।", "Tap the **help** icon at the top of any page and choose **Write to us**. You see our answer in the same conversation and get a notification." });

            migrationBuilder.InsertData(
                schema: "content",
                table: "FaqItems",
                columns: new[] { "Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0021-000000000021"), "কয়েক মিনিট, কত সময় বাকি তা কার্টে দেখা যায়। এরপরও পণ্য কার্টে থাকে, তবে অন্য ক্রেতারাও কিনতে পারেন। তখনও পাওয়া গেলে **আবার রেখে দিন** চাপুন।", "For some minutes, the cart shows the time left. After that the products stay in your cart, but other customers can buy them too. Tap **Keep for me again** if they are still free.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "কার্ট কতক্ষণ পণ্য ধরে রাখে?", "How long does my cart keep the products?", 21, "orders" },
                    { new Guid("00000000-0000-0000-0021-000000000022"), "অর্ডার সম্পাদনা করা যায় না। দোকান নিশ্চিত করার আগ পর্যন্ত বিনা খরচে বাতিল করে আবার অর্ডার করতে পারেন।", "An order cannot be edited. Until the shop confirms it you can cancel it for free and order again.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "অর্ডার দেওয়ার পর কি বদলানো যায়?", "Can I change my order after placing it?", 22, "orders" },
                    { new Guid("00000000-0000-0000-0021-000000000023"), "অভিযোগ গৃহীত হলে টাকা সঙ্গে সঙ্গে আপনার ওয়ালেটে আসে। কার্ডে পরিশোধ করা অর্ডার বাতিল হলে আমাদের টিম কার্ডে টাকা ফেরত পাঠায় এবং আপনি নোটিফিকেশন পান।", "The refund of an accepted complaint is in your wallet at once. If a paid card order is cancelled, our team sends the money back to your card and you get a notification.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "টাকা কখন ফেরত পাব?", "When do I get my money back?", 23, "payments" },
                    { new Guid("00000000-0000-0000-0021-000000000024"), "হ্যাঁ। রাইডার পণ্য নেওয়ার পর অর্ডার খুললে ম্যাপ ও সম্ভাব্য সময় দেখা যায়। রাইডার কাছে এলে আমরা জানাই।", "Yes. When the rider has your goods, open the order to see the map and the expected time. We tell you when the rider is close.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "রাইডার কোথায় আছে দেখা যায়?", "Can I follow my rider?", 24, "delivery" },
                    { new Guid("00000000-0000-0000-0021-000000000025"), "হ্যাঁ। কার্ডের তথ্য আপনি আমাদের পেমেন্ট পার্টনারের পাতায় দেন। আমরা নম্বর দেখি না, রাখিও না। আমাদের টিম কখনো পিন বা ওটিপি চায় না।", "Yes. You enter your card on the page of our payment partner. We never see or store the number. Our team never asks for a PIN or a one-time code.", 1, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "আমার কার্ডের তথ্য কি নিরাপদ?", "Is my card safe?", 25, "safety" },
                    { new Guid("00000000-0000-0000-0021-000000000026"), "যেসব ক্রেতা এখন কেনাকাটা করছেন, তাঁদের জন্য এতটুকু ধরে রাখা আছে। এটি এখনো আপনার স্টকেই আছে এবং তাঁরা অর্ডার না করলে নিজে থেকেই মুক্ত হয়।", "So much is kept for customers who are shopping right now. It is still in your stock and becomes free by itself if they do not order.", 2, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "\"ক্রেতাদের কার্টে\" মানে কী?", "What does \"in customers' carts\" mean?", 26, "shop" },
                    { new Guid("00000000-0000-0000-0021-000000000027"), "**অর্ডার** খুলে **অভিযোগ**-এ যান। পণ্য ফেরত এলে যেগুলো আবার বিক্রি করা যাবে সেগুলোতে টিক দিয়ে নিশ্চিত করুন। সেগুলো আবার স্টকে যোগ হবে।", "Open **Orders**, then **Complaints**. When the goods are back, tick what is good enough to sell again and confirm. It goes back into your stock.", 2, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "ক্রেতা পণ্য ফেরত দিলে কী করব?", "A customer sends goods back. What do I do?", 27, "returns" },
                    { new Guid("00000000-0000-0000-0021-000000000028"), "মাদক, মদ, বন্যপ্রাণী, নিষেধাজ্ঞার সময়ের মাছ, অসুস্থ পশুপাখি এবং আইনে নিষিদ্ধ অন্য সব কিছু। আমাদের টিম নতুন পণ্য দেখে এবং এমন পণ্য ব্লক করে।", "Drugs, alcohol, wildlife, fish under a fishing ban, sick animals and anything else the law forbids. Our team checks new listings and blocks such goods.", 2, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "কোন পণ্য বিক্রি করা যাবে না?", "Which goods may I not sell?", 28, "safety" },
                    { new Guid("00000000-0000-0000-0021-000000000029"), "দেখুন আপনি অনলাইনে আছেন কি না, লোকেশন চালু আছে কি না এবং হাতে নগদ ওয়ালেটে দেখানো সীমার নিচে কি না। কাছের খালি রাইডার আগে অফার পান, তাই দোকানের কাছে অপেক্ষা করুন।", "Check that you are online, that your location is on and that your cash in hand is below the limit in your wallet. Offers go to the nearest free rider, so wait close to the shops.", 4, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "নতুন অফার আসছে না কেন?", "Why do I get no new offers?", 29, "wallet" },
                    { new Guid("00000000-0000-0000-0021-000000000030"), "কয়েক মিনিট অপেক্ষা করে আবার ফোন করুন। তারপরও দেওয়া না গেলে সঠিক কারণ দিয়ে ডেলিভারি শেষ করুন। বাকিটা আমাদের টিম দেখবে।", "Wait a few minutes and call again. If you still cannot hand over the order, end the delivery with the fitting reason. Our team takes care of the rest.", 4, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "ক্রেতা ফোন ধরছেন না। কী করব?", "The customer does not answer. What now?", 30, "delivery" },
                    { new Guid("00000000-0000-0000-0021-000000000031"), "**অ্যাকাউন্ট** খুলে বাংলা বা ইংরেজি বেছে নিন। নোটিফিকেশন ও ই-মেইলও সেই ভাষায় আসবে।", "Open **Account** and choose English or Bangla. Notifications and e-mails follow your choice.", 7, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "ভাষা কীভাবে বদলাব?", "How do I change the language?", 31, "account" },
                    { new Guid("00000000-0000-0000-0021-000000000032"), "সহায়তা কেন্দ্রে সেবার সময় দেখা যায়। যেকোনো সময় লিখতে পারেন, আমরা ক্রম অনুযায়ী উত্তর দিই। দুর্ঘটনা ও নিরাপত্তার বিষয় আগে দেখি।", "The help centre shows the hours of today. You can write at any time, we answer in the order the messages came. Accidents and safety problems come first.", 7, "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, false, true, null, null, "কাস্টমার সার্ভিস কখন উত্তর দেয়?", "When does customer service answer?", 32, "other" }
                });

            migrationBuilder.InsertData(
                schema: "config",
                table: "PlatformSettings",
                columns: new[] { "Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType" },
                values: new object[,]
                {
                    { "Support.AutoCloseDays", "Quiet days after which an answered request counts as solved and a solved one is closed", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "7", "integer" },
                    { "Support.CloseHour", "Hour of the day until which customer service answers (Bangladesh time)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "21", "integer" },
                    { "Support.Email", "E-mail address shown in the help centre (empty = not shown)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "", "string" },
                    { "Support.OpenHour", "Hour of the day from which customer service answers (Bangladesh time)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "9", "integer" },
                    { "Support.Phone", "Phone number shown in the help centre (empty = not shown)", "SYSTEM", new DateTimeOffset(new DateTime(2026, 11, 22, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), "", "string" }
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'support_answered', 'support_waiting', 'support_assigned')");

            migrationBuilder.CreateIndex(
                name: "IX_SupportMessages_TicketId_CreatedDateTime",
                schema: "content",
                table: "SupportMessages",
                columns: new[] { "TicketId", "CreatedDateTime" });

            migrationBuilder.CreateIndex(
                name: "IX_SupportTickets_AssignedToId_Status",
                schema: "content",
                table: "SupportTickets",
                columns: new[] { "AssignedToId", "Status" },
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SupportTickets_OrderId",
                schema: "content",
                table: "SupportTickets",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_SupportTickets_Status_LastMessageAt",
                schema: "content",
                table: "SupportTickets",
                columns: new[] { "Status", "LastMessageAt" },
                filter: "\"IsDeleted\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_SupportTickets_TicketNo",
                schema: "content",
                table: "SupportTickets",
                column: "TicketNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SupportTickets_UserId_LastMessageAt",
                schema: "content",
                table: "SupportTickets",
                columns: new[] { "UserId", "LastMessageAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SupportMessages",
                schema: "content");

            migrationBuilder.DropTable(
                name: "SupportTickets",
                schema: "content");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications");

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000001"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000002"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000003"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000004"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000005"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000006"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000007"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000008"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000009"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000010"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000011"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000012"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000013"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000014"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000015"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "BlogPosts",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0022-000000000016"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "ContentPages",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0020-000000000007"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000021"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000022"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000023"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000024"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000025"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000026"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000027"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000028"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000029"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000030"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000031"));

            migrationBuilder.DeleteData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000032"));

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Support.AutoCloseDays");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Support.CloseHour");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Support.Email");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Support.OpenHour");

            migrationBuilder.DeleteData(
                schema: "config",
                table: "PlatformSettings",
                keyColumn: "Key",
                keyValue: "Support.Phone");

            migrationBuilder.DropColumn(
                name: "Locale",
                schema: "content",
                table: "Feedbacks");

            migrationBuilder.DropColumn(
                name: "ContentBn",
                schema: "content",
                table: "BlogPosts");

            migrationBuilder.DropColumn(
                name: "SummaryBn",
                schema: "content",
                table: "BlogPosts");

            migrationBuilder.DropColumn(
                name: "TitleBn",
                schema: "content",
                table: "BlogPosts");

            migrationBuilder.DropSequence(
                name: "SupportTicketNoSeq",
                schema: "content");

            migrationBuilder.RenameColumn(
                name: "TitleEn",
                schema: "content",
                table: "BlogPosts",
                newName: "Title");

            migrationBuilder.RenameColumn(
                name: "SummaryEn",
                schema: "content",
                table: "BlogPosts",
                newName: "Summary");

            migrationBuilder.RenameColumn(
                name: "ContentEn",
                schema: "content",
                table: "BlogPosts",
                newName: "Content");

            migrationBuilder.AlterColumn<Guid>(
                name: "AuthorId",
                schema: "content",
                table: "BlogPosts",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.UpdateData(
                schema: "content",
                table: "FaqItems",
                keyColumn: "Id",
                keyValue: new Guid("00000000-0000-0000-0021-000000000020"),
                columns: new[] { "AnswerBn", "AnswerEn" },
                values: new object[] { "সহায়তা কেন্দ্রের নিচে **যোগাযোগ করুন** ব্যবহার করুন। আমরা ই-মেইলে উত্তর দিই।", "Use **Contact us** at the bottom of the help centre. We answer by e-mail." });

            migrationBuilder.AddCheckConstraint(
                name: "CK_Notifications_Type",
                schema: "content",
                table: "Notifications",
                sql: "\"Type\" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated')");
        }
    }
}
