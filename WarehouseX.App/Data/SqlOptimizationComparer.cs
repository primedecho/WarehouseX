using System.Globalization;
using Microsoft.Data.Sqlite;

namespace WarehouseX.App.Data;

public static class SqlOptimizationComparer
{
    public static SqlComparisonReport Compare(string databasePath, string originalQuery, string optimizedQuery)
    {
        var originalReport = SqlBaselineMeasurer.Measure(databasePath, originalQuery);
        var optimizedReport = SqlBaselineMeasurer.Measure(databasePath, optimizedQuery);
        var resultsMatch = ResultsMatch(databasePath, originalQuery, optimizedQuery);

        return new SqlComparisonReport(originalReport, optimizedReport, resultsMatch);
    }

    public static bool ResultsMatch(string databasePath, string originalQuery, string optimizedQuery)
    {
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();

        var originalRows = ReadRows(connection, originalQuery);
        var optimizedRows = ReadRows(connection, optimizedQuery);

        if (originalRows.Count != optimizedRows.Count)
        {
            return false;
        }

        var originalTotals = originalRows
            .GroupBy(row => row.ProductName)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.TotalSold));
        var optimizedTotals = optimizedRows
            .GroupBy(row => row.ProductName)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.TotalSold));

        if (originalTotals.Count != optimizedTotals.Count)
        {
            return false;
        }

        foreach (var pair in originalTotals)
        {
            if (!optimizedTotals.TryGetValue(pair.Key, out var total) || total != pair.Value)
            {
                return false;
            }
        }

        return originalRows.Select(row => row.TotalSold).SequenceEqual(optimizedRows.Select(row => row.TotalSold));
    }

    private static List<QueryResultRow> ReadRows(SqliteConnection connection, string query)
    {
        using var command = connection.CreateCommand();
        command.CommandText = query;
        using var reader = command.ExecuteReader();
        var rows = new List<QueryResultRow>();
        while (reader.Read())
        {
            rows.Add(new QueryResultRow(
                reader.GetString(0),
                Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture)));
        }

        return rows;
    }
}

public sealed record SqlComparisonReport(
    SqlBaselineReport Original,
    SqlBaselineReport Optimized,
    bool ResultsMatch);
