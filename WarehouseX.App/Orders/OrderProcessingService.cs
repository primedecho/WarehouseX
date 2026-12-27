using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using WarehouseX.App.Data;
using WarehouseX.App.Models;

namespace WarehouseX.App.Orders;

public sealed class OrderProcessingService
{
    private readonly WarehouseContext _context;
    private readonly TextWriter _output;
    private readonly TextWriter _error;

    public OrderProcessingService(WarehouseContext context, TextWriter output, TextWriter error)
    {
        _context = context;
        _output = output;
        _error = error;
    }

    public OrderProcessResult ProcessOrder(Order? order)
    {
        if (order is null)
        {
            return Fail("Order is required.");
        }

        if (order.ProductID <= 0)
        {
            return Fail("Product identifier must be greater than zero.");
        }

        if (order.Quantity <= 0)
        {
            return Fail("Order quantity must be greater than zero.");
        }

        try
        {
            using var transaction = _context.Database.BeginTransaction();

            var product = _context.Products.Find(order.ProductID);
            if (product is null)
            {
                transaction.Rollback();
                return Fail($"Product {order.ProductID} was not found.");
            }

            if (product.Stock < order.Quantity)
            {
                transaction.Rollback();
                return Fail($"Insufficient stock for product {order.ProductID}.");
            }

            product.Stock -= order.Quantity;

            if (!_context.Orders.Any(existing => existing.OrderID == order.OrderID))
            {
                _context.Orders.Add(order);
            }

            _context.SaveChanges();
            transaction.Commit();

            var successMessage = $"Order {order.OrderID} processed.";
            _output.WriteLine(successMessage);
            return OrderProcessResult.Succeeded(successMessage);
        }
        catch (Exception exception) when (IsDatabaseFailure(exception))
        {
            _error.WriteLine($"Order processing failed: {exception.Message}");
            return OrderProcessResult.Failed("Order processing failed because of a database error.");
        }
    }

    private OrderProcessResult Fail(string message)
    {
        _error.WriteLine(message);
        return OrderProcessResult.Failed(message);
    }

    private static bool IsDatabaseFailure(Exception exception)
    {
        return exception is DbUpdateException
            or DbException
            or ObjectDisposedException
            or InvalidOperationException;
    }
}
