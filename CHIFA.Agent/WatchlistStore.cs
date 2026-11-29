using System.Text.Json;
using CHIFA.Agent.Data;
using CHIFA.Contract;

namespace CHIFA.Agent;

/// <summary>
/// The watch rules, one JSON <see cref="Setting"/> in <see cref="LocalDb"/>: the rules change shape with the phone
/// app, and a JSON value follows without a migration.
/// </summary>
public class WatchlistStore(ILogger logger, LocalDb db)
{
    private const string SettingKey = "watchlist";

    public LocalDb Db { get; } = db;

    public async Task<Watchlist> LoadAsync()
    {
        await using var context = await Db.CreateDbContextAsync();
        if (await context.Settings.FindAsync(SettingKey) is not { } setting)
            return new Watchlist();
        try
        {
            return JsonSerializer.Deserialize<Watchlist>(setting.Value) ?? new Watchlist();
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Unreadable watch rules in {Path}, none applied", Db.Path);
            return new Watchlist();
        }
    }

    public async Task<Watchlist> SaveAsync(Watchlist watchlist)
    {
        var clean = Normalize(watchlist);
        var json = JsonSerializer.Serialize(clean);
        await using var context = await Db.CreateDbContextAsync();
        if (await context.Settings.FindAsync(SettingKey) is { } setting)
            setting.Value = json;
        else
            context.Settings.Add(new Setting { Key = SettingKey, Value = json });
        await context.SaveChangesAsync();
        return clean;
    }

    public static Watchlist Normalize(Watchlist w) => new(
        w.Psychotropes,
        w.MontantMin > 0 ? Math.Round(w.MontantMin.Value, 2) : null,
        w.BoitesMin > 0 ? w.BoitesMin : null,
        w.Patients
            .Where(p => !string.IsNullOrWhiteSpace(p.NumAssure) && !string.IsNullOrWhiteSpace(p.Rang))
            .Select(p => p with { NumAssure = p.NumAssure.Trim(), Rang = p.Rang.Trim(), Nom = p.Nom?.Trim() })
            .DistinctBy(p => (p.NumAssure, p.Rang))
            .Take(Watchlist.MaxItems)
            .ToList(),
        w.Medicaments
            .Where(m => !string.IsNullOrWhiteSpace(m.NumEnr))
            .Select(m => m with { NumEnr = m.NumEnr.Trim(), Nom = m.Nom?.Trim() })
            .DistinctBy(m => m.NumEnr)
            .Take(Watchlist.MaxItems)
            .ToList());
}
