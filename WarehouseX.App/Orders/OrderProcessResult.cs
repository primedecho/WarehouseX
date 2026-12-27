namespace WarehouseX.App.Orders;

public sealed class OrderProcessResult
{
    private OrderProcessResult(bool success, string message)
    {
        Success = success;
        Message = message;
    }

    public bool Success { get; }

    public string Message { get; }

    public static OrderProcessResult Succeeded(string message)
    {
        return new OrderProcessResult(true, message);
    }

    public static OrderProcessResult Failed(string message)
    {
        return new OrderProcessResult(false, message);
    }
}
