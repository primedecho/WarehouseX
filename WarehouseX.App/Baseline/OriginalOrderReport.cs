using WarehouseX.App.Data;
using WarehouseX.App.Models;

namespace WarehouseX.App.Baseline;

/// <summary>
/// Baseline order reporting implementation.
/// For every order, this component independently queries the Products table.
/// </summary>
public sealed class OriginalOrderReport
{
    private readonly WarehouseContext _context;
    private readonly TextWriter _output;

    public OriginalOrderReport(WarehouseContext context, TextWriter output)
    {
        _context = context;
        _output = output;
    }

    public int ProcessOrders()
    {
        var processedOrders = 0;
        var orders = _context.Orders.ToList();

        foreach (var order in orders)
        {
            Product? product = _context.Products
                .Where(item => item.ProductID == order.ProductID)
                .FirstOrDefault();

            _output.WriteLine(
                $"Order {order.OrderID}: {product!.ProductName} | Category: {product.Category} | Quantity: {order.Quantity} | Price: {product.Price}");

            processedOrders++;
        }

        return processedOrders;
    }
}
