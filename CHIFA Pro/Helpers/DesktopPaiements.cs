using CHIFA.Agent.Paiements;
using Microsoft.Extensions.Logging;
using Serilog.Extensions.Logging;

namespace CHIFA.Pro.Helpers;

/// <summary>
/// The CNAS payment follow-up in SmartCHIFA. Only on the main computer (the CHIFA server): its data lives in
/// smartchifa.db there, which the other computers must never open over the network.
/// </summary>
public static class DesktopPaiements
{
    private static readonly Lazy<PaiementService?> Instance = new(Create);
    private static PaiementSyncWorker? _worker;

    /// <summary>Null on a secondary computer.</summary>
    public static PaiementService? Service => Instance.Value;

    public static string Par => $"Poste {Environment.MachineName}";

    private static Microsoft.Extensions.Logging.ILogger Logger => new SerilogLoggerFactory(Serilog.Log.Logger).CreateLogger("Paiements");

    private static PaiementService? Create()
    {
        try
        {
            return DbChecker.IsLocalServer ? PaiementService.Create(Logger) : null;
        }
        catch (Exception ex)
        {
            ex.Log();
            return null;
        }
    }

    /// <summary>The daily CNAS fetch; the Windows service runs the same one and only one of them does the work.</summary>
    public static void Start()
    {
        if (Service is not { } service || _worker is not null)
            return;
        _worker = new PaiementSyncWorker(service, Logger);
        _ = _worker.StartAsync(CancellationToken.None);
    }

    public static void Stop()
    {
        var worker = _worker;
        _worker = null;
        if (worker is null)
            return;
        try
        {
            worker.StopAsync(CancellationToken.None).Wait(TimeSpan.FromSeconds(3));
            worker.Dispose();
        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }
}
