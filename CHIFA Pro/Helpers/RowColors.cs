using CHIFA.Contract;

namespace CHIFA.Pro.Helpers;

/// <summary>Grid colours of the facture and treatment screens, and of the bordereau statuses.</summary>
public static class RowColors
{
    // Soft tints: the black text stays readable on them and the selected row still stands out.
    public static readonly Color Green = Color.FromArgb(200, 237, 200);
    public static readonly Color Orange = Color.FromArgb(255, 222, 173);
    public static readonly Color Red = Color.FromArgb(255, 205, 205);

    /// <summary>The one tint of the columns read first (patient, amount), the same on every screen.</summary>
    public static readonly Color KeyColumn = Color.FromArgb(232, 240, 252);

    /// <summary>The meaning of the row colours, for a ribbon or label with HTML text on.</summary>
    public static string LegendHtml(bool withOverdue = false) =>
        $"{Swatch(Green)} Traitement spécifique    {Swatch(Orange)} Longue durée (≥ 60 j)" +
        (withOverdue ? $"    {Swatch(Red)} Renouvellement en retard" : "");

    private static string Swatch(Color c) => $"<backcolor={c.R},{c.G},{c.B}>      </backcolor>";

    /// <summary>
    /// Red when the next delivery date is past, then green for a traitement spécifique, then orange for a long treatment;
    /// <c>null</c> keeps the grid's own colour.
    /// </summary>
    public static Color? For(bool? ts, bool? longDuree, bool overdue = false) => (overdue, ts == true, longDuree == true) switch
    {
        (true, _, _) => Red,
        (_, true, _) => Green,
        (_, _, true) => Orange,
        _ => null
    };

    /// <summary>The cell colours of a status <see cref="Ton"/> (CHIFA.Contract.Libelles), the same families as the phone's tags.</summary>
    public static void Apply(DevExpress.Utils.AppearanceObject appearance, Ton ton)
    {
        (Color? back, Color? fore) = ton switch
        {
            Ton.Succes => ((Color?)null, (Color?)Color.SeaGreen),
            Ton.Info => (null, Color.SteelBlue),
            Ton.Attente => (Color.FromArgb(255, 243, 224), Color.FromArgb(194, 65, 12)),
            Ton.Danger => (Color.FromArgb(255, 235, 235), Color.Crimson),
            _ => (null, null)
        };
        if (back is { } b) appearance.BackColor = b;
        if (fore is { } f) appearance.ForeColor = f;
    }
}
