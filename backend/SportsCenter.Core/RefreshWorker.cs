using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SportsCenter.Core;

/// <summary>Refreshes the listing on a timer. Stops cleanly with the host.</summary>
public sealed class RefreshWorker(SportsService service, ILogger<RefreshWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();
        try
        {
            service.LoadCache();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not read the saved listing; starting empty");
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await service.RefreshAsync(stoppingToken).ConfigureAwait(false);
                await Task.Delay(service.RefreshInterval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Refresh failed; trying again shortly");
                await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            }
        }
    }
}
