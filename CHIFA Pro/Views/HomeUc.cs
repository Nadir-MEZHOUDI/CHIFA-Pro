using CHIFA.Services.Statistics;
using DevExpress.XtraCharts;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace CHIFA.Pro.Views;

/// <summary>
/// The dashboard, the phone's home page and more: today against the same day last week, what needs handling,
/// the last 8 days, and a chosen period (totals, caisses, hours, medicines).
/// Counts are shown to everyone; the amounts follow the administrator's protections (HomeMontant, HomeMarge).
/// </summary>
public partial class HomeUc : XtraUserControl, INavigable
{
    public string Caption { get; } = "Accueil";
    public Image Image => FrmMain.Image(0);

    private static readonly Color PageColor = Color.FromArgb(243, 244, 246);
    private const int Gap = 12;
    private const int MinCardWidth = 210;
    private const int MaxCardWidth = 420;

    private static readonly (string Label, Func<DateTime> From)[] Periods =
    [
        ("Aujourd'hui", () => DateTime.Today),
        ("7 jours", () => DateTime.Today.AddDays(-6)),
        ("Ce mois", () => new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)),
        ("3 mois", () => DateTime.Today.AddMonths(-3)),
        ("Cette année", () => new DateTime(DateTime.Today.Year, 1, 1)),
        ("2 ans", () => DateTime.Today.AddYears(-2))
    ];

    private readonly XtraScrollableControl _page = new() { Dock = DockStyle.Fill, AutoScroll = true };

    private readonly LabelControl _todayTitle = Section("Aujourd'hui");
    private readonly DashCard _ordonnances = new("Ordonnances", Color.FromArgb(37, 99, 235));
    private readonly DashCard _chiffre = new("Chiffre d'affaires", Color.FromArgb(22, 163, 74));
    private readonly DashCard _marge = new("Marge estimée", Color.FromArgb(13, 148, 136));
    private readonly DashCard _majorations = new("Majorations", Color.FromArgb(217, 119, 6));

    private readonly LabelControl _actionsTitle = Section("À traiter");
    private readonly DashCard _aSigner = new("Rejets partiels à signer", Color.FromArgb(234, 88, 12), s => s.NavigateTo<ControlMedicalUc>());
    private readonly DashCard _convoques = new("Malades convoqués au CM", Color.FromArgb(124, 58, 237), s => s.NavigateTo<ControlMedicalUc>());
    private readonly DashCard _rejetsGlobaux = new("Rejets globaux", Color.FromArgb(220, 38, 38), s => s.NavigateTo<ControlMedicalUc>());
    private readonly DashCard _chroniques = new("Chroniques en retard", Color.FromArgb(22, 163, 74), s => s.NavigateTo<PrevisionChroniquesUc>());
    private readonly DashCard _rachats = new("Rachats anticipés", Color.FromArgb(37, 99, 235), s => s.NavigateTo<RachatAnticipeUc>());

    private readonly LabelControl _weekTitle = Section("8 derniers jours");
    private readonly LabelControl _hint = new()
    {
        Text = "Les montants s'affichent après « Connexion admin ».",
        AutoSizeMode = LabelAutoSizeMode.None,
        Height = 22,
        ForeColor = Color.Gray
    };

    private readonly LabelControl _periodTitle = Section("Par période");
    private readonly FlowLayoutPanel _chips = new() { Height = 36, BackColor = PageColor, WrapContents = false };
    private readonly DashCard _total = new("Total facturé CHIFA", Color.FromArgb(21, 94, 63));
    private readonly DashCard _caisse = new("Part caisse", Color.FromArgb(37, 99, 235));
    private readonly DashCard _assure = new("Part assuré", Color.FromArgb(124, 58, 237));
    private readonly DashCard _periodMaj = new("Majorations", Color.FromArgb(217, 119, 6));
    private readonly DashCard _panier = new("Panier moyen", Color.FromArgb(13, 148, 136));

    private readonly CaisseBars _caisses = new();
    private readonly Box _caissesBox;
    private readonly ChartControl _hours = new();
    private readonly Box _hoursBox;
    private readonly GridControl _topGrid = new();
    private readonly GridView _topView;
    private readonly Box _topBox;

    private int _period = 2; // Ce mois
    private ScopeDashboardDto? _dashboard;
    private int _generation;

    public HomeUc()
    {
        InitializeComponent();
        _topView = new GridView(_topGrid);
        _topGrid.MainView = _topView;
        _caissesBox = new Box("Par caisse", _caisses);
        _hoursBox = new Box("Factures par heure", _hours);
        _topBox = new Box("Médicaments les plus délivrés", _topGrid);
        BuildLayout();
        ApplyAccess();
        AccessGuard.Changed += ApplyAccess;
        Disposed += (_, _) => AccessGuard.Changed -= ApplyAccess;
    }

    private IEnumerable<DashCard> TodayCards => [_ordonnances, _chiffre, _marge, _majorations];
    private IEnumerable<DashCard> ActionCards => [_aSigner, _convoques, _rejetsGlobaux, _chroniques, _rachats];
    private IEnumerable<DashCard> PeriodCards => [_total, _caisse, _assure, _periodMaj, _panier];

    private void BuildLayout()
    {
        Controls.Remove(chartControl1);
        chartControl1.Dock = DockStyle.None;
        BackColor = PageColor;
        _page.Appearance.BackColor = PageColor;
        _page.Appearance.Options.UseBackColor = true;

        foreach (var (label, _) in Periods)
        {
            var index = _chips.Controls.Count;
            var chip = new CheckButton { Text = label, GroupIndex = 1, Checked = index == _period, Height = 30, Width = 100, Margin = new Padding(0, 0, 8, 0) };
            chip.CheckedChanged += async (_, _) =>
            {
                if (!chip.Checked) return;
                _period = index;
                await LoadPeriodAsync();
            };
            _chips.Controls.Add(chip);
        }

        chartControl1.CustomDrawSeriesPoint += HideCrowdedStackLabels;
        SetUpHoursChart();
        SetUpTopGrid();
        _hint.BackColor = PageColor;

        _page.Controls.AddRange([_todayTitle, .. TodayCards, _actionsTitle, .. ActionCards, _weekTitle, _hint, chartControl1,
            _periodTitle, _chips, .. PeriodCards, _caissesBox, _hoursBox, _topBox]);
        _page.Resize += (_, _) => LayoutPage();

        Controls.Add(_page);
        Controls.Add(BuildHeader());
    }

    private Control BuildHeader()
    {
        // The icons of the former « Actualiser » / « Mise à jour » tiles, still kept in HomeUc.resx.
        var resources = new System.ComponentModel.ComponentResourceManager(typeof(HomeUc));
        Image Icon(string name) => new Bitmap((Image)resources.GetObject(name)!, 20, 20);

        var refresh = new SimpleButton { Text = "Actualiser", Width = 120, Height = 30 };
        refresh.ImageOptions.Image = Icon("resource.Image14");
        refresh.Click += async (_, _) => await RefreshAllAsync();
        var update = new SimpleButton { Text = "Mise à jour", Width = 120, Height = 30 };
        update.ImageOptions.Image = Icon("resource.Image13");
        update.Click += async (_, _) =>
        {
            try { await FrmMain.Instance.Updater.UpdateNowAsync(true); }
            catch (Exception ex) { ex.Log(); }
        };

        var title = new LabelControl { Text = "Tableau de bord", AutoSizeMode = LabelAutoSizeMode.Horizontal, Location = new Point(16, 12) };
        title.Appearance.Font = new Font("Segoe UI Semibold", 16F);
        title.Appearance.Options.UseFont = true;
        var today = DateTime.Today.ToString("dddd d MMMM yyyy");
        var date = new LabelControl { Text = char.ToUpper(today[0]) + today[1..], AutoSizeMode = LabelAutoSizeMode.Horizontal, ForeColor = Color.Gray };

        var header = new PanelControl { Dock = DockStyle.Top, Height = 56, BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        header.Appearance.BackColor = Color.White;
        header.Appearance.Options.UseBackColor = true;
        header.Controls.AddRange([title, date, refresh, update]);
        header.Resize += (_, _) =>
        {
            update.Location = new Point(header.Width - update.Width - 16, 13);
            refresh.Location = new Point(update.Left - refresh.Width - 8, 13);
            date.Location = new Point(title.Right + 14, 22);
        };
        return header;
    }

    /// <summary>Stacks the sections top to bottom; the cards of a row share its width, narrow screens wrap them.</summary>
    private void LayoutPage()
    {
        var width = _page.ClientSize.Width - 2 * Gap;
        if (width <= 0) return;
        var x = Gap + _page.AutoScrollPosition.X;
        var y = _page.AutoScrollPosition.Y + 4;

        void Place(Control c, int height)
        {
            if (!c.Visible) return;
            c.SetBounds(x, y, width, height);
            y += height + 4;
        }

        void Cards(IEnumerable<DashCard> cards)
        {
            var visible = cards.Where(c => c.Visible).ToList();
            if (visible.Count == 0) return;
            var perRow = Math.Max(1, Math.Min(visible.Count, (width + Gap) / (MinCardWidth + Gap)));
            var cardWidth = Math.Min(MaxCardWidth, (width - (perRow - 1) * Gap) / perRow);
            for (var i = 0; i < visible.Count; i++)
            {
                var (row, col) = (i / perRow, i % perRow);
                visible[i].SetBounds(x + col * (cardWidth + Gap), y + row * (DashCard.CardHeight + Gap), cardWidth, DashCard.CardHeight);
            }
            y += ((visible.Count - 1) / perRow + 1) * (DashCard.CardHeight + Gap);
        }

        Place(_todayTitle, 36);
        Cards(TodayCards);
        Place(_actionsTitle, 36);
        Cards(ActionCards);
        Place(_weekTitle, 36);
        Place(_hint, 22);
        Place(chartControl1, 520);
        Place(_periodTitle, 36);
        Place(_chips, 36);
        Cards(PeriodCards);

        // Caisses, hours and medicines side by side on a wide screen, one under the other otherwise.
        var boxes = new Control[] { _caissesBox, _hoursBox, _topBox }.Where(b => b.Visible).ToList();
        if (boxes.Count > 0 && width >= 1100)
        {
            var boxWidth = (width - (boxes.Count - 1) * Gap) / boxes.Count;
            for (var i = 0; i < boxes.Count; i++)
                boxes[i].SetBounds(x + i * (boxWidth + Gap), y, boxWidth, 380);
            y += 380 + Gap;
        }
        else
        {
            foreach (var box in boxes) Place(box, 380);
        }

        _page.AutoScrollMinSize = new Size(0, y - _page.AutoScrollPosition.Y + Gap);
    }

    private static LabelControl Section(string text)
    {
        var label = new LabelControl { Text = text, AutoSizeMode = LabelAutoSizeMode.None, Padding = new Padding(4, 10, 0, 0) };
        label.Appearance.Font = new Font("Segoe UI Semibold", 12F);
        label.Appearance.Options.UseFont = true;
        return label;
    }

    private void SetUpHoursChart()
    {
        var series = new Series("Factures", ViewType.Bar)
        {
            ArgumentDataMember = nameof(HourlyActivityDto.Heure),
            ArgumentScaleType = ScaleType.Qualitative,
            LabelsVisibility = DevExpress.Utils.DefaultBoolean.True
        };
        series.ValueDataMembers.AddRange(nameof(HourlyActivityDto.NombreFactures));
        series.Label.TextPattern = "{V:N0}";
        if (series.View is BarSeriesView view)
        {
            view.Color = Color.FromArgb(34, 197, 94);
            view.FillStyle.FillMode = FillMode.Solid;
            view.Border.Visibility = DevExpress.Utils.DefaultBoolean.False;
        }
        _hours.Series.Add(series);
        _hours.Legend.Visibility = DevExpress.Utils.DefaultBoolean.False;
        _hours.BorderOptions.Visibility = DevExpress.Utils.DefaultBoolean.False;
        if (_hours.Diagram is XYDiagram diagram)
        {
            diagram.AxisX.Label.TextPattern = "{A}h";
            diagram.AxisY.Visibility = DevExpress.Utils.DefaultBoolean.False;
            diagram.AxisY.GridLines.Visible = false;
        }
    }

    private void SetUpTopGrid()
    {
        _topView.SetOptions();
        _topView.OptionsFind.AlwaysVisible = false;
        _topView.OptionsView.ShowGroupPanel = false;
        _topView.OptionsView.ShowFooter = false;
        _topView.OptionsView.ShowIndicator = false;
        _topView.OptionsView.ColumnAutoWidth = true;
        _topView.ShowWhenEmpty("Aucune vente sur cette période.");
    }

    private void ApplyAccess()
    {
        var montant = !AccessGuard.IsHidden(ProtectedItem.HomeMontant);
        var marge = !AccessGuard.IsHidden(ProtectedItem.HomeMarge);

        _chiffre.Visible = montant;
        _marge.Visible = marge;
        _majorations.Visible = marge;

        _caisse.Visible = _assure.Visible = _panier.Visible = montant;
        _periodMaj.Visible = marge;
        _hint.Visible = !(montant && marge);

        chartControl1.Series["Montant"].Visible = montant;
        chartControl1.Series["Marge"].Visible = chartControl1.Series["Maj"].Visible = marge;
        chartControl1.Legend.Visibility = marge ? DevExpress.Utils.DefaultBoolean.True : DevExpress.Utils.DefaultBoolean.False;

        if (chartControl1.Diagram is XYDiagram diagram)
        {
            diagram.DefaultPane.Visibility = Visibility(montant);
            diagram.Panes[1].Visibility = Visibility(marge);
            // A hidden pane's axis otherwise moves to a visible pane as an empty 0–1 scale.
            diagram.AxisY.Visibility = montant ? DevExpress.Utils.DefaultBoolean.Default : DevExpress.Utils.DefaultBoolean.False;
            diagram.SecondaryAxesY[1].Visibility = marge ? DevExpress.Utils.DefaultBoolean.True : DevExpress.Utils.DefaultBoolean.False;
        }

        ShowPeriod();
        LayoutPage();
    }

    private static ChartElementVisibility Visibility(bool visible) =>
        visible ? ChartElementVisibility.Visible : ChartElementVisibility.Hidden;

    private async Task RefreshAllAsync()
    {
        try
        {
            await Task.WhenAll(LoadWeekAsync(), LoadActionsAsync(), LoadPeriodAsync());
            await FrmMain.Instance.ShowBordereauxNotifications();
        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }

    private async Task LoadWeekAsync()
    {
        try
        {
            Cursor = Cursors.WaitCursor;
            var days = await StatisticsService.Instance.GetThisWeekStatsAsync();
            weekStatBindingSource.DataSource = days;
            ShowToday(days);
        }
        catch (Exception ex)
        {
            ex.Log();
        }
        finally
        {
            // A server that is down must not leave the wait cursor on the home screen.
            if (!IsDisposed) Cursor = Cursors.Default;
        }
    }

    /// <summary>A marge or maj slice too thin for its number keeps only the total above the bar.</summary>
    private void HideCrowdedStackLabels(object? sender, CustomDrawSeriesPointEventArgs e)
    {
        if (e.Series.Name is not ("Marge" or "Maj") || weekStatBindingSource.DataSource is not List<ThisWeekStat> days) return;
        var max = (double)days.Max(d => (d.Marge ?? 0) + (d.Maj ?? 0));
        if (max <= 0 || e.SeriesPoint.Values[0] < max * 0.12)
            e.LabelText = "";
    }

    /// <summary>Today against the same weekday last week:the days of a pharmacy differ too much to compare with yesterday.</summary>
    private void ShowToday(List<ThisWeekStat> days)
    {
        if (days.Count == 0) return;
        var now = days[0];
        var before = days.Count > 7 ? days[7] : null;
        var vs = $"vs {before?.Date:ddd d MMM}";

        _ordonnances.SetValue($"{now.Count:N0}", Delta(now.Count, before?.Count, vs));
        _chiffre.SetValue($"{now.Montant ?? 0:N0} DA", Delta(now.Montant, before?.Montant, vs));
        _marge.SetValue($"{now.Marge ?? 0:N0} DA", Delta(now.Marge, before?.Marge, vs));
        _majorations.SetValue($"{now.Maj ?? 0:N0} DA", Delta(now.Maj, before?.Maj, vs));
    }

    private static (string Text, Color Color) Delta(decimal? now, decimal? before, string vs)
    {
        if (before is not > 0) return ("", Color.Gray);
        var change = ((now ?? 0) - before.Value) / before.Value * 100m;
        return ($"{(change >= 0 ? "▲" : "▼")} {Math.Abs(change):N1} % {vs}", change >= 0 ? Color.FromArgb(21, 128, 61) : Color.FromArgb(185, 28, 28));
    }

    private async Task LoadPeriodAsync()
    {
        var generation = ++_generation;
        try
        {
            var period = new Period { From = Periods[_period].From(), To = DateTime.Today };
            var dashboard = await StatisticsService.Instance.GetScopeDashboardAsync(period);
            if (generation != _generation) return;
            _dashboard = dashboard;
        }
        catch (Exception ex)
        {
            ex.Log(showMessage: false);
            if (generation != _generation) return;
            _dashboard = null;
        }
        ShowPeriod();
    }

    private void ShowPeriod()
    {
        var montant = !AccessGuard.IsHidden(ProtectedItem.HomeMontant);
        var label = Periods[_period].Label.ToLowerInvariant();

        if (_dashboard is not { } d)
        {
            foreach (var card in PeriodCards) card.Fail();
            _caisses.Show([], montant);
            _hours.DataSource = null;
            _topGrid.DataSource = null;
            return;
        }

        var counts = string.Join(" · ", new[]
        {
            $"{d.NombreFactures:N0} factures",
            $"{d.NombreAssuresUniques:N0} assurés",
            $"{d.NombreBoites:N0} boîtes"
        });
        _total.SetValue(montant ? $"{d.MontantTotalFact:N2} DA" : $"{d.NombreFactures:N0} factures", (counts, Color.Gray));
        _caisse.SetValue($"{d.MontantTotalCaisse:N2} DA", (Share(d.MontantTotalCaisse, d.MontantTotalFact), Color.Gray));
        _assure.SetValue($"{d.MontantTotalAssure:N2} DA", (Share(d.MontantTotalAssure, d.MontantTotalFact), Color.Gray));
        _periodMaj.SetValue($"{d.MontantTotalMajoration:N2} DA", (label, Color.Gray));
        _panier.SetValue(d.NombreFactures > 0 ? $"{d.MontantTotalFact / d.NombreFactures:N2} DA" : "—", ("par facture", Color.Gray));

        _caisses.Show(d.RepartitionParCaisse, montant);
        _hours.DataSource = d.ActiviteHoraire;

        _topGrid.DataSource = d.TopMedicaments.Select((p, i) => montant
            ? (object)new { N = i + 1, Médicament = p.Designation, DCI = p.Dci, Qté = p.QuantiteTotale, Montant = p.MontantTotal }
            : new { N = i + 1, Médicament = p.Designation, DCI = p.Dci, Qté = p.QuantiteTotale }).ToList();
        _topView.PopulateColumns();
        foreach (DevExpress.XtraGrid.Columns.GridColumn column in _topView.Columns)
        {
            column.OptionsColumn.AllowEdit = false;
            switch (column.FieldName)
            {
                case "N": column.Caption = "#"; column.Width = 30; column.OptionsColumn.FixedWidth = true; break;
                case "Médicament": XtraHelper.Emphasize(column); break;
                case "DCI": column.Visible = false; break;
                case "Qté": Numeric(column, 60); break;
                case "Montant": Numeric(column, 100); break;
            }
        }
    }

    private static void Numeric(DevExpress.XtraGrid.Columns.GridColumn column, int width)
    {
        column.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        column.DisplayFormat.FormatString = "n0";
        column.Width = width;
        column.OptionsColumn.FixedWidth = true;
    }

    private static string Share(decimal part, decimal total) => total > 0 ? $"{part / total * 100:N1} % du total" : "";

    private async Task LoadActionsAsync()
    {
        var since = DateTime.Today.AddMonths(-3);
        await Task.WhenAll(LoadControlsAsync(), LoadChroniquesAsync(), LoadRachatsAsync());

        async Task LoadControlsAsync()
        {
            try
            {
                var counts = await ChifaService.Instance.CountControlsMedicalAsync(since);
                _aSigner.SetCount(counts.GetValueOrDefault(CmStatut.RejetPartiel), "3 derniers mois");
                _convoques.SetCount(counts.GetValueOrDefault(CmStatut.Convoque), "3 derniers mois");
                _rejetsGlobaux.SetCount(counts.GetValueOrDefault(CmStatut.RejetGlobal), "3 derniers mois");
            }
            catch (Exception ex)
            {
                ex.Log(showMessage: false);
                _aSigner.Fail(); _convoques.Fail(); _rejetsGlobaux.Fail();
            }
        }

        async Task LoadChroniquesAsync()
        {
            try
            {
                var summary = await ScopeService.Instance.GetChronicForecastsAsync(6, 30);
                _chroniques.SetCount(summary.PatientsEnRetard, $"{summary.PatientsCetteSemaine:N0} attendus cette semaine");
            }
            catch (Exception ex)
            {
                ex.Log(showMessage: false);
                _chroniques.Fail();
            }
        }

        async Task LoadRachatsAsync()
        {
            try
            {
                var rows = await EarlyRefillService.Instance.GetEarlyRefillsAsync(since, CancellationToken.None, openBordereauxOnly: true);
                _rachats.SetCount(rows.Select(r => r.NumFact).Distinct().Count(),
                    $"{rows.Count:N0} lignes · bordereaux non clôturés");
            }
            catch (Exception ex)
            {
                ex.Log(showMessage: false);
                _rachats.Fail();
            }
        }
    }

    private async void HomeUc_Load(object sender, EventArgs e)
    {
        try
        {
            LayoutPage();
            _ = DbChecker.RunServerAsync();
            // The week first: it is what the pharmacist looks at, and the heavier blocks no longer compete with it.
            await LoadWeekAsync();
            await Task.WhenAll(LoadPeriodAsync(), LoadActionsAsync());
            await FrmMain.Instance.ShowBordereauxNotifications();
            _ = DbChecker.RefreshStatisticsAsync();
        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }

    /// <summary>
    /// A figure with its label. A count card that opens a screen is grey at zero, so the ones that need attention stand out.
    /// </summary>
    private sealed class DashCard : Control
    {
        public const int CardHeight = 104;

        private readonly string _title;
        private readonly Color _accent;
        private string _value = "…";
        private string _note = "";
        private Color _noteColor = Color.Gray;
        private bool _quiet;

        public DashCard(string title, Color accent, Action<object>? open = null)
        {
            _title = title;
            _accent = accent;
            Size = new Size(MinCardWidth, CardHeight);
            DoubleBuffered = true;
            ResizeRedraw = true;
            if (open is null) return;
            _quiet = true;
            Cursor = Cursors.Hand;
            Click += (_, _) => open(this);
        }

        public void SetValue(string value, (string Text, Color Color) note)
        {
            _value = value;
            (_note, _noteColor) = note;
            _quiet = false;
            Invalidate();
        }

        public void SetCount(int count, string note)
        {
            _value = count.ToString("N0");
            _note = note;
            _noteColor = Color.Gray;
            _quiet = count == 0;
            Invalidate();
        }

        public void Fail()
        {
            _value = "—";
            _note = "Indisponible";
            _noteColor = Color.Gray;
            _quiet = true;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var box = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var back = new SolidBrush(_quiet ? Color.FromArgb(249, 250, 251) : Color.White))
                g.FillRectangle(back, box);
            using (var border = new Pen(Color.FromArgb(222, 226, 232)))
                g.DrawRectangle(border, box);
            using (var bar = new SolidBrush(_quiet ? Color.FromArgb(222, 226, 232) : _accent))
                g.FillRectangle(bar, 0, 0, 5, Height);

            var text = _quiet ? Color.Gray : Color.FromArgb(30, 41, 59);
            using var titleFont = new Font("Segoe UI", 10F);
            using var valueFont = new Font("Segoe UI Semibold", 19F);
            using var noteFont = new Font("Segoe UI", 8.5F);
            const TextFormatFlags oneLine = TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, _title, titleFont, new Rectangle(16, 10, Width - 24, 20), text, oneLine);
            TextRenderer.DrawText(g, _value, valueFont, new Rectangle(13, 32, Width - 20, 40), text, oneLine);
            TextRenderer.DrawText(g, _note, noteFont, new Rectangle(16, 78, Width - 24, 18), _noteColor, oneLine);
        }
    }

    /// <summary>A white panel with a title over its content.</summary>
    private sealed class Box : Panel
    {
        public Box(string title, Control content)
        {
            BackColor = Color.White;
            Padding = new Padding(12, 0, 12, 12);
            var label = Section(title);
            label.Dock = DockStyle.Top;
            label.Height = 38;
            label.BackColor = Color.White;
            content.Dock = DockStyle.Fill;
            Controls.Add(content);
            Controls.Add(label);
        }
    }

    /// <summary>One bar per caisse, as on the phone: the amount, its share of the biggest, and the facture count.</summary>
    private sealed class CaisseBars : Control
    {
        private List<CenterSummaryDto> _rows = [];
        private bool _amounts;

        public CaisseBars()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Color.White;
        }

        public void Show(List<CenterSummaryDto> rows, bool amounts)
        {
            _rows = rows;
            _amounts = amounts;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using var nameFont = new Font("Segoe UI Semibold", 10.5F);
            using var noteFont = new Font("Segoe UI", 8.5F);
            if (_rows.Count == 0)
            {
                TextRenderer.DrawText(g, "Aucune facture sur cette période.", noteFont, ClientRectangle, Color.Gray,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                return;
            }

            var max = _rows.Max(r => r.MontantTotal);
            var y = 6;
            using var track = new SolidBrush(Color.FromArgb(234, 236, 240));
            using var fill = new SolidBrush(Color.FromArgb(34, 197, 94));
            foreach (var row in _rows)
            {
                TextRenderer.DrawText(g, row.Centre, nameFont, new Point(0, y), Color.FromArgb(30, 41, 59));
                if (_amounts)
                    TextRenderer.DrawText(g, $"{row.MontantTotal:N2} DA", nameFont, new Rectangle(0, y, Width, 22), Color.FromArgb(30, 41, 59), TextFormatFlags.Right);
                y += 26;
                g.FillRectangle(track, 0, y, Width, 8);
                g.FillRectangle(fill, 0, y, max > 0 ? Math.Max(4, (int)(Width * (row.MontantTotal / max))) : 0, 8);
                y += 12;
                var note = _amounts ? $"{row.NombreFactures:N0} factures · caisse {row.MontantCaisse:N2} DA" : $"{row.NombreFactures:N0} factures";
                TextRenderer.DrawText(g, note, noteFont, new Point(0, y), Color.Gray);
                y += 30;
            }
        }
    }
}
