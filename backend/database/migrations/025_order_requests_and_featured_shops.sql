START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    ALTER TABLE content."Notifications" DROP CONSTRAINT "CK_Notifications_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    ALTER TABLE shop."Shops" ADD "FeaturedFrom" date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    ALTER TABLE shop."Shops" ADD "FeaturedOrder" integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    ALTER TABLE shop."Shops" ADD "FeaturedUntil" date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    ALTER TABLE sales."OrderItems" ALTER COLUMN "ProductId" DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    ALTER TABLE sales."OrderItems" ADD "CategoryId" uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE TABLE sales."OrderRequests" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "RequestNo" character varying(30) NOT NULL,
        "ClientRequestId" uuid,
        "CustomerId" uuid NOT NULL,
        "ShopId" uuid,
        "Status" character varying(40) NOT NULL,
        "RecipientName" character varying(150) NOT NULL,
        "RecipientPhone" character varying(30) NOT NULL,
        "DeliveryLocation" geography (point, 4326) NOT NULL,
        "Note" character varying(1000),
        "EstimatedSubtotal" numeric(18,2) NOT NULL,
        "EstimatedDeliveryMin" numeric(18,2) NOT NULL,
        "EstimatedDeliveryMax" numeric(18,2) NOT NULL,
        "ExpiresAt" timestamp with time zone NOT NULL,
        "ClosedAt" timestamp with time zone,
        "CancelReason" character varying(500),
        "OrderId" uuid,
        "AddressLine" character varying(300),
        "Area" character varying(150),
        "District" character varying(100),
        "Division" character varying(100),
        "PostCode" character varying(20),
        "Upazila" character varying(100),
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_OrderRequests" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_OrderRequests_Status" CHECK ("Status" IN ('open', 'quoted', 'accepted', 'expired', 'cancelled')),
        CONSTRAINT "FK_OrderRequests_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_OrderRequests_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_OrderRequests_UserProfiles_CustomerId" FOREIGN KEY ("CustomerId") REFERENCES identity."UserProfiles" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE TABLE sales."OrderRequestItems" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderRequestId" uuid NOT NULL,
        "SortOrder" integer NOT NULL,
        "Name" character varying(200) NOT NULL,
        "CategoryId" uuid,
        "Unit" character varying(40) NOT NULL,
        "Quantity" numeric(12,3) NOT NULL,
        "ExpectedUnitPrice" numeric(18,2) NOT NULL,
        CONSTRAINT "PK_OrderRequestItems" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_OrderRequestItems_Unit" CHECK ("Unit" IN ('item', 'kg', 'gram', 'liter', 'dozen')),
        CONSTRAINT "CK_OrderRequestItems_Values" CHECK ("Quantity" > 0 AND "ExpectedUnitPrice" >= 0),
        CONSTRAINT "FK_OrderRequestItems_OrderRequests_OrderRequestId" FOREIGN KEY ("OrderRequestId") REFERENCES sales."OrderRequests" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_OrderRequestItems_ProductCategories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES catalog."ProductCategories" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE TABLE sales."OrderRequestQuotes" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "OrderRequestId" uuid NOT NULL,
        "ShopId" uuid NOT NULL,
        "Status" character varying(40) NOT NULL,
        "Subtotal" numeric(18,2) NOT NULL,
        "DeliveryCharge" numeric(18,2) NOT NULL,
        "DistanceKm" double precision NOT NULL,
        "Total" numeric(18,2) NOT NULL,
        "Note" character varying(500),
        "AnsweredAt" timestamp with time zone NOT NULL,
        "ValidUntil" timestamp with time zone NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        CONSTRAINT "PK_OrderRequestQuotes" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_OrderRequestQuotes_Amounts" CHECK ("Subtotal" >= 0 AND "DeliveryCharge" >= 0 AND "Total" >= 0),
        CONSTRAINT "CK_OrderRequestQuotes_Status" CHECK ("Status" IN ('sent', 'accepted', 'lost', 'expired', 'declined')),
        CONSTRAINT "FK_OrderRequestQuotes_OrderRequests_OrderRequestId" FOREIGN KEY ("OrderRequestId") REFERENCES sales."OrderRequests" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_OrderRequestQuotes_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE TABLE sales."OrderRequestQuoteItems" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "QuoteId" uuid NOT NULL,
        "OrderRequestItemId" uuid NOT NULL,
        "ProductId" uuid,
        "Quantity" numeric(12,3) NOT NULL,
        "UnitPrice" numeric(18,2) NOT NULL,
        "LineTotal" numeric(18,2) NOT NULL,
        CONSTRAINT "PK_OrderRequestQuoteItems" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_OrderRequestQuoteItems_Values" CHECK ("Quantity" > 0 AND "UnitPrice" > 0),
        CONSTRAINT "FK_OrderRequestQuoteItems_OrderRequestItems_OrderRequestItemId" FOREIGN KEY ("OrderRequestItemId") REFERENCES sales."OrderRequestItems" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_OrderRequestQuoteItems_OrderRequestQuotes_QuoteId" FOREIGN KEY ("QuoteId") REFERENCES sales."OrderRequestQuotes" ("Id") ON DELETE CASCADE,
        CONSTRAINT "FK_OrderRequestQuoteItems_Products_ProductId" FOREIGN KEY ("ProductId") REFERENCES catalog."Products" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('OrderRequest.MaxLines', 'Products in one request order', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '20', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('OrderRequest.MaxOpenPerCustomer', 'Request orders a customer can have open at the same time', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '3', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('OrderRequest.OpenHours', 'Hours in which shops can answer a customer''s request order', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '24', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('OrderRequest.QuoteValidHours', 'Hours a shop''s offer for a request order can be accepted', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '6', 'integer');
    INSERT INTO config."PlatformSettings" ("Key", "Description", "LastModifiedBy", "LastModifiedDateTime", "Value", "ValueType")
    VALUES ('OrderRequest.RadiusKm', 'Shops this many km from the address are asked for a request order', 'SYSTEM', TIMESTAMPTZ '2026-11-22T00:00:00+00:00', '7', 'decimal');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_Shops_FeaturedOrder" ON shop."Shops" ("FeaturedOrder") WHERE "FeaturedFrom" IS NOT NULL AND "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderItems_CategoryId" ON sales."OrderItems" ("CategoryId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    ALTER TABLE content."Notifications" ADD CONSTRAINT "CK_Notifications_Type" CHECK ("Type" IN ('general', 'order_placed', 'order_new_for_shop', 'order_rider_assigned', 'order_released', 'order_on_delivery', 'order_delivered', 'order_cancelled', 'order_delivery_failed', 'order_no_rider_found', 'payment_succeeded', 'payment_refunded', 'rider_search_stopped', 'order_accepted_by_shop', 'order_not_accepted', 'cancel_requested', 'cancel_request_declined', 'cancel_request_expired', 'order_rider_changed', 'complaint_created', 'complaint_answered', 'complaint_resolved', 'complaint_rejected', 'return_approved', 'shop_fined', 'shop_suspended', 'hand_over_due', 'rider_nearby', 'shop_approved', 'shop_suspended_by_admin', 'shop_reactivated', 'offer_created', 'offer_withdrawn', 'product_expiring', 'product_blocked', 'product_unblocked', 'product_edited_by_admin', 'low_stock', 'sale_started', 'sale_ended', 'sale_campaign_open', 'withdrawal_requested', 'withdrawal_approved', 'withdrawal_paid', 'withdrawal_rejected', 'cash_deposit_submitted', 'cash_deposit_confirmed', 'cash_deposit_rejected', 'wallet_credited', 'verification_approved', 'verification_rejected', 'account_suspended', 'account_suspended_with_reason', 'account_reactivated', 'commission_changed', 'rider_share_changed', 'agreement_to_sign', 'agreement_signed', 'agreement_paused', 'support_answered', 'support_waiting', 'support_assigned', 'order_request_new', 'order_request_quoted', 'order_request_accepted', 'order_request_quote_lost', 'order_request_expired', 'order_request_cancelled'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequestItems_CategoryId" ON sales."OrderRequestItems" ("CategoryId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequestItems_OrderRequestId" ON sales."OrderRequestItems" ("OrderRequestId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequestQuoteItems_OrderRequestItemId" ON sales."OrderRequestQuoteItems" ("OrderRequestItemId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequestQuoteItems_ProductId" ON sales."OrderRequestQuoteItems" ("ProductId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE UNIQUE INDEX "IX_OrderRequestQuoteItems_QuoteId_OrderRequestItemId" ON sales."OrderRequestQuoteItems" ("QuoteId", "OrderRequestItemId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE UNIQUE INDEX "IX_OrderRequestQuotes_OrderRequestId_ShopId" ON sales."OrderRequestQuotes" ("OrderRequestId", "ShopId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequestQuotes_Sent" ON sales."OrderRequestQuotes" ("ValidUntil") WHERE "Status" = 'sent';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequestQuotes_ShopId_AnsweredAt" ON sales."OrderRequestQuotes" ("ShopId", "AnsweredAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE UNIQUE INDEX "IX_OrderRequests_CustomerId_ClientRequestId" ON sales."OrderRequests" ("CustomerId", "ClientRequestId") WHERE "ClientRequestId" IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequests_CustomerId_CreatedDateTime" ON sales."OrderRequests" ("CustomerId", "CreatedDateTime");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequests_Live" ON sales."OrderRequests" ("ExpiresAt") WHERE "Status" IN ('open', 'quoted') AND "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequests_Location_Live" ON sales."OrderRequests" USING gist ("DeliveryLocation") WHERE "Status" IN ('open', 'quoted') AND "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequests_OrderId" ON sales."OrderRequests" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE UNIQUE INDEX "IX_OrderRequests_RequestNo" ON sales."OrderRequests" ("RequestNo");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    CREATE INDEX "IX_OrderRequests_ShopId" ON sales."OrderRequests" ("ShopId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    ALTER TABLE sales."OrderItems" ADD CONSTRAINT "FK_OrderItems_ProductCategories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES catalog."ProductCategories" ("Id") ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223213812_OrderRequestsAndFeaturedShops') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223213812_OrderRequestsAndFeaturedShops', '10.0.13');
    END IF;
END $EF$;
COMMIT;

