# 03 — Database design (PostgreSQL)

## 1. Conventions (same style as the reference `CoreDbContext`)

| Rule | Value |
|---|---|
| Engine | PostgreSQL 16/17, Npgsql EF Core 10 provider |
| Database | `OrganicOption_Dev` / `OrganicOption_Stg` / `OrganicOption_Prod` |
| Schemas | one per bounded context: `identity`, `catalog`, `shop`, `sales`, `delivery`, `finance`, `content`, `config` (the reference uses schema `ind`) |
| Table names | PascalCase plural, quoted (`"shop"."Shops"`), configured in `IEntityTypeConfiguration<T>` (`entity.ToTable("Shops", "shop")`) |
| Column names | PascalCase = property names |
| Primary key | `uuid Id DEFAULT gen_random_uuid()`; `identity.UserProfiles.Id` = Keycloak user id |
| Audit columns | `CreatedBy text`, `CreatedDateTime timestamptz`, `LastModifiedBy text`, `LastModifiedDateTime timestamptz` (`IAuditableEntity`, filled in `SaveChangesAsync`) |
| Soft delete | `IsDeleted boolean DEFAULT false`, `DeletedDateTime timestamptz`, global filter `HasQueryFilter(e => !e.IsDeleted)` |
| Time | `timestamptz` only (`DateTimeOffset` UTC) |
| Money | `numeric(18,2)`, **BDT only** (৳) — no currency columns, no multi-currency |
| Quantity | `numeric(12,3)` (kg / liter fractions) |
| Enums | **CodePack style**: `varchar(40)` holding the snake_case member name (`pending_payment`) + a generated `CHECK ("Col" IN (...))`; the same value is used in JSON. `[Flags]` enums (roles, campaigns, blog audience) stay integer bitmasks. Renaming a member needs a data migration |
| Concurrency | PostgreSQL `xmin` system column as row version on `Products`, `Wallets`, `Orders`, `DeliveryOffers` |
| Flexible payload | `jsonb` (`Payments.RawResponse`, `Notifications.Data`) |
| Location | PostGIS `geography(point, 4326)` (`Location`, `DeliveryLocation`, `CurrentLocation`) with GIST indexes; distances in metres via `ST_Distance`, radius filters via `ST_DWithin`. Lat/lon in queries through `public.geo_lat/geo_lon(geography)` (EF `GeoSql`), because PostGIS has no `ST_X/ST_Y` for geography |
| Text search | `pg_trgm` GIN indexes on product and shop names (serve `ILIKE '%term%'`) |
| Append-only logs | BRIN indexes on time columns (`Notifications`, `UserLoginLogs`); retention job deletes old rows |
| Unique + soft delete | unique indexes are partial `WHERE "IsDeleted" = false` so a deleted slug/e-mail can be reused |
| Integrity | FK on every user reference, `CHECK` on amounts/quantities/ratings, one open withdrawal per wallet and one pending offer per order enforced by partial unique indexes |
| Migrations | EF Core code-first in `OrganicOption.Infrastructure.Persistence/Migrations`; idempotent SQL exported to `backend/database/migrations/NNN_<name>.sql` |
| Indexes | only for real query patterns; composite in WHERE+ORDER BY order; partial `WHERE "IsDeleted" = false` where useful; every index has a matching `HasIndex` |

## 2. Schemas and tables

Enum lists below show the members in order; the stored value is the snake_case name (e.g. `PendingApproval` → `pending_approval`).

### identity

| Table | Key columns |
|---|---|
| **UserProfiles** | Id (= Keycloak sub), UserName, Email (unique), FirstName, LastName, PhoneNumber, AvatarUrl, DateOfBirth, Locale (`en`/`bn`, mirrored to the Keycloak `locale` attribute), Roles (flags: Customer=1, Farmer=2, Rider=4, Admin=8, SuperAdmin=16), Status (active/suspended/deactivated), LastLoginAt, EmailVerifiedAt, Location (geography), audit, soft delete |
| **UserDevices** | Id (client-generated per installation), UserId, AppType, Platform (android/ios/web), DeviceName, OsVersion, AppVersion, PushProvider (fcm/webpush/none), PushToken, Locale, LastSeenAt, RevokedAt (CodePack device model) |
| **UserAddresses** | Id, UserId → UserProfiles, Label (Home/Work/Other), RecipientName, PhoneNumber, Division, District, Upazila, Area, AddressLine, PostCode, Location (geography), IsDefault, audit, soft delete |
| **UserActionTokens** | Id, UserId, Purpose (verify_email/reset_password), AppType, TokenHash (SHA-256, unique), ExpiresAt, UsedAt, CreatedDateTime — one-time links e-mailed by the API |
| **UserLoginLogs** | Id, UserId, AppType, IpAddress, UserAgent, LoggedInAt |

### shop

| Table | Key columns |
|---|---|
| **FarmerProfiles** | Id, UserId (unique) → UserProfiles, NationalId, FarmName, FarmingExperienceYears, VerificationStatus (Pending=1, Approved=2, Rejected=3, Suspended=4), ReviewedBy, ReviewedAt, RejectionReason, audit |
| **Shops** | Id, OwnerUserId → UserProfiles, Name, Slug (unique), Description, CoverImageUrl, LogoUrl, ContactPhone, IsOpen, Status (PendingApproval=1, Active=2, Suspended=3, Closed=4), address (Division, District, Upazila, Area, AddressLine, PostCode), Location (geography, GIST), AverageRating, ReviewCount, TotalSoldQuantity, LastSoldAt, audit, soft delete |
| **ShopReviews** | Id, ShopId, CustomerId, OrderId, Rating (1–5), Comment, IsHidden, audit; unique (ShopId, OrderId, CustomerId) |
| **FavoriteShops** | Id, UserId, ShopId, CreatedDateTime; unique (UserId, ShopId) |

### catalog

| Table | Key columns |
|---|---|
| **ProductCategories** | Id, Name, NameBn, Slug (unique), IconUrl, DeliveryClass (Standard=1, Fruits=2, Liquid=3, Livestock=4), SortOrder, IsActive, audit, soft delete |
| **ProductTags** | Id, Name, Slug (unique), IsActive (legacy "SpecialTag") |
| **Products** | Id, ShopId, CategoryId, TagId?, Name, Description, Unit (Item=1, Kg=2, Gram=3, Liter=4, Dozen=5), UnitPrice, DiscountPercent (0–90), StockQuantity, SoldQuantity, MinOrderQuantity, IsAvailable, RequiresPreservation, HarvestedAt, ExpiresAt, Campaigns (flags: Ramadan=1, Eid=2, NewCustomer=4), PrimaryImageUrl, Status (Active=1, Hidden=2, Expired=3, Blocked=4), LastSoldAt, xmin, audit, soft delete |
| **ProductImages** | Id, ProductId, Url, SortOrder |
| **StockMovements** | Id, ProductId, ShopId, Type (Restock=1, Sale=2, SaleCancelled=3, Adjustment=4, Expired=5, Returned=6), Quantity (signed), UnitPrice, ShopOrderId?, Note, OccurredAt, CreatedBy |

### sales

| Table | Key columns |
|---|---|
| **CartItems** | Id, CustomerId, ProductId, Quantity, HeldSince?, HeldUntil? (goods kept for the customer until then, BR-82), PriceWhenAdded?, audit; unique (CustomerId, ProductId); index on ProductId + HeldUntil for running holds |
| **Orders** | Id, OrderNo (unique, from sequence `sales.OrderNoSeq`, format `OO-yyMMdd-NNNNNN`), CustomerId, Status, PaymentMethod (CashOnDelivery=1, Card=2, MobileBanking=3), PaymentStatus (Unpaid=1, Paid=2, Refunded=3, Failed=4, RefundPending=5), ClientRequestId? (unique per customer: the same checkout sent twice is one order), RecipientName, RecipientPhone, RecipientEmail, delivery address snapshot (Division, District, Upazila, Area, AddressLine, PostCode), DeliveryLocation (geography), Subtotal, DiscountTotal, DeliveryCharge, Total, CustomerNote, DeliveryOtp, PlacedAt, CancelledAt, CancelReason, DeliveredAt, DispatchAttempts, LastDispatchAt, xmin, audit, soft delete |
| **ShopOrders** | Id, OrderId, ShopId, Status (Pending=1, Preparing=2, ReadyForPickup=3, Released=4, Delivered=5, Cancelled=6), Subtotal, DiscountTotal, DeliveryCharge, DistanceKm, CommissionAmount, FarmerEarning, AcceptedAt (BR-37), ReleasedAt, audit |
| **OrderItems** | Id, OrderId, ShopOrderId, ProductId, ProductName, Unit, UnitPrice, DiscountPercent, Quantity, LineTotal, RequiresPreservation |
| **OrderCancelRequests** | Id, OrderId, Reason, Status (pending / approved / declined), RequestedAt, AnsweredBy, AnsweredAt, AnswerNote; one pending request per order (partial unique index `UX_OrderCancelRequests_OrderId_Pending`) — BR-02a, migration 010 |
| **OrderComplaints** | Id, OrderId, ShopOrderId, ShopId, CustomerId, Kind (complaint / return), Reason, Note, Status (open / shop_answered / awaiting_return / resolved / rejected), ClaimAmount, ShopAnswer, ShopNote, ShopAnsweredAt, Fault, RefundAmount, ShopAction, FineAmount, ReturnCharge, DecisionNote, DecidedBy, DecidedAt, ResolvedAt, audit; one open complaint per shop order — BR-44, migration 012 (+ `OrderComplaintItems` OrderItemId/Quantity, `OrderComplaintPhotos` Url/SortOrder; `ProductCategories.IsReturnable`) |
| **OrderStatusHistories** | Id, OrderId, FromStatus, ToStatus, ChangedBy, Note, ChangedAt |
| **Payments** | Id, OrderId, Method, Provider (Cash=1, Stripe=2, SslCommerz=3), Amount, Status (Pending=1, Succeeded=2, Failed=3, Cancelled=4, Refunded=5), ProviderSessionId, ProviderPaymentId, CheckoutUrl, PaidAt, FailureReason, RawResponse jsonb, audit |

`OrderStatus`: PendingPayment=1, Placed=2, RiderAssigned=3, OnDelivery=4, Delivered=5, Cancelled=6, DeliveryFailed=7.

### delivery

| Table | Key columns |
|---|---|
| **RiderProfiles** | Id, UserId (unique), NationalId, DrivingLicenseNo, DateOfBirth, PhoneNumber, address (Division, District, Upazila, Area, AddressLine), VerificationStatus, ReviewedBy, ReviewedAt, RejectionReason, IsOnShift, VehicleType (Bicycle=1, Motorcycle=2, Van=3, Truck=4, Car=5, Boat=6, Other=99), BagType (Medium=1, Large=2, Container=3), CurrentLocation (geography, partial GIST on shift), LastLocationAt, AverageRating, CompletedDeliveries, audit, soft delete |
| **RiderShifts** | Id, RiderId, StartedAt, EndedAt, VehicleType, BagType, StartLocation |
| **DeliveryOffers** | Id, OrderId, RiderId, Status (Pending=1, Accepted=2, Declined=3, Expired=4, Cancelled=5), OfferedAt, ExpiresAt, RespondedAt, DistanceToShopKm, EstimatedEarning, EstimatedMinutes, xmin |
| **Deliveries** | Id, OrderId (unique), RiderId, Status (Assigned=1, PickedUp=2, Delivered=3, Failed=4, Cancelled=5), AssignedAt, PickedUpAt, DeliveredAt, DistanceKm, DeliveryFee, RiderEarning, CashToCollect, CashCollected, FailureReason, audit, CancelReason (accident / wrong_product / items_lost, BR-45, migration 011) |

### finance

| Table | Key columns |
|---|---|
| **Wallets** | Id, OwnerUserId (null for platform), OwnerType (Farmer=1, Rider=2, Platform=3), Balance (withdrawable), CashInHand (rider COD not yet deposited), xmin, audit; unique (OwnerUserId, OwnerType) |
| **WalletTransactions** | Id, WalletId, Type (OrderRevenue=1, DeliveryEarning=2, Commission=3, Withdrawal=4, WithdrawalReversal=5, CashCollected=6, CashDeposited=7, Refund=8, Adjustment=9), Amount (signed), BalanceAfter, CashInHandAfter, ReferenceType, ReferenceId, Description, OccurredAt, CreatedBy |
| **WithdrawalRequests** | Id, WalletId, RequestedBy, Amount, Method (BKash=1, Nagad=2, Rocket=3, BankTransfer=4, Cash=5), AccountNumber, AccountName, Status (Pending=1, Approved=2, Paid=3, Rejected=4, Cancelled=5), ReviewedBy, ReviewedAt, PaidAt, TransactionReference, RejectionReason, audit |
| **CashDeposits** | Id, WalletId (rider), Amount, Method, Reference, Status (Pending=1, Confirmed=2, Rejected=3), ConfirmedBy, ConfirmedAt, Note, audit |

### content

| Table | Key columns |
|---|---|
| **SupportTickets** | Id, TicketNo (unique, `HC-000001`), App (`app_type`), UserId?, Name, Email, PhoneNumber?, Locale, AccessKey (encrypted, guests), Topic (`faq_topic`), Subject, Status (`support_ticket_status`: open, answered, resolved, closed), Priority (`support_priority`), OrderId?, AssignedToId?, LastMessageAt, FirstAnsweredAt?, ResolvedAt?, UnreadForUser, UnreadForSupport, Rating?, RatingNote?, audit (BR-83) |
| **SupportMessages** | Id, TicketId, Kind (`support_message_kind`: user, support, note = only for the team), AuthorId?, AuthorName, Body, PhotoUrl?, CreatedDateTime |
| **BlogPosts** | Id, TitleEn, TitleBn, Slug (unique), SummaryEn, SummaryBn, ContentEn, ContentBn (one language is enough; the other falls back), CoverImageUrl, Category (FarmingTips=1, FarmerAid=2, RiderGuide=3, News=4, Health=5, PlantDisease=6, AgriInputs=7, DeliveryTips=8, RiderEarnings=9, Offers=10), Branch? (`agri_branch`, BR-79), Audience (flags Customer=1, Farmer=2, Rider=4), Status (Draft=1, Published=2, Archived=3), AuthorId, PublishedAt, ViewCount, audit, soft delete |
| **MarketPrices** | Id, CategoryId?, ProductName, ProductNameBn, Unit, MinPrice, MaxPrice, Market, EffectiveDate (date), Note, audit (legacy "ProductPrice") |
| **ContentPages** | Id, Slug, Audience (flags), TitleEn, TitleBn, BodyEn, BodyBn (markdown, text), IsPublished, SortOrder, audit, soft delete; unique (Slug, Audience) where not deleted (BR-75, migration 016) |
| **FaqItems** | Id, Audience (flags), Topic (`faq_topic`), QuestionEn, QuestionBn, AnswerEn, AnswerBn, IsPublished, SortOrder, audit, soft delete; index (IsPublished, Topic, SortOrder) (BR-75) |
| **AgriInputPrices** | Id, Type (`agri_input_type`), Branch? (`agri_branch`), NameEn, NameBn, UnitEn, UnitBn, MinPrice, MaxPrice (CHECK 0 ≤ min ≤ max), NoteEn, NoteBn, Source, EffectiveDate (date), IsPublished, audit, soft delete (BR-79) |
| **Feedbacks** | Id, UserId?, Name, Email, Subject, Message, Type (General=1, Complaint=2, Suggestion=3, Bug=4), Status (New=1, InReview=2, Resolved=3), OrderId?, AdminResponse, RespondedBy, RespondedAt, audit |
| **Notifications** | Id, UserId, Type, Title, Message (rendered in the recipient's locale), Args (JSON string array of the text arguments, so lists render in the reader's current language), Route (app deep link), ReferenceType, ReferenceId, Data jsonb, IsRead, ReadAt, PushedAt, CreatedDateTime |

### config

| Table | Key columns |
|---|---|
| **PlatformSettings** | Key (PK text), Value text, ValueType, Description, LastModifiedBy, LastModifiedDateTime |
| **DeliveryChargeRules** | Id, RuleType (Distance=1, Quantity=2), DeliveryClass?, Unit?, UpToValue (null = no upper bound), Charge, IsPerUnit, SortOrder, IsActive |

Seeded `PlatformSettings`:

| Key | Default | Meaning |
|---|---|---|
| `Commission.FarmerPercent` | 0 | First commission % of a new shop (BR-86; legacy had none; business decision OD-1) |
| `Commission.RiderSharePercent` | 100 | First share of the delivery charge of a new rider (BR-86; legacy: 100 %) |
| `Dispatch.OfferTimeoutSeconds` | 60 | Offer accept window (legacy: 1 minute) |
| `Dispatch.SearchRadiusKm` | 10 | Rider search radius around the pickup shop |
| `Dispatch.AverageSpeedKmh` | 30 | ETA = distance / speed + `Dispatch.HandlingMinutes` (7) |
| `Dispatch.MaxAttempts` | 20 | Offers per order before admin is alerted |
| `Dispatch.StopAfterAttempts` | 120 | Tries after which the automatic rider search stops (`Orders.DispatchStoppedAt`), admins are told once (BR-36) |
| `Rider.IdleShiftHours` | 12 | A shift without a location for this long is ended by the worker, never during a delivery |
| `Rider.CashInHandLimit` | 5000 | Above this the rider gets no new offers until cash is deposited |
| `Withdrawal.MinAmount` | 100 | Minimum withdrawal |
| `Shop.NearbyRadiusKm` | 7 | Default "nearby shops" radius (legacy: 7) |
| `Delivery.RequireOtp` | false | Rider must enter the customer's delivery OTP |
| `Shop.AcceptTimeoutMinutes` | 10 | A new order not accepted by every shop within this is cancelled (BR-37, migration 007) |
| `Dispatch.BagMediumMaxKg` | 8 | Largest load (kg) for a medium bag (BR-38) |
| `Dispatch.BagLargeMaxKg` | 20 | Largest load (kg) for a large bag; above → container (BR-38) |
| `Dispatch.LoadKgPerPiece` | 0.5 | Estimated kg per piece (BR-38) |
| `Dispatch.LoadKgPerDozen` | 0.75 | Estimated kg per dozen (BR-38) |

Seeded `DeliveryChargeRules` reproduce the legacy tiers (doc 00 §3.1).

Seeded `ProductCategories` (12, `SeedData.Categories()`): Vegetables, Fruits, Crops & Grains, Fish, Meat, Dairy,
Eggs & Poultry, Honey & Oil, Cattle, Spices, Dates & Desserts (`dates-desserts`, migration 005), Cakes (`cakes`,
migration 006).

## 3. Relationships (core)

```mermaid
erDiagram
  UserProfiles ||--o{ UserAddresses : has
  UserProfiles ||--o| FarmerProfiles : "is farmer"
  UserProfiles ||--o| RiderProfiles : "is rider"
  UserProfiles ||--o{ Shops : owns
  Shops ||--o{ Products : sells
  ProductCategories ||--o{ Products : classifies
  ProductTags ||--o{ Products : tags
  Products ||--o{ ProductImages : has
  Products ||--o{ StockMovements : tracks
  UserProfiles ||--o{ CartItems : has
  UserProfiles ||--o{ Orders : places
  Orders ||--|{ ShopOrders : "split per shop"
  ShopOrders ||--|{ OrderItems : contains
  Shops ||--o{ ShopOrders : fulfils
  Orders ||--o{ Payments : paid_by
  Orders ||--o{ OrderStatusHistories : logs
  Orders ||--o{ DeliveryOffers : offered
  RiderProfiles ||--o{ DeliveryOffers : receives
  Orders ||--o| Deliveries : delivered_by
  RiderProfiles ||--o{ Deliveries : performs
  RiderProfiles ||--o{ RiderShifts : works
  Wallets ||--o{ WalletTransactions : ledger
  Wallets ||--o{ WithdrawalRequests : withdraws
  Wallets ||--o{ CashDeposits : deposits
  Shops ||--o{ ShopReviews : reviewed
  UserProfiles ||--o{ FavoriteShops : likes
  UserProfiles ||--o{ Notifications : receives
```

## 4. Important indexes

| Table | Index | Query |
|---|---|---|
| Products | (ShopId, Status) WHERE NOT IsDeleted | farmer product list |
| Products | (CategoryId, Status, ExpiresAt) WHERE NOT IsDeleted | catalog by category, hide expired |
| Products | (ExpiresAt) WHERE Status = Active | expiry job |
| Shops | GIST (Location); (Status) WHERE NOT IsDeleted; GIN trigram (Name) | nearby shops, search |
| Shops | (OwnerUserId) | farmer's shop |
| Orders | (CustomerId, PlacedAt DESC) | my orders |
| Orders | (Status, PlacedAt) | dispatch queue, admin lists |
| Orders | (PlacedAt DESC, Id) WHERE NOT IsDeleted | admin order list newest first, dashboard date ranges |
| Orders | (DeliveredAt) WHERE Status = delivered | dashboard GMV / delivery revenue |
| Orders | GIN trigram (OrderNo), (RecipientPhone), (RecipientName) | admin order search (ILIKE '%term%') |
| Products | (CreatedDateTime DESC, Id) WHERE NOT IsDeleted | newest lists: home, default search sort, admin/farmer lists |
| ShopOrders | (ShopId, Status, CreatedDateTime DESC) | farmer order board |
| DeliveryOffers | (RiderId, Status) ; (Status, ExpiresAt) ; (OrderId) | current offer, expiry job, dispatch history |
| Deliveries | (RiderId, Status, AssignedAt DESC) | rider active/history |
| RiderProfiles | GIST (CurrentLocation) WHERE IsOnShift | rider matching (ST_DWithin) |
| WalletTransactions | (WalletId, OccurredAt DESC) | ledger |
| WithdrawalRequests | (Status, CreatedDateTime) | admin queue |
| Notifications | (UserId, IsRead, CreatedDateTime DESC) | inbox, unread count |

### Encrypted columns

`FarmerProfiles.NationalId`, `RiderProfiles.NationalId`, `RiderProfiles.DrivingLicenseNo` are marked `[Encrypted]`:
AES-256-GCM, random nonce per value, stored as `enc:v1:<base64>` in `varchar(256)`. They are never filtered, sorted,
indexed or unique (the ciphertext is randomised). Key: `Security:FieldEncryptionKey`. Rows written before encryption
are encrypted by the API at startup (`FieldProtector.EncryptExistingAsync`, idempotent). Migration `EncryptPersonalData`.
Performance data set for EXPLAIN / load tests: `backend/database/perf/seed_perf.sql` (separate database only).

## 5. Legacy → new mapping (feature reference only)

No data is migrated (owner, 2026-12-22: new development, there is no old site). The table only shows where each
legacy concept lives in the new schema; its import notes are historical.

| Legacy (SQL Server) | New (PostgreSQL) | Notes |
|---|---|---|
| AspNetUsers + ApplicationUser | identity.UserProfiles + Keycloak users | Users imported into Keycloak (bulk import JSON, temporary password + `UPDATE_PASSWORD` action); `Id` = new Keycloak id; legacy id kept in a mapping table during ETL |
| AspNetRoles/AspNetUserRoles | Keycloak realm roles + UserProfiles.Roles | Admin/SuperAdmin/Customer/Farmer/Rider |
| Addresses (shop/rider/order) | address columns on Shops/RiderProfiles/Orders, UserAddresses | Thana → Upazila, WardNo/StreetNo/House → AddressLine |
| FarmerShop | shop.Shops + shop.FarmerProfiles | CoverPhoto `byte[]` → uploaded file URL; ShopRevenue → opening `Wallets` balance via `Adjustment` transaction |
| Products, ProductImages | catalog.Products, ProductImages | Discount/DiscountPrice → DiscountPercent; QuantityType → Unit; IsRamadan/IsEid/isNewCusotmer → Campaigns flags; CreationTime/ExpirationTime → HarvestedAt/ExpiresAt |
| ProductTypes | catalog.ProductCategories | DeliveryClass derived from name (Cattle → Livestock, Fruits → Fruits, Dairy/Liquid → Liquid, else Standard) |
| SpecialTag | catalog.ProductTags | |
| InventoryItem | catalog.StockMovements (Type = Sale) | |
| Orders + OrderDetails | sales.Orders + ShopOrders + OrderItems | Split order details by product shop; OrderCondition → OrderStatus/ShopOrderStatus |
| Delivery | delivery.Deliveries | |
| RiderModel | delivery.RiderProfiles + finance.Wallets | Revenue → Balance, RiderDue → CashInHand |
| Shift | delivery.RiderShifts | |
| withdrawalHistories | finance.WithdrawalRequests | IsApproved/IsConfirmed → Status |
| ShopReview | shop.ShopReviews | OrderId unknown in legacy → nullable for imported rows |
| Favorite | shop.FavoriteShops | |
| Notifications | content.Notifications | |
| BlogPosts | content.BlogPosts | Slug generated |
| FeedBack | content.Feedbacks | |
| ProductPrices | content.MarketPrices | Price → MinPrice = MaxPrice |

### Migration 016 `HelpContentModerationAndTracking` (2026-12-22)

New tables `content.ContentPages`, `content.FaqItems`, `content.AgriInputPrices` (above). New columns:
`catalog.Products` ReviewedAt, ReviewedBy (64), BlockReason (500), FlaggedTerms (300), Color (`product_color`),
ExpiryReminderSentAt; index `IX_Products_NeedsReview` (CreatedDateTime desc, Id) where ReviewedAt is null and not
deleted. `shop.Shops` Notice (1000), ExpiryReminderHours. `delivery.Deliveries` NearbyNotifiedAt.
`identity.UserProfiles` MutedNotificationGroups (flags int, default 0). `content.BlogPosts` Branch. CHECK constraints
for the new enum values (blog category, notification type, product colour, branch). Settings `Catalog.BannedTerms`,
`Catalog.ProductColorEnabled`, `Catalog.ExpiryReminderHours`, `Delivery.NearbyNotifyMeters`.

### Migration 021 `CommissionAndAgreements` (2026-12-23)

New tables `finance.CommissionTerms` (percent of a shop or a rider from a day on, history), `finance.SignedAgreements`
(name, signature, version, percent, time, IP address, frozen text) and `content.AgreementTexts` (en + bn, versions, draft /
published). `ShopOrders.CommissionPercent`, `Deliveries.RiderSharePercent`, `Shops.AgreementPausedAt`. Settings
`Agreement.Required`, `Agreement.NoticeDays`. Shops and riders that were there got a first percent from the settings.

### Migration 022 `Coupons` (2026-12-23)

New tables `sales.Coupons` (Code unique among not deleted, Title, TitleBn, Kind percent / amount / free_delivery, Value,
MaxDiscount, MinOrderAmount, ShopId?, ProductIds uuid[], PaidBy shop / platform, FirstOrderOnly, IsPublic, StartsAt, EndsAt,
TotalLimit?, PerCustomerLimit?, IsActive, audit, soft delete) and `sales.CouponRedemptions` (CouponId, OrderId unique,
CustomerId, Amount, PaidBy, UsedAt, ReleasedAt = given back by a cancelled order). `CouponDiscount` on `sales.Orders` (with
`CouponCode`), `ShopOrders` (only the shop's own coupon; part of its `DiscountTotal`) and `OrderItems` (this line's part).
`Orders.Total` = Subtotal − DiscountTotal − CouponDiscount + DeliveryCharge. Wallet type `coupon_cost` = 12. CHECK: a shop
never pays for free delivery.

### Migration 023 `ProductSales` (2026-12-24)

New tables `catalog.SaleCampaigns` (Title, TitleBn, Note, NoteBn, MinDiscountPercent, JoinUntil, StartsAt, EndsAt, IsActive)
and `catalog.ProductSales` (ProductId, ShopId, CampaignId?, SalePrice, QuantityLimit?, PerCustomerLimit?, StartsAt, EndsAt,
IsActive), both with audit and soft delete. `sales.OrderItems` SaleId, SalePrice, SaleQuantity; `DiscountPercent` of a line
with a sale is the percent of the whole line. The product itself is never changed by a sale (BR-88).

### Migrations 019 `SupportDesk` and 020 `SupportFaqText` (2026-12-23)

New tables `content.SupportTickets`, `content.SupportMessages` (above). `content.BlogPosts` Title / Summary / Content are
renamed to …En and get …Bn columns (no data lost). `content.Feedbacks` Locale. Role flag `support` = 32 in
`identity.UserProfiles.Roles`. Settings `Support.OpenHour`, `CloseHour`, `Phone`, `Email`, `AutoCloseDays`. Seed: 16
sample posts, more questions, delivery policy — **sample texts, to be edited by the owner**. 020 only replaces one question.

### Migration 017 `RefundReferenceAndDispatchStop` (2026-12-23)

`sales.Payments` RefundedAt, RefundReference (100), RefundNote (500). `sales.Orders` DispatchStoppedAt. CHECK constraint
for the notification types `payment_refunded` and `rider_search_stopped`. Settings `Dispatch.StopAfterAttempts` (120)
and `Rider.IdleShiftHours` (12).
