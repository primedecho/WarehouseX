# SQL optimization

This document records Activity 2 for the WarehouseX product sales aggregation query. Alternatives were executed against equivalent copies of the same baseline dataset. The final indexes and revised query were selected from those measured plans and timings. No improvement is claimed unless it was observed.

## Original query behavior

The original query is unchanged in [sql/02-Original-Query.sql](../sql/02-Original-Query.sql):

```sql
SELECT p.ProductName, SUM(o.Quantity) AS TotalSold
FROM Orders o
JOIN Products p ON o.ProductID = p.ProductID
WHERE p.Category = 'Electronics'
GROUP BY p.ProductName
ORDER BY TotalSold DESC;
```

The intended result is one row per `ProductName` for Electronics products, with `TotalSold` equal to the sum of matching order quantities, sorted by `TotalSold` descending. Grouping remains by `p.ProductName`.

On the unindexed baseline database, `EXPLAIN QUERY PLAN` reported:

| id | parent | detail |
| --- | --- | --- |
| 8 | 0 | `SCAN o` |
| 10 | 0 | `SEARCH p USING INTEGER PRIMARY KEY (rowid=?)` |
| 15 | 0 | `USE TEMP B-TREE FOR GROUP BY` |
| 52 | 0 | `USE TEMP B-TREE FOR ORDER BY` |

Findings from that plan:

- **Table scans.** SQLite scans every `Orders` row. There is no index that can start from Electronics products.
- **Join efficiency.** Each scanned order looks up `Products` by integer primary key. That lookup is efficient, but it still runs for non-Electronics orders.
- **Filtering by product category.** `WHERE p.Category = 'Electronics'` is applied after the join. Without a category index, SQLite cannot restrict the work to the 2,500 Electronics products first.
- **Aggregation.** `SUM(o.Quantity)` is computed after the join, and SQLite builds a temporary B-tree for `GROUP BY p.ProductName`.
- **Sorting.** `ORDER BY TotalSold DESC` needs a second temporary B-tree because the grouped totals are not already ordered.
- **Existing indexes.** Only the `Products.ProductID` and `Orders.OrderID` primary keys exist on the baseline database.
- **Missing indexes.** `Products.Category` and `Orders.ProductID` have no secondary indexes. `Orders.Quantity` and `Products.ProductName` are also absent from any index.

## Dataset and testing conditions

Every comparison used the same generated data: 20,000 products, 200,000 orders, seed `20261227` / `20261228`, and 2,500 Electronics products. Equivalent copies of that database were used when an alternative needed a different index set.

| Condition | Value |
| --- | --- |
| Date | 27 December 2026 |
| Operating system | Windows 10.0.26300 |
| Processor | 13th Gen Intel Core i7-13700F |
| .NET SDK | 10.0.405 |
| SQLite version | 3.54.0 (`Microsoft.Data.Sqlite`) |
| Warm-up runs discarded | 3 |
| Measured runs | 10 |
| Timing method | Stopwatch around full query execution and complete row reads |

The unindexed original-query measurement in this stage used `dotnet run --project WarehouseX.App -- --recreate --measure-sql`. The indexed comparison used `dotnet run --project WarehouseX.App -- --apply-indexes --compare-sql`.

## Alternatives evaluated

Each candidate was checked for matching results against the original query. All of the candidates below returned the same `ProductName` / `TotalSold` values.

Median times are from Microsoft.Data.Sqlite measurements on equivalent database copies.

| Approach | Median (ms) | Observed plan / behavior |
| --- | --- | --- |
| Original query, no secondary indexes | 41.180 | Scan `Orders`, primary-key lookup on `Products` |
| Revised product-filter query, no secondary indexes | 40.794 | SQLite flattened the subquery and still scanned `Orders` |
| Index `Products.Category` only | 40.314 for the original query | Original query still scanned `Orders`; the category index was unused |
| Index `Orders.ProductID` only | 41.074 for the original query | Original query still scanned `Orders`; the join index was unused |
| Indexes on `Products.Category` and `Orders.ProductID` | 29.277 for the original query | Category search, then order lookup by `ProductID`, but `Quantity` still required table reads |
| Covering index `Orders(ProductID, Quantity)` only | 7.665 for the original query | Covering order lookup, but `Products` was still scanned |
| Covering indexes on `Products(Category, ProductID, ProductName)` and `Orders(ProductID, Quantity)` | 6.890 for the original query; 7.041 for the revised query | Category covering search, then covering order lookup |
| Aggregate all orders by `ProductID` first, no secondary indexes | 50.039 | Extra full scan and grouping of all 200,000 orders before the category filter |
| Aggregate all orders by `ProductID` first, covering indexes | 13.391 | Still slower than joining after the category filter |

A category index alone did not help the original sales query. An `Orders.ProductID` index alone also did not help, because the unindexed plan already scanned `Orders` and looked up products by primary key. Both join keys had to be indexed before SQLite changed the original query from an order scan to a category-driven join.

The covering order index produced the largest single improvement because `SUM(o.Quantity)` can be satisfied from the index. Adding the covering product index then removed the remaining `Products` scan and let SQLite start from Electronics rows.

Aggregating every order before filtering by category measured slower on this dataset. The original query still needs `GROUP BY p.ProductName`, so grouping by `ProductID` first did not remove the later name grouping.

Query restructuring without indexes did not materially change the original plan. After the covering indexes were in place, the original query, a reversed join, and the product-filter subquery all used the same covering-index strategy and measured in the same timing band.

## Selected indexes and query

Final index script: [sql/03-Indexes.sql](../sql/03-Indexes.sql)

```sql
CREATE INDEX "IX_Products_Category_ProductID_ProductName" ON "Products" ("Category", "ProductID", "ProductName");
CREATE INDEX "IX_Orders_ProductID_Quantity" ON "Orders" ("ProductID", "Quantity");
```

These are covering indexes for this query:

- `Products(Category, ProductID, ProductName)` supports the Electronics filter and supplies the join key and grouped product name without reading the product table.
- `Orders(ProductID, Quantity)` supports the join from those products and supplies `Quantity` for `SUM` without reading the order table.

Final revised query: [sql/04-Optimized-Query.sql](../sql/04-Optimized-Query.sql)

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

The revised query keeps the original selected columns, Electronics filter, `GROUP BY p.ProductName`, and `ORDER BY TotalSold DESC`. It filters the relevant products first, then joins and aggregates matching orders. SQLite flattened that subquery and used the covering indexes. The measured gain comes from the indexes and the resulting plan, not from a large additional rewrite effect.

## Result verification

The original and revised queries were executed against the same indexed dataset. Their results matched: 2,500 rows, the same product totals, and the same `TotalSold` sort order. The first five rows remained:

| ProductName | TotalSold |
| --- | --- |
| Electronics Item 12297 | 285 |
| Electronics Item 13009 | 245 |
| Electronics Item 12921 | 244 |
| Electronics Item 16177 | 234 |
| Electronics Item 09265 | 232 |

## Execution plans after optimization

Original query with the selected indexes:

| id | parent | detail |
| --- | --- | --- |
| 8 | 0 | `SEARCH p USING COVERING INDEX IX_Products_Category_ProductID_ProductName (Category=?)` |
| 12 | 0 | `SEARCH o USING COVERING INDEX IX_Orders_ProductID_Quantity (ProductID=?)` |
| 16 | 0 | `USE TEMP B-TREE FOR GROUP BY` |
| 54 | 0 | `USE TEMP B-TREE FOR ORDER BY` |

Revised query with the selected indexes:

| id | parent | detail |
| --- | --- | --- |
| 8 | 0 | `SEARCH Products USING COVERING INDEX IX_Products_Category_ProductID_ProductName (Category=?)` |
| 12 | 0 | `SEARCH o USING COVERING INDEX IX_Orders_ProductID_Quantity (ProductID=?)` |
| 16 | 0 | `USE TEMP B-TREE FOR GROUP BY` |
| 54 | 0 | `USE TEMP B-TREE FOR ORDER BY` |

The full `Orders` scan is gone. SQLite now searches Electronics products through the covering category index, finds matching orders through the covering `ProductID`/`Quantity` index, and still uses temporary B-trees for grouping and sorting.

## Measured timings

These figures are **actual measured results**.

### Original query on the unindexed equivalent dataset

| Run | Time (ms) |
| --- | --- |
| 1 | 41.769 |
| 2 | 42.720 |
| 3 | 42.873 |
| 4 | 40.361 |
| 5 | 39.633 |
| 6 | 41.783 |
| 7 | 41.282 |
| 8 | 40.603 |
| 9 | 41.148 |
| 10 | 41.469 |

| Statistic | Time (ms) |
| --- | --- |
| Minimum | 39.633 |
| Maximum | 42.873 |
| Average | 41.364 |
| Median | 41.376 |

### Original query after the selected indexes

| Run | Time (ms) |
| --- | --- |
| 1 | 7.019 |
| 2 | 7.082 |
| 3 | 7.199 |
| 4 | 7.259 |
| 5 | 7.210 |
| 6 | 7.268 |
| 7 | 7.337 |
| 8 | 7.150 |
| 9 | 7.632 |
| 10 | 6.994 |

| Statistic | Time (ms) |
| --- | --- |
| Minimum | 6.994 |
| Maximum | 7.632 |
| Average | 7.215 |
| Median | 7.204 |

### Revised query after the selected indexes

| Run | Time (ms) |
| --- | --- |
| 1 | 7.205 |
| 2 | 7.147 |
| 3 | 7.310 |
| 4 | 7.135 |
| 5 | 7.056 |
| 6 | 7.137 |
| 7 | 7.138 |
| 8 | 7.112 |
| 9 | 7.250 |
| 10 | 7.057 |

| Statistic | Time (ms) |
| --- | --- |
| Minimum | 7.056 |
| Maximum | 7.310 |
| Average | 7.155 |
| Median | 7.138 |

| Comparison | Median (ms) |
| --- | --- |
| Original query, unindexed dataset | 41.376 |
| Original query, indexed dataset | 7.204 |
| Revised query, indexed dataset | 7.138 |

On this dataset, the revised indexed query is substantially faster than the unindexed original query. The indexed original query measured 7.204 ms, so the remaining difference between the indexed original and revised statements is small.

## Read and write trade-off

The selected indexes make the sales aggregation cheaper to read, and they make writes more expensive.

The unindexed database file was 3,477,504 bytes. After the two covering indexes were created, the file was 6,799,360 bytes. The extra B-trees store copies of the indexed columns and must be updated whenever a product category, name, or identifier changes, or whenever an order is inserted, updated, or deleted.

A separate write check inserted 10,000 new orders in one transaction, five times on equivalent copies:

| Database | Median insert time for 10,000 orders (ms) |
| --- | --- |
| Unindexed | 16.129 |
| With the selected covering indexes | 23.148 |

The read path improved because the sales query can stay inside the covering indexes. The write path slowed because each new order also updates `IX_Orders_ProductID_Quantity`. That trade-off is acceptable for this reporting query, but the indexes should be kept only while the read benefit remains larger than the write and storage cost.

## How to reproduce

```powershell
dotnet run --project WarehouseX.App -- --recreate --measure-sql
dotnet run --project WarehouseX.App -- --apply-indexes --compare-sql
```

Generated database files remain excluded from version control.

## Final regression verification

A later verification run on 27 December 2026 reapplied the selected indexes and compared the original and revised queries on the same 20,000-product / 200,000-order dataset. That run used `dotnet run --project WarehouseX.App -c Release -- --apply-indexes --compare-sql`.

Observed results:

- Results match: True
- Result rows: 2500
- Covering indexes `IX_Products_Category_ProductID_ProductName` and `IX_Orders_ProductID_Quantity` were present
- Both queries used covering-index searches rather than a full `Orders` scan
- Indexed original-query median: 7.447 ms
- Revised-query median: 7.939 ms

The official Activity 2 figures above remain the measurements from the optimization stage. This later run confirms that the indexes, covering plans, and matching query results are still in place. It does not replace those earlier timings, and it does not claim a new speed advantage for the revised statement.
