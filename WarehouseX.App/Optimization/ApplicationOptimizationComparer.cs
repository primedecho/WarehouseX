using WarehouseX.App.Baseline;

namespace WarehouseX.App.Optimization;

public static class ApplicationOptimizationComparer
{
    public static ApplicationOptimizationComparison Compare(string databasePath, TextWriter output)
    {
        string originalOutput;
        string optimizedOutput;

        using (var originalWriter = new StringWriter())
        using (var optimizedWriter = new StringWriter())
        {
            OriginalOrderReportMeasurer.Measure(databasePath, originalWriter);
            OptimizedOrderReportMeasurer.Measure(databasePath, optimizedWriter);
            originalOutput = originalWriter.ToString();
            optimizedOutput = optimizedWriter.ToString();
        }

        var outputMatches = string.Equals(originalOutput, optimizedOutput, StringComparison.Ordinal);

        var originalWithoutOutput = OriginalOrderReportMeasurer.Measure(databasePath, TextWriter.Null);
        var optimizedWithoutOutput = OptimizedOrderReportMeasurer.Measure(databasePath, TextWriter.Null);
        var originalWithOutput = OriginalOrderReportMeasurer.Measure(databasePath, output);
        var optimizedWithOutput = OptimizedOrderReportMeasurer.Measure(databasePath, output);

        return new ApplicationOptimizationComparison(
            outputMatches,
            originalWithoutOutput,
            optimizedWithoutOutput,
            originalWithOutput,
            optimizedWithOutput);
    }
}

public sealed record ApplicationOptimizationComparison(
    bool OutputMatches,
    OriginalOrderReportMeasurement OriginalWithoutOutput,
    OptimizedOrderReportMeasurement OptimizedWithoutOutput,
    OriginalOrderReportMeasurement OriginalWithOutput,
    OptimizedOrderReportMeasurement OptimizedWithOutput);
