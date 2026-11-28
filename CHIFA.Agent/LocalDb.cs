using System.Collections.Concurrent;
using System.Text.Json;
using CHIFA.Agent.Data;
using CHIFA.Contract;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CHIFA.Agent;

/// <summary>
/// Creates <see cref="AgentDbContext"/>s on smartchifa.db, on the pharmacy's main computer, shared by the Windows
/// service and SmartCHIFA. The first one of each process applies the EF migrations. Never open this file through
/// a network share: SQLite locking is not safe there.
/// </summary>
public class LocalDb(ILogger logger, string? path = null)
{
    private static readonly ConcurrentDictionary<string, Lazy<Task>> Ready = new(StringComparer.OrdinalIgnoreCase);

    public static string DefaultPath => System.IO.Path.Combine(SharedFile.Folder, "smartchifa.db");

    public string Path { get; } = path ?? DefaultPath;

    // Default Timeout also bounds the wait while the other process holds the write lock.
    private string ConnectionString => new SqliteConnectionStringBuilder { DataSource = Path, DefaultTimeout = 10 }.ToString();

    public async Task<AgentDbContext> CreateDbContextAsync()
    {
        var ready = Ready.GetOrAdd(Path, _ => new Lazy<Task>(PrepareAsync));
        try
        {
            await ready.Value;
        }
        catch
        {
            // Try again on the next call rather than keeping the failure until a restart.
            Ready.TryRemove(new KeyValuePair<string, Lazy<Task>>(Path, ready));
            throw;
        }

        return new AgentDbContext(AgentDbContext.Options(ConnectionString));
    }

    private async Task PrepareAsync()
    {
        var folder = System.IO.Path.GetDirectoryName(Path)!;
        Directory.CreateDirectory(folder);
        // The -wal and -shm files are created by whichever process opens the base first: the folder must let
        // both the LocalSystem service and the pharmacist's account write them.
        SharedFile.AllowUsers(new DirectoryInfo(folder), logger);

        await using (var db = new AgentDbContext(AgentDbContext.Options(ConnectionString)))
        {
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = WAL;");
            SharedFile.AllowUsers(new FileInfo(Path), logger);

            var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
            if (pending.Count > 0)
            {
                // EF takes a lock in the base: the service and SmartCHIFA starting together apply each migration once.
                await db.Database.MigrateAsync();
                logger.LogInformation("{Path}: applied {Migrations}", Path, string.Join(", ", pending));
            }
        }

        await ImportJsonAsync(folder);
    }

    /// <summary>
    /// Brings in contacts.json and watchlist.json from the versions before this base, once: each file is renamed
    /// *.imported when its content is in. An unreadable file is left where it is, for support to look at.
    /// </summary>
    private async Task ImportJsonAsync(string folder)
    {
        var contactsFile = System.IO.Path.Combine(folder, "contacts.json");
        if (File.Exists(contactsFile))
        {
            try
            {
                List<PatientContact> contacts;
                await using (var stream = File.OpenRead(contactsFile))
                    contacts = await JsonSerializer.DeserializeAsync<List<PatientContact>>(stream) ?? [];

                await using var db = new AgentDbContext(AgentDbContext.Options(ConnectionString));
                var known = (await db.Contacts.Select(c => new { c.NumAssure, c.Rang }).ToListAsync())
                    .Select(k => (k.NumAssure, k.Rang)).ToHashSet();
                var added = contacts.Where(c => c.Problem() is null).Select(ContactStore.Normalize)
                    .Where(c => !c.IsEmpty)
                    .DistinctBy(c => (c.NumAssure, c.Rang))
                    .Where(c => known.Add((c.NumAssure, c.Rang)))
                    .Select(ContactStore.ToEntity)
                    .ToList();
                db.Contacts.AddRange(added);
                await SaveImportAsync(db);
                MarkImported(contactsFile);
                logger.LogInformation("{Count} contacts imported from {Path}", added.Count, contactsFile);
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Unreadable {Path}, not imported", contactsFile);
            }
        }

        var watchlistFile = System.IO.Path.Combine(folder, "watchlist.json");
        if (File.Exists(watchlistFile))
        {
            try
            {
                var watchlist = WatchlistStore.Normalize(JsonSerializer.Deserialize<Watchlist>(await File.ReadAllTextAsync(watchlistFile)) ?? new Watchlist());
                await using var db = new AgentDbContext(AgentDbContext.Options(ConnectionString));
                if (await db.Settings.FindAsync(WatchlistStore.SettingKey) is null)
                {
                    db.Settings.Add(new Setting { Key = WatchlistStore.SettingKey, Value = JsonSerializer.Serialize(watchlist) });
                    await SaveImportAsync(db);
                }

                MarkImported(watchlistFile);
            }
            catch (JsonException ex)
            {
                logger.LogError(ex, "Unreadable {Path}, not imported", watchlistFile);
            }
        }
    }

    private async Task SaveImportAsync(AgentDbContext db)
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex)
        {
            // The other process imported the same file at the same moment.
            logger.LogDebug(ex, "Already imported");
        }
    }

    private void MarkImported(string file)
    {
        try
        {
            File.Move(file, file + ".imported", overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The other process moved it first, or it cannot be renamed: importing again adds nothing new.
            logger.LogDebug(ex, "Could not rename {Path}", file);
        }
    }
}
