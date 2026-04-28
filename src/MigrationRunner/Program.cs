using Db;
using Microsoft.EntityFrameworkCore;
using Npgsql;

var factory = new DesignTimeDbContextFactory();
const int maxRetries = 8;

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
    catch (Exception ex) when (IsTransient(ex) && attempt < maxRetries)
    {
        var delay = TimeSpan.FromSeconds(Math.Pow(2, Math.Min(attempt, 5)));
        Console.Error.WriteLine($"[migrate] db not ready: {ex.GetBaseException().Message}; retry in {delay.TotalSeconds}s");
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

static bool IsTransient(Exception ex)
{
    for (var current = (Exception?)ex; current is not null; current = current.InnerException)
    {
        if (current is NpgsqlException || current is TimeoutException || current is System.IO.IOException)
            return true;
    }
    return false;
}
