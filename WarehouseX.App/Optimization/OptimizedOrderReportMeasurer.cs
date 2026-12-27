using System.Diagnostics;
using WarehouseX.App.Data;

namespace WarehouseX.App.Optimization;

public static class OptimizedOrderReportMeasurer
{
    public static OptimizedOrderReportMeasurement Measure(string databasePath, TextWriter output)
    {
        var interceptor = new QueryCountingInterceptor();
        using var context = WarehouseContext.Create(databasePath, interceptor);
        var report = new OptimizedOrderReport(context, output);

        interceptor.Reset();
        var stopwatch = Stopwatch.StartNew();
        var processedOrders = report.ProcessOrders();
        stopwatch.Stop();

        return new OptimizedOrderReportMeasurement(
            interceptor.QueryCount,
            stopwatch.Elapsed.TotalMilliseconds,
            processedOrders);
    }
}

public sealed record OptimizedOrderReportMeasurement(
    int DatabaseQueryCount,
    double TotalProcessingTimeMilliseconds,
    int ProcessedOrders);
