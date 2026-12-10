# PostgreSQL Schema Guidelines
Use PostgreSQL + EF Core + Npgsql, UUID IDs, UTC `timestamptz`, `numeric(18,2)` for money, foreign keys, unique/check constraints, indexes, and migrations. Avoid SQL Server-only syntax. Keep order-line snapshots so historical orders don't change with menu edits. JSONB is for flexible metadata, not core relational data.

## Tables
- Identity/Tenant: Tenants, Restaurants, RestaurantBranches, Users (ASP.NET Identity), Roles, UserRoles, BranchUserAssignments, RestaurantSettings.
- Table/QR: DiningAreas, RestaurantTables, QrCodeTokens, CustomerSessions.
- Menu: MenuCategories, MenuItems, MenuItemVariants, MenuItemModifierGroups, MenuItemModifiers, MenuItemAvailability.
- Order/Payment: Orders, OrderItems, OrderItemModifiers, OrderStatusHistory, Payments, PaymentTransactions, Refunds.
- Supporting: Coupons, Discounts, TaxConfigurations, Notifications, AuditLogs, SubscriptionPlans, TenantSubscriptions, optional OutboxMessages.

## Important fields/constraints
Orders include tenant/restaurant/branch/table/session, order number, status, payment status, currency, subtotal/tax/discount/service charge/total, notes, UTC timestamps. OrderItems store item name, unit price, modifiers, tax, quantity, and line total snapshots. QR token table stores token hash, table association, created/revoked/expiry timestamps. Customer session stores public token hash and lifecycle.

Index branch/date/status order queries, menu category/availability, table number per branch, QR token hash, payment provider IDs, and session token hashes. Add uniqueness for order numbering scope, QR tokens, idempotency keys, and provider transaction identifiers.

Tenant ownership must be consistently represented and checked. PostgreSQL RLS can be added as defense-in-depth only with safe tenant context and connection-pool handling. Provide repeatable development seed data, never production secrets.
