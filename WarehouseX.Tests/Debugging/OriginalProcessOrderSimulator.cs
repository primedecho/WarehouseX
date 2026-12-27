#nullable disable
using WarehouseX.App.Data;
using WarehouseX.App.Models;

namespace WarehouseX.Tests.Debugging;

/// <summary>
/// Test-only reproduction of the Coursera ProcessOrder example.
/// This type is not part of the WarehouseX application.
/// Property names follow the WarehouseX models: OrderID and ProductID.
/// </summary>
internal static class OriginalProcessOrderSimulator
{
    public static void ProcessOrder(WarehouseContext db, Order order)
    {
        var product = db.Products.Find(order.ProductID);
        product.Stock -= order.Quantity;
        Console.WriteLine($"Order {order.OrderID} processed.");
    }
}
