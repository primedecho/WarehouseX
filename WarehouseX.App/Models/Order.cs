namespace WarehouseX.App.Models;

public class Order
{
    public int OrderID { get; set; }

    public int ProductID { get; set; }

    public int Quantity { get; set; }

    public Product Product { get; set; } = null!;
}
