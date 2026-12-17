using System.Diagnostics;
using RapidWiki.Infrastructure.Persistence;

namespace RapidWiki.Api.Observability;

internal sealed class ApiHealthSampler(
    ApiHealthMetrics metrics, MySqlConnectivity mysql, TimeProvider clock, ILogger<ApiHealthSampler> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var process = Process.GetCurrentProcess();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30), clock);
        var previousCpu = process.TotalProcessorTime;
        var previousTime = clock.GetTimestamp();
        bool? previousMySql = null;
        var first = true;

        do
        {
            process.Refresh();
            var currentTime = clock.GetTimestamp();
            var currentCpu = process.TotalProcessorTime;
            var elapsed = clock.GetElapsedTime(previousTime, currentTime).TotalSeconds;
            double? cpu = first || elapsed <= 0 ? null :
                Math.Clamp(100 * (currentCpu - previousCpu).TotalSeconds / (elapsed * Environment.ProcessorCount), 0, 100);
            var memoryMiB = process.WorkingSet64 / (1024d * 1024d);
            previousTime = currentTime;
            previousCpu = currentCpu;
            first = false;

            var available = await mysql.CheckAsync(stoppingToken);
            if (available != previousMySql && !available)
                logger.LogWarning("A sondagem de conectividade do MySQL falhou.");

            previousMySql = available;
            metrics.RecordProcess(cpu, memoryMiB, available);
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
