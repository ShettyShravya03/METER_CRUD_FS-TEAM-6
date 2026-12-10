# MDMS – Meter Data Management System

**Team 6 | Phase 1, Phase 2 and Phase 3**

## 1. Project Overview

The Meter Data Management System (MDMS) is a full-stack web application designed to manage electricity meters, consumers, meter readings, billing, payments, alerts and meter operations.

The application provides role-based access for Enterprise Administrators, Zone Administrators and Consumers.

The project is developed using ASP.NET Core, C#, PostgreSQL, Entity Framework Core, RabbitMQ and Docker.

### Project Phases

- **Phase 1 – Foundation:** Meter management, consumer management, zones, readings, dashboards and reporting.
- **Phase 2 – Advanced Management:** Authentication, authorization, CRUD operations, user management, settings and monitoring.
- **Phase 3 – Depth and Integration:** Automated billing, simulated payments, high-consumption alerts, bulk meter commands, RabbitMQ messaging and background processing using a Worker Service.

## 2. Technology Stack

| Component             | Technology                                                |
| --------------------- | --------------------------------------------------------- |
| Frontend              | ASP.NET Core MVC, Razor, HTML, CSS, Bootstrap, JavaScript |
| Backend               | ASP.NET Core Web API, C#                                  |
| Framework             | .NET 10                                                   |
| Architecture          | Clean Architecture                                        |
| ORM                   | Entity Framework Core 10                                  |
| Database              | PostgreSQL                                                |
| Database Provider     | Npgsql                                                    |
| Authentication        | ASP.NET Core Identity, JWT                                |
| Messaging             | RabbitMQ                                                  |
| Background Processing | .NET Worker Service                                       |
| Containerization      | Docker, Docker Compose                                    |
| Testing               | xUnit                                                     |

## 3. Project Structure

```text
MDMS/
│
├── Backend/
│   ├── MDMS.Domain/
│   ├── MDMS.Application/
│   ├── MDMS.Infrastructure/
│   ├── MDMS.API/
│   ├── MDMS.Worker/
│   └── MDMS.Tests/
│
├── Frontend/
│   └── MDMS.Web/
│
├── docker-compose.yml
├── .env.example
├── README.md
├── README-PHASE3.md
└── PHASE3_IMPLEMENTATION_GUIDE.md
```

### Backend Projects

- **MDMS.Domain:** Contains domain entities, business rules and domain services.
- **MDMS.Application:** Contains application contracts, DTOs and interfaces.
- **MDMS.Infrastructure:** Implements database access, repositories, application services and RabbitMQ integration.
- **MDMS.API:** Provides REST API endpoints, authentication and authorization.
- **MDMS.Worker:** Processes asynchronous meter commands received through RabbitMQ.
- **MDMS.Tests:** Contains automated unit tests.

### Frontend

- **MDMS.Web:** ASP.NET Core MVC application containing controllers, Razor views and frontend functionality.

## 4. Main Features

### Phase 1 – Foundation

- Consumer management.
- Meter management.
- Zone management.
- Meter reading management.
- Dashboard and analytics.
- Notifications and alerts.
- Billing foundation.
- Reporting.

### Phase 2 – Advanced Management

- User authentication and authorization.
- JWT-based authentication.
- Role-based access control.
- Enterprise, Zone Admin and Consumer roles.
- User management.
- Profile management.
- Password management.
- CRUD operations.
- Settings management.
- Monitoring and analytics.
- Zone-level data restrictions.

### Phase 3 – Depth and Integration

**Billing Management**

- Automatic bill generation using meter readings.
- Fixed per-unit tariff calculation.
- Bill history.
- Duplicate bill prevention.

**Dummy Payment Management**

- Simulated payment processing.
- UPI, Card and NetBanking payment methods.
- Successful and failed payment scenarios.
- Payment transaction history.
- Prevention of duplicate successful payments.

**High-Consumption Alerts**

- Configurable consumption threshold.
- Automatic consumption evaluation.
- Alert generation and persistence.
- Meter and zone association.
- Role-based alert visibility.

**Bulk Meter Command Management**

- Bulk command submission.
- Ping Meter command.
- Request Latest Reading command.
- Individual command tracking.
- Command status management.
- Success and failure results.

**RabbitMQ and Worker Service**

- Asynchronous command processing.
- RabbitMQ message publishing and consumption.
- Separate .NET Worker Service.
- Command execution simulation.
- Retry handling.
- Persistent command results.

**Docker Integration**

- PostgreSQL container.
- RabbitMQ container.
- ASP.NET Core API container.
- ASP.NET Core MVC Web container.
- Separate Worker Service container.
- Docker Compose orchestration.

## 5. Prerequisites

Install the following before running the application:

- .NET 10 SDK.
- PostgreSQL (for local database development).
- Docker Desktop.
- Git.
- Visual Studio Code or Visual Studio.

For EF Core migration commands, install the EF CLI:

```powershell
dotnet tool update --global dotnet-ef --version "10.*"
```

## 6. Environment Configuration

Copy the example environment file:

```powershell
Copy-Item .env.example .env
```

Update `.env` with the required development configuration:

- PostgreSQL database credentials.
- RabbitMQ credentials.
- JWT signing key.
- JWT issuer and audience.
- Seed account password.
- Billing tariff and consumption threshold.

Use a JWT signing key of at least 32 bytes.

Do not commit `.env` or expose database connection strings, passwords or JWT secrets.

For local Neon development, configure the database provider and connection string through .NET User Secrets or environment variables.

## 7. Build the Project

Run the following commands from the repository root.

```powershell
dotnet build Backend/MDMS.Domain/MDMS.Domain.csproj
```

```powershell
dotnet build Backend/MDMS.Application/MDMS.Application.csproj
```

```powershell
dotnet build Backend/MDMS.API/MDMS.API.csproj
```

```powershell
dotnet build Backend/MDMS.Worker/MDMS.Worker.csproj
```

```powershell
dotnet build Frontend/MDMS.Web/MDMS.Web.csproj
```

## 8. Database Migrations

List the existing migrations:

```powershell
dotnet ef migrations list `
  --project Backend/MDMS.Infrastructure/MDMS.Infrastructure.csproj `
  --startup-project Backend/MDMS.API/MDMS.API.csproj
```

The repository includes the Phase 3 migrations:

- `20261209112656_Phase3Workflows`
- `20261209143242_Phase3SchemaFix`

Check the target database migration history before applying migrations.

To apply existing pending migrations after verifying the target database:

```powershell
dotnet ef database update `
  --project Backend/MDMS.Infrastructure/MDMS.Infrastructure.csproj `
  --startup-project Backend/MDMS.API/MDMS.API.csproj
```

Do not create duplicate migrations or reset the shared database without checking with the team.

## 9. Run Unit Tests

Execute:

```powershell
dotnet test Backend/MDMS.Tests/MDMS.Tests.csproj
```

The test project includes tests covering:

- Billing.
- Payments.
- Alerts.
- Bulk commands.
- Worker processing.

## 10. Run the Application Using Docker

The root `docker-compose.yml` configures the five required services:

1. PostgreSQL.
2. RabbitMQ.
3. MDMS.API.
4. MDMS.Worker.
5. MDMS.Web.

Validate the Docker Compose configuration:

```powershell
docker compose config
```

Build and start all services:

```powershell
docker compose up --build
```

Check the running containers:

```powershell
docker compose ps
```

Check application logs:

```powershell
docker compose logs api
docker compose logs worker
docker compose logs rabbitmq
```

### Application URLs

| Component           | URL                          |
| ------------------- | ---------------------------- |
| Web Application     | http://localhost:5001        |
| API Health          | http://localhost:5222/health |
| RabbitMQ Management | http://localhost:15672       |
| PostgreSQL          | localhost:5433               |

Stop the containers:

```powershell
docker compose down
```

The PostgreSQL data volume is preserved when using the above command.

**Note:** Use the root `docker-compose.yml` as the main Compose configuration. The older `docker-compose.phase3.template.yml` is not the documented configuration for the current implementation.

## 11. Phase 3 Workflow

The major Phase 3 command-processing workflow is:

1. Administrator submits a bulk meter command through the Web application.
2. API validates the request and user permissions.
3. Bulk request and individual meter commands are saved in PostgreSQL.
4. API publishes command messages to RabbitMQ.
5. MDMS.Worker consumes the messages.
6. Worker processes the simulated meter commands.
7. Command results and statuses are saved in PostgreSQL.
8. Web application retrieves and displays the updated command statuses.

PostgreSQL acts as the persistent data store, while RabbitMQ handles asynchronous message delivery.

## 12. Security and Authorization

The application implements:

- JWT-based authentication.
- Role-based authorization.
- Enterprise-level access.
- Zone-level access restrictions.
- Consumer-level data restrictions.
- Authenticated API access.
- Ownership validation for consumer operations.

Consumers can access only their permitted records, while Zone Administrators are restricted to their assigned zones.

## 13. Phase 3 Testing

The repository includes an end-to-end test script:

```powershell
.\test-phase3.ps1 -Password 'YOUR_SEED_PASSWORD'
```

Run this after starting Docker Compose and configuring the seed password.

The script is intended to test the main Phase 3 workflows, including billing, payments, alerts, bulk commands and asynchronous processing.

## 14. Project Scope

The project implements the required Phase 1, Phase 2 and Phase 3 functionality.

The Phase 3 implementation uses simulated payment processing and simulated meter command execution.

Real payment gateway integration, real financial transactions, tariff slabs, PDF bill generation, email/SMS delivery, additional meter command types, Kubernetes and advanced distributed messaging patterns are outside the current Phase 3 scope.

## 15. Conclusion

The Meter Data Management System provides an integrated platform for managing electricity meters, consumers, meter readings, billing, payments, alerts and meter operations.

The project combines Clean Architecture, REST APIs, PostgreSQL persistence, role-based security, asynchronous messaging and containerized deployment.

The implementation builds upon the Phase 1 and Phase 2 foundations and extends the system with the billing, payment, alert and bulk command workflows required in Phase 3.
