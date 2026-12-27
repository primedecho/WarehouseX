using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WarehouseX.App.Baseline;
using WarehouseX.App.Data;
using WarehouseX.App.Models;
using WarehouseX.App.Optimization;
using WarehouseX.App.Orders;

namespace WarehouseX.Tests;

public class FinalRegressionTests
{
    private string _databasePath = null!;

    [SetUp]
    public void SetUp()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"warehousex-final-{Guid.NewGuid():N}.db");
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
    public void SuccessfulOrderProcessing_UpdatesStockAndReportsSuccess()
    {
        SeedProduct(stock: 10);

        var result = Process(new Order { OrderID = 11, ProductID = 1, Quantity = 4 });

        Assert.That(result.Success, Is.True);
        Assert.That(result.Message, Is.EqualTo("Order 11 processed."));
        Assert.That(ReadStock(), Is.EqualTo(6));
    }

    [Test]
    public void NullOrderInput_IsRejectedWithoutChangingInventory()
    {
        SeedProduct(stock: 10);

        var result = Process(null);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Order is required."));
        Assert.That(ReadStock(), Is.EqualTo(10));
    }

    [Test]
    public void NonexistentProduct_IsRejectedWithoutChangingInventory()
    {
        SeedProduct(stock: 10);

        var result = Process(new Order { OrderID = 12, ProductID = 404, Quantity = 1 });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Product 404 was not found."));
        Assert.That(ReadStock(), Is.EqualTo(10));
        Assert.That(OrderExists(12), Is.False);
    }

    [Test]
    public void ZeroOrderQuantity_IsRejectedWithoutChangingInventory()
    {
        SeedProduct(stock: 10);

        var result = Process(new Order { OrderID = 13, ProductID = 1, Quantity = 0 });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Order quantity must be greater than zero."));
        Assert.That(ReadStock(), Is.EqualTo(10));
        Assert.That(OrderExists(13), Is.False);
    }

    [Test]
    public void NegativeOrderQuantity_IsRejectedWithoutChangingInventory()
    {
        SeedProduct(stock: 10);

        var result = Process(new Order { OrderID = 14, ProductID = 1, Quantity = -2 });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Order quantity must be greater than zero."));
        Assert.That(ReadStock(), Is.EqualTo(10));
        Assert.That(OrderExists(14), Is.False);
    }

    [Test]
    public void InsufficientStock_IsRejectedAndDoesNotCreateNegativeInventory()
    {
        SeedProduct(stock: 10);

        var result = Process(new Order { OrderID = 15, ProductID = 1, Quantity = 11 });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Insufficient stock for product 1."));
        Assert.That(ReadStock(), Is.EqualTo(10));
        Assert.That(ReadStock(), Is.GreaterThanOrEqualTo(0));
        Assert.That(OrderExists(15), Is.False);
    }

    [Test]
    public void ExactAvailableStock_SucceedsAndLeavesZeroStock()
    {
        SeedProduct(stock: 10);

        var result = Process(new Order { OrderID = 16, ProductID = 1, Quantity = 10 });

        Assert.That(result.Success, Is.True);
        Assert.That(ReadStock(), Is.EqualTo(0));
        Assert.That(OrderExists(16), Is.True);
    }

    [Test]
    public void SuccessfulDatabasePersistence_SurvivesANewContext()
    {
        SeedProduct(stock: 10);
        Process(new Order { OrderID = 17, ProductID = 1, Quantity = 3 });

        using var reloaded = WarehouseContext.Create(_databasePath);
        var product = reloaded.Products.AsNoTracking().Single(item => item.ProductID == 1);
        var order = reloaded.Orders.AsNoTracking().Single(item => item.OrderID == 17);

        Assert.That(product.Stock, Is.EqualTo(7));
        Assert.That(order.ProductID, Is.EqualTo(1));
        Assert.That(order.Quantity, Is.EqualTo(3));
    }

    [Test]
    public void DatabaseOperationFailure_DoesNotReportSuccessOrChangeInventory()
    {
        SeedProduct(stock: 10);
        var context = WarehouseContext.Create(_databasePath);
        context.Dispose();

        using var output = new StringWriter();
        using var error = new StringWriter();
        var service = new OrderProcessingService(context, output, error);
        var result = service.ProcessOrder(new Order { OrderID = 18, ProductID = 1, Quantity = 1 });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Order processing failed because of a database error."));
        Assert.That(output.ToString(), Does.Not.Contain("processed"));
        Assert.That(ReadStock(), Is.EqualTo(10));
        Assert.That(OrderExists(18), Is.False);
    }

    [Test]
    public void InvalidInventoryChanges_ArePreventedForRejectedOrders()
    {
        SeedProduct(stock: 10);

        Process(null);
        Process(new Order { OrderID = 19, ProductID = 1, Quantity = 0 });
        Process(new Order { OrderID = 20, ProductID = 1, Quantity = -1 });
        Process(new Order { OrderID = 21, ProductID = 404, Quantity = 1 });
        Process(new Order { OrderID = 22, ProductID = 1, Quantity = 50 });

        Assert.That(ReadStock(), Is.EqualTo(10));
        Assert.That(ReadStock(), Is.GreaterThanOrEqualTo(0));
        Assert.That(OrderExists(19), Is.False);
        Assert.That(OrderExists(20), Is.False);
        Assert.That(OrderExists(21), Is.False);
        Assert.That(OrderExists(22), Is.False);
    }

    [Test]
    public void OriginalAndOptimizedReportingResults_Match()
    {
        SeedCatalog(productCount: 16, orderCount: 40, seed: 5);

        using var originalOutput = new StringWriter();
        using var optimizedOutput = new StringWriter();
        OriginalOrderReportMeasurer.Measure(_databasePath, originalOutput);
        OptimizedOrderReportMeasurer.Measure(_databasePath, optimizedOutput);

        Assert.That(optimizedOutput.ToString(), Is.EqualTo(originalOutput.ToString()));
    }

    [Test]
    public void OptimizedReporting_ReducesDatabaseQueryCounts()
    {
        SeedCatalog(productCount: 16, orderCount: 40, seed: 5);

        var original = OriginalOrderReportMeasurer.Measure(_databasePath, TextWriter.Null);
        var optimized = OptimizedOrderReportMeasurer.Measure(_databasePath, TextWriter.Null);

        Assert.That(original.DatabaseQueryCount, Is.EqualTo(41));
        Assert.That(optimized.DatabaseQueryCount, Is.EqualTo(1));
        Assert.That(optimized.DatabaseQueryCount, Is.LessThan(original.DatabaseQueryCount));
    }

    [Test]
    public void OriginalAndOptimizedSqlResults_Match()
    {
        SeedCatalog(productCount: 40, orderCount: 200, seed: 21);
        SqlScriptRunner.ExecuteFile(_databasePath, Path.Combine(DatabasePaths.GetSqlDirectory(), "03-Indexes.sql"));

        var originalQuery = File.ReadAllText(Path.Combine(DatabasePaths.GetSqlDirectory(), "02-Original-Query.sql"));
        var optimizedQuery = File.ReadAllText(Path.Combine(DatabasePaths.GetSqlDirectory(), "04-Optimized-Query.sql"));

        Assert.That(SqlOptimizationComparer.ResultsMatch(_databasePath, originalQuery, optimizedQuery), Is.True);
    }

    [Test]
    public void SqlOptimizationIndexes_RemainPresentAfterApply()
    {
        SeedCatalog(productCount: 24, orderCount: 60, seed: 9);
        SqlScriptRunner.ExecuteFile(_databasePath, Path.Combine(DatabasePaths.GetSqlDirectory(), "03-Indexes.sql"));

        using var connection = new SqliteConnection($"Data Source={_databasePath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'index' ORDER BY name;";

        var indexes = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            indexes.Add(reader.GetString(0));
        }

        Assert.That(indexes, Does.Contain("IX_Products_Category_ProductID_ProductName"));
        Assert.That(indexes, Does.Contain("IX_Orders_ProductID_Quantity"));
    }

    private OrderProcessResult Process(Order? order)
    {
        using var context = WarehouseContext.Create(_databasePath);
        var service = new OrderProcessingService(context, TextWriter.Null, TextWriter.Null);
        return service.ProcessOrder(order);
    }

    private int ReadStock()
    {
        using var context = WarehouseContext.Create(_databasePath);
        return context.Products.AsNoTracking().Single(product => product.ProductID == 1).Stock;
    }

    private bool OrderExists(int orderId)
    {
        using var context = WarehouseContext.Create(_databasePath);
        return context.Orders.AsNoTracking().Any(order => order.OrderID == orderId);
    }

    private void SeedProduct(int stock)
    {
        using var context = WarehouseContext.Create(_databasePath);
        context.Database.EnsureDeleted();
        context.Database.EnsureCreated();
        context.Products.Add(new Product
        {
            ProductID = 1,
            ProductName = "Final Widget",
            Category = "Electronics",
            Stock = stock,
            Price = 12.50m
        });
        context.SaveChanges();
    }

    private void SeedCatalog(int productCount, int orderCount, int seed)
    {
        DatabaseInitializer.EnsureCreatedAndSeeded(
            _databasePath,
            new SyntheticDataOptions
            {
                ProductCount = productCount,
                OrderCount = orderCount,
                Seed = seed
            },
            recreate: true);
    }
}
