using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ShopStock;

public class StockService(ShopDbContext db, TimeProvider clock)
{
    /// <summary>A lot is listed as expiring from this many days before.</summary>
    public const int NoticeDays = 7;

    private static readonly TimeZoneInfo Argentina =
        TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires");

    public DateOnly Today =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Argentina).DateTime);

    /// <summary>The lots that have expired or are about to, the oldest first.</summary>
    public Task<List<Lot>> FindExpiringAsync()
    {
        var limit = Today.AddDays(NoticeDays);
        return db.Lots.AsNoTracking()
            .Include(l => l.Product)
            .Where(l => l.ExpiresOn <= limit)
            .OrderBy(l => l.ExpiresOn).ThenBy(l => l.Product.Name)
            .ToListAsync();
    }

    /// <summary>The products below their minimum, the ones with fewest units first.</summary>
    public Task<List<ProductSummary>> FindToRestockAsync() =>
        Summaries()
            .Where(p => p.Available < p.Minimum)
            .OrderBy(p => p.Available).ThenBy(p => p.Name)
            .ToListAsync();

    /// <param name="name">Part of the name, or nothing for every product.</param>
    public Task<List<ProductSummary>> FindProductsAsync(string? name = null)
    {
        var text = name?.Trim() ?? "";
        return Summaries().Where(p => p.Name.Contains(text)).OrderBy(p => p.Name).ToListAsync();
    }

    public Task<bool> HasProductsAsync() => db.Products.AnyAsync();

    public Task<ProductSummary?> FindProductAsync(Guid id) => Summaries().SingleOrDefaultAsync(p => p.Id == id);

    /// <summary>The lots of a product, the first to expire on top.</summary>
    public Task<List<Lot>> FindLotsAsync(Guid productId) =>
        db.Lots.AsNoTracking()
            .Where(l => l.ProductId == productId)
            .OrderBy(l => l.ExpiresOn == null).ThenBy(l => l.ExpiresOn)
            .ToListAsync();

    /// <summary>Adds a product. The same form sent twice adds it once.</summary>
    /// <returns>Its id, or null if there is another product with that name.</returns>
    public async Task<Guid?> AddProductAsync(string name, int minimum)
    {
        var product = new Product { Id = Guid.NewGuid(), Name = name, Minimum = minimum };
        db.Products.Add(product);
        return await TrySaveAsync()
            ? product.Id
            : await db.Products
                .Where(p => p.Name == name && p.Minimum == minimum)
                .Select(p => (Guid?)p.Id)
                .SingleOrDefaultAsync();
    }

    /// <returns>False if there is another product with that name.</returns>
    public async Task<bool> UpdateProductAsync(Guid id, string name, int minimum)
    {
        var product = await db.Products.SingleAsync(p => p.Id == id);
        (product.Name, product.Minimum) = (name, minimum);
        return await TrySaveAsync();
    }

    /// <summary>Adds a lot. The same form sent twice adds it once.</summary>
    /// <returns>False if the product already has a lot that expires that day, with other units.</returns>
    public async Task<bool> AddLotAsync(Guid productId, int units, DateOnly? expiresOn)
    {
        db.Lots.Add(new Lot { Id = Guid.NewGuid(), ProductId = productId, Units = units, ExpiresOn = expiresOn });
        return await TrySaveAsync()
            || await db.Lots.AnyAsync(l => l.ProductId == productId && l.ExpiresOn == expiresOn && l.Units == units);
    }

    /// <summary>Changes the units left of a lot. With none left, the lot is removed.</summary>
    /// <returns>False if the lot is no longer there.</returns>
    public async Task<bool> SetUnitsAsync(Guid productId, Guid lotId, int units)
    {
        var lot = db.Lots.Where(l => l.Id == lotId && l.ProductId == productId);
        if (units == 0)
        {
            await lot.ExecuteDeleteAsync();
            return true;
        }

        return await lot.ExecuteUpdateAsync(set => set.SetProperty(l => l.Units, units)) == 1;
    }

    private IQueryable<ProductSummary> Summaries()
    {
        var today = Today;
        return db.Products.Select(p => new ProductSummary
        {
            Id = p.Id,
            Name = p.Name,
            Minimum = p.Minimum,
            Available = p.Lots.Where(l => l.ExpiresOn == null || l.ExpiresOn >= today).Sum(l => l.Units),
            NextExpiry = p.Lots.Min(l => l.ExpiresOn),
        });
    }

    /// <returns>False if the name of the product or the date of the lot is already taken.</returns>
    private async Task<bool> TrySaveAsync()
    {
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        // The database decides, so two requests at the same time cannot both get through.
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 })
        {
            return false;
        }
    }
}
