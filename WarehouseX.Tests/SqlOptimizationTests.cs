using WarehouseX.App.Data;

namespace WarehouseX.Tests;

public class SqlOptimizationTests
{
    private string _databasePath = null!;

    [SetUp]
    public void SetUp()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"warehousex-opt-tests-{Guid.NewGuid():N}.db");
    }

    [TearDown]
    public void TearDown()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        GC.Collect();
        GC.WaitForPendingFinalizers();

        foreach (var path in new[] { _databasePath, _databasePath + "-shm", _databasePath + "-wal" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Test]
    public void OptimizedQueryFile_ContainsOneSelectStatement()
    {
        var sql = File.ReadAllText(Path.Combine(DatabasePaths.GetSqlDirectory(), "04-Optimized-Query.sql"));
        var statements = SqlScriptRunner.SplitStatements(sql);

        Assert.That(statements, Has.Count.EqualTo(1));
        Assert.That(statements[0], Does.StartWith("SELECT"));
        Assert.That(statements[0], Does.Contain("GROUP BY p.ProductName"));
        Assert.That(statements[0], Does.Contain("WHERE Category = 'Electronics'"));
        Assert.That(sql, Does.Not.Contain("CREATE INDEX"));
    }

    [Test]
    public void IndexScript_CreatesTheSelectedCoveringIndexes()
    {
        DatabaseInitializer.EnsureCreatedAndSeeded(
            _databasePath,
            new SyntheticDataOptions { ProductCount = 24, OrderCount = 60, Seed = 9 },
            recreate: true);

        SqlScriptRunner.ExecuteFile(_databasePath, Path.Combine(DatabasePaths.GetSqlDirectory(), "03-Indexes.sql"));

        using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_databasePath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText =
            """
            SELECT name
            FROM sqlite_master
            WHERE type = 'index'
            ORDER BY name;
            """;

        var indexes = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            indexes.Add(reader.GetString(0));
        }

        Assert.That(indexes, Does.Contain("IX_Products_Category_ProductID_ProductName"));
        Assert.That(indexes, Does.Contain("IX_Orders_ProductID_Quantity"));
    }

    [Test]
    public void OptimizedQuery_MatchesOriginalResults()
    {
        DatabaseInitializer.EnsureCreatedAndSeeded(
            _databasePath,
            new SyntheticDataOptions { ProductCount = 40, OrderCount = 200, Seed = 21 },
            recreate: true);

        SqlScriptRunner.ExecuteFile(_databasePath, Path.Combine(DatabasePaths.GetSqlDirectory(), "03-Indexes.sql"));

        var originalQuery = OriginalQuery.Sql;
        var optimizedQuery = File.ReadAllText(Path.Combine(DatabasePaths.GetSqlDirectory(), "04-Optimized-Query.sql"));

        Assert.That(SqlOptimizationComparer.ResultsMatch(_databasePath, originalQuery, optimizedQuery), Is.True);
    }
}
