using CHIFA.Agent.Data;
using CHIFA.Agent.Paiements;
using CHIFA.Contract;
using CHIFA.Services.Dtos;

namespace CHIFA.Tests.Paiements;

public class PaiementServiceTests
{
    private static readonly HashSet<string> Aucune = [];
    private static readonly DateTime Depot = new(2026, 9, 30);

    private static BordereauDto Bord(string centre = "CNAS", decimal virement = 0m, char etat = 'C') =>
        new() { Num = "023926", Center = centre, CodeCentre = "11405", State = etat, DateDepotFtp = Depot, DateCloture = new DateTime(1900, 1, 1), Virment = virement };

    private static FactureDue Due(string num, decimal off) => new(num, off, 0m, 5m);

    private static PaiementBordereau Row(decimal vire, DateTime? virement) => new()
    {
        NumBord = "023926", Source = "CNAS", EtatJournal = "P", JournalCharge = true, MontantVire = vire, DateVirement = virement,
        DateReception = new DateTime(2026, 10, 1), FetchedAt = new DateTime(2026, 11, 28)
    };

    private static LigneJournal Ligne(string num, decimal ps) => new() { NumBord = "023926", NumFact = num, MontPs = ps };

    [Fact]
    public void Paid_bordereau_rejects_what_the_transfer_misses_and_shows_the_unexplained_gap()
    {
        // 2 factures of 100 + 5 FAE; the CNAS pays 100 + 5 on the first, 60 + 5 on the second, but transfers 5 less.
        var (s, _) = PaiementService.Summarize(Bord(), [Due("1", 100m), Due("2", 100m)], Row(165m, new DateTime(2026, 11, 19)),
            [Ligne("1", 100m), Ligne("2", 60m)], Aucune);

        s.Etape.Should().Be(EtapeBordereau.Paye);
        s.MontantDu.Should().Be(210m);
        s.MontantVire.Should().Be(165m);
        s.MontantRejete.Should().Be(45m);
        s.EcartNonDetaille.Should().Be(5m);
        s.NbPartielles.Should().Be(1);
        s.DetailDisponible.Should().BeTrue();
        s.DateReception.Should().Be(new DateTime(2026, 10, 1));
    }

    [Fact]
    public void Journal_before_the_transfer_already_counts_the_rejections()
    {
        var (s, _) = PaiementService.Summarize(Bord(), [Due("1", 100m), Due("2", 50m)], Row(0m, null), [Ligne("1", 100m)], Aucune);

        s.Etape.Should().Be(EtapeBordereau.EnPaiement);
        s.NbRejetees.Should().Be(1);
        s.MontantRejete.Should().Be(55m);
    }

    [Theory]
    [InlineData(104.70, 0)]
    [InlineData(104.00, 1)]
    public void Transfer_short_by_less_than_one_dinar_is_rounding(double vire, double rejete)
    {
        var (s, _) = PaiementService.Summarize(Bord(), [Due("1", 100m)], Row((decimal)vire, new DateTime(2026, 11, 19)), [Ligne("1", 100m)], Aucune);

        s.MontantRejete.Should().Be((decimal)rejete);
        s.AvecRejets.Should().Be(rejete > 0);
    }

    [Fact]
    public void Rounding_on_a_paid_facture_is_not_counted_as_rejected()
    {
        var (s, rec) = PaiementService.Summarize(Bord(), [Due("1", 100m)], Row(0m, null), [Ligne("1", 99.60m)], Aucune);

        rec.Factures.Single().Statut.Should().Be(StatutFacture.Payee);
        s.MontantRejete.Should().Be(0m);
        s.AvecRejets.Should().BeFalse();
    }

    [Fact]
    public void Chifa_virement_alone_still_shows_the_bordereau_level_rejection()
    {
        var (s, _) = PaiementService.Summarize(Bord(virement: 150m), [Due("1", 100m), Due("2", 50m)], null, [], Aucune);

        s.Etape.Should().Be(EtapeBordereau.Paye);
        s.DetailDisponible.Should().BeFalse();
        s.MontantRejete.Should().Be(10m);
    }

    [Fact]
    public void Casnos_is_not_followed_and_ignores_saved_cnas_data()
    {
        var (s, rec) = PaiementService.Summarize(Bord("CASNOS"), [Due("1", 100m)], Row(105m, Depot), [Ligne("1", 100m)], Aucune);

        s.Suivi.Should().BeFalse();
        s.Etape.Should().Be(EtapeBordereau.Depose);
        rec.Factures.Single().Statut.Should().Be(StatutFacture.EnAttente);
    }

    [Fact]
    public void Solde_splits_what_is_awaited_from_what_was_rejected()
    {
        SuiviBordereau S(EtapeBordereau etape, decimal du, decimal rejete, bool suivi = true) =>
            new("1", "CNAS", suivi, etape, null, null, null, null, null, 1, du, 0m, 0, 0, rejete, 0m, true, null, MontantsDus.Zero, null, null);

        var solde = PaiementService.Solde(
        [
            S(EtapeBordereau.Ouvert, 1_000m, 0m),
            S(EtapeBordereau.Depose, 500m, 0m),
            S(EtapeBordereau.EnPaiement, 300m, 20m),
            S(EtapeBordereau.Paye, 800m, 50m),
            S(EtapeBordereau.Depose, 900m, 0m, suivi: false)
        ], null);

        solde.EnAttente.Should().Be(500m + 280m);
        solde.NbEnAttente.Should().Be(2);
        new[] { S(EtapeBordereau.Cloture, 1m, 0m), S(EtapeBordereau.RecuCnas, 1m, 0m), S(EtapeBordereau.EnPaiement, 1m, 0m) }
            .Should().OnlyContain(b => b.EnAttente, "the phone's \"En attente\" filter lists what the Solde counts");
        S(EtapeBordereau.Paye, 1m, 0m).EnAttente.Should().BeFalse();
        S(EtapeBordereau.Depose, 1m, 0m, suivi: false).EnAttente.Should().BeFalse();
        solde.Rejete.Should().Be(70m);
        solde.NbAvecRejets.Should().Be(2);
        solde.Total.Should().Be(850m);
    }
}
