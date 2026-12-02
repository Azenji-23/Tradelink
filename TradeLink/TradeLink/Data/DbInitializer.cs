using Microsoft.EntityFrameworkCore;

namespace TradeLink.Data;

/// <summary>
/// Ensures the SQLite database exists and all EF Core migrations (including Trades and Cities lookup data) are applied.
/// No sample or filler accounts/records are seeded.
/// </summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await db.Database.MigrateAsync();
    }
}
