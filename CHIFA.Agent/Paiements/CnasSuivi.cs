using System.Globalization;
using System.Text.Json;

namespace CHIFA.Agent.Paiements;

/// <summary>
/// The CNAS "suivi bordereau" service CHIFA officine itself uses (IDENTIFICATION_CNAS/ident_ws), allowed by the CNAS.
/// See docs/PAYMENT_TRACKING_SPEC.md §3.2–3.3 for the formats, checked against real answers on 2026-11-28.
/// </summary>
public static class CnasSuivi
{
    private static readonly string[] DateFormats = ["dd/MM/yyyy", "yyyy-MM-dd", "dd/MM/yyyy HH:mm:ss", "d/M/yyyy"];

    /// <summary>
    /// The daily key of <c>Authorization: {codePs}:{key}</c>, CHIFA's <c>Tools.calculCle</c>: computed from the first
    /// 8 digits of the code PS and the day, which must be the CNAS server's day (Algeria).
    /// </summary>
    public static long Cle(string codePs, DateOnly day)
    {
        var code8 = long.Parse(codePs.Trim()[..8], CultureInfo.InvariantCulture);
        var ddMMyyyy = long.Parse($"{day.Day:00}{day.Month:00}{day.Year}", CultureInfo.InvariantCulture);
        var yyyyddMM = long.Parse($"{day.Year}{day.Day:00}{day.Month:00}", CultureInfo.InvariantCulture);
        var MMyyyydd = long.Parse($"{day.Month:00}{day.Year}{day.Day:00}", CultureInfo.InvariantCulture);
        return Math.Abs((ddMMyyyy % 3) switch
        {
            0 => code8 - ddMMyyyy,
            1 => yyyyddMM - code8,
            _ => code8 - MMyyyydd
        });
    }

    /// <summary>Algeria is UTC+1 all year: the CNAS key changes at its midnight, not the PC's.</summary>
    public static DateOnly AlgeriaToday(DateTime utcNow) => DateOnly.FromDateTime(utcNow.AddHours(1));

    /// <summary>
    /// <c>chargement;reception;paiement;virement;montant</c>, empty fields written <c>null</c>.
    /// Returns <c>null</c> for an empty or malformed answer.
    /// </summary>
    public static CnasEtatBord? ParseEtat(string? text)
    {
        var fields = text?.Trim().Split(';');
        if (fields is null || fields.Length < 5)
            return null;

        return new CnasEtatBord(
            ParseDate(fields[0]),
            ParseDate(fields[1]),
            ParseDate(fields[2]),
            ParseDate(fields[3]),
            ParseAmount(fields[4]) ?? 0m);
    }

    /// <summary>The payment journal. Returns <c>null</c> when the answer is empty or not a journal.</summary>
    public static CnasJournal? ParseJournal(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith('{'))
            return null;

        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var lignes = new List<CnasLigne>();
        if (root.TryGetProperty("detail_journal", out var detail) && detail.ValueKind == JsonValueKind.Array)
        {
            foreach (var l in detail.EnumerateArray())
            {
                var numFact = Text(l, "num_fact");
                if (string.IsNullOrWhiteSpace(numFact))
                    continue;
                lignes.Add(new CnasLigne(
                    numFact.Trim(),
                    Text(l, "num_assure")?.Trim(),
                    ParseDate(Text(l, "date_fact")),
                    ParseAmount(Text(l, "mont_ps")) ?? 0m,
                    ParseAmount(Text(l, "mont_maj")) ?? 0m,
                    ParseAmount(Text(l, "mont_as")) ?? 0m,
                    ParseAmount(Text(l, "mont_mut")) ?? 0m));
            }
        }

        return new CnasJournal(
            Text(root, "etat")?.Trim(),
            ParseDate(Text(root, "date_chargement")),
            ParseDate(Text(root, "date_reception")),
            ParseDate(Text(root, "date_paiement")),
            lignes);
    }

    public static DateTime? ParseDate(string? text)
    {
        text = text?.Trim();
        if (string.IsNullOrEmpty(text) || text.Equals("null", StringComparison.OrdinalIgnoreCase))
            return null;
        return DateTime.TryParseExact(text, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }

    public static decimal? ParseAmount(string? text)
    {
        text = text?.Trim().Replace(" ", "").Replace(',', '.');
        if (string.IsNullOrEmpty(text) || text.Equals("null", StringComparison.OrdinalIgnoreCase))
            return null;
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : null;
    }

    /// <summary>The journal writes every value as a string, but a number is accepted too.</summary>
    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        } : null;
}

/// <param name="DateChargement">Loaded by the CNAS (the bordereau arrived).</param>
/// <param name="DateReception">Received by the caisse.</param>
/// <param name="DatePaiement">Payment journal issued.</param>
/// <param name="DateVirement">Bank transfer made.</param>
public record CnasEtatBord(DateTime? DateChargement, DateTime? DateReception, DateTime? DatePaiement, DateTime? DateVirement, decimal MontantVire);

/// <param name="Etat"><c>L</c>: no payment journal yet (no lines); <c>P</c>: journal issued.</param>
public record CnasJournal(string? Etat, DateTime? DateChargement, DateTime? DateReception, DateTime? DatePaiement, IReadOnlyList<CnasLigne> Lignes)
{
    public bool EstPaye => string.Equals(Etat, "P", StringComparison.OrdinalIgnoreCase);
}

/// <summary>One facture paid by the CNAS. <see cref="MontPs"/> = part assurance + part mutuelle.</summary>
public record CnasLigne(string NumFact, string? NumAssure, DateTime? DateFact, decimal MontPs, decimal MontMaj, decimal MontAs, decimal MontMut);
