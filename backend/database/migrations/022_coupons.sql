START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    ALTER TABLE finance."WalletTransactions" DROP CONSTRAINT "CK_WalletTransactions_Type";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    ALTER TABLE sales."Orders" DROP CONSTRAINT "CK_Orders_Amounts";
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    ALTER TABLE sales."ShopOrders" ADD "CouponDiscount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    ALTER TABLE sales."Orders" ADD "CouponCode" character varying(30);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    ALTER TABLE sales."Orders" ADD "CouponDiscount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    ALTER TABLE sales."OrderItems" ADD "CouponDiscount" numeric(18,2) NOT NULL DEFAULT 0.0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    CREATE TABLE sales."Coupons" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "Code" character varying(30) NOT NULL,
        "Title" character varying(120) NOT NULL,
        "TitleBn" character varying(120),
        "Kind" character varying(40) NOT NULL,
        "Value" numeric(18,2) NOT NULL,
        "MaxDiscount" numeric(18,2),
        "MinOrderAmount" numeric(18,2) NOT NULL,
        "ShopId" uuid,
        "ProductIds" uuid[] NOT NULL,
        "PaidBy" character varying(40) NOT NULL,
        "FirstOrderOnly" boolean NOT NULL,
        "IsPublic" boolean NOT NULL,
        "StartsAt" timestamp with time zone NOT NULL,
        "EndsAt" timestamp with time zone NOT NULL,
        "TotalLimit" integer,
        "PerCustomerLimit" integer,
        "IsActive" boolean NOT NULL,
        "CreatedBy" character varying(100),
        "CreatedDateTime" timestamp with time zone NOT NULL,
        "LastModifiedBy" character varying(100),
        "LastModifiedDateTime" timestamp with time zone,
        "IsDeleted" boolean NOT NULL,
        "DeletedDateTime" timestamp with time zone,
        CONSTRAINT "PK_Coupons" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_Coupons_Kind" CHECK ("Kind" IN ('percent', 'amount', 'free_delivery')),
        CONSTRAINT "CK_Coupons_PaidBy" CHECK ("PaidBy" IN ('shop', 'platform')),
        CONSTRAINT "CK_Coupons_Payer" CHECK ("PaidBy" <> 'shop' OR ("ShopId" IS NOT NULL AND "Kind" <> 'free_delivery')),
        CONSTRAINT "CK_Coupons_Period" CHECK ("EndsAt" > "StartsAt"),
        CONSTRAINT "CK_Coupons_Value" CHECK ("Value" >= 0 AND ("Kind" <> 'percent' OR "Value" BETWEEN 1 AND 100)),
        CONSTRAINT "FK_Coupons_Shops_ShopId" FOREIGN KEY ("ShopId") REFERENCES shop."Shops" ("Id") ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    CREATE TABLE sales."CouponRedemptions" (
        "Id" uuid NOT NULL DEFAULT (gen_random_uuid()),
        "CouponId" uuid NOT NULL,
        "OrderId" uuid NOT NULL,
        "CustomerId" uuid NOT NULL,
        "Amount" numeric(18,2) NOT NULL,
        "PaidBy" character varying(40) NOT NULL,
        "UsedAt" timestamp with time zone NOT NULL,
        "ReleasedAt" timestamp with time zone,
        CONSTRAINT "PK_CouponRedemptions" PRIMARY KEY ("Id"),
        CONSTRAINT "CK_CouponRedemptions_Amount" CHECK ("Amount" >= 0),
        CONSTRAINT "CK_CouponRedemptions_PaidBy" CHECK ("PaidBy" IN ('shop', 'platform')),
        CONSTRAINT "FK_CouponRedemptions_Coupons_CouponId" FOREIGN KEY ("CouponId") REFERENCES sales."Coupons" ("Id") ON DELETE RESTRICT,
        CONSTRAINT "FK_CouponRedemptions_Orders_OrderId" FOREIGN KEY ("OrderId") REFERENCES sales."Orders" ("Id") ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    ALTER TABLE finance."WalletTransactions" ADD CONSTRAINT "CK_WalletTransactions_Type" CHECK ("Type" IN ('order_revenue', 'delivery_earning', 'commission', 'withdrawal', 'withdrawal_reversal', 'cash_collected', 'cash_deposited', 'refund', 'adjustment', 'fine', 'return_charge', 'coupon_cost'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    ALTER TABLE sales."Orders" ADD CONSTRAINT "CK_Orders_Amounts" CHECK ("Subtotal" >= 0 AND "DiscountTotal" >= 0 AND "DeliveryCharge" >= 0 AND "CouponDiscount" >= 0 AND "Total" >= 0);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    CREATE INDEX "IX_CouponRedemptions_CouponId_CustomerId" ON sales."CouponRedemptions" ("CouponId", "CustomerId") WHERE "ReleasedAt" IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    CREATE UNIQUE INDEX "IX_CouponRedemptions_OrderId" ON sales."CouponRedemptions" ("OrderId");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    CREATE UNIQUE INDEX "IX_Coupons_Code" ON sales."Coupons" ("Code") WHERE "IsDeleted" = false;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    CREATE INDEX "IX_Coupons_ShopId_EndsAt" ON sales."Coupons" ("ShopId", "EndsAt");
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM config."__EFMigrationsHistory" WHERE "MigrationId" = '20261223173812_Coupons') THEN
    INSERT INTO config."__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261223173812_Coupons', '10.0.13');
    END IF;
END $EF$;
COMMIT;

