START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    ALTER TABLE finance."WalletTransactions" DROP CONSTRAINT "CK_WalletTransactions_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    ALTER TABLE delivery."GoodsReturns" DROP CONSTRAINT "CK_GoodsReturns_Status";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    ALTER TABLE delivery."GoodsReturns" ADD "RiderReason" character varying(40);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    CREATE TABLE finance."GoodsCompensations" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "GoodsReturnId" uuid NOT NULL,
        "Proposed" numeric(18,2) NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "Reason" character varying(500),
        "DecidedBy" uuid NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_GoodsCompensations" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_GoodsCompensations_Amount" CHECK ("Amount" >= 0 AND "Amount" <= "Proposed"),
        CONSTRAINT "FK_GoodsCompensations_GoodsReturns_GoodsReturnId" FOREIGN KEY ("GoodsReturnId") REFERENCES delivery."GoodsReturns" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    ALTER TABLE finance."WalletTransactions" ADD CONSTRAINT "CK_WalletTransactions_Type" CHECK ("Type" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus', 'cash_kept', 'trip_pay', 'goods_compensation'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended', 'return_trip_new', 'return_trip_assigned', 'goods_coming_back', 'goods_back', 'failed_trip_paid', 'pickup_reminder', 'rider_too_slow', 'order_taken_back', 'work_waiting', 'complaint_to_answer', 'certificate_to_check', 'certificate_approved', 'certificate_rejected', 'profile_change_to_check', 'profile_change_approved', 'profile_change_rejected', 'deliver_again', 'goods_to_confirm', 'comment_new', 'comment_answered', 'goods_loss_paid'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    ALTER TABLE delivery."GoodsReturns" ADD CONSTRAINT "CK_GoodsReturns_RiderReason" CHECK ("RiderReason" IN ('accident', 'wrong_product', 'items_lost'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    ALTER TABLE delivery."GoodsReturns" ADD CONSTRAINT "CK_GoodsReturns_Status" CHECK ("Status" IN ('waiting_for_rider', 'to_fetch', 'on_the_way', 'back_in_shop', 'cancelled', 'lost'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    CREATE UNIQUE INDEX "IX_GoodsCompensations_GoodsReturnId" ON finance."GoodsCompensations" ("GoodsReturnId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226210411_GoodsCompensation') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226210411_GoodsCompensation', '10.0.13');
    END IF;
END $EF$;
COMMIT;

