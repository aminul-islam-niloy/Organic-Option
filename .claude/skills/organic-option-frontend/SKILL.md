---
name: organic-option-frontend
description: Standards for the Organic Option Angular 22 monorepo in the separate repository D:\Web Application\organic-option-web-apps (four separately built and deployed apps — customer, farmer, rider on Ionic 9 + Capacitor 9, admin on ng-zorro 22 — sharing api-services, application-core and application-share; responsive phone-to-desktop layout, Bootstrap grid, en/bn i18n, Keycloak through the API, FCM push). Use when creating or changing anything in organic-option-web-apps, wiring screens to the API, or planning frontend tasks in the tracker.
---

# Organic Option frontend — standards

Repository: `D:\Web Application\organic-option-web-apps` (own git repo, sibling of the backend repo `Organic-Option`).
Read first: `Organic-Option/docs/05-frontend-architecture.md` and the per-app business documents in
`Organic-Option/docs/04-business-logic/` (screens C*, F*, R*, A* with their API endpoints). Reference workspace:
`D:\Vonome Software and Systems\Web Applications\communitradet-web-apps` (`projects/application-core`,
`projects/vonome-identity` identity service + interceptor).

## Rules

- No subagents, no commits (owner rule). No deployment files unless asked.
- Apps `customer-app` (4201), `farmer-app` (4202), `rider-app` (4203), `admin-app` (4204): each has its own
  environments, build/serve target, `dist/<app>` output and deployment (runtime `env.json` override of `apiBaseUrl`).
  Shared code only in `projects/api-services` (generated, never edit), `projects/application-core`,
  `projects/application-share` (Ionic-only pieces in `application-share/ionic`, never imported by admin);
  imports via the `projects/*` tsconfig path.
- Standalone components, OnPush, signals for state, `rxResource` for loading data; feature folders
  `features/<feature>/{pages,components,services,models}`. Components never call HttpClient directly — use generated
  services (provided in the route/page `providers`) through small feature facades.
- `resource.value()` throws after a failed load and breaks every template that reads it: read through `valueOf(resource)`, or
  declare a resource that many places read with `safeResource(rxResource(…))` (both in application-core). Maps end with `removeMap(map)`.
- Responsive by design:
  - Mobile apps: `IonicShellComponent` — **no side menu**. A frosted-glass top bar (logo left, `[ooTopbarCenter]`
    centre, icon-only `actions` + bell + account hover menu right) floats over the page; ≥ 768 px adds the
    `[ooTopbarNav]` row of hover menus (`.oo-drop` / `.oo-drop-panel`, global — never reuse those class names in
    pages); phone (< 768 px) = compact bar + **bottom tab bar**; customer pages end with `<oo-site-footer />`; empty lists use `oo-empty-state` (SVG), never `nz-empty` directly (Android feel, Material Design mode). Page content goes
    in `<ion-content><div class="oo-container">` with Bootstrap `row`/`col-*` grids.
  - Admin: ng-zorro `nz-layout`; sider full on desktop, icon rail on tablet, hidden + toggle on phone.
  - Every navigation item and button shows **icon + label** (labels may hide on very small screens, keep `aria-label`).
- Ionic components for mobile shells/navigation/lists; ng-zorro for forms, tables, modals, uploads (all apps);
  Bootstrap 5 only for grid/utilities. ng-zorro 22 API: `nz-input-wrapper`/`nz-input-password` + `nzInputPrefix`,
  `NzDropdownModule`, icons registered with `provideNzIcons`. Ionic icons registered with `addIcons`.
- Auth: `IdentityService.login(user, pass)` → `AuthenticationService.login({ appType })`; session in
  `KeyValueStorage` (Capacitor Preferences: native on device, localStorage on web, prefixed per app); interceptor adds
  Bearer + `X-Locale`, one shared refresh on 401 then retry; silent refresh 5 min (max 20 % of lifetime) before expiry;
  every failure becomes `ApiError` (`userMessage` = API `errorMessage`, else `messageKey`).
- Enum values are snake_case strings; labels from `Lookup/Options` via `OptionSetService` / `optionLabel` pipe
  (cached per locale, reloaded on language change) — never hard-code enum labels.
- i18n: every visible text through ngx-translate keys in `application-core/i18n/{en,bn}.json` (bundled);
  language from `loginInfo.locale`, switched with `LocaleService` (profile sync via `Profile/Update` later).
  Money with `taka` pipe, dates with `appDate` (Asia/Dhaka), numbers with `localNumber` — Bangla digits in bn.
- Push: register the device (`Device/Register`, client-generated device id stored locally) after login; unregister on
  logout; handle `route` from the push data to navigate. (`PushNotificationService` asks for the
  permission from `oo-push-offer`, never by itself; `DeviceRegistrationService` talks to the API. Browser push needs a visible
  Chrome window, headless has none.)
- Realtime: SignalR `/hubs/notify` with `accessTokenFactory`; events `NotificationReceived`, `OfferCreated`,
  `OfferWithdrawn`, `OrderStatusChanged`, `RiderLocation` (`NotificationHubService`).
- Customer app is guest-first: shell guarded by `appRoleIfSignedInGuard`; pages needing an account show
  `oo-login-required` for guests; actions needing an account go to `/auth/login?reason=login_required&returnUrl=`.
  Location comes from `LocationService` (started in the app component), never from components calling Geolocation.
- Customer illustrations are SVG components in `customer-app/src/app/shared/art` (props, scenes, storefront) — add a
  new category's scene in `features/category/category-scenes.ts`, not as image files. Live delivery charges only
  through `liveDeliveryEstimate` / `DeliveryEstimateStore` (the API counts; the
  checkout quote is final).
- Prettier never touches `projects/api-services` (`.prettierignore`); use `npm run format`.
- Keep `useDefineForClassFields: false` (tsconfig) and `"sideEffects": false` (package.json) — the first keeps NSwag
  request fields, the second keeps bundles small with barrel imports.
- After backend changes a Debug build of the WebApi regenerates `api-services`; fix TypeScript errors before finishing.

## Before you finish

`npm run build:all` (or `npx ng build <app>` for every app touched), `npm test`, start the touched apps against the
API and check them on a phone-sized and a desktop-sized viewport, update `Organic-Option/docs/TASK_TRACKER.md` (FE-xxx).
