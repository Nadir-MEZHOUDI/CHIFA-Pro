using CHIFA.Contract;

namespace CHIFA.Agent.Paiements;

/// <param name="MontFae">CHIFA's <c>facture.mont_maj_fae</c>, the 5 DA FAE.</param>
/// <param name="MontAss">The insured's part: not owed by the caisse, shown beside it.</param>
public record FactureDue(string NumFact, decimal MontOff, decimal MontMaj, decimal MontFae, decimal MontAss = 0m)
{
    public decimal MontantDu => MontOff + MontMaj + MontFae;
}

/// <param name="MontantPaye">Null when there is nothing to compare with (journal missing or not issued).</param>
public record FactureStatut(FactureDue Due, decimal? MontantPaye, StatutFacture Statut)
{
    public string NumFact => Due.NumFact;
    public decimal MontantDu => Due.MontantDu;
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

    /// <summary>What <see cref="MontantDu"/> is made of, over the same factures.</summary>
    public MontantsDus Montants => new(
        Comptees.Sum(f => f.Due.MontOff), Comptees.Sum(f => f.Due.MontMaj), Comptees.Sum(f => f.Due.MontFae), Comptees.Sum(f => f.Due.MontAss));

    public int NbRejetees => Factures.Count(f => f.Statut == StatutFacture.Rejetee);
    public int NbPartielles => Factures.Count(f => f.Statut == StatutFacture.PayeePartiellement);

    /// <summary>
    /// What the CNAS did not pay on the rejected and partly paid factures; 0 without a journal. A facture paid a
    /// little more does not hide another one's rejection, and rounding on a paid one is not a rejection.
    /// </summary>
    public decimal MontantRejete => DetailDisponible
        ? Factures.Where(f => f.Statut is StatutFacture.Rejetee or StatutFacture.PayeePartiellement)
            .Sum(f => Math.Max(0m, f.Difference ?? 0m))
        : 0m;

    public decimal MontantPaye => Comptees.Sum(f => f.MontantPaye ?? 0m);

    public bool AvecRejets => NbRejetees + NbPartielles > 0;
}

/// <summary>Pure rules of docs/PAYMENT_TRACKING_SPEC.md §5. No I/O.</summary>
public static class PaiementCalculator
{
    /// <summary>The CNAS pays the 5 DA FAE for every facture it pays something on.</summary>
    public const decimal Fae = 5m;

    /// <summary>Differences below this amount (DA) are rounding, not rejections.</summary>
    public const decimal Tolerance = 1m;

    /// <summary>CHIFA writes 01/01/1900 instead of leaving a date empty: anything before 2000 is "no date".</summary>
    public static DateTime? DateValide(DateTime? date) => date?.Year >= 2000 ? date : null;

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

    public static EtapeBordereau Etape(bool ouvert, DateTime? depot, decimal montVir,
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
        if (DateValide(depot) is not null)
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

            statuts.Add(new FactureStatut(f, detail ? paye ?? 0m : null, statut));
        }

        var autres = lignes.Where(kv => !vues.Contains(kv.Key)).SelectMany(kv => kv.Value).ToList();
        return new Reconciliation(etape, statuts, autres, detail);
    }
}
