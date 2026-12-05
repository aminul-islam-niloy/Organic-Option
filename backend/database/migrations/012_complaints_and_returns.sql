START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    ALTER TABLE finance."WalletTransactions" DROP CONSTRAINT "CK_WalletTransactions_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    ALTER TABLE finance."Wallets" DROP CONSTRAINT "CK_Wallets_OwnerType";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    ALTER TABLE catalog."ProductCategories" ADD "IsReturnable" boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE TABLE sales."OrderComplaints" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderId" uuid NOT NULL,
        "ShopOrderId" uuid NOT NULL,
        "ShopId" uuid NOT NULL,
        "CustomerId" uuid NOT NULL,
        "Kind" character varying(40) NOT NULL,
        "Reason" character varying(40) NOT NULL,
        "Note" character varying(1000),
        "Status" character varying(40) NOT NULL,
        "ClaimAmount" numeric(18,2) NOT NULL,
        "ShopAnswer" character varying(40),
        "ShopNote" character varying(1000),
        "ShopAnsweredAt" timestamp with time zone,
        "Fault" character varying(40),
        "RefundAmount" numeric(18,2) NOT NULL,
        "ShopAction" character varying(40),
        "FineAmount" numeric(18,2) NOT NULL,
        "ReturnCharge" numeric(18,2) NOT NULL,
        "DecisionNote" character varying(1000),
        "DecidedBy" character varying(100),
        "DecidedAt" timestamp with time zone,
        "ResolvedAt" timestamp with time zone,
        "CreatedBy" text,
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" text,
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_OrderComplaints" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_OrderComplaints_Fault" CHECK ("Fault" IN ('platform', 'shop', 'rider', 'customer')),
        CONSTRAINT "CK_OrderComplaints_Kind" CHECK ("Kind" IN ('complaint', 'return')),
        CONSTRAINT "CK_OrderComplaints_Reason" CHECK ("Reason" IN ('damaged', 'not_fresh', 'wrong_item', 'missing_item', 'short_weight', 'other')),
        CONSTRAINT "CK_OrderComplaints_ShopAction" CHECK ("ShopAction" IN ('none', 'warning', 'fine')),
        CONSTRAINT "CK_OrderComplaints_ShopAnswer" CHECK ("ShopAnswer" IN ('accepted', 'disputed')),
        CONSTRAINT "CK_OrderComplaints_Status" CHECK ("Status" IN ('open', 'shop_answered', 'awaiting_return', 'resolved', 'rejected')),
        CONSTRAINT "FK_OrderComplaints_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_OrderComplaints_ShopOrders_ShopOrderId" FOREIGN KEY ("ShopOrderId") REFERENCES sales."ShopOrders" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE TABLE sales."OrderComplaintItems" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ComplaintId" uuid NOT NULL,
        "OrderItemId" uuid NOT NULL,
        "Quantity" numeric(12,3) NOT NULL,
        CONSTRAINT "PK_OrderComplaintItems" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_OrderComplaintItems_Quantity" CHECK ("Quantity" > 0),
        CONSTRAINT "FK_OrderComplaintItems_OrderComplaints_ComplaintId" FOREIGN KEY ("ComplaintId") REFERENCES sales."OrderComplaints" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_OrderComplaintItems_OrderItems_OrderItemId" FOREIGN KEY ("OrderItemId") REFERENCES sales."OrderItems" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE TABLE sales."OrderComplaintPhotos" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "ComplaintId" uuid NOT NULL,
        "Url" character varying(1000) NOT NULL,
        "SortOrder" integer NOT NULL,
        CONSTRAINT "PK_OrderComplaintPhotos" PRIMARY KEY ("Id"),
        CONSTRAINT "FK_OrderComplaintPhotos_OrderComplaints_ComplaintId" FOREIGN KEY ("ComplaintId") REFERENCES sales."OrderComplaints" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Complaint.FinesBeforeSuspension', 'Fines within the fine window that suspend a shop (0 = never)', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '3', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Complaint.FineWindowDays', 'Days counted for the fines that suspend a shop', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '90', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('Complaint.WindowHours', 'Hours after delivery a complaint or return can be filed', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '24', 'integer');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000001';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000002';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000003';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000004';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000005';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000006';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000007';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000008';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000009';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000010';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000011';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    UPDATE catalog."ProductCategories" SET "IsReturnable" = FALSE
    WHERE "Id" = '00000000-0000-0000-0001-000000000012';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    ALTER TABLE finance."WalletTransactions" ADD CONSTRAINT "CK_WalletTransactions_Type" CHECK ("Type" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    ALTER TABLE finance."Wallets" ADD CONSTRAINT "CK_Wallets_OwnerType" CHECK ("OwnerType" IN ('farmer', 'rider', 'platform', 'customer'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'offer_created', 'offer_withdrawn', 'product_expiring', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE INDEX "IX_OrderComplaintItems_ComplaintId" ON sales."OrderComplaintItems" ("ComplaintId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE INDEX "IX_OrderComplaintItems_OrderItemId" ON sales."OrderComplaintItems" ("OrderItemId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE INDEX "IX_OrderComplaintPhotos_ComplaintId" ON sales."OrderComplaintPhotos" ("ComplaintId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE INDEX "IX_OrderComplaints_CustomerId_CreatedDateTime" ON sales."OrderComplaints" ("CustomerId", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE INDEX "IX_OrderComplaints_OrderId" ON sales."OrderComplaints" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE INDEX "IX_OrderComplaints_ShopId_Status" ON sales."OrderComplaints" ("ShopId", "Status");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE INDEX "IX_OrderComplaints_Status_CreatedDateTime" ON sales."OrderComplaints" ("Status", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    CREATE UNIQUE INDEX "UX_OrderComplaints_ShopOrderId_Open" ON sales."OrderComplaints" ("ShopOrderId") WHERE "Status" IN ('open', 'shop_answered', 'awaiting_return');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261205214259_ComplaintsAndReturns') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261205214259_ComplaintsAndReturns', '10.0.13');
    END IF;
END $EF$;
COMMIT;

