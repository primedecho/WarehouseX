using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WarehouseX.App.Data;
using WarehouseX.App.Models;

namespace WarehouseX.Tests;

public class DatabaseBaselineTests
{
    private string _databasePath = null!;

    [SetUp]
    public void SetUp()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"warehousex-tests-{Guid.NewGuid():N}.db");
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
    public void SyntheticData_IsReproducibleForTheSameSeed()
    {
        var options = new SyntheticDataOptions
        {
            ProductCount = 40,
            OrderCount = 120,
            Seed = SyntheticDataOptions.BaselineSeed
        };

        var firstProducts = SyntheticDataGenerator.CreateProducts(options);
        var secondProducts = SyntheticDataGenerator.CreateProducts(options);
        var firstOrders = SyntheticDataGenerator.CreateOrders(options);
        var secondOrders = SyntheticDataGenerator.CreateOrders(options);

        Assert.That(secondProducts.Select(product => product.ProductName), Is.EqualTo(firstProducts.Select(product => product.ProductName)));
        Assert.That(secondProducts.Select(product => product.Stock), Is.EqualTo(firstProducts.Select(product => product.Stock)));
        Assert.That(secondProducts.Select(product => product.Price), Is.EqualTo(firstProducts.Select(product => product.Price)));
        Assert.That(secondOrders.Select(order => order.ProductID), Is.EqualTo(firstOrders.Select(order => order.ProductID)));
        Assert.That(secondOrders.Select(order => order.Quantity), Is.EqualTo(firstOrders.Select(order => order.Quantity)));
    }

    [Test]
    public void DatabaseInitializer_CreatesRelatedProductsAndOrders()
    {
        var options = new SyntheticDataOptions
        {
            ProductCount = 32,
            OrderCount = 80,
            Seed = 11
        };

        DatabaseInitializer.EnsureCreatedAndSeeded(_databasePath, options, recreate: true);

        using var context = WarehouseContext.Create(_databasePath);
        var productCount = context.Products.Count();
        var orderCount = context.Orders.Count();
        var sampleOrder = context.Orders.Include(order => order.Product).OrderBy(order => order.OrderID).First();

        Assert.That(productCount, Is.EqualTo(options.ProductCount));
        Assert.That(orderCount, Is.EqualTo(options.OrderCount));
        Assert.That(sampleOrder.Product, Is.Not.Null);
        Assert.That(sampleOrder.Product.ProductID, Is.EqualTo(sampleOrder.ProductID));
        Assert.That(context.Products.Include(product => product.Orders).Any(product => product.Orders.Count > 0), Is.True);
    }

    [Test]
    public void BaselineSchema_HasPrimaryKeysAndNoOptimizationIndexes()
    {
        DatabaseInitializer.EnsureCreatedAndSeeded(
            _databasePath,
            new SyntheticDataOptions { ProductCount = 16, OrderCount = 24, Seed = 3 },
            recreate: true);

        using var connection = new SqliteConnection($"Data Source={_databasePath}");
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT type, name, sql
            FROM sqlite_master
            WHERE name IN ('Products', 'Orders')
               OR type = 'index'
            ORDER BY type, name;
            """;

        var objects = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            objects.Add($"{reader.GetString(0)}:{reader.GetString(1)}:{reader.GetValue(2)}");
        }

        Assert.That(objects, Has.Some.Contains("table:Products:"));
        Assert.That(objects, Has.Some.Contains("table:Orders:"));
        Assert.That(objects, Has.Some.Contains("PRIMARY KEY"));
        Assert.That(objects.Where(item => item.StartsWith("index:", StringComparison.Ordinal)), Is.Empty);
    }

    [Test]
    public void OriginalQuery_MatchesThePreservedCourseraStatement()
    {
        var sqlPath = Path.Combine(DatabasePaths.GetSqlDirectory(), "02-Original-Query.sql");
        var fileSql = File.ReadAllText(sqlPath).Replace("\r\n", "\n").Trim();
        var expectedSql = OriginalQuery.Sql.Replace("\r\n", "\n").Trim();

        Assert.That(fileSql, Is.EqualTo(expectedSql));
        Assert.That(fileSql, Does.Contain("WHERE p.Category = 'Electronics'"));
        Assert.That(fileSql, Does.Contain("GROUP BY p.ProductName"));
        Assert.That(fileSql, Does.Contain("ORDER BY TotalSold DESC"));
    }

    [Test]
    public void OriginalQuery_ReturnsElectronicsTotalsFromTheBaselineDatabase()
    {
        var options = new SyntheticDataOptions
        {
            ProductCount = 40,
            OrderCount = 200,
            Seed = 21
        };

        DatabaseInitializer.EnsureCreatedAndSeeded(_databasePath, options, recreate: true);

        var report = SqlBaselineMeasurer.Measure(_databasePath, OriginalQuery.Sql);

        Assert.That(report.ResultRowCount, Is.GreaterThan(0));
        Assert.That(report.QueryPlan, Is.Not.Empty);
        Assert.That(report.TopRows, Is.Not.Empty);
        Assert.That(report.TopRows[0].ProductName, Does.StartWith("Electronics"));
        Assert.That(report.TimingsMilliseconds, Has.Count.EqualTo(SqlBaselineMeasurer.MeasuredRuns));
    }
}
