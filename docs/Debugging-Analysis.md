# Debugging analysis

This document reviews the non-resilient `ProcessOrder` method supplied in the Coursera activity. The original example is preserved in [docs/examples/Original-ProcessOrder.txt](examples/Original-ProcessOrder.txt). The method has not been corrected in this stage.

The supplied example is:

```csharp
public void ProcessOrder(Order order)
{
    var product = db.Products.Find(order.ProductId);
    product.Stock -= order.Quantity;
    Console.WriteLine($"Order {order.Id} processed.");
}
```

WarehouseX models use `OrderID` and `ProductID` instead of `Id` and `ProductId`. The debugging tests reproduce the same logic against the WarehouseX schema. The non-resilient method is kept in the test project only. It is not exposed by the WarehouseX application.

The findings below come from isolated NUnit tests in `WarehouseX.Tests/ProcessOrderDebuggingTests.cs`.

## Null order objects

**Observed problem.** Passing a null order throws `NullReferenceException`.

**Root cause.** The method reads `order.ProductId` without checking whether `order` is null.

**Proposed correction.** Reject a null order before any database access and return a controlled validation error.

**Test.** `ProcessOrder_NullOrder_ThrowsNullReferenceException`

## Products that do not exist

**Observed problem.** An order that references product `999` throws `NullReferenceException`.

**Root cause.** `Find` returns null when the product does not exist. The method then dereferences `product.Stock`.

**Proposed correction.** After the product lookup, stop if the product is missing and report a missing-product error. Do not update stock and do not report success.

**Test.** `ProcessOrder_MissingProduct_ThrowsNullReferenceException`

## Zero or negative order quantities

**Observed problem.** A quantity of `0` leaves stock unchanged and still prints that the order was processed. A quantity of `-4` increases stock from `10` to `14` and still prints success.

**Root cause.** The method never validates quantity. Subtracting zero is a no-op, and subtracting a negative number increases stock.

**Proposed correction.** Require a quantity greater than zero before looking up or updating the product. Reject zero and negative values with a validation error.

**Tests.**

- `ProcessOrder_ZeroQuantity_ReportsSuccessWithoutChangingStock`
- `ProcessOrder_NegativeQuantity_IncreasesStockAndReportsSuccess`

## Insufficient stock

**Observed problem.** An order for quantity `15` against stock `10` sets stock to `-5` and still prints that the order was processed.

**Root cause.** The method subtracts the requested quantity without comparing it with available stock.

**Proposed correction.** Reject the order when `order.Quantity` is greater than `product.Stock`. Leave stock unchanged and do not report success.

**Test.** `ProcessOrder_InsufficientStock_AllowsNegativeStockAndReportsSuccess`

## Unexpected database failures

**Observed problem.** Calling the method on a disposed `WarehouseContext` throws `ObjectDisposedException`.

**Root cause.** The product lookup is not wrapped in error handling. A database or context failure escapes as an unhandled exception. Because the method never calls `SaveChanges`, some later persistence failures would also be invisible to the caller.

**Proposed correction.** Catch database exceptions around lookup and save, log the failure, and return a controlled error instead of reporting success.

**Test.** `ProcessOrder_DisposedContext_ThrowsDatabaseFailure`

## Changes not being persisted

**Observed problem.** After processing quantity `3`, the tracked product stock is `7`. After the context is disposed and the product is reloaded, stock is still `10`.

**Root cause.** The method changes the tracked entity in memory and never calls `SaveChanges`. The update exists only in the current context.

**Proposed correction.** Persist the stock change with `SaveChanges` after validation succeeds. If the save fails, do not report success.

**Test.** `ProcessOrder_DoesNotPersistStockChange`

## Incorrect reporting of successful order processing

**Observed problem.** The method prints `Order {id} processed.` after invalid operations and after an in-memory stock change that was never saved. Success is reported for a zero quantity, a negative quantity, insufficient stock, and an unsaved update.

**Root cause.** The success message is unconditional. It does not depend on validation, a successful product lookup, sufficient stock, or a completed database save.

**Proposed correction.** Write the success message only after the order is valid, the product exists, stock is sufficient, and `SaveChanges` completes. All other paths should report failure.

**Test.** `ProcessOrder_ReportsSuccessEvenThoughStockWasNotSaved`

## Test results for this stage

`dotnet test` executed the isolated debugging scenarios. All nine tests passed, including the check that the application assembly does not contain a `ProcessOrder` method.

| Scenario | Observed result |
| --- | --- |
| Null order | `NullReferenceException` |
| Missing product | `NullReferenceException` |
| Zero quantity | Success message; stock unchanged |
| Negative quantity | Success message; stock increased |
| Insufficient stock | Success message; stock became negative |
| Disposed context | `ObjectDisposedException` |
| Persistence | In-memory stock changed; reloaded stock did not |
| Success reporting | Success message printed even though the change was not saved |
| Application surface | No `ProcessOrder` method in `WarehouseX.App` |

## Corrections implemented later

The corrected service is `WarehouseX.App/Orders/OrderProcessingService.cs`. The exact implementation, the reason for each correction, and the concurrency limitations are recorded in [docs/examples/Debugged-Application-Code.txt](examples/Debugged-Application-Code.txt).

The original debugging tests still reproduce the non-resilient example in the test project. `OrderProcessingServiceTests` verifies the corrected behavior.
