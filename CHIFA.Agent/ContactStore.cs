using CHIFA.Agent.Data;
using CHIFA.Contract;
using Microsoft.EntityFrameworkCore;

namespace CHIFA.Agent;

/// <summary>A contact the agent refuses to save; the message is in French and safe to show on the phone.</summary>
public class ContactRejectedException(string message) : Exception(message);

/// <summary>
/// The pharmacist's patient phone book, in <see cref="LocalDb"/> on the pharmacy's main computer, shared by the
/// Windows service and SmartCHIFA, never written to the CHIFA database.
/// </summary>
public class ContactStore(LocalDb db)
{
    public LocalDb Db { get; } = db;

    public async Task<List<PatientContact>> LoadAllAsync()
    {
        await using var context = await Db.CreateDbContextAsync();
        var all = await context.Contacts.AsNoTracking().ToListAsync();
        return all.Select(ToContract)
            .OrderBy(c => c.Nom, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.NumAssure).ThenBy(c => c.Rang)
            .ToList();
    }

    /// <returns>The saved contact, or an empty one for this patient.</returns>
    public async Task<PatientContact> GetAsync(PatientKey key)
    {
        var numAssure = key.NumAssure.Trim();
        var rang = key.Rang.Trim();
        await using var context = await Db.CreateDbContextAsync();
        var row = await context.Contacts.AsNoTracking().FirstOrDefaultAsync(c => c.NumAssure == numAssure && c.Rang == rang);
        return row is null ? new PatientContact(numAssure, rang) : ToContract(row);
    }

    /// <returns>The contact as stored (normalised phones). An empty contact is removed.</returns>
    public async Task<PatientContact> SaveAsync(PatientContact contact)
    {
        if (contact.Problem() is { } problem)
            throw new ContactRejectedException(problem);

        var clean = Normalize(contact);
        await using var context = await Db.CreateDbContextAsync();
        // Takes the write lock first, so the count and the save see the same book in both processes.
        await using var transaction = await context.Database.BeginTransactionAsync();
        var row = await context.Contacts.FindAsync(clean.NumAssure, clean.Rang);

        if (clean.IsEmpty)
        {
            if (row is not null)
                context.Contacts.Remove(row);
        }
        else if (row is null)
        {
            if (await context.Contacts.CountAsync() >= PatientContact.MaxContacts)
                throw new ContactRejectedException($"Carnet plein : au plus {PatientContact.MaxContacts} patients.");
            context.Contacts.Add(ToEntity(clean));
        }
        else
        {
            context.Entry(row).CurrentValues.SetValues(ToEntity(clean));
        }

        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return clean;
    }

    /// <summary>Trims everything, keeps national digits, and moves a lone second phone to the first.</summary>
    public static PatientContact Normalize(PatientContact c)
    {
        var phones = new[] { AlgerianPhone.Normalize(c.Telephone1), AlgerianPhone.Normalize(c.Telephone2) }
            .OfType<string>()
            .Distinct()
            .ToList();
        var note = c.Note?.Trim();
        return new PatientContact(
            c.NumAssure.Trim(),
            c.Rang.Trim(),
            string.IsNullOrWhiteSpace(c.Nom) ? null : c.Nom.Trim(),
            phones.ElementAtOrDefault(0),
            phones.ElementAtOrDefault(1),
            string.IsNullOrEmpty(note) ? null : note[..Math.Min(note.Length, PatientContact.MaxNoteLength)],
            c.Favori);
    }

    internal static Contact ToEntity(PatientContact c) => new()
    {
        NumAssure = c.NumAssure,
        Rang = c.Rang,
        Nom = c.Nom,
        Telephone1 = c.Telephone1,
        Telephone2 = c.Telephone2,
        Note = c.Note,
        Favori = c.Favori
    };

    private static PatientContact ToContract(Contact c) => new(c.NumAssure, c.Rang, c.Nom, c.Telephone1, c.Telephone2, c.Note, c.Favori);
}
