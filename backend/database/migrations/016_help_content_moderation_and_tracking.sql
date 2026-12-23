START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE content."BlogPosts" DROP CONSTRAINT "CK_BlogPosts_Category";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE identity."UserProfiles" ADD "MutedNotificationGroups" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE shop."Shops" ADD "ExpiryReminderHours" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE shop."Shops" ADD "Notice" character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE catalog."Products" ADD "BlockReason" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE catalog."Products" ADD "Color" character varying(40);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE catalog."Products" ADD "ExpiryReminderSentAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE catalog."Products" ADD "FlaggedTerms" character varying(300);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE catalog."Products" ADD "ReviewedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE catalog."Products" ADD "ReviewedBy" character varying(64);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE delivery."Deliveries" ADD "NearbyNotifiedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE content."BlogPosts" ADD "Branch" character varying(40);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    CREATE TABLE content."AgriInputPrices" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Type" character varying(40) NOT NULL,
        "Branch" character varying(40),
        "NameEn" character varying(200) NOT NULL,
        "NameBn" character varying(200) NOT NULL,
        "UnitEn" character varying(60) NOT NULL,
        "UnitBn" character varying(60) NOT NULL,
        "MinPrice" numeric(18,2) NOT NULL,
        "MaxPrice" numeric(18,2) NOT NULL,
        "NoteEn" character varying(4000),
        "NoteBn" character varying(4000),
        "Source" character varying(200),
        "EffectiveDate" date NOT NULL,
        "IsPublished" boolean NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_AgriInputPrices" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_AgriInputPrices_Branch" CHECK ("Branch" IN ('crops', 'vegetables', 'fruits', 'fisheries', 'livestock', 'poultry', 'dairy', 'beekeeping', 'other')),
        CONSTRAINT "CK_AgriInputPrices_Price" CHECK ("MinPrice" >= 0 AND "MaxPrice" >= "MinPrice"),
        CONSTRAINT "CK_AgriInputPrices_Type" CHECK ("Type" IN ('crop_medicine', 'fertilizer', 'seed', 'feed', 'animal_medicine', 'tool', 'machine_rent', 'service', 'other'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    CREATE TABLE content."ContentPages" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Slug" character varying(60) NOT NULL,
        "Audience" integer NOT NULL,
        "TitleEn" character varying(200) NOT NULL,
        "TitleBn" character varying(200) NOT NULL,
        "BodyEn" text NOT NULL,
        "BodyBn" text NOT NULL,
        "IsPublished" boolean NOT NULL,
        "SortOrder" integer NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_ContentPages" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    CREATE TABLE content."FaqItems" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Audience" integer NOT NULL,
        "Topic" character varying(40) NOT NULL,
        "QuestionEn" character varying(300) NOT NULL,
        "QuestionBn" character varying(300) NOT NULL,
        "AnswerEn" text NOT NULL,
        "AnswerBn" text NOT NULL,
        "IsPublished" boolean NOT NULL,
        "SortOrder" integer NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_FaqItems" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_FaqItems_Topic" CHECK ("Topic" IN ('account', 'orders', 'delivery', 'payments', 'returns', 'wallet', 'shop', 'safety', 'other'))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    INSERT INTO content."ContentPages" ("Id", "Audience", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "Slug", "SortOrder", "TitleBn", "TitleEn")
    VALUES ('00000000-0000-0000-0020-000000000001', 1, '## আমরা কারা
    অর্গানিক অপশন আপনাকে সরাসরি স্থানীয় কৃষকদের সাথে যুক্ত করে। প্রতিটি দোকান চালান সংশ্লিষ্ট কৃষক; অ্যাপ, পেমেন্ট ও নিজস্ব রাইডার সেবা দিই আমরা।

    ## আপনার অ্যাকাউন্ট
    - আসল নাম ও সচল ফোন নম্বর ব্যবহার করুন — ডেলিভারির সময় রাইডার এই নম্বরে ফোন করেন।
    - পাসওয়ার্ড গোপন রাখুন। আপনার অ্যাকাউন্ট থেকে দেওয়া অর্ডারের দায় আপনার।

    ## অর্ডার
    - একটি অর্ডারে কয়েকটি দোকানের পণ্য থাকতে পারে। প্রতিটি দোকান নিজের অংশ প্যাক করে এবং ডেলিভারি চার্জ দোকানপ্রতি হিসাব হয়।
    - দোকান কয়েক মিনিটের মধ্যে অর্ডার নিশ্চিত না করলে অর্ডারটি বাতিল হয়, কোনো টাকা কাটা হয় না।
    - দাম ঠিক করে দোকান। সব দাম টাকায় (৳), ছাড়সহ দেখানো হয়; চেকআউটে আপনি যে মোট টাকা নিশ্চিত করেন সেটিই চূড়ান্ত।

    ## বাতিল করা
    - দোকান নিশ্চিত করার আগ পর্যন্ত আপনি সরাসরি বাতিল করতে পারেন।
    - এরপর বাতিলের অনুরোধ পাঠাতে পারেন; দোকান বা আমাদের টিম সিদ্ধান্ত নেয়।
    - রাইডার অর্ডারটি নেওয়ার পর আর বাতিল করা যায় না।

    ## ডেলিভারি
    - পণ্য হাতে পাওয়ার পরই অর্ডারে দেখানো ডেলিভারি কোডটি রাইডারকে দিন।
    - দরজায় দাঁড়িয়েই তাজা পণ্য দেখে নিন। কোনো সমস্যা হলে ২৪ ঘণ্টার মধ্যে অর্ডার থেকে জানান।

    ## পেমেন্ট
    ক্যাশ অন ডেলিভারি বা কার্ড। কার্ড পেমেন্ট আমাদের পেমেন্ট পার্টনার প্রসেস করে; আমরা আপনার কার্ড নম্বর দেখি না, সংরক্ষণও করি না।

    ## ন্যায্য ব্যবহার
    ভুয়া অর্ডার, রাইডার বা কৃষকের সাথে খারাপ আচরণ কিংবা অফারের অপব্যবহার করবেন না। এমন হলে আমরা অ্যাকাউন্ট স্থগিত করতে পারি।

    ## পরিবর্তন
    আমরা এই শর্তাবলি হালনাগাদ করতে পারি; সর্বশেষ পরিবর্তনের তারিখ এই পাতায় দেখানো হয়। প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।', '## Who we are
    Organic Option connects you directly with local farmers. Each shop is run by its farmer; we provide the app, the payments and our own riders.

    ## Your account
    - Use your real name and a phone number you can be reached on — riders call it during delivery.
    - Keep your password private. You are responsible for orders placed from your account.

    ## Orders
    - An order can contain products from several shops. Each shop packs its own part, and the delivery charge is counted per shop.
    - A shop has a few minutes to confirm your order. If it does not, the order is cancelled and nothing is charged.
    - Shops set their own prices. All prices are in Taka (৳) and include discounts; the total you confirm at checkout is final.

    ## Cancelling
    - You can cancel freely until a shop confirms the order.
    - After that you can ask for a cancellation; the shop or our team decides.
    - Once a rider has taken the order it can no longer be cancelled.

    ## Delivery
    - Give the rider the delivery code shown in your order only after you have the goods in hand.
    - Check fresh goods at the door. If something is wrong, report it from the order within 24 hours.

    ## Payment
    Cash on delivery or card. Card payments are processed by our payment partner; we never see or store your card number.

    ## Fair use
    Do not place fake orders, abuse riders or farmers, or misuse offers. We may suspend accounts that do.

    ## Changes
    We may update these terms; the date of the last change is shown on this page. Questions: Help centre → Contact us.', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'terms', 1, 'শর্তাবলি', 'Terms and conditions');
    INSERT INTO content."ContentPages" ("Id", "Audience", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "Slug", "SortOrder", "TitleBn", "TitleEn")
    VALUES ('00000000-0000-0000-0020-000000000002', 2, '## অর্গানিক অপশনে বিক্রি
    - আসল নাম, জাতীয় পরিচয়পত্র (এনআইডি) ও খামারের তথ্য দিয়ে নিবন্ধন করুন। দোকান চালুর আগে আমাদের টিম এগুলো যাচাই করে।
    - একজন কৃষকের একটি দোকান। দোকানের ঠিকানা ও ম্যাপের পিন সঠিক রাখুন — রাইডার সেখান থেকেই পণ্য নেন।

    ## পণ্য
    - শুধু নিজের উৎপাদিত বা তৈরি পণ্য বিক্রি করুন — সঠিক বর্ণনা, আসল ছবি ও সঠিক একক (কেজি, পিস, ডজন …) দিয়ে।
    - অবৈধ বা নিষিদ্ধ পণ্য বিক্রি করা যাবে না: মাদক, মদ, বন্যপ্রাণী ও এর মাংস বা অংশ, মাছ ধরার নিষেধাজ্ঞার আওতায় থাকা মাছ (যেমন জাটকা) এবং আইনে নিষিদ্ধ যেকোনো কিছু। এমন পণ্য আমরা ব্লক করি এবং দোকান বন্ধও করতে পারি।
    - আমাদের টিম পণ্যের নাম, বিবরণ বা ক্যাটাগরি সংশোধন করতে পারে; প্রতিটি পরিবর্তন আপনাকে জানানো হয়।

    ## অর্ডার
    - প্রতিটি নতুন অর্ডার সময়মতো গ্রহণ বা বাতিল করুন; উত্তর না দিলে অর্ডার বাতিল হয়ে যায়।
    - তাজা ও ঠান্ডা পণ্য দ্রুত প্যাক করে অর্ডারে দেখানো সময়ের মধ্যে রাইডারকে দিন।
    - যা অর্ডার হয়েছে ঠিক তা-ই দিন। কোনো পণ্য শেষ হয়ে গেলে কম না পাঠিয়ে অর্ডারটি বাতিল করুন।

    ## অভিযোগ ও জরিমানা
    - ডেলিভারির ২৪ ঘণ্টার মধ্যে ক্রেতা সমস্যা জানাতে পারেন। প্রতিটি অভিযোগের সৎ উত্তর দিন।
    - দোকানের দোষ হলে আমাদের টিম দোকানের আয় থেকে ক্রেতাকে টাকা ফেরত দিতে ও জরিমানা করতে পারে। বারবার জরিমানা হলে দোকান স্থগিত হয়।

    ## টাকা
    - অর্ডার ডেলিভারি হলে প্ল্যাটফর্ম কমিশন (যদি থাকে) বাদে আপনার আয় ওয়ালেটে জমা হয়।
    - বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তুলুন; আমাদের টিম প্রতিটি অনুরোধ যাচাই করে পরিশোধ করে।

    ## পরিবর্তন
    আমরা এই শর্তাবলি হালনাগাদ করতে পারি এবং অ্যাপে জানিয়ে দেব। প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।', '## Selling on Organic Option
    - Sign up with your real name, your National ID (NID) and your farm details. Our team checks them before your shop goes live.
    - One shop per farmer. Keep the shop''s address and map pin correct — riders pick up there.

    ## Products
    - Sell only what you grow or make yourself, honestly described, with real photos and the correct unit (kg, piece, dozen …).
    - Illegal or restricted goods are not allowed: drugs, alcohol, wildlife and its meat or parts, fish under a fishing ban (such as jatka), and anything else the law forbids. We block such listings and may close the shop.
    - Our team may correct a listing''s title, description or category; you are notified of every change.

    ## Orders
    - Accept or reject each new order in time; orders without an answer are cancelled.
    - Pack fresh and cold goods quickly and hand them to the rider by the time shown on the order.
    - Hand over exactly what was ordered. If something has run out, reject the order instead of sending less.

    ## Complaints and fines
    - Customers can report problems within 24 hours of delivery. Answer every complaint honestly.
    - Where the shop is at fault, our team can refund the customer from the shop''s earnings and add a fine. Repeated fines suspend the shop.

    ## Money
    - Your earning for an order (after the platform commission, if any) reaches your wallet when the order is delivered.
    - Withdraw to bKash, Nagad, Rocket or a bank account; our team reviews and pays each request.

    ## Changes
    We may update these terms and will tell you in the app. Questions: Help centre → Contact us.', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'terms', 1, 'কৃষকদের জন্য শর্তাবলি', 'Terms for farmers');
    INSERT INTO content."ContentPages" ("Id", "Audience", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "Slug", "SortOrder", "TitleBn", "TitleEn")
    VALUES ('00000000-0000-0000-0020-000000000003', 4, '## অর্গানিক অপশনে রাইডার হিসেবে কাজ
    - আসল নাম, জাতীয় পরিচয়পত্র, জন্মতারিখ এবং মোটরযানের ক্ষেত্রে বৈধ ড্রাইভিং লাইসেন্স দিয়ে নিবন্ধন করুন। অনলাইন হওয়ার আগে আমাদের টিম এগুলো যাচাই করে।
    - শিফট শুরুর সময় যে যানবাহন, ব্যাগ ও কোল্ড বক্স (থাকলে) উল্লেখ করেন, সেগুলো সঙ্গে রাখুন।

    ## শিফট ও অফার
    - শুধু ডেলিভারি করতে পারলেই অনলাইন হোন। অনলাইন থাকার সময় কাছের অর্ডার দিতে আপনার অবস্থান আমাদের সাথে, আর ডেলিভারির সময় সংশ্লিষ্ট ক্রেতার সাথে শেয়ার হয়।
    - অফার অল্প সময়ের জন্য থাকে। এখনই পিকআপ করতে পারলে তবেই গ্রহণ করুন — ফিরিয়ে দেওয়া সমস্যা নয়, গ্রহণ করে ডেলিভারি না করা সমস্যা।

    ## পিকআপ ও ডেলিভারি
    - দোকান থেকে রওনা দেওয়ার আগে অর্ডারের সাথে পণ্য মিলিয়ে নিন।
    - অর্ডার শুধু ক্রেতা (বা তাঁর নির্ধারিত ব্যক্তি)-কে দিন এবং তাঁর অ্যাপে দেখানো ডেলিভারি কোডটি নিন।
    - ঠান্ডা পণ্য কোল্ড বক্সে রাখুন, তাজা পণ্য পথে কোথাও না থেমে পৌঁছে দিন।

    ## ক্যাশ অন ডেলিভারি
    অ্যাপে দেখানো সঠিক পরিমাণ টাকা নিন। সংগ্রহ করা টাকা আপনার হাতে থাকা নগদ হিসেবে গণ্য হয়; নগদের সীমায় পৌঁছানোর আগে অ্যাপের নির্দেশমতো জমা দিন, নইলে নতুন অফার বন্ধ হয়ে যাবে।

    ## সমস্যা হলে
    ডেলিভারি শেষ করতে না পারলে **ডেলিভারি বাতিল** থেকে সঠিক কারণ (দুর্ঘটনা, ভুল পণ্য, পণ্য হারানো) দিন। মিথ্যা কারণ দিলে জরিমানা বা অ্যাকাউন্ট বন্ধ হতে পারে।

    ## আয়
    অর্ডার ডেলিভারি হলে আপনার ডেলিভারি আয় ওয়ালেটে জমা হয়। বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তুলুন।

    ## নিরাপত্তা
    ট্রাফিক আইন মানুন, মোটরবাইকে হেলমেট পরুন এবং চালানোর সময় ফোন ব্যবহার করবেন না। যেকোনো ডেলিভারির চেয়ে আপনার নিরাপত্তা বেশি জরুরি।', '## Riding with Organic Option
    - Sign up with your real name, National ID, date of birth and, for motor vehicles, a valid driving licence. Our team checks them before you can go online.
    - Keep the vehicle, bag and cold box (if any) you declare when you start a shift.

    ## Shifts and offers
    - Go online only when you can deliver. While you are online your location is shared with us to offer you nearby orders, and with the customer while you deliver their order.
    - An offer waits only a short time. Accept it only if you can pick it up now — declining is fine, accepting and then not delivering is not.

    ## Pickup and delivery
    - At the shop, check the items against the order before you leave.
    - Hand the order only to the customer (or the person they name) and ask for the delivery code shown in their app.
    - Keep cold goods in the cold box and deliver fresh goods without detours.

    ## Cash on delivery
    Collect the exact amount shown. Cash you collect counts as cash in hand; deposit it as asked in the app before you reach your cash limit, or new offers stop.

    ## Problems
    If you cannot finish a delivery, use **Cancel delivery** with the true reason (accident, wrong product, items lost). False reasons can lead to fines or the end of your account.

    ## Earnings
    Your delivery earnings reach your wallet when the order is delivered. Withdraw to bKash, Nagad, Rocket or a bank account.

    ## Safety
    Follow traffic laws, wear a helmet on a motorbike and never ride while using the phone. Your safety comes before any delivery.', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'terms', 1, 'রাইডারদের জন্য শর্তাবলি', 'Terms for riders');
    INSERT INTO content."ContentPages" ("Id", "Audience", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "Slug", "SortOrder", "TitleBn", "TitleEn")
    VALUES ('00000000-0000-0000-0020-000000000004', 7, '## আমরা কী তথ্য সংগ্রহ করি
    - অ্যাকাউন্ট: নাম, ফোন নম্বর, ই-মেইল, ভাষা এবং প্রোফাইল ছবি (যদি দেন)।
    - অর্ডার: ম্যাপ পিনসহ ডেলিভারির ঠিকানা, অর্ডারের ইতিহাস, রিভিউ ও অভিযোগ (আপনার দেওয়া ছবিসহ)।
    - কৃষক ও রাইডার: যাচাই ও পেমেন্টের জন্য জাতীয় পরিচয়পত্র, জন্মতারিখ, ড্রাইভিং লাইসেন্স ও টাকা তোলার তথ্য। পরিচয়পত্রের নম্বর এনক্রিপ্ট করে রাখা হয় এবং শুধু আমাদের যাচাই টিম দেখতে পায়।
    - অবস্থান: কাছের দোকান দেখাতে ক্রেতার অবস্থান (শুধু অ্যাপ খোলা থাকলে); রাইডারের অবস্থান অনলাইন থাকার সময়।

    ## আমরা কীভাবে ব্যবহার করি
    - অর্ডার পরিচালনায়: দোকান পণ্য ও ডেলিভারির এলাকা দেখে, রাইডার ওই ডেলিভারির জন্য আপনার নাম, ফোন ও ঠিকানা দেখেন, আর অর্ডার পথে থাকার সময় ক্রেতা রাইডারের অবস্থান দেখেন।
    - পেমেন্ট পার্টনারের মাধ্যমে টাকা নেওয়া ও ফেরত দিতে। আমরা কখনো কার্ড নম্বর সংরক্ষণ করি না।
    - বাজার নিরাপদ রাখতে: যাচাই, প্রতারণা রোধ, অভিযোগ নিষ্পত্তি ও আইনি দায়িত্ব পালনে।
    - আপনার ভাষায় নোটিফিকেশন ও ই-মেইলে অর্ডারের খবর জানাতে।

    ## যা আমরা কখনো করি না
    আমরা আপনার তথ্য বিক্রি করি না এবং ডেলিভারির প্রয়োজনের বাইরে অন্য ব্যবহারকারীকে দেখাই না।

    ## কতদিন রাখি
    অর্ডার ও পেমেন্টের রেকর্ড আইনে যতদিন রাখা বাধ্যতামূলক ততদিন রাখা হয়। নোটিফিকেশন কিছুদিন পর মুছে ফেলা হয়। অ্যাকাউন্ট বন্ধ করলে প্রোফাইল নিষ্ক্রিয় হয়, আর আইনে রাখা বাধ্যতামূলক নয় এমন ব্যক্তিগত তথ্য মুছে ফেলার অনুরোধ আমাদের করতে পারেন।

    ## আপনার নিয়ন্ত্রণ
    যেকোনো সময় প্রোফাইল, ঠিকানা ও ভাষা বদলাতে পারেন, ফোনের সেটিংস থেকে লোকেশন বন্ধ করতে পারেন এবং অ্যাকাউন্ট → অ্যাকাউন্ট বন্ধ করুন থেকে অ্যাকাউন্ট বন্ধ করতে পারেন।

    ## যোগাযোগ
    আপনার তথ্য নিয়ে প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।', '## What we collect
    - Account: name, phone number, e-mail, language and a profile photo if you add one.
    - Orders: delivery addresses with map pins, order history, reviews and complaints (with any photos you upload).
    - Farmers and riders: National ID, date of birth, driving licence and payout details, for verification and payments. ID numbers are stored encrypted and only our verification team sees them.
    - Location: a customer''s location to show nearby shops (only while the app is open); a rider''s location while they are online.

    ## How we use it
    - To run orders: the shop sees the items and the delivery area, the rider sees your name, phone and address for that delivery, and the customer sees the rider''s position while the order is on its way.
    - To take payments and refunds through our payment partners. We never store card numbers.
    - To keep the market safe: verification, fraud checks, complaints and our legal duties.
    - To send order updates by notification and e-mail in your language.

    ## What we never do
    We do not sell your data, and we do not show it to other users beyond what a delivery needs.

    ## How long we keep it
    Order and payment records are kept as long as the law requires. Notifications are removed after a while. When you close your account your profile is deactivated, and you can ask us to delete personal data the law does not require us to keep.

    ## Your choices
    You can change your profile, addresses and language at any time, turn off location in your phone''s settings, and close your account under Account → Close account.

    ## Contact
    Questions about your data: Help centre → Contact us.', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'privacy', 2, 'গোপনীয়তা নীতি', 'Privacy policy');
    INSERT INTO content."ContentPages" ("Id", "Audience", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "Slug", "SortOrder", "TitleBn", "TitleEn")
    VALUES ('00000000-0000-0000-0020-000000000005', 1, '## তাজা পণ্য (সবজি, ফল, মাছ, মাংস, দুধ, ডিম …)
    তাজা পণ্য ফেরত নেওয়া হয় না। পণ্য নষ্ট, ভুল বা কম এলে ডেলিভারির ২৪ ঘণ্টার মধ্যে ছবিসহ অর্ডার থেকে জানান। দোকানের দোষ হলে ওই পণ্যের টাকা ফেরত পাবেন।

    ## দীর্ঘদিন ভালো থাকে এমন পণ্য (শস্য, মধু ও তেল, মসলা)
    এগুলো না খুলে ডেলিভারির ২৪ ঘণ্টার মধ্যে ফেরতও পাঠানো যায়। আমরা পণ্য নিয়ে আসার ব্যবস্থা করি এবং দোকান ফেরত পাওয়া নিশ্চিত করলে টাকা ফেরত দিই।

    ## কীভাবে টাকা ফেরত দেওয়া হয়
    - ক্যাশ অন ডেলিভারি: টাকা আপনার অর্গানিক অপশন ওয়ালেটে জমা হয় (অ্যাকাউন্ট → ওয়ালেট)।
    - কার্ড: কার্ডে বা আপনার ওয়ালেটে — আপনার সাথে কথা বলে আমাদের টিম সিদ্ধান্ত নেয়।

    ## বাতিল অর্ডার
    ডেলিভারির আগে বাতিল হওয়া অর্ডারের জন্য কোনো টাকা কাটা হয় না। কার্ডে পরিশোধ করে থাকলে টাকা ফেরত দেওয়া হয়।

    ## প্রশ্ন থাকলে
    অর্ডার খুলে **সমস্যা জানান** চাপুন, অথবা সহায়তা কেন্দ্র → যোগাযোগ করুন।', '## Fresh goods (vegetables, fruit, fish, meat, dairy, eggs …)
    Fresh goods are not taken back. If something arrives spoiled, wrong or short, report it from the order within 24 hours with a photo. When the shop is at fault you get your money back for those items.

    ## Shelf-stable goods (grains, honey and oil, spices)
    These can also be sent back unopened within 24 hours of delivery. We arrange the pickup and refund you once the shop confirms it has them back.

    ## How refunds are paid
    - Cash on delivery: the amount is credited to your Organic Option wallet (Account → Wallet).
    - Card: back to the card or to your wallet — our team decides with you.

    ## Cancelled orders
    Orders cancelled before delivery are never charged. If you paid by card, the payment is refunded.

    ## Questions
    Open the order and tap **Report a problem**, or use Help centre → Contact us.', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'refund-policy', 3, 'ফেরত ও রিফান্ড নীতি', 'Returns and refunds');
    INSERT INTO content."ContentPages" ("Id", "Audience", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "Slug", "SortOrder", "TitleBn", "TitleEn")
    VALUES ('00000000-0000-0000-0020-000000000006', 7, '## খামার থেকে সরাসরি তাজা খাবার
    অর্গানিক অপশন এমন একটি বাজার যেখানে বাংলাদেশের কৃষকেরা নিজেদের উৎপাদিত পণ্য সরাসরি আপনার কাছে বিক্রি করেন — সবজি, ফল, মাছ, মাংস, দুধ, মধু, মসলা ও আরও অনেক কিছু।

    ## কীভাবে কাজ করে
    - কৃষকেরা যাচাইকৃত দোকান খোলেন এবং নিজেরাই দাম ঠিক করেন।
    - আপনি কাছের দোকান থেকে অর্ডার করেন; প্রতিটি দোকান অর্ডারের নিজের অংশ প্যাক করে।
    - আমাদের নিজস্ব রাইডার খামার থেকে পণ্য নিয়ে আপনার দরজায় পৌঁছে দেন, ঠান্ডা পণ্যের জন্য কোল্ড বক্সসহ।

    ## কেন জরুরি
    মাঝের লোক ভাগ না নিলে কৃষকের আয় বাড়ে, আর আপনি পান কয়েক দিন নয়, কয়েক ঘণ্টা আগে তোলা খাবার।', '## Fresh food, straight from the farm
    Organic Option is a marketplace where Bangladeshi farmers sell their own produce directly to you — vegetables, fruit, fish, meat, dairy, honey, spices and more.

    ## How it works
    - Farmers open a verified shop and set their own prices.
    - You order from shops near you; every shop packs its part of the order.
    - Our own riders collect from the farms and bring it to your door, with cold boxes for chilled goods.

    ## Why it matters
    Farmers earn more when no middlemen take a share, and you get food harvested hours — not days — ago.', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'about', 4, 'অর্গানিক অপশন সম্পর্কে', 'About Organic Option');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000001', 'না। অ্যাকাউন্ট ছাড়াই পণ্য দেখতে ও কার্টে রাখতে পারেন। শুধু অর্ডার দেওয়ার সময় লগইন করতে হয়, তখন কার্টটি আপনার অ্যাকাউন্টে চলে আসে।', 'No. You can browse and fill your cart as a guest. You log in only to place the order, and your cart moves into your account.', 1, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'কেনাকাটার জন্য কি অ্যাকাউন্ট লাগবে?', 'Do I need an account to shop?', 1, 'orders');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000002', 'প্রতিটি দোকান নতুন অর্ডার নিশ্চিত করার জন্য কয়েক মিনিট সময় পায়। দোকান সাড়া না দিলে বা পণ্য না থাকলে অর্ডার বাতিল হয় এবং কোনো টাকা কাটা হয় না। নোটিফিকেশনে কারণ জানানো হয়।', 'Each shop has a few minutes to confirm a new order. If it does not answer, or the goods are not available, the order is cancelled and you are not charged. The notification tells you the reason.', 1, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'আমার অর্ডার কেন বাতিল হলো?', 'Why was my order cancelled?', 2, 'orders');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000003', 'প্রতিটি দোকান থেকে আপনার ঠিকানার দূরত্ব অনুযায়ী, অর্ডারের প্রতিটি দোকানের জন্য একবার। নিশ্চিত করার আগেই চেকআউটে সঠিক চার্জ দেখানো হয়।', 'By the distance from each shop to your address, once per shop in the order. Checkout shows the exact charge before you confirm.', 1, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'ডেলিভারি চার্জ কীভাবে হিসাব হয়?', 'How is the delivery charge calculated?', 3, 'delivery');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000004', 'আপনার অর্ডারে দেখানো একটি ছোট কোড। পণ্য হাতে পাওয়ার পরই কোডটি রাইডারকে দিন — এতে ডেলিভারি নিশ্চিত হয়।', 'A short code in your order. Give it to the rider only after you have your goods in hand — it confirms the delivery.', 1, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'ডেলিভারি কোড কী?', 'What is the delivery code?', 4, 'delivery');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000005', 'ক্যাশ অন ডেলিভারি ও কার্ড। বিকাশ ও নগদ শিগগিরই আসছে।', 'Cash on delivery and card. bKash and Nagad are coming soon.', 1, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'কোন কোন পদ্ধতিতে পেমেন্ট করা যায়?', 'Which payment methods can I use?', 5, 'payments');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000006', 'ডেলিভারির ২৪ ঘণ্টার মধ্যে অর্ডারটি খুলে **সমস্যা জানান** চাপুন। পণ্য ও কারণ বেছে নিয়ে ছবি যোগ করুন। সিদ্ধান্ত অ্যাপেই দেখতে পাবেন।', 'Open the order within 24 hours of delivery and tap **Report a problem**. Choose the items and the reason and add photos. You see the decision in the app.', 1, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'পণ্য নষ্ট বা কম এসেছে। কী করব?', 'Something was spoiled or missing. What do I do?', 6, 'returns');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000007', '**অ্যাকাউন্ট**-এ যান: সেখানে ম্যাপ পিনসহ ঠিকানা যোগ বা সম্পাদনা করুন এবং সেখানে বা উপরের মেনু থেকে ভাষা বদলান।', 'Go to **Account**: add or edit addresses with a map pin, and switch the language there or in the top bar menu.', 1, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'ঠিকানা বা ভাষা কীভাবে বদলাব?', 'How do I change my address or language?', 7, 'account');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000008', 'প্রথমে এনআইডিসহ কৃষক প্রোফাইল, তারপর ম্যাপ পিনসহ দোকানের তথ্য দিন। আমাদের টিম যাচাই করলে দোকান চালু হয় — এর মধ্যে পণ্য যোগ করে রাখতে পারেন।', 'Fill in your farmer profile with your NID, then your shop details with the map pin. Our team checks them and your shop goes live — you can add products meanwhile.', 2, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'কীভাবে দোকান খুলব?', 'How do I open my shop?', 8, 'shop');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000009', 'নিয়ম ভাঙলে, যেমন অবৈধ বা নিষিদ্ধ পণ্য কিংবা বিভ্রান্তিকর ছবি থাকলে, আমাদের টিম পণ্যটি ব্লক করে। কারণটি পণ্যের সাথে দেখানো হয়। ভুল মনে হলে আমাদের সাথে যোগাযোগ করুন।', 'Our team blocks listings that break the rules, for example illegal or restricted goods or misleading photos. The reason is shown on the product. Contact us if you think it is a mistake.', 2, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'আমার পণ্য কেন ব্লক হলো?', 'Why was my product blocked?', 9, 'shop');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000010', 'সময়মতো গ্রহণ না করা অর্ডার নিজে থেকেই বাতিল হয়ে যায়। দোকান খোলা থাকলে নোটিফিকেশন চালু রাখুন, না হলে দোকান বন্ধ করে দিন।', 'Orders not accepted in time are cancelled automatically. Keep notifications on while your shop is open, or switch the shop to closed.', 2, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'সময়মতো অর্ডার গ্রহণ না করলে কী হয়?', 'What if I don''t accept an order in time?', 10, 'orders');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000011', 'পণ্য যোগ বা সম্পাদনার সময় দামের গাইডে আজকের বাজারদর এবং কাছের একই রকম দোকানের দাম দেখানো হয়।', 'When you add or edit a product, the price guide shows today''s market rate and what similar shops nearby charge.', 2, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'ন্যায্য দাম কীভাবে ঠিক করব?', 'How do I set a fair price?', 11, 'shop');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000012', 'অর্ডার ডেলিভারি হলেই আপনার আয় ওয়ালেটে জমা হয়। **ওয়ালেট** থেকে বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তোলার অনুরোধ করুন।', 'Your earning for an order reaches your wallet once the order is delivered. Request a withdrawal to bKash, Nagad, Rocket or a bank account from **Wallet**.', 2, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'টাকা কখন পাব?', 'When do I get paid?', 12, 'wallet');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000013', 'অর্ডারের আগে ক্রেতার যা জানা দরকার — ডেলিভারির দিন, সর্বনিম্ন পরিমাণ, প্যাকিংয়ের ধরন। ছোট ও ভদ্রভাবে লিখুন; অ্যাপের বাইরে বিক্রির জন্য ফোন নম্বর দেবেন না।', 'Anything customers should know before ordering — delivery days, minimum quantities, how you pack. Keep it short and polite, and no phone numbers for sales outside the app.', 2, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'দোকানের নোটিশে কী লিখতে পারি?', 'What can I write in the shop notice?', 13, 'safety');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000014', 'যানবাহন, ব্যাগ ও কোল্ড বক্সের তথ্য দিয়ে শিফট শুরু করুন। অনলাইন থাকলে কাছের অর্ডার অফার করা হয়; প্রতিটি অফার অল্প সময় থাকে।', 'Start a shift with your vehicle, bag and cold box. While you are online we offer you orders near you; each offer waits only a short time.', 4, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'কীভাবে অর্ডার পাব?', 'How do I get orders?', 14, 'delivery');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000015', 'ডেলিভারি স্ক্রিন থেকে ফোন করুন এবং ঠিকানায় কয়েক মিনিট অপেক্ষা করুন। তবুও ডেলিভারি না হলে কারণসহ ব্যর্থ ডেলিভারি জানান; পরবর্তী সিদ্ধান্ত আমাদের টিম নেবে।', 'Call from the delivery screen and wait a few minutes at the address. If you still cannot deliver, report a failed delivery with the reason; our team decides what happens next.', 4, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'ক্রেতা ফোন ধরছেন না। এখন কী করব?', 'The customer is not answering. What now?', 15, 'delivery');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000016', 'সম্ভবত আপনার হাতে থাকা নগদের সীমা পূর্ণ হয়েছে। **ওয়ালেট** থেকে সংগ্রহ করা টাকা জমা দিন; নিশ্চিত হলে আবার অফার আসবে।', 'You may have reached your cash-in-hand limit. Deposit the cash you collected from **Wallet**; offers start again once it is confirmed.', 4, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'নতুন অফার পাচ্ছি না কেন?', 'Why don''t I get new offers?', 16, 'wallet');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000017', 'আগে নিজেকে নিরাপদ করুন। তারপর **দুর্ঘটনা** কারণ দিয়ে ডেলিভারি বাতিল করুন — পিকআপের আগে হলে অর্ডারটি অন্য রাইডারের কাছে যাবে এবং আপনি অফলাইন হবেন।', 'Get safe first. Then cancel the delivery with the reason **Accident** — before pickup the order goes to another rider and you go offline.', 4, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'দুর্ঘটনা ঘটেছে। কী করব?', 'I had an accident. What should I do?', 17, 'safety');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000018', 'অর্ডার ডেলিভারি হলেই ডেলিভারির আয় ওয়ালেটে জমা হয়। **ওয়ালেট** থেকে বিকাশ, নগদ, রকেট বা ব্যাংক অ্যাকাউন্টে টাকা তুলুন।', 'Delivery earnings reach your wallet when the order is delivered. Withdraw to bKash, Nagad, Rocket or a bank account from **Wallet**.', 4, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'আয় কখন পাব?', 'When are my earnings paid?', 18, 'wallet');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000019', '**অ্যাকাউন্ট** খুলে **পাসওয়ার্ড বদলান** বেছে নিন।', 'Open **Account** and choose **Change password**.', 7, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'পাসওয়ার্ড কীভাবে বদলাব?', 'How do I change my password?', 19, 'account');
    INSERT INTO content."FaqItems" ("Id", "AnswerBn", "AnswerEn", "Audience", "CreatedBy", "CreatedDateTime", "DeletedDateTime", "IsDeleted", "IsPublished", "LastModifiedBy", "LastModifiedDateTime", "QuestionBn", "QuestionEn", "SortOrder", "Topic")
    VALUES ('00000000-0000-0000-0021-000000000020', 'সহায়তা কেন্দ্রের নিচে **যোগাযোগ করুন** ব্যবহার করুন। আমরা ই-মেইলে উত্তর দিই।', 'Use **Contact us** at the bottom of the help centre. We answer by e-mail.', 7, 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, FALSE, TRUE, NULL, NULL, 'অর্গানিক অপশনের সাথে কীভাবে যোগাযোগ করব?', 'How do I contact Organic Option?', 20, 'other');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Catalog.BannedTerms', 'Comma-separated words that flag a product for the admin''s check (illegal or restricted goods, en + bn)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'yaba, ganja, marijuana, cannabis, weed, heroin, cocaine, phensedyl, opium, alcohol, liquor, wine, whisky, beer, tiger, deer, venison, turtle, tortoise, pangolin, ivory, monitor lizard, wildlife, jatka, ইয়াবা, গাঁজা, হেরোইন, ফেনসিডিল, আফিম, মদ, হরিণ, কচ্ছপ, বন্যপ্রাণী, জাটকা', 'string');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Catalog.ExpiryReminderHours', 'Default hours before a product expires at which the farmer is reminded (shops can choose their own)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '24', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Catalog.ProductColorEnabled', 'Show the optional colour field on products (farmer form and product page)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'true', 'boolean');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.NearbyNotifyMeters', 'Tell the customer the rider is close when the rider is this many metres from the delivery address', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '400', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    CREATE INDEX "IX_Products_NeedsReview" ON catalog."Products" ("CreatedDateTime" DESC, "Id") WHERE "ReviewedAt" IS NULL AND "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE catalog."Products" ADD CONSTRAINT "CK_Products_Color" CHECK ("Color" IN ('red', 'green', 'yellow', 'orange', 'purple', 'white', 'black', 'brown', 'pink', 'mixed'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE content."BlogPosts" ADD CONSTRAINT "CK_BlogPosts_Branch" CHECK ("Branch" IN ('crops', 'vegetables', 'fruits', 'fisheries', 'livestock', 'poultry', 'dairy', 'beekeeping', 'other'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    ALTER TABLE content."BlogPosts" ADD CONSTRAINT "CK_BlogPosts_Category" CHECK ("Category" IN ('farming_tips', 'farmer_aid', 'rider_guide', 'news', 'health', 'plant_disease', 'agri_inputs', 'delivery_tips', 'rider_earnings', 'offers'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    CREATE INDEX "IX_AgriInputPrices_Type_EffectiveDate" ON content."AgriInputPrices" ("Type", "EffectiveDate") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    CREATE UNIQUE INDEX "IX_ContentPages_Slug_Audience" ON content."ContentPages" ("Slug", "Audience") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    CREATE INDEX "IX_FaqItems_IsPublished_Topic_SortOrder" ON content."FaqItems" ("IsPublished", "Topic", "SortOrder") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222160814_HelpContentModerationAndTracking') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261222160814_HelpContentModerationAndTracking', '10.0.13');
    END IF;
END $EF$;
COMMIT;

