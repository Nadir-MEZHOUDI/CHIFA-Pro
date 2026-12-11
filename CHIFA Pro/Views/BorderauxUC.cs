using CHIFA.Agent.Paiements;
using CHIFA.Contract;
using DevExpress.Data;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

namespace CHIFA.Pro.Views;

public partial class BordereauxUc : XtraUserControl, INavigable
{
    // Same period as the grid's default: the last year.
    private static DateTime Depuis => DateTime.Today.AddYears(-1);

    // The payment follow-up by bordereau number: with the CNAS answers on the main computer, CHIFA alone elsewhere.
    private Dictionary<string, SuiviBordereau> _suivi = [];
    // The grid's rows: the follow-up reuses them instead of reading the bordereaux from CHIFA a second time.
    private List<BordereauDto> _bordereaux = [];
    private readonly LabelControl _solde = new() { AllowHtmlString = true, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, Padding = new Padding(8, 0, 0, 0) };

    public BordereauxUc()
    {
        InitializeComponent();
        gridView1.SetOptions();
        EnsureMontantAssureColumn();
        AddPaiementColumns();
        gridView1.CustomDrawCell += GridView1_CustomDrawCell;

        Load += async (_, _) =>
        {
            await gridView1.LoadDataAsync(async ct =>
            {
                var rows = await ChifaService.Instance.GetAllBordereauxAsync(cancellationToken: ct);
                _bordereaux = rows.ToList();
                return rows;
            });
            await LoadSuiviAsync();
        };
    }

    public string Caption { get; } = "Bordereaux";
    public Image Image => FrmMain.Image(3);

    private void AddPaiementColumns()
    {
        // The stage replaces CHIFA's open/closed flag, and "Viré" its virement (which the CNAS answer completes).
        colEtat.Visible = false;
        gridColumn1.Visible = false;
        colCenter.Fixed = FixedStyle.Left;
        colNum.Fixed = FixedStyle.Left;

        AddUnbound("Etape", "Étape", UnboundColumnType.String);
        AddUnbound("Resultat", "Résultat", UnboundColumnType.String);
        AddUnbound("Vire", "Viré", UnboundColumnType.Decimal, "n");
        AddUnbound("PayeLe", "Payé le", UnboundColumnType.DateTime);
        AddUnbound("NonPaye", "Non payé", UnboundColumnType.Decimal, "n");
        gridView1.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not BordereauDto row || row.Num is null || !_suivi.TryGetValue(row.Num, out var s))
                return;
            e.Value = e.Column.FieldName switch
            {
                "Etape" => Libelles.Of(s.Etape),
                "Resultat" => s.Suivi ? Libelles.Resultat(s) : Libelles.NonSuivi,
                "Vire" => s.MontantVire > 0 ? s.MontantVire : null,
                "PayeLe" => s.DateVirement,
                "NonPaye" => s.MontantRejete > 0 ? s.MontantRejete : null,
                _ => null
            };
        };

        var bar = new PanelControl { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(30), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        bar.Controls.Add(_solde);
        Controls.Add(bar);
        _solde.Text = "Suivi des paiements : chargement…";

        if (DesktopPaiements.Service is null)
            return;
        gridView1.DoubleClick += (_, _) => OpenPaiement();
        gridView1.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            OpenPaiement();
        };
    }

    private void OpenPaiement()
    {
        if (gridView1.GetFocusedRow() is not BordereauDto { Num: { } num } || DesktopPaiements.Service is not { } service)
            return;
        using var form = new PaiementForm(service, num);
        form.ShowDialog(FindForm());
        _ = LoadSuiviAsync();
    }

    private void AddUnbound(string field, string caption, UnboundColumnType type, string? format = null)
    {
        var column = new GridColumn { FieldName = field, Caption = caption, UnboundType = type, Visible = true, VisibleIndex = gridView1.VisibleColumns.Count };
        column.OptionsColumn.AllowEdit = false;
        if (format is not null)
        {
            column.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            column.DisplayFormat.FormatString = format;
            column.Summary.Add(SummaryItemType.Sum, field, "{0:N2}");
        }
        gridView1.Columns.Add(column);
    }

    private List<BordereauDto> Followed() => _bordereaux.Where(b => PaiementService.IsFollowed(b, Depuis)).ToList();

    private async Task LoadSuiviAsync()
    {
        try
        {
            if (DesktopPaiements.Service is { } service)
            {
                var (items, solde) = await service.GetSuiviAllAsync(Followed());
                if (IsDisposed) return;
                _suivi = items.ToDictionary(s => s.NumBord);
                _solde.Text =
                    $"<b>Reste à recevoir de la CNAS : {solde.Total:N2} DA</b> · en attente {solde.EnAttente:N2} DA ({solde.NbEnAttente} bord.)" +
                    $" · <color=crimson>non payé {solde.Rejete:N2} DA ({solde.NbAvecRejets} bord.)</color>" +
                    $" · CNAS consultée {solde.DerniereSync?.ToString("dd/MM/yyyy HH:mm") ?? "jamais"} · double-clic ou Entrée : détail par facture";
            }
            else
            {
                var items = await PaiementService.GetSuiviSansCnasAsync(Followed());
                if (IsDisposed) return;
                _suivi = items.ToDictionary(s => s.NumBord);
                _solde.Text = "Les réponses de la CNAS et le détail par facture sont sur l'ordinateur principal de la pharmacie.";
            }
            gridView1.RefreshData();
            gridView1.FitColumns();
        }
        catch (Exception ex)
        {
            ex.Log();
            if (!IsDisposed) _solde.Text = "Suivi des paiements indisponible.";
        }
    }

    private void EnsureMontantAssureColumn()
    {
        var existing = gridView1.Columns.ColumnByFieldName("MontAss");
        if (existing is not null)
        {
            existing.Caption = "Mnt Ass";
            existing.DisplayFormat.FormatString = "n";
            existing.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
            existing.Visible = true;
            return;
        }

        var column = new DevExpress.XtraGrid.Columns.GridColumn
        {
            FieldName = "MontAss",
            Caption = "Mnt Ass",
            Name = "colMontAss_gridView1",
            Visible = true,
            VisibleIndex = gridView1.VisibleColumns.Count
        };
        column.DisplayFormat.FormatString = "n";
        column.DisplayFormat.FormatType = DevExpress.Utils.FormatType.Numeric;
        column.Summary.AddRange([new DevExpress.XtraGrid.GridColumnSummaryItem(DevExpress.Data.SummaryItemType.Sum, "MontAss", "{0:N2}")]);
        gridView1.Columns.Add(column);
    }

    private void GridView1_CustomDrawCell(object sender, RowCellCustomDrawEventArgs e)
    {
        if (gridView1.GetRow(e.RowHandle) is not BordereauDto { Num: { } num } || !_suivi.TryGetValue(num, out var s))
            return;

        var ton = e.Column.FieldName switch
        {
            "Etape" => Libelles.TonOf(s.Etape),
            "Resultat" or "NonPaye" when s.Resultat is { } resultat => Libelles.TonOf(resultat),
            _ => Ton.Neutre
        };
        RowColors.Apply(e.Appearance, ton);
    }
}
