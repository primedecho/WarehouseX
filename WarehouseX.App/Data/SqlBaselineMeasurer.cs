using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace WarehouseX.App.Data;

public static class SqlBaselineMeasurer
{
    public const int WarmupRuns = 3;
    public const int MeasuredRuns = 10;

    public static SqlBaselineReport Measure(string databasePath, string query)
    {
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();

        using (var pragma = connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            pragma.ExecuteNonQuery();
        }

        var sqliteVersion = ExecuteScalar(connection, "SELECT sqlite_version();");
        var indexes = ReadIndexes(connection);
        var plan = ReadQueryPlan(connection, query);
        var queryResult = ExecuteOriginalQuery(connection, query);

        for (var run = 0; run < WarmupRuns; run++)
        {
            ExecuteOriginalQuery(connection, query);
        }

        var timings = new List<double>(MeasuredRuns);
        for (var run = 0; run < MeasuredRuns; run++)
        {
            var stopwatch = Stopwatch.StartNew();
            ExecuteOriginalQuery(connection, query);
            stopwatch.Stop();
            timings.Add(stopwatch.Elapsed.TotalMilliseconds);
        }

        var sortedTimings = timings.OrderBy(value => value).ToList();

        return new SqlBaselineReport(
            sqliteVersion,
            indexes,
            plan,
            queryResult.RowCount,
            queryResult.TopRows,
            timings,
            sortedTimings[0],
            sortedTimings[^1],
            sortedTimings.Average(),
            Median(sortedTimings));
    }

    public static string FormatReport(SqlBaselineReport report)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"SQLite version: {report.SqliteVersion}");
        builder.AppendLine("Indexes:");
        foreach (var index in report.Indexes)
        {
            builder.AppendLine($"  {index}");
        }

        builder.AppendLine("EXPLAIN QUERY PLAN:");
        foreach (var step in report.QueryPlan)
        {
            builder.AppendLine($"  {step}");
        }

        builder.AppendLine($"Result rows: {report.ResultRowCount}");
        builder.AppendLine("Top rows:");
        foreach (var row in report.TopRows)
        {
            builder.AppendLine($"  {row.ProductName} = {row.TotalSold}");
        }

        builder.AppendLine("Measured run times (ms):");
        for (var index = 0; index < report.TimingsMilliseconds.Count; index++)
        {
            builder.AppendLine(
                $"  Run {index + 1}: {report.TimingsMilliseconds[index].ToString("F3", CultureInfo.InvariantCulture)}");
        }

        builder.AppendLine($"Min ms: {report.MinMilliseconds.ToString("F3", CultureInfo.InvariantCulture)}");
        builder.AppendLine($"Max ms: {report.MaxMilliseconds.ToString("F3", CultureInfo.InvariantCulture)}");
        builder.AppendLine($"Average ms: {report.AverageMilliseconds.ToString("F3", CultureInfo.InvariantCulture)}");
        builder.AppendLine($"Median ms: {report.MedianMilliseconds.ToString("F3", CultureInfo.InvariantCulture)}");
        return builder.ToString();
    }

    private static string ExecuteScalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture) ?? string.Empty;
    }

    private static IReadOnlyList<string> ReadIndexes(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT name, tbl_name, sql
            FROM sqlite_master
            WHERE type = 'index'
            ORDER BY name;
            """;

        var indexes = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var name = reader.GetString(0);
            var table = reader.GetString(1);
            var sql = reader.IsDBNull(2) ? "(automatic primary key index)" : reader.GetString(2);
            indexes.Add($"{name} ON {table}: {sql}");
        }

        if (indexes.Count == 0)
        {
            indexes.Add("(none)");
        }

        return indexes;
    }

    private static IReadOnlyList<string> ReadQueryPlan(SqliteConnection connection, string query)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "EXPLAIN QUERY PLAN " + query.Trim().TrimEnd(';') + ";";

        var plan = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var id = reader.GetInt32(0);
            var parent = reader.GetInt32(1);
            var detail = reader.GetString(3);
            plan.Add($"id={id} parent={parent} detail={detail}");
        }

        return plan;
    }

    private static (int RowCount, IReadOnlyList<QueryResultRow> TopRows) ExecuteOriginalQuery(
        SqliteConnection connection,
        string query)
    {
        using var command = connection.CreateCommand();
        command.CommandText = query;

        var rows = new List<QueryResultRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new QueryResultRow(reader.GetString(0), Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture)));
        }

        return (rows.Count, rows.Take(5).ToList());
    }

    private static double Median(IReadOnlyList<double> sortedValues)
    {
        var middle = sortedValues.Count / 2;
        if (sortedValues.Count % 2 == 1)
        {
            return sortedValues[middle];
        }

        return (sortedValues[middle - 1] + sortedValues[middle]) / 2d;
    }
}

public sealed record QueryResultRow(string ProductName, int TotalSold);

public sealed record SqlBaselineReport(
    string SqliteVersion,
    IReadOnlyList<string> Indexes,
    IReadOnlyList<string> QueryPlan,
    int ResultRowCount,
    IReadOnlyList<QueryResultRow> TopRows,
    IReadOnlyList<double> TimingsMilliseconds,
    double MinMilliseconds,
    double MaxMilliseconds,
    double AverageMilliseconds,
    double MedianMilliseconds);
