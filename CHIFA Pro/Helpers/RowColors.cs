using CHIFA.Contract;

namespace CHIFA.Pro.Helpers;

/// <summary>Grid colours of the facture and treatment screens, and of the bordereau statuses.</summary>
public static class RowColors
{
    public static readonly Color Green = Color.LawnGreen;
    public static readonly Color Red = Color.FromArgb(251, 157, 140);
    public static readonly Color Tan = Color.Khaki;

    /// <summary>
    /// Red when the next delivery date is past, then green for a traitement spécifique, then tan for a long treatment;
    /// <c>null</c> keeps the grid's own colour.
    /// </summary>
    public static Color? For(bool? ts, bool? longDuree, bool overdue = false) => (overdue, ts == true, longDuree == true) switch
    {
        (true, _, _) => Red,
        (_, true, _) => Green,
        (_, _, true) => Tan,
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
