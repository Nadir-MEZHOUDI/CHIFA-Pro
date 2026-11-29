using CHIFA.Agent;
using CHIFA.Agent.Data;
using CHIFA.Agent.Paiements;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;

namespace CHIFA.Tests.Paiements;

public sealed class PaiementStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "chifa-paiements-" + Guid.NewGuid().ToString("N"));
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0);

    private PaiementStore NewStore() => new(new LocalDb(NullLogger.Instance, Path.Combine(_folder, "smartchifa.db")));

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private static CnasJournal Journal(params CnasLigne[] lignes) => new("P", new DateTime(2026, 10, 1), new DateTime(2026, 10, 1), new DateTime(2026, 11, 9), lignes);

    private static CnasLigne Ligne(string num, decimal ps) => new(num, "000000000001", new DateTime(2026, 10, 14), ps, 10m, ps, 0m);

    [Fact]
    public async Task Paid_bordereau_with_its_journal_is_final_and_read_back()
    {
        var etat = new CnasEtatBord(new DateTime(2026, 10, 1), new DateTime(2026, 10, 1), new DateTime(2026, 11, 9), new DateTime(2026, 11, 19), 818_391.54m);
        await NewStore().SaveCnasAsync("023926", "11405", etat, Journal(Ligne("1", 100.25m), Ligne("2", 50m)), Now);

        var (row, lignes) = await NewStore().GetAsync("023926");

        row!.Definitif.Should().BeTrue();
        row.MontantVire.Should().Be(818_391.54m);
        row.EtatJournal.Should().Be("P");
        row.Centre.Should().Be("11405");
        lignes.Should().HaveCount(2);
        lignes.Single(l => l.NumFact == "1").MontPs.Should().Be(100.25m);
        PaiementStore.ToJournal(row, lignes)!.Lignes.Should().HaveCount(2);
    }

    [Fact]
    public async Task Failed_fetch_keeps_what_was_saved()
    {
        var store = NewStore();
        await store.SaveCnasAsync("1", "11405", new CnasEtatBord(Now, null, null, null, 0m), Journal(Ligne("1", 100m)), Now);

        await store.SaveCnasAsync("1", "11405", etat: null, journal: null, Now.AddDays(1));
        await store.SaveCnasAsync("1", "11405", new CnasEtatBord(Now, null, null, null, 0m), journal: null, Now.AddDays(2));

        var (row, lignes) = await store.GetAsync("1");
        lignes.Should().ContainSingle();
        row!.JournalCharge.Should().BeTrue();
        row.Definitif.Should().BeFalse();
        row.FetchedAt.Should().Be(Now.AddDays(2));
    }

    [Fact]
    public async Task New_journal_replaces_the_old_lines()
    {
        var store = NewStore();
        await store.SaveCnasAsync("1", "11405", null, Journal(Ligne("1", 100m), Ligne("2", 100m)), Now);
        await store.SaveCnasAsync("1", "11405", null, Journal(Ligne("3", 100m)), Now);

        (await store.GetAsync("1")).Lignes.Select(l => l.NumFact).Should().Equal("3");
    }

    [Fact]
    public async Task Cancel_and_restore_are_kept_in_the_history()
    {
        var store = NewStore();
        await store.SetAnnulationAsync(" 0060175126 ", "023926", true, " Doublon ", "Poste PHARMA-01", Now);
        (await store.GetAnnulationsAsync("023926")).Select(a => a.NumFact).Should().Equal("0060175126");

        await store.SetAnnulationAsync("0060175126", "023926", false, null, "Téléphone", Now.AddHours(1));

        (await store.GetAnnulationsAsync("023926")).Should().BeEmpty();
        await using var ctx = await store.Db.CreateDbContextAsync();
        var current = ctx.AnnulationsFactures.Single();
        current.Annulee.Should().BeFalse();
        current.Par.Should().Be("Téléphone");
        var history = ctx.AnnulationsHistorique.OrderBy(h => h.Id).ToList();
        history.Select(h => (h.Annulee, h.Motif, h.Par)).Should().Equal((true, "Doublon", "Poste PHARMA-01"), (false, (string?)null, "Téléphone"));
    }

    [Fact]
    public async Task Old_fetch_logs_are_dropped()
    {
        var store = NewStore();
        await store.LogAsync(new JournalFetchLog { NumBord = "1", Source = "CNAS", Endpoint = "etatBordPS", FetchedAt = Now.AddDays(-100), HttpStatus = 200 });
        await store.LogAsync(new JournalFetchLog { NumBord = "1", Source = "CNAS", Endpoint = "etatBordPS", FetchedAt = Now, Error = new string('x', 900) });

        await using var ctx = await store.Db.CreateDbContextAsync();
        var logs = ctx.JournalFetchLogs.ToList();
        logs.Should().ContainSingle();
        logs[0].Error.Should().HaveLength(500);
    }
}
