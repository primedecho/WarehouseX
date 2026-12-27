using System.Diagnostics;
using WarehouseX.App.Data;

var recreate = args.Contains("--recreate", StringComparer.OrdinalIgnoreCase);
var measureSql = args.Contains("--measure-sql", StringComparer.OrdinalIgnoreCase);
var databasePath = DatabasePaths.GetDefaultDatabasePath();

Console.WriteLine("WarehouseX");
Console.WriteLine("Establishing the SQLite inventory and order baseline.");

var seedWatch = Stopwatch.StartNew();
DatabaseInitializer.EnsureCreatedAndSeeded(databasePath, recreate: recreate);
seedWatch.Stop();

var (productCount, orderCount) = DatabaseInitializer.GetCounts(databasePath);
Console.WriteLine($"Database: {databasePath}");
Console.WriteLine($"Products: {productCount}");
Console.WriteLine($"Orders: {orderCount}");
Console.WriteLine($"Seed or open elapsed: {seedWatch.Elapsed.TotalMilliseconds:F0} ms");

if (!measureSql)
{
    Console.WriteLine("Run with --measure-sql to execute the original query baseline.");
    return;
}

var query = OriginalQuery.LoadFromRepository();
var report = SqlBaselineMeasurer.Measure(databasePath, query);
Console.WriteLine();
Console.Write(SqlBaselineMeasurer.FormatReport(report));
