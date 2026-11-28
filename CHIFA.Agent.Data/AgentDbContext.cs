using Microsoft.EntityFrameworkCore;

namespace CHIFA.Agent.Data;

/// <summary>
/// SmartCHIFA's own data in smartchifa.db (SQLite) on the pharmacy's main computer. Never the CNAS CHIFA
/// database: that one is only ever read.
/// </summary>
public class AgentDbContext(DbContextOptions<AgentDbContext> options) : DbContext(options)
{
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<PaiementBordereau> PaiementsBordereaux => Set<PaiementBordereau>();
    public DbSet<LigneJournal> LignesJournal => Set<LigneJournal>();
    public DbSet<JournalFetchLog> JournalFetchLogs => Set<JournalFetchLog>();
    public DbSet<AnnulationFacture> AnnulationsFactures => Set<AnnulationFacture>();
    public DbSet<AnnulationHistorique> AnnulationsHistorique => Set<AnnulationHistorique>();

    /// <summary>The same options at run time and for <c>dotnet ef</c>, so migrations match the running model.</summary>
    public static DbContextOptions<AgentDbContext> Options(string connectionString) =>
        new DbContextOptionsBuilder<AgentDbContext>()
            .UseSqlite(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Contact>(e =>
        {
            e.HasKey(c => new { c.NumAssure, c.Rang });
            e.Property(c => c.NumAssure).HasMaxLength(20);
            e.Property(c => c.Rang).HasMaxLength(4);
            e.Property(c => c.Nom).HasMaxLength(200);
            e.Property(c => c.Telephone1).HasMaxLength(10);
            e.Property(c => c.Telephone2).HasMaxLength(10);
            e.Property(c => c.Note).HasMaxLength(1000);
        });

        b.Entity<Setting>(e =>
        {
            e.HasKey(s => s.Key);
            e.Property(s => s.Key).HasMaxLength(100);
        });

        b.Entity<PaiementBordereau>(e =>
        {
            e.HasKey(p => p.NumBord);
            e.Property(p => p.NumBord).HasMaxLength(10);
            e.Property(p => p.Source).HasMaxLength(10);
            e.Property(p => p.Centre).HasMaxLength(10);
            e.Property(p => p.EtatJournal).HasMaxLength(2);
        });

        b.Entity<LigneJournal>(e =>
        {
            e.HasKey(l => new { l.NumBord, l.NumFact });
            e.Property(l => l.NumBord).HasMaxLength(10);
            e.Property(l => l.NumFact).HasMaxLength(20);
            e.Property(l => l.NumAssure).HasMaxLength(20);
        });

        b.Entity<JournalFetchLog>(e =>
        {
            e.HasKey(l => l.Id);
            e.HasIndex(l => l.FetchedAt);
            e.Property(l => l.NumBord).HasMaxLength(10);
            e.Property(l => l.Source).HasMaxLength(10);
            e.Property(l => l.Endpoint).HasMaxLength(30);
            e.Property(l => l.Error).HasMaxLength(500);
        });

        b.Entity<AnnulationFacture>(e =>
        {
            e.HasKey(a => a.NumFact);
            e.HasIndex(a => a.NumBord);
            e.Property(a => a.NumFact).HasMaxLength(20);
            e.Property(a => a.NumBord).HasMaxLength(10);
            e.Property(a => a.Motif).HasMaxLength(500);
            e.Property(a => a.Par).HasMaxLength(100);
        });

        b.Entity<AnnulationHistorique>(e =>
        {
            e.HasKey(a => a.Id);
            e.HasIndex(a => a.NumFact);
            e.Property(a => a.NumFact).HasMaxLength(20);
            e.Property(a => a.Motif).HasMaxLength(500);
            e.Property(a => a.Par).HasMaxLength(100);
        });
    }
}

/// <summary>What the CNAS (or CASNOS) last said about one bordereau. A cache: the caisse is the source of truth.</summary>
public class PaiementBordereau
{
    public required string NumBord { get; set; }

    /// <summary><c>CNAS</c> or <c>CASNOS</c>.</summary>
    public required string Source { get; set; }

    /// <summary>The numeric centre code sent to the CNAS (<c>11405</c>), not its name.</summary>
    public string? Centre { get; set; }

    /// <summary>The journal's <c>etat</c>: <c>L</c> before the payment journal, <c>P</c> once it is issued.</summary>
    public string? EtatJournal { get; set; }

    public DateTime? DateChargement { get; set; }
    public DateTime? DateReception { get; set; }
    public DateTime? DatePaiement { get; set; }
    public DateTime? DateVirement { get; set; }
    public decimal MontantVire { get; set; }

    /// <summary>The lines in <see cref="LigneJournal"/> are the journal's, even when it has none.</summary>
    public bool JournalCharge { get; set; }

    /// <summary>Paid with its journal: the daily fetch leaves it alone.</summary>
    public bool Definitif { get; set; }

    public DateTime FetchedAt { get; set; }
}

/// <summary>One facture of a CNAS payment journal. No patient name: CHIFA has it.</summary>
public class LigneJournal
{
    public required string NumBord { get; set; }

    /// <summary>As the CNAS wrote it; compared without leading zeros.</summary>
    public required string NumFact { get; set; }

    public string? NumAssure { get; set; }
    public DateTime? DateFact { get; set; }
    public decimal MontPs { get; set; }
    public decimal MontMaj { get; set; }
    public decimal MontAs { get; set; }
    public decimal MontMut { get; set; }
}

/// <summary>Every call to the CNAS/CASNOS, for support. Never a name, an insured number or an amount.</summary>
public class JournalFetchLog
{
    public long Id { get; set; }
    public required string NumBord { get; set; }
    public required string Source { get; set; }
    public required string Endpoint { get; set; }
    public DateTime FetchedAt { get; set; }
    public int? HttpStatus { get; set; }
    public int? RowCount { get; set; }
    public string? Error { get; set; }
}

/// <summary>A facture the pharmacist took out of the totals in SmartCHIFA (never in CHIFA).</summary>
public class AnnulationFacture
{
    public required string NumFact { get; set; }
    public required string NumBord { get; set; }
    public bool Annulee { get; set; }
    public string? Motif { get; set; }

    /// <summary>The computer or phone that made the change.</summary>
    public required string Par { get; set; }

    public DateTime Le { get; set; }
}

/// <summary>Every cancel / restore, never deleted.</summary>
public class AnnulationHistorique
{
    public long Id { get; set; }
    public required string NumFact { get; set; }
    public bool Annulee { get; set; }
    public string? Motif { get; set; }
    public required string Par { get; set; }
    public DateTime Le { get; set; }
}

/// <summary>The pharmacist's notes on a bénéficiaire; national phone digits, see <c>AlgerianPhone</c>.</summary>
public class Contact
{
    public required string NumAssure { get; set; }
    public required string Rang { get; set; }
    public string? Nom { get; set; }
    public string? Telephone1 { get; set; }
    public string? Telephone2 { get; set; }
    public string? Note { get; set; }
    public bool Favori { get; set; }
}

/// <summary>A JSON value that changes shape with the phone app (watch rules...), so it needs no migration.</summary>
public class Setting
{
    public required string Key { get; set; }
    public required string Value { get; set; }
}
