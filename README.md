# RestaurantOrdering SaaS

Multi-tenant QR restaurant ordering SaaS built with:
- **Backend:** ASP.NET Core 8 Web API, EF Core + Npgsql, PostgreSQL, Serilog, FluentValidation, Swagger/OpenAPI, API Versioning
- **Web:** React + TypeScript + Vite, React Router, TanStack Query, React Hook Form, Zod
- **Mobile:** React Native + Expo + TypeScript, Expo Router, TanStack Query, Zustand, Expo Camera, SecureStore, Notifications

## Repository Layout
- `src/RestaurantOrdering.Domain` — Domain base types and business rule invariants
- `src/RestaurantOrdering.Application` — Use cases, DTOs, validators, application exceptions
- `src/RestaurantOrdering.Infrastructure` — EF Core `AppDbContext`, PostgreSQL migrations, health checks
- `src/RestaurantOrdering.API` — Versioned HTTP API, Problem Details, Serilog, Swagger
- `src/RestaurantOrdering.Web` — React web portal and customer ordering client
- `src/RestaurantOrdering.Mobile` — Expo mobile app (customer, staff, kitchen)
- `tests/` — Domain unit tests and API integration tests
- `docs/` — Architecture, rules, schema, ADRs, and phased implementation plan

## Local Setup
1. Copy `.env.example` to `.env` and set `POSTGRES_PASSWORD`.
2. Start PostgreSQL + API via Docker Compose:
   ```bash
   docker compose up --build -d
   ```
3. Or run PostgreSQL locally and apply EF Core migrations:
   ```bash
   dotnet tool restore
   dotnet tool run dotnet-ef database update --project src/RestaurantOrdering.Infrastructure --startup-project src/RestaurantOrdering.API
   ```
4. Run Web (`src/RestaurantOrdering.Web`):
   ```bash
   npm install
   npm run dev
   ```
5. Run Mobile (`src/RestaurantOrdering.Mobile`):
   ```bash
   npm install
   npm run typecheck
   npm start
   ```
