# Application optimization

This document records Activity 3 for WarehouseX order reporting. The original implementation was reviewed, alternative retrieval strategies were measured on the same dataset, and one optimized implementation was selected. All figures below are actual measured results.

## Original N+1 problem

The baseline component `OriginalOrderReport` loads every order, then queries `Products` once for each order:

```csharp
var orders = _context.Orders.ToList();

foreach (var order in orders)
{
    Product? product = _context.Products
        .Where(item => item.ProductID == order.ProductID)
        .FirstOrDefault();
}
```

That loop is an N+1 query problem. One query loads the orders, then each order causes another `Products` query. On the 200,000-order dataset, the original implementation issues 200,001 database queries.

The original source remains in `WarehouseX.App/Baseline/OriginalOrderReport.cs` and [docs/examples/Original-Application-Code.txt](../docs/examples/Original-Application-Code.txt).

## Approaches evaluated

Each candidate was executed against the same 20,000-product / 200,000-order dataset. Output was compared with the original implementation. Database query counts were collected with `QueryCountingInterceptor` after initialization and seeding.

| Approach | Database queries | Output matched original | Observed behavior |
| --- | --- | --- | --- |
| Original N+1 loop | 200,001 | Yes | One product query per order |
| Single projected query of orders and related products | 1 | Yes | One join/projection returns only the fields needed for display |
| Load all products into a `Dictionary`, then load orders | 2 | Yes | Two bulk queries and in-memory lookups |
| Load orders, then load required products with `Contains` | 2 | Yes | Two queries, but the large `IN` list was slower on this dataset |

Warm measurements without console output, after one discarded warm-up:

| Run | Original (ms) | Projected query (ms) | Dictionary of all products (ms) |
| --- | --- | --- | --- |
| 1 | 6651.514 | 217.547 | 152.238 |
| 2 | 6379.946 | 213.781 | 158.215 |
| 3 | 6500.192 | 217.013 | 154.134 |
| 4 | 6463.265 | 210.274 | 154.544 |
| 5 | 6274.270 | 198.979 | 142.707 |

The dictionary approach was faster in these runs, but it used two database round trips and kept 20,000 product entities in memory. Loading only the required products also used two queries and measured 1329.450 ms without console output in the earlier comparison.

## Selected implementation

The selected implementation is the single projected query in `WarehouseX.App/Optimization/OptimizedOrderReport.cs`. The exact source is preserved in [docs/examples/Optimized-Application-Code.txt](../docs/examples/Optimized-Application-Code.txt).

It was selected because it:

- Minimizes database round trips to one query
- Uses `AsNoTracking()` for a read-only report
- Projects only order ID, product name, category, quantity, and price
- Streams the result instead of building a second in-memory product dictionary
- Avoids a product query inside the order loop

The dictionary approach remains a valid N+1 fix. It was not selected because the projected query uses fewer round trips and less retained product state, while still producing the same report.

## Output preservation

The optimized implementation writes the same line format as the original report:

```text
Order {OrderID}: {ProductName} | Category: {Category} | Quantity: {Quantity} | Price: {Price}
```

On the full dataset, the original and optimized outputs matched exactly. The first three lines were:

```text
Order 1: Electronics Item 02601 | Category: Electronics | Quantity: 7 | Price: 543.04
Order 2: Automotive Item 16248 | Category: Automotive | Quantity: 9 | Price: 36.51
Order 3: Sports Item 14364 | Category: Sports | Quantity: 6 | Price: 334.21
```

## Testing conditions

| Condition | Value |
| --- | --- |
| Date | 27 December 2026 |
| Operating system | Windows 10.0.26300 |
| Processor | 13th Gen Intel Core i7-13700F |
| .NET SDK | 10.0.405 |
| EF Core SQLite package | 10.0.16 |
| Dataset | 20,000 products, 200,000 orders |
| Database file | `warehousex.db` |
| Command | `dotnet run --project WarehouseX.App -- --compare-app-optimization` |
| Query counting | Starts after initialization and seeding |
| Database-performance timing | `TextWriter.Null`, so console output is excluded |
| End-to-end timing | Same processing plus writing every report line |

Console output overhead is the difference between the timed run that writes every order line and the timed run that discards output.

## Official comparison

These figures are **actual measured results**.

| Run | Output matches | Original queries | Optimized queries | Original without output (ms) | Optimized without output (ms) | Original with output (ms) | Optimized with output (ms) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 | True | 200,001 | 1 | 6105.806 | 206.068 | 8366.373 | 426.156 |
| 2 | True | 200,001 | 1 | 6253.936 | 218.880 | 8284.899 | 420.677 |
| 3 | True | 200,001 | 1 | 5913.572 | 190.566 | 8272.469 | 415.209 |

| Metric | Original | Optimized |
| --- | --- | --- |
| Processed orders | 200,000 | 200,000 |
| Database queries | 200,001 | 1 |
| Median time without output | 6105.806 ms | 206.068 ms |
| Median time with output | 8284.899 ms | 420.677 ms |

Without console output, the optimized implementation reduced measured processing time from about 6.1 seconds to about 0.21 seconds on this dataset. With console output included, the optimized run still spent additional time writing 200,000 lines, which is why the with-output measurement is higher than the database-only measurement.

## Conclusion

The original reporting loop created one `Products` query per order. The optimized implementation replaces that pattern with one no-tracking projected query, preserves the original output for valid orders, and reduces the measured query count from 200,001 to 1.

## Final regression verification

A later verification run on 27 December 2026 compared the original and optimized reports on the same 20,000-product / 200,000-order dataset. That run used `dotnet run --project WarehouseX.App -c Release -- --compare-app-optimization`.

Observed results:

| Metric | Original | Optimized |
| --- | --- | --- |
| Output matches | True | True |
| Processed orders | 200,000 | 200,000 |
| Database queries | 200,001 | 1 |
| Time without output | 5816.413 ms | 189.305 ms |
| Time with output | 19506.575 ms | 864.122 ms |

The official Activity 3 figures above remain the measurements from the optimization stage. This later run confirms that the optimized report still matches the original output, still uses one database query, and still completes substantially faster on this dataset. It does not replace the earlier official timings.

