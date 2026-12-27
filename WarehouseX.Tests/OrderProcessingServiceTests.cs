using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WarehouseX.App.Data;
using WarehouseX.App.Models;
using WarehouseX.App.Orders;
using WarehouseX.App.Optimization;

namespace WarehouseX.Tests;

public class OrderProcessingServiceTests
{
    private string _databasePath = null!;

    [SetUp]
    public void SetUp()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"warehousex-process-{Guid.NewGuid():N}.db");
        SeedProduct(stock: 10);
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
    public void ProcessOrder_NullOrder_ReturnsValidationFailure()
    {
        var result = Process(null);

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Order is required."));
        Assert.That(ReadStock(), Is.EqualTo(10));
    }

    [Test]
    public void ProcessOrder_InvalidProductIdentifier_ReturnsValidationFailure()
    {
        var result = Process(new Order { OrderID = 1, ProductID = 0, Quantity = 1 });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Product identifier must be greater than zero."));
        Assert.That(ReadStock(), Is.EqualTo(10));
    }

    [TestCase(0)]
    [TestCase(-4)]
    public void ProcessOrder_NonPositiveQuantity_ReturnsValidationFailure(int quantity)
    {
        var result = Process(new Order { OrderID = 2, ProductID = 1, Quantity = quantity });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Order quantity must be greater than zero."));
        Assert.That(ReadStock(), Is.EqualTo(10));
    }

    [Test]
    public void ProcessOrder_MissingProduct_ReturnsFailureAndLeavesInventoryUnchanged()
    {
        var result = Process(new Order { OrderID = 3, ProductID = 999, Quantity = 1 });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Product 999 was not found."));
        Assert.That(ReadStock(), Is.EqualTo(10));
        Assert.That(OrderExists(3), Is.False);
    }

    [Test]
    public void ProcessOrder_InsufficientStock_ReturnsFailureAndDoesNotAllowNegativeStock()
    {
        var result = Process(new Order { OrderID = 4, ProductID = 1, Quantity = 15 });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Insufficient stock for product 1."));
        Assert.That(ReadStock(), Is.EqualTo(10));
        Assert.That(OrderExists(4), Is.False);
    }

    [Test]
    public void ProcessOrder_ValidOrder_UpdatesStockPersistsOrderAndReportsSuccess()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        using var context = WarehouseContext.Create(_databasePath);
        var service = new OrderProcessingService(context, output, error);

        var result = service.ProcessOrder(new Order { OrderID = 5, ProductID = 1, Quantity = 3 });

        Assert.That(result.Success, Is.True);
        Assert.That(result.Message, Is.EqualTo("Order 5 processed."));
        Assert.That(output.ToString(), Does.Contain("Order 5 processed."));
        Assert.That(error.ToString(), Is.Empty);
        Assert.That(ReadStock(), Is.EqualTo(7));
        Assert.That(OrderExists(5), Is.True);
    }

    [Test]
    public void ProcessOrder_DisposedContext_ReturnsDatabaseFailureWithoutSuccess()
    {
        var context = WarehouseContext.Create(_databasePath);
        context.Dispose();
        using var output = new StringWriter();
        using var error = new StringWriter();
        var service = new OrderProcessingService(context, output, error);

        var result = service.ProcessOrder(new Order { OrderID = 6, ProductID = 1, Quantity = 1 });

        Assert.That(result.Success, Is.False);
        Assert.That(result.Message, Is.EqualTo("Order processing failed because of a database error."));
        Assert.That(output.ToString(), Does.Not.Contain("processed"));
        Assert.That(error.ToString(), Does.Contain("Order processing failed:"));
        Assert.That(ReadStock(), Is.EqualTo(10));
    }

    [Test]
    public void OptimizedReporting_RemainsAvailableAfterOrderProcessingChanges()
    {
        DatabaseInitializer.EnsureCreatedAndSeeded(
            _databasePath,
            new SyntheticDataOptions { ProductCount = 16, OrderCount = 24, Seed = 8 },
            recreate: true);

        using var output = new StringWriter();
        var measurement = OptimizedOrderReportMeasurer.Measure(_databasePath, output);

        Assert.That(measurement.ProcessedOrders, Is.EqualTo(24));
        Assert.That(measurement.DatabaseQueryCount, Is.EqualTo(1));
        Assert.That(output.ToString(), Does.Contain("Order 1:"));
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
            ProductName = "Debug Widget",
            Category = "Electronics",
            Stock = stock,
            Price = 9.99m
        });
        context.SaveChanges();
    }
}
