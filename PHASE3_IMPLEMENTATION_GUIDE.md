# MDMS Phase 3 — Implementation Guide and Starter Patch

## Important status of this ZIP

This is a **Phase 3 starter patch**, not a finished Phase 3 implementation. It contains:
- Phase 3 persistence entity scaffolds and DbContext registrations/indexes.
- A separate `Backend/MDMS.Worker` .NET Worker project scaffold.
- Dockerfiles for API, MVC Web and Worker.
- A Docker Compose template for Web, API, Worker, PostgreSQL and RabbitMQ.
- This implementation checklist.

It does **not** yet contain completed billing/payment/alert controllers, RabbitMQ publishing/consuming, simulated command handlers, Phase 3 Razor pages, or a verified Docker run. Do not present those as completed. Continue implementation using the checklist below.

The Phase 3 entities use separate `Phase3Bills` and `HighConsumptionAlerts` tables rather than silently changing the existing Phase 1/2 `Bills` and `Alerts` tables. Your existing `Bill` is user/month-oriented and has no meter-period uniqueness key; your existing `Alert` is already used by the earlier app. This separation protects existing seeded records. Confirm with your team/mentor whether they require reusing the old tables before merging.

## 1. What the Phase 3 brief requires

The uploaded brief describes a three-day MVP. Required features are:

1. Fixed-rate billing based on persisted readings, bill history and duplicate prevention.
2. Mock payment with simulated success/failure, persisted transaction history and bill status update.
3. One high-consumption threshold rule with persisted and permission-filtered alerts.
4. Bulk meter commands for **Ping Meter** and **Request Latest Reading**.
5. RabbitMQ exchange/queue/routing key, one message per persisted meter command, and a separate .NET Worker.
6. Docker Compose for five services: Web, API, Worker, PostgreSQL and RabbitMQ.
7. Existing Phase 2 JWT, role and zone restrictions; basic tests; README; end-to-end demonstration.

Explicitly excluded: real payment gateway, tariff slabs, PDF bills/receipts, email/SMS alerts, four command types, Outbox, DLX, advanced Polly/circuit breaker, Kubernetes and production deployment automation.

## 2. What is already in your uploaded Phase 2 ZIP

Inspected the source tree and the following implementation points:

- Backend is .NET 10 with `MDMS.API`, `MDMS.Application`, `MDMS.Domain` and `MDMS.Infrastructure`.
- Frontend is `Frontend/MDMS.Web`, ASP.NET Core MVC + Razor, using typed `MdmsClient`/`HttpClient` to call the API.
- `MdmsDbContext` already contains `Meters`, `Readings` (mapped to PostgreSQL table `MeterReadings`), `Bills`, `BillDays`, `Alerts`, `Notifications`, users and zones.
- `Reading` has `MeterId`, `Date`, `Units`, `Value`, `Notes`. `Meter` has `UserId`, `ZoneId`, `MeterNumber`, `LastReading`.
- Existing `Bill` has `UserId`, `Month`, `Amount`, `DueDate`, `Status`, `PaidOn`; it does not identify a meter or store opening/closing readings and period boundaries.
- Existing `Alert` has `ZoneId`, `MeterId`, `Message`, `Severity`, `Status`, `Timestamp`, `IsRead`.
- API startup already configures PostgreSQL, Identity/JWT bearer authentication, fallback authenticated policy, and `CurrentUserService`. The Phase 3 API should reuse that; do not rebuild login.
- `MDMS.Web` has cookie authentication and a `JwtHandler` that forwards the user's JWT through `MdmsClient`.
- No `MDMS.Worker`, RabbitMQ integration, Dockerfiles or Compose file existed in the uploaded source.
- Existing `BillsController.cs` is present. Inspect it before adding routes so you don't collide with existing route names or confuse old Phase 1/2 bill display APIs with the new Phase 3 generation workflow.

## 3. Recommended implementation order

Follow this order; the bulk-command pipeline is the capstone and the brief's top priority.

### Step 0 — Protect and baseline the Phase 2 app

1. Make a separate branch, e.g. `feature/phase3`.
2. Keep an untouched copy of the uploaded Phase 2 ZIP.
3. From repository root run:
   ```powershell
   dotnet restore Backend/MDMS.API
   dotnet restore Frontend/MDMS.Web
   dotnet build Backend/MDMS.API
   dotnet build Frontend/MDMS.Web
   ```
4. Run API and Web separately using your existing Phase 2 instructions. Verify login, a meter list, readings and the existing dashboards still work.
5. Do not point experiments at the shared Neon database. Use a local PostgreSQL database for Phase 3 migrations/testing unless the team explicitly coordinates a shared migration.

### Step 1 — Add and migrate the Phase 3 data model

The starter ZIP adds `Backend/MDMS.Domain/Entities/Phase3Entities.cs` and registers its DbSets/indexes in `MdmsDbContext.cs`.

Entities included:
- `Phase3Bill`: meter, owner, period start/end, opening/closing reading, consumption, tariff, amount, payment status and timestamps.
- `PaymentTransaction`: bill ID, mock reference, amount, method, status and timestamp.
- `HighConsumptionAlert`: meter, owner, zone, period, consumption, threshold, status and timestamp.
- `BulkCommandRequest`: one parent request with requester and command type.
- `MeterCommand`: one child command per meter, status, attempts, result and optional latest reading.

Review names and relationships against your team's conventions. Add DTOs and application interfaces in `MDMS.Application`; keep controllers thin and keep business calculations out of Razor/JavaScript.

Create and apply a migration from the repository root:
```powershell
dotnet ef migrations add Phase3Workflows --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API --output-dir Migrations
dotnet ef database update --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API
```
Check the generated migration before applying it. Verify the new tables and unique indexes in PostgreSQL. Do not delete old migrations or reset the shared database.

### Step 2 — Billing Management

**Backend work**
1. Add a configurable fixed tariff, e.g. `Billing:TariffPerKwh` in API configuration. The brief's INR 5/kWh is only an example; choose and document the team's demo value.
2. Add a billing application service, e.g. `IBillingService` / `BillingService`.
3. Input should identify a meter and period start/end. Derive the authenticated user's identity from `CurrentUserService`; never trust a client-supplied `UserId` or `ZoneId`.
4. Query persisted `MeterReadings` for the selected meter and period. Establish the exact opening/closing rule consistently (for example, last reading at/before period start and last reading at/before period end). Do not sum `Reading.Units` blindly unless you confirm those values represent interval consumption rather than cumulative register readings.
5. Calculate:
   - `consumption = closingReading - openingReading`
   - `amount = consumption * fixedTariff`
6. Reject missing readings, negative consumption, invalid dates and meters outside the caller's permitted scope.
7. Save the bill in PostgreSQL.
8. Enforce duplicate prevention at both service level and database level with a unique key on `(MeterId, PeriodStart, PeriodEnd)`. Handle a concurrent duplicate insert gracefully.
9. Add bill-history/detail queries filtered to the signed-in user's permitted meters.

**Suggested API**
- `POST /api/billing/generate`
- `GET /api/bills`
- Add a bill detail endpoint if the UI needs it.

**Web work**
- Add a Billing MVC controller that uses `MdmsClient`, not EF Core.
- Add a Generate Bill form (meter + billing period), confirmation/result, and history table.
- Display meter, period, opening/closing readings, kWh, tariff, amount and payment status.
- Show a friendly duplicate-bill message.

**Acceptance test**
Generate once successfully; submit the same meter and period again and verify no second record appears. Verify a consumer cannot view another consumer's bill.

### Step 3 — Dummy Payment Management

**Backend work**
1. Create an internal `MockPaymentService`; do not add Razorpay, Stripe, bank APIs or real money movement.
2. Accept only a safe method label (`UPI`, `Card`, `Net Banking`). Do not ask for or store card numbers, CVVs, UPI PINs or credentials.
3. Verify the bill exists, belongs to the authenticated user and is still unpaid.
4. Simulate both success and failure deterministically for the demo (e.g. configurable outcome or a clearly documented test switch). Avoid a flaky random result in acceptance testing.
5. Persist every attempt in `PaymentTransactions` with a unique reference, amount, method, status and UTC timestamp.
6. On success, update the bill to `Paid` and set `PaidAtUtc`; on failure leave it `Unpaid`.
7. Prevent another successful payment for the same bill. Enforce this in application logic and, if possible, with an appropriate database constraint/transaction.

**Suggested API**
- `POST /api/bills/{id}/payments/mock`
- `GET /api/bills/{id}/payments` (owner-filtered history)

**Web work**
- Show `Pay Now` only for unpaid bills.
- Add a method selector and confirmation. Send the request to the backend.
- Show success/failure and payment history. Never collect sensitive payment credentials.

**Acceptance tests**
- Success creates a `Succeeded` transaction and marks bill `Paid`.
- Failure creates a `Failed` transaction and leaves bill `Unpaid`.
- A second successful payment is rejected.
- A different user cannot pay or inspect the transaction.

### Step 4 — High-consumption Alerts

**Backend work**
1. Configure one threshold, e.g. `Alerts:HighConsumptionThresholdKwh`. Use one consistent source of truth.
2. Calculate consumption for the selected period using the same reading interpretation as billing.
3. Create an alert only when `consumption > threshold`. Equal to threshold must not create one.
4. Save meter, owner, zone, consumption, threshold, period, status and timestamp.
5. Avoid creating duplicates if the same meter/period is evaluated more than once (add a unique index or check).
6. Filter list results by the authenticated role and permitted zone/meters.

**Suggested API**
- `GET /api/alerts`
- Add a protected evaluation endpoint or invoke evaluation from the billing/period workflow. Do not create alerts only in the browser.

**Web work**
- Add an Alerts page/table showing meter, consumption, threshold, date/period and status.
- Keep the page small; no email/SMS or complex acknowledgement lifecycle is required.

**Acceptance tests**
- 260 kWh against 200 creates an alert.
- 145 kWh against 200 does not.
- Exactly 200 kWh does not.
- Consumer/Zone Admin cannot see out-of-scope alerts.

### Step 5 — Bulk Meter Command Management (highest priority)

**Data and API**
1. Admin selects multiple meter IDs and one command type: `PingMeter` or `RequestLatestReading`.
2. Validate a non-empty meter list, supported command type, duplicate IDs, meter existence, active status and caller's role/zone scope.
3. Create one `BulkCommandRequest` and one `MeterCommand` per meter in PostgreSQL first. Initial status: `Pending`.
4. Publish one RabbitMQ message per persisted `MeterCommand`. Message should contain stable identifiers only, e.g. `MeterCommandId`, `BulkCommandRequestId`, `MeterId`, `CommandType`, `CorrelationId`.
5. After successful publish, set command status to `Queued`. If publish fails, leave a recoverable status and log the failure; do not pretend it was queued.
6. Add request summary and child command query endpoints.

**Suggested API**
- `POST /api/meter-commands/bulk`
- `GET /api/meter-commands/{requestId}`
- `GET /api/meter-commands/{requestId}/commands`

**RabbitMQ**
- Declare a durable exchange, queue and routing key, e.g. `mdms.commands`, `mdms.meter-commands`, `meter.command`.
- Configure API as publisher and Worker as consumer using environment variables.
- Publish persistent messages and use publisher confirms if supported by the chosen RabbitMQ.Client API.
- PostgreSQL is the source of truth; RabbitMQ only transports work.

**Worker**
1. Implement a separate .NET Worker under `Backend/MDMS.Worker` (starter scaffold is included).
2. Register `MdmsDbContext` with the same PostgreSQL connection string and register RabbitMQ consumer dependencies.
3. Consume a message and load the command from PostgreSQL. If already `Succeeded` or `Failed`, treat redelivery idempotently and ACK without repeating side effects.
4. Set status to `Processing` and persist.
5. Execute a simulator:
   - `PingMeter`: return a simulated reachable/unreachable result.
   - `RequestLatestReading`: retrieve the latest persisted reading for the meter and include its value/date in the result.
6. Persist result, attempts and final status (`Succeeded` or `Failed`) in PostgreSQL.
7. ACK only after result/status has been saved. On transient failure, retry only a small bounded number of times; after the limit, persist `Failed` then ACK or route to a deliberate failure policy.
8. Catch per-message exceptions so one bad command does not terminate the Worker. Use cancellation tokens, DI, structured logging and graceful shutdown.

**Frontend**
- Add an admin-only Bulk Commands page.
- Load selectable meters from the existing API.
- Allow multi-select and one of the two supported command types.
- Submit once, then show request ID, total/succeeded/failed/pending counts and per-meter status/result.
- Refresh status with a manual refresh button or modest polling. The brief only requires a refreshable status page, not SignalR.

**Acceptance test**
Submit a request for at least two meters. Verify DB parent/child rows, RabbitMQ messages, Worker logs, status/result rows and final UI status. Stop Worker before submitting to demonstrate `Queued`; restart it and verify processing completes. Redeliver a message and verify no duplicate result.

### Step 6 — Docker Compose

Starter files included:
- `Backend/MDMS.API/Dockerfile`
- `Frontend/MDMS.Web/Dockerfile`
- `Backend/MDMS.Worker/Dockerfile`
- `docker-compose.phase3.template.yml`
- `.dockerignore`

Before running:
1. Install/start Docker Desktop.
2. Create a `.env` file next to the Compose file (never commit it):
   ```env
   POSTGRES_PASSWORD=choose_a_local_dev_password
   JWT_KEY=use_a_random_secret_at_least_32_bytes_long_for_local_dev
   JWT_ISSUER=MDMS
   JWT_AUDIENCE=MDMS
   ```
3. Review the template. Rename it to `docker-compose.yml` only when ready, or pass `-f docker-compose.phase3.template.yml`.
4. Ensure API configuration supports `Database:Provider=Local` and `ConnectionStrings:LocalConnection`. The API's existing startup currently applies migrations/seeds only in Development, which is why the template uses Development. Review this carefully before using non-demo environments.
5. Ensure the Web `Backend:BaseUrl` is `http://api:8080/` inside Docker, not `localhost`.
6. Ensure API and Worker use `postgres` as DB host and `rabbitmq` as RabbitMQ host. `localhost` inside a container means that same container, not another service.
7. Complete RabbitMQ publisher/consumer and Worker database DI before claiming the five-service integration works.

Run:
```powershell
docker compose -f docker-compose.phase3.template.yml up --build
```
Check:
```powershell
docker compose -f docker-compose.phase3.template.yml ps
docker compose -f docker-compose.phase3.template.yml logs -f api
docker compose -f docker-compose.phase3.template.yml logs -f worker
docker compose -f docker-compose.phase3.template.yml down
```
PostgreSQL uses a named volume so data survives container recreation. `down -v` deletes that volume; do not use it if you need to retain test data.

**Important:** the included Worker is intentionally a placeholder that waits; the compose template is a starting point and is not yet proof of a working RabbitMQ-to-Worker pipeline.

### Step 7 — Tests and final demo

Create a test project (xUnit is suitable) and cover:
- Fixed tariff calculation and invalid/missing/negative reading cases.
- Duplicate bill generation.
- Mock payment success/failure and no second successful payment.
- Alert above/equal/below threshold.
- Bulk request validation and one command per selected meter.
- RabbitMQ consumer processing, bounded retry, idempotency and status/result persistence.
- Docker service startup and Web→API, API→PostgreSQL, API→RabbitMQ, Worker→PostgreSQL/RabbitMQ connectivity.

Suggested demo sequence:
1. Sign in as an authorised admin.
2. Select multiple meters and submit Ping Meter.
3. Show request and individual command statuses changing from Queued/Processing to Succeeded/Failed.
4. Show the Worker log and persisted result in PostgreSQL.
5. Show billing generation and duplicate prevention.
6. Show mock payment success and failure.
7. Show high-consumption alert generated from readings.
8. Sign in as a consumer and demonstrate only their own bills, payments and alerts are visible.
9. Show all five Compose services running.

## 4. Suggested code ownership by layer

| Layer | Put these here |
|---|---|
| `MDMS.Domain` | Phase 3 entities and status enums |
| `MDMS.Application` | DTOs, interfaces, billing/payment/alert/command use cases and validation |
| `MDMS.Infrastructure` | EF Core mappings/migrations, repositories, RabbitMQ publisher and mock payment implementation |
| `MDMS.API` | Authenticated API controllers, dependency registration and configuration |
| `MDMS.Worker` | RabbitMQ consumer, simulated command handlers, DB updates, retry/ACK logic |
| `MDMS.Web` | MVC controllers, view models, Razor views and API calls via `MdmsClient` only |

## 5. Security rules you must preserve

- Keep the existing JWT authentication and fallback authenticated policy.
- Protect all new Phase 3 endpoints.
- Use the authenticated `CurrentUserService` identity, not request-body `UserId` or `ZoneId`.
- Consumer: own bills, payments and alerts only.
- Zone Admin: only meters/records in assigned zone.
- Enterprise Admin: permitted enterprise-wide scope.
- Only authorised admin roles may submit bulk meter commands.
- MVC frontend must not connect directly to PostgreSQL or RabbitMQ.
- Never store payment credentials.

## 6. Important implementation details from the existing code

- `Reading` is mapped to table `MeterReadings`, not the default `Readings` table.
- Existing `Reading.Units` and `Reading.Value` are `double`; bill amounts/tariffs should use `decimal` for currency. Convert carefully and round monetary amounts to 2 decimal places.
- Existing `Meter` links to `User` and `Zone`; use those relationships for ownership/zone authorization.
- Existing `BillsController.cs` and existing `Bills`/`Alerts` tables are already in the application. Inspect their routes and current UI before creating similarly named endpoints.
- Existing API reads its DB provider from `Database:Provider`; `Local` selects `ConnectionStrings:LocalConnection`, while `Neon` selects `ConnectionStrings:DefaultConnection`.
- API JWT config requires `Jwt:Key`, `Jwt:Issuer`, `Jwt:Audience`; signing key must be at least 32 UTF-8 bytes.
- Web reads `Backend:BaseUrl` and uses `MdmsClient` with `JwtHandler`.

## 7. Completion checklist

- [ ] Phase 2 app still builds and login works.
- [ ] Phase 3 migration applied and new tables/indexes verified.
- [ ] Billing calculation is backend-side and uses persisted readings.
- [ ] Duplicate bill for same meter/period is blocked.
- [ ] Bill history respects account/zone permissions.
- [ ] Mock payment success/failure is persisted and bill state is correct.
- [ ] Second successful payment is blocked.
- [ ] Threshold alert is created only when consumption is strictly greater than threshold.
- [ ] Alert list respects account/zone permissions.
- [ ] Bulk parent and individual meter command records are persisted.
- [ ] API publishes one message per command.
- [ ] Separate Worker consumes messages and runs both simulator command types.
- [ ] Worker persists final status/result before ACK.
- [ ] Bounded retry, error handling and idempotency are demonstrated.
- [ ] Web, API, Worker, PostgreSQL and RabbitMQ start in Compose.
- [ ] Web reaches API by service name; API/Worker reach PostgreSQL and RabbitMQ by service name.
- [ ] Basic tests pass; README and demo are ready.

## 8. Time-sensitive priority

The PDF brief schedules code freeze for Wednesday 9 December 2026 (end of day) and presentation for Thursday 10 December 2026 (morning). Since this is a tight window, do not spend time on excluded features. Prioritise the bulk-command pipeline, Docker networking, then billing/payment/alerts, followed by permissions, tests and rehearsal.
