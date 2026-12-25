START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE finance."WalletTransactions" DROP CONSTRAINT "CK_WalletTransactions_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Payments" DROP CONSTRAINT "CK_Payments_Method";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Orders" DROP CONSTRAINT "CK_Orders_Amounts";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Orders" DROP CONSTRAINT "CK_Orders_PaymentMethod";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE shop."Shops" ADD "VipMinOrders" integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE shop."Shops" ADD "VipMinSpend" numeric(18,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Orders" ADD "RewardCheckedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Orders" ADD "WalletPaid" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Orders" ADD "WalletReturnedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Coupons" ADD "VipOnly" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    CREATE TABLE sales."CustomerRewards" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "CustomerId" uuid NOT NULL,
        "ReferralCode" character varying(20) NOT NULL,
        "InvitedById" uuid,
        "InvitedAt" timestamp with time zone,
        "InviteRewardedAt" timestamp with time zone,
        "InviterBonus" numeric(18,2) NOT NULL,
        "FriendBonus" numeric(18,2) NOT NULL,
        "Stamps" integer NOT NULL,
        "StampBonusTotal" numeric(18,2) NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_CustomerRewards" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_CustomerRewards_Amounts" CHECK ("InviterBonus" >= 0 AND "FriendBonus" >= 0 AND "StampBonusTotal" >= 0 AND "Stamps" >= 0),
        CONSTRAINT "CK_CustomerRewards_NotSelf" CHECK ("InvitedById" IS NULL OR "InvitedById" <> "CustomerId"),
        CONSTRAINT "FK_CustomerRewards_UserProfiles_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_CustomerRewards_UserProfiles_InvitedById" FOREIGN KEY ("InvitedById") REFERENCES identity."UserProfiles" ("Id") ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    CREATE TABLE shop."ShopVipCustomers" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ShopId" uuid NOT NULL,
        "CustomerId" uuid NOT NULL,
        "IsVip" boolean NOT NULL,
        "Note" character varying(300),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_ShopVipCustomers" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_ShopVipCustomers_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_ShopVipCustomers_UserProfiles_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Reward.FriendBonus', 'Taka in the wallet of the invited friend after the first order; 0 = off', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '0', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Reward.InviteMaxPerMonth', 'Invitations that give a bonus per customer and month', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '20', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Reward.InviteMinOrder', 'Goods in taka the friend''s first order needs at least', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '300', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Reward.InviterBonus', 'Taka in the wallet of a customer whose friend made a first order; 0 = off', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '0', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Reward.StampBonus', 'Taka in the wallet for a full card; 0 = off', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '0', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Reward.StampMinOrder', 'Goods in taka an order needs to count on the card', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '200', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Reward.StampOrders', 'Delivered orders that fill the card for frequent orders', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '5', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE finance."WalletTransactions" ADD CONSTRAINT "CK_WalletTransactions_Type" CHECK ("Type" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Payments" ADD CONSTRAINT "CK_Payments_Method" CHECK ("Method" IN ('cash_on_delivery', 'card', 'mobile_banking', 'wallet'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    CREATE INDEX "IX_Orders_DeliveredAt_ToReward" ON sales."Orders" ("DeliveredAt") WHERE "Status" = 'delivered' AND "RewardCheckedAt" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Orders" ADD CONSTRAINT "CK_Orders_Amounts" CHECK ("Subtotal" >= 0 AND "DiscountTotal" >= 0 AND "DeliveryCharge" >= 0 AND "CouponDiscount" >= 0 AND "Total" >= 0 AND "WalletPaid" >= 0 AND "WalletPaid" <= "Total");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Orders" ADD CONSTRAINT "CK_Orders_PaymentMethod" CHECK ("PaymentMethod" IN ('cash_on_delivery', 'card', 'mobile_banking', 'wallet'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    ALTER TABLE sales."Coupons" ADD CONSTRAINT "CK_Coupons_VipOnly" CHECK (NOT "VipOnly" OR "PaidBy" = 'shop');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    CREATE UNIQUE INDEX "IX_CustomerRewards_CustomerId" ON sales."CustomerRewards" ("CustomerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    CREATE INDEX "IX_CustomerRewards_InvitedById_InviteRewardedAt" ON sales."CustomerRewards" ("InvitedById", "InviteRewardedAt") WHERE "InvitedById" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    CREATE UNIQUE INDEX "IX_CustomerRewards_ReferralCode" ON sales."CustomerRewards" ("ReferralCode");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    CREATE INDEX "IX_ShopVipCustomers_CustomerId" ON shop."ShopVipCustomers" ("CustomerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    CREATE UNIQUE INDEX "IX_ShopVipCustomers_ShopId_CustomerId" ON shop."ShopVipCustomers" ("ShopId", "CustomerId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261224184855_CustomerWalletRewardsAndVip') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261224184855_CustomerWalletRewardsAndVip', '10.0.13');
    END IF;
END $EF$;
COMMIT;

