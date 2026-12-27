using Microsoft.Data.Sqlite;
using WarehouseX.App.Baseline;
using WarehouseX.App.Data;

namespace WarehouseX.Tests;

public class OriginalOrderReportTests
{
    private string _databasePath = null!;

    [SetUp]
    public void SetUp()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"warehousex-app-baseline-{Guid.NewGuid():N}.db");
    }

    [TearDown]
    public void TearDown()
    {
        SqliteConnection.ClearAllPools();
        GC.Collect();
        GC.WaitForPendingFinalizers();

        foreach (var path in new[] { _databasePath, _databasePath + "-shm", _databasePath + "-wal" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Test]
    public void OriginalOrderReport_QueriesProductsOncePerOrder()
    {
        var options = new SyntheticDataOptions
        {
            ProductCount = 16,
            OrderCount = 40,
            Seed = 5
        };

        DatabaseInitializer.EnsureCreatedAndSeeded(_databasePath, options, recreate: true);

        using var output = new StringWriter();
        var measurement = OriginalOrderReportMeasurer.Measure(_databasePath, output);

        Assert.That(measurement.ProcessedOrders, Is.EqualTo(options.OrderCount));
        Assert.That(measurement.DatabaseQueryCount, Is.EqualTo(options.OrderCount + 1));
        Assert.That(measurement.TotalProcessingTimeMilliseconds, Is.GreaterThan(0));
        Assert.That(output.ToString(), Does.Contain("Order 1:"));
    }

    [Test]
    public void OriginalApplicationCodeExample_PreservesTheBaselineImplementation()
    {
        var examplePath = Path.Combine(DatabasePaths.FindRepositoryRoot(), "docs", "examples", "Original-Application-Code.txt");
        var example = File.ReadAllText(examplePath);

        Assert.That(example, Does.Contain("class OriginalOrderReport"));
        Assert.That(example, Does.Contain("_context.Orders.ToList()"));
        Assert.That(example, Does.Contain("_context.Products"));
        Assert.That(example, Does.Contain("item.ProductID == order.ProductID"));
    }
}
