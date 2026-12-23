START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    ALTER TABLE shop."Shops" ADD "AgreementPausedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    ALTER TABLE sales."ShopOrders" ADD "CommissionPercent" numeric(5,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    ALTER TABLE delivery."Deliveries" ADD "RiderSharePercent" numeric(5,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE TABLE content."AgreementTexts" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Party" character varying(40) NOT NULL,
        "Version" integer NOT NULL,
        "TitleEn" character varying(200) NOT NULL,
        "TitleBn" character varying(200) NOT NULL,
        "BodyEn" text NOT NULL,
        "BodyBn" text NOT NULL,
        "PublishedAt" timestamp with time zone,
        "ValidFrom" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_AgreementTexts" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_AgreementTexts_Party" CHECK ("Party" IN ('farmer', 'rider')),
        CONSTRAINT "CK_AgreementTexts_Published" CHECK (("PublishedAt" IS NULL) = ("ValidFrom" IS NULL))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE TABLE finance."CommissionTerms" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ShopId" uuid,
        "RiderId" uuid,
        "Percent" numeric(5,2) NOT NULL,
        "ValidFrom" timestamp with time zone NOT NULL,
        "Note" character varying(500),
        "WithdrawnAt" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_CommissionTerms" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_CommissionTerms_Owner" CHECK (num_nonnulls("ShopId", "RiderId") = 1),
        CONSTRAINT "CK_CommissionTerms_Percent" CHECK ("Percent" BETWEEN 0 AND 100),
        CONSTRAINT "FK_CommissionTerms_RiderProfiles_RiderId" FOREIGN KEY ("RiderId") REFERENCES delivery."RiderProfiles" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_CommissionTerms_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE TABLE finance."SignedAgreements" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ShopId" uuid,
        "RiderId" uuid,
        "TextId" uuid NOT NULL,
        "Version" integer NOT NULL,
        "Percent" numeric(5,2) NOT NULL,
        "PercentFrom" timestamp with time zone NOT NULL,
        "Locale" character varying(5) NOT NULL,
        "Title" character varying(200) NOT NULL,
        "Body" text NOT NULL,
        "BusinessName" character varying(200) NOT NULL,
        "SignerName" character varying(150) NOT NULL,
        "SignedBy" uuid NOT NULL,
        "SignedAt" timestamp with time zone NOT NULL,
        "IpAddress" character varying(64),
        "SignatureUrl" character varying(256) NOT NULL,
        CONSTRAINT "PK_SignedAgreements" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_SignedAgreements_Owner" CHECK (num_nonnulls("ShopId", "RiderId") = 1),
        CONSTRAINT "FK_SignedAgreements_AgreementTexts_TextId" FOREIGN KEY ("TextId") REFERENCES content."AgreementTexts" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_SignedAgreements_RiderProfiles_RiderId" FOREIGN KEY ("RiderId") REFERENCES delivery."RiderProfiles" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_SignedAgreements_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_SignedAgreements_UserProfiles_SignedBy" FOREIGN KEY ("SignedBy") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    INSERT INTO content."AgreementTexts" ("Id", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "LastModifiedBy", "LastModifiedDateTime", "Party", "PublishedAt", "TitleBn", "TitleEn", "ValidFrom", "Version")
    VALUES ('00000000-0000-0000-0023-000000000001', '**এটি একটি নমুনা। ব্যবহারের আগে নিজের চুক্তির লেখা বসান এবং একজন আইনজীবীকে দিয়ে যাচাই করিয়ে নিন।**

    এই চুক্তি অর্গানিক অপশন এবং {business} দোকানের মালিক {name}-এর মধ্যে। চুক্তির তারিখ {date}।

    ## ১. বিক্রি
    - বিক্রেতা নিজের উৎপাদিত, তৈরি বা সংরক্ষিত পণ্য সঠিক বিবরণ, দাম ও এককসহ বিক্রি করবেন।
    - বিক্রেতা সময়মতো প্রতিটি অর্ডার গ্রহণ বা বাতিল করবেন এবং তাজা, পরিষ্কার ও সম্পূর্ণ পণ্য রাইডারের হাতে দেবেন।
    - আইনে নিষিদ্ধ কোনো পণ্য বিক্রি করা যাবে না।

    ## ২. কমিশন
    - ছাড় বাদে ক্রেতা পণ্যের জন্য যে দাম দেন, তার {percent}% অর্গানিক অপশন কমিশন হিসেবে রাখবে। ডেলিভারি চার্জ এর মধ্যে পড়ে না।
    - বাকি টাকা অর্ডার ডেলিভারি হলে বিক্রেতার ওয়ালেটে জমা হবে।
    - অর্গানিক অপশন কমিশনের হার বদলাতে পারে। হার বাড়লে অ্যাপে আগে জানানো হবে, আর আগে ডেলিভারি হওয়া অর্ডারে তা কখনো প্রযোজ্য হবে না।

    ## ৩. টাকা পরিশোধ
    - বিক্রেতা ওয়ালেটের টাকা মোবাইল অ্যাকাউন্ট বা ব্যাংক অ্যাকাউন্টে তুলতে পারবেন। সর্বনিম্ন পরিমাণ অ্যাপে দেখানো থাকে।
    - ভুল, খারাপ বা কম পণ্যের জন্য রিফান্ড ও জরিমানা ওয়ালেট থেকে কাটা হবে।

    ## ৪. মান ও অভিযোগ
    - বিক্রেতা অ্যাপে ক্রেতার অভিযোগের উত্তর দেবেন। দুই পক্ষ একমত না হলে অর্গানিক অপশন সিদ্ধান্ত দেবে।
    - বারবার অভিযোগ এলে অর্গানিক অপশন দোকান সাময়িকভাবে বন্ধ করতে পারে।

    ## ৫. চুক্তির সমাপ্তি
    - যেকোনো পক্ষ যেকোনো সময় এই চুক্তি শেষ করতে পারে। তার আগে চলমান অর্ডার শেষ করা হবে এবং ওয়ালেটের টাকা পরিশোধ করা হবে।

    ## ৬. আইন
    - এই চুক্তিতে বাংলাদেশের আইন প্রযোজ্য।', '**Sample text. Replace it with your own agreement and have a lawyer check it before you use it.**

    This agreement is between Organic Option and {name}, owner of the shop {business}. It is made on {date}.

    ## 1. Selling
    - The seller offers goods that the seller grows, makes or keeps, with a correct description, price and unit.
    - The seller accepts or rejects each order in time and hands the goods to the rider fresh, clean and complete.
    - Goods that the law forbids are not offered.

    ## 2. Commission
    - Organic Option keeps {percent}% of the price the customer pays for the goods, after discounts. The delivery charge is not part of it.
    - The rest is added to the seller''s wallet when the order is delivered.
    - Organic Option may change the percent. A higher percent begins only after notice in the app, and it never applies to orders that were delivered before.

    ## 3. Payment
    - The seller can withdraw the wallet balance to a mobile account or bank account. The smallest amount is shown in the app.
    - Refunds and fines for wrong, bad or missing goods are taken from the wallet.

    ## 4. Quality and complaints
    - The seller answers customer complaints in the app. Organic Option decides when the two sides do not agree.
    - After repeated complaints Organic Option may pause the shop.

    ## 5. End of the agreement
    - Each side can end this agreement at any time. Open orders are finished first, and the wallet balance is paid out.

    ## 6. Law
    - The law of Bangladesh applies to this agreement.', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, NULL, 'farmer', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'বিক্রেতার চুক্তিপত্র', 'Seller agreement', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 1);
    INSERT INTO content."AgreementTexts" ("Id", "BodyBn", "BodyEn", "CreatedBy", "CreatedDateTime", "LastModifiedBy", "LastModifiedDateTime", "Party", "PublishedAt", "TitleBn", "TitleEn", "ValidFrom", "Version")
    VALUES ('00000000-0000-0000-0023-000000000002', '**এটি একটি নমুনা। ব্যবহারের আগে নিজের চুক্তির লেখা বসান এবং একজন আইনজীবীকে দিয়ে যাচাই করিয়ে নিন।**

    এই চুক্তি অর্গানিক অপশন এবং রাইডার {name}-এর মধ্যে। চুক্তির তারিখ {date}।

    ## ১. ডেলিভারি
    - কখন অনলাইনে আসবেন এবং কোন অফার নেবেন, তা রাইডার নিজেই ঠিক করবেন।
    - গ্রহণ করা ডেলিভারি সুবিধাজনক সবচেয়ে ছোট পথে ক্রেতার কাছে পৌঁছাতে হবে। পণ্য পরিষ্কার, শুকনো ও ঠান্ডা রাখতে হবে।
    - রাইডার ট্রাফিক আইন মেনে চলবেন। মোটরযানের জন্য বৈধ ড্রাইভিং লাইসেন্স ও কাগজপত্র থাকতে হবে।

    ## ২. আয়
    - প্রতিটি ডেলিভারি হওয়া অর্ডারের ডেলিভারি চার্জের {percent}% রাইডার পাবেন। অফার নেওয়ার আগেই অ্যাপে টাকার পরিমাণ দেখানো হয়।
    - অর্ডার ডেলিভারি হলে টাকা রাইডারের ওয়ালেটে জমা হবে।
    - অর্গানিক অপশন এই হার বদলাতে পারে। হার কমলে অ্যাপে আগে জানানো হবে, আর আগে নেওয়া ডেলিভারিতে তা কখনো প্রযোজ্য হবে না।

    ## ৩. নগদ টাকা
    - ক্রেতার দেওয়া নগদ টাকা অর্গানিক অপশনের। রাইডার সময়মতো তা জমা দেবেন এবং অ্যাপে দেখানো সীমার বেশি নিজের কাছে রাখবেন না।

    ## ৪. ক্ষতি ও নিরাপত্তা
    - দুর্ঘটনা, হারানো বা নষ্ট পণ্যের কথা রাইডার সঙ্গে সঙ্গে অ্যাপে জানাবেন।
    - রাইডারের নিজের দোষে পণ্য বা টাকা হারালে তার দায় রাইডারের।

    ## ৫. চুক্তির সমাপ্তি
    - যেকোনো পক্ষ যেকোনো সময় এই চুক্তি শেষ করতে পারে। তার আগে নগদ টাকা জমা দিতে হবে এবং ওয়ালেটের টাকা পরিশোধ করা হবে।

    ## ৬. আইন
    - এই চুক্তিতে বাংলাদেশের আইন প্রযোজ্য।', '**Sample text. Replace it with your own agreement and have a lawyer check it before you use it.**

    This agreement is between Organic Option and the rider {name}. It is made on {date}.

    ## 1. Deliveries
    - The rider decides when to go online and which offers to take.
    - An accepted delivery is brought to the customer on the shortest sensible way, and the goods are kept clean, dry and cool.
    - The rider follows the traffic law and has a valid driving licence and papers for a motor vehicle.

    ## 2. Pay
    - The rider receives {percent}% of the delivery charge of each delivered order. The app shows the amount before the rider accepts.
    - The amount is added to the rider''s wallet when the order is delivered.
    - Organic Option may change the percent. A lower percent begins only after notice in the app, and it never applies to deliveries that were already taken.

    ## 3. Cash
    - Money that customers pay in cash belongs to Organic Option. The rider deposits it on time and does not keep more than the limit shown in the app.

    ## 4. Damage and safety
    - The rider reports an accident, a loss or damaged goods in the app at once.
    - The rider answers for goods and cash that are lost through the rider''s own fault.

    ## 5. End of the agreement
    - Each side can end this agreement at any time. The cash is handed over first, and the wallet balance is paid out.

    ## 6. Law
    - The law of Bangladesh applies to this agreement.', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', NULL, NULL, 'rider', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'রাইডারের চুক্তিপত্র', 'Rider agreement', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 1);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    UPDATE config."PlatformSettings" SET "Description" = 'Commission a new shop starts with, on the sale after discount (%); change it per shop afterwards'
    WHERE "Key" = 'Commission.FarmerPercent';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    UPDATE config."PlatformSettings" SET "Description" = 'Share of the delivery charge a new rider starts with (%); change it per rider afterwards'
    WHERE "Key" = 'Commission.RiderSharePercent';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Agreement.NoticeDays', 'Days between telling and starting a higher commission, a lower rider share or a new agreement text', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '7', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Agreement.Required', 'Farmers must sign the agreement before they sell and riders before they go online', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'true', 'boolean');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE UNIQUE INDEX "IX_AgreementTexts_Party_Version" ON content."AgreementTexts" ("Party", "Version");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE INDEX "IX_CommissionTerms_RiderId_ValidFrom" ON finance."CommissionTerms" ("RiderId", "ValidFrom");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE INDEX "IX_CommissionTerms_ShopId_ValidFrom" ON finance."CommissionTerms" ("ShopId", "ValidFrom");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE INDEX "IX_SignedAgreements_RiderId_SignedAt" ON finance."SignedAgreements" ("RiderId", "SignedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE INDEX "IX_SignedAgreements_ShopId_SignedAt" ON finance."SignedAgreements" ("ShopId", "SignedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE INDEX "IX_SignedAgreements_SignedBy" ON finance."SignedAgreements" ("SignedBy");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    CREATE INDEX "IX_SignedAgreements_TextId" ON finance."SignedAgreements" ("TextId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    INSERT INTO finance."CommissionTerms" ("ShopId", "Percent", "ValidFrom", "CreatedBy", "CreatedDateTime")
    SELECT s."Id", (SELECT "Value"::numeric FROM config."PlatformSettings" WHERE "Key" = 'Commission.FarmerPercent'), s."CreatedDateTime", 'SYSTEM', now()
    FROM shop."Shops" s;
    INSERT INTO finance."CommissionTerms" ("RiderId", "Percent", "ValidFrom", "CreatedBy", "CreatedDateTime")
    SELECT r."Id", (SELECT "Value"::numeric FROM config."PlatformSettings" WHERE "Key" = 'Commission.RiderSharePercent'), r."CreatedDateTime", 'SYSTEM', now()
    FROM delivery."RiderProfiles" r;
    UPDATE sales."ShopOrders" SET "CommissionPercent" = round("CommissionAmount" * 100 / nullif("Subtotal" - "DiscountTotal", 0), 2) WHERE "Status" = 'delivered';
    UPDATE delivery."Deliveries" SET "RiderSharePercent" = coalesce(round("RiderEarning" * 100 / nullif("DeliveryFee", 0), 2), 100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173242_CommissionAndAgreements') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223173242_CommissionAndAgreements', '10.0.13');
    END IF;
END $EF$;
COMMIT;

