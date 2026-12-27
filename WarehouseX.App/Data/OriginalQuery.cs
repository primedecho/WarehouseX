namespace WarehouseX.App.Data;

public static class OriginalQuery
{
    public const string Sql =
        """
        SELECT p.ProductName, SUM(o.Quantity) AS TotalSold
        FROM Orders o
        JOIN Products p ON o.ProductID = p.ProductID
        WHERE p.Category = 'Electronics'
        GROUP BY p.ProductName
        ORDER BY TotalSold DESC;
        """;

    public static string LoadFromRepository()
    {
        var path = Path.Combine(DatabasePaths.GetSqlDirectory(), "02-Original-Query.sql");
        return File.ReadAllText(path);
    }
}
