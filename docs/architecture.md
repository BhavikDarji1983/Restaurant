# Architecture
## Product
Multi-tenant restaurant SaaS: owners/admins use web; customers, staff, and kitchen use mobile; all clients share one ASP.NET Core API and PostgreSQL.

## Components
- React Web: tenant onboarding, branches, menus, QR/table administration, staff, orders, reports, settings.
- React Native/Expo: customer QR ordering, staff order operations, kitchen workflow.
- ASP.NET Core API: auth, tenant authorization, menu, QR resolution, customer sessions, cart validation, orders, payments, reports, notifications.
- Domain/Application/Infrastructure/API layers, organized pragmatically by feature.
- PostgreSQL durable state; SignalR live updates; replaceable payment, push, email, and image-storage adapters.

## Solution
`src/RestaurantOrdering.Domain`, `Application`, `Infrastructure`, `API`, `Web`, `Mobile`; tests in `tests/`; docs, database scripts, and deployment files in root folders.

## Modules
Identity/RBAC; tenants/restaurants/branches; areas/tables/QR tokens; menus/items/variants/modifiers; customer sessions/cart validation; orders/state history; kitchen/staff; payments/refunds; notifications/SignalR; reports; subscriptions (later); audit/health.

## Main Flow
Scan QR -> resolve secure token -> validate active restaurant/branch/table -> create/resume customer session -> load menu -> customer cart -> server recalculates price/availability/tax -> transactional order creation -> notify branch/kitchen -> customer tracks status.

## Order State
Pending -> Confirmed -> Preparing -> Ready -> Served -> Completed. Pending may become Rejected/Cancelled; other cancellation rules are configurable. Validate transitions server-side and record history.

## Payment
Server creates payment intent/order -> provider checkout -> signed webhook -> idempotently record transaction -> update payment/order state. Never trust frontend redirect as proof.

## Reliability & Security
PostgreSQL is source of truth. Use transactions, idempotency, authorized SignalR groups, reconnect state refresh, rate limits, high-entropy QR/order tokens, minimal public data, and tenant/branch checks. Consider an outbox for reliable event delivery.
