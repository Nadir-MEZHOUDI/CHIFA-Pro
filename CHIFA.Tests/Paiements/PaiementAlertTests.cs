using CHIFA.Agent;
using CHIFA.Contract;
using CHIFA.Services.Dtos;

namespace CHIFA.Tests.Paiements;

public class PaiementAlertTests
{
    private static SuiviBordereau S(string num, int rejetees = 0, int partielles = 0, decimal rejete = 0m, decimal vire = 0m,
        bool detail = true, bool suivi = true) =>
        new(num, "CNAS", suivi, vire > 0 ? EtapeBordereau.Paye : EtapeBordereau.EnPaiement, null, null, null, null, null,
            100, 1_000m, vire, rejetees, partielles, rejete, 0m, detail, null);

    [Fact]
    public void First_poll_only_records_the_rejections_already_known()
    {
        var state = new AlertState { Initialized = true };

        AlertTracker.ComputeRejets(state, [S("1", rejetees: 2, rejete: 500m)]).Should().BeEmpty();

        state.RejetsSignales.Should().BeEquivalentTo("1");
    }

    [Fact]
    public void New_rejections_are_reported_once_with_a_link_to_the_page()
    {
        var state = new AlertState { RejetsInitialized = true };

        var alert = AlertTracker.ComputeRejets(state, [S("024426", rejetees: 1, partielles: 2, rejete: 2_833.83m)]).Single();
        var again = AlertTracker.ComputeRejets(state, [S("024426", rejetees: 1, partielles: 2, rejete: 2_833.83m)]);

        alert.Key.Should().Be("rejets:024426");
        alert.Url.Should().Be("rejets/024426");
        alert.Body.Should().Contain("1 facture rejetée").And.Contain("2 payées en partie");
        again.Should().BeEmpty();
    }

    [Fact]
    public void Without_journal_or_for_casnos_nothing_is_reported()
    {
        var state = new AlertState { RejetsInitialized = true };

        AlertTracker.ComputeRejets(state, [S("1", rejetees: 1, detail: false), S("2", rejetees: 1, suivi: false), S("3")])
            .Should().BeEmpty();
        AlertTracker.ComputeRejets(state, null).Should().BeEmpty();
    }

    [Fact]
    public void Many_at_once_are_one_summary()
    {
        var state = new AlertState { RejetsInitialized = true };
        var many = Enumerable.Range(1, AlertTracker.MaxDetailedPayments + 1).Select(i => S($"{i}", rejetees: 1, rejete: 100m)).ToList();

        var alert = AlertTracker.ComputeRejets(state, many).Single();

        alert.Url.Should().Be("rejets");
        alert.Title.Should().StartWith($"{many.Count} bordereaux");
    }

    [Fact]
    public void Cnas_transfer_counts_as_paid_before_chifa_records_it()
    {
        var rejets = new List<RejetDto>
        {
            new() { NumBord = "023926", MontantPartCaisse = 835_000m },
            new() { NumBord = "025126", MontantPartCaisse = 1_000m, EstOuvert = true }
        };

        AlertTracker.WithCnasVirements(rejets, [S("023926", vire: 818_391.54m), S("025126", vire: 10m)]);

        rejets[0].EstPaye.Should().BeTrue();
        rejets[0].MontantVirement.Should().Be(818_391.54m);
        rejets[1].MontantVirement.Should().Be(0m);
    }
}
