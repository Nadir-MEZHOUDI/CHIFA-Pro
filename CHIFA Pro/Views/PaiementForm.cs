using CHIFA.Agent;
using CHIFA.Agent.Paiements;
using CHIFA.Contract;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace CHIFA.Pro.Views;

/// <summary>
/// One bordereau as the CNAS paid it: each facture paid, partly paid or rejected, and the ones it paid that are not
/// in this bordereau. Cancelling a facture writes smartchifa.db only, never the CHIFA database.
/// </summary>
public sealed class PaiementForm : XtraForm
{
    private readonly PaiementService _service;
    private readonly string _numBord;
    private readonly LabelControl _resume = new() { AllowHtmlString = true, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None };
    private readonly SimpleButton _refresh = new() { Text = "Interroger la CNAS", Width = 160 };
    private readonly SimpleButton _annuler = new() { Text = "Annuler la facture…", Width = 160, Enabled = false };
    private readonly SimpleButton _restaurer = new() { Text = "Restaurer", Width = 110, Enabled = false };
    private readonly GridControl _grid = new() { Dock = DockStyle.Fill };
    private readonly GridView _view;
    private readonly GridControl _autresGrid = new() { Dock = DockStyle.Fill };
    private readonly XtraTabPage _autresPage = new() { Text = "Autres factures payées" };

    public PaiementForm(PaiementService service, string numBord)
    {
        _service = service;
        _numBord = numBord;
        Text = $"Paiement CNAS du bordereau N° {numBord}";
        StartPosition = FormStartPosition.CenterParent;
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        Size = new Size(area.Width * 85 / 100, area.Height * 85 / 100);
        KeyPreview = true;
        _resume.Appearance.TextOptions.WordWrap = DevExpress.Utils.WordWrap.Wrap;
        _resume.Appearance.TextOptions.VAlignment = DevExpress.Utils.VertAlignment.Top;

        _view = new GridView(_grid);
        _grid.MainView = _view;
        _grid.ViewCollection.Add(_view);
        _view.SetOptions();
        _view.OptionsBehavior.Editable = false;
        _view.RowCellStyle += ColorRow;
        _view.FocusedRowChanged += (_, _) => UpdateButtons();

        var autresView = new GridView(_autresGrid);
        _autresGrid.MainView = autresView;
        _autresGrid.ViewCollection.Add(autresView);
        autresView.SetOptions();
        autresView.OptionsBehavior.Editable = false;

        var top = new PanelControl { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(84), BorderStyle = BorderStyles.NoBorder, Padding = new Padding(8) };
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, Width = LogicalToDeviceUnits(460), FlowDirection = FlowDirection.RightToLeft, BackColor = Color.Transparent };
        buttons.Controls.AddRange([_restaurer, _annuler, _refresh]);
        top.Controls.Add(_resume);
        top.Controls.Add(buttons);

        var tabs = new XtraTabControl { Dock = DockStyle.Fill };
        var facturesPage = new XtraTabPage { Text = "Factures du bordereau" };
        facturesPage.Controls.Add(_grid);
        _autresPage.Controls.Add(_autresGrid);
        tabs.TabPages.AddRange([facturesPage, _autresPage]);

        Controls.Add(tabs);
        Controls.Add(top);

        _refresh.Click += async (_, _) => await LoadAsync(refresh: true);
        _annuler.Click += async (_, _) => await AnnulerAsync(true);
        _restaurer.Click += async (_, _) => await AnnulerAsync(false);
        Shown += async (_, _) => await LoadAsync(refresh: false);
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) Close();
        };
    }

    /// <summary>A grid row: the contract record with its labels.</summary>
    private sealed record Ligne(FacturePaiement F)
    {
        public string Facture => F.NumFact;
        public string? Malade => F.Malade;
        public string Assure => $"{F.NumAssure}-{F.Rang}";
        public DateTime? Date => F.DateFact;
        public decimal Du => F.MontantDu;
        public decimal? Paye => F.MontantPaye;
        public decimal? Manque => F.Difference is > 0 and var d && F.Statut != StatutFacture.Annulee ? d : null;
        public string Statut => Libelles.Of(F.Statut);
        public string? Annulation => F.Statut == StatutFacture.Annulee ? $"{F.AnnuleePar}, {F.AnnuleeLe:dd/MM/yyyy HH:mm} : {F.Motif}" : null;
    }

    private sealed record Autre(string Facture, string? Assure, DateTime? Date, decimal Paye);

    private async Task LoadAsync(bool refresh)
    {
        _refresh.Enabled = false;
        if (refresh) _refresh.Text = "Interrogation…";
        try
        {
            var detail = await _service.GetDetailAsync(new PaiementQuery(_numBord, refresh));
            if (IsDisposed) return;
            if (detail is null)
            {
                _resume.Text = "Bordereau introuvable.";
                return;
            }

            Show(detail);
        }
        catch (Exception ex)
        {
            ex.Log();
            if (!IsDisposed) XtraMessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            if (!IsDisposed)
            {
                _refresh.Text = "Interroger la CNAS";
                _refresh.Enabled = true;
            }
        }
    }

    private void Show(SuiviDetail detail)
    {
        var b = detail.Bordereau;
        static string M(decimal value) => value.ToString("N2") + " DA";
        static string D(DateTime? date) => date?.ToString("dd/MM/yyyy") ?? "—";

        _resume.Text =
            $"<b>{Libelles.Of(b.Etape)}</b> · {b.Centre} · {b.NbFactures} factures · dû <b>{M(b.MontantDu)}</b>" +
            (b.MontantVire > 0 ? $" · viré <b>{M(b.MontantVire)}</b>" : "") +
            (b.MontantRejete > 0 ? $" · <color=crimson>non payé <b>{M(b.MontantRejete)}</b> ({b.NbRejetees} rejetée(s), {b.NbPartielles} en partie)</color>" : "") +
            (b.EcartNonDetaille > 0 ? $" · écart non détaillé {M(b.EcartNonDetaille)}" : "") +
            $"<br>Déposé {D(b.DateDepot)} · reçu CNAS {D(b.DateReception)} · journal {D(b.DatePaiement)} · virement {D(b.DateVirement)}" +
            $" · CNAS consultée {b.FetchedAt?.ToString("dd/MM/yyyy HH:mm") ?? "jamais"}" +
            (detail.Avertissement is { } a ? $"<br><color=darkorange>{a}</color>" : "");

        var focused = (_view.GetFocusedRow() as Ligne)?.Facture;
        _grid.DataSource = detail.Factures
            .OrderByDescending(f => f.Statut is StatutFacture.Rejetee or StatutFacture.PayeePartiellement)
            .ThenByDescending(f => f.Difference ?? 0m)
            .Select(f => new Ligne(f))
            .ToList();
        HideRecordColumn(_view);
        _view.FitColumns();
        if (focused is not null)
            _view.FocusedRowHandle = _view.LocateByValue(nameof(Ligne.Facture), focused);

        _autresGrid.DataSource = detail.AutresFactures.Select(a => new Autre(a.NumFact, a.NumAssure, a.DateFact, a.MontantPaye)).ToList();
        _autresPage.Text = $"Autres factures payées ({detail.AutresFactures.Count})";
        _autresPage.PageVisible = detail.AutresFactures.Count > 0;
        UpdateButtons();
    }

    private static void HideRecordColumn(GridView view)
    {
        if (view.Columns.ColumnByFieldName(nameof(Ligne.F)) is { } column)
            column.Visible = false;
        foreach (var name in new[] { nameof(Ligne.Du), nameof(Ligne.Paye), nameof(Ligne.Manque) })
            if (view.Columns.ColumnByFieldName(name) is { } c)
            {
                c.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
                c.DisplayFormat.FormatString = "N2";
            }
    }

    private void UpdateButtons()
    {
        var ligne = _view.GetFocusedRow() as Ligne;
        _annuler.Enabled = ligne is not null && ligne.F.Statut is not (StatutFacture.Annulee or StatutFacture.EnCours);
        _restaurer.Enabled = ligne?.F.Statut == StatutFacture.Annulee;
    }

    private async Task AnnulerAsync(bool annuler)
    {
        if (_view.GetFocusedRow() is not Ligne ligne)
            return;

        string? motif = null;
        if (annuler)
        {
            motif = XtraInputBox.Show(this,
                $"Motif de l'annulation de la facture N° {ligne.Facture} (doublon, refaite, déposée en complément…) :",
                "Annuler la facture", "");
            if (string.IsNullOrWhiteSpace(motif))
                return;
        }

        try
        {
            Show(await _service.SaveAnnulationAsync(new AnnulationRequest(ligne.Facture, _numBord, annuler, motif), DesktopPaiements.Par));
        }
        catch (RejectedException ex)
        {
            XtraMessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            ex.Log();
            XtraMessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ColorRow(object sender, RowCellStyleEventArgs e)
    {
        if (_view.GetRow(e.RowHandle) is not Ligne ligne)
            return;
        switch (ligne.F.Statut)
        {
            case StatutFacture.Rejetee:
                e.Appearance.BackColor = Color.FromArgb(255, 235, 235);
                e.Appearance.ForeColor = Color.Crimson;
                break;
            case StatutFacture.PayeePartiellement:
                e.Appearance.BackColor = Color.FromArgb(255, 243, 224);
                e.Appearance.ForeColor = Color.FromArgb(194, 65, 12);
                break;
            case StatutFacture.Annulee:
                e.Appearance.ForeColor = Color.Gray;
                e.Appearance.FontStyleDelta = FontStyle.Strikeout;
                break;
            case StatutFacture.Payee when e.Column.FieldName == nameof(Ligne.Statut):
                e.Appearance.ForeColor = Color.SeaGreen;
                break;
        }
    }
}
