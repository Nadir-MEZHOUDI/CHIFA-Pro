namespace CHIFA.Services.Dtos;

[DataContract]
public class BordereauDto
{
    [DataMember(Order = 1)] public string? Center { get; set; } = string.Empty;
    [DataMember(Order = 2)] public DateTime? LastFacture { get; set; }
    [DataMember(Order = 3)] public DateTime? FirstFacture { get; set; }
    [DataMember(Order = 4)] public decimal? Maj { get; set; }
    [DataMember(Order = 5)] public decimal? MontOff { get; set; }
    [DataMember(Order = 6)] public int? Nmbr { get; set; }
    [DataMember(Order = 7)] public string? Num { get; set; }
    [DataMember(Order = 8)] public string? Obs { get; set; }
    [DataMember(Order = 9)] public char? State { get; set; }
    [DataMember(Order = 10)] public decimal? Virment { get; set; } = 0;
    [DataMember(Order = 11)] public DateTime? DateOuverture { get; set; }
    [DataMember(Order = 12)] public DateTime? DateDepotFtp { get; set; }
    [DataMember(Order = 13)] public DateTime? DateCloture { get; set; }
    [DataMember(Order = 14)] public decimal? MontAss { get; set; }

    /// <summary>The numeric centre code (<c>11405</c>), which the CNAS services want instead of the name.</summary>
    [DataMember(Order = 15)] public string? CodeCentre { get; set; }
    public string DepotFtp => DateDepotFtp is { Year: > 2000 } ? DateDepotFtp.Value.ToString("MM-dd-yyyy HH:mm", CultureInfo.InvariantCulture) : string.Empty;
    public decimal? MontantRejete => Virment <= 0 ? 0 : MontGlobal - Virment;
    public decimal? MFAE => Nmbr * 5;
    public int Etat => State == 'C' ? 2 : State == 'O' ? 1 : 0;
    public decimal? MontGlobal => MontOff + Maj + MFAE;
    public decimal? TauxRejet => MontGlobal > 0 ? (MontantRejete )/ MontGlobal : 0;
    public string StatutRejet => !PaiementSuivi && !(Virment > 0) ? PaiementNonSuivi
        : Virment == 0 ? "Non Payé" : MontantRejete == 0 ? "Sans Rejet" : "Rejet Partiel";

    /// <summary>False for CASNOS (and HORS CASNOS): CHIFA never receives their virements, so "not paid" means nothing.</summary>
    public bool PaiementSuivi => EstPaiementSuivi(Center);

    public const string PaiementNonSuivi = "Paiement non suivi";

    public static bool EstPaiementSuivi(string? centre) =>
        centre is null || !centre.Contains("CASNOS", StringComparison.OrdinalIgnoreCase);
}

/// <summary>One facture's amounts owed by the caisse: part caisse, majoration, FAE (null when CHIFA left it empty).</summary>
public record FactureMontantsDto(string NumBord, string NumFact, decimal MontOff, decimal MontMaj, decimal? MontFae);

public class BordereauDetailDto
{
    public BordereauDto Bordereau { get; set; } = new();
    public List<FactureDto> Factures { get; set; } = [];
}