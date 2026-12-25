START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    ALTER TABLE shop."Shops" ADD "TopSince" date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    ALTER TABLE shop."Shops" ADD "TopUntil" date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    ALTER TABLE delivery."RiderProfiles" ADD "TopSince" date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    ALTER TABLE delivery."RiderProfiles" ADD "TopUntil" date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    ALTER TABLE delivery."PastDeliveries" ADD "CancelReason" character varying(40);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Rider.MaxHoursPerDay', 'Hours a rider may be online on one day (0 = no limit); a running delivery is always finished', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '0', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Top.Days', 'The last days that count for the best shops and riders', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '30', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Top.Enabled', 'Rewards for the best shops and riders', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', 'true', 'boolean');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Top.RiderDeliveries', 'Deliveries one of the best riders needs in these days', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '60', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Top.RiderExtraHours', 'Hours the best riders may work more on one day (only with a limit of working hours)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '2', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Top.RiderExtraOrders', 'Orders the best riders may carry more at the same time (only when several orders are allowed)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '1', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Top.RiderMinAccepted', 'Share of the offers (%) one of the best riders accepts at least', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '80', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Top.ShopCommissionOff', 'Percentage points the best shops pay less commission (0 = no reward for shops); the agreement stays as it is', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '2', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Top.ShopMinRating', 'Rating one of the best shops needs (with at least 5 reviews and without a fine)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '4.5', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Top.ShopOrders', 'Delivered orders one of the best shops needs in these days', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '30', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    ALTER TABLE delivery."PastDeliveries" ADD CONSTRAINT "CK_PastDeliveries_CancelReason" CHECK ("CancelReason" IN ('accident', 'wrong_product', 'items_lost'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261225033908_TopShopsAndRiders') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261225033908_TopShopsAndRiders', '10.0.13');
    END IF;
END $EF$;
COMMIT;

