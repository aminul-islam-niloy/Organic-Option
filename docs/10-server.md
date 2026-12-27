# 10 — Server for real people

What has to be set and running before real customers use the system. Docker files, Helm and CI are not part of this (task BE-098, postponed).
The rules behind it: BR-126 … BR-131 in [the shared rules](04-business-logic/00-shared-rules.md).

## 1. The API checks its own settings

With `ASPNETCORE_ENVIRONMENT=Production` the API reads `appsettings.Production.json` and then looks for values that are only right on a
developer's computer. When it finds one it does not start and lists all of them at once (`Infrastructure/ProductionCheck.cs`). Values that are
secret or belong to one server are environment variables; `:` becomes `__`.

| Setting | Value on the server |
|---|---|
| `ConnectionStrings__CoreDatabase` | database of the server |
| `Security__FieldEncryptionKey` | new key, 32 bytes as Base64. **Keep a copy in a safe place**: without it the NID numbers and account numbers cannot be read any more, also not from a backup. The same key for API and worker |
| `Keycloak__Authority`, `Keycloak__ApiBaseUrl`, `Keycloak__AngularBaseUrl`, `Keycloak__PostVerificationRedirectUrl` | public https addresses |
| `Keycloak__ClientSecret`, `MobileClientSecret`, `StaffClientSecret`, `CodeClientSecret`, `CodeMobileClientSecret`, `AdminSecret` | new secrets, the same as in the `.env` of the Keycloak repository |
| `AppUrls__Customer`, `Farmer`, `Rider`, `Admin` | public https addresses of the four apps |
| `Cors__AllowedOrigins__0` … | the four apps, plus `https://localhost` and `capacitor://localhost` for the phone apps |
| `Proxy__Known__0` | address or network of the proxy in front of the API, for example `10.0.0.0/8`. Without it the limits would count all visitors as one |
| `AwsSettings__AccessKey`, `SecretKey`, `ServiceUrl`, `BucketName`, `PrivateBucketName`, `PublicBaseUrl` | see part 3 |
| `VirusScan__Host` | see part 4 |
| `SslCommerz__StoreId`, `StorePassword`, `SslCommerz__IsSandbox=false`, `Stripe__SecretKey` | live keys. Empty = this way of payment is off |
| `Sms__Provider` | see part 6. Empty = no SMS, people sign in with their e-mail |
| `Smtp__*`, `Push__Fcm__*` | mail server, key of Firebase for push messages |

The API gives its answers only over https, sends security headers and shows no API page (Swagger) in Production. `Database__MigrateOnStartup` is
off: run the SQL files of `backend/database/migrations` in their order, or `dotnet ef database update`, before a new version starts.

## 2. Programs that run

API, worker (exactly the same settings), PostgreSQL 18 with PostGIS, Keycloak 26.4, a proxy with the certificate for https, storage for pictures,
ClamAV, the router for roads (OSRM), Redis only when more than one API runs. After the first start of Keycloak run `sync_realm.py` once; it
gives the two clients for the sign-in with a code their way without a password.

## 3. Pictures

Two buckets: the public one (products, shops, articles) may be read by everybody, the private one (support, complaints, hand-overs, signatures)
by nobody but the API. Its name is `AwsSettings:PrivateBucketName`, or the name of the public one with `-private`. With
`AwsSettings:CreateBucketIfMissing=false` both must be there before the start.

The database keeps addresses without the server name (`~/organic-option/live/…`). To move the pictures, copy both buckets and change
`AwsSettings:PublicBaseUrl`. Nothing in the database has to change.

## 4. Virus scanner

ClamAV looks at PDF certificates. Set `VirusScan__Host` and `VirusScan__Port` (3310) of a running `clamd`; it needs about 1.5 GB of memory with
the full virus list and must reach the internet for new lists. `VirusScan:Required` is true in Production, so nobody can send a PDF while the
scanner does not answer; photos still work. The port may be open for the API only, because clamd has no password.

Test on a computer: `backend/tests/e2e/e2e_virus.py`. On 27 December 2026 it ran against a real `clamd` that knew only the harmless EICAR test
virus. The full virus list was not loaded.

## 5. Backup

The worker makes one copy a day. Settings of the **worker**:

| Setting | Meaning |
|---|---|
| `Backup__Folder` | where the copies go: another disk or a folder of another computer. Empty = no backup |
| `Backup__PgDump` | path of `pg_dump`, the same or a newer version than the database server |
| `Backup__Hour` | hour in Bangladesh, 3 = after 3:00 at night |
| `Backup__KeepDays` | 14 |

The folder holds `database/<date>.dump` and `files/public` and `files/private`. When a copy fails, the admins get a message. The folder has
personal data in it, so only the server may read it, and one copy should lie outside the building.

Put everything back:

```bash
createdb -h <server> -U <user> OrganicOption_Core
pg_restore -h <server> -U <user> -d OrganicOption_Core --no-owner -j 2 <folder>/database/2026-12-27.dump
dotnet OrganicOption.Worker.dll restore-files <folder>        # with the storage settings of the new server
```

Tried on 27 December 2026: the restored test database had all orders, wallet entries and products of the time of the backup (12 seconds for
3.7 MB). Try it again on the real server every few months. Keycloak has its own database
(`OrganicOption_Keycloak`) with the passwords, so it needs a `pg_dump` of its own.

## 6. SMS

Without a provider there is no sign-in with a phone number and no SMS. To connect one (decision OD-11):

1. Write a class that implements `ISmsSender` (`OrganicOption.Common/Contracts`) in `OrganicOption.Infrastructure.Integrations/Sms`. It sends one text to
   one number and returns the id, the price if the provider tells it, or the error. It must never write the text to a log, because it can hold a code.
2. Register it in `DependencyInjection.cs` beside `TestSmsSender` under a name, and set `Sms__Provider` to this name. The key of the provider is an
   environment variable.
3. Bangladeshi providers send Bangla texts only as Unicode, and a sender name with letters has to be approved first. Ask for the price of one part.
4. Put the price into the setting `Sms.Price` and a sensible limit into `Sms.MonthlyLimit` (admin app, Settings).

`Sms:Provider=Test` sends every SMS to the mail catcher as `8801…@sms.test`. The API refuses it in Production.

## 7. Before the first day

- Replace all old keys that are in the history of git (task OPS-004).
- Change the password of the first super admin and give every admin an own account; two super admins are needed for BR-115 and BR-123.
- Open `Finance → Money check` and press "Check now": it must say that everything adds up.
- Make one order from the start to the withdrawal with real, small amounts.
