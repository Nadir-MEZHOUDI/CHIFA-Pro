using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CHIFA.Contract;
using Microsoft.AspNetCore.Components;

namespace CHIFA.Mobile;

/// <summary>Error to show as-is to the user (already in French).</summary>
public sealed class ApiException(string title, string? detail = null, int? status = null) : Exception(title)
{
    public string Title { get; } = title;
    public string? Detail { get; } = detail;

    /// <summary>The gateway's HTTP status, when it answered; 424 = the pharmacy's SmartCHIFA is too old for this call.</summary>
    public int? Status { get; } = status;
}

/// <summary>
/// Calls the gateway on the same origin. A linked phone renews its access token by itself; when that is
/// refused (logged out, removed in SmartCHIFA) it returns to the login page.
/// </summary>
public sealed class Api(HttpClient http, Session session, NavigationManager nav)
{
    private const int PageSize = 30;

    private Task<bool>? _renewal;

    /// <summary>Links this phone with the code shown in SmartCHIFA.</summary>
    public async Task PairAsync(string code, string deviceName)
    {
        using var response = await PostAnonymousAsync("api/auth/pair", new { code, deviceName });
        if (response.StatusCode == HttpStatusCode.OK)
        {
            await session.SignInAsync((await response.Content.ReadFromJsonAsync<LoginResponse>(JsonSerializerOptions.Web))!);
            return;
        }

        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw TooManyAttempts();

        var problem = await ReadProblemAsync(response);
        throw new ApiException(problem?.Title ?? "Liaison impossible.", problem?.Detail ?? $"Erreur {(int)response.StatusCode}.");
    }

    /// <summary>Unlinks this phone on the server too, so its saved token cannot be reused.</summary>
    public async Task LogoutAsync()
    {
        try
        {
            if (session.HasValidToken || await RenewAsync())
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "api/auth/logout");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Current!.AccessToken);
                using var _ = await ReachAsync(request);
            }
        }
        catch (ApiException)
        {
            // Offline: the phone still forgets its token.
        }

        await session.SignOutAsync();
    }

    public async Task<LoginResponse> LoginAsync(string userName, string password)
    {
        using var response = await PostAnonymousAsync("api/auth/login", new { userName, password });
        return response.StatusCode switch
        {
            HttpStatusCode.OK => (await response.Content.ReadFromJsonAsync<LoginResponse>(JsonSerializerOptions.Web))!,
            HttpStatusCode.Unauthorized => throw new ApiException("Nom d'utilisateur ou mot de passe incorrect."),
            HttpStatusCode.TooManyRequests => throw TooManyAttempts(),
            _ => throw new ApiException("Connexion impossible.", $"Erreur {(int)response.StatusCode}.")
        };
    }

    public Task<OfficineStatus> StatusAsync() => GetAsync<OfficineStatus>("api/officine/status");

    public Task<AgentInfo> InfoAsync() => GetAsync<AgentInfo>("api/officine/info");

    public Task<Dashboard> DashboardAsync(Period period) =>
        GetAsync<Dashboard>($"api/officine/dashboard?{period.Query}");

    public Task<List<Facture>> RecentFacturesAsync(string? search = null, int take = 50) =>
        GetAsync<List<Facture>>($"api/officine/factures/recent?take={take}&q={Uri.EscapeDataString(search ?? "")}");

    public Task<Page<Rejet>> RejetsAsync(Period period, int skip) => PageAsync<Rejet>("rejets", period, skip);

    public Task<Page<Bordereau>> BordereauxAsync(Period period, int skip) => PageAsync<Bordereau>("bordereaux", period, skip);

    /// <summary>Bordereaux with their CNAS payment stage, and the Solde. An agent older than this feature fails.</summary>
    public Task<SuiviPage> SuiviAsync(Period period, EtapeBordereau? etape, bool rejets, bool attente, int skip) =>
        GetAsync<SuiviPage>($"api/officine/suivi?{period.Query}&skip={skip}&take={PageSize}&rejets={(rejets ? "true" : "false")}"
            + (attente ? "&attente=true" : "") + (etape is { } e ? $"&etape={e}" : ""));

    /// <param name="refresh">Ask the CNAS now; slower.</param>
    public Task<SuiviDetail?> PaiementAsync(string numBord, bool refresh = false) =>
        GetAsync<SuiviDetail?>($"api/officine/bordereaux/{Uri.EscapeDataString(numBord)}/paiement?refresh={(refresh ? "true" : "false")}");

    /// <returns>The bordereau again, with its totals without (or with) this facture.</returns>
    public async Task<SuiviDetail> AnnulerFactureAsync(string numBord, string numFact, bool annulee, string? motif)
    {
        using var response = await SendAsync(HttpMethod.Post, $"api/officine/bordereaux/{Uri.EscapeDataString(numBord)}/annulations",
            new AnnulationRequest(numFact, numBord, annulee, motif));
        return (await response.Content.ReadFromJsonAsync<SuiviDetail>(JsonSerializerOptions.Web))!;
    }

    public Task<BordereauDetail?> BordereauAsync(string numBord) =>
        GetAsync<BordereauDetail?>($"api/officine/bordereaux/{Uri.EscapeDataString(numBord)}");

    public Task<Page<Psychotrope>> PsychotropesAsync(Period period, int skip) => PageAsync<Psychotrope>("psychotropes", period, skip);

    public Task<FactureFull?> FactureAsync(string numFact) =>
        GetAsync<FactureFull?>($"api/officine/factures/{Uri.EscapeDataString(numFact)}");

    public Task<Page<PatientRow>> PatientsAsync(string? search, int skip) =>
        GetAsync<Page<PatientRow>>($"api/officine/patients?q={Uri.EscapeDataString(search ?? "")}&skip={skip}&take={PageSize}");

    public Task<List<Reminder>> RemindersAsync() => GetAsync<List<Reminder>>("api/officine/patients/relance");

    public Task<PatientDetail?> PatientAsync(string numAssure, string rang) =>
        GetAsync<PatientDetail?>($"api/officine/patients/{Uri.EscapeDataString(numAssure)}/{Uri.EscapeDataString(rang)}");

    public Task<Page<MedicRow>> MedicamentsAsync(string? search, Period period, int skip) =>
        GetAsync<Page<MedicRow>>($"api/officine/medicaments?{period.Query}&q={Uri.EscapeDataString(search ?? "")}&skip={skip}&take={PageSize}");

    public Task<MedicDetail?> MedicamentAsync(string numEnr, Period period) =>
        GetAsync<MedicDetail?>($"api/officine/medicaments/{Uri.EscapeDataString(numEnr)}?{period.Query}");

    public Task<List<DayStat>> RecentDaysAsync() => GetAsync<List<DayStat>>("api/officine/stats/recent");

    public Task<Stats> StatsAsync(string kind, Period period) => GetAsync<Stats>($"api/officine/stats/{kind}?{period.Query}");

    public async Task<string> PushKeyAsync() => (await GetAsync<PushKey>("api/push/key")).PublicKey;

    public Task SubscribePushAsync(PushSubscriptionInfo subscription) => PostAsync("api/push/subscribe", subscription);

    public Task UnsubscribePushAsync(string endpoint) => PostAsync("api/push/unsubscribe", new { endpoint });

    public Task TestPushAsync(string endpoint) => PostAsync("api/push/test", new { endpoint });

    public Task<Subscription> SubscriptionAsync() => GetAsync<Subscription>("api/subscription");

    public Task<List<PhoneDevice>> DevicesAsync() => GetAsync<List<PhoneDevice>>("api/devices");

    public Task<LicenseRequestState> LicenseRequestAsync() => GetAsync<LicenseRequestState>("api/license-request");

    /// <summary>Asks SmartApp for a license for the pharmacy's computer; sending again replaces the request.</summary>
    public async Task<LicenseRequestState> SendLicenseRequestAsync(LicenseRequestForm form)
    {
        using var response = await SendAsync(HttpMethod.Post, "api/license-request", form);
        return (await response.Content.ReadFromJsonAsync<LicenseRequestState>(JsonSerializerOptions.Web))!;
    }

    /// <summary>A code for another phone or browser; it replaces the one shown in SmartCHIFA.</summary>
    /// <param name="role">What the phone linked with it may see (<see cref="Roles"/>).</param>
    public async Task<LinkCode> NewLinkCodeAsync(string role)
    {
        using var response = await SendAsync(HttpMethod.Post, "api/devices/code", new { role });
        return (await response.Content.ReadFromJsonAsync<LinkCode>(JsonSerializerOptions.Web))!;
    }

    public async Task RemoveDeviceAsync(Guid id)
    {
        using var _ = await SendAsync(HttpMethod.Delete, $"api/devices/{id}", null);
    }

    /// <summary>The other phone gets its new pages on its next request.</summary>
    public async Task SetDeviceRoleAsync(Guid id, string role)
    {
        using var _ = await SendAsync(HttpMethod.Put, $"api/devices/{id}/role", new { role });
    }

    public Task<ReviewState> ReviewStateAsync() => GetAsync<ReviewState>("api/review");

    public Task SendReviewAsync(ReviewRequest review) => PostAsync("api/review", review);

    public Task<Watchlist> WatchlistAsync() => GetAsync<Watchlist>("api/officine/watchlist");

    /// <returns>The rules as the pharmacy computer saved them (cleaned of duplicates and empty values).</returns>
    public async Task<Watchlist> SaveWatchlistAsync(Watchlist watchlist)
    {
        using var response = await SendAsync(HttpMethod.Put, "api/officine/watchlist", watchlist);
        return (await response.Content.ReadFromJsonAsync<Watchlist>(JsonSerializerOptions.Web))!;
    }

    public Task<PatientContact> ContactAsync(string numAssure, string rang) =>
        GetAsync<PatientContact>($"api/officine/patients/{Uri.EscapeDataString(numAssure)}/{Uri.EscapeDataString(rang)}/contact");

    public Task<List<PatientContact>> ContactsAsync() => GetAsync<List<PatientContact>>("api/officine/contacts");

    /// <returns>The contact as the pharmacy computer saved it (normalised phone numbers).</returns>
    public async Task<PatientContact> SaveContactAsync(PatientContact contact)
    {
        using var response = await SendAsync(HttpMethod.Put,
            $"api/officine/patients/{Uri.EscapeDataString(contact.NumAssure)}/{Uri.EscapeDataString(contact.Rang)}/contact", contact);
        return (await response.Content.ReadFromJsonAsync<PatientContact>(JsonSerializerOptions.Web))!;
    }

    private Task<Page<T>> PageAsync<T>(string route, Period period, int skip) =>
        GetAsync<Page<T>>($"api/officine/{route}?{period.Query}&skip={skip}&take={PageSize}");

    private async Task<T> GetAsync<T>(string url)
    {
        using var response = await SendAsync(HttpMethod.Get, url, null);
        return (await response.Content.ReadFromJsonAsync<T>(JsonSerializerOptions.Web))!;
    }

    private async Task PostAsync(string url, object body)
    {
        using var _ = await SendAsync(HttpMethod.Post, url, body);
    }

    /// <summary>A successful response; anything else becomes an <see cref="ApiException"/>.</summary>
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, object? body)
    {
        if (!session.HasValidToken && !await RenewAsync())
            throw await SignedOutAsync();

        var response = await SendOnceAsync(method, url, body);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            if (!await RenewAsync())
                throw await SignedOutAsync();
            response = await SendOnceAsync(method, url, body);
        }

        if (response.IsSuccessStatusCode)
            return response;

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                throw await SignedOutAsync();

            // The gateway answers agent problems (offline, timeout, error) with French ProblemDetails.
            var problem = await ReadProblemAsync(response);
            throw new ApiException(problem?.Title ?? "Liaison impossible.", problem?.Detail ?? $"Erreur {(int)response.StatusCode}. Réessayez.",
                (int)response.StatusCode);
        }
    }

    private async Task<HttpResponseMessage> SendOnceAsync(HttpMethod method, string url, object? body)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.Current!.AccessToken);
        if (body is not null)
            request.Content = JsonContent.Create(body, options: JsonSerializerOptions.Web);
        return await ReachAsync(request);
    }

    /// <summary>The calls made without an access token: linking, signing in, renewing.</summary>
    private async Task<HttpResponseMessage> PostAnonymousAsync(string url, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Content = JsonContent.Create(body, options: JsonSerializerOptions.Web);
        return await ReachAsync(request);
    }

    private Task<HttpResponseMessage> ReachAsync(HttpRequestMessage request) =>
        ApiHttp.SendAsync(http, request, "Vérifiez la connexion internet du téléphone.");

    /// <summary>
    /// New access token from the device token. False when the phone is no longer linked. Pages load several
    /// things at once: they share one renewal.
    /// </summary>
    private async Task<bool> RenewAsync()
    {
        _renewal ??= RenewOnceAsync();
        try
        {
            return await _renewal;
        }
        finally
        {
            _renewal = null;
        }
    }

    private async Task<bool> RenewOnceAsync()
    {
        if (session.DeviceToken is not { } deviceToken)
            return false;

        using var response = await PostAnonymousAsync("api/auth/device", new { deviceToken });
        if (response.StatusCode == HttpStatusCode.Unauthorized)
            return false;
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw TooManyAttempts();
        if (response.StatusCode != HttpStatusCode.OK)
            throw new ApiException("Serveur indisponible.", $"Erreur {(int)response.StatusCode}. Réessayez plus tard.");

        await session.RenewAsync((await response.Content.ReadFromJsonAsync<LoginResponse>(JsonSerializerOptions.Web))!);
        return true;
    }

    private async Task<ApiException> SignedOutAsync()
    {
        var wasLinked = session.DeviceToken is not null;
        await session.SignOutAsync();
        nav.NavigateTo("login");
        return wasLinked
            ? new ApiException("Ce téléphone n'est plus lié.", "Saisissez un nouveau code affiché dans SmartCHIFA.")
            : new ApiException("Session expirée.", "Reconnectez-vous.");
    }

    private static ApiException TooManyAttempts() => new("Trop de tentatives.", "Réessayez dans une minute.");

    private static async Task<Problem?> ReadProblemAsync(HttpResponseMessage response)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<Problem>(JsonSerializerOptions.Web);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException)
        {
            return null;
        }
    }

    private sealed record Problem(string? Title, string? Detail);
}

internal static class ApiHttp
{
    /// <summary>Sends the request; a network failure or the HttpClient timeout becomes an <see cref="ApiException"/>.</summary>
    public static async Task<HttpResponseMessage> SendAsync(HttpClient http, HttpRequestMessage request, string unreachableDetail)
    {
        try
        {
            return await http.SendAsync(request);
        }
        catch (HttpRequestException)
        {
            throw new ApiException("Serveur injoignable.", unreachableDetail);
        }
        // No call passes a cancellation token, so a cancellation is the HttpClient timeout.
        catch (OperationCanceledException)
        {
            throw new ApiException("Délai dépassé.", "L'ordinateur de la pharmacie ou la connexion est trop lent. Réessayez.");
        }
    }
}

/// <summary>A date range picked on screen, sent as whole days.</summary>
public sealed record Period(string Label, DateTime From, DateTime? To = null)
{
    public string Query => To is { } to
        ? $"from={From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}&to={to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}"
        : $"from={From.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

    public static IReadOnlyList<Period> Choices()
    {
        var today = DateTime.Today;
        return
        [
            new("Aujourd'hui", today),
            new("7 jours", today.AddDays(-6)),
            new("Ce mois", new DateTime(today.Year, today.Month, 1)),
            new("3 mois", today.AddMonths(-3)),
            new("Cette année", new DateTime(today.Year, 1, 1)),
            new("2 ans", today.AddYears(-2))
        ];
    }
}
