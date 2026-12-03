-- Performance data set for a SEPARATE database (OrganicOption_Perf) — never run against dev/shared databases.
--   createdb OrganicOption_Perf; dotnet ef database update (ConnectionStrings__CoreDatabase=...Perf)
--   psql -d OrganicOption_Perf -f seed_perf.sql
-- Volumes: 21,000 users (20k customers, 1k farmers), 1,000 shops, 50,000 products, 500 riders (150 on shift),
-- 100,000 orders over 180 days (one shop order each, 1–3 items → ~200k order items), deliveries for delivered orders.
-- Locations: Dhaka metro (±0.25°) for 80 %, rest of Bangladesh for 20 %.
\set ON_ERROR_STOP on
SET client_min_messages = warning;
SELECT setseed(0.42);

BEGIN;

CREATE TEMP TABLE _cat AS SELECT "Id", row_number() OVER (ORDER BY "SortOrder", "Id") AS n FROM catalog."ProductCategories";

CREATE OR REPLACE FUNCTION pg_temp.bd_point(seed float8) RETURNS geography LANGUAGE sql AS $$
  SELECT CASE WHEN random() < 0.8
    THEN ST_SetSRID(ST_MakePoint(90.41 + (random() - 0.5) * 0.5, 23.81 + (random() - 0.5) * 0.5), 4326)::geography
    ELSE ST_SetSRID(ST_MakePoint(88.2 + random() * 4.2, 21.0 + random() * 5.4), 4326)::geography END $$;

-- users ---------------------------------------------------------------------------------------------------------
INSERT INTO identity."UserProfiles" ("Id","UserName","Email","FirstName","LastName","PhoneNumber","Locale","Roles","Status",
  "EmailVerifiedAt","Location","CreatedBy","CreatedDateTime","IsDeleted")
SELECT gen_random_uuid(), 'perf.user' || g, 'perf.user' || g || '@perf.local', 'User', g::text, '017' || lpad(g::text, 8, '0'),
       CASE WHEN g % 3 = 0 THEN 'bn' ELSE 'en' END,
       CASE WHEN g <= 1000 THEN 3 WHEN g <= 1500 THEN 5 ELSE 1 END, 'active',
       now(), pg_temp.bd_point(g), 'perf', now() - (random() * interval '365 days'), false
FROM generate_series(1, 21000) g;

CREATE TEMP TABLE _farmer AS SELECT "Id", row_number() OVER (ORDER BY "UserName") AS n FROM identity."UserProfiles" WHERE "Roles" = 3 AND "CreatedBy" = 'perf';
CREATE TEMP TABLE _rideruser AS SELECT "Id", row_number() OVER (ORDER BY "UserName") AS n FROM identity."UserProfiles" WHERE "Roles" = 5 AND "CreatedBy" = 'perf';
CREATE TEMP TABLE _customer AS SELECT "Id", "Location", row_number() OVER (ORDER BY "UserName") AS n FROM identity."UserProfiles" WHERE "CreatedBy" = 'perf';
ANALYZE _customer;

-- shops ---------------------------------------------------------------------------------------------------------
INSERT INTO shop."Shops" ("Id","OwnerUserId","Name","Slug","ContactPhone","IsOpen","Status","Location","AverageRating","ReviewCount",
  "TotalSoldQuantity","District","Division","CreatedBy","CreatedDateTime","IsDeleted")
SELECT gen_random_uuid(), f."Id", 'Perf Farm ' || f.n, 'perf-farm-' || f.n, '018' || lpad(f.n::text, 8, '0'),
       random() < 0.8, CASE WHEN f.n % 10 = 0 THEN 'pending_approval' ELSE 'active' END,
       pg_temp.bd_point(f.n), round((3 + random() * 2)::numeric, 2), (random() * 200)::int, 0, 'Dhaka', 'Dhaka', 'perf',
       now() - (random() * interval '300 days'), false
FROM _farmer f;
CREATE TEMP TABLE _shop AS SELECT "Id", row_number() OVER (ORDER BY "Slug") AS n FROM shop."Shops" WHERE "CreatedBy" = 'perf';

-- products (50 per shop) ----------------------------------------------------------------------------------------
INSERT INTO catalog."Products" ("Id","ShopId","CategoryId","Name","Description","Unit","UnitPrice","DiscountPercent","StockQuantity",
  "SoldQuantity","MinOrderQuantity","IsAvailable","RequiresPreservation","HarvestedAt","ExpiresAt","Campaigns","Status","CreatedBy",
  "CreatedDateTime","IsDeleted")
SELECT gen_random_uuid(), s."Id", c."Id",
       (ARRAY['Tomato','Potato','Rice','Mango','Banana','Egg','Milk','Spinach','Onion','Garlic','Lentil','Honey','Pumpkin','Cucumber','Guava'])[1 + (p % 15)] || ' ' || s.n || '-' || p,
       'Fresh organic produce', (ARRAY['kg','item','dozen','liter','gram'])[1 + (p % 5)],
       round((20 + random() * 480)::numeric, 2), CASE WHEN random() < 0.2 THEN (5 + (random() * 25)::int) ELSE 0 END,
       CASE WHEN random() < 0.1 THEN 0 ELSE round((random() * 200)::numeric, 3) END, round((random() * 500)::numeric, 3), 1,
       random() < 0.95, random() < 0.15, now() - interval '1 day', now() + ((random() * 12) - 2) * interval '1 day',
       CASE WHEN random() < 0.05 THEN 1 ELSE 0 END,
       CASE WHEN random() < 0.85 THEN 'active' WHEN random() < 0.5 THEN 'hidden' ELSE 'expired' END, 'perf',
       now() - (random() * interval '30 days'), false
FROM _shop s CROSS JOIN generate_series(1, 50) p
JOIN _cat c ON c.n = 1 + ((s.n + p) % (SELECT count(*) FROM _cat));

-- riders --------------------------------------------------------------------------------------------------------
INSERT INTO delivery."RiderProfiles" ("Id","UserId","PhoneNumber","VerificationStatus","IsOnShift","VehicleType","BagType",
  "CurrentLocation","LastLocationAt","AverageRating","CompletedDeliveries","CreatedBy","CreatedDateTime","IsDeleted")
SELECT gen_random_uuid(), r."Id", '019' || lpad(r.n::text, 8, '0'), 'approved', r.n <= 150,
       (ARRAY['motorcycle','bicycle','van'])[1 + (r.n % 3)], (ARRAY['medium','large','container'])[1 + (r.n % 3)],
       pg_temp.bd_point(r.n), now() - (random() * interval '5 minutes'), round((3.5 + random() * 1.5)::numeric, 2), 0, 'perf', now(), false
FROM _rideruser r;
CREATE TEMP TABLE _rider AS SELECT "Id", row_number() OVER (ORDER BY "PhoneNumber") AS n FROM delivery."RiderProfiles" WHERE "CreatedBy" = 'perf';

-- orders --------------------------------------------------------------------------------------------------------
CREATE TEMP TABLE _order AS
SELECT gen_random_uuid() AS id, g AS n,
       1 + (random() * 19999)::int AS customer_n, 1 + (random() * 999)::int AS shop_n,
       now() - (random() * interval '180 days') AS placed_at,
       CASE WHEN random() < 0.85 THEN 'delivered' WHEN random() < 0.6 THEN 'cancelled' WHEN random() < 0.5 THEN 'placed' ELSE 'on_delivery' END AS status,
       CASE WHEN random() < 0.7 THEN 'cash_on_delivery' WHEN random() < 0.5 THEN 'card' ELSE 'mobile_banking' END AS method,
       1 + (random() * 2)::int AS items
FROM generate_series(1, 100000) g;
ANALYZE _order;

-- products numbered 1..50 inside each shop, so items can be picked with a hash join (no per-row lookups)
CREATE TEMP TABLE _prod AS
SELECT s.n AS shop_n, row_number() OVER (PARTITION BY pr."ShopId" ORDER BY pr."Id") AS k, pr.*
FROM catalog."Products" pr JOIN _shop s ON s."Id" = pr."ShopId";
CREATE INDEX ON _prod (shop_n, k);
ANALYZE _prod;

CREATE TEMP TABLE _item AS
SELECT gen_random_uuid() AS id, o.id AS order_id, p."Id" AS product_id, p."Name", p."Unit", p."UnitPrice", p."DiscountPercent",
       (1 + (random() * 4)::int)::numeric AS qty, p."RequiresPreservation"
FROM _order o
CROSS JOIN LATERAL generate_series(1, o.items) i
JOIN _prod p ON p.shop_n = o.shop_n AND p.k = 1 + ((o.n + i * 7) % 50);

CREATE TEMP TABLE _total AS
SELECT order_id, sum(round("UnitPrice" * qty, 2)) AS subtotal, sum(round("UnitPrice" * qty * "DiscountPercent" / 100, 2)) AS discount
FROM _item GROUP BY order_id;

INSERT INTO sales."Orders" ("Id","OrderNo","CustomerId","Status","PaymentMethod","PaymentStatus","RecipientName","RecipientPhone",
  "DeliveryLocation","Subtotal","DiscountTotal","DeliveryCharge","Total","DeliveryOtp","PlacedAt","CancelledAt","DeliveredAt",
  "DispatchAttempts","District","Division","CreatedBy","CreatedDateTime","IsDeleted")
SELECT o.id, 'PF' || lpad(o.n::text, 8, '0'), c."Id", o.status, o.method,
       CASE WHEN o.status = 'delivered' OR o.method <> 'cash_on_delivery' AND o.status <> 'cancelled' THEN 'paid' ELSE 'unpaid' END,
       'Customer ' || o.customer_n, '017' || lpad(o.customer_n::text, 8, '0'), c."Location",
       t.subtotal, t.discount, 50, t.subtotal - t.discount + 50, lpad((o.n % 10000)::text, 4, '0'), o.placed_at,
       CASE WHEN o.status = 'cancelled' THEN o.placed_at + interval '10 minutes' END,
       CASE WHEN o.status = 'delivered' THEN o.placed_at + interval '90 minutes' END,
       1, 'Dhaka', 'Dhaka', 'perf', o.placed_at, false
FROM _order o JOIN _customer c ON c.n = o.customer_n JOIN _total t ON t.order_id = o.id;

INSERT INTO sales."ShopOrders" ("Id","OrderId","ShopId","Status","Subtotal","DiscountTotal","DeliveryCharge","DistanceKm",
  "CommissionAmount","FarmerEarning","ReleasedAt","CreatedBy","CreatedDateTime")
SELECT gen_random_uuid(), o.id, s."Id",
       CASE o.status WHEN 'delivered' THEN 'delivered' WHEN 'cancelled' THEN 'cancelled' WHEN 'placed' THEN 'pending' ELSE 'released' END,
       t.subtotal, t.discount, 50, round((1 + random() * 15)::numeric, 2),
       round((t.subtotal - t.discount) * 0.10, 2), round((t.subtotal - t.discount) * 0.90, 2),
       CASE WHEN o.status IN ('delivered','on_delivery') THEN o.placed_at + interval '30 minutes' END, 'perf', o.placed_at
FROM _order o JOIN _shop s ON s.n = o.shop_n JOIN _total t ON t.order_id = o.id;

INSERT INTO sales."OrderItems" ("Id","OrderId","ShopOrderId","ProductId","ProductName","Unit","UnitPrice","DiscountPercent","Quantity",
  "LineTotal","RequiresPreservation")
SELECT i.id, i.order_id, so."Id", i.product_id, i."Name", i."Unit", i."UnitPrice", i."DiscountPercent", i.qty,
       round(i."UnitPrice" * i.qty * (100 - i."DiscountPercent") / 100, 2), i."RequiresPreservation"
FROM _item i JOIN sales."ShopOrders" so ON so."OrderId" = i.order_id;

INSERT INTO delivery."Deliveries" ("Id","OrderId","RiderId","Status","AssignedAt","PickedUpAt","DeliveredAt","DistanceKm","DeliveryFee",
  "RiderEarning","CashToCollect","CashCollected","CreatedBy","CreatedDateTime")
SELECT gen_random_uuid(), o.id, r."Id", CASE o.status WHEN 'delivered' THEN 'delivered' ELSE 'picked_up' END,
       o.placed_at + interval '5 minutes', o.placed_at + interval '35 minutes',
       CASE WHEN o.status = 'delivered' THEN o.placed_at + interval '90 minutes' END,
       round((1 + random() * 15)::numeric, 2), 50, 40,
       CASE WHEN o.method = 'cash_on_delivery' THEN t.subtotal - t.discount + 50 ELSE 0 END,
       CASE WHEN o.method = 'cash_on_delivery' AND o.status = 'delivered' THEN t.subtotal - t.discount + 50 ELSE 0 END, 'perf', o.placed_at
FROM _order o JOIN _rider r ON r.n = 1 + (o.n % 500) JOIN _total t ON t.order_id = o.id
WHERE o.status IN ('delivered', 'on_delivery');

COMMIT;

VACUUM ANALYZE;
SELECT 'users' AS t, count(*) FROM identity."UserProfiles" UNION ALL SELECT 'shops', count(*) FROM shop."Shops"
UNION ALL SELECT 'products', count(*) FROM catalog."Products" UNION ALL SELECT 'riders', count(*) FROM delivery."RiderProfiles"
UNION ALL SELECT 'orders', count(*) FROM sales."Orders" UNION ALL SELECT 'order_items', count(*) FROM sales."OrderItems"
UNION ALL SELECT 'deliveries', count(*) FROM delivery."Deliveries";
