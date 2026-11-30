using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using CHIFA.Agent;
using CHIFA.Contract;
using CHIFA.Gateway.Features.Admin;
using CHIFA.Gateway.Features.Agents;
using CHIFA.Gateway.Features.Auth;
using CHIFA.Gateway.Features.Officine;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CHIFA.Tests.Gateway;

[Collection(GatewayCollection.Name)]
public class GatewayTests(GatewayFixture gateway)
{
    private record Row(string Num, decimal Montant);

    [Fact]
    public async Task Phone_request_is_answered_by_the_pharmacy_agent()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        PageQuery? received = null;
        await using var agent = gateway.CreateAgentConnection(pharmacy.AgentKey);
        agent.On<PageQuery, Page<Row>>(AgentMethods.GetPsychotropes, q =>
        {
            received = q;
            return Task.FromResult(new Page<Row>(1, [new Row("B-001", 1250.50m)]));
        });
        await agent.StartAsync();
        using var phone = await gateway.LoginAsync(pharmacy);

        var response = await phone.GetAsync("/api/officine/psychotropes?from=2026-11-01&to=2026-11-22&skip=0&take=10");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page = await response.Content.ReadFromJsonAsync<Page<Row>>(JsonSerializerOptions.Web);
        page!.Total.Should().Be(1);
        page.Items.Should().ContainSingle().Which.Should().Be(new Row("B-001", 1250.50m));
        received.Should().Be(new PageQuery(new DateTime(2026, 11, 1), new DateTime(2026, 11, 22), 0, 10));
    }

    [Fact]
    public async Task Phone_reads_and_saves_the_watchlist_kept_by_the_agent()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        var stored = new Watchlist();
        await using var agent = gateway.CreateAgentConnection(pharmacy.AgentKey);
        agent.On(AgentMethods.GetWatchlist, () => Task.FromResult(stored));
        agent.On<Watchlist, Watchlist>(AgentMethods.SaveWatchlist, w => Task.FromResult(stored = WatchlistStore.Normalize(w)));
        await agent.StartAsync();
        using var phone = await gateway.LoginAsync(pharmacy);

        // The shape CHIFA.Mobile sends: its own mutable class, camelCase.
        var put = await phone.PutAsJsonAsync("/api/officine/watchlist", new
        {
            psychotropes = true,
            montantMin = 5000m,
            boitesMin = (int?)null,
            patients = new[] { new { numAssure = "123", rang = "00", nom = "BENALI" } },
            medicaments = new[] { new { numEnr = "A1", nom = "DOLIPRANE" }, new { numEnr = "A1", nom = "DOLIPRANE" } }
        });
        var read = await phone.GetFromJsonAsync<Watchlist>("/api/officine/watchlist", JsonSerializerOptions.Web);

        put.StatusCode.Should().Be(HttpStatusCode.OK);
        read.Should().BeEquivalentTo(new Watchlist(true, 5000m, null, [new("123", "00", "BENALI")], [new("A1", "DOLIPRANE")]));
    }

    [Fact]
    public async Task Phone_reads_and_saves_a_patient_contact_kept_by_the_agent()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        var stored = new List<PatientContact>();
        PatientKey? asked = null;
        await using var agent = gateway.CreateAgentConnection(pharmacy.AgentKey);
        agent.On<PatientKey, PatientContact>(AgentMethods.GetContact, k =>
        {
            asked = k;
            return Task.FromResult(stored.SingleOrDefault(c => c.NumAssure == k.NumAssure && c.Rang == k.Rang) ?? new PatientContact(k.NumAssure, k.Rang));
        });
        agent.On(AgentMethods.GetContacts, () => Task.FromResult(stored));
        agent.On<PatientContact, PatientContact>(AgentMethods.SaveContact, c =>
        {
            var clean = ContactStore.Normalize(c);
            stored.Add(clean);
            return Task.FromResult(clean);
        });
        await agent.StartAsync();
        using var phone = await gateway.LoginAsync(pharmacy);

        // The body names another patient: the route wins.
        var put = await phone.PutAsJsonAsync("/api/officine/patients/123/01/contact",
            new PatientContact("999", "00", "BENALI", "06 61 23 45 67", null, "Rappeler le matin", true), JsonSerializerOptions.Web);
        var one = await phone.GetFromJsonAsync<PatientContact>("/api/officine/patients/123/01/contact", JsonSerializerOptions.Web);
        var all = await phone.GetFromJsonAsync<List<PatientContact>>("/api/officine/contacts", JsonSerializerOptions.Web);

        put.StatusCode.Should().Be(HttpStatusCode.OK);
        var expected = new PatientContact("123", "01", "BENALI", "0661234567", null, "Rappeler le matin", true);
        one.Should().Be(expected);
        asked.Should().Be(new PatientKey("123", "01"));
        all.Should().ContainSingle().Which.Should().Be(expected);
    }

    [Fact]
    public async Task Invalid_phone_is_refused_before_reaching_the_agent()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        using var phone = await gateway.LoginAsync(pharmacy);

        var response = await phone.PutAsJsonAsync("/api/officine/patients/123/00/contact",
            new PatientContact("123", "00", Telephone1: "0812"), JsonSerializerOptions.Web);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Téléphone 1 invalide");
    }

    [Fact]
    public async Task Too_long_a_watchlist_is_refused_before_reaching_the_agent()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        using var phone = await gateway.LoginAsync(pharmacy);
        var medicaments = Enumerable.Range(0, Watchlist.MaxItems + 1).Select(i => new WatchedMedicament($"M{i}", null)).ToList();

        var response = await phone.PutAsJsonAsync("/api/officine/watchlist", new Watchlist(Medicaments: medicaments), JsonSerializerOptions.Web);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Phone_only_reaches_its_own_pharmacy()
    {
        var mine = await gateway.CreatePharmacyAsync();
        var other = await gateway.CreatePharmacyAsync();
        await using var myAgent = AgentAnsweringInfo(mine.AgentKey, "Mine");
        await using var otherAgent = AgentAnsweringInfo(other.AgentKey, "Other");
        await myAgent.StartAsync();
        await otherAgent.StartAsync();
        using var phone = await gateway.LoginAsync(mine);

        var info = await phone.GetFromJsonAsync<AgentInfo>("/api/officine/info", JsonSerializerOptions.Web);

        info!.Officine.Should().Be("Mine");
    }

    [Fact]
    public async Task Offline_pharmacy_returns_503()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        using var phone = await gateway.LoginAsync(pharmacy);

        var response = await phone.GetAsync("/api/officine/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var status = await phone.GetFromJsonAsync<OfficineStatus>("/api/officine/status", JsonSerializerOptions.Web);
        status!.Online.Should().BeFalse();
    }

    [Fact]
    public async Task Agent_error_returns_424_with_the_agent_message()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        await using var agent = gateway.CreateAgentConnection(pharmacy.AgentKey);
        agent.On<PeriodQuery, object>(AgentMethods.GetDashboard, _ => throw new HubException("Base CHIFA indisponible"));
        await agent.StartAsync();
        using var phone = await gateway.LoginAsync(pharmacy);

        var response = await phone.GetAsync("/api/officine/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.FailedDependency);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Base CHIFA indisponible");
    }

    [Fact]
    public async Task Stats_routes_pass_the_kind_and_period_and_refuse_unknown_kinds()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        StatsQuery? asked = null;
        await using var agent = gateway.CreateAgentConnection(pharmacy.AgentKey);
        agent.On<StatsQuery, object>(AgentMethods.GetStats, q => { asked = q; return Task.FromResult<object>(new { }); });
        agent.On(AgentMethods.GetRecentDays, () => Task.FromResult<object>(Array.Empty<object>()));
        await agent.StartAsync();
        using var phone = await gateway.LoginAsync(pharmacy);

        (await phone.GetAsync("/api/officine/stats/mois?from=2026-01-01")).EnsureSuccessStatusCode();
        (await phone.GetAsync("/api/officine/stats/recent")).EnsureSuccessStatusCode();
        var unknown = await phone.GetAsync("/api/officine/stats/drop-table");

        asked.Should().Be(new StatsQuery("mois", new DateTime(2026, 1, 1), null));
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/api/officine/factures/61001126")]
    [InlineData("/api/officine/patients/relance")]
    [InlineData("/api/officine/patients/123/00/contact")]
    [InlineData("/api/officine/contacts")]
    public async Task Agent_without_the_method_asks_for_an_update(string url)
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        await using var agent = gateway.CreateAgentConnection(pharmacy.AgentKey);
        await agent.StartAsync();
        using var phone = await gateway.LoginAsync(pharmacy);

        var response = await phone.GetAsync(url);

        response.StatusCode.Should().Be(HttpStatusCode.FailedDependency);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Mise à jour de SmartCHIFA");
    }

    [Fact]
    public async Task Slow_agent_returns_503()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        await using var agent = gateway.CreateAgentConnection(pharmacy.AgentKey);
        agent.On<PeriodQuery, object>(AgentMethods.GetDashboard, async _ =>
        {
            await Task.Delay(TimeSpan.FromSeconds(GatewayFixture.AgentTimeoutSeconds + 3));
            return new object();
        });
        await agent.StartAsync();
        using var phone = await gateway.LoginAsync(pharmacy);

        var response = await phone.GetAsync("/api/officine/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("ne répond pas");
    }

    [Fact]
    public async Task Agent_with_unknown_key_is_rejected()
    {
        await using var agent = gateway.CreateAgentConnection("not-a-valid-key");

        var start = () => agent.StartAsync();

        (await start.Should().ThrowAsync<HttpRequestException>()).Which.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Real_agent_reconnects_by_itself_after_the_connection_drops()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        var registry = gateway.Services.GetRequiredService<AgentRegistry>();
        using var worker = CreateWorker(pharmacy.AgentKey);
        await worker.StartAsync(CancellationToken.None);

        try
        {
            await gateway.WaitUntilAsync(() => Task.FromResult(registry.IsOnline(pharmacy.Id)));
            var firstConnection = registry.GetConnectionId(pharmacy.Id);

            registry.Disconnect(pharmacy.Id);

            await gateway.WaitUntilAsync(() => Task.FromResult(
                registry.IsOnline(pharmacy.Id) && registry.GetConnectionId(pharmacy.Id) != firstConnection));
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Replacing_the_agent_key_disconnects_the_old_agent_for_good()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        var registry = gateway.Services.GetRequiredService<AgentRegistry>();
        using var worker = CreateWorker(pharmacy.AgentKey);
        await worker.StartAsync(CancellationToken.None);

        try
        {
            await gateway.WaitUntilAsync(() => Task.FromResult(registry.IsOnline(pharmacy.Id)));
            using var admin = gateway.CreateAdminClient();

            (await admin.PostAsync($"/admin/pharmacies/{pharmacy.Id}/agent-key", null)).EnsureSuccessStatusCode();
            await Task.Delay(TimeSpan.FromSeconds(4));

            registry.IsOnline(pharmacy.Id).Should().BeFalse();
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Admin_endpoints_require_the_admin_key()
    {
        using var client = gateway.CreateClient();

        var response = await client.PostAsJsonAsync("/admin/pharmacies", new CreatePharmacyRequest("Intrus"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Wrong_password_is_refused()
    {
        var pharmacy = await gateway.CreatePharmacyAsync();
        using var client = gateway.CreateClient();

        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(pharmacy.UserName, "wrong-password"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Phone_api_requires_a_token()
    {
        using var client = gateway.CreateClient();

        var response = await client.GetAsync("/api/officine/status");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/bordereaux")]
    [InlineData("/console/pharmacies")]
    public async Task Phone_app_is_served_on_its_routes(string path)
    {
        using var client = gateway.CreateClient();

        var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Contain("_framework/blazor.webassembly.js");
    }

    [Theory]
    [InlineData("/api/unknown")]
    [InlineData("/admin/unknown")]
    public async Task Unknown_api_paths_are_404_not_the_phone_app(string path)
    {
        using var client = gateway.CreateClient();

        var response = await client.GetAsync(path);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/factures")]
    [InlineData("/index.html")]
    [InlineData("/service-worker.js")]
    public async Task Phone_app_shell_is_always_revalidated_even_behind_cloudflare(string path)
    {
        using var client = gateway.CreateClient();

        var response = await client.GetAsync(path);

        response.EnsureSuccessStatusCode();
        response.Headers.CacheControl!.Private.Should().BeTrue();
        response.Headers.CacheControl.NoCache.Should().BeTrue();
    }

    [Theory]
    [InlineData("/", true)]
    [InlineData("/factures", true)]
    [InlineData("/factures/123", true)]
    [InlineData("/login", false)]
    public async Task Only_the_login_page_may_be_indexed(string path, bool noindex)
    {
        using var client = gateway.CreateClient();

        var response = await client.GetAsync(path);

        response.Headers.TryGetValues("X-Robots-Tag", out var robots).Should().Be(noindex);
        if (noindex)
            robots.Should().Equal("noindex");
    }

    [Fact]
    public async Task Robots_txt_keeps_crawlers_out_of_the_api()
    {
        using var client = gateway.CreateClient();

        var robots = await client.GetStringAsync("/robots.txt");

        robots.Should().Contain("Disallow: /api/").And.Contain("Disallow: /admin").And.Contain("Disallow: /hubs/");
    }

    private HubConnection AgentAnsweringInfo(string agentKey, string officine)
    {
        var agent = gateway.CreateAgentConnection(agentKey);
        agent.On(AgentMethods.GetInfo, () => Task.FromResult(new AgentInfo(officine, "test", DateTime.Now)));
        return agent;
    }

    private AgentWorker CreateWorker(string agentKey) =>
        new(new FixedOptionsMonitor<AgentOptions>(new AgentOptions { GatewayUrl = gateway.BaseAddress.ToString(), AgentKey = agentKey }),
            new AgentHandlers(NullLogger<AgentHandlers>.Instance),
            NullLogger<AgentWorker>.Instance);
}
