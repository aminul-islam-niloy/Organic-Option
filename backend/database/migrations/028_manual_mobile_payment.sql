START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Payments" DROP CONSTRAINT "CK_Payments_Provider";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Orders" DROP CONSTRAINT "CK_Orders_PaymentStatus";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Payments" ADD "ReviewReminderAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Payments" ADD "ReviewedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Payments" ADD "ReviewedById" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Payments" ADD "SenderNumber" character varying(20);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Payments" ADD "SubmittedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Payment.BkashAccountKind', 'Kind of the bKash account: personal (Send Money) or merchant (Payment)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'personal', 'string');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Payment.BkashNumber', 'bKash number customers send the money to (empty = no bKash)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '', 'string');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Payment.CheckReminderHours', 'Admins are reminded of a bKash payment nobody checked after (hours)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '2', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    CREATE INDEX "IX_Payments_ReviewedById" ON sales."Payments" ("ReviewedById");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    CREATE INDEX "IX_Payments_ToCheck" ON sales."Payments" ("SubmittedAt") WHERE "SubmittedAt" IS NOT NULL AND "Status" = 'pending';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    CREATE UNIQUE INDEX "UX_Payments_TransactionId" ON sales."Payments" ("ProviderPaymentId") WHERE "SubmittedAt" IS NOT NULL AND "Status" <> 'failed';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Payments" ADD CONSTRAINT "CK_Payments_Provider" CHECK ("Provider" IN ('cash', 'stripe', 'ssl_commerz', 'bkash'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Orders" ADD CONSTRAINT "CK_Orders_PaymentStatus" CHECK ("PaymentStatus" IN ('unpaid', 'paid', 'refunded', 'failed', 'refund_pending', 'checking'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    ALTER TABLE sales."Payments" ADD CONSTRAINT "FK_Payments_UserProfiles_ReviewedById" FOREIGN KEY ("ReviewedById") REFERENCES identity."UserProfiles" ("Id") ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224201302_ManualMobilePayment') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261224201302_ManualMobilePayment', '10.0.13');
    END IF;
END $EF$;
COMMIT;

