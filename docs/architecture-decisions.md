# Architecture Decision Records
Record major decisions with date, status, context, decision, alternatives, consequences, and security/performance impact.

## ADR-001 Modular Monolith
Accepted. Start with ASP.NET Core modular monolith and Clean Architecture boundaries instead of microservices to reduce operational complexity; extract services only when justified.

## ADR-002 PostgreSQL
Accepted. Use PostgreSQL with EF Core/Npgsql; avoid SQL Server-specific syntax and test migrations against PostgreSQL.

## ADR-003 Shared API
Accepted. React web and React Native mobile consume one versioned API so business rules and security stay centralized.

## ADR-004 Expo Mobile
Accepted. Use React Native + Expo for Android/iOS from one TypeScript codebase; validate native module compatibility and document development-build requirements.

## ADR-005 Database as Source of Truth
Accepted. Persist business state before real-time notification. SignalR/push are delivery channels; clients fetch state after reconnect.

## ADR-006 Phase 1 Foundation Standards (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 1 establishes the shared backend, PostgreSQL persistence, React Web, Expo Mobile, and CI pipeline.
- **Decision:**
  1. Target **.NET 8.0 LTS** with `TreatWarningsAsErrors` and nullable reference types enabled globally in `Directory.Build.props`.
  2. Enforce **URL-segment + header API versioning** (`/api/v{version}/...` and `X-Api-Version`), RFC 7807 `ProblemDetails` via `IExceptionHandler`, `X-Correlation-ID` propagation into Serilog `LogContext`, and split liveness (`/health/live`) vs PostgreSQL readiness (`/health/ready`) endpoints.
  3. Require `ConnectionStrings:DefaultConnection` at runtime (no hardcoded credentials in source control; design-time migration generation falls back to a passwordless local name only for offline `dotnet ef migrations add`). Enforce `numeric(18,2)` globally for `decimal` columns in `AppDbContext.ConfigureConventions`.
  4. Use **`npm`** as the JavaScript/TypeScript package manager for `src/RestaurantOrdering.Web` and `src/RestaurantOrdering.Mobile` and manage `dotnet-ef` via `.config/dotnet-tools.json`.
- **Consequences:** Consistent error contracts, non-leaky health reporting, strict compiler checks, and reproducible tooling in CI and local setups.
- **Security/Performance Impact:** Fails fast if DB config is missing, strips internal exception details outside Development, prevents connection-string leakage in `/health/ready`, and keeps CORS restricted to `Cors:AllowedOrigins`.

## ADR-007 Phase 2 Identity, JWT Refresh Rotation & Tenant/Branch Scope (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 2 implements authentication, RBAC, and tenant/branch isolation across Web and Mobile.
- **Decision:**
  1. Use **ASP.NET Core Identity** (`ApplicationUser` / `ApplicationRole` with `Guid` keys mapped to `Users`, `Roles`, `UserRoles`, etc.) and **short-lived HMAC-SHA256 JWT access tokens** (15-min default, `MapInboundClaims = false`, `sub`/`role`/`tenant_id` claims) paired with **high-entropy 64-byte refresh tokens** stored **SHA-256 hashed** in `RefreshTokens`.
  2. Enforce **transactional refresh token rotation with family reuse detection**: presenting an already-revoked refresh token revokes all active tokens in that `FamilyId` and returns `401 Unauthorized`.
  3. Enforce **tenant and branch isolation server-side** in `TenantAccessService` (`Users.IsActive`, `Tenants.IsActive`, `actor.TenantId == routeTenantId`, and live `BranchUserAssignments` checks in PostgreSQL) rather than trusting client-supplied IDs or stale JWT branch lists.
  4. Keep `Jwt:SigningKey` and `Seed:DevUserPassword` out of git (loaded from `dotnet user-secrets` or environment variables).
- **Consequences:** Revoked staff branch assignments and deactivated users/tenants take effect immediately on protected endpoints; compromised refresh tokens trigger automatic family revocation.
- **Security/Performance Impact:** Uses `AsNoTracking()` projections for user profile, branch, and staff lookups to avoid N+1 queries while adding a small indexed DB lookup for live branch-assignment verification.

## ADR-008 Phase 3 Restaurant Onboarding, Hashed QR Tokens & Guest Sessions (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 3 introduces self-service restaurant onboarding, restaurant settings, dining areas, tables, QR code generation/export/revocation, and public customer sessions.
- **Decision:**
  1. Generate **256-bit high-entropy opaque tokens** (`RandomNumberGenerator.GetBytes(32)`, Base64Url) for both `QrCodeTokens` and `CustomerSessions`, persisting **only SHA-256 hashes** (`TokenHash` / `SessionTokenHash`) plus a non-sensitive `TokenHint` (first 6 chars) in PostgreSQL.
  2. Return the raw QR token, scan URL, and `QRCoder` SVG markup at generation time; support printable `image/svg+xml` export via **rotate-and-export** (`POST .../qr-tokens/export-svg`) so raw tokens never need to be stored or retrieved from the database.
  3. Validate active `QrCodeToken`, `RestaurantTable`, `RestaurantBranch`, `Restaurant`, and `Tenant` on **both** `/api/v1/public/qr/resolve` and `/api/v1/public/sessions/current`, so revoking a QR token or deactivating a table immediately invalidates active guest sessions.
  4. Share `ITenantScopeGuard` across `TenantAccessService`, `RestaurantManagementService`, and `TableQrService` for uniform tenant/branch authorization.
- **Consequences:** Compromised database backups do not leak usable QR or guest session tokens; rotating/revoking a table QR immediately cuts off stale sessions.
- **Security/Performance Impact:** Minimal public DTO responses expose only restaurant/branch/table display metadata, currency, and tax/service rates; indexes on `TokenHash`, `SessionTokenHash`, and `(RestaurantBranchId, TableNumber)` keep lookups fast.

## ADR-009 Phase 4 Menu Catalog, Branch Availability & Pluggable Image Storage (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 4 implements restaurant-level menu catalogs, item variants/modifiers, dietary/allergen metadata, branch-level availability/price overrides, image uploads, and public guest menu retrieval.
- **Decision:**
  1. Model menu definitions (`MenuCategories`, `MenuItems`, `MenuItemVariants`, `MenuItemModifierGroups`, `MenuItemModifiers`) at the **restaurant** scope and branch overrides (`MenuItemAvailability`: `IsAvailable`, `DailyStockLimit`, `BranchPriceOverride`, `UnavailableReason`) at the **branch** scope with a unique `(RestaurantBranchId, MenuItemId)` constraint.
  2. Abstract image persistence behind `IImageStorageService` with an initial `LocalFileImageStorageService` adapter validating MIME types (`image/jpeg`, `image/png`, `image/webp`), enforcing a 5 MB limit, generating GUID filenames to eliminate path-traversal risks, and serving `/uploads` via `StaticFileOptions`.
  3. Serve `/api/v1/public/menu` only for active `CustomerSessions` (re-validating QR token, table, branch, restaurant, and tenant status), batching variants, modifier groups, modifiers, and branch availability in flat queries to prevent N+1 database calls.
- **Consequences:** Cloud object storage (S3/Azure Blob/GCS) can replace `LocalFileImageStorageService` without touching controllers or application code; multi-branch restaurants share one catalog while toggling availability or prices per branch.
- **Security/Performance Impact:** Composite indexes on `(RestaurantId, MenuCategoryId, IsActive, SortOrder)`, `(MenuItemId, IsActive, SortOrder)`, and `(RestaurantBranchId, MenuItemId)` keep admin and guest menu queries fast.

## ADR-010 Phase 5 Server-Authoritative Cart Validation & Pricing (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 5 introduces guest item customization, persistent Web/Mobile carts, deep linking, and server-side cart validation.
- **Decision:**
  1. Never accept prices, tax, or service charge from clients; `POST /api/v1/public/cart/validate` resolves active variant/branch-override prices, modifier deltas, branch stock/availability, and modifier-group min/max bounds server-side.
  2. Centralize monetary rounding (`MidpointRounding.AwayFromZero`, 2 decimals) in `OrderPricingCalculator` (`Subtotal`, `ServiceChargeAmount = Subtotal * ServiceChargePercent / 100`, `TaxAmount = Subtotal * TaxRatePercent / 100`, `TotalAmount = Subtotal + ServiceChargeAmount + TaxAmount`) so Phase 5 cart validation and Phase 6 order creation share identical calculation rules.
  3. Extract `IGuestSessionResolver` so `PublicQrSessionService`, `PublicMenuService`, and `CartValidationService` share one active-chain validation path.
  4. Use React Context + `sessionStorage` on Web and Zustand (`useCartStore`) + `SecureStore` session token + Expo Router deep links (`restaurant-ordering://scan?token=...`) on Mobile.
- **Consequences:** Client UIs stay responsive while totals, taxes, and availability remain strictly server-authoritative.
- **Security/Performance Impact:** Batch-loads referenced menu items, availability, variants, and modifiers in flat queries with `AsNoTracking()` (no N+1 queries) and ignores unavailable/out-of-stock items while returning structured `Issues` for UI feedback.

## ADR-011 Phase 6 Idempotent Order Core, Snapshots & State Machine (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 6 implements transactional order submission, historical line-item snapshots, idempotency, state transitions, and scoped retrieval.
- **Decision:**
  1. Enforce **idempotency** via `Idempotency-Key` + SHA-256 `RequestPayloadHash` with a unique PostgreSQL index on `(CustomerSessionId, IdempotencyKey)`. Identical retries replay the persisted `OrderDetailDto`; mismatched payloads with a reused key return `409 Conflict`; concurrent unique-constraint races roll back and replay cleanly.
  2. Snapshot item names, variant names, base/effective prices, modifier names/deltas, tax, service charge, and table numbers on `Orders`, `OrderItems`, and `OrderItemModifiers` so later menu edits never alter historical orders.
  3. Configure `ValueGeneratedNever()` on client-assigned `Guid` primary keys in `OrderConfigurations` so EF Core always inserts newly appended `OrderStatusHistory` / `OrderItem` child rows rather than treating non-empty GUIDs as existing rows.
  4. Enforce allowed transitions and role permissions (`KitchenStaff`, `Staff`, `BranchManager`, `TenantOwner`, and guest cancellation policy) in `OrderStateMachine` and serialize enums as strings via `JsonStringEnumConverter`.
- **Consequences:** Double-taps, network retries, and post-order menu updates remain safe and auditable.
- **Security/Performance Impact:** Composite indexes on `(TenantId, RestaurantBranchId, Status, PlacedAtUtc)` and `(CustomerSessionId, PlacedAtUtc)` keep branch kitchen/staff queues and guest order tracking fast.

## ADR-012 Phase 7 Authorized SignalR & Reconnect State Sync (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 7 delivers real-time order and kitchen workflow updates to Web and Mobile clients over SignalR (`/hubs/orders`).
- **Decision:**
  1. Keep PostgreSQL as the source of truth (`ADR-005`): `OrderService` invokes `IOrderRealtimeNotifier` **only after** `SaveChangesAsync()` / `CommitAsync()` succeeds, and SignalR broadcast exceptions are logged without failing committed order mutations.
  2. Authorize every SignalR group subscription server-side in `OrderUpdatesHub`: `JoinBranchGroup(tenantId, branchId)` validates JWT + active tenant/branch assignment via `ITenantScopeGuard`; `JoinGuestSessionGroup(rawSessionToken)` validates the hashed guest session via `IGuestSessionResolver`.
  3. Support `?access_token=` on `/hubs/orders` in `JwtBearerEvents.OnMessageReceived` for browser WebSocket/SSE clients.
  4. Configure `@microsoft/signalr` clients on both Web and Mobile with `withAutomaticReconnect()` and trigger TanStack Query invalidation inside `onreconnected` so missed updates during drops are reconciled from PostgreSQL.
- **Consequences:** Cross-tenant and cross-branch eavesdropping over SignalR is blocked server-side, and clients recover cleanly from transient disconnects.
- **Security/Performance Impact:** `GET .../orders/kitchen-queue` loads `Confirmed`, `Preparing`, and `Ready` orders with split queries in one round-trip for KDS timers.

## ADR-013 Phase 8 Payment Provider Abstraction, Cash/Manual Flow & Signed Idempotent Webhooks (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 8 introduces guest payment options (`Cash`, `OnlineRazorpay`), staff cash collection, manager/owner refunds, Razorpay adapter integration, and webhook processing.
- **Decision:**
  1. Model `Payments`, `PaymentTransactions` (with JSONB metadata and unique `(Provider, ProviderEventId)` constraint), and `Refunds` in PostgreSQL (`20261210105337_AddPaymentsTransactionsAndRefunds`), mapping `PaymentState` transitions strictly back to `Order.PaymentStatus`.
  2. Abstract external gateways behind `IPaymentGateway` with `RazorpayPaymentGateway` using `IHttpClientFactory` (`Basic` Auth with `KeyId:KeySecret`) and failing explicitly (`422` `razorpay_not_configured`) when credentials are disabled rather than simulating fake provider success.
  3. Never trust frontend redirects or callbacks as proof of payment: online payments only capture via `POST /api/v1/webhooks/payments/razorpay` after constant-time HMAC-SHA256 verification (`X-Razorpay-Signature` against raw UTF-8 body and `WebhookSecret`), currency/amount validation, and idempotent deduplication (`X-Razorpay-Event-Id` / SHA-256 fallback).
  4. Restrict cash capture (`POST .../orders/{orderId}/payments/cash`) to `StaffOrAbove` and refunds (`POST .../payments/{paymentId}/refund`) to `BranchManagerOrOwner`, enforcing cumulative `RefundedAmount <= Amount` invariants and broadcasting `OrderPaymentUpdated` over SignalR after commit.
- **Consequences:** Additional providers (Stripe, PhonePe) can implement `IPaymentGateway` cleanly without changing order or controller flows; webhook replays and concurrent deliveries are safely deduplicated in PostgreSQL.
- **Security/Performance Impact:** `KeySecret` and `WebhookSecret` never leave server configuration; filtered unique indexes on `(Provider, ProviderOrderId)`, `(Provider, ProviderPaymentId)`, `(Provider, ProviderEventId)`, and `(Provider, ProviderRefundId)` prevent duplicate financial mutations.

## ADR-014 Phase 9 Reporting, CSV Export, Branch Operating Hours & Tenant Branding (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 9 adds branch/date-scoped order and revenue reporting, CSV export, per-branch 7-day operating hours, and tenant branding alongside tax/service-charge/currency settings management.
- **Decision:**
  1. Centralize order, tax, service charge, collected, refunded, net collected, outstanding unpaid, daily breakdown, branch breakdown, and top-item aggregations in `ReportMetricsCalculator` (`Domain`) so report logic is pure, deterministic, and unit-tested.
  2. Enforce `AuthPolicies.BranchManagerOrOwner` and live branch scope in `ReportingService`: `TenantOwner`/`PlatformAdmin` can query all tenant branches or filter one branch; `BranchManager` is restricted strictly to active `BranchUserAssignments` in PostgreSQL.
  3. Apply CSV formula-injection escaping (`=`, `+`, `-`, `@`, `\t`, `\r`) and RFC 4180 quoting in `ExportOrdersCsvAsync`.
  4. Extend `Tenants` (`BrandDisplayName`, `PrimaryColorHex`, `LogoUrl`, `SupportEmail`, `SupportPhone`) and `RestaurantBranches` (`OperatingHoursJson` stored as PostgreSQL `jsonb`) via migration `20261210113419_AddTenantBrandingAndBranchHours`, sharing `LocalFileImageStorageService` image validation for tenant logo uploads.
- **Consequences:** Financial summaries reconcile order gross totals with captured/refunded payments in a single server-side pass, and multi-branch managers cannot inspect unassigned branch metrics.
- **Security/Performance Impact:** `ReportingService` uses flat `AsNoTracking()` projections over indexed `(TenantId, RestaurantBranchId, Status, PlacedAtUtc)` and `(OrderId, CreatedAtUtc)` columns to avoid N+1 queries.

## ADR-015 Phase 10 Security Hardening, Containerization & Operational Runbooks (2026-12-10)
- **Status:** Accepted.
- **Context:** Phase 10 finalizes production readiness, abuse protection, container hardening, backup/restore automation, and release documentation.
- **Decision:**
  1. Add `SecurityHeadersMiddleware` (`X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`), `UseHsts()` outside Development, `UseForwardedHeaders()` (`X-Forwarded-For`, `X-Forwarded-Proto`), and `appsettings.Production.json` (`Swagger:Enabled=false`, `Seed:RunOnStartup=false`).
  2. Configure ASP.NET Core IP-partitioned `FixedWindowRateLimiter` policies (`auth`, `public-ordering`, `webhook`) in `RateLimitingOptions` returning RFC 7807 `429 TooManyRequests` `ProblemDetails` with `Retry-After`.
  3. Harden API and Web containers to run API as non-root `$APP_UID` with persistent `api_uploads` volume, add multi-stage `nginx:1.27-alpine` Web container in `docker-compose.yml`, and provide cross-platform `pg_dump` / `pg_restore` backup scripts with SHA-256 verification under `scripts/`.
  4. Document production deployment (`docs/deployment-production.md`), Expo development builds (`docs/mobile-expo-notes.md`), and release gates (`docs/release-checklist.md`).
- **Consequences:** Endpoints are protected against brute-force and framing attacks by default, reverse proxy client IPs flow cleanly into rate limiters, and operators have tested backup/restore/release procedures.
- **Security/Performance Impact:** Rate limit configuration reloads dynamically via `IOptionsMonitor<RateLimitingOptions>` with minimal per-request overhead and deterministic test overrides.

## ADR-016 Azure Blob Image Storage Adapter & `floci-az` CI Integration (2026-12-14)
- **Status:** Accepted.
- **Context:** Menu item images and tenant branding logos should work seamlessly on local disk for simple setups while supporting cloud object storage (`Azure.Storage.Blobs`) tested against the `floci/floci-az` Azure emulator in GitHub Actions CI.
- **Decision:**
  1. Refactor image size/MIME validation and key generation into `ImageValidationHelper` shared by `LocalFileImageStorageService` and the new `AzureBlobImageStorageService` (`ImageStorage:Provider = "Local" | "AzureBlob"`).
  2. Configure `floci/floci-az:latest` (port `4577`, health endpoint `/_floci/health`) as a service container in `.github/workflows/ci.yml` and an optional `azure-emulator` profile in `docker-compose.yml`, passing the Azurite/Floci path-style `BlobEndpoint=http://127.0.0.1:4577/devstoreaccount1` connection string.
  3. Add `resolveAssetUrl` in Web (`src/shared/api/client.ts`) so both relative `/uploads/...` paths and absolute `http(s)://...` blob/CDN URLs render cleanly.
- **Consequences:** API controllers and domain/application layers stay storage-agnostic, and GitHub Actions validates real Azure SDK blob uploads, public blob reads, and blob deletion on every push/PR without Azure credentials.
- **Security/Performance Impact:** `Provider=AzureBlob` fails fast on startup if `ImageStorage:AzureBlob:ConnectionString` is blank, and container initialization runs once lazily behind an async lock.

## ADR-017 Upgrade Mobile Client to Expo SDK 58 (2026-12-14)
- **Status:** Accepted.
- **Context:** Current Expo Go mobile clients run Expo SDK 58, rejecting the initial Expo SDK 52 mobile configuration on device launch.
- **Decision:** Upgrade `src/RestaurantOrdering.Mobile` to Expo SDK 58 (`expo@^58.1.3`, `react@19.3.0`, `react-native@0.88.2`, aligned `expo-*` / `react-native-*` packages, TypeScript `~6.0.3`, `@types/react@~19.3.0`) and remove the obsolete `newArchEnabled` field from `app.json` per the SDK 58 schema.
- **Consequences:** Expo Go SDK 58 on Android/iOS loads the mobile client directly without compatibility mismatches; TypeScript strict checks (`tsc --noEmit`), `expo-doctor`, and Android bundle export remain verified.
