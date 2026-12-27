# 02 — Authentication & authorization (Keycloak)

Same model as Communitrader Core: **Keycloak is the identity provider; the Web API mediates login,
registration and token refresh; every API call carries a Keycloak access token that the API validates.**
The Angular apps never redirect to the Keycloak login page, which keeps one native-looking login screen in the
four apps and inside Capacitor.

## 1. Keycloak setup (same layout as the reference)

| Item | Value (dev) | Reference equivalent |
|---|---|---|
| Realm | `organic-option-dev` (`organic-option-stg`, `organic-option` for staging/prod) | `communitrader-dev` |
| Sign-in client: web | `organic-option-api`: customer, farmer and rider app in a browser, **7 days**; confidential, **Direct access grants ON**, Standard flow OFF, secret → `Keycloak:ClientSecret` | `communitrader-api` |
| Sign-in client: phone | `organic-option-mobile`: the same apps installed on a phone, **30 days**; secret → `Keycloak:MobileClientSecret` | — |
| Sign-in client: admin | `organic-option-admin`: admin app, **12 hours** (staff sign in every working day); secret → `Keycloak:StaffClientSecret` | — |
| Admin client | `backend-admin`: confidential, **Service accounts ON**, service-account roles `realm-management: manage-users, view-users, query-users`, secret → `Keycloak:AdminSecret` | `backend-admin` |
| Realm roles | `customer`, `farmer`, `rider`, `support`, `admin`, `super-admin` | role/user-type in DB |
| Default role | `customer` is **not** a default role; the API assigns roles explicitly at registration | — |
| Protocol mappers (client scope `organic-option-api-scope`, added to `organic-option-api`) | `realm roles` → claim `roles` (multivalued, access token); audience mapper → `organic-option-api` | `RoleClaimType = "roles"` |
| Login settings | Login with email ON, duplicate emails OFF, verify email ON, brute-force detection ON | same |
| Token lifetimes | access 15 min; sign-in time per client (owner, 2026-12-25), see 4.2. The realm holds the longest one (30 days), a client can only be shorter | reference frontend refreshes 5 min before expiry |
| Roles per client | `scopeMappings`: web and phone tokens carry only `customer`, `farmer`, `rider`; admin tokens only `support`, `admin`, `super-admin`. A long customer session therefore never opens the admin API | — |
| Email | Not used for user mail: verification and reset e-mails are sent by the API (Mailtrap sandbox in dev) | Communitrader custom verification e-mail |
| Languages | Realm `supportedLocales = [en, bn]` only for the `locale` attribute; **no custom theme** (official image). All user-facing language is handled by the API and apps (section 6) | — |
| User profile | Declarative profile; `phone_number` declared, `unmanagedAttributePolicy = ADMIN_EDIT` (Keycloak 24+ drops undeclared attributes) | CodePack Studio |
| Version | Keycloak **26.4**, local port 8180 | CodePack Studio |

The realm is generated, not hand-edited (CodePack Studio approach): `python realm/build_realm.py` (separate repo `D:\Web Application\keycloak`) writes
`realm/organic-option-dev-realm.json` (clients, roles, mappers, user profile, locales, a first `super-admin`).
Local run (2026-12-04): official Keycloak 26.4 image in production mode via `docker-compose.yml` in `D:\Web Application\keycloak` (port 8180,
data in the local PostgreSQL database `OrganicOption_Keycloak`). Production realm `organic-option`:
`python realm/build_realm.py organic-option` (placeholders only, committed) →
`python realm/render_realm.py organic-option .env` (fills secrets into a git-ignored
`*.local.json`, because Keycloak does not substitute placeholders in user credentials) → `docker compose up`.
`organic-option-dev` is still available for a separate dev realm.

A realm that already runs is brought up to date (roles, sign-in times, clients) with
`python realm/sync_realm.py .env [http://localhost:8180]`; users and existing secrets stay as they are.

## 2. API configuration (same keys as the reference)

```jsonc
"Keycloak": {
  "Authority": "http://localhost:8180/realms/organic-option",
  "AdminUrl": "http://localhost:8180",
  "Realm": "organic-option",
  "ClientId": "organic-option-api",
  "ClientSecret": "<user-secrets>",
  "MobileClientId": "organic-option-mobile",
  "MobileClientSecret": "<user-secrets>",
  "StaffClientId": "organic-option-admin",
  "StaffClientSecret": "<user-secrets>",
  "CodeClientId": "organic-option-code",          // sign-in with a code by SMS, web (7 days)
  "CodeClientSecret": "<user-secrets>",
  "CodeMobileClientId": "organic-option-code-mobile", // the same in the phone apps (30 days)
  "CodeMobileClientSecret": "<user-secrets>",
  "AdminClientId": "backend-admin",
  "AdminSecret": "<user-secrets>",
  "ApiBaseUrl": "https://localhost:5002",
  "AngularBaseUrl": "http://localhost:4201",
  "PostVerificationRedirectUrl": "http://localhost:4201/auth/login",
  "RequireHttpsMetadata": false,
  "ValidateAudience": false,
  "Audience": "organic-option-api"
},
"Jwt": { "Secret": "<user-secrets>", "Issuer": "organic-option-backend", "Audience": "organic-option-api" }
```

JWT bearer validation (`Program.cs → AddKeycloakAuthentication`), mirroring the reference `ConfigureAuthService`:

- `JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear()` so claim names stay `sub`, `roles`, `email`.
- `Authority = Keycloak:Authority`, `RequireHttpsMetadata` from config (true outside development).
- `ValidateIssuer = true`, `ValidIssuers = [Keycloak:Authority, Jwt:Issuer]`.
- `ValidateAudience = Keycloak:ValidateAudience` (false by default, like the reference).
- `NameClaimType = "preferred_username"`, `RoleClaimType = "roles"`, `ClockSkew = TimeSpan.Zero`.
- `OnAuthenticationFailed`: expired token → response header `IS_TOKEN_EXPIRED: true`.
- `OnMessageReceived`: for `/hubs/notify`, read the token from the `access_token` query string.
- `KeycloakRolesClaimsTransformation` also copies `realm_access.roles` into `roles` claims, so the API works
  even if the realm-roles mapper is missing.

## 3. Roles, apps and policies

| Realm role | App | Policy / attribute | Notes |
|---|---|---|---|
| `customer` | customer-app | `[AuthorizeCustomer]` | Given at customer registration |
| `farmer` | farmer-app | `[AuthorizeFarmer]` | Given at farmer registration; selling needs an **approved** `FarmerProfile` (checked in handlers) |
| `rider` | rider-app | `[AuthorizeRider]` | Given at rider registration; receiving offers needs an **approved** `RiderProfile` |
| `support` | admin-app | `[AuthorizeSupport]` (support, admin or super-admin) | Customer service: help requests and feedback only (BR-83). A realm made before 2026-12-23 gets the role with `python realm/sync_roles.py` (Keycloak repo) |
| `admin` | admin-app | `[AuthorizeAdmin]` (admin or super-admin) | Created by a super-admin only |
| `super-admin` | admin-app | `[AuthorizeSuperAdmin]` | Seeded; manages admins and platform settings |

A single person may hold several roles (for example a farmer who also buys as a customer). The same
Keycloak account then signs into several apps.

Every API request is also checked in the handler for **ownership** (shop belongs to the current farmer,
delivery belongs to the current rider, order belongs to the current customer) and **profile status**
(`UserProfile.Status == Active`; farmer/rider verification approved where required).

## 4. Flows

### 4.1 Login (all apps): `POST /api/Authentication/Login` (anonymous, `PolicyAuth`)

```
App → API   { userName, password, appType: Customer|Farmer|Rider|Admin, platform: web|android|ios }
API → KC    password grant with the client of the app (admin → organic-option-admin, android/ios → organic-option-mobile,
            else organic-option-api), scope "openid profile email"
API         email_verified must be true, else 401 "Please verify your email address"
API         token roles must contain the role for appType, else 403 "This account is not registered for the <app> app"
API         load/create UserProfile (Id = sub), status must be Active, write UserLoginLog
API → App   { access_token, refresh_token, expires_in, loginInfo { userId, email, fullName, roles[], appType,
              profileStatus, farmerStatus?, riderStatus?, avatarUrl } }
```

The Angular `IdentityService` stores tokens (Capacitor Preferences on mobile, localStorage on web), adds
`Authorization: Bearer` in an interceptor, refreshes 5 minutes before expiry and on a 401 (single in-flight
refresh) — the same behaviour as the reference `identity.service.ts` / `identity.interceptor.ts`. A refresh that
cannot reach the API is tried again after 15 seconds; only a refused one ends the session.

**Idle log-out** (`IdleLogoutService`, FE-003b) is **off in all apps** since 2026-12-25, because the sign-in times above
decide. It can be switched on for one app with `provideOrganicCore(environment, { idleLogout: { minutes: 30 } })`: a dialog
asks one minute before, the login page says why and returns to the same page, a rider on shift is never logged out.

### 4.2 Refresh / logout

| App | Signed in for | Ends earlier when |
|---|---|---|
| Customer, farmer, rider in a browser | 7 days | log out, new password on another device, account suspended, role taken away |
| The same apps installed on a phone | 30 days | same |
| Admin | 12 hours, so once every working day | same |

The time counts from the sign-in; using the app does not make it longer.

- `POST /api/Authentication/RefreshToken { refreshToken }` → Keycloak `refresh_token` grant → new token pair. The API takes the
  client from the token (`azp`). The token must still have the role of the app, else 403 and the app asks to sign in.
- `POST /api/Authentication/Logout { refreshToken }` → Keycloak logout endpoint revokes the session. Also sent when the
  sign-in time is over, so push messages to that device stop.

### 4.3 Registration (per app): `POST /api/Authentication/Register` (anonymous, `PolicyAuth`)

```
App → API   { firstName, lastName, email, phoneNumber, password, appType }
API         appType Admin is rejected (admins are created by a super-admin)
API         email must not exist in UserProfiles (case-insensitive)
API → KC    admin token (client credentials, backend-admin + AdminSecret)
API → KC    POST /admin/realms/{realm}/users  { username=email, email, firstName, lastName, enabled, emailVerified=false, credentials }
API → KC    assign realm role (customer | farmer | rider)
API         insert UserProfile (Id = Keycloak user id, Roles flags)
            farmer → FarmerProfile(VerificationStatus = Pending); rider → RiderProfile(VerificationStatus = Pending)
API         e-mail with a one-time link {app}/auth/verify-email?token=… in the user's language (identity.UserActionTokens)
App → API   POST /api/Authentication/VerifyEmail { token }  → API → KC PUT /users/{id} { emailVerified: true }
on any failure after the Keycloak user exists → DELETE the Keycloak user (compensation, like the reference)
```

### 4.4 Adding a role to an existing account ("become a farmer/rider")

`POST /api/Onboarding/Apply { appType: Farmer|Rider, ...profile fields }` (authenticated): creates the
pending profile and assigns the Keycloak role. The account then signs into the farmer/rider app and sees
"verification pending" until an admin approves.

### 4.5 Password

- Forgot password: `POST /api/Authentication/ForgotPassword { email }` (`PolicyAuthCode`) → the API e-mails a one-time
  link `{app}/auth/reset-password?token=…` (30 min) in the user's language; the app calls
  `POST /api/Authentication/ResetPassword { token, newPassword }` → Keycloak `reset-password` admin call. The response
  is the same whether or not the e-mail exists.
- Change password (logged in): `POST /api/Authentication/ChangePassword { currentPassword, newPassword }` →
  verify the current password with a password grant, then `PUT /users/{id}/reset-password`. This device stays signed in,
  every other session ends. After "forgot password" all sessions end.
- Resend verification: `POST /api/Authentication/ResendVerification { email }` (`PolicyAuthCode`).
- Pages in every app (`AccountLinkPageComponent`, FE-131): `/auth/verify-email?token=`, `/auth/reset-password?token=` (also
  the invitation of staff, farmers and riders), `/auth/forgot-password`, `/auth/resend-mail`. The login page always links to
  "Forgot password?"; "No confirmation mail?" appears after registering and after a refused sign-in. When the API adds a new
  link to a mail, the page must be in `ACCOUNT_LINK_ROUTES` (Ionic apps) and in the routes of the admin app.

### 4.6 Phone number and code by SMS (BR-130)

For customers, farmers and riders. The admin app does not offer it and the API refuses it there. All calls are in the controller `Authentication`.

| Step | Call | Answer |
|---|---|---|
| Is it switched on? | `GET Options` | `{ phone }`: the setting `SignIn.PhoneEnabled` and an SMS provider |
| Send a code | `POST SendCode { phoneNumber, purpose, appType }` | seconds until a new code may be asked for; the same answer for unknown numbers when the password was forgotten |
| Sign in | `POST SignInWithCode { phoneNumber, code, appType, platform }` | a session, or, for a new number, a key that is good for 15 minutes |
| New account | `POST RegisterWithPhone { key, firstName, lastName, email?, password?, appType, platform }` | a session |
| Forgotten password | `POST ResetPasswordWithCode { phoneNumber, code, newPassword }` | all other sessions end |

- The API checks the code itself (`identity.PhoneCodes`, only a hash). After that it needs a Keycloak session for a person without a password: the
  clients `organic-option-code` and `organic-option-code-mobile` may ask for a token with the user name alone (`sync_realm.py` gives them a
  sign-in without a password). Their secrets are only in the API, so nobody else can use them. They carry the same roles and times as the clients of 4.2.
- An account made with a number has the user name `p-<random number>` in Keycloak, so a new phone number changes nothing there.
- In the account page: `Profile/SendNumberCode`, `Profile/ConfirmNumber` (confirm or change the number) and `Profile/SetEmail` (link to confirm it).
- Login with e-mail **or** number and password: `POST Login` takes both in `userName`; the number must be confirmed.
- Limits: see BR-130, and 30 calls a minute for one address (`RateLimiting:Auth:PermitLimit`).

### 4.7 Admin user management (admin-app)

Create admin (super-admin only), suspend/activate (Keycloak `enabled=false` + `UserProfile.Status`), assign or
remove app roles, force logout (`POST /users/{id}/logout`), reset password email.

### 4.8 Google sign-in (phase 2)

Keycloak identity brokering with Google (`kc_idp_hint=google`) through the backend callback flow used in the
reference (`GetSocialLoginUrl` → `SocialLoginCallback`). Tracked as BE-062.

## 5. Current-user access in code

```csharp
public interface ICurrentUserService            // OrganicOption.Shared
{
    string? UserId { get; }                     // Keycloak "sub"
    string? UserName { get; }                   // preferred_username
    string? Email { get; }
    IReadOnlyCollection<string> Roles { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string role);
    string? UserIPAddress { get; }              // x-client-ip header or remote IP
}

public interface ICoreService                   // OrganicOption.Common
{
    ICoreDbContext Context { get; }
    Guid CurrentUserId { get; }                 // throws UnAuthorizedException if anonymous
    bool IsAdmin { get; }                       // admin or super-admin role
    ...
}
```

## 6. Language (en/bn) without Keycloak, and push

Language does not depend on Keycloak at all:

- **Request language**: apps send `X-Locale: bn|en` (or `Accept-Language`). Without a header the API uses the saved
  `UserProfiles.Locale`, else `en` (`ICoreService.CurrentLocale`).
- **Texts the API produces**: option-set labels (`Lookup/Options`), category names (`NameBn`), notification texts
  (rendered per recipient), transactional e-mails (verification, reset, order/payout notices — `EmailTemplates`),
  and error messages (`BanglaErrorMessages` + FluentValidation built-in Bengali messages via request culture).
- **Profile**: `Profile/Update` saves `Locale` locally; mirroring to the Keycloak `locale` attribute is best-effort only.
- Keycloak's own pages are not shown to users (login happens in the apps through the API), so no Keycloak theme is needed.
- Push: each app installation calls `POST api/Device/Register` with a client-generated device id and its FCM token;
  logout (with `deviceId`) or `Device/Unregister` revokes it; tokens FCM reports as invalid are revoked automatically.

## 7. Security checklist

- On a server for real people the API refuses to start with the secrets and addresses of this repository ([10-server.md](10-server.md)).
- Leaked legacy secrets (Google OAuth client secret, Stripe test key, SMTP) must be **rotated**; they are in git
  history of `appsettings.json`.
- HTTPS everywhere outside development; `RequireHttpsMetadata = true` in staging/production.
- Rate limits on login/register/forgot-password; Keycloak brute-force detection on.
- Never log tokens or passwords; never return whether an email exists from forgot-password.
- CORS: only the four app origins plus Capacitor origins.
