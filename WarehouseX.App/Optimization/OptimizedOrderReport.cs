using Microsoft.EntityFrameworkCore;
using WarehouseX.App.Data;

namespace WarehouseX.App.Optimization;

/// <summary>
/// Optimized order reporting implementation.
/// Retrieves order and product details with one projected, no-tracking query.
/// </summary>
public sealed class OptimizedOrderReport
{
    private readonly WarehouseContext _context;
    private readonly TextWriter _output;

    public OptimizedOrderReport(WarehouseContext context, TextWriter output)
    {
        _context = context;
        _output = output;
    }

    public int ProcessOrders()
    {
        var processedOrders = 0;
        var orderDetails = _context.Orders
            .AsNoTracking()
            .Select(order => new OrderReportLine(
                order.OrderID,
                order.Product.ProductName,
                order.Product.Category,
                order.Quantity,
                order.Product.Price));

        foreach (var detail in orderDetails)
        {
            _output.WriteLine(
                $"Order {detail.OrderID}: {detail.ProductName} | Category: {detail.Category} | Quantity: {detail.Quantity} | Price: {detail.Price}");

            processedOrders++;
        }

        return processedOrders;
    }
}

public sealed record OrderReportLine(
    int OrderID,
    string ProductName,
    string Category,
    int Quantity,
    decimal Price);
