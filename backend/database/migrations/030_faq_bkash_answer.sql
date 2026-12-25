START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224213203_FaqBkashAnswer') THEN
    UPDATE content."FaqItems" SET "AnswerBn" = 'ক্যাশ অন ডেলিভারি, কার্ড ও বিকাশ; আপনার অর্ডারে কোনগুলো চলবে তা চেকআউটে দেখা যায়। বিকাশে আমাদের নম্বরে টাকা পাঠিয়ে অ্যাপে ট্রানজেকশন আইডি (TrxID) লিখুন। আমরা যাচাই করে অর্ডার নিশ্চিত করি।', "AnswerEn" = 'Cash on delivery, card and bKash; the checkout shows what is possible for your order. With bKash you send the amount to our number and write the transaction ID (TrxID) in the app. We check it and confirm your order.'
    WHERE "Id" = '00000000-0000-0000-0021-000000000005';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224213203_FaqBkashAnswer') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261224213203_FaqBkashAnswer', '10.0.13');
    END IF;
END $EF$;
COMMIT;

