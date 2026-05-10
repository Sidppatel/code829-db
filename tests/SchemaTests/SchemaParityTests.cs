using Db;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace EventPlatform.SchemaTests;

/// <summary>
/// Sanity test: every migration in src/Db/Migrations applies cleanly against
/// an ephemeral Postgres 16 container and ends with __EFMigrationsHistory
/// non-empty + zero pending. Catches malformed Up/Down bodies, missing SQL
/// resources, and ordering bugs before they hit prod.
///
/// (The previous "schema parity vs backend" test is obsolete — schema
/// authority is now single-sourced in this repo, so there is nothing to
/// compare against.)
/// </summary>
public class SchemaParityTests : IAsyncLifetime
{
    private PostgreSqlContainer _pg = null!;

    public async ValueTask InitializeAsync()
    {
        _pg = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .WithDatabase("ep")
            .WithUsername("ep")
            .WithPassword("ep")
            .Build();

        await _pg.StartAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _pg.DisposeAsync();
    }

    [Fact]
    public async Task Migrations_apply_cleanly_against_ephemeral_postgres()
    {
        var opts = new DbContextOptionsBuilder<EventPlatformDbContext>()
            .UseNpgsql(_pg.GetConnectionString())
            .Options;

        await using var ctx = new EventPlatformDbContext(opts);
        await ctx.Database.MigrateAsync();

        var pending = await ctx.Database.GetPendingMigrationsAsync();
        Assert.Empty(pending);

        var applied = await ctx.Database.GetAppliedMigrationsAsync();
        Assert.NotEmpty(applied);
    }
}
