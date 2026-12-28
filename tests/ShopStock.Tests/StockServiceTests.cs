using Microsoft.EntityFrameworkCore;

namespace ShopStock.Tests;

public class StockServiceTests(StockDatabase database) : IClassFixture<StockDatabase>, IAsyncLifetime
{
    // In UTC it is already the 29th. In Argentina the 28th has not finished.
    private static readonly FrozenClock Clock = new(new DateTimeOffset(2026, 12, 29, 2, 30, 0, TimeSpan.Zero));
    private static readonly DateOnly Today = new(2026, 12, 28);

    public async ValueTask InitializeAsync()
    {
        await using var db = database.NewContext();
        await db.Products.ExecuteDeleteAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>Like a request to the website, each call has a context of its own.</summary>
    private async Task<T> CallAsync<T>(Func<StockService, Task<T>> call)
    {
        await using var db = database.NewContext();
        return await call(new StockService(db, Clock));
    }

    private async Task<Guid> AddProductAsync(
        string name = "Yogur", int minimum = 0, params (int Units, DateOnly? ExpiresOn)[] lots)
    {
        var id = (await CallAsync(s => s.AddProductAsync(name, minimum)))!.Value;
        foreach (var (units, expiresOn) in lots)
        {
            Assert.True(await CallAsync(s => s.AddLotAsync(id, units, expiresOn)));
        }

        return id;
    }

    [Fact]
    public async Task Lists_what_expired_and_what_expires_in_the_next_seven_days()
    {
        await AddProductAsync("Yogur", 0, (1, Today.AddDays(8)), (1, Today.AddDays(7)), (1, null), (1, Today.AddDays(-30)));
        await AddProductAsync("Leche", 0, (1, Today), (1, Today.AddDays(7)));

        var expiring = await CallAsync(s => s.FindExpiringAsync());

        Assert.Equal(
            [("Yogur", Today.AddDays(-30)), ("Leche", Today), ("Leche", Today.AddDays(7)), ("Yogur", Today.AddDays(7))],
            expiring.Select(l => (l.Product.Name, l.ExpiresOn!.Value)));
    }

    [Fact]
    public async Task Expired_units_do_not_count_as_stock()
    {
        var id = await AddProductAsync("Yogur", 5, (10, Today.AddDays(-1)), (2, Today), (1, Today.AddDays(90)), (1, null));

        var product = Assert.Single(await CallAsync(s => s.FindToRestockAsync()));

        Assert.Equal((id, 4, Today.AddDays(-1)), (product.Id, product.Available, product.NextExpiry));
    }

    [Theory]
    [InlineData(5, 4, true)]
    [InlineData(5, 5, false)]
    [InlineData(1, 0, true)]
    [InlineData(0, 0, false)]
    public async Task Restocks_only_what_is_below_its_minimum(int minimum, int units, bool listed)
    {
        await AddProductAsync("Yogur", minimum, units == 0 ? [] : [(units, null)]);

        Assert.Equal(listed, (await CallAsync(s => s.FindToRestockAsync())).Count == 1);
        Assert.Equal(listed, Assert.Single(await CallAsync(s => s.FindProductsAsync())).NeedsRestock);
    }

    [Theory]
    [InlineData("cafe", "Café molido")]
    [InlineData(" MOLIDO ", "Café molido")]
    // Characters with a meaning in SQL are searched as they are.
    [InlineData("100%", "Jugo 100% naranja")]
    [InlineData("_", "")]
    [InlineData("  ", "Café molido, Jugo 100 ml, Jugo 100% naranja")]
    public async Task Search_ignores_case_and_accents(string text, string expected)
    {
        foreach (var name in new[] { "Jugo 100% naranja", "Jugo 100 ml", "Café molido" })
        {
            await AddProductAsync(name);
        }

        var found = await CallAsync(s => s.FindProductsAsync(text));

        Assert.Equal(expected, string.Join(", ", found.Select(p => p.Name)));
    }

    [Fact]
    public async Task Two_products_cannot_share_a_name()
    {
        var coffee = await AddProductAsync("Café", 3);
        var mate = await AddProductAsync("Mate", 3);

        Assert.Null(await CallAsync(s => s.AddProductAsync("CAFE", 4)));
        Assert.False(await CallAsync(s => s.UpdateProductAsync(mate, "cafe", 3)));
        // Its own name does not get in the way.
        Assert.True(await CallAsync(s => s.UpdateProductAsync(coffee, "CAFÉ", 9)));

        var products = await CallAsync(s => s.FindProductsAsync());
        Assert.Equal([("CAFÉ", 9), ("Mate", 3)], products.Select(p => (p.Name, p.Minimum)));
    }

    [Fact]
    public async Task Same_product_sent_many_times_at_once_is_added_once()
    {
        var ids = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => CallAsync(s => s.AddProductAsync("Yerba", 2))));

        var product = Assert.Single(await CallAsync(s => s.FindProductsAsync()));
        Assert.All(ids, id => Assert.Equal(product.Id, id));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(null)]
    public async Task Same_lot_sent_many_times_at_once_is_added_once(int? daysLeft)
    {
        var id = await AddProductAsync();
        DateOnly? expiresOn = daysLeft is { } days ? Today.AddDays(days) : null;

        var added = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => CallAsync(s => s.AddLotAsync(id, 12, expiresOn))));

        Assert.All(added, Assert.True);
        Assert.Equal(12, Assert.Single(await CallAsync(s => s.FindLotsAsync(id))).Units);

        // Another delivery with the same date is not dropped in silence.
        Assert.False(await CallAsync(s => s.AddLotAsync(id, 6, expiresOn)));
        Assert.Equal(12, Assert.Single(await CallAsync(s => s.FindLotsAsync(id))).Units);
    }

    [Fact]
    public async Task Lots_are_sorted_by_date_and_the_ones_that_do_not_expire_go_last()
    {
        var id = await AddProductAsync("Yogur", 0, (1, null), (2, Today.AddDays(5)), (3, Today.AddDays(-5)));

        Assert.Equal([3, 2, 1], (await CallAsync(s => s.FindLotsAsync(id))).Select(l => l.Units));
    }

    [Fact]
    public async Task Lot_without_units_is_removed_and_its_date_can_be_used_again()
    {
        var id = await AddProductAsync("Yogur", 0, (12, Today));
        var lot = Assert.Single(await CallAsync(s => s.FindLotsAsync(id)));

        Assert.True(await CallAsync(s => s.SetUnitsAsync(id, lot.Id, 5)));
        Assert.Equal(5, Assert.Single(await CallAsync(s => s.FindLotsAsync(id))).Units);

        // Twice, like a double click.
        Assert.True(await CallAsync(s => s.SetUnitsAsync(id, lot.Id, 0)));
        Assert.True(await CallAsync(s => s.SetUnitsAsync(id, lot.Id, 0)));
        Assert.Empty(await CallAsync(s => s.FindLotsAsync(id)));

        // Someone else removed it: the new units have nowhere to go, and that has to be known.
        Assert.False(await CallAsync(s => s.SetUnitsAsync(id, lot.Id, 5)));

        Assert.True(await CallAsync(s => s.AddLotAsync(id, 7, Today)));
    }

    [Fact]
    public async Task Units_of_a_lot_change_only_through_its_own_product()
    {
        var id = await AddProductAsync("Yogur", 0, (12, Today));
        var other = await AddProductAsync("Leche");
        var lot = Assert.Single(await CallAsync(s => s.FindLotsAsync(id)));

        Assert.False(await CallAsync(s => s.SetUnitsAsync(other, lot.Id, 5)));
        await CallAsync(s => s.SetUnitsAsync(other, lot.Id, 0));

        Assert.Equal(12, Assert.Single(await CallAsync(s => s.FindLotsAsync(id))).Units);
    }
}
