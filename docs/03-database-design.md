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
| **UserProfiles** | Id (= Keycloak sub), UserName, Email (unique when not empty), FirstName, LastName, PhoneNumber (`+8801…`; unique when confirmed), PhoneVerifiedAt, SmsChoice (when_needed, always, never), AvatarUrl, DateOfBirth, Locale (`en`/`bn`, mirrored to the Keycloak `locale` attribute), Roles (flags: Customer=1, Farmer=2, Rider=4, Admin=8, SuperAdmin=16), Status (active/suspended/deactivated), LastLoginAt, EmailVerifiedAt, Location (geography), audit, soft delete |
| **UserDevices** | Id (client-generated per installation), UserId, AppType, Platform (android/ios/web), DeviceName, OsVersion, AppVersion, PushProvider (fcm/webpush/none), PushToken, Locale, LastSeenAt, RevokedAt (CodePack device model) |
| **UserAddresses** | Id, UserId → UserProfiles, Label (Home/Work/Other), RecipientName, PhoneNumber, Division, District, Upazila, Area, AddressLine, PostCode, Location (geography), IsDefault, audit, soft delete |
| **UserActionTokens** | Id, UserId, Purpose (verify_email/reset_password), AppType, TokenHash (SHA-256, unique), ExpiresAt, UsedAt, CreatedDateTime — one-time links e-mailed by the API |
| **PhoneCodes** | Id, PhoneNumber, Purpose (sign_in, reset_password, change_number), UserId?, AppType, CodeHash, ExpiresAt, Tries, UsedAt, KeyHash (for the next step), KeyExpiresAt, KeyUsedAt, IpAddress, CreatedDateTime (BR-130; deleted after 2 days) |
| **UserLoginLogs** | Id, UserId, AppType, IpAddress, UserAgent, LoggedInAt |
| **SyncOperations** | OperationId (PK, made by the phone), UserId, DeviceId, Kind (product_create, product_update, product_stock, product_delete, pickup_confirm, delivery_confirm, delivery_failed, order_received), OccurredAt, ReceivedAt, Status (applied, conflict, rejected), Message?, Current jsonb? (the first answer), PhotoHashes text[] (SHA-256 of its photos, so none is saved twice); kept for 90 days (BR-101) |

### shop

| Table | Key columns |
|---|---|
| **FarmerProfiles** | Id, UserId (unique) → UserProfiles, NationalId, FarmName, FarmingExperienceYears, VerificationStatus (Pending=1, Approved=2, Rejected=3, Suspended=4), ReviewedBy, ReviewedAt, RejectionReason, audit |
| **Shops** | Id, OwnerUserId → UserProfiles, Name, Slug (unique), Description, CoverImageUrl, LogoUrl, ContactPhone, IsOpen, Status (PendingApproval=1, Active=2, Suspended=3, Closed=4), address (Division, District, Upazila, Area, AddressLine, PostCode), Location (geography, GIST), AverageRating, ReviewCount, TotalSoldQuantity, LastSoldAt, HubId → Hubs (BR-96), OwnHubId → Hubs (BR-107: the own shop of that hub; one per hub), ShownToCustomers (default true; false only for a hub shop), TopSince?, TopUntil? (BR-108), audit, soft delete |
| **Hubs** | Id, Name (unique), NameBn, ContactPhone, address, Location (geography), OpensAt, ClosesAt, Note, IsActive, audit (BR-96) |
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
| **Orders** | Id, OrderNo (unique, from sequence `sales.OrderNoSeq`, format `OO-yyMMdd-NNNNNN`), CustomerId, Status, PaymentMethod (CashOnDelivery=1, Card=2, MobileBanking=3), PaymentStatus (Unpaid=1, Paid=2, Refunded=3, Failed=4, RefundPending=5), ClientRequestId? (unique per customer: the same checkout sent twice makes its orders once; on part 1), CheckoutId + PartNumber (unique) and PartCount (BR-99: the orders of one checkout), RecipientName, RecipientPhone, RecipientEmail, delivery address snapshot (Division, District, Upazila, Area, AddressLine, PostCode), DeliveryLocation (geography), Subtotal, DiscountTotal, DeliveryCharge, Total, CustomerNote, DeliveryOtp, PlacedAt, CancelledAt, CancelReason, DeliveredAt, DeliveryReportedAt? (the server heard of the delivery later, BR-102), CustomerReceivedAt? ("I have received the goods"), DispatchAttempts, LastDispatchAt, xmin, audit, soft delete |
| **ShopOrders** | Id, OrderId, ShopId, Status (Pending=1, Preparing=2, ReadyForPickup=3, Released=4, Delivered=5, Cancelled=6), Subtotal, DiscountTotal, DeliveryCharge, DistanceKm, CommissionAmount, FarmerEarning, AcceptedAt (BR-37), HubId → Hubs and AtHubAt (BR-96), ReleasedAt, audit |
| **OrderItems** | Id, OrderId, ShopOrderId, ProductId, ProductName, Unit, UnitPrice, DiscountPercent, Quantity, LineTotal, RequiresPreservation |
| **OrderCancelRequests** | Id, OrderId, Reason, Status (pending / approved / declined), RequestedAt, AnsweredBy, AnsweredAt, AnswerNote; one pending request per order (partial unique index `UX_OrderCancelRequests_OrderId_Pending`) — BR-02a, migration 010 |
| **OrderComplaints** | Id, OrderId, ShopOrderId, ShopId, CustomerId, Kind (complaint / return), Reason, Note, Status (open / shop_answered / awaiting_return / resolved / rejected), ClaimAmount, ShopAnswer, ShopNote, ShopAnsweredAt, Fault, RefundAmount, ShopAction, FineAmount, ReturnCharge, DecisionNote, DecidedBy, DecidedAt, ResolvedAt, audit; one open complaint per shop order — BR-44, migration 012 (+ `OrderComplaintItems` OrderItemId/Quantity, `OrderComplaintPhotos` Url/SortOrder; `ProductCategories.IsReturnable`) |
| **OrderStatusHistories** | Id, OrderId, FromStatus, ToStatus, ChangedBy, Note, ChangedAt |
| **PaymentOrders** | PaymentId + OrderId (PK), Amount, RefundedAt?, RefundReference?, RefundNote?, PaidTwice, RefundStep? (sent, processing, refused), RefundRequestedAt?, RefundRequestedById?, RefundAskedAt? — what a payment pays for each order (BR-99) and how far its refund through SSLCommerz is (BR-106); at least one row for each payment |
| **Payments** | Id, OrderId (the first order it pays), CheckoutId, Method, Provider (Cash=1, Stripe=2, SslCommerz=3, Bkash=4), Amount, Status (Pending=1, Succeeded=2, Failed=3, Cancelled=4, Refunded=5), ProviderSessionId, ProviderPaymentId, CheckoutUrl, PaidAt, FailureReason, RawResponse jsonb, audit. bKash by hand (BR-95): SubmittedAt, SenderNumber, ReviewedById, ReviewedAt, ReviewReminderAt; the TrxID is in ProviderPaymentId, the reason of a rejection in FailureReason. SSLCommerz (BR-106): AskedAt (when the worker last asked how a waiting payment ended), IsRisky (paid, but an admin has to look at it first) |

`OrderStatus`: PendingPayment=1, Placed=2, RiderAssigned=3, OnDelivery=4, Delivered=5, Cancelled=6, DeliveryFailed=7.

### delivery

| Table | Key columns |
|---|---|
| **RiderProfiles** | Id, UserId (unique), NationalId, DrivingLicenseNo, DateOfBirth, PhoneNumber, address (Division, District, Upazila, Area, AddressLine), VerificationStatus, ReviewedBy, ReviewedAt, RejectionReason, IsOnShift, VehicleType (Bicycle=1, Motorcycle=2, Van=3, Truck=4, Car=5, Boat=6, Other=99), BagType (Medium=1, Large=2, Container=3), CurrentLocation (geography, partial GIST on shift), LastLocationAt, AverageRating, CompletedDeliveries, TopSince?, TopUntil? (BR-108), audit, soft delete |
| **RiderShifts** | Id, RiderId, StartedAt, EndedAt, VehicleType, BagType, StartLocation |
| **DeliveryOffers** | Id, OrderId, RiderId, Status (Pending=1, Accepted=2, Declined=3, Expired=4, Cancelled=5), OfferedAt, ExpiresAt, RespondedAt, DistanceToShopKm, EstimatedEarning, EstimatedMinutes, IsSameWay, MetersFromWay? (BR-100), xmin |
| **Deliveries** | Id, OrderId (unique), RiderId, Status (Assigned=1, PickedUp=2, Delivered=3, Failed=4, Cancelled=5), AssignedAt, PickedUpAt, DeliveredAt, DistanceKm, DeliveryFee, RiderEarning, CashToCollect, CashCollected, FailureReason, audit, CancelReason (accident / wrong_product / items_lost, BR-45, migration 011), WrongCodes, WrongCodeAt, RiderCode, WrongRiderCodes, WrongRiderCodeAt (BR-102) |
| **PastDeliveries** | Id (of the removed delivery), OrderId, RiderId, EndedAt, CancelReason? (BR-108): a delivery whose row was removed for a new rider search, so late news of its rider are understood (BR-102) |
| **DeliveryProofs** | Id, OrderId, DeliveryId (no foreign key), RiderId, Stage (pickup, hand_over), OperationId? (unique; told by an offline phone), HappenedAt, ReceivedAt, ConfirmedAt? (null = it did not count), ByCustomer (with the rider's code), Code?, CodeWasRight, CashCollected?, Location?, HasPhoto, PhotoUrl? (private), PhotoAt?, PhotoDeletedAt?, CheckReason? (photo_only, wrong_code, order_cancelled, other_rider, delivery_closed), CheckedAt?, CheckedBy?, CheckNote? (BR-102) |

### finance

| Table | Key columns |
|---|---|
| **Wallets** | Id, OwnerUserId (null for platform), OwnerType (Farmer=1, Rider=2, Platform=3), Balance (withdrawable), CashInHand (rider COD not yet deposited), xmin, audit; unique (OwnerUserId, OwnerType) |
| **WalletTransactions** | Id, WalletId, Type (OrderRevenue=1, DeliveryEarning=2, Commission=3, Withdrawal=4, WithdrawalReversal=5, CashCollected=6, CashDeposited=7, Refund=8, Adjustment=9), Amount (signed), BalanceAfter, CashInHandAfter, ReferenceType, ReferenceId, Description, OccurredAt, CreatedBy, BookingKey (unique in the wallet, BR-121). Rows are final: triggers refuse UPDATE, DELETE and TRUNCATE |
| **WithdrawalRequests** | Id, WalletId, RequestedBy, Amount, Method (BKash=1, Nagad=2, Rocket=3, BankTransfer=4, Cash=5), AccountNumber (encrypted), AccountNumberEnding (last 4 digits), AccountName, Status (Pending=1, Approved=2, Paid=3, Rejected=4, Cancelled=5), ReviewedBy, ReviewedAt, PaidAt, TransactionReference, RejectionReason, audit |
| **CashDeposits** | Id, WalletId (rider), Amount, Method, Reference, Status (Pending=1, Confirmed=2, Rejected=3), ConfirmedBy, ConfirmedAt, Note, audit |
| **WalletCorrections** | Id, OwnerUserId, OwnerType, BalanceChange, CashInHandChange, Reason, Status (waiting, done, rejected), RequestedBy, DecidedBy, DecidedAt, DecisionNote, audit (BR-123) |
| **AdminLogs** | Id, At, UserId, Kind, Subject, OldValue, NewValue, Amount, Note, ReferenceType, ReferenceId; final like the wallet entries (BR-124) |
| **MoneyChecks**, **MoneyDifferences** | One check: CheckedAt, StartedBy? (empty = the night), Wallets, Entries, Orders, DifferenceCount; one difference: Kind, Subject, ReferenceId, Expected, Found (BR-122; 90 days) |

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
| **SmsMessages** | Id, PhoneNumber, UserId?, Kind (code, order_confirmed, new_order, order_cancelled, delivered, withdrawal_paid, account), Status (waiting, sent, failed, over_limit), Text (codes as dots), Parts, Cost, Tries, NextTryAt, SentAt, ProviderId, Error, ReferenceId, CreatedDateTime (BR-131; 400 days) |

### config

| Table | Key columns |
|---|---|
| **PlatformSettings** | Key (PK text), Value text, ValueType, Description, LastModifiedBy, LastModifiedDateTime |
| **DeliveryChargeRules** | Id, RuleType (Distance=1, Quantity=2, ExtraStop=3 = further shop of a delivery, BR-98), DeliveryClass?, Unit?, UpToValue (null = no upper bound), Charge, IsPerUnit, SortOrder, IsActive |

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
| `Rider.MaxHoursPerDay` | 0 | Hours a rider may be online on one day of Bangladesh; 0 = no limit (BR-108) |
| `Top.Enabled` | true | Rewards for the best shops and riders (BR-108) |
| `Top.Days` | 30 | The last days that count |
| `Top.ShopOrders`, `Top.ShopMinRating` | 30, 4.5 | Delivered orders and rating a top shop needs |
| `Top.ShopCommissionOff` | 2 | Percentage points a top shop pays less commission; 0 = no reward for shops |
| `Top.RiderDeliveries`, `Top.RiderMinAccepted` | 60, 80 | Deliveries and share (%) of accepted offers a top rider needs |
| `Top.RiderExtraOrders`, `Top.RiderExtraHours` | 1, 2 | Orders at the same time and hours per day a top rider has more |
| `Withdrawal.MinAmount` | 100 | Minimum withdrawal |
| `Shop.NearbyRadiusKm` | 7 | Default "nearby shops" radius (legacy: 7) |
| `Delivery.SharedDeliveryEnabled` | true | Near shops in one delivery, the others as orders of their own (BR-98, BR-99) |
| `Delivery.MaxShopsPerDelivery` | 3 | At most this many shops in one delivery (BR-98) |
| `Delivery.ProofMode` | code_or_photo | What the rider needs to confirm a delivery: `code_or_photo`, `code` or `none` (BR-102; took the place of `Delivery.RequireOtp`) |
| `Delivery.ProofKeepDays` | 30 | Days the photos of a hand-over are kept (BR-102) |
| `Dispatch.BatchPickupKm` | 1 | An order on the same way: largest distance of its shop from a pickup still in front (BR-100) |
| `Dispatch.PickupReminderMinutes` | 20 | A rider who picked nothing up is reminded (0 = never; BR-112) |
| `Dispatch.SlowAlertMinutes` | 40 | … and the admins are told (0 = never; BR-112) |
| `Rider.FailedTripPercent` | 50 | Part of the earning for a trip without a delivery, paid by the platform (BR-111) |
| `Withdrawal.SecondAdminFrom` | 5000 | From this amount another admin marks a payout as paid (0 = never; BR-115) |
| `Work.ReminderHours` | 24 | Waiting work is reported after this time (0 = never; BR-113) |
| `Dispatch.SameWaySeconds` | 20 | Time such an order is offered first to the rider on the way; 0 = off (BR-100) |
| `Shop.AcceptTimeoutMinutes` | 30 | A new order not accepted by every shop within this is cancelled (BR-37, migration 007) |
| `Dispatch.BagMediumMaxKg` | 8 | Largest load (kg) for a medium bag (BR-38) |
| `Dispatch.BagLargeMaxKg` | 20 | Largest load (kg) for a large bag; above → container (BR-38) |
| `Dispatch.LoadKgPerPiece` | 0.5 | Estimated kg per piece (BR-38) |
| `Dispatch.LoadKgPerDozen` | 0.75 | Estimated kg per dozen (BR-38) |

Seeded `DeliveryChargeRules` reproduce the legacy tiers (doc 00 §3.1); new are the three `extra_stop` steps (BR-98).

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
  Orders ||--o{ PaymentOrders : paid_by
  Payments ||--|{ PaymentOrders : "one part per order"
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

### Migration 024 `DeliveryFurtherItems` (2026-12-24)

Setting `Delivery.FurtherItemDiscountPercent` (100): what further products of one shop save on their extra charge (BR-89).

### Migration 025 `OrderRequestsAndFeaturedShops` (2026-12-24)

New tables `sales.OrderRequests` (RequestNo, ClientRequestId, CustomerId, ShopId?, Status, recipient, address, position, Note,
estimate, ExpiresAt, ClosedAt, CancelReason, OrderId?; audit + soft delete), `OrderRequestItems` (Name, CategoryId?, Unit,
Quantity, ExpectedUnitPrice), `OrderRequestQuotes` (one per shop and request: Status, Subtotal, DeliveryCharge, DistanceKm,
Total, Note, AnsweredAt, ValidUntil) and `OrderRequestQuoteItems`. `sales.OrderItems`: ProductId may be empty (a line of a
request without a product), new CategoryId. `shop.Shops` FeaturedFrom, FeaturedUntil, FeaturedOrder (BR-90). Settings
`OrderRequest.OpenHours`, `QuoteValidHours`, `MaxOpenPerCustomer`, `MaxLines`, `RadiusKm`.

### Migration 026 `DeliverySlotsAndPreOrder` (2026-12-24)

New table `delivery.DeliverySlots` (StartTime, EndTime unique together, MaxOrders?, IsActive; four rows as a start).
`sales.Orders` SlotStart, SlotEnd, SlotSaving, DispatchFrom (packing and rider search start then), PackReminderAt.
`catalog.Products` AvailableFrom (date). Settings `Delivery.SlotDiscountPercent`, `SlotDaysAhead`, `SlotLeadMinutes`,
`SlotDispatchMinutes`, `Order.PreOrderMaxDays`. The CHECK of `Notifications.Type` has the new messages.

### Migration 042 `PhoneAndSms` (2026-12-27)

New tables `identity.PhoneCodes` and `content.SmsMessages`; `identity.UserProfiles`: PhoneVerifiedAt and SmsChoice. The e-mail is unique only when
there is one, a phone number only when it is confirmed. Saved numbers are changed into the one form `+8801…`; what is no mobile number of
Bangladesh stays as it was. New message `sms_limit`, eleven settings (`SignIn.PhoneEnabled`, `Sms.*`).

### Migration 041 `MoneySafety` and `BackupNews` (2026-12-27)

`finance.WalletTransactions`: BookingKey with a unique index for each wallet; old entries got their key from what they belong to. New tables
`finance.WalletCorrections`, `AdminLogs`, `MoneyChecks` and `MoneyDifferences`. The function `finance.entries_are_final()` and four triggers refuse
every change of wallet entries and of the work log. A test that needs an empty ledger must use a new database. New messages
`money_does_not_add_up`, `correction_to_check` and `backup_failed`, setting `Wallet.CorrectionSecondAdminFrom`.

### Migration 040 `GoodsCompensation` (2026-12-27)

New table `finance.GoodsCompensations` (GoodsReturnId unique, Proposed, Amount between 0 and Proposed, Reason, DecidedBy, audit): what an
admin decided about goods that were lost or spoiled on the road (BR-120). `delivery.GoodsReturns`: new status `lost` (goods a rider lost have
a row now, closed at once) and RiderReason (why the rider gave the delivery up; the delivery row is removed when a new rider is searched). New
ledger type `goods_compensation`, new message `goods_loss_paid` (CHECKs of `WalletTransactions.Type`, `Notifications.Type`, `GoodsReturns.Status`).

### Migration 039 `OrderRequestRadius` (2026-12-27)

`sales.OrderRequests`: RadiusKm (the distance the customer chose; empty = the setting `OrderRequest.RadiusKm`, BR-46).

### Migration 038 `ReturnsCertificatesComments` (2026-12-27)

New tables: `delivery.GoodsReturns` (OrderId, ShopOrderId, ShopId, ComplaintId?, Kind customer_return / not_delivered, Way rider / customer /
shop, Status waiting_for_rider / to_fetch / on_the_way / back_in_shop / cancelled, RiderId?, RiderPay, AssignedAt, PickedUpAt, ClosedAt,
RestockWhenBack, CanBeSold?, Note, RemindedAt; BR-110). `catalog.Certificates` (ShopId, ProductId? (empty = whole shop), Title, Issuer, Number,
ValidUntil, FileUrl, LinkUrl, Status pending / approved / rejected, ReviewNote, ReviewedBy, ReviewedAt; BR-116).
`identity.ProfileChanges` (UserId, Party, the new NID (encrypted), birth date, licence (encrypted), vehicle, Status; BR-117). `content.BlogComments` (BlogId,
ParentId? = answer, UserId?, Name, Body, Status waiting / shown / hidden, FlaggedTerms; BR-119).
New columns: `delivery.Deliveries` FailedTripPay, PickupRemindedAt, SlowToldAt (BR-111, BR-112); `finance.WithdrawalRequests` HeldAt, ApprovedBy
(BR-114, BR-115); `catalog.SaleCampaigns` BannerUrl; `sales.OrderComplaints` ShopRemindedAt (BR-113). New ledger type `trip_pay`.
Settings `Rider.FailedTripPercent` (50), `Dispatch.PickupReminderMinutes` (20), `Dispatch.SlowAlertMinutes` (40), `Work.ReminderHours` (24),
`Withdrawal.SecondAdminFrom` (5000); `Shop.AcceptTimeoutMinutes` is 30 now.

### Migration 037 `TopShopsAndRiders` (2026-12-25)

Rewards for the best shops and riders (BR-108). `shop.Shops` and `delivery.RiderProfiles`: TopSince and TopUntil (dates; until = that day
too). `delivery.PastDeliveries`: CancelReason, so a delivery that was given up still counts after another rider was searched. Settings
`Rider.MaxHoursPerDay`, `Top.Enabled`, `Top.Days`, `Top.ShopOrders`, `Top.ShopMinRating`, `Top.ShopCommissionOff`, `Top.RiderDeliveries`,
`Top.RiderMinAccepted`, `Top.RiderExtraOrders`, `Top.RiderExtraHours`. New messages `top_shop_won`, `top_shop_ended`, `top_rider_won`,
`top_rider_ended` (CHECK of `Notifications.Type`).

### Migration 036 `HubShop` (2026-12-25)

A hub with its own shop (BR-107): `shop.Shops` OwnHubId → `Hubs` (restrict; unique where it is set and the shop is not deleted) and
ShownToCustomers (default true). CHECK `CK_Shops_HubShop`: only a hub shop can be hidden, and its HubId is the same hub.
`sales.OrderRequestQuoteItems` Name (what the shop really gives, BR-46). New messages `hub_shop_manager`, `hub_shop_manager_ended`.

### Migration 035 `OfflineSyncAndProof` (2026-12-25)

New tables `identity.SyncOperations` (BR-101), `delivery.DeliveryProofs` and `delivery.PastDeliveries` (BR-102). New columns
`sales.Orders` DeliveryReportedAt and CustomerReceivedAt, `delivery.Deliveries` WrongCodes, WrongCodeAt, RiderCode, WrongRiderCodes and WrongRiderCodeAt, `delivery.DeliveryOffers`
IsSameWay and MetersFromWay (BR-100). Settings `Delivery.ProofMode`, `Delivery.ProofKeepDays`, `Dispatch.BatchPickupKm`,
`Dispatch.SameWaySeconds`; `Delivery.RequireOtp` is removed. New messages `order_taken_from_shop`, `delivery_proof_to_check`, `same_way_offer`,
`confirm_goods_received`, `delivery_confirmed_by_customer`.

### Migration 031 `RequestTimeHubShopDelivery` (2026-12-25)

"Send your list" for a time, a shop or a hub, and shops that deliver themselves (BR-105). `sales.OrderRequests`: HubId → `Hubs`,
SlotStart, SlotEnd, OrderDirectly; check `CK_OrderRequests_Asked` (a shop or a hub, not both; directly only with a shop).
`sales.OrderRequestQuotes`: SlotSaving and DeliveryWay (`rider_picks_up`, `bring_to_hub`, `shop_delivers`). `sales.Orders`:
DeliveredByShop. `sales.ShopOrders`: DeliveryEarning (what the shop gets for its own delivery), WrongCodes and WrongCodeAt (five wrong
codes stop the guessing for a while). Setting `Delivery.ShopCanDeliver` (true). New messages `order_request_ordered` and
`shop_on_the_way`, new wallet entry `cash_kept`.

### Migration 030 `FaqBkashAnswer` (2026-12-25)

Only text: the FAQ answer about payment methods names bKash (BR-95) instead of "coming soon".

### Migration 029 `HubsAndWithdrawalEnding` (2026-12-25)

Collection hubs (BR-96): new table `shop.Hubs` (Name unique, NameBn, ContactPhone, address, Location, OpensAt, ClosesAt, Note,
IsActive; audit). `shop.Shops` HubId, `sales.ShopOrders` HubId and AtHubAt (goods are there; the rider search waits for it), both
→ `Hubs`, restrict. Settings for several orders on one way (BR-97): `Dispatch.BatchMaxOrders` (3), `Dispatch.BatchDropOffKm` (2).
New message `order_taken_from_hub`. Payout accounts (SEC-002): `finance.WithdrawalRequests.AccountNumber` becomes 256 long because
it is encrypted now; the new AccountNumberEnding keeps the last 4 digits readable, so admins can search by them. The migration
fills the ending of old rows, the API encrypts old numbers at its next start.

### Migration 028 `ManualMobilePayment` (2026-12-25)

bKash by hand (BR-95). `sales.Payments`: SubmittedAt (when the customer sent the TrxID; empty = not paid by hand), SenderNumber
(20), ReviewedById (→ `identity.UserProfiles`, set null), ReviewedAt, ReviewReminderAt. Unique index `UX_Payments_TransactionId`
on ProviderPaymentId where SubmittedAt is set and Status is not `failed`; index `IX_Payments_ToCheck` on SubmittedAt for the
payments still `pending`. New values in the CHECK constraints: provider `bkash`, payment status of an order `checking`,
messages `payment_to_check`, `payment_check_due`, `payment_rejected`. Settings `Payment.BkashNumber` (empty),
`Payment.BkashAccountKind` (`personal`), `Payment.CheckReminderHours` (2).

### Migration 027 `CustomerWalletRewardsAndVip` (2026-12-25)

Pay with the wallet (BR-92): `sales.Orders` WalletPaid, WalletReturnedAt, payment method `wallet`. Bonuses (BR-93): new table
`sales.CustomerRewards`, `Orders.RewardCheckedAt`, settings `Reward.*` (all amounts 0 = off). VIP customers of a shop (BR-94): new
table `shop.ShopVipCustomers`, `shop.Shops` VipMinOrders and VipMinSpend, `sales.Coupons.VipOnly` (only for coupons a shop pays).

### Migrations 019 `SupportDesk` and 020 `SupportFaqText` (2026-12-23)

New tables `content.SupportTickets`, `content.SupportMessages` (above). `content.BlogPosts` Title / Summary / Content are
renamed to …En and get …Bn columns (no data lost). `content.Feedbacks` Locale. Role flag `support` = 32 in
`identity.UserProfiles.Roles`. Settings `Support.OpenHour`, `CloseHour`, `Phone`, `Email`, `AutoCloseDays`. Seed: 16
sample posts, more questions, delivery policy — **sample texts, to be edited by the owner**. 020 only replaces one question.

### Migration 017 `RefundReferenceAndDispatchStop` (2026-12-23)

`sales.Payments` RefundedAt, RefundReference (100), RefundNote (500). `sales.Orders` DispatchStoppedAt. CHECK constraint
for the notification types `payment_refunded` and `rider_search_stopped`. Settings `Dispatch.StopAfterAttempts` (120)
and `Rider.IdleShiftHours` (12).
