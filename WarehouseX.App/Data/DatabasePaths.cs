namespace WarehouseX.App.Data;

public static class DatabasePaths
{
    public const string FileName = "warehousex.db";

    public static string GetDefaultDatabasePath()
    {
        return Path.Combine(FindRepositoryRoot(), FileName);
    }

    public static string FindRepositoryRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "WarehouseX.sln")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }
        }

        return Directory.GetCurrentDirectory();
    }

    public static string GetSqlDirectory()
    {
        return Path.Combine(FindRepositoryRoot(), "sql");
    }
}
