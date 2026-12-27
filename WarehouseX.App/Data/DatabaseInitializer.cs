using Microsoft.EntityFrameworkCore;

namespace WarehouseX.App.Data;

public static class DatabaseInitializer
{
    private const int BatchSize = 2_000;

    public static void EnsureCreatedAndSeeded(string databasePath, SyntheticDataOptions? options = null, bool recreate = false)
    {
        options ??= SyntheticDataOptions.Baseline;

        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var context = WarehouseContext.Create(databasePath);

        var databaseExists = File.Exists(databasePath);

        if (recreate)
        {
            context.Database.EnsureDeleted();
            databaseExists = false;
        }

        context.Database.EnsureCreated();

        if (!databaseExists)
        {
            DropBaselineSecondaryIndexes(context);
        }

        if (context.Products.Any())
        {
            return;
        }

        Seed(context, options);
    }

    public static (int ProductCount, int OrderCount) GetCounts(string databasePath)
    {
        using var context = WarehouseContext.Create(databasePath);
        return (context.Products.Count(), context.Orders.Count());
    }

    private static void DropBaselineSecondaryIndexes(WarehouseContext context)
    {
        context.Database.ExecuteSqlRaw("""DROP INDEX IF EXISTS "IX_Orders_ProductID";""");
    }

    private static void Seed(WarehouseContext context, SyntheticDataOptions options)
    {
        context.ChangeTracker.AutoDetectChangesEnabled = false;

        using var transaction = context.Database.BeginTransaction();

        InsertBatches(context, SyntheticDataGenerator.CreateProducts(options));
        InsertBatches(context, SyntheticDataGenerator.CreateOrders(options));

        transaction.Commit();
    }

    private static void InsertBatches<TEntity>(WarehouseContext context, IReadOnlyList<TEntity> entities)
        where TEntity : class
    {
        for (var offset = 0; offset < entities.Count; offset += BatchSize)
        {
            var count = Math.Min(BatchSize, entities.Count - offset);
            for (var index = 0; index < count; index++)
            {
                context.Set<TEntity>().Add(entities[offset + index]);
            }

            context.SaveChanges();
            context.ChangeTracker.Clear();
        }
    }
}
