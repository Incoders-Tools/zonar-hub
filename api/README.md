# Zonar Hub API

The .NET server behind Zonar Hub: it stores tournaments, registrations and draws, and applies the rules. It lives in `api/` of the Zonar Hub monorepo; the web app is in [`../web`](../web/README.md), the database structure in [`docs/persistence/data-dictionary.md`](docs/persistence/data-dictionary.md), and the product overview in the [root README](../README.md).

Run every command in this file from `api/`.

## Requirements

- .NET 10 SDK
- Docker, for the local PostgreSQL database and the persistence tests (they start PostgreSQL with Testcontainers)

## Getting started

```bash
docker run -d --name zonarhub-postgres -p 5432:5432 -e POSTGRES_PASSWORD=postgres -e POSTGRES_DB=zonarhub postgres:17
cp .env.example .env   # optional: every setting has a Development default
dotnet run --project ZonarHub.ApiService -- --migrate   # creates or updates the schema, then exits
dotnet run --project ZonarHub.ApiService --launch-profile http
```

Development connects to `Host=localhost;Port=5432;Database=zonarhub;Username=postgres;Password=postgres` (`appsettings.Development.json`); set `ConnectionStrings__ZonarHub` to use another database. The Aspire AppHost (`dotnet run --project ZonarHub.AppHost`) starts its own PostgreSQL instead.

The API listens on `http://localhost:5336`. In Development it reads the gitignored `api/.env` (next to `ZonarHub.slnx`) and never overrides variables already set in the process; `.env.example` documents every setting.

## Tests

```bash
dotnet test ZonarHub.slnx
```

The persistence tests start a disposable PostgreSQL in Docker. After changing the data model, add a migration and check that none is missing:

```bash
dotnet tool restore
dotnet ef migrations add <Name> --project ZonarHub.Infrastructure --startup-project ZonarHub.Infrastructure --output-dir Persistence/Relational/Migrations/PostgreSql
dotnet ef migrations has-pending-model-changes --project ZonarHub.Infrastructure --startup-project ZonarHub.Infrastructure
```

## Documentation

- [`AGENTS.md`](AGENTS.md): architecture contract and read order for agents and contributors.
- [`docs/PRD.md`](docs/PRD.md) and [`docs/SDD.md`](docs/SDD.md): product requirements and system design.
- [`docs/api/`](docs/api): public and admin endpoint references.
- [`docs/architecture/`](docs/architecture): multi-tenant architecture.
- [`docs/persistence/`](docs/persistence): data dictionary (which tables to preserve on a migration) and how to switch database engine.
- [`docs/deployment/railway.md`](docs/deployment/railway.md): hosting on Railway (container image, migration at container start, healthcheck, variables).

## Hosting

Railway builds the API from [`Dockerfile`](Dockerfile) when `main` changes (root directory `/api`). The container start ([`deploy/start.sh`](deploy/start.sh)) runs `dotnet ZonarHub.ApiService.dll --migrate` and starts the API only when the migration succeeds. The product is live at https://incoders-tools.github.io/zonar-hub/.
