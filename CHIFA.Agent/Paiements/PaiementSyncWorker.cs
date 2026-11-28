namespace CHIFA.Agent.Paiements;

/// <summary>
/// Runs <see cref="PaiementService.SyncDailyAsync"/> every half hour; it does real work once a day. Started by the
/// Windows service and by SmartCHIFA on the main computer: the shared claim in smartchifa.db keeps it to one run.
/// </summary>
public class PaiementSyncWorker(PaiementService paiements, ILogger logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let the CHIFA server and the gateway connection start first.
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await paiements.SyncDailyAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Payment follow-up: daily fetch failed, next try in {Minutes} min", Interval.TotalMinutes);
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
