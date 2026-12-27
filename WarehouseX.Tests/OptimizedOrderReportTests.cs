using Microsoft.Data.Sqlite;
using WarehouseX.App.Baseline;
using WarehouseX.App.Data;
using WarehouseX.App.Optimization;

namespace WarehouseX.Tests;

public class OptimizedOrderReportTests
{
    private string _databasePath = null!;

    [SetUp]
    public void SetUp()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"warehousex-app-opt-{Guid.NewGuid():N}.db");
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
    public void OptimizedOrderReport_UsesOneQueryAndMatchesOriginalOutput()
    {
        var options = new SyntheticDataOptions
        {
            ProductCount = 16,
            OrderCount = 40,
            Seed = 5
        };

        DatabaseInitializer.EnsureCreatedAndSeeded(_databasePath, options, recreate: true);

        using var originalOutput = new StringWriter();
        using var optimizedOutput = new StringWriter();
        var original = OriginalOrderReportMeasurer.Measure(_databasePath, originalOutput);
        var optimized = OptimizedOrderReportMeasurer.Measure(_databasePath, optimizedOutput);

        Assert.That(optimized.ProcessedOrders, Is.EqualTo(options.OrderCount));
        Assert.That(optimized.DatabaseQueryCount, Is.EqualTo(1));
        Assert.That(original.DatabaseQueryCount, Is.EqualTo(options.OrderCount + 1));
        Assert.That(optimizedOutput.ToString(), Is.EqualTo(originalOutput.ToString()));
    }

    [Test]
    public void OptimizedApplicationCodeExample_PreservesTheOptimizedImplementation()
    {
        var examplePath = Path.Combine(DatabasePaths.FindRepositoryRoot(), "docs", "examples", "Optimized-Application-Code.txt");
        var sourcePath = Path.Combine(DatabasePaths.FindRepositoryRoot(), "WarehouseX.App", "Optimization", "OptimizedOrderReport.cs");
        var example = File.ReadAllText(examplePath).Replace("\r\n", "\n").Trim();
        var source = File.ReadAllText(sourcePath).Replace("\r\n", "\n").Trim();

        Assert.That(example, Is.EqualTo(source));
        Assert.That(example, Does.Contain("AsNoTracking()"));
        Assert.That(example, Does.Contain("order.Product.ProductName"));
    }
}
