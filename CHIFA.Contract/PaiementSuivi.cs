using System.Text.Json.Serialization;

namespace CHIFA.Contract;

/// <summary>Where a bordereau is, from CHIFA's own dates up to the CNAS transfer. See docs/PAYMENT_TRACKING_SPEC.md §5.4.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EtapeBordereau>))]
public enum EtapeBordereau
{
    Ouvert,
    Cloture,
    Depose,
    RecuCnas,
    EnPaiement,
    Paye
}

[JsonConverter(typeof(JsonStringEnumConverter<StatutFacture>))]
public enum StatutFacture
{
    /// <summary>The bordereau is still open in CHIFA.</summary>
    EnCours,

    /// <summary>Sent, the CNAS has not issued its payment journal yet.</summary>
    EnAttente,

    /// <summary>Paid or in payment, but the journal could not be read: never shown as paid.</summary>
    NonDisponible,

    /// <summary>Missing from the payment journal.</summary>
    Rejetee,

    PayeePartiellement,
    Payee,

    /// <summary>Cancelled by the pharmacist in SmartCHIFA, outside every total.</summary>
    Annulee
}

public static class Libelles
{
    public static string Of(EtapeBordereau etape) => etape switch
    {
        EtapeBordereau.Ouvert => "Ouvert",
        EtapeBordereau.Cloture => "Clôturé",
        EtapeBordereau.Depose => "Déposé",
        EtapeBordereau.RecuCnas => "Reçu CNAS",
        EtapeBordereau.EnPaiement => "En paiement",
        _ => "Payé"
    };

    public static string Of(StatutFacture statut) => statut switch
    {
        StatutFacture.EnCours => "En cours",
        StatutFacture.EnAttente => "En attente",
        StatutFacture.NonDisponible => "Non disponible",
        StatutFacture.Rejetee => "Rejetée",
        StatutFacture.PayeePartiellement => "Payée partiellement",
        StatutFacture.Payee => "Payée",
        _ => "Annulée"
    };
}

/// <param name="Etape">Only this stage; <c>null</c> = all. <see cref="AvecRejets"/> keeps the paid ones with rejections.</param>
/// <param name="EnAttente">Only the ones the Solde counts as awaited (<see cref="SuiviBordereau.EnAttente"/>).</param>
public record SuiviQuery(DateTime? From, DateTime? To, EtapeBordereau? Etape = null, bool AvecRejets = false,
    int Skip = 0, int Take = PageQuery.DefaultTake, bool EnAttente = false)
{
    public int SafeSkip => Math.Max(0, Skip);
    public int SafeTake => Math.Clamp(Take, 1, PageQuery.MaxTake);
}

/// <param name="EnAttente">Owed on the sent bordereaux not paid yet, without what the journal already rejects.</param>
/// <param name="Rejete">Not paid on the bordereaux whose journal is known.</param>
/// <param name="DerniereSync">Last time the CNAS answered; null when it never did.</param>
public record SoldePaiements(decimal EnAttente, int NbEnAttente, decimal Rejete, int NbAvecRejets, DateTime? DerniereSync)
{
    public decimal Total => EnAttente + Rejete;
}

/// <param name="Suivi">False for CASNOS (followed in a later version): no CNAS data, no amounts in the Solde.</param>
/// <param name="DetailDisponible">The payment journal is known, facture by facture.</param>
/// <param name="EcartNonDetaille">Rejected money the journal lines do not explain (a withheld FAE…).</param>
public record SuiviBordereau(
    string NumBord,
    string? Centre,
    bool Suivi,
    EtapeBordereau Etape,
    DateTime? DateCloture,
    DateTime? DateDepot,
    DateTime? DateReception,
    DateTime? DatePaiement,
    DateTime? DateVirement,
    int NbFactures,
    decimal MontantDu,
    decimal MontantVire,
    int NbRejetees,
    int NbPartielles,
    decimal MontantRejete,
    decimal EcartNonDetaille,
    bool DetailDisponible,
    DateTime? FetchedAt)
{
    public int NbRejets => NbRejetees + NbPartielles;
    public bool AvecRejets => MontantRejete > 0 || NbRejets > 0;

    /// <summary>Sent and followed, not paid yet: what the Solde's "en attente" counts.</summary>
    public bool EnAttente => Suivi && Etape is > EtapeBordereau.Ouvert and < EtapeBordereau.Paye;
}

public record SuiviPage(int Total, IReadOnlyList<SuiviBordereau> Items, SoldePaiements Solde);

/// <param name="Refresh">Ask the CNAS now instead of reading the saved answer.</param>
public record PaiementQuery(string NumBord, bool Refresh = false);

/// <param name="MontantPaye">Null when there is nothing to compare with.</param>
public record FacturePaiement(
    string NumFact,
    string? Malade,
    string? NumAssure,
    string? Rang,
    DateTime? DateFact,
    decimal MontantDu,
    decimal? MontantPaye,
    StatutFacture Statut,
    string? Motif = null,
    string? AnnuleePar = null,
    DateTime? AnnuleeLe = null)
{
    public decimal? Difference => MontantPaye is { } paye ? MontantDu - paye : null;
}

/// <summary>Paid by the CNAS on this bordereau, but not one of its factures in CHIFA.</summary>
public record AutreFacture(string NumFact, string? NumAssure, DateTime? DateFact, decimal MontantPaye);

/// <param name="Avertissement">Why the detail may be old or missing, for the user.</param>
public record SuiviDetail(SuiviBordereau Bordereau, IReadOnlyList<FacturePaiement> Factures, IReadOnlyList<AutreFacture> AutresFactures,
    string? Avertissement);

/// <param name="Par">Who did it; the gateway sets it from the phone's name, whatever the phone sends.</param>
public record AnnulationRequest(string NumFact, string NumBord, bool Annulee, string? Motif, string? Par = null)
{
    public const int MaxMotif = 500;
}
