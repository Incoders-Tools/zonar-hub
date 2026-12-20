# Skill: Persistence Write Guard

Use this skill whenever interacting with a hosted database of the project (the Railway PostgreSQL or any future engine), through a CLI, an MCP server, a SQL client, `dotnet ef`, or the API's `--migrate` command.

Rules:

- read operations (SELECT, list tables, inspect schema, view logs) may run freely without asking
- every write operation against a hosted database requires explicit user authorization before execution — no exceptions
- write operations that require authorization include:
  - migrations: `dotnet ef database update`, `dotnet ZonarHub.ApiService.dll --migrate`, any DDL applied remotely
  - SQL writes: INSERT, UPDATE, DELETE, TRUNCATE, UPSERT
  - schema changes: CREATE TABLE, ALTER TABLE, DROP TABLE, CREATE INDEX, and equivalents
  - platform commands that change the database service, its variables or its volume
- before any authorized write: show exactly what SQL or command will be executed and ask "¿Autorizás esta operación?" before proceeding
- generating a migration locally (`dotnet ef migrations add`) is safe — only applying it to a hosted database requires authorization; hosted databases receive migrations only when the API container starts (`api/deploy/start.sh` runs `--migrate`)
- local databases (the AppHost PostgreSQL container, `localhost`, Testcontainers in the test suite) are not hosted and need no authorization
- never run write operations speculatively, as side effects, or as cleanup steps without asking first
- if multiple write operations are needed in sequence, list all of them upfront and get a single authorization for the full set
