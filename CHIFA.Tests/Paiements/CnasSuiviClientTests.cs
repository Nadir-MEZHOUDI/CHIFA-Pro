using System.Net;
using CHIFA.Agent.Paiements;

namespace CHIFA.Tests.Paiements;

public class CnasSuiviClientTests
{
    private const string CodePs = "1234567890";
    private static readonly DateTime Now = new(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc);

    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            return Task.FromResult(answer(request));
        }
    }

    private static (CnasSuiviClient Client, FakeHandler Handler) Client(Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        var handler = new FakeHandler(answer);
        return (new CnasSuiviClient(new HttpClient(handler), () => Now), handler);
    }

    private static HttpResponseMessage Text(string body, HttpStatusCode status = HttpStatusCode.OK) => new(status) { Content = new StringContent(body) };

    [Fact]
    public async Task Sends_chifa_raw_authorization_header_to_the_ip_first()
    {
        var (client, handler) = Client(_ => Text("01/10/2026;01/10/2026;09/11/2026;19/11/2026;818391.54"));

        var r = await client.GetEtatAsync(CodePs, "023926");

        r.Ok.Should().BeTrue();
        r.Valeur!.MontantVire.Should().Be(818_391.54m);
        var request = handler.Requests.Single();
        request.RequestUri!.ToString().Should().Be("https://41.111.149.250/IDENTIFICATION_CNAS/webresources/ident_ws/etatBordPS/1234567890/023926");
        request.Headers.GetValues("Authorization").Single().Should().Be($"{CodePs}:{CnasSuivi.Cle(CodePs, new DateOnly(2026, 11, 28))}");
    }

    [Fact]
    public async Task Refused_key_is_retried_with_the_previous_day()
    {
        var yesterday = $"{CodePs}:{CnasSuivi.Cle(CodePs, new DateOnly(2026, 11, 27))}";
        var (client, handler) = Client(req => req.Headers.GetValues("Authorization").Single() == yesterday
            ? Text("25/11/2026;null;null;null;0")
            : new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var r = await client.GetEtatAsync(CodePs, "025026");

        r.Ok.Should().BeTrue();
        handler.Requests.Should().HaveCount(2);
    }

    [Fact]
    public async Task Unreachable_ip_falls_back_to_the_domain()
    {
        var (client, handler) = Client(req => req.RequestUri!.Host == "41.111.149.250"
            ? throw new HttpRequestException("down")
            : Text("""{"etat":"L","num_bord":"025026","detail_journal":[]}"""));

        var r = await client.GetJournalAsync(CodePs, "025026", "11405");

        r.Ok.Should().BeTrue();
        r.Valeur!.EstPaye.Should().BeFalse();
        handler.Requests.Last().RequestUri!.ToString().Should().EndWith("elhanaa.cnas.dz/IDENTIFICATION_CNAS/webresources/ident_ws/journal_Paiement/1234567890/025026/11405");
    }

    [Fact]
    public async Task Server_error_on_the_ip_falls_back_to_the_domain_and_the_domain_is_tried_first_next()
    {
        var (client, handler) = Client(req => req.RequestUri!.Host == "41.111.149.250"
            ? Text("Service Unavailable", HttpStatusCode.ServiceUnavailable)
            : Text("01/10/2026;null;null;null;0"));

        (await client.GetEtatAsync(CodePs, "023926")).Ok.Should().BeTrue();
        handler.Requests.Select(r => r.RequestUri!.Host).Should().Equal("41.111.149.250", "elhanaa.cnas.dz");

        handler.Requests.Clear();
        (await client.GetEtatAsync(CodePs, "023927")).Ok.Should().BeTrue();
        handler.Requests.Single().RequestUri!.Host.Should().Be("elhanaa.cnas.dz");
    }

    [Fact]
    public async Task Not_found_is_reported_without_trying_other_keys()
    {
        var (client, handler) = Client(_ => Text("<html>Not Found</html>", HttpStatusCode.NotFound));

        var r = await client.GetJournalAsync(CodePs, "025026", "CNAS");

        r.Ok.Should().BeFalse();
        r.HttpStatus.Should().Be(404);
        r.Erreur.Should().Be("HTTP 404");
        handler.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task Refused_everywhere_is_an_access_error()
    {
        var (client, handler) = Client(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        var r = await client.GetEtatAsync(CodePs, "1");

        r.Ok.Should().BeFalse();
        r.HttpStatus.Should().Be(403);
        r.Erreur.Should().Be("Accès refusé par la CNAS");
        handler.Requests.Should().HaveCount(6);
    }

    [Fact]
    public async Task Broken_json_is_not_a_crash()
    {
        var (client, _) = Client(_ => Text("{\"etat\":"));

        var r = await client.GetJournalAsync(CodePs, "1", "11405");

        r.Ok.Should().BeFalse();
        r.Erreur.Should().Be("JSON invalide");
    }

    [Fact]
    public void Invalid_certificates_are_tolerated_only_for_the_cnas_hosts()
        => CnasSuiviClient.CnasHosts.Should().BeEquivalentTo("41.111.149.250", "elhanaa.cnas.dz");
}
