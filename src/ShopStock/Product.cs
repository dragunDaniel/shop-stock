namespace ShopStock;

public class Product
{
    public const int MaxNameLength = 100;

    public Guid Id { get; init; }
    public required string Name { get; set; }

    /// <summary>With fewer units than this, it has to be restocked.</summary>
    public int Minimum { get; set; }
    public List<Lot> Lots { get; } = [];
}

/// <summary>The units of a product that expire on the same day.</summary>
public class Lot
{
    public const int MaxUnits = 99_999;

    public Guid Id { get; init; }
    public Guid ProductId { get; init; }
    public Product Product { get; init; } = null!;

    /// <summary>The units left. With none left, the lot is removed.</summary>
    public int Units { get; init; }

    /// <summary>The last day on which it can be sold, or null if it does not expire.</summary>
    public DateOnly? ExpiresOn { get; init; }
}

public class ProductSummary
{
    public Guid Id { get; init; }
    public required string Name { get; init; }
    public int Minimum { get; init; }

    /// <summary>The units that have not expired.</summary>
    public int Available { get; init; }
    public DateOnly? NextExpiry { get; init; }
    public bool NeedsRestock => Available < Minimum;
}
