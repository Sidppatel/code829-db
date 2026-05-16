# code829-db

Schema and migrations for the EventPlatform Postgres database. Standalone — does not share code with the backend. Backend talks to the resulting database via `DB_HOST` / `DB_PORT` / `DB_USER` / `DB_NAME` / `DB_PASSWORD` component env vars (no URL form). The standalone tools in this repo (`MigrationRunner`, `SchemaSnapshot`, design-time EF tooling) take the connection in URL form for convenience — see "Connection inputs" below.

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

## Connection inputs

The standalone tools in this repo take the connection in URL form via
`MIGRATION_DATABASE_URL` (used by `MigrationRunner`) or `DATABASE_URL`
(`DesignTimeDbContextFactory` for `dotnet ef` tooling).

- ADO.NET keyword form: `Host=...;Port=...;Database=...;Username=...;Password=...`
- URL form: `postgres://user:pass@host:port/db` or `postgresql://...`

`DesignTimeDbContextFactory` parses both. The url string is built from
component env vars (`DB_HOST` / `DB_PORT_SESSION` / `DB_USER` / `DB_NAME` /
`DB_PASSWORD`) inside `.github/workflows/migrate.yml` — the components are
the canonical source of truth; the URL only ever exists in-process.

The sibling **code829-backend** never reads a URL anywhere; it builds its
Npgsql connection string from `DB_*` components at boot.

---

## Related Repositories
- [code829-backend](https://github.com/Sidppatel/code829-backend)
- [code829-frontend](https://github.com/Sidppatel/code829-frontend)
