---
name: organic-option-frontend
description: Standards for the Organic Option Angular monorepo (four separately built apps — customer, farmer, rider on Ionic + Capacitor, admin on ng-zorro — sharing api-services, application-core and application-share; Bootstrap grid, en/bn i18n, Keycloak through the API, FCM push). Use when creating or changing anything under frontend/, wiring screens to the API, or planning frontend tasks in the tracker.
---

# Organic Option frontend — standards

Read first: `docs/05-frontend-architecture.md` and the per-app business documents in `docs/04-business-logic/`
(screens C*, F*, R*, A* with their API endpoints). Reference workspace:
`D:\Vonome Software and Systems\Web Applications\communitradet-web-apps` (`projects/application-core`,
`projects/vonome-identity` identity service + interceptor).

## Rules

- No subagents, no commits (owner rule).
- One Angular CLI workspace in `frontend/`; apps `customer-app` (4201), `farmer-app` (4202), `rider-app` (4203),
  `admin-app` (4204) each with own build/serve targets; shared code only in `projects/api-services` (generated, never
  edit), `projects/application-core`, `projects/application-share`; imports via the `projects/*` tsconfig path.
- Standalone components, signals for local state, feature folders `features/<feature>/{pages,components,services,models}`.
  Components never call HttpClient directly — use generated services through small feature facades.
- Ionic components for mobile shells/navigation in the three mobile apps; ng-zorro for forms, tables, modals, uploads;
  Bootstrap 5 only for grid/utilities. Admin app is desktop web (ng-zorro layout, no Ionic).
- Auth: `IdentityService.login(user, pass)` → `AuthenticationService.login({ appType })`; tokens in `TokenStorage`
  (Capacitor Preferences on device); interceptor adds Bearer + single refresh on 401; refresh 5 min before expiry.
- Enum values are snake_case strings; dropdown labels come from `Lookup/Options` (cached per locale) — never hard-code
  enum labels.
- i18n: every visible text through ngx-translate keys in `application-core/i18n/{en,bn}.json`; language from
  `loginInfo.locale`, changed through `Profile/Update`. Bangla-capable font.
- Push: register the device (`Device/Register`, client-generated device id stored locally) after login; unregister on
  logout; handle `route` from the push data to navigate.
- Realtime: SignalR `/hubs/notify` with `accessTokenFactory`; events `NotificationReceived`, `OfferCreated`,
  `OfferWithdrawn`, `OrderStatusChanged`, `RiderLocation`.
- Regenerate `api-services` after backend changes (NSwag) and fix TypeScript errors before finishing.

## Before you finish

`npx ng build <app>` for every app you touched, run the unit tests, update `docs/TASK_TRACKER.md` (FE-xxx).
