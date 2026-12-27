# Application baseline

This document records the unoptimized WarehouseX order reporting baseline. The original implementation loads every order, then independently queries the `Products` table for each order and displays the order details. That implementation has not been optimized.

## Baseline component

The original logic lives in `WarehouseX.App/Baseline/OriginalOrderReport.cs`. The same source is preserved in [docs/examples/Original-Application-Code.txt](../docs/examples/Original-Application-Code.txt).

The inefficient pattern is:

1. Load all orders with one Entity Framework Core query.
2. For every order, run a separate `Products` query using `order.ProductID`.
3. Display the order identifier, product name, category, quantity, and price.

This is an N+1 query pattern. Processing 200,000 orders requires one order query plus 200,000 product queries.

## Dataset and database state

The measurement used the existing synthetic dataset generated from the same seed as the SQL baseline.

| Item | Value |
| --- | --- |
| Products | 20,000 |
| Orders | 200,000 |
| Database file | `warehousex.db` |
| Secondary indexes during measurement | None |
| Command | `dotnet run --project WarehouseX.App -- --recreate --measure-app-baseline` |

The database was recreated from the reproducible synthetic generator before the first measurement. Later runs reused that same dataset.

## Instrumentation

Database operations were counted with `QueryCountingInterceptor`, an Entity Framework Core `DbCommandInterceptor`.

Query counting starts only after database initialization and seeding have finished:

1. Create or open the database and seed products and orders if needed.
2. Read product and order counts for the console summary.
3. Reset the interceptor counter.
4. Run `OriginalOrderReport.ProcessOrders()`.
5. Record the interceptor count, elapsed processing time, and processed order count.

The reported query count therefore excludes schema creation, seeding, and the summary count queries.

## Testing conditions

| Condition | Value |
| --- | --- |
| Date | 27 December 2026 |
| Operating system | Windows 10.0.26300 |
| Processor | 13th Gen Intel Core i7-13700F |
| .NET SDK | 10.0.405 |
| EF Core SQLite package | 10.0.16 |
| Timing method | Stopwatch around `ProcessOrders()` only |
| Display | Each processed order was formatted and written during the timed run |
| Optimization | None |

## Measured results

These figures are **actual measured results**. They are not proposed targets.

| Run | Processed orders | Database queries | Total processing time (ms) |
| --- | --- | --- | --- |
| 1 | 200,000 | 200,001 | 9105.294 |
| 2 | 200,000 | 200,001 | 10881.226 |
| 3 | 200,000 | 200,001 | 10683.927 |

| Metric | Result |
| --- | --- |
| Processed orders | 200,000 on every run |
| Database queries | 200,001 on every run |
| Query pattern | 1 order query + 200,000 independent product queries |
| Fastest processing time | 9105.294 ms |
| Slowest processing time | 10881.226 ms |

The first displayed rows from the measured run were:

```text
Order 1: Electronics Item 02601 | Category: Electronics | Quantity: 7 | Price: 543.04
Order 2: Automotive Item 16248 | Category: Automotive | Quantity: 9 | Price: 36.51
Order 3: Sports Item 14364 | Category: Sports | Quantity: 6 | Price: 334.21
```

## Baseline conclusion

The original order reporting implementation processes the full 200,000-order dataset, but it issues 200,001 database queries and takes about 9 to 11 seconds. The extra queries come from looking up each product independently inside the order loop. Later stages can compare an optimized implementation against this query count and processing time. This stage does not change the N+1 pattern.
