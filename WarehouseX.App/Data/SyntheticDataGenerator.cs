using WarehouseX.App.Models;

namespace WarehouseX.App.Data;

public static class SyntheticDataGenerator
{
    public static readonly string[] Categories =
    [
        "Electronics",
        "Clothing",
        "Home",
        "Sports",
        "Toys",
        "Books",
        "Garden",
        "Automotive"
    ];

    public static IReadOnlyList<Product> CreateProducts(SyntheticDataOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.ProductCount);

        var random = new Random(options.Seed);
        var products = new List<Product>(options.ProductCount);

        for (var productId = 1; productId <= options.ProductCount; productId++)
        {
            var category = Categories[(productId - 1) % Categories.Length];
            products.Add(new Product
            {
                ProductID = productId,
                ProductName = $"{category} Item {productId:D5}",
                Category = category,
                Stock = random.Next(0, 501),
                Price = decimal.Round((decimal)(random.NextDouble() * 998d + 1d), 2)
            });
        }

        return products;
    }

    public static IReadOnlyList<Order> CreateOrders(SyntheticDataOptions options)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.ProductCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.OrderCount);

        var random = new Random(options.Seed + 1);
        var orders = new List<Order>(options.OrderCount);

        for (var orderId = 1; orderId <= options.OrderCount; orderId++)
        {
            orders.Add(new Order
            {
                OrderID = orderId,
                ProductID = random.Next(1, options.ProductCount + 1),
                Quantity = random.Next(1, 21)
            });
        }

        return orders;
    }
}
