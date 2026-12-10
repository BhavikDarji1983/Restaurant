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
