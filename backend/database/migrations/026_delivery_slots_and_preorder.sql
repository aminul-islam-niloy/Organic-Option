START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    ALTER TABLE catalog."Products" ADD "AvailableFrom" date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    ALTER TABLE sales."Orders" ADD "DispatchFrom" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    ALTER TABLE sales."Orders" ADD "PackReminderAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    ALTER TABLE sales."Orders" ADD "SlotEnd" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    ALTER TABLE sales."Orders" ADD "SlotSaving" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    ALTER TABLE sales."Orders" ADD "SlotStart" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    CREATE TABLE delivery."DeliverySlots" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "StartTime" time without time zone NOT NULL,
        "EndTime" time without time zone NOT NULL,
        "MaxOrders" integer,
        "IsActive" boolean NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_DeliverySlots" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_DeliverySlots_Times" CHECK ("EndTime" > "StartTime" AND ("MaxOrders" IS NULL OR "MaxOrders" > 0))
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    INSERT INTO delivery."DeliverySlots" ("Id", "CreatedBy", "CreatedDateTime", "EndTime", "IsActive", "LastModifiedBy", "LastModifiedDateTime", "MaxOrders", "StartTime")
    VALUES ('00000000-0000-0000-0009-000000000001', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', TIME '11:00:00', TRUE, NULL, NULL, NULL, TIME '08:00:00');
    INSERT INTO delivery."DeliverySlots" ("Id", "CreatedBy", "CreatedDateTime", "EndTime", "IsActive", "LastModifiedBy", "LastModifiedDateTime", "MaxOrders", "StartTime")
    VALUES ('00000000-0000-0000-0009-000000000002', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', TIME '14:00:00', TRUE, NULL, NULL, NULL, TIME '11:00:00');
    INSERT INTO delivery."DeliverySlots" ("Id", "CreatedBy", "CreatedDateTime", "EndTime", "IsActive", "LastModifiedBy", "LastModifiedDateTime", "MaxOrders", "StartTime")
    VALUES ('00000000-0000-0000-0009-000000000003', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', TIME '18:00:00', TRUE, NULL, NULL, NULL, TIME '15:00:00');
    INSERT INTO delivery."DeliverySlots" ("Id", "CreatedBy", "CreatedDateTime", "EndTime", "IsActive", "LastModifiedBy", "LastModifiedDateTime", "MaxOrders", "StartTime")
    VALUES ('00000000-0000-0000-0009-000000000004', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', TIME '21:00:00', TRUE, NULL, NULL, NULL, TIME '18:00:00');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.SlotDaysAhead', 'Delivery times are offered until this many days ahead', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '3', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.SlotDiscountPercent', 'Percent off the delivery charge when the customer chooses a delivery time', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '20', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.SlotDispatchMinutes', 'Packing and the rider search start this many minutes before the delivery time', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '60', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.SlotLeadMinutes', 'A delivery time can be chosen until this many minutes before it begins', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '120', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Order.PreOrderMaxDays', 'A product can be offered for pre-order at most this many days before it is ready', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '30', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    CREATE INDEX "IX_Orders_DispatchFrom_ToPack" ON sales."Orders" ("DispatchFrom") WHERE "DispatchFrom" IS NOT NULL AND "PackReminderAt" IS NULL AND "Status" = 'placed';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    CREATE INDEX "IX_Orders_SlotStart" ON sales."Orders" ("SlotStart") WHERE "SlotStart" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    CREATE UNIQUE INDEX "IX_DeliverySlots_StartTime_EndTime" ON delivery."DeliverySlots" ("StartTime", "EndTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223220225_DeliverySlotsAndPreOrder') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223220225_DeliverySlotsAndPreOrder', '10.0.13');
    END IF;
END $EF$;
COMMIT;

