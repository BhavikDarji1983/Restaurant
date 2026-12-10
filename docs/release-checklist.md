# Release Checklist

Complete every item below before tagging a production release:

## 1. Automated Quality Gates
- [ ] Backend builds cleanly with zero warnings (`TreatWarningsAsErrors` enforced via `Directory.Build.props`): `dotnet build RestaurantOrdering.sln --configuration Release`
- [ ] All Domain unit tests and PostgreSQL API integration tests pass: `dotnet test RestaurantOrdering.sln --configuration Release --verbosity normal`
- [ ] React Web typechecks and builds cleanly: `cd src/RestaurantOrdering.Web && npm run build`
- [ ] Expo Mobile typechecks cleanly: `cd src/RestaurantOrdering.Mobile && npm run typecheck`

## 2. Database & Migration Verification
- [ ] Backup created and SHA-256 verified (`./scripts/backup-postgres.sh` or `.\scripts\backup-postgres.ps1`)
- [ ] Pending EF Core migrations verified idempotently against staging PostgreSQL (`dotnet-ef database update`)
- [ ] Restore drill verified against staging database

## 3. Security & Production Configuration
- [ ] `ASPNETCORE_ENVIRONMENT=Production`, `Swagger__Enabled=false`, `Seed__RunOnStartup=false`, `Seed__EnableDevSeed=false`
- [ ] `Jwt__SigningKey` rotated / verified >= 32 random chars from secret store
- [ ] `Cors__AllowedOrigins` locked to exact production web domain(s)
- [ ] Security headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`) and HSTS verified through TLS reverse proxy
- [ ] Rate limiting (`RateLimiting:Enabled = true`) verified with proxy `X-Forwarded-For`
- [ ] Razorpay `KeyId`, `KeySecret`, and `WebhookSecret` loaded from secrets manager if online checkout is enabled; test webhook signature verification in Razorpay dashboard

## 4. End-to-End Smoke Test
- [ ] `GET /health/live` -> `200 Healthy` and `GET /health/ready` -> `200 Healthy` (`postgresql`)
- [ ] Tenant onboarding -> create menu item -> generate table QR -> guest scan/cart validate/submit order
- [ ] Staff/Kitchen SignalR realtime update (`OrderCreated`, `OrderStatusChanged`, `OrderPaymentUpdated`)
- [ ] Cash collection + refund + report summary & CSV export (`GET /api/v1/tenants/{tenantId}/reports/orders/export`)
