using Microsoft.EntityFrameworkCore;

namespace ShopStock.Tests;

/// <summary>A database with the tables of the shop, without the website.</summary>
public sealed class StockDatabase(SqlServerFixture sqlServer) : IAsyncLifetime
{
    private readonly DbContextOptions<ShopDbContext> _options =
        new DbContextOptionsBuilder<ShopDbContext>().UseSqlServer(sqlServer.NewDatabase()).Options;

    public ShopDbContext NewContext() => new(_options);

    public async ValueTask InitializeAsync()
    {
        await using var db = NewContext();
        await db.Database.MigrateAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
