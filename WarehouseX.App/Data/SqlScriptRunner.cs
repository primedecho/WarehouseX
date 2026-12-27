using Microsoft.Data.Sqlite;

namespace WarehouseX.App.Data;

public static class SqlScriptRunner
{
    public static void ExecuteFile(string databasePath, string scriptPath)
    {
        var script = File.ReadAllText(scriptPath);
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        connection.Open();

        foreach (var statement in SplitStatements(script))
        {
            using var command = connection.CreateCommand();
            command.CommandText = statement;
            command.ExecuteNonQuery();
        }
    }

    public static IReadOnlyList<string> SplitStatements(string script)
    {
        return script
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(statement => statement.Length > 0 && !statement.StartsWith("--", StringComparison.Ordinal))
            .ToList();
    }
}
