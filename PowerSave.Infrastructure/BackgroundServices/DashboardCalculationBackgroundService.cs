using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PowerSave.Application.Interfaces;

namespace PowerSave.Infrastructure.BackgroundServices;

public sealed class DashboardCalculationBackgroundService : BackgroundService
{
    private readonly ICalculationJobQueue _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DashboardCalculationBackgroundService> _logger;

    public DashboardCalculationBackgroundService(
        ICalculationJobQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<DashboardCalculationBackgroundService> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("DashboardCalculationBackgroundService started.");

        await foreach (var jobId in _queue.DequeueAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var calculationService = scope.ServiceProvider.GetRequiredService<IDashboardCalculationService>();
                await calculationService.ProcessJobAsync(jobId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Dashboard calculation job {JobId} failed.", jobId);
            }
        }

        _logger.LogInformation("DashboardCalculationBackgroundService stopped.");
    }
}
