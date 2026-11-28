using System.Text.Json;
using CHIFA.Agent;
using CHIFA.Contract;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CHIFA.Tests.Gateway;

public sealed class ContactStoreTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "chifa-contacts-" + Guid.NewGuid().ToString("N"));

    private LocalDb Db => new(NullLogger.Instance, Path.Combine(_folder, "smartchifa.db"));

    private ContactStore NewStore() => new(Db);

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Unknown_patient_gets_an_empty_contact()
    {
        var contact = await NewStore().GetAsync(new PatientKey("123", "00"));

        contact.Should().Be(new PatientContact("123", "00"));
        contact.IsEmpty.Should().BeTrue();
    }

    [Fact]
    public async Task Saved_contact_is_read_back_by_another_instance_with_normalised_phones()
    {
        await NewStore().SaveAsync(new PatientContact(" 123 ", "01", " BENALI Ahmed ", "+213 661 23 45 67", "021.23.45.67", "  Allergique à la pénicilline ", true));

        var read = await NewStore().GetAsync(new PatientKey("123", "01"));

        read.Should().Be(new PatientContact("123", "01", "BENALI Ahmed", "0661234567", "021234567", "Allergique à la pénicilline", true));
    }

    [Fact]
    public async Task Saving_again_replaces_the_contact_and_keeps_the_others()
    {
        var store = NewStore();
        await store.SaveAsync(new PatientContact("1", "00", "A", "0550000001"));
        await store.SaveAsync(new PatientContact("2", "00", "B", "0770000002", Favori: true));
        await store.SaveAsync(new PatientContact("1", "00", "A", "0660000003"));

        var all = await store.LoadAllAsync();

        all.Should().BeEquivalentTo([
            new PatientContact("1", "00", "A", "0660000003"),
            new PatientContact("2", "00", "B", "0770000002", Favori: true)
        ]);
    }

    [Fact]
    public async Task Clearing_every_field_removes_the_contact_from_the_file()
    {
        var store = NewStore();
        await store.SaveAsync(new PatientContact("1", "00", "A", "0550000001", Note: "x", Favori: true));

        var saved = await store.SaveAsync(new PatientContact("1", "00", "A", "  ", null, " "));

        saved.IsEmpty.Should().BeTrue();
        (await store.LoadAllAsync()).Should().BeEmpty();
    }

    [Fact]
    public async Task Lone_second_phone_moves_up_and_a_repeated_number_is_kept_once()
    {
        var store = NewStore();

        var moved = await store.SaveAsync(new PatientContact("1", "00", Telephone2: "0661234567"));
        var deduped = await store.SaveAsync(new PatientContact("2", "00", Telephone1: "0661234567", Telephone2: "+213661234567"));

        moved.Should().Be(new PatientContact("1", "00", Telephone1: "0661234567"));
        deduped.Should().Be(new PatientContact("2", "00", Telephone1: "0661234567"));
    }

    [Theory]
    [InlineData("0812345678", null)]
    [InlineData("0661234567", "123")]
    public async Task Invalid_phone_is_refused_with_a_french_message(string phone1, string? phone2)
    {
        var store = NewStore();

        var save = () => store.SaveAsync(new PatientContact("1", "00", Telephone1: phone1, Telephone2: phone2));

        (await save.Should().ThrowAsync<ContactRejectedException>()).Which.Message.Should().Contain("invalide");
        File.Exists(store.Db.Path).Should().BeFalse();
    }

    [Fact]
    public async Task Too_long_a_note_is_refused()
    {
        var save = () => NewStore().SaveAsync(new PatientContact("1", "00", Note: new string('x', PatientContact.MaxNoteLength + 1)));

        await save.Should().ThrowAsync<ContactRejectedException>();
    }

    [Fact]
    public async Task Old_json_files_are_imported_once_and_kept_renamed()
    {
        Directory.CreateDirectory(_folder);
        var contactsFile = Path.Combine(_folder, "contacts.json");
        var watchlistFile = Path.Combine(_folder, "watchlist.json");
        await File.WriteAllTextAsync(contactsFile, JsonSerializer.Serialize(new[]
        {
            new PatientContact("1", "00", "A", "0661234567", Favori: true),
            new PatientContact("2", "00", "B", "pas un numéro"),
            new PatientContact("3", "00", "C")
        }));
        await File.WriteAllTextAsync(watchlistFile, JsonSerializer.Serialize(new Watchlist(true, 3000, Medicaments: [new(" M1 ", "Doliprane")])));

        var contacts = await NewStore().LoadAllAsync();
        var watchlist = await new WatchlistStore(NullLogger.Instance, Db).LoadAsync();

        contacts.Should().BeEquivalentTo([new PatientContact("1", "00", "A", "0661234567", Favori: true)], "an invalid or empty contact is not brought in");
        watchlist.Psychotropes.Should().BeTrue();
        watchlist.MontantMin.Should().Be(3000);
        watchlist.Medicaments.Should().ContainSingle().Which.NumEnr.Should().Be("M1");
        File.Exists(contactsFile).Should().BeFalse();
        File.Exists(contactsFile + ".imported").Should().BeTrue();
        File.Exists(watchlistFile + ".imported").Should().BeTrue();
    }

    [Fact]
    public async Task Unreadable_json_file_is_left_in_place_and_the_book_still_works()
    {
        Directory.CreateDirectory(_folder);
        var contactsFile = Path.Combine(_folder, "contacts.json");
        await File.WriteAllTextAsync(contactsFile, "{ not json");

        var saved = await NewStore().SaveAsync(new PatientContact("1", "00", Telephone1: "0661234567"));

        saved.Telephone1.Should().Be("0661234567");
        (await File.ReadAllTextAsync(contactsFile)).Should().Be("{ not json");
    }

    [Fact]
    public async Task Base_is_created_with_every_migration_in_wal_mode()
    {
        await NewStore().LoadAllAsync();

        await using var db = await Db.CreateDbContextAsync();
        (await db.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        (await db.Database.GetAppliedMigrationsAsync()).Should().Equal(db.Database.GetMigrations());
        (await EntityFrameworkQueryableExtensions.ToListAsync(db.Database.SqlQueryRaw<string>("SELECT journal_mode AS Value FROM pragma_journal_mode")))
            .Should().Equal("wal");
    }

    [Fact]
    public async Task Watch_rules_are_saved_normalised_and_read_back()
    {
        await new WatchlistStore(NullLogger.Instance, Db).SaveAsync(new Watchlist(BoitesMin: 0, Patients: [new(" 123 ", "01", " A "), new("123", "01", "dup")]));

        var read = await new WatchlistStore(NullLogger.Instance, Db).LoadAsync();

        read.BoitesMin.Should().BeNull();
        read.Patients.Should().ContainSingle().Which.Should().Be(new WatchedPatient("123", "01", "A"));
    }

    [Fact]
    public async Task Concurrent_saves_from_two_stores_lose_nothing()
    {
        var first = NewStore();
        var second = NewStore();

        await Task.WhenAll(Enumerable.Range(1, 40).Select(i =>
            (i % 2 == 0 ? first : second).SaveAsync(new PatientContact(i.ToString(), "00", Telephone1: "0661234567"))));

        (await first.LoadAllAsync()).Should().HaveCount(40);
    }
}

public class AlgerianPhoneTests
{
    [Theory]
    [InlineData("0661234567", "0661234567")]
    [InlineData("0550 12 34 56", "0550123456")]
    [InlineData("07.70.12.34.56", "0770123456")]
    [InlineData("+213661234567", "0661234567")]
    [InlineData("+213 (0) 661 23 45 67", "0661234567")]
    [InlineData("00213 661 23 45 67", "0661234567")]
    [InlineData("213661234567", "0661234567")]
    [InlineData("661234567", "0661234567")]
    [InlineData("021 23 45 67", "021234567")]
    [InlineData("031-92-00-00", "031920000")]
    [InlineData("+213 38 86 12 34", "038861234")]
    public void Valid_numbers_are_normalised_to_national_digits(string input, string expected)
    {
        AlgerianPhone.Normalize(input).Should().Be(expected);
        AlgerianPhone.IsValid(input).Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("066123456")]       // one digit short
    [InlineData("06612345678")]     // one digit too many
    [InlineData("0861234567")]      // 08 is not a mobile prefix
    [InlineData("0123456789")]
    [InlineData("051234567")]       // 05 + 7 digits is neither mobile nor landline
    [InlineData("+33 6 12 34 56 78")]
    [InlineData("0661 23 45 6a")]
    [InlineData("06+61234567")]
    public void Invalid_numbers_are_refused(string? input)
    {
        AlgerianPhone.Normalize(input).Should().BeNull();
        AlgerianPhone.IsValid(input).Should().BeFalse();
    }

    [Theory]
    [InlineData("0661234567", "0661 23 45 67")]
    [InlineData("+213 21 23 45 67", "021 23 45 67")]
    [InlineData("pas un numéro", "pas un numéro")]
    public void Format_groups_the_digits(string input, string expected) =>
        AlgerianPhone.Format(input).Should().Be(expected);

    [Fact]
    public void International_form_drops_the_trunk_zero() =>
        AlgerianPhone.ToInternational("0661 23 45 67").Should().Be("+213661234567");

    [Fact]
    public void Contact_problem_names_the_wrong_phone()
    {
        new PatientContact("1", "00", Telephone1: "0661234567").Problem().Should().BeNull();
        new PatientContact("1", "00", Telephone2: "12").Problem().Should().StartWith("Téléphone 2");
        new PatientContact("", "00").Problem().Should().NotBeNull();
    }
}
