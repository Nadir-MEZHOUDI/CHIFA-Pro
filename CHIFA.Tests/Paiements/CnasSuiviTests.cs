using CHIFA.Agent.Paiements;

namespace CHIFA.Tests.Paiements;

public class CnasSuiviTests
{
    [Theory]
    [InlineData(2026, 11, 28, 7_917_133)]   // 28112026 % 3 == 1: yyyyddMM - code8
    [InlineData(2026, 11, 27, 14_766_348)]  // % 3 == 0: |code8 - ddMMyyyy|
    [InlineData(2026, 11, 29, 1_143_049)]   // % 3 == 2: code8 - MMyyyydd
    public void Daily_key_follows_chifa_calculCle(int y, int m, int d, long expected)
        => CnasSuivi.Cle("1234567890", new DateOnly(y, m, d)).Should().Be(expected);

    [Fact]
    public void Key_day_is_algeria_day_not_utc()
    {
        CnasSuivi.AlgeriaToday(new DateTime(2026, 11, 28, 23, 30, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2026, 11, 29));
        CnasSuivi.AlgeriaToday(new DateTime(2026, 11, 28, 22, 59, 0, DateTimeKind.Utc)).Should().Be(new DateOnly(2026, 11, 28));
    }

    [Fact]
    public void Paid_bordereau_state_is_parsed()
    {
        var etat = CnasSuivi.ParseEtat("01/10/2026;01/10/2026;09/11/2026;19/11/2026;818391.54");

        etat.Should().Be(new CnasEtatBord(new DateTime(2026, 10, 1), new DateTime(2026, 10, 1),
            new DateTime(2026, 11, 9), new DateTime(2026, 11, 19), 818_391.54m));
    }

    [Fact]
    public void Unpaid_bordereau_state_has_null_fields()
    {
        var etat = CnasSuivi.ParseEtat("25/11/2026;null;null;null;0");

        etat.Should().Be(new CnasEtatBord(new DateTime(2026, 11, 25), null, null, null, 0m));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<html>404</html>")]
    [InlineData("a;b")]
    public void Empty_or_malformed_state_is_null(string? text) => CnasSuivi.ParseEtat(text).Should().BeNull();

    [Fact]
    public void Journal_with_lines_is_parsed_from_string_amounts()
    {
        const string json = """
            {"centre_ps":"11405","date_chargement":"01/10/2026","date_paiement":"09/11/2026","date_reception":"01/10/2026",
             "etat":"P","num_bord":"023926","officine":"X",
             "detail_journal":[
               {"date_fact":"14/10/2026","mont_as":"701.59","mont_maj":"77.6","mont_mut":"0","mont_ps":"701.59","num_assure":"000000000001","nom":"A","prenom":"B","num_fact":"60175126"},
               {"date_fact":"12/10/2026","mont_as":"400","mont_maj":"81.24","mont_mut":"6.19","mont_ps":"406.19","num_fact":" 060141126 "}
             ]}
            """;

        var journal = CnasSuivi.ParseJournal(json)!;

        journal.EstPaye.Should().BeTrue();
        journal.DatePaiement.Should().Be(new DateTime(2026, 11, 9));
        journal.Lignes.Should().HaveCount(2);
        journal.Lignes[0].Should().Be(new CnasLigne("60175126", "000000000001", new DateTime(2026, 10, 14), 701.59m, 77.6m, 701.59m, 0m));
        journal.Lignes[1].NumFact.Should().Be("060141126");
        journal.Lignes[1].MontMut.Should().Be(6.19m);
    }

    [Fact]
    public void Journal_not_issued_yet_has_no_lines()
    {
        var journal = CnasSuivi.ParseJournal("""{"centre_ps":"11405","date_chargement":"25/11/2026","etat":"L","num_bord":"025026","officine":"X","detail_journal":[]}""")!;

        journal.EstPaye.Should().BeFalse();
        journal.Lignes.Should().BeEmpty();
        journal.DateChargement.Should().Be(new DateTime(2026, 11, 25));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("<html><body>Not Found</body></html>")]
    public void Non_json_journal_is_null(string? text) => CnasSuivi.ParseJournal(text).Should().BeNull();

    [Theory]
    [InlineData("77.6", 77.6)]
    [InlineData("1 234,50", 1234.5)]
    [InlineData("0", 0)]
    public void Amounts_accept_dot_comma_and_spaces(string text, decimal expected)
        => CnasSuivi.ParseAmount(text).Should().Be(expected);
}
