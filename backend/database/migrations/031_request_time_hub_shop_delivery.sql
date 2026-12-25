START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE finance."WalletTransactions" DROP CONSTRAINT "CK_WalletTransactions_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."ShopOrders" ADD "DeliveryEarning" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."ShopOrders" ADD "WrongCodeAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."ShopOrders" ADD "WrongCodes" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."Orders" ADD "DeliveredByShop" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."OrderRequests" ADD "HubId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."OrderRequests" ADD "OrderDirectly" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."OrderRequests" ADD "SlotEnd" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."OrderRequests" ADD "SlotStart" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."OrderRequestQuotes" ADD "DeliveryWay" character varying(40) NOT NULL DEFAULT 'rider_picks_up';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."OrderRequestQuotes" ADD "SlotSaving" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Delivery.ShopCanDeliver', 'A shop may bring an order itself instead of giving it to a rider', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'true', 'boolean');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE finance."WalletTransactions" ADD CONSTRAINT "CK_WalletTransactions_Type" CHECK ("Type" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus', 'cash_kept'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    CREATE INDEX "IX_OrderRequests_HubId" ON sales."OrderRequests" ("HubId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."OrderRequests" ADD CONSTRAINT "CK_OrderRequests_Asked" CHECK (("ShopId" IS NULL OR "HubId" IS NULL) AND (NOT "OrderDirectly" OR "ShopId" IS NOT NULL) AND ("SlotStart" IS NULL) = ("SlotEnd" IS NULL));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."OrderRequestQuotes" ADD CONSTRAINT "CK_OrderRequestQuotes_DeliveryWay" CHECK ("DeliveryWay" IN ('rider_picks_up', 'bring_to_hub', 'shop_delivers'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    ALTER TABLE sales."OrderRequests" ADD CONSTRAINT "FK_OrderRequests_Hubs_HubId" FOREIGN KEY ("HubId") REFERENCES shop."Hubs" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225002125_RequestTimeHubShopDelivery') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261225002125_RequestTimeHubShopDelivery', '10.0.13');
    END IF;
END $EF$;
COMMIT;

