# code829-db

Schema and migrations for the EventPlatform Postgres database. Standalone — does not share code with the backend. Backend talks to the resulting database via `DATABASE_URL` env var only.

## Layout

```
src/
  Db/                  table entities, EF migrations, embedded SQL artifacts (views/functions/procedures), DbContext
  MigrationRunner/     console exe — applies migrations
  SchemaSnapshot/      console exe — emits a deterministic JSON snapshot of the live schema for parity diffs
  Seeder/              console exe — dev-only seed runner (added in Phase 2)
tests/
  SchemaTests/         xUnit, asserts schema parity vs backend-bootstrapped DB
```

## Prerequisites

- .NET 10 SDK
- Postgres 16 reachable via `DATABASE_URL`

## Common commands

```powershell
$env:DATABASE_URL = "Host=localhost;Port=5432;Database=event_platform;Username=ep_dev;Password=ep_dev_password"

dotnet build

# apply migrations
dotnet run --project src/MigrationRunner

# emit a schema snapshot
dotnet run --project src/SchemaSnapshot -- snapshot.json

# add a migration
dotnet ef migrations add <Name> --project src/Db --startup-project src/MigrationRunner

# run schema-parity tests
dotnet test tests/SchemaTests
```

## DATABASE_URL formats accepted

- ADO.NET keyword form: `Host=...;Port=...;Database=...;Username=...;Password=...`
- URL form: `postgres://user:pass@host:port/db` or `postgresql://...`

`DesignTimeDbContextFactory` parses both.
