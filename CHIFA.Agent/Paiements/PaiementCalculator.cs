using CHIFA.Services.Dtos;

namespace CHIFA.Agent.Paiements;

/// <summary>Where a bordereau is, from CHIFA's own dates up to the CNAS transfer.</summary>
public enum EtapeBordereau
{
    Ouvert,
    Cloture,
    Depose,
    RecuCnas,
    EnPaiement,
    Paye
}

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

/// <param name="MontFae">CHIFA's <c>facture.mont_maj_fae</c>, the 5 DA FAE.</param>
public record FactureDue(string NumFact, decimal MontOff, decimal MontMaj, decimal MontFae)
{
    public decimal MontantDu => MontOff + MontMaj + MontFae;
}

/// <param name="MontantPaye">Null when there is nothing to compare with (journal missing or not issued).</param>
public record FactureStatut(string NumFact, decimal MontantDu, decimal? MontantPaye, StatutFacture Statut)
{
    public decimal? Difference => MontantPaye is { } paye ? MontantDu - paye : null;
}

public record Reconciliation(
    EtapeBordereau Etape,
    IReadOnlyList<FactureStatut> Factures,
    IReadOnlyList<CnasLigne> AutresFactures,
    bool DetailDisponible)
{
    private IEnumerable<FactureStatut> Comptees => Factures.Where(f => f.Statut != StatutFacture.Annulee);

    public decimal MontantDu => Comptees.Sum(f => f.MontantDu);
    public int NbRejetees => Factures.Count(f => f.Statut == StatutFacture.Rejetee);
    public int NbPartielles => Factures.Count(f => f.Statut == StatutFacture.PayeePartiellement);

    /// <summary>
    /// What the CNAS did not pay on the factures still counted; 0 without a journal. A facture paid a little more
    /// does not hide another one's rejection.
    /// </summary>
    public decimal MontantRejete => DetailDisponible
        ? Comptees.Sum(f => Math.Max(0m, f.Difference ?? 0m))
        : 0m;

    public decimal MontantPaye => Comptees.Sum(f => f.MontantPaye ?? 0m);

    public bool AvecRejets => NbRejetees + NbPartielles > 0;
}

/// <summary>Pure rules of docs/PAYMENT_TRACKING_SPEC.md §5. No I/O.</summary>
public static class PaiementCalculator
{
    /// <summary>The CNAS pays the 5 DA FAE for every facture it pays something on.</summary>
    public const decimal Fae = 5m;

    public static decimal Tolerance => RejetDto.ToleranceArrondi;

    /// <summary>Facture numbers compared without spaces or leading zeros: <c>023926</c> = <c>23926</c>.</summary>
    public static string Normalize(string? num)
    {
        var trimmed = (num ?? string.Empty).Trim().TrimStart('0');
        return trimmed.Length == 0 && !string.IsNullOrWhiteSpace(num) ? "0" : trimmed;
    }

    public static decimal MontantPaye(CnasLigne ligne)
    {
        var paye = ligne.MontPs + ligne.MontMaj;
        return paye > 0 ? paye + Fae : paye;
    }

    public static EtapeBordereau Etape(bool ouvert, DateTime? cloture, DateTime? depot, decimal montVir,
        CnasEtatBord? etat, CnasJournal? journal)
    {
        if (ouvert)
            return EtapeBordereau.Ouvert;
        if (etat is { DateVirement: not null } || etat?.MontantVire > 0 || montVir > 0)
            return EtapeBordereau.Paye;
        if (journal?.EstPaye == true || etat?.DatePaiement is not null || journal?.DatePaiement is not null)
            return EtapeBordereau.EnPaiement;
        if (etat?.DateChargement is not null || etat?.DateReception is not null || journal is not null)
            return EtapeBordereau.RecuCnas;
        if (RejetDto.DateReelle(null, depot) is not null)
            return EtapeBordereau.Depose;
        return EtapeBordereau.Cloture;
    }

    /// <param name="journal">Null when it could not be read; a journal still in <c>L</c> has no lines.</param>
    /// <param name="annulees">Normalised numbers of the factures the pharmacist cancelled.</param>
    public static Reconciliation Reconcile(EtapeBordereau etape, IEnumerable<FactureDue> factures, CnasJournal? journal,
        IReadOnlySet<string> annulees)
    {
        var detail = etape >= EtapeBordereau.EnPaiement && journal?.EstPaye == true;
        var lignes = detail
            ? journal!.Lignes.GroupBy(l => Normalize(l.NumFact)).ToDictionary(g => g.Key, g => g.ToList())
            : [];

        var statuts = new List<FactureStatut>();
        var vues = new HashSet<string>();
        foreach (var f in factures)
        {
            var key = Normalize(f.NumFact);
            vues.Add(key);
            var paye = lignes.TryGetValue(key, out var l) ? l.Sum(MontantPaye) : (decimal?)null;

            var statut = (annulee: annulees.Contains(key), etape, detail, paye) switch
            {
                { annulee: true } => StatutFacture.Annulee,
                { etape: EtapeBordereau.Ouvert } => StatutFacture.EnCours,
                { etape: < EtapeBordereau.EnPaiement } => StatutFacture.EnAttente,
                { detail: false } => StatutFacture.NonDisponible,
                { paye: null } => StatutFacture.Rejetee,
                _ when f.MontantDu - paye >= Tolerance => StatutFacture.PayeePartiellement,
                _ => StatutFacture.Payee
            };

            statuts.Add(new FactureStatut(f.NumFact, f.MontantDu, detail ? paye ?? 0m : null, statut));
        }

        var autres = lignes.Where(kv => !vues.Contains(kv.Key)).SelectMany(kv => kv.Value).ToList();
        return new Reconciliation(etape, statuts, autres, detail);
    }
}
