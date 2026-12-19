# Persistence Instructions

Persistence must remain replaceable.

Business and application layers must not depend directly on:

* PostgreSQL or any other database engine
* SQL vendor-specific features
* ORM implementations
* filesystem persistence
* cache engines
* external storage providers

Persistence concerns belong to infrastructure.

## Rules

* business logic must not know the persistence vendor
* repositories and persistence adapters are preferred
* infrastructure owns provider-specific implementations
* isolate ORM/provider-specific code
* avoid leaking provider-specific types into application contracts
* persistence provider selection should be configurable
* migrations and persistence scripts must remain organized and traceable
* persistence changes must be reviewable and reproducible
* schema evolution must be represented through migrations when supported by the provider

## Provider policy

The current provider is PostgreSQL through EF Core (`Persistence:Provider=PostgreSql`, the only and default value,
connection string `ConnectionStrings:ZonarHub`). The code lives in `ZonarHub.Infrastructure/Persistence/Relational/`;
see `docs/persistence/providers.md`.

However:

* the database engine must not become a hard architectural dependency
* provider-specific logic must remain isolated (one `IRelationalProvider` per engine: EF provider, migrations assembly,
  database error classifier)
* the model uses portable schema features only (no jsonb, arrays, generated columns, partial or expression indexes,
  check constraints or stored functions), so another engine (SQL Server, Oracle, ...) only needs a provider class and
  its own migrations
* provider replacement must remain possible without affecting domain/application layers

## Migration policy

Migration files are considered part of the architecture.

Rules:

* change the model in `Persistence/Relational/Configurations/`, then generate the migration with the repository's
  local tool from `api/`: `dotnet tool restore`, then
  `dotnet ef migrations add <Name> --project ZonarHub.Infrastructure --startup-project ZonarHub.Infrastructure --context ZonarHubDbContext --output-dir Persistence/Relational/Migrations/<Provider>`
* migrations live under `Persistence/Relational/Migrations/<Provider>` (today `PostgreSql`)
* CI fails when the model has changes without a migration (`dotnet ef migrations has-pending-model-changes`)
* every new table needs a data class annotation and a row in `docs/persistence/data-dictionary.md`
* keep migrations cohesive, feature-oriented, readable and auditable
* avoid undocumented live-only schema changes
* hosted databases receive migrations only through the deploy's pre-deploy command (`--migrate`); see the
  `persistence-write-guard` skill before any write against a hosted database
* verify migrations locally (the persistence tests apply them to a disposable PostgreSQL) before considering the task
  complete

## Provider tooling

Provider-specific tooling and MCP integrations may be used for:

* schema inspection
* query validation
* migration workflows
* diagnostics
* local development database operations

Provider tooling must not leak architectural coupling into application or domain layers.
