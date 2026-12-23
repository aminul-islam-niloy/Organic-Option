START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222231945_RefundReferenceAndDispatchStop') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222231945_RefundReferenceAndDispatchStop') THEN
    ALTER TABLE sales."Payments" ADD "RefundNote" character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222231945_RefundReferenceAndDispatchStop') THEN
    ALTER TABLE sales."Payments" ADD "RefundReference" character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222231945_RefundReferenceAndDispatchStop') THEN
    ALTER TABLE sales."Payments" ADD "RefundedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222231945_RefundReferenceAndDispatchStop') THEN
    ALTER TABLE sales."Orders" ADD "DispatchStoppedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222231945_RefundReferenceAndDispatchStop') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.StopAfterAttempts', 'Tries (about one a minute) after which the automatic rider search of an order stops and an admin takes over', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '120', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Rider.IdleShiftHours', 'A rider''s shift ends by itself after this many hours without a location (never during a delivery)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '12', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222231945_RefundReferenceAndDispatchStop') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261222231945_RefundReferenceAndDispatchStop') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261222231945_RefundReferenceAndDispatchStop', '10.0.13');
    END IF;
END $EF$;
COMMIT;

