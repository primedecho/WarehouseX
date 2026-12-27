using System.Diagnostics;
using WarehouseX.App.Baseline;
using WarehouseX.App.Data;
using WarehouseX.App.Optimization;

var recreate = args.Contains("--recreate", StringComparer.OrdinalIgnoreCase);
var measureSql = args.Contains("--measure-sql", StringComparer.OrdinalIgnoreCase);
var applyIndexes = args.Contains("--apply-indexes", StringComparer.OrdinalIgnoreCase);
var compareSql = args.Contains("--compare-sql", StringComparer.OrdinalIgnoreCase);
var measureAppBaseline = args.Contains("--measure-app-baseline", StringComparer.OrdinalIgnoreCase);
var compareAppOptimization = args.Contains("--compare-app-optimization", StringComparer.OrdinalIgnoreCase);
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

if (compareAppOptimization)
{
    Console.WriteLine();
    Console.WriteLine("Comparing original and optimized order reporting.");
    Console.WriteLine("Database initialization and seeding are excluded from the query counts.");

    var comparison = ApplicationOptimizationComparer.Compare(databasePath, Console.Out);
    Console.WriteLine();
    Console.WriteLine($"Output matches: {comparison.OutputMatches}");
    Console.WriteLine($"Original queries: {comparison.OriginalWithoutOutput.DatabaseQueryCount}");
    Console.WriteLine($"Optimized queries: {comparison.OptimizedWithoutOutput.DatabaseQueryCount}");
    Console.WriteLine($"Original processed orders: {comparison.OriginalWithoutOutput.ProcessedOrders}");
    Console.WriteLine($"Optimized processed orders: {comparison.OptimizedWithoutOutput.ProcessedOrders}");
    Console.WriteLine($"Original time without output: {comparison.OriginalWithoutOutput.TotalProcessingTimeMilliseconds:F3} ms");
    Console.WriteLine($"Optimized time without output: {comparison.OptimizedWithoutOutput.TotalProcessingTimeMilliseconds:F3} ms");
    Console.WriteLine($"Original time with output: {comparison.OriginalWithOutput.TotalProcessingTimeMilliseconds:F3} ms");
    Console.WriteLine($"Optimized time with output: {comparison.OptimizedWithOutput.TotalProcessingTimeMilliseconds:F3} ms");
    return;
}

if (measureAppBaseline)
{
    Console.WriteLine();
    Console.WriteLine("Measuring the original order reporting baseline.");
    Console.WriteLine("Database initialization and seeding are excluded from the query count.");

    var measurement = OriginalOrderReportMeasurer.Measure(databasePath, Console.Out);
    Console.WriteLine();
    Console.WriteLine($"Processed orders: {measurement.ProcessedOrders}");
    Console.WriteLine($"Database queries: {measurement.DatabaseQueryCount}");
    Console.WriteLine($"Total processing time: {measurement.TotalProcessingTimeMilliseconds:F3} ms");
    return;
}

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
    Console.WriteLine("Run with --measure-app-baseline to measure the original order reporting logic.");
    Console.WriteLine("Run with --compare-app-optimization to compare original and optimized order reporting.");
    return;
}

var query = OriginalQuery.LoadFromRepository();
var report = SqlBaselineMeasurer.Measure(databasePath, query);
Console.WriteLine();
Console.Write(SqlBaselineMeasurer.FormatReport(report));
