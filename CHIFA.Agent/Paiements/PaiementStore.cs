using CHIFA.Agent.Data;
using Microsoft.EntityFrameworkCore;

namespace CHIFA.Agent.Paiements;

/// <summary>
/// The CNAS answers kept in smartchifa.db, and the pharmacist's cancelled factures. A failed fetch never erases what
/// was saved before: an old answer with its date is better than nothing.
/// </summary>
public class PaiementStore(LocalDb db)
{
    public const string SourceCnas = "CNAS";

    /// <summary>Fetch logs older than this are dropped.</summary>
    public static readonly TimeSpan LogRetention = TimeSpan.FromDays(90);

    public LocalDb Db => db;

    public async Task<(PaiementBordereau? Etat, List<LigneJournal> Lignes)> GetAsync(string numBord)
    {
        await using var ctx = await db.CreateDbContextAsync();
        var etat = await ctx.PaiementsBordereaux.AsNoTracking().FirstOrDefaultAsync(p => p.NumBord == numBord);
        var lignes = await ctx.LignesJournal.AsNoTracking().Where(l => l.NumBord == numBord).ToListAsync();
        return (etat, lignes);
    }

    public async Task<Dictionary<string, PaiementBordereau>> GetAllAsync(IEnumerable<string> numBords)
    {
        var nums = numBords.ToList();
        await using var ctx = await db.CreateDbContextAsync();
        return await ctx.PaiementsBordereaux.AsNoTracking().Where(p => nums.Contains(p.NumBord)).ToDictionaryAsync(p => p.NumBord);
    }

    /// <summary>The saved answers of several bordereaux with their journal lines, and their cancelled factures.</summary>
    public async Task<(Dictionary<string, PaiementBordereau> Etats, ILookup<string, LigneJournal> Lignes, ILookup<string, string> Annulees)>
        GetManyAsync(IReadOnlyCollection<string> numBords)
    {
        await using var ctx = await db.CreateDbContextAsync();
        var etats = await ctx.PaiementsBordereaux.AsNoTracking().Where(p => numBords.Contains(p.NumBord)).ToDictionaryAsync(p => p.NumBord);
        var lignes = (await ctx.LignesJournal.AsNoTracking().Where(l => numBords.Contains(l.NumBord)).ToListAsync())
            .ToLookup(l => l.NumBord);
        var annulees = (await ctx.AnnulationsFactures.AsNoTracking().Where(a => a.Annulee && numBords.Contains(a.NumBord)).ToListAsync())
            .ToLookup(a => a.NumBord, a => PaiementCalculator.Normalize(a.NumFact));
        return (etats, lignes, annulees);
    }

    public async Task<List<AnnulationFacture>> GetAnnulationsAsync(string numBord)
    {
        await using var ctx = await db.CreateDbContextAsync();
        return await ctx.AnnulationsFactures.AsNoTracking().Where(a => a.NumBord == numBord && a.Annulee).ToListAsync();
    }

    public async Task<string?> GetSettingAsync(string key)
    {
        await using var ctx = await db.CreateDbContextAsync();
        return (await ctx.Settings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == key))?.Value;
    }

    /// <summary>
    /// Sets <paramref name="key"/> to <paramref name="value"/> unless it already holds it, in one transaction:
    /// when the service and SmartCHIFA both try, only one gets <c>true</c>.
    /// </summary>
    public async Task<bool> ClaimSettingAsync(string key, string value)
    {
        await using var ctx = await db.CreateDbContextAsync();
        await using var tx = await ctx.Database.BeginTransactionAsync();
        var row = await ctx.Settings.FirstOrDefaultAsync(s => s.Key == key);
        if (row?.Value == value)
            return false;
        if (row is null)
            ctx.Settings.Add(new Setting { Key = key, Value = value });
        else
            row.Value = value;
        await ctx.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }

    /// <summary>
    /// Saves what the CNAS answered. A null <paramref name="etat"/> or <paramref name="journal"/> means that call
    /// failed: the saved value stays. The journal's lines are replaced together, in one transaction.
    /// </summary>
    public async Task SaveCnasAsync(string numBord, string? centre, CnasEtatBord? etat, CnasJournal? journal, DateTime now)
    {
        if (etat is null && journal is null)
            return;

        await using var ctx = await db.CreateDbContextAsync();
        await using var tx = await ctx.Database.BeginTransactionAsync();

        var row = await ctx.PaiementsBordereaux.FirstOrDefaultAsync(p => p.NumBord == numBord);
        if (row is null)
        {
            row = new PaiementBordereau { NumBord = numBord, Source = SourceCnas };
            ctx.PaiementsBordereaux.Add(row);
        }

        row.Centre = centre ?? row.Centre;
        row.FetchedAt = now;

        if (etat is not null)
        {
            row.DateChargement = etat.DateChargement ?? row.DateChargement;
            row.DateReception = etat.DateReception ?? row.DateReception;
            row.DatePaiement = etat.DatePaiement ?? row.DatePaiement;
            row.DateVirement = etat.DateVirement ?? row.DateVirement;
            row.MontantVire = etat.MontantVire > 0 ? etat.MontantVire : row.MontantVire;
        }

        if (journal is not null)
        {
            row.EtatJournal = journal.Etat;
            row.DateChargement ??= journal.DateChargement;
            row.DateReception ??= journal.DateReception;
            row.DatePaiement ??= journal.DatePaiement;

            await ctx.LignesJournal.Where(l => l.NumBord == numBord).ExecuteDeleteAsync();
            ctx.LignesJournal.AddRange(journal.Lignes
                .GroupBy(l => l.NumFact)
                .Select(g => new LigneJournal
                {
                    NumBord = numBord,
                    NumFact = g.Key,
                    NumAssure = g.First().NumAssure,
                    DateFact = g.First().DateFact,
                    MontPs = g.Sum(l => l.MontPs),
                    MontMaj = g.Sum(l => l.MontMaj),
                    MontAs = g.Sum(l => l.MontAs),
                    MontMut = g.Sum(l => l.MontMut)
                }));
            row.JournalCharge = journal.EstPaye;
        }

        row.Definitif = row.JournalCharge && (row.DateVirement is not null || row.MontantVire > 0);

        await ctx.SaveChangesAsync();
        await tx.CommitAsync();
    }

    public async Task LogAsync(JournalFetchLog entry)
    {
        await using var ctx = await db.CreateDbContextAsync();
        entry.Error = entry.Error is { Length: > 500 } e ? e[..500] : entry.Error;
        ctx.JournalFetchLogs.Add(entry);
        await ctx.SaveChangesAsync();
        await ctx.JournalFetchLogs.Where(l => l.FetchedAt < entry.FetchedAt - LogRetention).ExecuteDeleteAsync();
    }

    /// <summary>The cancelled factures of a bordereau, by normalised number.</summary>
    public async Task<HashSet<string>> GetAnnuleesAsync(string numBord)
    {
        await using var ctx = await db.CreateDbContextAsync();
        var nums = await ctx.AnnulationsFactures.AsNoTracking()
            .Where(a => a.NumBord == numBord && a.Annulee).Select(a => a.NumFact).ToListAsync();
        return nums.Select(PaiementCalculator.Normalize).ToHashSet();
    }

    public async Task<AnnulationFacture?> GetAnnulationAsync(string numFact)
    {
        await using var ctx = await db.CreateDbContextAsync();
        return await ctx.AnnulationsFactures.AsNoTracking().FirstOrDefaultAsync(a => a.NumFact == numFact);
    }

    /// <summary>Cancels or restores a facture and keeps the change in the history.</summary>
    public async Task<AnnulationFacture> SetAnnulationAsync(string numFact, string numBord, bool annulee, string? motif, string par, DateTime now)
    {
        numFact = numFact.Trim();
        motif = string.IsNullOrWhiteSpace(motif) ? null : motif.Trim();

        await using var ctx = await db.CreateDbContextAsync();
        await using var tx = await ctx.Database.BeginTransactionAsync();

        var row = await ctx.AnnulationsFactures.FirstOrDefaultAsync(a => a.NumFact == numFact);
        if (row is null)
        {
            row = new AnnulationFacture { NumFact = numFact, NumBord = numBord.Trim(), Par = par };
            ctx.AnnulationsFactures.Add(row);
        }

        row.NumBord = numBord.Trim();
        row.Annulee = annulee;
        row.Motif = motif;
        row.Par = par;
        row.Le = now;
        ctx.AnnulationsHistorique.Add(new AnnulationHistorique { NumFact = numFact, Annulee = annulee, Motif = motif, Par = par, Le = now });

        await ctx.SaveChangesAsync();
        await tx.CommitAsync();
        return row;
    }

    public async Task<List<AnnulationHistorique>> GetHistoriqueAsync(string numFact)
    {
        await using var ctx = await db.CreateDbContextAsync();
        return await ctx.AnnulationsHistorique.AsNoTracking()
            .Where(a => a.NumFact == numFact.Trim()).OrderBy(a => a.Id).ToListAsync();
    }

    /// <summary>The saved journal, as <see cref="PaiementCalculator.Reconcile"/> wants it; null when none was read.</summary>
    public static CnasJournal? ToJournal(PaiementBordereau? etat, IEnumerable<LigneJournal> lignes) =>
        etat?.EtatJournal is null
            ? null
            : new CnasJournal(etat.EtatJournal, etat.DateChargement, etat.DateReception, etat.DatePaiement,
                lignes.Select(l => new CnasLigne(l.NumFact, l.NumAssure, l.DateFact, l.MontPs, l.MontMaj, l.MontAs, l.MontMut)).ToList());

    public static CnasEtatBord? ToEtat(PaiementBordereau? etat) =>
        etat is null ? null : new CnasEtatBord(etat.DateChargement, etat.DateReception, etat.DatePaiement, etat.DateVirement, etat.MontantVire);
}
