# Agent Rules
Build a production-oriented QR restaurant ordering SaaS with React web, React Native/Expo mobile, ASP.NET Core Web API, and PostgreSQL. Web and mobile must use one API and one database.

## Stack
- C# / ASP.NET Core supported LTS, EF Core, Npgsql, ASP.NET Core Identity, JWT + refresh rotation, FluentValidation, Serilog, Swagger, SignalR.
- React + TypeScript + Vite, React Router, TanStack Query, React Hook Form, Zod.
- React Native + Expo + TypeScript, Expo Router, TanStack Query, SecureStore, Camera, Notifications.
- PostgreSQL, Docker Compose, GitHub Actions, xUnit, PostgreSQL integration tests.

## Rules
1. Inspect repository and existing code before changing anything.
2. Read all docs in `docs/` before implementation.
3. Follow phased work in `docs/implementation-plan.md`; don't generate disconnected modules in one pass.
4. Server is source of truth for prices, taxes, discounts, permissions, availability, payment state, and order transitions.
5. Never expose EF entities directly from APIs; use DTOs.
6. Enforce tenant, branch, role, and resource ownership server-side on every protected request.
7. Use async I/O, CancellationToken, transactions where required, validation, centralized errors, structured logging, health checks, and API versioning.
8. PostgreSQL is required; avoid SQL Server-specific syntax. Use migrations, UUIDs, UTC timestamps, numeric monetary types, constraints, and indexes.
9. Use idempotency for order submissions and payment/webhook processing.
10. SignalR/push are delivery channels, not persistence. Clients refresh state after reconnect.
11. No hardcoded secrets, fake APIs, placeholder business logic, nonfunctional buttons, or TODO-only accepted features.
12. Include loading, empty, error, success, and offline states; use accessible responsive UX.
13. After every task, build affected projects, run tests, fix errors, update docs/checklist, and report changed files and results.
14. Record major decisions in `docs/architecture-decisions.md`.
15. First inspect the repo, confirm architecture and plan, then implement Phase 1.

## Definition of Done
Database/migration, server validation/auth, API contract, real UI integration, relevant tests, successful build, error handling, and updated documentation must all exist before a feature is marked complete.
