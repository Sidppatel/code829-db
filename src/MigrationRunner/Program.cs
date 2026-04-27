using Db;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var factory = new DesignTimeDbContextFactory();
const int maxRetries = 5;

for (var attempt = 1; attempt <= maxRetries; attempt++)
{
    try
    {
        await using var ctx = factory.CreateDbContext(args);
        Console.WriteLine($"[migrate] applying (attempt {attempt})");
        await ctx.Database.MigrateAsync();
        Console.WriteLine("[migrate] done");
        return 0;
    }
    catch (NpgsqlException ex) when (attempt < maxRetries)
    {
        var delay = TimeSpan.FromSeconds(Math.Pow(2, attempt));
        Console.Error.WriteLine($"[migrate] db not ready: {ex.Message}; retry in {delay.TotalSeconds}s");
        await Task.Delay(delay);
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"[migrate] failed: {ex}");
        return 1;
    }
}

Console.Error.WriteLine("[migrate] exhausted retries");
return 1;
