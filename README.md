# WarehouseX

## Project overview

WarehouseX is a .NET 10 order-management project that starts from slow SQL, redundant application queries, and unreliable order processing, then measures and improves each area.

The completed system includes:

- A reproducible SQLite inventory and order database
- The original Electronics sales query and a revised query with covering indexes
- The original N+1 order report and an optimized single-query report
- A corrected `ProcessOrder` service with validation, persistence, and error handling
- NUnit regression tests that use isolated temporary SQLite databases
- Recorded benchmark and test results from actual runs on this machine

Public repository: [https://github.com/primedecho/WarehouseX](https://github.com/primedecho/WarehouseX)

Coursera submission files are in [`submission/`](submission/). The mapping from those files to the five grading questions is in [`submission/README.md`](submission/README.md). AI-assisted development is described in [`REFLECTION.md`](REFLECTION.md).

## Application architecture

```text
WarehouseX/
├── WarehouseX.sln
├── WarehouseX.App/                  C# console application
│   ├── Baseline/                    Original N+1 order reporting logic
│   ├── Optimization/                Optimized order reporting logic
│   ├── Orders/                      Corrected order processing service
│   ├── Models/                      Product and Order models
│   └── Data/                        EF Core context, seed data, SQL measurement
├── WarehouseX.Tests/                NUnit test project
├── docs/
│   ├── Optimization-Plan.md
│   ├── Debugging-Analysis.md
│   ├── Final-Testing.md
│   └── examples/
├── sql/
│   ├── 01-Schema.sql
│   ├── 02-Original-Query.sql
│   ├── 03-Indexes.sql
│   └── 04-Optimized-Query.sql
├── benchmarks/
│   ├── 01-SQL-Baseline.md
│   ├── 02-SQL-Optimization.md
│   ├── 03-Application-Baseline.md
│   └── 04-Application-Optimization.md
├── submission/                      Coursera submission artifacts
│   ├── README.md
│   ├── 01-Optimization-Plan.txt
│   ├── 02-Revised-SQL-Query.txt
│   ├── 03-Optimized-Application-Code.txt
│   ├── 04-Debugged-Application-Code.txt
│   └── 05-Reflective-Summary.txt
├── REFLECTION.md
├── global.json
├── .gitignore
└── README.md
```

Runtime flow:

1. `Program.cs` opens or recreates `warehousex.db` and seeds 20,000 products and 200,000 orders when needed.
2. SQL measurement commands execute the original or revised sales query through Microsoft.Data.Sqlite.
3. Application reporting commands run either `OriginalOrderReport` or `OptimizedOrderReport`.
4. `OrderProcessingService.ProcessOrder` validates an order, updates stock, and persists changes.
5. `QueryCountingInterceptor` counts Entity Framework Core commands after initialization and seeding.

The original non-resilient `ProcessOrder` example is kept only in the test project for debugging analysis. The application exposes the corrected service.

## Database schema

The baseline schema is defined in [`sql/01-Schema.sql`](sql/01-Schema.sql).

**Products**

| Column | Type | Notes |
| --- | --- | --- |
| `ProductID` | INTEGER | Primary key |
| `ProductName` | TEXT | Required |
| `Category` | TEXT | Required |
| `Stock` | INTEGER | Available inventory |
| `Price` | TEXT | Stored as text for SQLite decimal compatibility |

**Orders**

| Column | Type | Notes |
| --- | --- | --- |
| `OrderID` | INTEGER | Primary key |
| `ProductID` | INTEGER | Foreign key to `Products.ProductID` |
| `Quantity` | INTEGER | Ordered quantity |

Relationship: one product has many orders. Deletes are restricted.

Baseline indexes are the two primary keys only. The optimization stage adds:

```sql
CREATE INDEX "IX_Products_Category_ProductID_ProductName" ON "Products" ("Category", "ProductID", "ProductName");
CREATE INDEX "IX_Orders_ProductID_Quantity" ON "Orders" ("ProductID", "Quantity");
```

The baseline dataset uses 20,000 products, 200,000 orders, eight categories, and seeds `20261227` / `20261228`. There are 2,500 Electronics products.

## Running instructions

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

The repository pins SDK `10.0.405` in `global.json`.

### Build

```powershell
dotnet restore WarehouseX.sln
dotnet build WarehouseX.sln
dotnet build WarehouseX.sln -c Release
```

### Run the application

```powershell
dotnet run --project WarehouseX.App -- --recreate
```

This writes `warehousex.db` in the repository root. Generated database files are excluded from version control.

### Measure the original SQL query

```powershell
dotnet run --project WarehouseX.App -- --measure-sql
```

### Apply indexes and compare the revised query

```powershell
dotnet run --project WarehouseX.App -- --apply-indexes --compare-sql
```

### Measure the original order reporting logic

```powershell
dotnet run --project WarehouseX.App -- --measure-app-baseline
```

### Compare original and optimized order reporting

```powershell
dotnet run --project WarehouseX.App -- --compare-app-optimization
```

Database-performance timings discard console output so display overhead can be accounted for separately.

## Original and optimized SQL queries

Original query, preserved in [`sql/02-Original-Query.sql`](sql/02-Original-Query.sql):

```sql
SELECT p.ProductName, SUM(o.Quantity) AS TotalSold
FROM Orders o
JOIN Products p ON o.ProductID = p.ProductID
WHERE p.Category = 'Electronics'
GROUP BY p.ProductName
ORDER BY TotalSold DESC;
```

On the unindexed baseline, `EXPLAIN QUERY PLAN` showed a full `Orders` scan, a primary-key lookup into `Products`, and temporary B-trees for grouping and sorting.

Optimized query, preserved in [`sql/04-Optimized-Query.sql`](sql/04-Optimized-Query.sql):

```sql
SELECT p.ProductName, SUM(o.Quantity) AS TotalSold
FROM (
    SELECT ProductID, ProductName
    FROM Products
    WHERE Category = 'Electronics'
) p
JOIN Orders o ON o.ProductID = p.ProductID
GROUP BY p.ProductName
ORDER BY TotalSold DESC;
```

The revised query keeps the same selected columns, Electronics filter, grouping, and sort order. It filters Electronics products first, then joins matching orders. The measured improvement comes mainly from the covering indexes. After those indexes were applied, both the original and revised queries used covering-index searches instead of scanning all 200,000 orders.

## Application performance comparison

Original reporting, preserved in `WarehouseX.App/Baseline/OriginalOrderReport.cs`:

```csharp
var orders = _context.Orders.ToList();

foreach (var order in orders)
{
    Product? product = _context.Products
        .Where(item => item.ProductID == order.ProductID)
        .FirstOrDefault();
}
```

That loop is an N+1 query problem. One query loads the orders, then each order causes another `Products` query.

Optimized reporting, implemented in `WarehouseX.App/Optimization/OptimizedOrderReport.cs`, loads the same report fields with one no-tracking projected query:

```csharp
var orderDetails = _context.Orders
    .AsNoTracking()
    .Select(order => new OrderReportLine(
        order.OrderID,
        order.Product.ProductName,
        order.Product.Category,
        order.Quantity,
        order.Product.Price));
```

Alternative measured approaches were a dictionary of all products and a `Contains` load of required products. Both used two queries. The projected query was selected because it uses one round trip, keeps less product state, and produced the same output as the original report.

## Debugging improvements

The original `ProcessOrder` example is:

```csharp
public void ProcessOrder(Order order)
{
    var product = db.Products.Find(order.ProductId);
    product.Stock -= order.Quantity;
    Console.WriteLine($"Order {order.Id} processed.");
}
```

Isolated tests reproduced these defects:

- A null order throws `NullReferenceException`
- A missing product throws `NullReferenceException`
- A zero quantity reports success and leaves stock unchanged
- A negative quantity increases stock and reports success
- Insufficient stock creates negative inventory and reports success
- A disposed context throws `ObjectDisposedException`
- Stock changes are not saved
- Success is printed even when the change was not persisted

The corrected service in `WarehouseX.App/Orders/OrderProcessingService.cs`:

- Rejects a null order, a non-positive product identifier, and a non-positive quantity
- Returns a missing-product or insufficient-stock failure without changing inventory
- Saves the stock change and the order inside a transaction
- Reports success only after the transaction commits
- Catches database failures and returns a controlled error

## Automated testing instructions

```powershell
dotnet test WarehouseX.sln
```

The NUnit suite covers database baseline behavior, SQL result matching, original and optimized reporting, debugging reproduction, corrected order processing, and final regression scenarios. Database-backed tests create a unique temporary SQLite file and delete it in teardown. They do not use `warehousex.db`.

## Actual benchmark and test results

All figures below are actual recorded results. They are not proposed targets.

### SQL

Dataset: 20,000 products, 200,000 orders. Warm-up runs discarded: 3. Measured runs: 10.

| Query | Median (ms) |
| --- | --- |
| Original query, unindexed dataset | 41.376 |
| Original query, indexed dataset | 7.204 |
| Revised query, indexed dataset | 7.138 |

The original and revised queries returned the same 2,500 Electronics totals. Details are in [`benchmarks/01-SQL-Baseline.md`](benchmarks/01-SQL-Baseline.md) and [`benchmarks/02-SQL-Optimization.md`](benchmarks/02-SQL-Optimization.md).

A later verification run confirmed that the results still matched and that both covering indexes and covering-index plans remained in place. That later run measured an indexed original-query median of 7.447 ms and a revised-query median of 7.939 ms. Those later timings do not replace the official Activity 2 figures above.

### Application reporting

Official Activity 3 comparison on the same full dataset:

| Metric | Original | Optimized |
| --- | --- | --- |
| Processed orders | 200,000 | 200,000 |
| Database queries | 200,001 | 1 |
| Median time without output | 6105.806 ms | 206.068 ms |
| Median time with output | 8284.899 ms | 420.677 ms |
| Output matches | True | True |

Details are in [`benchmarks/03-Application-Baseline.md`](benchmarks/03-Application-Baseline.md) and [`benchmarks/04-Application-Optimization.md`](benchmarks/04-Application-Optimization.md).

A later verification run still reported matching output, 200,001 original queries, 1 optimized query, 5816.413 ms original time without output, and 189.305 ms optimized time without output.

### Testing

Final regression stage:

| Configuration | Failed | Passed | Skipped | Total |
| --- | --- | --- | --- | --- |
| Debug, `dotnet test WarehouseX.sln` | 0 | 45 | 0 | 45 |
| Release, `dotnet test WarehouseX.sln -c Release --no-build` | 0 | 45 | 0 | 45 |

The Release build completed with 0 warnings and 0 errors. Full details are in [`docs/Final-Testing.md`](docs/Final-Testing.md).

A later submission-stage verification ran `dotnet build WarehouseX.sln` and `dotnet test WarehouseX.sln`. The build succeeded with 0 warnings and 0 errors. The test run recorded 45 passed, 0 failed, and 0 skipped.

## Known limitations

- `OrderProcessingService` reads stock, checks it in memory, then writes the new value. Concurrent callers can both accept the same stock and overwrite each other. A production design would use an atomic conditional update or a concurrency token.
- SQLite serializes writers at the database-file level, but that does not make the current read-check-write sequence a complete concurrency-control design.
- The covering indexes improved the sales query and increased database file size from 3,477,504 bytes to 6,799,360 bytes. A write check that inserted 10,000 orders measured a median of 16.129 ms unindexed and 23.148 ms with the indexes.
- After the covering indexes were in place, the remaining difference between the indexed original query and the revised query was small. A later verification run did not show the revised statement faster than the indexed original statement.
- Console output remains a large part of end-to-end reporting time because the report writes one line per order.
- Long-term items from the optimization plan, such as production monitoring, scheduled index reviews, structured logging, and caching, were planned and not implemented in this project.
- The dataset is synthetic and generated locally. Results describe this workload and this machine, not a live production warehouse.

## Related documentation

- Strategic plan: [`docs/Optimization-Plan.md`](docs/Optimization-Plan.md)
- Debugging analysis: [`docs/Debugging-Analysis.md`](docs/Debugging-Analysis.md)
- Final testing: [`docs/Final-Testing.md`](docs/Final-Testing.md)
- Reflection: [`REFLECTION.md`](REFLECTION.md)
- Submission mapping: [`submission/README.md`](submission/README.md)
