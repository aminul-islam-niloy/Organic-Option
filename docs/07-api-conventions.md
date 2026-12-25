# 07 — API conventions

## Routes and verbs

- Base route from `BaseController`: `api/[controller]/[action]` (reference convention), e.g.
  `POST api/CustomerCheckout/PlaceOrder`, `GET api/PublicShop/Get/{id}`.
- `GET` for reads by id or small parameter sets; `POST` for commands and for list queries with a request body
  (paging/filter models), as in the reference.
- Controller name = `<Audience><Resource>`: `Public*` (anonymous), `Customer*`, `Farmer*`, `Rider*`, `Admin*`,
  and audience-free shared ones (`Authentication`, `Profile`, `Notification`, `Wallet`, `Withdrawal`,
  `Onboarding`, `File`, `Lookup`, `Feedback`).

## Requests

- JSON camelCase properties; **enums as snake_case strings** (`cash_on_delivery`, same value as in the database); option lists with en/bn labels from `GET api/Lookup/Options?names=...`; `DateTimeOffset` ISO-8601 UTC.
- Paged list request (`PagedRequest`):
  ```json
  { "pageIndex": 1, "pageSize": 20, "searchValue": "tomato", "sortFieldName": "createdDateTime", "sortDirection": "desc" }
  ```
  `pageSize` max 100. Feature filters extend this model (`status`, `fromDate`, `toDate`, `categoryId`, ...).

## Responses

- Success: `200` with the model, `Guid` for create/upsert commands, or a paged result:
  ```json
  { "items": [ ... ], "totalCount": 135, "pageIndex": 1, "pageSize": 20, "hasNextPage": true }
  ```
- Errors (`ExceptionHandlerMiddleware`), body = `ResponseMessage<string>`:
  ```json
  { "result": null, "message": null, "messageType": "Error", "isError": true,
    "statusCode": 404, "errorCode": 404, "errorMessage": "Shop not found." }
  ```

| Exception | HTTP | errorCode | Typical use |
|---|---|---|---|
| `ValidationException` | 422 | 422 | FluentValidation failures; `errorMessage` is a JSON object `{ "field": ["msg"] }` |
| `BadRequestException` | 400 | 400 | Business rule violated ("Order can no longer be cancelled") |
| `NotFoundException` | 404 | 404 | Entity missing or not owned by the caller |
| `ConflictException` | 409 | 409 | Concurrency/stock changed, offer already taken |
| `ForbiddenException` | 403 | 403 | Role ok but action not allowed (unapproved farmer, suspended user) |
| `UnAuthorizedException` | 401 | 401 | Not authenticated / bad credentials |
| other | 500 | 500 | Logged with trace id; message hidden outside development |

## Auth headers

- `Authorization: Bearer <keycloak access token>` on every non-anonymous call.
- `x-client-ip` optional (reference interceptor sends it; used for login logs).
- On expired token the API adds `IS_TOKEN_EXPIRED: true`; the client refreshes and retries once.

## Realtime (SignalR `/hubs/notify`)

| Event | Payload | Receivers |
|---|---|---|
| `NotificationReceived` | `{ id, type, title, message, route, referenceType, referenceId, createdDateTime }` (`type` snake_case like REST) | user |
| `OfferCreated` | `{ offerId, orderId, expiresAt, estimatedEarning, estimatedMinutes, distanceToShopKm, isSameWay, metersFromWay }` | rider |
| `OfferWithdrawn` | `{ offerId }` — expired, cancelled with the order, or taken | rider |
| `OrderStatusChanged` | `{ orderId, status }` — sent after **every** saved status change (`OrderStatusRealtimeInterceptor` reads the new `OrderStatusHistory` rows) | customer, farmers of the order, assigned rider |
| `RiderLocation` | `{ orderId, latitude, longitude, at }` | customer of the order |
| `SupportMessage` | `{ ticketId }` — new line or new status of a help request; the client reads the request again | the person, the assigned member or the customer service team |

Events raised in the worker (offer expiry / re-dispatch, unpaid-order expiry, notifications) reach the clients through
the PostgreSQL `LISTEN/NOTIFY` relay (ADR-17). Realtime is best effort: clients refetch after a reconnect and keep a
slow polling fallback; push (FCM) carries the same notifications to closed apps.

## Versioning

Single version `v1` while the apps and API are released together; breaking changes after go-live need a new
controller/action name, never a silent shape change.

## Endpoint catalog

The authoritative list is the OpenAPI document (`/swagger/v1/swagger.json`, UI at `/api`). The per-app
business documents in `04-business-logic/` list the endpoints each screen uses.
