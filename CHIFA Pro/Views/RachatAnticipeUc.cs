using DevExpress.Utils;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;

namespace CHIFA.Pro.Views;

/// <summary>Medicines sold again before the previous treatment ended: factures CNAS / CASNOS are likely to reject.</summary>
public class RachatAnticipeUc : XtraUserControl, INavigable
{
    private static readonly (string Text, int Months)[] Periods = [("1 mois", 1), ("3 mois", 3), ("6 mois", 6), ("12 mois", 12)];

    private readonly GridControl _grid = new() { Dock = DockStyle.Fill };
    private readonly GridView _view;
    private readonly BarEditItem _period = new() { Caption = "Ventes des derniers : ", EditWidth = 110, RibbonStyle = RibbonItemStyles.Large };
    private readonly BarCheckItem _openOnly = new() { Caption = "Bordereaux non envoyés seulement", RibbonStyle = RibbonItemStyles.Large };
    private readonly BarStaticItem _summary = new();
    private List<EarlyRefillDto> _rows = [];

    public string Caption { get; } = "Rachat anticipé";
    public Image Image => FrmMain.Image(10);

    public RachatAnticipeUc()
    {
        _view = new GridView(_grid);
        _grid.MainView = _view;
        _view.SetOptions();
        _view.OptionsView.ColumnAutoWidth = false;
        _view.HorzScrollVisibility = ScrollVisibility.Auto;
        _view.RowCellStyle += View_RowCellStyle;
        _view.ShowWhenEmpty("Aucun rachat anticipé à vérifier sur cette période.");

        var resources = new System.ComponentModel.ComponentResourceManager(typeof(RachatAnticipeUc));
        var periodEdit = new RepositoryItemComboBox { TextEditStyle = TextEditStyles.DisableTextEditor };
        periodEdit.Items.AddRange(Periods.Select(p => p.Text).ToArray());
        _period.Edit = periodEdit;
        _period.EditValue = Periods[1].Text;
        _period.EditValueChanged += async (_, _) => await ReloadAsync();

        _openOnly.ImageOptions.LargeImage = (Image)resources.GetObject("chkOpenOnly.LargeImage")!;
        _openOnly.CheckedChanged += (_, _) => Bind();

        var refresh = new BarButtonItem { Caption = "Actualiser", RibbonStyle = RibbonItemStyles.Large };
        refresh.ImageOptions.Image = (Image)resources.GetObject("btnRefresh.Image")!;
        refresh.ImageOptions.LargeImage = (Image)resources.GetObject("btnRefresh.LargeImage")!;
        refresh.ItemClick += async (_, _) => await ReloadAsync();

        var export = new BarButtonItem { Caption = "Exporter", RibbonStyle = RibbonItemStyles.Large };
        export.ImageOptions.LargeImage = (Image)resources.GetObject("btnExport.LargeImage")!;
        export.ItemClick += (_, _) => _grid.Export("Exporter les rachats anticipés", $"Rachats_Anticipes_{DateTime.Today:yyyyMMdd}");

        var ribbon = new RibbonControl
        {
            AllowMinimizeRibbon = false,
            AutoSizeItems = true,
            DrawGroupCaptions = DefaultBoolean.False,
            DrawGroupsBorderMode = DefaultBoolean.False,
            ShowApplicationButton = DefaultBoolean.False,
            ShowPageHeadersInFormCaption = DefaultBoolean.False,
            ShowPageHeadersMode = ShowPageHeadersMode.Hide,
            ShowQatLocationSelector = false,
            ShowToolbarCustomizeItem = false,
            ToolbarLocation = RibbonQuickAccessToolbarLocation.Hidden
        };
        ribbon.OptionsPageCategories.ShowCaptions = false;
        ribbon.OptionsTouch.ShowTouchUISelectorInSearchMenu = false;
        ribbon.Toolbar.ShowCustomizeItem = false;
        ribbon.RepositoryItems.Add(periodEdit);
        ribbon.Items.AddRange([refresh, _period, _openOnly, export, _summary]);
        var page = new RibbonPage();
        page.Groups.AddRange([Group(refresh, _period, _openOnly), Group(export), Group(_summary)]);
        ribbon.Pages.Add(page);
        ribbon.HideEmptyHeader();
        _grid.MenuManager = ribbon;

        Controls.Add(_grid);
        Controls.Add(ribbon);

        Load += async (_, _) => await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        var months = Periods.FirstOrDefault(p => p.Text == _period.EditValue as string, Periods[1]).Months;
        var from = DateTime.Today.AddMonths(-months);
        await _view.LoadDataAsync<EarlyRefillDto>(async ct =>
        {
            _rows = await EarlyRefillService.Instance.GetEarlyRefillsAsync(from, ct);
            return Filtered();
        });
        ShowSummary();
    }

    private void Bind()
    {
        _grid.DataSource = Filtered();
        ShowSummary();
    }

    private static RibbonPageGroup Group(params BarItem[] items)
    {
        var group = new RibbonPageGroup();
        foreach (var item in items) group.ItemLinks.Add(item);
        return group;
    }

    private List<EarlyRefillDto> Filtered() => _openOnly.Checked ? _rows.Where(r => r.BordereauOuvert).ToList() : _rows;

    private void ShowSummary()
    {
        var rows = Filtered();
        _summary.Caption = $"{rows.Select(r => r.NumFact).Distinct().Count():N0} factures à vérifier · " +
                        $"{rows.Count(r => r.BordereauOuvert):N0} lignes encore corrigeables · {rows.Sum(r => r.Montant ?? 0m):N2} DA";
    }

    private void View_RowCellStyle(object sender, RowCellStyleEventArgs e)
    {
        if (_view.GetRow(e.RowHandle) is not EarlyRefillDto row) return;

        if (e.Column.FieldName == nameof(EarlyRefillDto.JoursAvance))
        {
            e.Appearance.ForeColor = Color.Crimson;
            e.Appearance.FontStyleDelta = FontStyle.Bold;
        }

        if (row.BordereauOuvert)
            e.Appearance.BackColor = Color.FromArgb(255, 240, 235);
    }
}
