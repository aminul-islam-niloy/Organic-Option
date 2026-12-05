START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205205505_OrderCancelRequests') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205205505_OrderCancelRequests') THEN
    CREATE TABLE sales."OrderCancelRequests" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "Reason" character varying(500) NOT NULL,
        "Status" character varying(40) NOT NULL,
        "RequestedAt" timestamp with time zone NOT NULL,
        "AnsweredBy" character varying(100),
        "AnsweredAt" timestamp with time zone,
        "AnswerNote" character varying(500),
        CONSTRAINT "PK_OrderCancelRequests" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_OrderCancelRequests_Status" CHECK ("Status" IN ('pending', 'approved', 'declined')),
        CONSTRAINT "FK_OrderCancelRequests_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205205505_OrderCancelRequests') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205205505_OrderCancelRequests') THEN
    CREATE INDEX "IX_OrderCancelRequests_OrderId" ON sales."OrderCancelRequests" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205205505_OrderCancelRequests') THEN
    CREATE UNIQUE INDEX "UX_OrderCancelRequests_OrderId_Pending" ON sales."OrderCancelRequests" ("OrderId") WHERE "Status" = 'pending';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205205505_OrderCancelRequests') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261205205505_OrderCancelRequests', '10.0.13');
    END IF;
END $EF$;
COMMIT;

