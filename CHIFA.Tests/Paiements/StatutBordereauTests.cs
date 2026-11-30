using CHIFA.Agent.Data;
using CHIFA.Agent.Paiements;
using CHIFA.Contract;
using CHIFA.Services.Dtos;

namespace CHIFA.Tests.Paiements;

/// <summary>The one status of a bordereau (stage + result) shown by the phone and the desktop.</summary>
public class StatutBordereauTests
{
    private static readonly DateTime Depot = new(2026, 9, 30);

    private static SuiviBordereau S(EtapeBordereau etape, int rejetees = 0, int partielles = 0, decimal rejete = 0m, decimal vire = 0m,
        bool detail = false, bool suivi = true, DateTime? depot = null, DateTime? paiement = null) =>
        new("1", "CNAS", suivi, etape, null, depot, null, paiement, null, 3, 300m, vire, rejetees, partielles, rejete, 0m, detail, null,
            MontantsDus.Zero, null, null);

    [Theory]
    [InlineData(EtapeBordereau.Ouvert)]
    [InlineData(EtapeBordereau.Depose)]
    [InlineData(EtapeBordereau.RecuCnas)]
    public void There_is_no_result_before_the_payment_journal(EtapeBordereau etape)
    {
        var s = S(etape, rejete: 10m);

        s.Resultat.Should().BeNull();
        Libelles.Resultat(s).Should().BeNull();
    }

    [Fact]
    public void A_journal_without_rejection_is_sans_rejet()
    {
        var s = S(EtapeBordereau.EnPaiement, detail: true);

        s.Resultat.Should().Be(ResultatPaiement.SansRejet);
        Libelles.TonOf(s.Resultat!.Value).Should().Be(Ton.Succes);
    }

    [Fact]
    public void Rejected_factures_are_counted_in_the_result()
    {
        var s = S(EtapeBordereau.EnPaiement, rejetees: 2, partielles: 1, rejete: 50m, detail: true);

        s.Resultat.Should().Be(ResultatPaiement.AvecRejets);
        Libelles.Resultat(s).Should().Be("2 rejetées · 1 payée en partie");
        Libelles.TonOf(s.Resultat!.Value).Should().Be(Ton.Danger);
    }

    [Fact]
    public void A_short_transfer_without_journal_is_a_payment_gap()
    {
        var s = S(EtapeBordereau.Paye, rejete: 20m, vire: 280m);

        s.Resultat.Should().Be(ResultatPaiement.AvecRejets);
        Libelles.Resultat(s).Should().Be("Écart de paiement");
    }

    [Fact]
    public void A_full_transfer_without_journal_is_sans_rejet()
    {
        S(EtapeBordereau.Paye, vire: 300m).Resultat.Should().Be(ResultatPaiement.SansRejet);
    }

    [Fact]
    public void In_payment_without_a_readable_journal_is_not_detailed()
    {
        S(EtapeBordereau.EnPaiement).Resultat.Should().Be(ResultatPaiement.NonDetaille);
    }

    [Fact]
    public void A_step_passed_without_a_date_is_reached_and_a_later_one_is_not()
    {
        var jalons = Libelles.Chronologie(S(EtapeBordereau.EnPaiement, depot: Depot)).ToDictionary(j => j.Etape);

        jalons[EtapeBordereau.Cloture].Should().BeEquivalentTo(new { Date = (DateTime?)null, Atteint = true });
        jalons[EtapeBordereau.Depose].Should().BeEquivalentTo(new { Date = (DateTime?)Depot, Atteint = true });
        jalons[EtapeBordereau.EnPaiement].Should().BeEquivalentTo(new { Date = (DateTime?)null, Atteint = true });
        jalons[EtapeBordereau.Paye].Atteint.Should().BeFalse();
    }

    [Fact]
    public void An_unpaid_casnos_bordereau_is_untracked_not_unpaid()
    {
        var bord = new BordereauDto { Num = "1", Center = "CASNOS", State = 'C', DateDepotFtp = Depot, Virment = 0m };

        var (s, _) = PaiementService.Summarize(bord, [new FactureDue("1", 100m, 0m, 5m)], null, Array.Empty<LigneJournal>(), new HashSet<string>());

        s.Suivi.Should().BeFalse();
        s.Etape.Should().Be(EtapeBordereau.Depose);
        s.Resultat.Should().BeNull();
        s.EnAttente.Should().BeFalse();
    }

    [Theory]
    [InlineData("CNAS", 'C', false, false, true)]
    [InlineData("CNAS", 'C', false, true, false)]
    [InlineData("CNAS", 'C', true, true, true)]
    [InlineData("CNAS", 'O', true, false, false)]
    [InlineData("CASNOS", 'C', true, false, false)]
    public void The_detail_asks_the_cnas_when_asked_to_or_never_asked_before(string centre, char etat, bool refresh, bool dejaInterroge,
        bool interroge)
    {
        var bord = new BordereauDto { Num = "1", Center = centre, State = etat };

        PaiementService.DoitInterroger(bord, refresh, dejaInterroge).Should().Be(interroge);
    }

    [Fact]
    public void The_amounts_due_add_up_without_the_cancelled_factures()
    {
        var bord = new BordereauDto { Num = "1", Center = "CNAS", State = 'C', DateDepotFtp = Depot };
        FactureDue[] factures = [new("1", 100m, 10m, 5m, 40m), new("2", 200m, 0m, 5m, 60m)];

        var (s, _) = PaiementService.Summarize(bord, factures, null, Array.Empty<LigneJournal>(), new HashSet<string> { "2" });

        s.Montants.Should().Be(new MontantsDus(100m, 10m, 5m, 40m));
        (s.Montants.PartCaisse + s.Montants.Majorations + s.Montants.Fae).Should().Be(s.MontantDu);
    }
}
