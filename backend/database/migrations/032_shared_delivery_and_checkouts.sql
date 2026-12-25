START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    ALTER TABLE config."DeliveryChargeRules" DROP CONSTRAINT "CK_DeliveryChargeRules_RuleType";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    ALTER TABLE sales."Payments" ADD "CheckoutId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    ALTER TABLE sales."Orders" ADD "CheckoutId" uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    ALTER TABLE sales."Orders" ADD "PartCount" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    ALTER TABLE sales."Orders" ADD "PartNumber" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    CREATE TABLE sales."PaymentOrders" (
        "PaymentId" uuid NOT NULL,
        "OrderId" uuid NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "RefundedAt" timestamp with time zone,
        "RefundReference" character varying(100),
        "RefundNote" character varying(500),
        CONSTRAINT "PK_PaymentOrders" PRIMARY KEY ("PaymentId", "OrderId"),
        CONSTRAINT "CK_PaymentOrders_Amount" CHECK ("Amount" >= 0),
        CONSTRAINT "FK_PaymentOrders_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_PaymentOrders_Payments_PaymentId" FOREIGN KEY ("PaymentId") REFERENCES sales."Payments" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    UPDATE content."ContentPages" SET "BodyBn" = '## আমরা কারা
    অর্গানিক অপশন আপনাকে সরাসরি স্থানীয় কৃষকদের সাথে যুক্ত করে। প্রতিটি দোকান চালান সংশ্লিষ্ট কৃষক; অ্যাপ, পেমেন্ট ও নিজস্ব রাইডার সেবা দিই আমরা।

    ## আপনার অ্যাকাউন্ট
    - আসল নাম ও সচল ফোন নম্বর ব্যবহার করুন — ডেলিভারির সময় রাইডার এই নম্বরে ফোন করেন।
    - পাসওয়ার্ড গোপন রাখুন। আপনার অ্যাকাউন্ট থেকে দেওয়া অর্ডারের দায় আপনার।

    ## অর্ডার
    - একসাথে কয়েকটি দোকান থেকে কিনতে পারেন। প্রতিটি দোকান নিজের অংশ প্যাক করে। কাছাকাছি দোকানের পণ্য এক ডেলিভারিতে আসে: একটি চার্জ, আর প্রতিটি বাড়তি দোকানের জন্য অল্প টাকা। দূরের দোকানের পণ্য আলাদা অর্ডার হিসেবে আসে, প্রতিটির নিজের ডেলিভারি চার্জ থাকে।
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
    আমরা এই শর্তাবলি হালনাগাদ করতে পারি; সর্বশেষ পরিবর্তনের তারিখ এই পাতায় দেখানো হয়। প্রশ্ন থাকলে: সহায়তা কেন্দ্র → যোগাযোগ করুন।', "BodyEn" = '## Who we are
    Organic Option connects you directly with local farmers. Each shop is run by its farmer; we provide the app, the payments and our own riders.

    ## Your account
    - Use your real name and a phone number you can be reached on — riders call it during delivery.
    - Keep your password private. You are responsible for orders placed from your account.

    ## Orders
    - You can buy from several shops at once. Each shop packs its own part. Shops close to each other go in one delivery: one charge and a small amount for each further shop. Goods of shops far from each other come as separate orders, each with its own delivery charge.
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
    We may update these terms; the date of the last change is shown on this page. Questions: Help centre → Contact us.'
    WHERE "Id" = '00000000-0000-0000-0020-000000000001';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000003dc-0001-0000-0000-000000000000', 10.0, NULL, TRUE, FALSE, 'extra_stop', 25, 1.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000003dc-0002-0000-0000-000000000000', 20.0, NULL, TRUE, FALSE, 'extra_stop', 26, 2.0);
    INSERT INTO config."DeliveryChargeRules" ("Id", "Charge", "DeliveryClass", "IsActive", "IsPerUnit", "RuleType", "SortOrder", "UpToValue")
    VALUES ('000003dc-0003-0000-0000-000000000000', 30.0, NULL, TRUE, FALSE, 'extra_stop', 27, 3.0);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    UPDATE content."FaqItems" SET "AnswerBn" = 'প্রতি ডেলিভারিতে একটি চার্জ: দোকান থেকে আপনার ঠিকানার দূরত্ব ও পণ্যের পরিমাণ অনুযায়ী। কাছাকাছি দোকানের পণ্য এক ডেলিভারিতে আসে, তখন প্রতিটি বাড়তি দোকানের জন্য শুধু অল্প টাকা যোগ হয়। দূরের দোকানের পণ্য আলাদা ডেলিভারিতে আসে। নিশ্চিত করার আগেই চেকআউটে সঠিক চার্জ দেখানো হয়।', "AnswerEn" = 'One charge for each delivery, by the distance from the shop to your address and the size of the goods. Shops close to each other go in one delivery, with only a small amount for each further shop. Shops far from each other come in separate deliveries. Checkout shows the exact charge before you confirm.'
    WHERE "Id" = '00000000-0000-0000-0021-000000000003';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.MaxShopsPerDelivery', 'At most this many shops in one delivery', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '3', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.SharedDeliveryEnabled', 'Shops close to each other go in one delivery with a small amount for each further shop; the others become orders of their own', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'true', 'boolean');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    UPDATE sales."Orders" SET "CheckoutId" = "Id", "PartNumber" = 1, "PartCount" = 1;
    UPDATE sales."Payments" SET "CheckoutId" = "OrderId";
    INSERT INTO sales."PaymentOrders" ("PaymentId", "OrderId", "Amount", "RefundedAt", "RefundReference", "RefundNote")
    SELECT "Id", "OrderId", "Amount",
           CASE WHEN "Status" = 'refunded' THEN COALESCE("RefundedAt", "PaidAt", "CreatedDateTime") END,
           CASE WHEN "Status" = 'refunded' THEN "RefundReference" END, CASE WHEN "Status" = 'refunded' THEN "RefundNote" END
    FROM sales."Payments";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    CREATE INDEX "IX_Payments_CheckoutId" ON sales."Payments" ("CheckoutId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    CREATE UNIQUE INDEX "IX_Orders_CheckoutId_PartNumber" ON sales."Orders" ("CheckoutId", "PartNumber");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    ALTER TABLE sales."Orders" ADD CONSTRAINT "CK_Orders_Part" CHECK ("PartNumber" >= 1 AND "PartNumber" <= "PartCount");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    ALTER TABLE config."DeliveryChargeRules" ADD CONSTRAINT "CK_DeliveryChargeRules_RuleType" CHECK ("RuleType" IN ('distance', 'quantity', 'extra_stop'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    CREATE INDEX "IX_PaymentOrders_OrderId" ON sales."PaymentOrders" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225012748_SharedDeliveryAndCheckouts') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261225012748_SharedDeliveryAndCheckouts', '10.0.13');
    END IF;
END $EF$;
COMMIT;

