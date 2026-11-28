using CHIFA.Contract;
using CHIFA.Agent.Paiements;

namespace CHIFA.Tests.Paiements;

public class PaiementCalculatorTests
{
    private static readonly HashSet<string> Aucune = [];

    private static FactureDue Due(string num, decimal off, decimal maj = 0m) => new(num, off, maj, 5m);

    private static CnasLigne Ligne(string num, decimal ps, decimal maj = 0m) => new(num, null, null, ps, maj, ps, 0m);

    private static CnasJournal Paye(params CnasLigne[] lignes) => new("P", null, null, new DateTime(2026, 11, 9), lignes);

    [Fact]
    public void Paid_line_counts_the_fae_only_when_something_is_paid()
    {
        PaiementCalculator.MontantPaye(Ligne("1", 700m, 80m)).Should().Be(785m);
        PaiementCalculator.MontantPaye(Ligne("1", 0m)).Should().Be(0m);
    }

    [Theory]
    [InlineData("023926", "23926")]
    [InlineData(" 60175126 ", "60175126")]
    [InlineData("000", "0")]
    [InlineData("", "")]
    public void Numbers_compare_without_leading_zeros(string num, string expected)
        => PaiementCalculator.Normalize(num).Should().Be(expected);

    [Fact]
    public void Full_partial_rejected_and_other_factures()
    {
        var factures = new[] { Due("1", 700m, 80m), Due("2", 500m), Due("3", 300m) };
        var journal = Paye(Ligne("0001", 700m, 80m), Ligne("2", 400m), Ligne("99", 120m));

        var r = PaiementCalculator.Reconcile(EtapeBordereau.Paye, factures, journal, Aucune);

        r.Factures.Select(f => f.Statut).Should().Equal(StatutFacture.Payee, StatutFacture.PayeePartiellement, StatutFacture.Rejetee);
        r.Factures[1].Difference.Should().Be(100m);
        r.Factures[2].MontantPaye.Should().Be(0m);
        r.NbRejetees.Should().Be(1);
        r.NbPartielles.Should().Be(1);
        r.MontantDu.Should().Be(785m + 505m + 305m);
        r.MontantRejete.Should().Be(100m + 305m);
        r.AutresFactures.Should().ContainSingle(l => l.NumFact == "99");
        r.DetailDisponible.Should().BeTrue();
    }

    [Theory]
    [InlineData(0.99, StatutFacture.Payee)]
    [InlineData(1.00, StatutFacture.PayeePartiellement)]
    public void Differences_below_one_dinar_are_rounding(decimal manque, StatutFacture expected)
    {
        var r = PaiementCalculator.Reconcile(EtapeBordereau.Paye, [Due("1", 100m)], Paye(Ligne("1", 100m - manque)), Aucune);

        r.Factures.Single().Statut.Should().Be(expected);
    }

    [Fact]
    public void Overpaid_facture_does_not_hide_another_rejection()
    {
        var r = PaiementCalculator.Reconcile(EtapeBordereau.Paye, [Due("1", 100m), Due("2", 100m)],
            Paye(Ligne("1", 150m), Ligne("2", 60m)), Aucune);

        r.Factures[0].Statut.Should().Be(StatutFacture.Payee);
        r.MontantRejete.Should().Be(40m);
    }

    [Fact]
    public void Duplicate_lines_are_added()
    {
        var r = PaiementCalculator.Reconcile(EtapeBordereau.Paye, [Due("1", 100m)],
            Paye(Ligne("1", 60m), Ligne("01", 40m)), Aucune);

        r.Factures.Single().MontantPaye.Should().Be(110m);
    }

    [Fact]
    public void Cancelled_facture_wins_and_leaves_every_total()
    {
        var r = PaiementCalculator.Reconcile(EtapeBordereau.Paye, [Due("1", 100m), Due("2", 100m)],
            Paye(Ligne("1", 100m)), new HashSet<string> { "2" });

        r.Factures[1].Statut.Should().Be(StatutFacture.Annulee);
        r.MontantDu.Should().Be(105m);
        r.MontantRejete.Should().Be(0m);
        r.AvecRejets.Should().BeFalse();
    }

    [Fact]
    public void Paid_without_journal_is_never_shown_paid()
    {
        var r = PaiementCalculator.Reconcile(EtapeBordereau.Paye, [Due("1", 100m)], journal: null, Aucune);

        r.Factures.Single().Statut.Should().Be(StatutFacture.NonDisponible);
        r.Factures.Single().MontantPaye.Should().BeNull();
        r.DetailDisponible.Should().BeFalse();
        r.MontantRejete.Should().Be(0m);
    }

    [Fact]
    public void Empty_issued_journal_rejects_everything()
    {
        var r = PaiementCalculator.Reconcile(EtapeBordereau.Paye, [Due("1", 100m)], Paye(), Aucune);

        r.Factures.Single().Statut.Should().Be(StatutFacture.Rejetee);
    }

    [Theory]
    [InlineData(EtapeBordereau.Ouvert, StatutFacture.EnCours)]
    [InlineData(EtapeBordereau.Cloture, StatutFacture.EnAttente)]
    [InlineData(EtapeBordereau.RecuCnas, StatutFacture.EnAttente)]
    public void Before_the_journal_factures_wait(EtapeBordereau etape, StatutFacture expected)
    {
        var journal = new CnasJournal("L", new DateTime(2026, 11, 25), null, null, []);

        PaiementCalculator.Reconcile(etape, [Due("1", 100m)], journal, Aucune).Factures.Single().Statut.Should().Be(expected);
    }

    [Fact]
    public void Journal_issued_before_the_transfer_already_shows_the_result()
    {
        var r = PaiementCalculator.Reconcile(EtapeBordereau.EnPaiement, [Due("1", 100m), Due("2", 50m)], Paye(Ligne("1", 100m)), Aucune);

        r.Factures.Select(f => f.Statut).Should().Equal(StatutFacture.Payee, StatutFacture.Rejetee);
    }

    [Fact]
    public void Stages_follow_chifa_then_cnas_dates()
    {
        var depot = new DateTime(2026, 11, 25);
        var recu = new CnasEtatBord(depot, null, null, null, 0m);
        var journalL = new CnasJournal("L", depot, null, null, []);

        PaiementCalculator.Etape(true, null, null, 0m, null, null).Should().Be(EtapeBordereau.Ouvert);
        PaiementCalculator.Etape(false, new DateTime(1900, 1, 1), new DateTime(1900, 1, 1), 0m, null, null).Should().Be(EtapeBordereau.Cloture);
        PaiementCalculator.Etape(false, null, depot, 0m, null, null).Should().Be(EtapeBordereau.Depose);
        PaiementCalculator.Etape(false, null, depot, 0m, recu, journalL).Should().Be(EtapeBordereau.RecuCnas);
        PaiementCalculator.Etape(false, null, depot, 0m, recu, Paye()).Should().Be(EtapeBordereau.EnPaiement);
        PaiementCalculator.Etape(false, null, depot, 0m, recu with { DateVirement = depot.AddDays(50) }, Paye()).Should().Be(EtapeBordereau.Paye);
        PaiementCalculator.Etape(false, null, depot, 1_000m, null, null).Should().Be(EtapeBordereau.Paye);
    }
}
