START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    DROP INDEX identity."IX_UserProfiles_Email";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    ALTER TABLE identity."UserProfiles" ADD "PhoneVerifiedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    ALTER TABLE identity."UserProfiles" ADD "SmsChoice" character varying(40) NOT NULL DEFAULT 'when_needed';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE TABLE identity."PhoneCodes" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "PhoneNumber" character varying(20) NOT NULL,
        "Purpose" character varying(40) NOT NULL,
        "UserId" uuid,
        "AppType" character varying(40) NOT NULL,
        "CodeHash" character varying(64) NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "Tries" integer NOT NULL,
        "UsedAt" timestamp with time zone,
        "KeyHash" character varying(64),
        "KeyExpiresAt" timestamp with time zone,
        "KeyUsedAt" timestamp with time zone,
        "IpAddress" character varying(64),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PhoneCodes" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_PhoneCodes_AppType" CHECK ("AppType" IN ('customer', 'farmer', 'rider', 'admin')),
        CONSTRAINT "CK_PhoneCodes_Purpose" CHECK ("Purpose" IN ('sign_in', 'reset_password', 'change_number')),
        CONSTRAINT "FK_PhoneCodes_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE TABLE content."SmsMessages" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "PhoneNumber" character varying(20) NOT NULL,
        "UserId" uuid,
        "Kind" character varying(40) NOT NULL,
        "Status" character varying(40) NOT NULL,
        "Text" character varying(1000) NOT NULL,
        "Parts" integer NOT NULL,
        "Cost" numeric(10,4) NOT NULL,
        "Tries" integer NOT NULL,
        "NextTryAt" timestamp with time zone,
        "SentAt" timestamp with time zone,
        "ProviderId" character varying(100),
        "Error" character varying(300),
        "ReferenceId" uuid,
        "CreatedDateTime" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_SmsMessages" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_SmsMessages_Kind" CHECK ("Kind" IN ('code', 'order_confirmed', 'new_order', 'order_cancelled', 'delivered', 'withdrawal_paid', 'account')),
        CONSTRAINT "CK_SmsMessages_Status" CHECK ("Status" IN ('waiting', 'sent', 'failed', 'over_limit')),
        CONSTRAINT "FK_SmsMessages_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('SignIn.PhoneEnabled', 'Register and sign in with a phone number (needs an SMS provider)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'true', 'boolean');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.Account', 'SMS when an account was approved or suspended', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'false', 'boolean');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.CodesPerAddressPerDay', 'Codes by SMS asked for from one internet address in 24 hours', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '100', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.CodesPerNumberPerDay', 'Codes by SMS for one phone number in 24 hours', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '10', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.Delivered', 'SMS to the customer after the delivery, with the amount', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'false', 'boolean');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.MonthlyLimit', 'SMS a month (0 = no limit); above it only codes are sent, up to twice as many', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '5000', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.NewOrder', 'SMS to the farmer for a new order', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'true', 'boolean');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.OrderCancelled', 'SMS when an order was cancelled', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'false', 'boolean');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.OrderConfirmed', 'SMS to the customer when a shop confirmed the order', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'true', 'boolean');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.Price', 'Price of one SMS (BDT), when the provider does not tell it', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '0.35', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Sms.WithdrawalPaid', 'SMS when a payout was sent', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'true', 'boolean');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    UPDATE identity."UserProfiles" SET "PhoneNumber" = '+880' || right(regexp_replace("PhoneNumber", '[^0-9]', '', 'g'), 10)
    WHERE regexp_replace("PhoneNumber", '[^0-9]', '', 'g') ~ '^(00880|880|0)1[3-9][0-9]{8}$';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE UNIQUE INDEX "IX_UserProfiles_Email" ON identity."UserProfiles" ("Email") WHERE "IsDeleted" = false AND "Email" <> '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE UNIQUE INDEX "IX_UserProfiles_PhoneNumber" ON identity."UserProfiles" ("PhoneNumber") WHERE "IsDeleted" = false AND "PhoneVerifiedAt" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    ALTER TABLE identity."UserProfiles" ADD CONSTRAINT "CK_UserProfiles_SmsChoice" CHECK ("SmsChoice" IN ('when_needed', 'always', 'never'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended', 'return_trip_new', 'return_trip_assigned', 'goods_coming_back', 'goods_back', 'failed_trip_paid', 'pickup_reminder', 'rider_too_slow', 'order_taken_back', 'work_waiting', 'complaint_to_answer', 'certificate_to_check', 'certificate_approved', 'certificate_rejected', 'profile_change_to_check', 'profile_change_approved', 'profile_change_rejected', 'deliver_again', 'goods_to_confirm', 'comment_new', 'comment_answered', 'goods_loss_paid', 'money_does_not_add_up', 'correction_to_check', 'backup_failed', 'sms_limit'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE INDEX "IX_PhoneCodes_IpAddress_CreatedDateTime" ON identity."PhoneCodes" ("IpAddress", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE UNIQUE INDEX "IX_PhoneCodes_KeyHash" ON identity."PhoneCodes" ("KeyHash");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE INDEX "IX_PhoneCodes_PhoneNumber_CreatedDateTime" ON identity."PhoneCodes" ("PhoneNumber", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE INDEX "IX_PhoneCodes_UserId" ON identity."PhoneCodes" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE INDEX "IX_SmsMessages_CreatedDateTime" ON content."SmsMessages" ("CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE INDEX "IX_SmsMessages_NextTryAt" ON content."SmsMessages" ("NextTryAt") WHERE "Status" = 'waiting';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE INDEX "IX_SmsMessages_SentAt" ON content."SmsMessages" ("SentAt") WHERE "SentAt" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    CREATE UNIQUE INDEX "IX_SmsMessages_UserId_Kind_ReferenceId" ON content."SmsMessages" ("UserId", "Kind", "ReferenceId") WHERE "ReferenceId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226230416_PhoneAndSms') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226230416_PhoneAndSms', '10.0.13');
    END IF;
END $EF$;
COMMIT;

