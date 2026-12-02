# MDMS Phase 1

Meter Data Management System foundation with a Razor MVC frontend, ASP.NET Core Web API, Clean Architecture layers, PostgreSQL and EF Core.

## Solution layout

```text
Frontend/MDMS.Web                 Razor MVC UI and typed HTTP client
Backend/MDMS.Api                  HTTP controllers, Swagger and API composition
Backend/MDMS.Application          Use cases, DTOs and persistence abstractions
Backend/MDMS.Domain               MDMS entities and enums
Backend/MDMS.Infrastructure       EF Core, Npgsql and PostgreSQL queries
MDMS.slnx                         Solution
```

The MVC project talks to the API over HTTP. Only the Infrastructure project connects to PostgreSQL. Razor views never query the database.

## Requirements

- .NET 10 SDK
- PostgreSQL 16 or later, listening on port 5432

Create a local database once:

```sql
CREATE DATABASE mdms_db;
```

Configure the API connection string with user-secrets. Do not put a real password in source-controlled settings:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=mdms_db;Username=postgres;Password=YOUR_LOCAL_PASSWORD" --project Backend/MDMS.Api
```

## Restore, migrate, seed and run

```powershell
dotnet restore MDMS.slnx
dotnet ef database update --project Backend/MDMS.Infrastructure --startup-project Backend/MDMS.Api
```

In Development, the API applies pending migrations at startup and adds repeatable sample data when the database has no users. The seed contains four zones, four zone administrators, 48 customers, 48 meters, November 2026 bills and daily usage, hourly readings, 20 alerts, 15 notifications and 30 audit entries. Sample identities use the `@mdms.local` domain. Seed data is development-only.

Start the API and MVC app in separate terminals:

```powershell
dotnet run --project Backend/MDMS.Api --launch-profile http
dotnet run --project Frontend/MDMS.Web --launch-profile http
```

Open the API Swagger UI at `http://localhost:5028/swagger` and the MVC dashboard at `http://localhost:5056`. The frontend API URL can be changed with `ApiBaseUrl` in its configuration. CORS allows the local frontend origin by default.

## Current Phase 1 foundation

- API health and read-only zone listing (`GET /api/zones`)
- Dashboard zone data loaded through the MVC typed HTTP client
- Responsive role-oriented navigation and shared dashboard components
- Explicit offline state when the API cannot be reached
- PostgreSQL entities for users, zones, meters, readings, bills and bill days, alerts, notifications, audit logs, zone settings, enterprise settings and notification preferences

The chart, billing totals and recent activity shown on the first dashboard are clearly marked preview/sample content. The remaining role pages, read-only endpoints and their live dashboard queries can be added against the modeled entities without moving data access into the MVC project.

## Local architecture notes

- Only the API and Infrastructure projects reference EF Core.
- Configure passwords with user-secrets or environment variables such as `ConnectionStrings__DefaultConnection`.
- Never commit local passwords, connection strings or other secrets.
- This Phase 1 UI is a read-only prototype. Authentication, password reset, payment processing, email/SMS delivery and write workflows are not implemented.
