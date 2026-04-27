using System.Diagnostics;
using System.Text.Json;
using Db;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace EventPlatform.SchemaTests;

public class SchemaParityTests : IAsyncLifetime
{
    private PostgreSqlContainer _dbRepoPg = null!;
    private PostgreSqlContainer _backendPg = null!;

    public async ValueTask InitializeAsync()
    {
        _dbRepoPg = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .WithDatabase("ep")
            .WithUsername("ep")
            .WithPassword("ep")
            .Build();

        _backendPg = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .WithDatabase("ep")
            .WithUsername("ep")
            .WithPassword("ep")
            .Build();

        await Task.WhenAll(_dbRepoPg.StartAsync(), _backendPg.StartAsync());
    }

    public async ValueTask DisposeAsync()
    {
        await Task.WhenAll(_dbRepoPg.DisposeAsync().AsTask(), _backendPg.DisposeAsync().AsTask());
    }

    [Fact]
    public async Task Db_repo_migrations_produce_same_schema_as_backend()
    {
        var dbRepoConn = _dbRepoPg.GetConnectionString();
        var backendConn = _backendPg.GetConnectionString();

        await ApplyDbRepoMigrations(dbRepoConn);
        await ApplyBackendMigrations(backendConn);

        var dbRepoSnapshot = await CaptureSnapshot(dbRepoConn);
        var backendSnapshot = await CaptureSnapshot(backendConn);

        var dbRepoJson = JsonSerializer.Serialize(dbRepoSnapshot, new JsonSerializerOptions { WriteIndented = true });
        var backendJson = JsonSerializer.Serialize(backendSnapshot, new JsonSerializerOptions { WriteIndented = true });

        var outDir = Path.Combine(AppContext.BaseDirectory, "snapshots");
        Directory.CreateDirectory(outDir);
        await File.WriteAllTextAsync(Path.Combine(outDir, "db-repo.json"), dbRepoJson);
        await File.WriteAllTextAsync(Path.Combine(outDir, "backend.json"), backendJson);

        Assert.Equal(backendJson, dbRepoJson);
    }

    private static async Task ApplyDbRepoMigrations(string connStr)
    {
        var opts = new DbContextOptionsBuilder<EventPlatformDbContext>()
            .UseNpgsql(connStr)
            .Options;
        await using var ctx = new EventPlatformDbContext(opts);
        await ctx.Database.MigrateAsync();
    }

    private static async Task ApplyBackendMigrations(string connStr)
    {
        var backendDbProj = LocateBackendDbProject();
        var psi = new ProcessStartInfo("dotnet", $"ef database update --project \"{backendDbProj}\" --startup-project \"{backendDbProj}\"")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        psi.Environment["DATABASE_URL"] = connStr;

        var proc = Process.Start(psi)!;
        var stdout = await proc.StandardOutput.ReadToEndAsync();
        var stderr = await proc.StandardError.ReadToEndAsync();
        await proc.WaitForExitAsync();

        if (proc.ExitCode != 0)
        {
            throw new InvalidOperationException($"backend migrations failed (exit {proc.ExitCode})\nstdout:\n{stdout}\nstderr:\n{stderr}");
        }
    }

    private static string LocateBackendDbProject()
    {
        var dir = AppContext.BaseDirectory;
        for (var i = 0; i < 10 && dir != null; i++)
        {
            var sibling = Path.Combine(dir, "code829-backend", "db", "db.csproj");
            if (File.Exists(sibling)) return sibling;
            dir = Directory.GetParent(dir)?.FullName;
        }
        throw new FileNotFoundException("could not locate code829-backend/db/db.csproj relative to test bin");
    }

    private static async Task<Dictionary<string, object>> CaptureSnapshot(string connStr)
    {
        await using var conn = new Npgsql.NpgsqlConnection(connStr);
        await conn.OpenAsync();

        return new Dictionary<string, object>
        {
            ["extensions"] = await Q(conn, "SELECT extname AS name FROM pg_extension WHERE extname NOT IN ('plpgsql') ORDER BY extname"),
            ["schemas"] = await Q(conn, "SELECT schema_name AS name FROM information_schema.schemata WHERE schema_name NOT IN ('pg_catalog','information_schema','pg_toast') ORDER BY schema_name"),
            ["tables"] = await Q(conn, """
                SELECT table_schema AS schema, table_name AS name
                FROM information_schema.tables
                WHERE table_type = 'BASE TABLE'
                  AND table_schema NOT IN ('pg_catalog','information_schema','extensions')
                ORDER BY table_schema, table_name
                """),
            ["columns"] = await Q(conn, """
                SELECT table_schema AS schema, table_name AS table_name, column_name AS name,
                       data_type, is_nullable, column_default, ordinal_position
                FROM information_schema.columns
                WHERE table_schema NOT IN ('pg_catalog','information_schema','extensions')
                ORDER BY table_schema, table_name, ordinal_position
                """),
            ["constraints"] = await Q(conn, """
                SELECT n.nspname AS schema, conrelid::regclass::text AS table_ref,
                       conname AS name, contype::text AS type,
                       pg_get_constraintdef(c.oid) AS definition
                FROM pg_constraint c
                JOIN pg_namespace n ON n.oid = c.connamespace
                WHERE n.nspname NOT IN ('pg_catalog','information_schema','extensions')
                ORDER BY n.nspname, conrelid::regclass::text, conname
                """),
            ["indexes"] = await Q(conn, """
                SELECT schemaname AS schema, tablename AS table_name, indexname AS name, indexdef AS definition
                FROM pg_indexes
                WHERE schemaname NOT IN ('pg_catalog','information_schema','extensions')
                ORDER BY schemaname, tablename, indexname
                """),
            ["views"] = await Q(conn, """
                SELECT schemaname AS schema, viewname AS name, definition
                FROM pg_views
                WHERE schemaname NOT IN ('pg_catalog','information_schema','extensions')
                ORDER BY schemaname, viewname
                """),
            ["functions"] = await Q(conn, """
                SELECT n.nspname AS schema, p.proname AS name,
                       pg_get_function_identity_arguments(p.oid) AS args,
                       pg_get_function_result(p.oid) AS result_type,
                       l.lanname AS language
                FROM pg_proc p
                JOIN pg_namespace n ON n.oid = p.pronamespace
                JOIN pg_language l ON l.oid = p.prolang
                WHERE n.nspname NOT IN ('pg_catalog','information_schema','extensions')
                ORDER BY n.nspname, p.proname, pg_get_function_identity_arguments(p.oid)
                """),
        };
    }

    private static async Task<List<Dictionary<string, object?>>> Q(Npgsql.NpgsqlConnection conn, string sql)
    {
        var rows = new List<Dictionary<string, object?>>();
        await using var cmd = new Npgsql.NpgsqlCommand(sql, conn);
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var row = new Dictionary<string, object?>();
            for (var i = 0; i < reader.FieldCount; i++)
            {
                var name = reader.GetName(i);
                row[name] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            }
            rows.Add(row);
        }
        return rows;
    }
}
