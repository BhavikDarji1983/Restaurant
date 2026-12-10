# Payments & Razorpay Sandbox Setup

## Overview
All payment amounts, state transitions, and webhook verifications are enforced server-side in PostgreSQL (`Payments`, `PaymentTransactions`, `Refunds`). Client checkout callbacks or redirects are never trusted as proof of payment.

## Supported Flows
1. **Cash / Counter Payment**
   - Guests can request `Cash` payment from table checkout (`POST /api/v1/public/orders/{orderId}/payments` with `Idempotency-Key` + `X-Guest-Session-Token`).
   - Branch staff collect payment and mark it captured (`POST /api/v1/tenants/{tenantId}/branches/{branchId}/orders/{orderId}/payments/cash`), which transitions `Order.PaymentStatus` to `Paid` and broadcasts `OrderPaymentUpdated` over SignalR.
2. **Razorpay Online Checkout**
   - Server creates a Razorpay order via `IPaymentGateway` (`RazorpayPaymentGateway`) using HTTP Basic Auth (`Payments:Razorpay:KeyId` / `KeySecret`).
   - Only the **public** `KeyId` and server-created `ProviderOrderId` are returned to the client; `KeySecret` and `WebhookSecret` never leave the backend.
   - If Razorpay is disabled or unconfigured, online payment requests fail explicitly (`422 UnprocessableEntity`, `razorpay_not_configured`) instead of simulating fake payment success.
3. **Signed Idempotent Webhook**
   - Endpoint: `POST /api/v1/webhooks/payments/razorpay`
   - Reads the raw UTF-8 request body and verifies HMAC-SHA256 `X-Razorpay-Signature` against `Payments:Razorpay:WebhookSecret` using constant-time comparison (`CryptographicOperations.FixedTimeEquals`).
   - Deduplicates retries via `X-Razorpay-Event-Id` (or SHA-256 payload fallback) backed by a PostgreSQL unique index on `("Provider", "ProviderEventId")` in `PaymentTransactions`.
   - Verifies captured webhook `amount` and `currency` against the stored `Payment` before marking `Order.PaymentStatus = Paid`.
4. **Refunds**
   - Restricted to `BranchManager`, `TenantOwner`, or `PlatformAdmin` (`POST /api/v1/tenants/{tenantId}/branches/{branchId}/payments/{paymentId}/refund`).
   - Enforces cumulative refund balance <= captured amount (`PartiallyRefunded` -> `Refunded`) and calls Razorpay Refund API for online payments.

## Local Sandbox Configuration (Never Commit Secrets)
Configure Razorpay test-mode keys using ASP.NET Core User Secrets or environment variables:

```powershell
dotnet user-secrets --project src/RestaurantOrdering.API set "Payments:Razorpay:Enabled" "true"
dotnet user-secrets --project src/RestaurantOrdering.API set "Payments:Razorpay:KeyId" "rzp_test_..."
dotnet user-secrets --project src/RestaurantOrdering.API set "Payments:Razorpay:KeySecret" "<test_key_secret>"
dotnet user-secrets --project src/RestaurantOrdering.API set "Payments:Razorpay:WebhookSecret" "<test_webhook_secret>"
```

## Testing Signed Webhooks Locally
1. Create an online payment intent for a placed order and note `providerOrderId` (e.g., `order_...`).
2. Compute lowercase hex HMAC-SHA256 of the raw JSON payload using your `WebhookSecret` and send it in `X-Razorpay-Signature` alongside a unique `X-Razorpay-Event-Id` header to `/api/v1/webhooks/payments/razorpay`.
3. Re-sending the same `X-Razorpay-Event-Id` returns `200 OK` with `alreadyProcessed: true` without creating duplicate ledger rows.
