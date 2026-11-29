using CHIFA.Contract;
using DevExpress.Data;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Grid;

namespace CHIFA.Pro.Views;

public partial class BordereauxUc : XtraUserControl, INavigable
{
    // The CNAS follow-up, by bordereau number: only on the main computer, see DesktopPaiements.
    private Dictionary<string, SuiviBordereau> _suivi = [];
    private readonly LabelControl _solde = new() { AllowHtmlString = true, Dock = DockStyle.Fill, AutoSizeMode = LabelAutoSizeMode.None, Padding = new Padding(8, 0, 0, 0) };

    public BordereauxUc()
    {
        InitializeComponent();
        gridView1.SetOptions();
        EnsureMontantAssureColumn();
        gridView1.CustomDrawCell += GridView1_CustomDrawCell;

        if (DesktopPaiements.Service is not null)
            AddPaiementColumns();

        Load += async (_, _) =>
        {
            await gridView1.LoadDataAsync(ct => ChifaService.Instance.GetAllBordereauxAsync(cancellationToken: ct));
            await LoadSuiviAsync();
        };
    }

    public string Caption { get; } = "BORDEREAUX";
    public Image Image => FrmMain.Image(3);

    private void AddPaiementColumns()
    {
        // The CNAS columns replace CHIFA's own estimate: two "rejeté" side by side disagree.
        colMontantRejete.Visible = false;
        colTauxRejet.Visible = false;
        colStatutRejet.Visible = false;

        colCenter.Fixed = FixedStyle.Left;
        colNum.Fixed = FixedStyle.Left;

        AddUnbound("Etape", "Étape CNAS", UnboundColumnType.String);
        AddUnbound("PayeLe", "Payé le", UnboundColumnType.DateTime);
        AddUnbound("Rejets", "Fact. rejetées", UnboundColumnType.Integer);
        AddUnbound("NonPaye", "Non payé CNAS", UnboundColumnType.Decimal, "n");
        gridView1.CustomUnboundColumnData += (_, e) =>
        {
            if (!e.IsGetData || e.Row is not BordereauDto row || row.Num is null || !_suivi.TryGetValue(row.Num, out var s))
                return;
            e.Value = e.Column.FieldName switch
            {
                "Etape" => s.Suivi ? Libelles.Of(s.Etape) : "Non suivi",
                "PayeLe" => s.DateVirement,
                "Rejets" => s.DetailDisponible ? s.NbRejets : null,
                "NonPaye" => s.MontantRejete > 0 ? s.MontantRejete : null,
                _ => null
            };
        };

        var bar = new PanelControl { Dock = DockStyle.Top, Height = LogicalToDeviceUnits(30), BorderStyle = DevExpress.XtraEditors.Controls.BorderStyles.NoBorder };
        bar.Controls.Add(_solde);
        Controls.Add(bar);
        _solde.Text = "Suivi des paiements CNAS : chargement…";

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

    private async Task LoadSuiviAsync()
    {
        if (DesktopPaiements.Service is not { } service)
            return;
        try
        {
            // Same period as the grid's default: the last year.
            var (items, solde) = await service.GetSuiviAllAsync(DateTime.Today.AddYears(-1), null);
            if (IsDisposed) return;
            _suivi = items.ToDictionary(s => s.NumBord);
            _solde.Text =
                $"<b>Reste à recevoir de la CNAS : {solde.Total:N2} DA</b> · en attente {solde.EnAttente:N2} DA ({solde.NbEnAttente} bord.)" +
                $" · <color=crimson>non payé {solde.Rejete:N2} DA ({solde.NbAvecRejets} bord.)</color>" +
                $" · CNAS consultée {solde.DerniereSync?.ToString("dd/MM/yyyy HH:mm") ?? "jamais"} · double-clic ou Entrée : détail par facture";
            gridView1.RefreshData();
            gridView1.FitColumns();
        }
        catch (Exception ex)
        {
            ex.Log();
            if (!IsDisposed) _solde.Text = "Suivi des paiements CNAS indisponible.";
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
        if (gridView1.GetRow(e.RowHandle) is not BordereauDto row)
            return;

        if (e.Column.FieldName is "Etape" or "Rejets" or "NonPaye" && row.Num is not null && _suivi.TryGetValue(row.Num, out var s))
        {
            if (s.MontantRejete > 0)
            {
                e.Appearance.BackColor = Color.FromArgb(255, 235, 235);
                e.Appearance.ForeColor = Color.Crimson;
            }
            else if (s.Etape == EtapeBordereau.Paye)
            {
                e.Appearance.ForeColor = Color.SeaGreen;
            }
            else if (s.Etape == EtapeBordereau.EnPaiement)
            {
                e.Appearance.ForeColor = Color.SteelBlue;
            }
            return;
        }

        if (!row.PaiementSuivi && !(row.Virment > 0))
        {
            if (e.Column.FieldName == "StatutRejet")
                e.Appearance.ForeColor = Color.Gray;
        }
        else if (row.Virment == 0)
        {
            if (e.Column.FieldName == "StatutRejet")
            {
                e.Appearance.BackColor = Color.FromArgb(255, 224, 178);
                e.Appearance.ForeColor = Color.FromArgb(194, 65, 12);
            }
        }
        else if (row.MontantRejete > 0)
        {
            if (e.Column.FieldName is "MontantRejete" or "TauxRejet" or "StatutRejet")
            {
                e.Appearance.BackColor = Color.FromArgb(255, 235, 235);
                e.Appearance.ForeColor = Color.Crimson;
            }
        }
        else
        {
            if (e.Column.FieldName == "StatutRejet")
            {
                e.Appearance.BackColor = Color.FromArgb(235, 255, 235);
                e.Appearance.ForeColor = Color.SeaGreen;
            }
        }
    }
}
