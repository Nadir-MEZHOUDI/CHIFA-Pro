using System.Collections.Concurrent;
using System.Text.Json;
using CHIFA.Agent.Data;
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

    /// <summary>A <see cref="Setting"/> holding JSON; null when absent or unreadable.</summary>
    public async Task<T?> LoadSettingAsync<T>(string key) where T : class
    {
        await using var context = await CreateDbContextAsync();
        if (await context.Settings.FindAsync(key) is not { } setting)
            return null;
        try
        {
            return JsonSerializer.Deserialize<T>(setting.Value);
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Unreadable {Key} in {Path}, starting over", key, Path);
            return null;
        }
    }

    public async Task SaveSettingAsync<T>(string key, T value)
    {
        var json = JsonSerializer.Serialize(value);
        await using var context = await CreateDbContextAsync();
        if (await context.Settings.FindAsync(key) is { } setting)
            setting.Value = json;
        else
            context.Settings.Add(new Setting { Key = key, Value = json });
        await context.SaveChangesAsync();
    }

    private async Task PrepareAsync()
    {
        var folder = System.IO.Path.GetDirectoryName(Path)!;
        Directory.CreateDirectory(folder);
        // The -wal and -shm files are created by whichever process opens the base first: the folder must let
        // both the LocalSystem service and the pharmacist's account write them.
        SharedFile.AllowUsers(new DirectoryInfo(folder), logger);

        await using var db = new AgentDbContext(AgentDbContext.Options(ConnectionString));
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
}
