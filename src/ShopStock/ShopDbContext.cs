using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ShopStock;

public class ShopDbContext(DbContextOptions<ShopDbContext> options) : IdentityUserContext<IdentityUser>(options)
{
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Lot> Lots => Set<Lot>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Product>(product =>
        {
            product.Property(p => p.Id).ValueGeneratedNever();
            // Spanish order. It ignores case and accents, so "cafe" finds "Café" and cannot be added next to it.
            product.Property(p => p.Name).HasMaxLength(Product.MaxNameLength).UseCollation("Modern_Spanish_CI_AI");
            product.HasIndex(p => p.Name).IsUnique();
        });

        builder.Entity<Lot>(lot =>
        {
            lot.Property(l => l.Id).ValueGeneratedNever();
            // Without a filter it covers the lots that do not expire too: a product has one at most.
            lot.HasIndex(l => new { l.ProductId, l.ExpiresOn }).IsUnique().HasFilter(null);
            lot.HasIndex(l => l.ExpiresOn);
        });
    }
}
