# Zonar Hub API

The .NET server behind Zonar Hub: it stores tournaments, registrations and draws, and applies the rules. It lives in `api/` of the Zonar Hub monorepo; the web app is in [`../web`](../web/README.md), the database structure in [`../supabase`](../supabase/README-migration-delivery.md), and the product overview in the [root README](../README.md).

Run every command in this file from `api/`.

## Requirements

- .NET 10 SDK
- Docker, only to run the database regression tests locally

## Getting started

```bash
cp .env.example .env   # then fill in Supabase__Key; see docs/supabase-api-key-rotation.md
dotnet run --project ZonarHub.ApiService --launch-profile http
```

The API listens on `http://localhost:5336`. In Development it reads the gitignored `api/.env` (next to `ZonarHub.slnx`) and never overrides variables already set in the process; `.env.example` documents every setting.

## Tests

```bash
dotnet test ZonarHub.slnx
```

From the repository root, the database checks run with:

```bash
bash supabase/tests/run_complex_courts_atomic.sh                # migrations and SQL regression tests (Docker)
python3 -m unittest discover -s supabase/tests -p "test_*.py"   # migration planner and deploy workflow tests
```

## Documentation

- [`AGENTS.md`](AGENTS.md): architecture contract and read order for agents and contributors.
- [`docs/PRD.md`](docs/PRD.md) and [`docs/SDD.md`](docs/SDD.md): product requirements and system design.
- [`docs/api/`](docs/api): public and admin endpoint references.
- [`docs/architecture/`](docs/architecture): multi-tenant architecture.
- [`docs/deployment/railway.md`](docs/deployment/railway.md): hosting on Railway (container image, pre-deploy migration, healthcheck, variables).

## Hosting

Railway builds the API from [`Dockerfile`](Dockerfile) and [`railway.json`](railway.json) when `main` changes. Before each deploy it runs `dotnet ZonarHub.ApiService.dll --migrate`, and it uses `GET /alive` as the healthcheck. The product is live at https://incoders-tools.github.io/zonar-hub/.
