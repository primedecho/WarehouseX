using System.Diagnostics;
using WarehouseX.App.Data;

var recreate = args.Contains("--recreate", StringComparer.OrdinalIgnoreCase);
var measureSql = args.Contains("--measure-sql", StringComparer.OrdinalIgnoreCase);
var applyIndexes = args.Contains("--apply-indexes", StringComparer.OrdinalIgnoreCase);
var compareSql = args.Contains("--compare-sql", StringComparer.OrdinalIgnoreCase);
var databasePath = DatabasePaths.GetDefaultDatabasePath();
var sqlDirectory = DatabasePaths.GetSqlDirectory();

Console.WriteLine("WarehouseX");
Console.WriteLine("Establishing the SQLite inventory and order baseline.");

var seedWatch = Stopwatch.StartNew();
DatabaseInitializer.EnsureCreatedAndSeeded(databasePath, recreate: recreate);
seedWatch.Stop();

if (applyIndexes)
{
    SqlScriptRunner.ExecuteFile(databasePath, Path.Combine(sqlDirectory, "03-Indexes.sql"));
    Console.WriteLine("Applied sql/03-Indexes.sql.");
}

var (productCount, orderCount) = DatabaseInitializer.GetCounts(databasePath);
Console.WriteLine($"Database: {databasePath}");
Console.WriteLine($"Products: {productCount}");
Console.WriteLine($"Orders: {orderCount}");
Console.WriteLine($"Seed or open elapsed: {seedWatch.Elapsed.TotalMilliseconds:F0} ms");

if (compareSql)
{
    var originalQuery = OriginalQuery.LoadFromRepository();
    var optimizedQuery = File.ReadAllText(Path.Combine(sqlDirectory, "04-Optimized-Query.sql"));
    var comparison = SqlOptimizationComparer.Compare(databasePath, originalQuery, optimizedQuery);

    Console.WriteLine();
    Console.WriteLine($"Results match: {comparison.ResultsMatch}");
    Console.WriteLine();
    Console.WriteLine("Original query");
    Console.Write(SqlBaselineMeasurer.FormatReport(comparison.Original));
    Console.WriteLine();
    Console.WriteLine("Optimized query");
    Console.Write(SqlBaselineMeasurer.FormatReport(comparison.Optimized));
    return;
}

if (!measureSql)
{
    Console.WriteLine("Run with --measure-sql to execute the original query baseline.");
    Console.WriteLine("Run with --apply-indexes --compare-sql to compare the original and optimized queries.");
    return;
}

var query = OriginalQuery.LoadFromRepository();
var report = SqlBaselineMeasurer.Measure(databasePath, query);
Console.WriteLine();
Console.Write(SqlBaselineMeasurer.FormatReport(report));
