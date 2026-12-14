# Production Deployment Guide

## Topology
- **Reverse Proxy / TLS Termination:** Terminate HTTPS (`443`) at Nginx, Caddy, AWS ALB, or Cloudflare, forwarding `X-Forwarded-For` and `X-Forwarded-Proto` plus WebSocket upgrades (`Connection: Upgrade`, `Upgrade: websocket`) for `/hubs/orders`.
- **ASP.NET Core API (`src/RestaurantOrdering.API`):** Stateless REST + SignalR container listening on port `8080`, running as non-root `$APP_UID` with persistent `/app/uploads` volume (or cloud object storage adapter replacing `LocalFileImageStorageService`).
- **React Web (`src/RestaurantOrdering.Web`):** Static Vite bundle served by `nginx:1.27-alpine` with SPA history fallback and `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy` headers.
- **PostgreSQL 16+:** Primary persistent store for all tenant, menu, QR, session, order, payment, and reporting data.

## Required Production Secrets & Configuration
Never commit secrets to git. Provide via secret manager / environment variables:
- `ConnectionStrings__DefaultConnection`: PostgreSQL connection string (`SslMode=Require` in managed cloud DBs).
- `Jwt__SigningKey`: Cryptographically random 32+ character signing key (`openssl rand -base64 48`).
- `Cors__AllowedOrigins__0`: Exact origin of the Web frontend (`https://app.example.com`).
- `Qr__WebScanBaseUrl`: Canonical customer QR base URL (`https://app.example.com`).
- `Payments__Razorpay__Enabled`, `KeyId`, `KeySecret`, `WebhookSecret`: Live Razorpay credentials when online card/UPI checkout is enabled.
- Ensure `ASPNETCORE_ENVIRONMENT=Production`, `Swagger__Enabled=false`, and `Seed__RunOnStartup=false` (`appsettings.Production.json` defaults these safely).

## Database Migrations & Startup
Prefer running EF Core migrations as an explicit deployment step before rolling new API instances:

```bash
dotnet tool restore
dotnet tool run dotnet-ef database update \
  --project src/RestaurantOrdering.Infrastructure \
  --startup-project src/RestaurantOrdering.API
```

For single-node Docker Compose bring-up, `Database__ApplyMigrationsOnStartup=true` runs pending migrations cleanly on startup.

## Scaling & SignalR Note
When scaling horizontally past one API replica, configure SignalR with a Redis backplane (`AddStackExchangeRedis`) or Azure SignalR Service and switch `ImageStorage:Provider` from `Local` to `AzureBlob` (`ImageStorage__Provider=AzureBlob`, `ImageStorage__AzureBlob__ConnectionString`, `ImageStorage__AzureBlob__ContainerName`, optional `ImageStorage__AzureBlob__PublicBaseUrl`). CI validates `AzureBlobImageStorageService` end-to-end against `floci/floci-az` in `.github/workflows/ci.yml`.

## Health Probes & Rate Limiting
- **Liveness:** `GET /health/live` (process health, zero DB dependency)
- **Readiness:** `GET /health/ready` (verifies PostgreSQL connectivity via Npgsql)
- **Rate Limits (`RateLimiting` section):** Partitioned by client IP (`ForwardedHeaders` enabled) across `auth`, `public-ordering`, and `webhook` policies, returning RFC 7807 `429 TooManyRequests` with `Retry-After`.

## Backup & Restore Runbook
- **Backup (Linux/macOS):** `./scripts/backup-postgres.sh` (creates timestamped custom-format `.dump` + `.sha256`)
- **Backup (Windows):** `.\scripts\backup-postgres.ps1`
- **Restore (Linux/macOS):** `./scripts/restore-postgres.sh backups/<file>.dump`
- **Restore (Windows):** `.\scripts\restore-postgres.ps1 -BackupFile backups\<file>.dump`

Run periodic restore drills against a staging PostgreSQL instance before every production release.
