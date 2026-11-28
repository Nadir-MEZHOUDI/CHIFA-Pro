using System.Net;
using System.Net.Security;
using System.Security.Authentication;

namespace CHIFA.Agent.Paiements;

/// <summary>The answer of one CNAS call, with what the fetch log needs.</summary>
public record CnasReponse<T>(T? Valeur, int? HttpStatus, string? Erreur, string Endpoint) where T : class
{
    public bool Ok => Valeur is not null;
}

/// <summary>
/// Calls the CNAS "suivi bordereau" service exactly as CHIFA officine does (raw <c>Authorization: code_ps:cle</c>),
/// trying the IP address first, then the domain name. Read-only: nothing is ever sent to the CNAS but GETs.
/// </summary>
public class CnasSuiviClient(HttpClient http, Func<DateTime>? utcNow = null)
{
    public static readonly IReadOnlyList<string> DefaultBases =
    [
        "https://41.111.149.250/IDENTIFICATION_CNAS/webresources/ident_ws",
        "https://elhanaa.cnas.dz/IDENTIFICATION_CNAS/webresources/ident_ws"
    ];

    /// <summary>The only hosts whose invalid certificate is tolerated (the IP has none for its name).</summary>
    public static readonly IReadOnlySet<string> CnasHosts = DefaultBases.Select(b => new Uri(b).Host).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    public IReadOnlyList<string> Bases { get; init; } = DefaultBases;

    private readonly Func<DateTime> _utcNow = utcNow ?? (() => DateTime.UtcNow);

    /// <summary>The base that answered last, tried first: a dead address costs its timeout once, not on every call.</summary>
    private volatile string? _lastGood;

    public static HttpClient CreateHttpClient() => new(CreateHandler()) { Timeout = Timeout };

    public static SocketsHttpHandler CreateHandler() => new()
    {
        SslOptions = new SslClientAuthenticationOptions
        {
            EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
            RemoteCertificateValidationCallback = (sender, _, _, errors) =>
                errors == SslPolicyErrors.None || IsCnasHost(sender)
        },
        PooledConnectionLifetime = TimeSpan.FromMinutes(10)
    };

    private static bool IsCnasHost(object sender) =>
        sender is SslStream { TargetHostName: { } host } && CnasHosts.Contains(host);

    public async Task<CnasReponse<CnasEtatBord>> GetEtatAsync(string codePs, string numBord, CancellationToken ct = default)
    {
        var (text, status, error) = await GetAsync(codePs, $"etatBordPS/{Esc(codePs)}/{Esc(numBord)}", ct);
        if (text is null)
            return new(null, status, error, "etatBordPS");
        var etat = CnasSuivi.ParseEtat(text);
        return new(etat, status, etat is null ? "Réponse illisible" : null, "etatBordPS");
    }

    public async Task<CnasReponse<CnasJournal>> GetJournalAsync(string codePs, string numBord, string centre, CancellationToken ct = default)
    {
        var (text, status, error) = await GetAsync(codePs, $"journal_Paiement/{Esc(codePs)}/{Esc(numBord)}/{Esc(centre)}", ct);
        if (text is null)
            return new(null, status, error, "journal_Paiement");
        try
        {
            var journal = CnasSuivi.ParseJournal(text);
            return new(journal, status, journal is null ? "Réponse illisible" : null, "journal_Paiement");
        }
        catch (System.Text.Json.JsonException)
        {
            return new(null, status, "JSON invalide", "journal_Paiement");
        }
    }

    private static string Esc(string value) => Uri.EscapeDataString(value.Trim());

    /// <summary>
    /// Each base in turn. A refused key is tried again with the day before and after, in case the PC's clock is
    /// a little off around midnight; a server error moves to the next base; a 404 is a real answer and stops there.
    /// </summary>
    private async Task<(string? Text, int? Status, string? Error)> GetAsync(string codePs, string path, CancellationToken ct)
    {
        var today = CnasSuivi.AlgeriaToday(_utcNow());
        (string? Text, int? Status, string? Error) last = (null, null, "Aucun serveur CNAS");
        var lastGood = _lastGood;
        var bases = Bases.OrderBy(b => b == lastGood ? 0 : 1).ToList();

        foreach (var baseUrl in bases)
        {
            foreach (var day in new[] { today, today.AddDays(-1), today.AddDays(1) })
            {
                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl.TrimEnd('/')}/{path}");
                    request.Headers.TryAddWithoutValidation("Accept", "*/*");
                    request.Headers.TryAddWithoutValidation("Authorization", $"{codePs.Trim()}:{CnasSuivi.Cle(codePs, day)}");
                    using var response = await http.SendAsync(request, ct);
                    var status = (int)response.StatusCode;
                    if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    {
                        last = (null, status, "Accès refusé par la CNAS");
                        continue;
                    }

                    if (status >= 500)
                    {
                        last = (null, status, $"HTTP {status}");
                        break;
                    }

                    if (!response.IsSuccessStatusCode)
                        return (null, status, $"HTTP {status}");

                    var text = await response.Content.ReadAsStringAsync(ct);
                    _lastGood = baseUrl;
                    return (text, status, null);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
                {
                    last = (null, null, ex is TaskCanceledException ? "Délai dépassé" : "CNAS injoignable");
                    break;
                }
            }
        }

        return last;
    }
}
