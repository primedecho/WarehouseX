using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WarehouseX.App.Data;
using WarehouseX.App.Models;
using WarehouseX.Tests.Debugging;

namespace WarehouseX.Tests;

public class ProcessOrderDebuggingTests
{
    private string _databasePath = null!;

    [SetUp]
    public void SetUp()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"warehousex-debug-{Guid.NewGuid():N}.db");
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
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
            }
        }
    }

    [Test]
    public void ProcessOrder_NullOrder_ThrowsNullReferenceException()
    {
        using var context = WarehouseContext.Create(_databasePath);

        Assert.Throws<NullReferenceException>(() => OriginalProcessOrderSimulator.ProcessOrder(context, null!));
    }

    [Test]
    public void ProcessOrder_MissingProduct_ThrowsNullReferenceException()
    {
        using var context = WarehouseContext.Create(_databasePath);
        var order = new Order { OrderID = 1, ProductID = 999, Quantity = 1 };

        Assert.Throws<NullReferenceException>(() => OriginalProcessOrderSimulator.ProcessOrder(context, order));
    }

    [Test]
    public void ProcessOrder_ZeroQuantity_ReportsSuccessWithoutChangingStock()
    {
        using var context = WarehouseContext.Create(_databasePath);
        var order = new Order { OrderID = 2, ProductID = 1, Quantity = 0 };
        var output = CaptureConsole(() => OriginalProcessOrderSimulator.ProcessOrder(context, order));

        Assert.That(output, Does.Contain("Order 2 processed."));
        Assert.That(context.Products.Find(1)!.Stock, Is.EqualTo(10));
    }

    [Test]
    public void ProcessOrder_NegativeQuantity_IncreasesStockAndReportsSuccess()
    {
        using var context = WarehouseContext.Create(_databasePath);
        var order = new Order { OrderID = 3, ProductID = 1, Quantity = -4 };
        var output = CaptureConsole(() => OriginalProcessOrderSimulator.ProcessOrder(context, order));

        Assert.That(output, Does.Contain("Order 3 processed."));
        Assert.That(context.Products.Find(1)!.Stock, Is.EqualTo(14));
    }

    [Test]
    public void ProcessOrder_InsufficientStock_AllowsNegativeStockAndReportsSuccess()
    {
        using var context = WarehouseContext.Create(_databasePath);
        var order = new Order { OrderID = 4, ProductID = 1, Quantity = 15 };
        var output = CaptureConsole(() => OriginalProcessOrderSimulator.ProcessOrder(context, order));

        Assert.That(output, Does.Contain("Order 4 processed."));
        Assert.That(context.Products.Find(1)!.Stock, Is.EqualTo(-5));
    }

    [Test]
    public void ProcessOrder_DisposedContext_ThrowsDatabaseFailure()
    {
        var context = WarehouseContext.Create(_databasePath);
        context.Dispose();
        var order = new Order { OrderID = 5, ProductID = 1, Quantity = 1 };

        Assert.Throws<ObjectDisposedException>(() => OriginalProcessOrderSimulator.ProcessOrder(context, order));
    }

    [Test]
    public void ProcessOrder_DoesNotPersistStockChange()
    {
        using (var context = WarehouseContext.Create(_databasePath))
        {
            var order = new Order { OrderID = 6, ProductID = 1, Quantity = 3 };
            var output = CaptureConsole(() => OriginalProcessOrderSimulator.ProcessOrder(context, order));

            Assert.That(output, Does.Contain("Order 6 processed."));
            Assert.That(context.Products.Find(1)!.Stock, Is.EqualTo(7));
        }

        using var reloaded = WarehouseContext.Create(_databasePath);
        Assert.That(reloaded.Products.AsNoTracking().Single(product => product.ProductID == 1).Stock, Is.EqualTo(10));
    }

    [Test]
    public void ProcessOrder_ReportsSuccessEvenThoughStockWasNotSaved()
    {
        using var context = WarehouseContext.Create(_databasePath);
        var order = new Order { OrderID = 7, ProductID = 1, Quantity = 2 };
        var output = CaptureConsole(() => OriginalProcessOrderSimulator.ProcessOrder(context, order));

        Assert.That(output, Does.Contain("Order 7 processed."));

        using var reloaded = WarehouseContext.Create(_databasePath);
        Assert.That(reloaded.Products.AsNoTracking().Single(product => product.ProductID == 1).Stock, Is.EqualTo(10));
    }

    [Test]
    public void Application_DoesNotExposeOriginalProcessOrderSimulator()
    {
        var appAssembly = typeof(WarehouseContext).Assembly;
        var simulatorTypes = appAssembly
            .GetTypes()
            .Where(type => type.Name.Contains("OriginalProcessOrder", StringComparison.Ordinal))
            .ToList();

        Assert.That(simulatorTypes, Is.Empty);
        Assert.That(appAssembly.GetType("WarehouseX.App.Orders.OrderProcessingService"), Is.Not.Null);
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

    private static string CaptureConsole(Action action)
    {
        var original = Console.Out;
        using var writer = new StringWriter();
        Console.SetOut(writer);
        try
        {
            action();
            return writer.ToString();
        }
        finally
        {
            Console.SetOut(original);
        }
    }
}
