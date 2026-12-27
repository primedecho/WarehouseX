using System.Diagnostics;
using WarehouseX.App.Data;

namespace WarehouseX.App.Baseline;

public static class OriginalOrderReportMeasurer
{
    public static OriginalOrderReportMeasurement Measure(string databasePath, TextWriter output)
    {
        var interceptor = new QueryCountingInterceptor();
        using var context = WarehouseContext.Create(databasePath, interceptor);
        var report = new OriginalOrderReport(context, output);

        interceptor.Reset();
        var stopwatch = Stopwatch.StartNew();
        var processedOrders = report.ProcessOrders();
        stopwatch.Stop();

        return new OriginalOrderReportMeasurement(
            interceptor.QueryCount,
            stopwatch.Elapsed.TotalMilliseconds,
            processedOrders);
    }
}

public sealed record OriginalOrderReportMeasurement(
    int DatabaseQueryCount,
    double TotalProcessingTimeMilliseconds,
    int ProcessedOrders);
