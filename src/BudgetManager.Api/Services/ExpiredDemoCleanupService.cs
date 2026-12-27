using BudgetManager.Api.Configuration;
using BudgetManager.Application.Commands;
using Microsoft.Extensions.Options;

namespace BudgetManager.Api.Services;

public sealed class ExpiredDemoCleanupService(
    IServiceScopeFactory scopeFactory,
    IOptions<DemoConfiguration> options,
    ILogger<ExpiredDemoCleanupService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.CleanupIntervalMinutes));
        do
        {
            await DeleteExpiredDemosAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DeleteExpiredDemosAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IMediator>().Send(new DeleteExpiredDemosCommand(), cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Deleting expired demos failed");
        }
    }
}
