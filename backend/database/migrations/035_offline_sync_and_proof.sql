START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    DELETE FROM config."PlatformSettings"
    WHERE "Key" = 'Delivery.RequireOtp';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE sales."Orders" ADD "CustomerReceivedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE sales."Orders" ADD "DeliveryReportedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE delivery."DeliveryOffers" ADD "IsSameWay" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE delivery."DeliveryOffers" ADD "MetersFromWay" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE delivery."Deliveries" ADD "RiderCode" character varying(6);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE delivery."Deliveries" ADD "WrongCodeAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE delivery."Deliveries" ADD "WrongCodes" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE delivery."Deliveries" ADD "WrongRiderCodeAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE delivery."Deliveries" ADD "WrongRiderCodes" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE TABLE delivery."DeliveryProofs" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "DeliveryId" uuid NOT NULL,
        "RiderId" uuid NOT NULL,
        "Stage" character varying(40) NOT NULL,
        "OperationId" uuid,
        "HappenedAt" timestamp with time zone NOT NULL,
        "ReceivedAt" timestamp with time zone NOT NULL,
        "ConfirmedAt" timestamp with time zone,
        "ByCustomer" boolean NOT NULL,
        "Code" character varying(20),
        "CodeWasRight" boolean NOT NULL,
        "CashCollected" numeric(18,2),
        "Location" geography (point, 4326),
        "HasPhoto" boolean NOT NULL,
        "PhotoUrl" character varying(1000),
        "PhotoAt" timestamp with time zone,
        "PhotoDeletedAt" timestamp with time zone,
        "CheckReason" character varying(40),
        "CheckedAt" timestamp with time zone,
        "CheckedBy" uuid,
        "CheckNote" character varying(500),
        CONSTRAINT "PK_DeliveryProofs" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_DeliveryProofs_CheckReason" CHECK ("CheckReason" IN ('photo_only', 'wrong_code', 'order_cancelled', 'other_rider', 'delivery_closed')),
        CONSTRAINT "CK_DeliveryProofs_Stage" CHECK ("Stage" IN ('pickup', 'hand_over')),
        CONSTRAINT "FK_DeliveryProofs_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_DeliveryProofs_RiderProfiles_RiderId" FOREIGN KEY ("RiderId") REFERENCES delivery."RiderProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE TABLE delivery."PastDeliveries" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "RiderId" uuid NOT NULL,
        "EndedAt" timestamp with time zone NOT NULL,
        CONSTRAINT "PK_PastDeliveries" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_PastDeliveries_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_PastDeliveries_RiderProfiles_RiderId" FOREIGN KEY ("RiderId") REFERENCES delivery."RiderProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE TABLE identity."SyncOperations" (
        "OperationId" uuid NOT NULL,
        "UserId" uuid NOT NULL,
        "DeviceId" character varying(200) NOT NULL,
        "Kind" character varying(40) NOT NULL,
        "OccurredAt" timestamp with time zone NOT NULL,
        "ReceivedAt" timestamp with time zone NOT NULL,
        "Status" character varying(40) NOT NULL,
        "Message" character varying(1000),
        "Current" jsonb,
        "PhotoHashes" text[] NOT NULL,
        CONSTRAINT "PK_SyncOperations" PRIMARY KEY ("OperationId"),
        CONSTRAINT "CK_SyncOperations_Kind" CHECK ("Kind" IN ('product_create', 'product_update', 'product_stock', 'product_delete', 'pickup_confirm', 'delivery_confirm', 'delivery_failed', 'order_received')),
        CONSTRAINT "CK_SyncOperations_Status" CHECK ("Status" IN ('applied', 'already_applied', 'conflict', 'rejected')),
        CONSTRAINT "FK_SyncOperations_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.ProofKeepDays', 'Days the photos of a hand-over are kept', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '30', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.ProofMode', 'What a rider needs to confirm a delivery: code_or_photo (the customer''s code or a photo of the goods at the door), code (only the code) or none', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'code_or_photo', 'string');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.BatchPickupKm', 'Another order also fits when its shop is at most this many km from a pickup the rider still has in front', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '1', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.SameWaySeconds', 'Seconds a waiting order is offered first to a rider who is already on this way (0 = off)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '20', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE INDEX "IX_DeliveryProofs_DeliveryId_Stage" ON delivery."DeliveryProofs" ("DeliveryId", "Stage");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE UNIQUE INDEX "IX_DeliveryProofs_OperationId" ON delivery."DeliveryProofs" ("OperationId") WHERE "OperationId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE INDEX "IX_DeliveryProofs_OrderId" ON delivery."DeliveryProofs" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE INDEX "IX_DeliveryProofs_OrderId_ToCheck" ON delivery."DeliveryProofs" ("OrderId") WHERE "CheckReason" IS NOT NULL AND "CheckedAt" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE INDEX "IX_DeliveryProofs_ReceivedAt" ON delivery."DeliveryProofs" ("ReceivedAt") WHERE "PhotoUrl" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE INDEX "IX_DeliveryProofs_RiderId" ON delivery."DeliveryProofs" ("RiderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE INDEX "IX_PastDeliveries_OrderId" ON delivery."PastDeliveries" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE INDEX "IX_PastDeliveries_RiderId" ON delivery."PastDeliveries" ("RiderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE INDEX "BRIN_SyncOperations_ReceivedAt" ON identity."SyncOperations" USING brin ("ReceivedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    CREATE INDEX "IX_SyncOperations_UserId_ReceivedAt" ON identity."SyncOperations" ("UserId", "ReceivedAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225023236_OfflineSyncAndProof') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261225023236_OfflineSyncAndProof', '10.0.13');
    END IF;
END $EF$;
COMMIT;

