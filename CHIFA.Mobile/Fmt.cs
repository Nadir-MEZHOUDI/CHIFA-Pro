using System.Globalization;

namespace CHIFA.Mobile;

/// <summary>French number and date formats without loading ICU data (the app runs with invariant globalization).</summary>
public static class Fmt
{
    private static readonly NumberFormatInfo French = new()
    {
        NumberGroupSeparator = " ",
        NumberDecimalSeparator = ",",
        PercentGroupSeparator = " ",
        PercentDecimalSeparator = ","
    };

    public static string Money(decimal? value) => value is { } v ? $"{v.ToString("N2", French)} DA" : "—";

    public static string Number(decimal? value) => value is { } v ? v.ToString("N0", French) : "—";

    public static string Percent(decimal value) => $"{value.ToString("N1", French)} %";

    /// <summary>Short amount for chart labels: 950, 12 k, 1,4 M.</summary>
    public static string Compact(decimal value) => Math.Abs(value) switch
    {
        >= 1_000_000 => $"{(value / 1_000_000m).ToString("0.#", French)} M",
        >= 10_000 => $"{(value / 1_000m).ToString("0", French)} k",
        >= 1_000 => $"{(value / 1_000m).ToString("0.#", French)} k",
        _ => value.ToString("0", French)
    };

    private static readonly string[] Days = ["Dim", "Lun", "Mar", "Mer", "Jeu", "Ven", "Sam"];
    private static readonly string[] LongDays = ["Dimanche", "Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi"];

    public static string Day(DateTime value) => Days[(int)value.DayOfWeek];

    public static string LongDay(DateTime value) => LongDays[(int)value.DayOfWeek];

    public static string Date(DateTime? value) => value?.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) ?? "—";

    public static string Stamp(DateTime? value) => value?.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) ?? "—";

    /// <summary>The tag class of a status colour (app.css: .tag.ok, .warn, .accent, .bad).</summary>
    public static string Css(CHIFA.Contract.Ton ton) => ton switch
    {
        CHIFA.Contract.Ton.Succes => "ok",
        CHIFA.Contract.Ton.Attente => "warn",
        CHIFA.Contract.Ton.Info => "accent",
        CHIFA.Contract.Ton.Danger => "bad",
        _ => ""
    };

    /// <summary>"45 min", "3 h 05".</summary>
    public static string Minutes(int minutes) =>
        minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60:00}";

    public static string Ago(DateTime? utc)
    {
        if (utc is not { } value)
            return "jamais";

        var elapsed = System.DateTime.UtcNow - value.ToUniversalTime();
        return elapsed.TotalMinutes switch
        {
            < 1 => "à l'instant",
            < 60 => $"il y a {(int)elapsed.TotalMinutes} min",
            < 1440 => $"il y a {(int)elapsed.TotalHours} h",
            _ => $"le {Date(value.ToLocalTime())}"
        };
    }
}
