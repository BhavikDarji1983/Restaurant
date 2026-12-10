# React Web Rules
Use React + TypeScript + Vite, React Router, TanStack Query for server state, React Hook Form + Zod, typed API client, and one UI component system.

Organize by features: auth, dashboard, restaurants/branches, tables/QR, menu, orders, kitchen, staff, payments, reports, settings. Keep shared components, types, hooks, design tokens, and API client separate.

- Strict TypeScript; avoid `any`.
- Central API client handles auth, request IDs, and consistent errors.
- Route guards are UX only; API enforces security.
- Never expose secrets or trust client-side roles/prices.
- Include accessible validation, loading/skeleton, empty, error/retry, success states.
- Paginate large data; debounce search; avoid giant components.
- No fake data in completed features; no nonfunctional controls.
- Customer ordering is mobile-first with menu search, category browsing, clear dietary/allergen labels, customization, persistent cart context, server-confirmed totals, checkout, and secure order tracking.
- Admin portal includes responsive navigation, CRUD, search/filter/sort/pagination, reports, confirmation for destructive actions, and role-aware navigation.
