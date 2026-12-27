START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    ALTER TABLE finance."WalletTransactions" ADD "BookingKey" character varying(160) NOT NULL DEFAULT '';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE TABLE finance."AdminLogs" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "At" timestamp with time zone NOT NULL,
        "UserId" uuid NOT NULL,
        "Kind" character varying(40) NOT NULL,
        "Subject" character varying(200) NOT NULL,
        "OldValue" character varying(1000),
        "NewValue" character varying(1000),
        "Amount" numeric(18,2),
        "Note" character varying(500),
        "ReferenceType" character varying(50),
        "ReferenceId" uuid,
        CONSTRAINT "PK_AdminLogs" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_AdminLogs_Kind" CHECK ("Kind" IN ('setting_changed', 'charge_rule_changed', 'withdrawal_approved', 'withdrawal_rejected', 'withdrawal_paid', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'cash_netted', 'correction_asked', 'correction_done', 'correction_rejected', 'payment_confirmed', 'payment_rejected', 'refund_sent', 'refund_by_hand', 'complaint_decided', 'goods_loss_decided', 'coupon_saved', 'order_cancelled')),
        CONSTRAINT "FK_AdminLogs_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE TABLE finance."MoneyChecks" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "CheckedAt" timestamp with time zone NOT NULL,
        "StartedBy" uuid,
        "Wallets" integer NOT NULL,
        "Entries" integer NOT NULL,
        "Orders" integer NOT NULL,
        "DifferenceCount" integer NOT NULL,
        CONSTRAINT "PK_MoneyChecks" PRIMARY KEY ("Id")
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE TABLE finance."WalletCorrections" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OwnerUserId" uuid,
        "OwnerType" character varying(40) NOT NULL,
        "BalanceChange" numeric(18,2) NOT NULL,
        "CashInHandChange" numeric(18,2) NOT NULL,
        "Reason" character varying(500) NOT NULL,
        "Status" character varying(40) NOT NULL,
        "RequestedBy" uuid NOT NULL,
        "DecidedBy" uuid,
        "DecidedAt" timestamp with time zone,
        "DecisionNote" character varying(500),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_WalletCorrections" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_WalletCorrections_OwnerType" CHECK ("OwnerType" IN ('farmer', 'rider', 'platform', 'customer')),
        CONSTRAINT "CK_WalletCorrections_Status" CHECK ("Status" IN ('waiting', 'done', 'rejected')),
        CONSTRAINT "FK_WalletCorrections_UserProfiles_DecidedBy" FOREIGN KEY ("DecidedBy") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_WalletCorrections_UserProfiles_OwnerUserId" FOREIGN KEY ("OwnerUserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_WalletCorrections_UserProfiles_RequestedBy" FOREIGN KEY ("RequestedBy") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE TABLE finance."MoneyDifferences" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "MoneyCheckId" uuid NOT NULL,
        "Kind" character varying(40) NOT NULL,
        "Subject" character varying(200) NOT NULL,
        "ReferenceId" uuid,
        "Expected" numeric(18,2) NOT NULL,
        "Found" numeric(18,2) NOT NULL,
        CONSTRAINT "PK_MoneyDifferences" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_MoneyDifferences_Kind" CHECK ("Kind" IN ('wallet_balance', 'wallet_cash', 'order_parts', 'order_payment', 'shop_earning', 'rider_earning', 'delivery_cash', 'withdrawal', 'cash_deposit')),
        CONSTRAINT "FK_MoneyDifferences_MoneyChecks_MoneyCheckId" FOREIGN KEY ("MoneyCheckId") REFERENCES finance."MoneyChecks" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Wallet.CorrectionSecondAdminFrom', 'From this amount (BDT) a correction of a wallet needs a second super admin (0 = never)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '1000', 'decimal');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    UPDATE finance."WalletTransactions" SET "ReferenceType" = COALESCE("ReferenceType", 'Entry'), "ReferenceId" = "Id" WHERE "ReferenceId" IS NULL;
    UPDATE finance."WalletTransactions" t SET "BookingKey" = k.key
    FROM (SELECT "Id", "Type" || ':' || "ReferenceType" || ':' || "ReferenceId"::text
                 || CASE WHEN row_number() OVER w = 1 THEN '' ELSE ':' || (row_number() OVER w)::text END AS key
          FROM finance."WalletTransactions" WINDOW w AS (PARTITION BY "WalletId", "Type", "ReferenceType", "ReferenceId" ORDER BY "OccurredAt", "Id")) k
    WHERE k."Id" = t."Id";
    ALTER TABLE finance."WalletTransactions" ALTER COLUMN "BookingKey" DROP DEFAULT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_WalletTransactions_OccurredAt" ON finance."WalletTransactions" ("OccurredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE UNIQUE INDEX "UX_WalletTransactions_BookingKey" ON finance."WalletTransactions" ("WalletId", "BookingKey");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended', 'return_trip_new', 'return_trip_assigned', 'goods_coming_back', 'goods_back', 'failed_trip_paid', 'pickup_reminder', 'rider_too_slow', 'order_taken_back', 'work_waiting', 'complaint_to_answer', 'certificate_to_check', 'certificate_approved', 'certificate_rejected', 'profile_change_to_check', 'profile_change_approved', 'profile_change_rejected', 'deliver_again', 'goods_to_confirm', 'comment_new', 'comment_answered', 'goods_loss_paid', 'money_does_not_add_up', 'correction_to_check'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_AdminLogs_At" ON finance."AdminLogs" ("At");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_AdminLogs_Kind_At" ON finance."AdminLogs" ("Kind", "At");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_AdminLogs_UserId" ON finance."AdminLogs" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_MoneyChecks_CheckedAt" ON finance."MoneyChecks" ("CheckedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_MoneyDifferences_MoneyCheckId" ON finance."MoneyDifferences" ("MoneyCheckId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_WalletCorrections_DecidedBy" ON finance."WalletCorrections" ("DecidedBy");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_WalletCorrections_OwnerUserId" ON finance."WalletCorrections" ("OwnerUserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_WalletCorrections_RequestedBy" ON finance."WalletCorrections" ("RequestedBy");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE INDEX "IX_WalletCorrections_Status_CreatedDateTime" ON finance."WalletCorrections" ("Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    CREATE OR REPLACE FUNCTION finance.entries_are_final() RETURNS trigger LANGUAGE plpgsql AS $fn$
    BEGIN
        RAISE EXCEPTION '% is final: rows are never changed or deleted. Correct a mistake with a new row.', TG_TABLE_NAME USING ERRCODE = 'integrity_constraint_violation';
    END $fn$;
    CREATE TRIGGER "TR_WalletTransactions_Final" BEFORE UPDATE OR DELETE ON finance."WalletTransactions" FOR EACH ROW EXECUTE FUNCTION finance.entries_are_final();
    CREATE TRIGGER "TR_WalletTransactions_NoTruncate" BEFORE TRUNCATE ON finance."WalletTransactions" FOR EACH STATEMENT EXECUTE FUNCTION finance.entries_are_final();
    CREATE TRIGGER "TR_AdminLogs_Final" BEFORE UPDATE OR DELETE ON finance."AdminLogs" FOR EACH ROW EXECUTE FUNCTION finance.entries_are_final();
    CREATE TRIGGER "TR_AdminLogs_NoTruncate" BEFORE TRUNCATE ON finance."AdminLogs" FOR EACH STATEMENT EXECUTE FUNCTION finance.entries_are_final();
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226221539_MoneySafety') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226221539_MoneySafety', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226223134_BackupNews') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226223134_BackupNews') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended', 'return_trip_new', 'return_trip_assigned', 'goods_coming_back', 'goods_back', 'failed_trip_paid', 'pickup_reminder', 'rider_too_slow', 'order_taken_back', 'work_waiting', 'complaint_to_answer', 'certificate_to_check', 'certificate_approved', 'certificate_rejected', 'profile_change_to_check', 'profile_change_approved', 'profile_change_rejected', 'deliver_again', 'goods_to_confirm', 'comment_new', 'comment_answered', 'goods_loss_paid', 'money_does_not_add_up', 'correction_to_check', 'backup_failed'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226223134_BackupNews') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226223134_BackupNews', '10.0.13');
    END IF;
END $EF$;
COMMIT;

