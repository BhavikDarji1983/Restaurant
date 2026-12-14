# RestaurantOrdering SaaS

Multi-tenant QR restaurant ordering SaaS sharing one versioned ASP.NET Core 8 Web API and PostgreSQL database across React Web and React Native/Expo Mobile:
- **Backend:** ASP.NET Core 8 LTS, EF Core + Npgsql (PostgreSQL), ASP.NET Core Identity + JWT refresh rotation, FluentValidation, SignalR, Serilog, Swagger/OpenAPI, API Versioning, Fixed-Window Rate Limiting
- **Web:** React + TypeScript + Vite, React Router, TanStack Query, `@microsoft/signalr`
- **Mobile:** React Native + Expo + TypeScript, Expo Router, TanStack Query, Zustand, Expo Camera, SecureStore, Notifications, `@microsoft/signalr`

## Implemented Capabilities (Phases 0–10)
- **Tenant & RBAC:** Self-service restaurant onboarding, tenant/branch scoping (`PlatformAdmin`, `TenantOwner`, `BranchManager`, `Staff`, `KitchenStaff`), SHA-256 refresh-token rotation with reuse detection.
- **Tables & Secure QR:** Dining areas, tables, SHA-256 hashed 256-bit QR tokens (`QRCoder` SVG export & rotation), guest session validation.
- **Menu & Availability:** Categories, items, variants, modifier groups, dietary/allergen tags, branch-level availability/daily stock/price overrides, local image storage adapter (`/uploads`).
- **Customer Ordering & Real-Time Kitchen:** Server-authoritative cart pricing, idempotent transactional order submission (`Orders`, `OrderItems`, `OrderItemModifiers`, `OrderStatusHistory`), role-gated status transitions, KDS timers, authorized `/hubs/orders` SignalR updates with reconnect refresh.
- **Payments & Refunds:** Pluggable `IPaymentGateway`, Cash / Counter collection, configured Razorpay adapter (`RazorpayPaymentGateway`), HMAC-SHA256 signed & PostgreSQL-deduplicated webhooks, partial/full refunds.
- **Reports, Branding & Settings:** Branch/date-filtered revenue/tax/refund summaries, CSV export with formula-injection protection, tax/service-charge/currency/QR settings, 7-day branch operating hours, tenant branding & logo upload.
- **Hardening & Operations:** HTTP security headers, IP-partitioned rate limiting (`429 ProblemDetails`), forwarded headers, non-root Dockerfiles, PostgreSQL backup/restore scripts, and production runbooks.

## Repository Layout
- `src/RestaurantOrdering.Domain` — Entities, value calculators (`OrderPricingCalculator`, `ReportMetricsCalculator`), state machines, domain exceptions
- `src/RestaurantOrdering.Application` — Use case contracts, DTOs, FluentValidation validators, policies
- `src/RestaurantOrdering.Infrastructure` — EF Core `AppDbContext`, Npgsql migrations, payment/storage adapters, services, health checks
- `src/RestaurantOrdering.API` — Versioned HTTP API (`/api/v1/*`), SignalR hub (`/hubs/orders`), security headers, rate limiting, Problem Details
- `src/RestaurantOrdering.Web` — Staff/Owner admin portal & mobile-first guest QR ordering web client
- `src/RestaurantOrdering.Mobile` — Expo React Native app for guests (`scan`, `menu`, `customize`, `cart`, `orders`), staff (`staff-orders`), and kitchen (`kitchen`)
- `tests/RestaurantOrdering.Domain.UnitTests` — Domain and validator unit tests
- `tests/RestaurantOrdering.API.IntegrationTests` — End-to-end PostgreSQL, SignalR, payment webhook, reporting, and security hardening integration tests
- `scripts/` — PostgreSQL `pg_dump` / `pg_restore` backup and restore scripts (`.ps1` / `.sh`)
- `docs/` — Architecture, ADRs, implementation plan, Razorpay sandbox guide, Expo notes, deployment runbook, release checklist

## Quick Start
1. Copy `.env.example` to `.env` and set `POSTGRES_PASSWORD` and `JWT_SIGNING_KEY` (min 32 chars).
2. **Docker Compose (PostgreSQL + API + Web, plus optional `floci-az` Azure emulator):**
   ```bash
   docker compose up --build -d
   # Optional local Azure Blob Storage emulator (floci-az on port 4577):
   docker compose --profile azure-emulator up -d
   ```
3. **Or run directly on host against PostgreSQL:**
   ```powershell
   dotnet user-secrets --project src/RestaurantOrdering.API set "ConnectionStrings:DefaultConnection" "Host=127.0.0.1;Port=5432;Database=restaurant_ordering;Username=postgres;Password=<your_password>"
   dotnet user-secrets --project src/RestaurantOrdering.API set "Jwt:SigningKey" "<secure-32+-char-key>"
   dotnet tool restore
   dotnet tool run dotnet-ef database update --project src/RestaurantOrdering.Infrastructure --startup-project src/RestaurantOrdering.API
   dotnet run --project src/RestaurantOrdering.API
   ```
4. **Web (`src/RestaurantOrdering.Web`):**
   ```powershell
   npm install
   npm run build
   npm run dev
   ```
5. **Mobile (`src/RestaurantOrdering.Mobile`):**
   ```powershell
   npm install
   npm run typecheck
   npm start
   ```
6. **Tests:**
   ```powershell
   dotnet test RestaurantOrdering.sln --verbosity normal
   ```

## Documentation Index
- [Implementation Plan](docs/implementation-plan.md)
- [Architecture Overview](docs/architecture.md)
- [Architecture Decision Records](docs/architecture-decisions.md)
- [Razorpay Sandbox Setup](docs/payments-razorpay-sandbox.md)
- [Production Deployment Guide](docs/deployment-production.md)
- [Expo Mobile Notes](docs/mobile-expo-notes.md)
- [Release Checklist](docs/release-checklist.md)
