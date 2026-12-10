# Implementation Plan
## Phase 0: Repository review
Inspect code/tooling, read docs, confirm MVP, architecture, dependencies, and risks. Do not overwrite existing work.

## Phase 1: Foundation
Create solution/projects, build settings, PostgreSQL + EF Core/Npgsql, migrations, Docker Compose, health checks, Serilog, Problem Details, Swagger, CI. Verify build and DB connection.

## Phase 2: Identity/Tenant
Identity, roles, tenant/branch assignments, JWT/refresh/logout, authorization policies, cross-tenant tests.

## Phase 3: Restaurant/QR
Onboarding, branches, areas, tables, secure QR generation/hash/revoke/export, QR resolve, customer session, token tests.

## Phase 4: Menu
Categories, items, variants, modifier groups, dietary/allergen data, availability, image-storage adapter, public menu APIs, tests.

## Phase 5: Customer Ordering
Typed clients, QR/deep link, menu/search, customization, cart, server price validation, guest session, web/mobile UX.

## Phase 6: Order Core
Idempotent submit, transactional order/lines/history, snapshots, state transitions, scoped retrieval, cancellation policy, integration tests.

## Phase 7: Staff/Kitchen
Web admin orders, staff mobile, kitchen workflow, authorized SignalR, reconnect/state refresh, tests.

## Phase 8: Payments
Provider abstraction, cash/manual support, configured Razorpay adapter, signature-verified idempotent webhook, transaction/refund foundations, sandbox documentation.

## Phase 9: Reports/Settings
Order/revenue metrics, branch/date filters, CSV export, tax/service charge/currency/hours, tenant branding, calculation tests.

## Phase 10: Hardening/Release
Security review, query/index tuning, all tests, Docker end-to-end, production config, backup/restore, deployment docs, README, release checklist.

## Per-task protocol
State goal/modules -> inspect files -> implement small cohesive change -> migration if needed -> tests -> build/run -> fix failures -> update docs/checklist -> report changed files, test outcomes, risks.

## MVP
Restaurant/branch, tables/QR, menu/modifiers, customer ordering, cart/order, staff/kitchen status, real-time updates, cash/manual payment and provider foundation, tenant isolation, PostgreSQL migrations, Docker local setup.

Later: online payment/refunds, push, subscription billing, loyalty/coupons, advanced analytics, inventory, localization, offline staff operations.

## Progress Checklist
- [x] **Phase 0: Repository review** — Inspected workspace/toolchain, read all `docs/`, confirmed MVP scope, layout, and risks.
- [x] **Phase 1: Foundation** — Created `RestaurantOrdering.sln`, `.NET 8` Clean Architecture projects, `AppDbContext` + `InitialFoundation` migration (`20261210051740_InitialFoundation` applied to local PostgreSQL 19 `restaurant_ordering`), Serilog + `X-Correlation-ID` + `ProblemDetails`, API versioning + Swagger, `/health/live` & `/health/ready` (`200 Healthy` verified against PostgreSQL), `Web` (Vite + TS + Router + TanStack Query) & `Mobile` (Expo + Router + TanStack Query), `docker-compose.yml`, GitHub Actions CI, unit tests (3/3 passing), and API integration tests (6/6 passing).
- [x] **Phase 2: Identity/Tenant** — Added ASP.NET Core Identity (`Users`, `Roles`, `UserRoles`, `BranchUserAssignments`, `RefreshTokens`), core tenant/restaurant/branch entities (`Tenants`, `Restaurants`, `RestaurantBranches`), EF Core migration `20261210075752_AddIdentityAndTenantScope` applied to PostgreSQL, short-lived JWT + SHA-256 hashed refresh-token rotation with reuse detection, `/api/v1/auth/*` & `/api/v1/tenants/*` endpoints, `AuthPolicies`, Web (`LoginPage`, `DashboardPage`, `AuthContext`) + Mobile (`login.tsx`, `SecureStore` session), domain/validator unit tests (9/9 passing), and PostgreSQL integration tests including cross-tenant/cross-branch isolation (8/8 passing).
- [x] **Phase 3: Restaurant/QR** — Added `RestaurantSettings`, `DiningAreas`, `RestaurantTables`, `QrCodeTokens`, `CustomerSessions` + EF Core migration `20261210085540_AddRestaurantsTablesQrAndSessions` applied to PostgreSQL (`18` tables), self-service onboarding (`POST /api/v1/onboarding/register`), restaurant/branch/settings & area/table CRUD (`RestaurantsController`, `TablesController`), SHA-256 hashed 256-bit QR token generation/revocation/`QRCoder` SVG export, public QR resolve & guest session lifecycle (`PublicQrSessionsController`), Web (`RegisterPage`, `TablesQrPage`, `ScanQrPage`), Mobile (`app/scan.tsx` with `expo-camera` + `SecureStore`), unit/validator tests (16/16 passing), and PostgreSQL integration tests (9/9 passing).
- [x] **Phase 4: Menu** — Added `MenuCategories`, `MenuItems`, `MenuItemVariants`, `MenuItemModifierGroups`, `MenuItemModifiers`, `MenuItemAvailability` + EF Core migration `20261210091849_AddMenuCatalogAndAvailability` applied to PostgreSQL (`24` tables), `IImageStorageService` / `LocalFileImageStorageService` + `/uploads` static serving, `MenuController`, `BranchMenuController`, `PublicMenuController`, Web (`MenuManagementPage`, `BranchAvailabilityPage`, guest menu in `ScanQrPage`), Mobile (`app/menu.tsx`), unit/validator tests (19/19 passing), and PostgreSQL integration tests (10/10 passing).
- [x] **Phase 5: Customer Ordering** — Added `OrderPricingCalculator` (away-from-zero rounding for line totals, service charge, and tax), `IGuestSessionResolver` (shared session/QR/table/branch/restaurant/tenant guard), `ICartValidationService` / `CartValidationService` + `POST /api/v1/public/cart/validate` (`PublicCartController`), Web customization modal (`ItemCustomizationModal`) + persistent `CartContext` + server-validated totals in `ScanQrPage`, Mobile (`useCartStore` Zustand store, `app/customize.tsx`, `app/cart.tsx`, deep link `token` in `app/scan.tsx`, `app/menu.tsx`), unit tests (22/22 passing), and PostgreSQL integration tests (11/11 passing).
- [x] **Phase 6: Order Core** — Added `Orders`, `OrderItems`, `OrderItemModifiers`, `OrderStatusHistory` + EF Core migration `20261210095610_AddOrdersAndStatusHistory` applied to PostgreSQL (`28` tables), `OrderStateMachine`, transactional `OrderService` with `(CustomerSessionId, IdempotencyKey)` + `RequestPayloadHash` idempotency, stock decrement, `PublicOrdersController` & `BranchOrdersController`, Web (`ScanQrPage` order submission, tracking & cancel) + Mobile (`app/cart.tsx` submit, `app/orders.tsx` tracking & cancel), unit tests (24/24 passing), and PostgreSQL integration tests (12/12 passing).
- [x] **Phase 7: Staff/Kitchen** — Added `IOrderRealtimeNotifier` / `OrderUpdatesHub` (`/hubs/orders` with server-side tenant/branch and guest-session group authorization, `?access_token=` JWT handshake, post-commit broadcasts), `GET .../orders/kitchen-queue`, Web (`BranchOrdersPage`, `KitchenDisplayPage`, `useOrderHub` with `onreconnected` state refresh, `ScanQrPage` live tracking), Mobile (`staff-orders.tsx`, `kitchen.tsx`, `useOrderHub.ts`, `orders.tsx` live tracking), unit tests (24/24 passing), and PostgreSQL + SignalR integration tests (13/13 passing).
- [x] **Phase 8: Payments** — Added `Payments`, `PaymentTransactions`, `Refunds` + EF Core migration `20261210105337_AddPaymentsTransactionsAndRefunds` applied to PostgreSQL (`31` tables), `IPaymentGateway` / `RazorpayPaymentGateway` (HTTP Basic Auth + constant-time HMAC-SHA256 webhook verification), `PaymentService` (idempotent guest intents, cash capture, manager/owner partial/full refunds, webhook deduplication, SignalR `OrderPaymentUpdated` broadcasts), `PublicPaymentsController` / `BranchPaymentsController` / `PaymentWebhooksController`, Web (`BranchPaymentsPage`, `BranchOrdersPage` cash collection, `ScanQrPage` guest payment), Mobile (`orders.tsx`, `staff-orders.tsx`), sandbox setup docs ([payments-razorpay-sandbox.md](docs/payments-razorpay-sandbox.md)), unit tests (27/27 passing), and PostgreSQL integration tests (14/14 passing).
- [x] **Phase 9: Reports/Settings** — Added `ReportMetricsCalculator`, `ReportingService`, `ReportsController` (`GET /api/v1/tenants/{tenantId}/reports/summary`, `GET .../reports/orders/export` with formula-injection protection), tenant branding (`Tenants` branding fields + logo upload via `IImageStorageService`), branch 7-day operating hours (`RestaurantBranches.OperatingHoursJson` `jsonb`), EF Core migration `20261210113419_AddTenantBrandingAndBranchHours` applied to PostgreSQL, Web (`ReportsPage`, `SettingsPage`, `DashboardPage`, `apiFetchBlob`), unit tests (29/29 passing), and PostgreSQL integration tests (15/15 passing).
- [x] **Phase 10: Hardening/Release** — Added `SecurityHeadersMiddleware` (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`), `UseForwardedHeaders()`, `UseHsts()`, IP-partitioned `FixedWindowRateLimiter` (`auth`, `public-ordering`, `webhook` policies returning RFC 7807 `429 ProblemDetails`), `appsettings.Production.json`, non-root API & multi-stage Web Nginx Dockerfiles + updated `docker-compose.yml` & `.env.example`, PostgreSQL `pg_dump`/`pg_restore` scripts (`scripts/`), [deployment-production.md](docs/deployment-production.md), [mobile-expo-notes.md](docs/mobile-expo-notes.md), [release-checklist.md](docs/release-checklist.md), [README.md](README.md), `ADR-015`, security hardening integration tests ([SecurityHardeningTests.cs](tests/RestaurantOrdering.API.IntegrationTests/SecurityHardeningTests.cs)), unit tests (29/29 passing), and PostgreSQL integration tests (18/18 passing). Note: Docker Compose runtime execution was skipped on host because the Docker CLI is not installed locally.
