# MDMS — Meter Data Management System

**Team 6 | Phase 1 — Read-only full-stack implementation**

MDMS provides centralized monitoring of electricity meters, customers, zones, billing records, consumption trends and alerts. The application uses an independently runnable ASP.NET Core MVC frontend and ASP.NET Core Web API backend with PostgreSQL persistence.

## 1. Technology stack

| Layer | Technology |
|---|---|
| Frontend | ASP.NET Core MVC, Razor Views, HTML, CSS, Bootstrap, JavaScript |
| Visualization | Chart.js |
| Backend | ASP.NET Core Web API, C#, .NET 10 |
| Data access | Entity Framework Core 10, LINQ, Npgsql |
| Database | PostgreSQL (local or Neon cloud) |
| Communication | HTTP, REST-style endpoints, JSON, typed HttpClient |
| Version control | Git and GitHub |

## 2. Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (SDK, not just runtime).
- [PostgreSQL](https://www.postgresql.org/download/) for local development, or access to the team's Neon PostgreSQL database.
- [pgAdmin 4](https://www.pgadmin.org/download/) (optional database administration GUI).
- [Git](https://git-scm.com/downloads).
- VS Code with C# Dev Kit, or a compatible Visual Studio installation.

Verify the installation in PowerShell:

```powershell
dotnet --version
dotnet --list-sdks
git --version
```

Install the EF Core CLI if it is not already installed:

```powershell
dotnet tool install --global dotnet-ef --version "10.*"
```

If already installed, update it instead:

```powershell
dotnet tool update --global dotnet-ef --version "10.*"
dotnet ef --version
```

Use an EF Core CLI version compatible with the project's EF Core 10 packages.

## 3. Clone the repository

Copy the repository's HTTPS clone URL from GitHub and run:

```powershell
git clone <repository-url>
cd METER_CRUD_FS-TEAM-6
```

Replace `<repository-url>` with the actual URL and adjust the directory name if Git creates a differently named folder. All commands below are run from the repository root (the directory containing `Backend` and `Frontend`).

## 4. Database setup

### Option A — Local PostgreSQL (recommended for fast independent development)

1. Install PostgreSQL and ensure its database service is running.
2. Open pgAdmin 4 and connect to your local PostgreSQL server using your PostgreSQL credentials (usually user `postgres`, port `5432`).
3. Right-click **Databases → Create → Database**.
4. Enter `mdms_db` as the database name and save.

Alternatively, execute the following SQL in pgAdmin's Query Tool while connected to the default `postgres` database:

```sql
CREATE DATABASE mdms_db;
```

Configure the backend connection string using .NET User Secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=YOUR_LOCAL_PASSWORD" --project Backend/MDMS.API
```

Replace the password with your own PostgreSQL password. Adjust the username or port if your installation uses different values. The API project already has a `UserSecretsId`; if it is missing in your branch, first run `dotnet user-secrets init --project Backend/MDMS.API`.

### Option B — Neon PostgreSQL (shared team database)

Obtain the authorized connection details from the team. Use the actual Neon host, database name, username and password. Prefer the direct (non-pooled) endpoint for migrations.

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=YOUR_NEON_HOST;Port=5432;Database=YOUR_NEON_DATABASE;Username=YOUR_NEON_USER;Password=YOUR_NEON_PASSWORD;SSL Mode=Require" --project Backend/MDMS.API
```

These commands assume the API reads `ConnectionStrings:DefaultConnection`. If your branch introduces separate named connection strings or a database selector, use the keys and selector defined in its `Program.cs` instead.

Local PostgreSQL and Neon are independent databases. Switching connection strings does not copy or synchronize data. Only one designated teammate should apply migrations and perform initial seeding on the shared Neon database.

### Development environment and secret handling

In each backend terminal, set:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"
```

This is especially important when using `--no-launch-profile`: development User Secrets and development-only startup features may otherwise be unavailable.

To inspect configured secrets locally:

```powershell
dotnet user-secrets list --project Backend/MDMS.API
```

Do not share this output, commit real connection strings, or include passwords in screenshots. User Secrets are intended for local development and are not an encrypted production vault.

## 5. Restore and build

From the repository root:

```powershell
dotnet restore Backend/MDMS.API
dotnet restore Frontend/MDMS.Web

dotnet build Backend/MDMS.API
dotnet build Frontend/MDMS.Web
```

Building the API also builds its referenced backend projects. Use explicit project paths because the repository root may not contain a solution or project file.

## 6. EF Core migrations and seed data

The Infrastructure project owns database mappings and migrations. The API is the startup project that supplies configuration and the connection string.

List existing migrations:

```powershell
dotnet ef migrations list --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API
```

If the initial migration is already committed, do **not** generate another initial migration. Apply the existing migrations:

```powershell
dotnet ef database update --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API
```

Only if no initial migration exists, create it first:

```powershell
dotnet ef migrations add InitialPostgreSQL --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.API --output-dir Migrations
```

Then run the database update command above. Commit generated migration files to Git so teammates use the same schema history.

### Seed data

The Phase 1 startup implementation calls `DbSeeder.SeedAsync(db)` in Development after applying migrations. Starting the API therefore initializes sample data on a fresh database. The seeder's existing-zone check prevents ordinary repeat inserts. If your branch does not yet contain the startup seeder call, add it before running the application; migrations alone do not execute a custom seeder.

Expected sample dataset for the Phase 1 seeder design:

| Data | Expected count |
|---|---:|
| Zones | 4 |
| Enterprise admins | 1 |
| Zone admins | 4 |
| Consumers | 48 |
| Meters | 56 |
| Bills | 576 |
| Alerts | 24 |
| Notifications | 720 |
| Audit logs | 40 |

Historical meter readings, daily bill details and settings are also seeded. Counts depend on the committed seeder version and existing database state.

Verify using pgAdmin or the Neon SQL editor:

```sql
SELECT COUNT(*) FROM "Zones";
SELECT COUNT(*) FROM "Users";
SELECT COUNT(*) FROM "Meters";
SELECT COUNT(*) FROM "Bills";
SELECT * FROM "__EFMigrationsHistory";
```

Never drop or reset the shared Neon database to rerun the seeder. Editing the seeder does not automatically update previously seeded records.

## 7. Run the Backend API

Open terminal 1 from the repository root:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"
dotnet run --project Backend/MDMS.API --no-launch-profile --urls http://localhost:5100
```

Wait until startup and initial seeding finish and the terminal reports `Now listening on: http://localhost:5100`.

Test an endpoint in your browser:

- http://localhost:5100/api/zones
- http://localhost:5100/api/dashboard/enterprise

## 8. Run the Frontend MVC application

Ensure `Frontend/MDMS.Web/appsettings.json` contains the backend base URL under the configuration key consumed by the typed API client registration (the Phase 1 implementation uses `Backend:BaseUrl`):

```json
{
  "Backend": {
    "BaseUrl": "http://localhost:5100/"
  }
}
```

Merge this section into the existing JSON; retain other configuration settings.

Open terminal 2, leaving the backend running:

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:DOTNET_ENVIRONMENT = "Development"
dotnet run --project Frontend/MDMS.Web --no-launch-profile --urls http://localhost:5200
```

Open http://localhost:5200/login and select a development preview role.

## 9. Application URLs and API documentation

| Resource | URL |
|---|---|
| Frontend | http://localhost:5200 |
| Login preview | http://localhost:5200/login |
| End-user dashboard | http://localhost:5200/user/dashboard |
| Zone dashboard | http://localhost:5200/zone/dashboard |
| Enterprise dashboard | http://localhost:5200/enterprise/dashboard |
| Backend base URL | http://localhost:5100 |
| API prefix | http://localhost:5100/api |
| OpenAPI JSON (Development) | http://localhost:5100/openapi/v1.json |
| Swagger UI (if configured) | http://localhost:5100/swagger |

The original API uses `AddOpenApi()` and `MapOpenApi()`, which expose the OpenAPI document but do not automatically install Swagger UI. If `/swagger` is not available, use the OpenAPI JSON or an HTTP client to test endpoints. Swagger UI requires a compatible UI package and middleware configuration; do not assume it is enabled.

## 10. Repository structure

```text
METER_CRUD_FS-TEAM-6/
├── Backend/
│   ├── MDMS.API/              # HTTP endpoints and startup configuration
│   ├── MDMS.Application/      # DTOs, interfaces and application services
│   ├── MDMS.Domain/           # Core business entities
│   └── MDMS.Infrastructure/   # EF Core context, repositories, migrations, seeder
├── Frontend/
│   └── MDMS.Web/
│       ├── Controllers/       # MVC request handling
│       ├── ViewModels/        # Presentation models and form models
│       ├── Services/          # Typed backend API client
│       ├── Views/             # Razor views, layout and reusable partials
│       ├── wwwroot/           # CSS, JavaScript and static assets
│       ├── Program.cs
│       └── appsettings.json
├── Tests/                    # Test project area
├── .gitignore
└── README.md
```

## 11. Architecture and boundaries

```mermaid
flowchart TD
    B[Browser] <--> W[MDMS.Web - MVC and Razor]
    W <-->|HttpClient / JSON| A[MDMS.API - Controllers]
    A --> S[Application - Services and interfaces]
    S --> R[Infrastructure - Repository implementation]
    R --> E[EF Core / Npgsql]
    E <--> P[(PostgreSQL)]
    R --> D[Domain entities]
```

- **Frontend:** presentation, navigation, ViewModels, form validation and chart rendering. It must not access the database directly.
- **API:** handles HTTP requests, validates inputs and returns DTO responses. New Phase 1 read controllers delegate data retrieval rather than containing database queries.
- **Application:** defines use cases, DTOs and repository contracts; should not depend on database-specific infrastructure.
- **Domain:** defines business entities and relationships without depending on presentation or persistence implementation.
- **Infrastructure:** implements repository contracts, EF Core mappings, PostgreSQL queries, migrations and sample data seeding.

Request flow: Browser → MVC controller → typed HttpClient → API controller → application service → repository → EF Core → PostgreSQL. The response returns as DTOs and JSON, then MVC ViewModels and rendered Razor HTML. Chart.js visualizes the supplied datasets.

## 12. Phase 1 scope

| Role | Read-only features |
|---|---|
| End-user | Dashboard, consumption comparison, meter readings, bills and bill details, notifications, profile preview |
| Zone Admin | Zone dashboard, meters, customer details, reports, alerts and zone settings |
| Enterprise Admin | Organization dashboard, zones, meters, users, comparative reports, alerts, audit logs and enterprise settings |

Shared UI includes layout, role-based navigation, light/dark theme, reusable tables, search, filters, sorting, pagination, status badges, charts, dialogs, validation and loading/error/empty states.

Phase 1 business APIs are read-only. Forms and management actions demonstrate UI workflows without persisting business changes. Development role selection is **not** authentication or authorization. The system uses stored sample readings rather than live meter ingestion.

Out of scope: real authentication and authorization, persistent CRUD, password reset email, payment processing, automatic billing and alerts, live meter ingestion, SignalR/RabbitMQ integration, and production deployment. Retained code from earlier projects may be reserved for later phases and should not expose conflicting or write-enabled routes in the Phase 1 runtime.

## 13. Troubleshooting

| Issue | Resolution |
|---|---|
| `MSB1003` at repository root | Build using the explicit API or MVC project path. |
| Migration build failed | Run `dotnet build Backend/MDMS.API` and fix compilation errors first. |
| Connection string not initialized | Check the secret key, selected database configuration and Development environment. |
| PostgreSQL connection refused | Verify local service, port and credentials, or Neon connectivity. |
| Retrying execution strategy rejects transaction | Remove optional `EnableRetryOnFailure()` for development, or implement an execution-strategy-compatible transactional seeder. |
| Frontend cannot retrieve data | Ensure API is running, verify `Backend:BaseUrl`, test the API directly and inspect backend errors. |
| Legacy controller dependency or route conflict | Keep future-phase source files but exclude or disable incompatible controllers until their dependencies and routes are ready. |
| Slow Neon queries | Use local PostgreSQL for development; optimize database filtering, aggregation, indexes and pagination. |
| Swagger returns 404 | Check Development environment and whether Swagger UI is actually configured; try `/openapi/v1.json`. |

## 14. Team collaboration

Create a feature branch, commit focused changes and open a pull request for review:

```powershell
git switch -c feature/your-task
git add .
git commit -m "Describe the implemented change"
git push -u origin feature/your-task
```

Do not commit secrets, `bin/`, `obj/`, local IDE caches or database credentials. Coordinate schema changes and shared database migrations with the team. Before merging, build both applications and verify the affected pages and API endpoints.

---

**Project status:** Phase 1 development preview. Not intended for production use until authentication, authorization and operational safeguards are implemented.

> **Phase 3:** see [README-PHASE3.md](README-PHASE3.md) for Docker, billing, payments, alerts and bulk commands.
