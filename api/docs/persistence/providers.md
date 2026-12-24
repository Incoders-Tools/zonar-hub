# Database providers

The API stores its data through EF Core (`ZonarHub.Infrastructure/Persistence/Relational/`).
The engine is chosen by configuration; repositories, the model and the domain do not change.

## Configuration

| Setting | Environment variable | Value |
| --- | --- | --- |
| `Persistence:Provider` | `Persistence__Provider` | `PostgreSql`, the only engine today and the default when the key is absent. Any other value stops the API at startup with the list of supported providers. |
| `ConnectionStrings:ZonarHub` | `ConnectionStrings__ZonarHub` | The engine's connection string. Never commit one with credentials. For PostgreSQL the API adds `GSS Encryption Mode=Disable` unless the string sets that key: the runtime image has no Kerberos library, so Npgsql's default attempt to use GSS encryption only logged a load error. `appsettings.Development.json` points at a local PostgreSQL (`localhost:5432`, database `zonarhub`); the AppHost starts one in a container and passes its connection string. |

Apply pending migrations before a release starts the new version:

```bash
dotnet ZonarHub.ApiService.dll --migrate
```

The command reads the same configuration as the API, applies the pending migrations, prints how many it applied and exits with `0`; on failure it prints the reason and exits with `1`. It never starts the web host. After the migrations succeed it creates the system administrator configured in `Bootstrap:SystemAdmin` when it does not exist yet; see [Deployment on Railway](../deployment/railway.md#system-administrator). Then, only on a development environment where `DemoData:TournamentSlug` is set, it seeds that tournament's demo data once; see [Demo data](../deployment/railway.md#demo-data).

## How the model stays portable

- Only portable schema features: tables, columns, primary keys, foreign keys, plain and unique indexes.
  No `jsonb`, arrays, generated columns, partial or expression indexes, check constraints, database defaults or stored functions.
- JSON documents and identifier lists are text columns with a value converter and a value comparer (`JsonTextConversions`).
- Values the database used to compute are set by the API: lowercase emails, `owner_scope_key`, `name_normalized`, `is_active`, `active_tournament_id`.
- Catalog rows are model seeds (`HasData`), so each engine's migrations create them.
- Errors are classified per engine by an `IDatabaseErrorClassifier` (unique, foreign key and serialization failures, with the constraint name), so repositories never read engine error codes.
- Table, column, key and index names are explicit snake_case names; the API maps conflicts by index name.

## Add an engine

1. Add the EF Core provider package to `ZonarHub.Infrastructure`.
2. Implement `IRelationalProvider` (for example `SqlServerProvider`): its `Name` is the `Persistence:Provider` value, `Configure` calls the provider's `Use…` method, and `ErrorClassifier` maps the engine's error codes to `DatabaseError`.
3. Select it in `PersistenceExtensions.ResolveRelationalProvider`.
4. Generate that engine's migrations in their own assembly or folder, so EF never mixes migrations of two engines for one context:

   ```bash
   dotnet ef migrations add InitialSchema --project ZonarHub.Infrastructure --startup-project ZonarHub.Infrastructure --context ZonarHubDbContext --output-dir Persistence/Relational/Migrations/<Engine>
   ```

   The design-time factory builds a PostgreSQL context; add one for the new engine (or a factory argument) before generating.
5. Set `Persistence:Provider` and `ConnectionStrings:ZonarHub`, run `--migrate`, then copy the tables the [data dictionary](data-dictionary.md) marks to preserve.

PostgreSQL migrations live in `Persistence/Relational/Migrations/PostgreSql` and are generated with the repository's local tool (`dotnet tool restore`, then `dotnet ef` from `api/`).
CI runs `dotnet ef migrations has-pending-model-changes` and fails when the model changed without a migration.

## Review per engine

The tests create the schema on SQLite and generate the SQL Server create script, but each engine has semantics to review before production:

- **Unique indexes over nullable columns** (`ux_users_phone`, `ux_players_organization_*`, `ux_tournaments_public_slug`, `ux_tournaments_org_key`, `ix_complexes_key_org`, `ux_tournament_registration_participants_active_player`). PostgreSQL, SQLite and MySQL allow many NULLs; EF adds an `IS NOT NULL` filter on SQL Server. Oracle skips index entries whose columns are all NULL, but a composite index with some NULL and some non-NULL columns is still unique on the non-NULL part, so review the composite ones there.
- **Cascade paths.** SQL Server rejects foreign keys that create multiple cascade paths (for example `organizations` → `complexes` → `tournaments` with `SET NULL` next to `organizations` → `tournaments` with `CASCADE`). Switch the affected relationships to `ClientCascade` or `NoAction` in that engine's model before generating its migrations.
- **Indexed text without a length.** SQL Server cannot index `nvarchar(max)`. Indexed text columns without a length bound in the original schema (`users.phone`, `users.refresh_token`, `organizations.type`, `system_settings.scope`, `tournaments.key`, `tournaments.status`, `tournament_registrations.status`, `roles.id`, `system_modules.id`, `system_tools.module_id`, `users.role_id`) need a maximum length on that engine.
- **Case sensitivity.** The model assumes case-sensitive comparisons and stores normalized lowercase values where uniqueness is case-insensitive. Engines with case-insensitive collations by default (SQL Server, MySQL) keep working but compare differently in queries.
- **Time zones.** Timestamps are UTC `DateTime` values (`timestamp with time zone` on PostgreSQL, `datetime2` on SQL Server). Keep them UTC in the API.
