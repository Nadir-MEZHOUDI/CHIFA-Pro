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
    }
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
