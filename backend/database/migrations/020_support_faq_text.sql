START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223163816_SupportFaqText') THEN
    UPDATE content."FaqItems" SET "AnswerBn" = 'হ্যাঁ। **বিজ্ঞপ্তি** খুলে সেটিংসে গিয়ে কোন ধরনের খবর চান বেছে নিন। তালিকায় সবই থাকবে।', "AnswerEn" = 'Yes. Open **Notifications**, then the settings, and choose the groups you want to hear about. The list still keeps everything.', "QuestionBn" = 'বিজ্ঞপ্তি বন্ধ করা যায়?', "QuestionEn" = 'Can I turn off notifications?'
    WHERE "Id" = '00000000-0000-0000-0021-000000000031';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223163816_SupportFaqText') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223163816_SupportFaqText', '10.0.13');
    END IF;
END $EF$;
COMMIT;

