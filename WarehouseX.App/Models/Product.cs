namespace WarehouseX.App.Models;

public class Product
{
    public int ProductID { get; set; }

    public string ProductName { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public int Stock { get; set; }

    public decimal Price { get; set; }

    public ICollection<Order> Orders { get; set; } = new List<Order>();
}
