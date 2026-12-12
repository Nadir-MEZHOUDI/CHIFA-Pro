using System.Collections.Concurrent;
using System.Globalization;
using CHIFA.Agent.Data;
using CHIFA.Contract;
using CHIFA.Services.DataServices;
using CHIFA.Services.Dtos;

namespace CHIFA.Agent.Paiements;

/// <summary>
/// The payment follow-up of docs/PAYMENT_TRACKING_SPEC.md: CHIFA's bordereaux and factures (read only), the CNAS
/// answers saved in smartchifa.db, and the pharmacist's cancelled factures. Used by the agent for the phones and
/// by SmartCHIFA on the main computer.
/// </summary>
public class PaiementService(PaiementStore store, CnasSuiviClient cnas, ILogger logger, Func<DateTime>? clock = null)
{
    /// <summary>The daily fetch does not start before this hour (Algeria).</summary>
    public const int DailyHour = 9;

    /// <summary>At most this many bordereaux per daily run, two CNAS calls each.</summary>
    public const int MaxPerRun = 40;

    public static readonly TimeSpan PauseBetweenCalls = TimeSpan.FromSeconds(2);

    /// <summary>Bordereaux sent this long ago are no longer fetched every day.</summary>
    public const int MonthsFollowed = 12;

    /// <summary>A bordereau asked again within this delay is answered from the saved data.</summary>
    public static readonly TimeSpan MinRefresh = TimeSpan.FromMinutes(1);

    /// <summary>Not fetched again by the daily job before this delay.</summary>
    public static readonly TimeSpan Refetch = TimeSpan.FromHours(20);

    public const string LastSyncKey = "paiement.last_sync";

    /// <summary>Time given to the CNAS when the user asks for a refresh.</summary>
    public static readonly TimeSpan RefreshBudget = TimeSpan.FromSeconds(20);

    private static readonly ConcurrentDictionary<string, DateTime> LastRefresh = new();
    private readonly Func<DateTime> _now = clock ?? (() => DateTime.Now);
    private string? _codePs;

    public PaiementStore Store => store;

    public static PaiementService Create(ILogger logger, LocalDb? db = null) =>
        new(new PaiementStore(db ?? new LocalDb(logger)), new CnasSuiviClient(CnasSuiviClient.CreateHttpClient()), logger);

    public async Task<SuiviPage> GetSuiviAsync(SuiviQuery query, CancellationToken ct = default)
    {
        var (all, solde) = await GetSuiviAllAsync(query.From, query.To, ct);
        var filtered = all
            .Where(s => query.Etape is null || s.Etape == query.Etape)
            .Where(s => !query.AvecRejets || s.AvecRejets)
            .Where(s => !query.EnAttente || s.EnAttente)
            .ToList();
        return new SuiviPage(filtered.Count, filtered.Skip(query.SafeSkip).Take(query.SafeTake).ToList(), solde);
    }

    /// <summary>Every bordereau of the period (default: the last 12 months), latest first, and the Solde.</summary>
    public async Task<(List<SuiviBordereau> Items, SoldePaiements Solde)> GetSuiviAllAsync(DateTime? from, DateTime? to,
        CancellationToken ct = default)
        => await GetSuiviAllAsync(await ReadBordereauxAsync(from, to, ct), ct);

    /// <summary>The follow-up of bordereaux the caller already read from CHIFA (e.g. the rows of its grid).</summary>
    public async Task<(List<SuiviBordereau> Items, SoldePaiements Solde)> GetSuiviAllAsync(IReadOnlyList<BordereauDto> bordereaux,
        CancellationToken ct = default)
    {
        var factures = await ReadMontantsAsync(bordereaux, ct);
        var (etats, lignes, annulees) = await store.GetManyAsync(bordereaux.Select(b => b.Num!).ToList());
        var all = Sort(bordereaux.Select(b => Summarize(b, factures[b.Num!].Select(ToDue), etats.GetValueOrDefault(b.Num!),
            lignes[b.Num!], annulees[b.Num!].ToHashSet()).Suivi));
        return (all, Solde(all, etats.Values.Select(e => (DateTime?)e.FetchedAt).Max()));
    }

    /// <summary>
    /// The same list from CHIFA alone, for a secondary computer: it never opens smartchifa.db, so it knows neither
    /// the CNAS answers nor the cancelled factures. The stages stop at "Déposé" unless CHIFA has the virement.
    /// </summary>
    public static async Task<List<SuiviBordereau>> GetSuiviSansCnasAsync(DateTime? from, DateTime? to, CancellationToken ct = default)
        => await GetSuiviSansCnasAsync(await ReadBordereauxAsync(from, to, ct), ct);

    public static async Task<List<SuiviBordereau>> GetSuiviSansCnasAsync(IReadOnlyList<BordereauDto> bordereaux, CancellationToken ct = default)
    {
        var factures = await ReadMontantsAsync(bordereaux, ct);
        return Sort(bordereaux.Select(b => Summarize(b, factures[b.Num!].Select(ToDue), null, [], new HashSet<string>()).Suivi));
    }

    /// <summary>The bordereaux followed: still open, or whose last facture is in the period (default: the last 12 months).</summary>
    public static bool IsFollowed(BordereauDto b, DateTime from)
        => !string.IsNullOrEmpty(b.Num) && (b.State == 'O' || b.LastFacture >= from.Date);

    private static async Task<List<BordereauDto>> ReadBordereauxAsync(DateTime? from, DateTime? to, CancellationToken ct)
    {
        var period = new Period { From = from ?? DateTime.Today.AddMonths(-MonthsFollowed), To = to };
        return (await ChifaService.Instance.GetAllBordereauxAsync(period: period, cancellationToken: ct))
            .Where(b => !string.IsNullOrEmpty(b.Num))
            .ToList();
    }

    private static async Task<ILookup<string, FactureMontantsDto>> ReadMontantsAsync(IReadOnlyList<BordereauDto> bordereaux,
        CancellationToken ct)
        => (await ChifaService.Instance.GetFacturesMontantsAsync(bordereaux.Select(b => b.Num!).ToList(), ct))
            .ToLookup(f => f.NumBord);

    private static List<SuiviBordereau> Sort(IEnumerable<SuiviBordereau> items) => items
        .OrderBy(s => s.Etape == EtapeBordereau.Ouvert ? 0 : 1)
        .ThenByDescending(s => s.DateDepot ?? s.DerniereFacture ?? DateTime.MaxValue)
        .ThenByDescending(s => s.NumBord, StringComparer.Ordinal)
        .ToList();

    public static SoldePaiements Solde(IReadOnlyCollection<SuiviBordereau> all, DateTime? derniereSync)
    {
        var enAttente = all.Where(s => s.EnAttente).ToList();
        var avecRejets = all.Where(s => s.Suivi && s.MontantRejete > 0).ToList();
        return new SoldePaiements(
            enAttente.Sum(s => Math.Max(0m, s.MontantDu - s.MontantRejete)), enAttente.Count,
            avecRejets.Sum(s => s.MontantRejete), avecRejets.Count,
            derniereSync);
    }

    public async Task<SuiviDetail?> GetDetailAsync(PaiementQuery query, CancellationToken ct = default)
    {
        var detail = await ChifaService.Instance.GetBordereauAsync(query.NumBord, ct);
        if (detail is null)
            return null;

        var b = detail.Bordereau;
        string? avertissement = null;
        var dejaInterroge = !query.Refresh && (await store.GetAsync(query.NumBord)).Etat is not null;
        if (DoitInterroger(b, query.Refresh, dejaInterroge))
        {
            // The phone waits through the gateway, which gives up after 30 s.
            using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
            budget.CancelAfter(RefreshBudget);
            try
            {
                avertissement = await RefreshAsync(b, budget.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                avertissement = "La CNAS ne répond pas : données du dernier échange.";
            }
        }

        var (row, lignes) = await store.GetAsync(query.NumBord);
        var annulations = (await store.GetAnnulationsAsync(query.NumBord))
            .ToDictionary(a => PaiementCalculator.Normalize(a.NumFact));
        // The amounts come from the same query as the list: GetBordereauAsync leaves out the factures without a date.
        var byNum = detail.Factures.GroupBy(f => PaiementCalculator.Normalize(f.NumFact)).ToDictionary(g => g.Key, g => g.First());
        var rang = detail.Factures.Select((f, i) => (Key: PaiementCalculator.Normalize(f.NumFact), i))
            .DistinctBy(x => x.Key).ToDictionary(x => x.Key, x => x.i);
        var montants = (await ChifaService.Instance.GetFacturesMontantsAsync([query.NumBord], ct))
            .OrderBy(f => rang.GetValueOrDefault(PaiementCalculator.Normalize(f.NumFact), int.MaxValue))
            .ThenBy(f => f.NumFact, StringComparer.Ordinal);
        var (suivi, rec) = Summarize(b, montants.Select(ToDue), row, lignes, annulations.Keys.ToHashSet());

        var factures = rec.Factures.Select(s =>
        {
            var key = PaiementCalculator.Normalize(s.NumFact);
            var f = byNum.GetValueOrDefault(key);
            var a = annulations.GetValueOrDefault(key);
            return new FacturePaiement(s.NumFact, f?.Malade, f?.NumAssure, f?.Rang, f?.DateFact, s.MontantDu, s.MontantPaye, s.Statut,
                a?.Motif, a?.Par, a?.Le);
        }).ToList();

        var autres = rec.AutresFactures
            .Select(l => new AutreFacture(l.NumFact, l.NumAssure, l.DateFact, PaiementCalculator.MontantPaye(l)))
            .ToList();

        avertissement ??= Avertissement(suivi, row);
        return new SuiviDetail(suivi, factures, autres, avertissement);
    }

    /// <summary>
    /// The detail reads CHIFA, then the CNAS answers saved in smartchifa.db, and asks the CNAS itself when the user
    /// wants it or when it was never asked about this bordereau (the daily fetch does 40 a day). A CNAS that did not
    /// answer is asked again at most once a minute (<see cref="MinRefresh"/>).
    /// </summary>
    public static bool DoitInterroger(BordereauDto b, bool refresh, bool dejaInterroge) =>
        BordereauDto.EstPaiementSuivi(b.Center) && b.State != 'O' && (refresh || !dejaInterroge);

    private static string? Avertissement(SuiviBordereau suivi, PaiementBordereau? row)
    {
        if (!suivi.Suivi)
            return "Le paiement CASNOS n'est pas encore suivi par SmartCHIFA.";
        if (suivi.Etape == EtapeBordereau.Ouvert)
            return null;
        if (row is null)
            return "La CNAS n'a pas encore été interrogée pour ce bordereau.";
        if (suivi.Etape >= EtapeBordereau.EnPaiement && !suivi.DetailDisponible)
            return $"Détail par facture indisponible (CNAS interrogée le {row.FetchedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}).";
        return null;
    }

    /// <summary>Cancels or restores a facture of the bordereau. <paramref name="par"/> is who did it.</summary>
    public async Task<SuiviDetail> SaveAnnulationAsync(AnnulationRequest request, string par, CancellationToken ct = default)
    {
        if (request.Motif?.Length > AnnulationRequest.MaxMotif)
            throw new RejectedException($"Motif trop long ({AnnulationRequest.MaxMotif} caractères au plus).");
        if (request.Annulee && string.IsNullOrWhiteSpace(request.Motif))
            throw new RejectedException("Indiquez le motif de l'annulation.");

        var factures = await ChifaService.Instance.GetFacturesMontantsAsync([request.NumBord], ct);
        var facture = factures.FirstOrDefault(f => PaiementCalculator.Normalize(f.NumFact) == PaiementCalculator.Normalize(request.NumFact))
            ?? throw new RejectedException("Cette facture n'appartient pas au bordereau.");

        await store.SetAnnulationAsync(facture.NumFact, request.NumBord, request.Annulee, request.Motif, par, _now());
        return (await GetDetailAsync(new PaiementQuery(request.NumBord), ct))!;
    }

    /// <summary>
    /// Once a day after <see cref="DailyHour"/>: asks the CNAS about the sent bordereaux of the last months whose
    /// payment is not final. The service and SmartCHIFA share the claim, so only one of them runs it.
    /// Returns the bordereaux asked.
    /// </summary>
    public async Task<int> SyncDailyAsync(CancellationToken ct)
    {
        var algeria = CnasSuivi.AlgeriaToday(DateTime.UtcNow);
        var today = algeria.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (DateTime.UtcNow.AddHours(1).Hour < DailyHour || await store.GetSettingAsync(LastSyncKey) == today)
            return 0;

        var period = new Period { From = DateTime.Today.AddMonths(-MonthsFollowed) };
        var bordereaux = (await ChifaService.Instance.GetAllBordereauxAsync(b => b.Etat == 'C', period, ct))
            .Where(b => !string.IsNullOrEmpty(b.Num) && BordereauDto.EstPaiementSuivi(b.Center) && !string.IsNullOrWhiteSpace(b.CodeCentre))
            .ToList();

        // Claimed once CHIFA answered: a database down at 9 o'clock does not cost the day.
        if (!await store.ClaimSettingAsync(LastSyncKey, today))
            return 0;
        var etats = await store.GetAllAsync(bordereaux.Select(b => b.Num!));
        var now = _now();
        var due = bordereaux
            .Where(b => etats.GetValueOrDefault(b.Num!) is not { } e || (!e.Definitif && now - e.FetchedAt >= Refetch))
            .OrderByDescending(b => b.DateDepotFtp ?? b.LastFacture)
            .Take(MaxPerRun)
            .ToList();

        var asked = 0;
        foreach (var b in due)
        {
            ct.ThrowIfCancellationRequested();
            var error = await RefreshAsync(b, ct);
            asked++;
            if (error == CnasRefused)
            {
                logger.LogWarning("Payment follow-up: the CNAS refused access, daily fetch stopped");
                break;
            }

            await Task.Delay(PauseBetweenCalls, ct);
        }

        logger.LogInformation("Payment follow-up: {Asked} of {Due} bordereaux asked to the CNAS", asked, due.Count);
        return asked;
    }

    private const string CnasRefused = "La CNAS refuse l'accès.";

    /// <summary>Asks the CNAS now. Returns a message for the user when it failed, null when it answered.</summary>
    public async Task<string?> RefreshAsync(BordereauDto b, CancellationToken ct = default)
    {
        var numBord = b.Num!;
        var now = _now();
        if (LastRefresh.TryGetValue(numBord, out var last) && now - last < MinRefresh)
            return null;
        LastRefresh[numBord] = now;

        var codePs = _codePs ??= (await ChifaService.Instance.GetFirstOfficineAsync())?.CodePs?.Trim();
        var centre = b.CodeCentre?.Trim();
        if (string.IsNullOrEmpty(codePs) || codePs.Length < 8 || string.IsNullOrEmpty(centre))
            return "Code PS ou centre introuvable dans CHIFA.";

        // Both at once, so a slow CNAS fits the refresh budget; what answered is saved even if the other was cut.
        var etatTask = cnas.GetEtatAsync(codePs, numBord, ct);
        var journalTask = cnas.GetJournalAsync(codePs, numBord, centre, ct);
        CnasReponse<CnasEtatBord>? etat = null;
        CnasReponse<CnasJournal>? journal = null;
        try
        {
            await Task.WhenAll(etatTask, journalTask);
        }
        finally
        {
            if (etatTask.IsCompletedSuccessfully)
            {
                etat = await etatTask;
                await LogAsync(numBord, etat, null, now);
            }

            if (journalTask.IsCompletedSuccessfully)
            {
                journal = await journalTask;
                await LogAsync(numBord, journal, journal.Valeur?.Lignes.Count, now);
            }

            await store.SaveCnasAsync(numBord, centre, etat?.Valeur, journal?.Valeur, now);
        }

        // Both finished when WhenAll did not throw.
        etat = await etatTask;
        journal = await journalTask;
        if (etat.Ok && journal.Ok)
            return null;
        if (etat.HttpStatus is 401 or 403 || journal.HttpStatus is 401 or 403)
            return CnasRefused;
        return $"La CNAS ne répond pas ({etat.Erreur ?? journal.Erreur}) : données du dernier échange.";
    }

    private Task LogAsync<T>(string numBord, CnasReponse<T> r, int? rows, DateTime now) where T : class =>
        store.LogAsync(new JournalFetchLog
        {
            NumBord = numBord,
            Source = PaiementStore.SourceCnas,
            Endpoint = r.Endpoint,
            FetchedAt = now,
            HttpStatus = r.HttpStatus,
            RowCount = rows,
            Error = r.Erreur
        });

    private static FactureDue ToDue(FactureMontantsDto f) => new(f.NumFact, f.MontOff, f.MontMaj, f.MontFae ?? PaiementCalculator.Fae, f.MontAss);

    /// <summary>Pure: one bordereau's follow-up from CHIFA's data and the saved CNAS answer.</summary>
    public static (SuiviBordereau Suivi, Reconciliation Reconciliation) Summarize(BordereauDto b, IEnumerable<FactureDue> factures,
        PaiementBordereau? row, IEnumerable<LigneJournal> lignes, IReadOnlySet<string> annulees)
    {
        var suivi = BordereauDto.EstPaiementSuivi(b.Center);
        var etat = suivi ? PaiementStore.ToEtat(row) : null;
        var journal = suivi ? PaiementStore.ToJournal(row, lignes) : null;
        var etape = PaiementCalculator.Etape(b.State == 'O', b.DateDepotFtp, b.Virment ?? 0m, etat, journal);
        var rec = PaiementCalculator.Reconcile(etape, factures.ToList(), journal, annulees);

        var vire = Math.Max(row?.MontantVire ?? 0m, b.Virment ?? 0m);
        var detaille = rec.MontantRejete;
        var manque = rec.MontantDu - vire;
        var rejete = etape == EtapeBordereau.Paye && vire > 0
            ? manque >= PaiementCalculator.Tolerance ? manque : 0m
            : detaille;
        var ecart = rec.DetailDisponible && rejete - detaille >= PaiementCalculator.Tolerance ? rejete - detaille : 0m;

        var s = new SuiviBordereau(
            b.Num!,
            b.Center,
            suivi,
            etape,
            PaiementCalculator.DateValide(b.DateCloture),
            PaiementCalculator.DateValide(b.DateDepotFtp),
            row?.DateReception ?? row?.DateChargement,
            row?.DatePaiement,
            row?.DateVirement,
            rec.Factures.Count,
            rec.MontantDu,
            vire,
            rec.NbRejetees,
            rec.NbPartielles,
            rejete,
            ecart,
            rec.DetailDisponible,
            row?.FetchedAt,
            rec.Montants,
            b.FirstFacture,
            b.LastFacture);
        return (s, rec);
    }
}
