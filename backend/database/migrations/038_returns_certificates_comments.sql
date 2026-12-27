START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE finance."WalletTransactions" DROP CONSTRAINT "CK_WalletTransactions_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE finance."WithdrawalRequests" ADD "ApprovedBy" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE finance."WithdrawalRequests" ADD "HeldAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE catalog."SaleCampaigns" ADD "BannerUrl" character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE sales."OrderComplaints" ADD "ShopRemindedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE delivery."Deliveries" ADD "FailedTripPay" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE delivery."Deliveries" ADD "PickupRemindedAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE delivery."Deliveries" ADD "SlowToldAt" timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE TABLE content."BlogComments" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "BlogId" uuid NOT NULL,
        "ParentId" uuid,
        "UserId" uuid,
        "Name" character varying(200) NOT NULL,
        "Body" character varying(2000) NOT NULL,
        "Status" character varying(40) NOT NULL,
        "FlaggedTerms" character varying(300),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_BlogComments" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_BlogComments_Status" CHECK ("Status" IN ('waiting', 'shown', 'hidden')),
        CONSTRAINT "FK_BlogComments_BlogComments_ParentId" FOREIGN KEY ("ParentId") REFERENCES content."BlogComments" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_BlogComments_BlogPosts_BlogId" FOREIGN KEY ("BlogId") REFERENCES content."BlogPosts" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_BlogComments_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE TABLE catalog."Certificates" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ShopId" uuid NOT NULL,
        "ProductId" uuid,
        "Title" character varying(150) NOT NULL,
        "Issuer" character varying(150),
        "Number" character varying(100),
        "ValidUntil" date,
        "FileUrl" character varying(1000),
        "LinkUrl" character varying(1000),
        "Status" character varying(40) NOT NULL,
        "ReviewNote" character varying(500),
        "ReviewedBy" uuid,
        "ReviewedAt" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_Certificates" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Certificates_Status" CHECK ("Status" IN ('pending', 'approved', 'rejected')),
        CONSTRAINT "FK_Certificates_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES catalog."Products" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_Certificates_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE TABLE delivery."GoodsReturns" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "ShopOrderId" uuid NOT NULL,
        "ShopId" uuid NOT NULL,
        "ComplaintId" uuid,
        "Kind" character varying(40) NOT NULL,
        "Way" character varying(40) NOT NULL,
        "Status" character varying(40) NOT NULL,
        "RiderId" uuid,
        "RiderPay" numeric(18,2) NOT NULL,
        "AssignedAt" timestamp with time zone,
        "PickedUpAt" timestamp with time zone,
        "ClosedAt" timestamp with time zone,
        "RestockWhenBack" boolean NOT NULL,
        "CanBeSold" boolean,
        "Note" character varying(500),
        "RemindedAt" timestamp with time zone,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_GoodsReturns" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_GoodsReturns_Kind" CHECK ("Kind" IN ('customer_return', 'not_delivered')),
        CONSTRAINT "CK_GoodsReturns_Status" CHECK ("Status" IN ('waiting_for_rider', 'to_fetch', 'on_the_way', 'back_in_shop', 'cancelled')),
        CONSTRAINT "CK_GoodsReturns_Way" CHECK ("Way" IN ('rider', 'customer', 'shop')),
        CONSTRAINT "FK_GoodsReturns_OrderComplaints_ComplaintId" FOREIGN KEY ("ComplaintId") REFERENCES sales."OrderComplaints" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_GoodsReturns_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_GoodsReturns_RiderProfiles_RiderId" FOREIGN KEY ("RiderId") REFERENCES delivery."RiderProfiles" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_GoodsReturns_ShopOrders_ShopOrderId" FOREIGN KEY ("ShopOrderId") REFERENCES sales."ShopOrders" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_GoodsReturns_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE TABLE identity."ProfileChanges" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "UserId" uuid NOT NULL,
        "Party" character varying(40) NOT NULL,
        "NationalId" character varying(256),
        "DrivingLicenseNo" character varying(256),
        "DateOfBirth" date,
        "VehicleType" character varying(40),
        "Status" character varying(40) NOT NULL,
        "ReviewedBy" uuid,
        "ReviewedAt" timestamp with time zone,
        "RejectionReason" character varying(1000),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_ProfileChanges" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_ProfileChanges_Party" CHECK ("Party" IN ('farmer', 'rider')),
        CONSTRAINT "CK_ProfileChanges_Status" CHECK ("Status" IN ('pending', 'approved', 'rejected', 'suspended')),
        CONSTRAINT "CK_ProfileChanges_VehicleType" CHECK ("VehicleType" IN ('bicycle', 'motorcycle', 'van', 'truck', 'car', 'boat', 'other')),
        CONSTRAINT "FK_ProfileChanges_UserProfiles_UserId" FOREIGN KEY ("UserId") REFERENCES identity."UserProfiles" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    UPDATE config."PlatformSettings" SET "Value" = '5'
    WHERE "Key" = 'Commission.FarmerPercent';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    UPDATE config."PlatformSettings" SET "Value" = '80'
    WHERE "Key" = 'Commission.RiderSharePercent';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    UPDATE config."PlatformSettings" SET "Value" = '30'
    WHERE "Key" = 'Shop.AcceptTimeoutMinutes';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.PickupReminderMinutes', 'Minutes after which a rider who has not picked the goods up is reminded (0 = never)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '20', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Dispatch.SlowAlertMinutes', 'Minutes after which the admins are told that a rider has not picked the goods up (0 = never)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '40', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Rider.FailedTripPercent', 'Part of the rider''s earning for a trip that ended without a delivery and was not the rider''s fault (%)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '50', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Withdrawal.SecondAdminFrom', 'From this amount (BDT) another admin than the one who approved marks a payout as paid (0 = never)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '5000', 'decimal');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Work.ReminderHours', 'Hours after which waiting work is reported to the admins again (0 = never)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '24', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE finance."WalletTransactions" ADD CONSTRAINT "CK_WalletTransactions_Type" CHECK ("Type" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost', 'wallet_payment', 'bonus', 'cash_kept', 'trip_pay'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled', 'order_scheduled_for_shop', 'order_pack_now', 'complaint_decided_for_shop', 'invite_bonus', 'welcome_bonus', 'loyalty_bonus', 'payment_to_check', 'payment_check_due', 'payment_rejected', 'order_taken_from_hub', 'shop_on_the_way', 'order_request_ordered', 'order_taken_from_shop', 'delivery_proof_to_check', 'same_way_offer', 'confirm_goods_received', 'delivery_confirmed_by_customer', 'payment_risky', 'refund_refused', 'top_shop_won', 'top_shop_ended', 'top_rider_won', 'top_rider_ended', 'hub_shop_manager', 'hub_shop_manager_ended', 'return_trip_new', 'return_trip_assigned', 'goods_coming_back', 'goods_back', 'failed_trip_paid', 'pickup_reminder', 'rider_too_slow', 'order_taken_back', 'work_waiting', 'complaint_to_answer', 'certificate_to_check', 'certificate_approved', 'certificate_rejected', 'profile_change_to_check', 'profile_change_approved', 'profile_change_rejected', 'deliver_again', 'goods_to_confirm', 'comment_new', 'comment_answered'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_BlogComments_BlogId_CreatedDateTime" ON content."BlogComments" ("BlogId", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_BlogComments_ParentId" ON content."BlogComments" ("ParentId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_BlogComments_Status_CreatedDateTime" ON content."BlogComments" ("Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_BlogComments_UserId" ON content."BlogComments" ("UserId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_Certificates_ProductId" ON catalog."Certificates" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_Certificates_ShopId_Status" ON catalog."Certificates" ("ShopId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_Certificates_Status_CreatedDateTime" ON catalog."Certificates" ("Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_GoodsReturns_ComplaintId" ON delivery."GoodsReturns" ("ComplaintId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_GoodsReturns_OrderId" ON delivery."GoodsReturns" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_GoodsReturns_RiderId_Status" ON delivery."GoodsReturns" ("RiderId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_GoodsReturns_ShopId_Status" ON delivery."GoodsReturns" ("ShopId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_GoodsReturns_Status_CreatedDateTime" ON delivery."GoodsReturns" ("Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE UNIQUE INDEX "UX_GoodsReturns_ShopOrderId_Open" ON delivery."GoodsReturns" ("ShopOrderId") WHERE "Status" IN ('waiting_for_rider', 'to_fetch', 'on_the_way');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE INDEX "IX_ProfileChanges_Status_CreatedDateTime" ON identity."ProfileChanges" ("Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    CREATE UNIQUE INDEX "UX_ProfileChanges_UserId_Party_Open" ON identity."ProfileChanges" ("UserId", "Party") WHERE "Status" = 'pending';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261226185546_ReturnsCertificatesComments') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261226185546_ReturnsCertificatesComments', '10.0.13');
    END IF;
END $EF$;
COMMIT;

