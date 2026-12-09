# MDMS Phase 3 - Depth & Integration

Billing, dummy payments, high-consumption alerts and **Bulk Meter Command
Management** (API -> PostgreSQL -> RabbitMQ -> Worker -> PostgreSQL -> UI),
all started with `docker compose up --build`.

## 0. Do this first (one-time, needs your machine)

The EF Core migration cannot be shipped pre-built, because it must be generated
against *your* model snapshot. From the repository root:

```powershell
dotnet restore Backend/MDMS.API
dotnet ef migrations add Phase3BillingPaymentsCommands `
  --project Backend/MDMS.Infrastructure `
  --startup-project Backend/MDMS.API `
  --output-dir Migrations
dotnet build Backend/MDMS.API
dotnet build Backend/MDMS.Worker
dotnet build Frontend/MDMS.Web
dotnet test  Backend/MDMS.Tests
```

(The `ef` command needs the same user-secrets/connection string you already use
for Phase 2.) Open the generated migration and confirm it adds: columns on
`Bills` and `Alerts`, and tables `PaymentTransactions`, `BulkCommandRequests`,
`MeterCommands`. **This code was written without a compiler available, so
treat the first build as the first review: fix any typo it reports.**

## 1. Run everything with Docker

```powershell
copy .env.example .env        # edit passwords/keys if you like
docker compose up --build
```

| Service | URL |
|---|---|
| Web (MVC UI) | http://localhost:5001 |
| API | http://localhost:5222 (`/health`) |
| RabbitMQ management | http://localhost:15672 (user/password from `.env`) |
| PostgreSQL | localhost:5433 |

The API applies migrations and seeds data on startup (`Database__AutoMigrate`).
Stop with `Ctrl+C` / `docker compose down`; add `-v` to also delete the database
volume (`mdms_pgdata`).

Seeded logins use `SEED_PASSWORD` from `.env` (default `Mdms@Dev2026!`):
`enterprise@mdms.example`, `admin1@mdms.example` (Zone Admin, zone 1),
`customer1_1@mdms.example` (Consumer; adjust the suffix if your seeder numbers
from 0).

## 2. What was added

| Area | Where |
|---|---|
| Fixed-tariff billing (pure calculator) | `MDMS.Domain/Services/BillCalculator.cs`, `MDMS.Infrastructure/Services/BillingService.cs` |
| Duplicate-bill protection | service check + unique index `IX_Bills_MeterId_Month` |
| Mock payments | `MockPaymentGateway`, `PaymentService`; unique index = one success per bill |
| High-consumption alerts | `ConsumptionAlertRule`, `AlertService` (also notifies the owner via the Phase 2 `Notifications` table) |
| Bulk commands | `BulkCommandService`, `RabbitMqMeterCommandPublisher` |
| Worker | `Backend/MDMS.Worker` (`MeterCommandConsumer`) + `MeterCommandProcessor` |
| UI | `/billing`, `/billing/{id}`, `/consumption-alerts`, `/commands`, `/commands/new`, `/commands/{id}` |
| Docker | 3 Dockerfiles + `docker-compose.yml` + `.env.example` |
| Tests | `Backend/MDMS.Tests` (xUnit) and `test-phase3.ps1` (end-to-end) |

Phase 2 changes you should know about:
`GET /api/alerts` moved from `MonitoringController` to `AlertsController`
(now scoped for Consumers too); `GET /api/bills` and `/api/bills/{id}` are now
role/zone scoped; the sidebar gained Billing / Consumption Alerts / Meter
Commands entries (the consumer "Bills & Payments" link now opens `/billing`).
Existing seeded bills have no meter and are still payable.

## 3. Configuration

| Key (env var form) | Default | Meaning |
|---|---|---|
| `Billing__TariffPerUnit` | 5 | INR per kWh |
| `Billing__HighConsumptionThresholdKwh` | 270 | monthly kWh strictly above this raises an alert (seed data averages ~270, so some meters alert; set 200 to match the brief) |
| `Payments__SuccessRate` | 0.8 | random mock success probability |
| `Worker__MaxAttempts` | 3 | bounded retry count |
| `Worker__SimulatedTransientFailurePercent` | 0 | raise (e.g. 30) to demo retries |
| `RabbitMq__*` | see appsettings | exchange `mdms.commands`, queue `mdms.meter-commands`, key `meter.command` |

## 4. API

| Method + endpoint | Who | Notes |
|---|---|---|
| `POST /api/billing/generate` `{meterId,year,month}` | any role, own scope | 201 / 409 duplicate / 422 no readings / 403 |
| `GET /api/bills`, `GET /api/bills/{id}` | scoped | Consumer own, Zone Admin zone, Enterprise all |
| `POST /api/bills/{id}/payments/mock` `{method,simulateOutcome?}` | bill owner only | UPI, Card, NetBanking |
| `GET /api/bills/{id}/payments` | bill owner only | history |
| `GET /api/alerts?type=HighConsumption` | scoped | |
| `POST /api/alerts/evaluate` | Enterprise, Zone Admin | |
| `POST /api/meter-commands/bulk` `{commandType,meterIds[]}` | Enterprise, Zone Admin | 202 Accepted |
| `GET /api/meter-commands`, `/{requestId}`, `/{requestId}/commands` | requester / zone / Enterprise | |

Role and zone always come from the validated JWT + database, never the body.

## 5. How the bulk flow works (explain this in the demo)

1. UI posts to MVC -> MVC calls `POST /api/meter-commands/bulk` with the JWT.
2. API validates (type, meters exist, zone scope), saves one `BulkCommandRequest`
   and one `MeterCommand` per meter (**Pending**), marks them **Queued**, then
   publishes one persistent message per command (publisher confirms on). Any
   command the broker did not accept goes back to **Pending**.
3. The Worker consumes (manual ack, prefetch 4). `MeterCommandProcessor` claims
   the row (**Processing**, `Version` concurrency token), runs the simulated
   handler, and saves **Succeeded/Failed** plus the result.
4. Only then does the Worker **ack**. Duplicate deliveries hit an already
   terminal row and are ignored (idempotent); two consumers cannot both claim
   a row. Transient errors retry up to `MaxAttempts`, then become Failed. The
   Worker never exits on a bad message; if PostgreSQL is down it requeues.
5. The status page auto-refreshes until every command is final.

Known limits (all out of Phase 3 scope): no outbox, no dead-letter queue, no
republish button for commands left Pending when RabbitMQ was down.

## 6. Demo script (5 minutes)

1. `docker compose up --build`; show 5 containers (`docker compose ps`) and the
   RabbitMQ UI.
2. Customer: `/billing` -> generate last month's bill -> open it -> Pay now with
   "Force failure" (stays unpaid) then "Force success" (Paid) -> history.
3. Zone admin: `/consumption-alerts` -> evaluate a meter above the threshold.
4. Zone admin: `/commands/new` -> select all -> Ping Meter -> watch statuses go
   Queued -> Processing -> Succeeded/Failed (inactive meters fail).
5. `docker compose logs worker` to show consumption; show the rows in PostgreSQL.
6. Optional: `Worker__SimulatedTransientFailurePercent=40` to show retries;
   `docker compose stop worker`, submit a request, `start worker` to show the
   queue draining.

## 7. Tests

`dotnet test Backend/MDMS.Tests` covers: fixed-rate calculation and duplicate
bills; payment success/failure/second-payment/ownership; threshold rule
(260 vs 145 vs equal); bulk validation, zone scope and record creation;
Worker processing, idempotency, retry limit and stale-claim recovery.
`.\test-phase3.ps1 -Password '<seed password>'` checks the running Docker stack
end to end, including the real RabbitMQ -> Worker hop.
(Unit tests use EF's in-memory provider, which does not enforce the unique
indexes; those are exercised by the Docker smoke test.)
