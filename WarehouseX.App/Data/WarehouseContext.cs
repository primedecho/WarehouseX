using Microsoft.EntityFrameworkCore;
using WarehouseX.App.Models;

namespace WarehouseX.App.Data;

public class WarehouseContext : DbContext
{
    public WarehouseContext(DbContextOptions<WarehouseContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();

    public DbSet<Order> Orders => Set<Order>();

    public static WarehouseContext Create(string databasePath, QueryCountingInterceptor? interceptor = null)
    {
        var optionsBuilder = new DbContextOptionsBuilder<WarehouseContext>()
            .UseSqlite($"Data Source={databasePath}");

        if (interceptor is not null)
        {
            optionsBuilder.AddInterceptors(interceptor);
        }

        return new WarehouseContext(optionsBuilder.Options);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("Products");
            entity.HasKey(product => product.ProductID);
            entity.Property(product => product.ProductID).ValueGeneratedNever();
            entity.Property(product => product.ProductName).IsRequired();
            entity.Property(product => product.Category).IsRequired();
            entity.Property(product => product.Price).HasColumnType("TEXT");
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("Orders");
            entity.HasKey(order => order.OrderID);
            entity.Property(order => order.OrderID).ValueGeneratedNever();
            entity.HasOne(order => order.Product)
                .WithMany(product => product.Orders)
                .HasForeignKey(order => order.ProductID)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
