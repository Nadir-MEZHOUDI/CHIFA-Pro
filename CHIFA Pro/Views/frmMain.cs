using DevExpress.XtraTab;
using DevExpress.XtraTab.ViewInfo;

namespace CHIFA.Pro.Views;

public partial class FrmMain : XtraForm
{
    private static FrmMain? _instance;
    public static FrmMain Instance => _instance ??= (Application.OpenForms[nameof(FrmMain)] as FrmMain)!;

    internal AppUpdater Updater { get; }

    public FrmMain()
    {
        _instance = this;
        InitializeComponent();
        if (Icon.ExtractAssociatedIcon(Environment.ProcessPath!) is { } appIcon)
        {
            IconOptions.Icon = appIcon;
            Icon = appIcon;
            Notification.Icon = appIcon;
        }
        Updater = new AppUpdater(this, components!,progressBar, statusStrip1, ShowNotification);
        SetStatisticsAccordionImages();
        _loginImage = accLogin.ImageOptions.Image;
        WatchLicense();
        StartMobileAgent();

        AccessGuard.Changed += ApplyAccess;
        FormClosed += (_, _) => AccessGuard.Changed -= ApplyAccess;
        ApplyAccess();
        ChangeTitle();
        TidyMenuGroups();

        // The WinForms status bar is not skinned: with a dark palette its text turns light on its light background.
        statusStrip1.BackColor = Color.FromArgb(243, 243, 243);
        statusStrip1.ForeColor = Color.Black;

        foreach (var item in new ToolStripItem[] { toolStripStatusLabel7, txtIP, toolStripStatusLabel2, txtDatabase })
            item.Visible = false;
    }

    /// <summary>
    /// Groups and items share one explicit font so « STATISTIQUES » fits on one line (the skins draw items with
    /// their own smaller font, not the app's default), and the groups start folded:
    /// hiding an item of a group (Licence, Sécurité) unfolds it otherwise.
    /// </summary>
    private void TidyMenuGroups()
    {
        var font = new Font("Segoe UI", 8.25F);
        var appearances = accordionControl1.Appearance;
        foreach (var appearance in new[] { appearances.Group.Normal, appearances.Group.Hovered, appearances.Group.Pressed,
                     appearances.Item.Normal, appearances.Item.Hovered, appearances.Item.Pressed })
        {
            appearance.Font = font;
            appearance.Options.UseFont = true;
        }

        foreach (var group in new[] { accStatistics, accReferentiels, accAdministration })
            group.Expanded = false;
    }

    /// <summary>« CONNEXION ADMIN » image from the Designer; logged in, the item shows an open lock instead.</summary>
    private readonly Image? _loginImage;

    private static readonly Lazy<Image?> _logoutImage = new(() =>
        typeof(FrmMain).Assembly.GetManifestResourceStream("CHIFA.Pro.Assets.Unlock_32x32.png") is { } s ? System.Drawing.Image.FromStream(s) : null);

    private void accLogin_Click(object sender, EventArgs e)
    {
        if (AccessGuard.IsAdmin)
        {
            AccessGuard.Logout();
            return;
        }

        using var form = new LoginForm();
        form.ShowDialog(this);
    }

    /// <summary>« Sécurité »: chooses what is hidden while the administrator is logged out.</summary>
    private void accSecurity_Click(object sender, EventArgs e)
    {
        if (!AccessGuard.IsAdmin) return;
        using var form = new SecurityForm();
        form.ShowDialog(this);
    }

    private void accLicence_Click(object sender, EventArgs e)
    {
        if (!AccessGuard.IsAdmin) return;
        LicenseGate.ShowDialog(this);
        ChangeTitle();
    }

    /// <summary>« Application mobile »: link phones, and answer them while SmartCHIFA is open. Administrator only.</summary>
    private void accMobile_Click(object sender, EventArgs e)
    {
        if (!AccessGuard.IsAdmin) return;
        using var form = new Mobile.MobileLinkForm();
        form.ShowDialog(this);
    }

    private void ApplyAccess()
    {
        var admin = AccessGuard.IsAdmin;
        accLogin.Text = admin ? "Déconnexion" : "Connexion admin";
        accLogin.ImageOptions.Image = admin
            ? _logoutImage.Value ?? _loginImage
            : _loginImage;
        accSecurity.Visible = admin;

        accStatistics.Visible = !AccessGuard.IsHidden(ProtectedItem.Statistics);
        accBordereaux.Visible = !AccessGuard.IsHidden(ProtectedItem.Bordereaux);
        accMobile.Visible = admin;
        accLicence.Visible = LicenseGate.IsEnabled && admin;

        CloseHiddenTabs();
    }

    private void CloseHiddenTabs()
    {
        var hidden = tabContainer.TabPages
            .Where(page => page.Controls.OfType<Control>()
                .Any(c => AccessGuard.ItemFor(c.GetType()) is { } item && AccessGuard.IsHidden(item)))
            .ToList();
        if (hidden.Count == 0) return;

        if (hidden.Contains(tabContainer.SelectedTabPage))
            this.NavigateTo<HomeUc>();
        foreach (var page in hidden)
            tabContainer.TabPages.Remove(page, true);
    }

    /// <summary>Answers the phones while SmartCHIFA is open.</summary>
    private void StartMobileAgent()
    {
        Mobile.MobileLink.StartAgent();
        FormClosed += async (_, _) => await Mobile.MobileLink.ShutdownAsync();
    }

    private void WatchLicense()
    {
        if (!LicenseGate.IsEnabled) return;

        // A background check-in may bring a renewal (new end date) or a revocation.
        LicenseGate.Changed += LicenseGate_Changed;
        FormClosed += (_, _) => LicenseGate.Changed -= LicenseGate_Changed;
    }

    private void LicenseGate_Changed()
    {
        if (IsDisposed || !IsHandleCreated) return;
        BeginInvoke(() =>
        {
            ChangeTitle();
            LicenseGate.HandleBackgroundResult(this);
        });
    }

    public static Image Image(int index)
    {
        try
        {
            var inst = _instance ?? (Application.OpenForms[nameof(FrmMain)] as FrmMain);
            if (inst?.AppImages?.ImageSource?.Images != null && index >= 0 && index < inst.AppImages.ImageSource.Images.Count)
                return inst.AppImages.ImageSource.Images[index];
        }
        catch { }
        return new Bitmap(16, 16);
    }



    private void accPsychotropes_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<PsychotropesUc>();
    }

    private void accSpecialists_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<SpecialitesUc>();
    }

    private void accAssures_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<AssuresUc>();
    }

    private void accBordereaux_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<BordereauxUc>();
    }

    private void accCenters_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<CentersUc>();
    }

    private void accCM_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<ControlMedicalUc>();
    }

    private void accRachat_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<RachatAnticipeUc>();
    }

    private void accChroniques_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<PrevisionChroniquesUc>();
    }

    private void accFactures_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<TraitSpecUc>();
    }

    private void accLastFactures_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<FacturesUc>();
    }

    private void accLN_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<ListNoirUc>();
    }

    private void accMedicaments_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<NomenclaturUc>();
    }

    private void accOfficine_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<OfficineUc>();
    }

    private void accordionControlElement2_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<FormesUc>();
    }

    private void accParametres_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<ParametersUc>();
    }

    private void NavigateToStatistics(object sender, StatisticsSection section)
    {
        sender.NavigateTo<StatisticsUc>(statistics => statistics.SelectSection(section));
    }

    private void SetStatisticsAccordionImages()
    {
        var resources = new System.ComponentModel.ComponentResourceManager(typeof(StatisticsUc));

        accStatisticsBordereaux.ImageOptions.Image = (Image)resources.GetObject("tabBordereauxTable.ImageOptions.Image")!;
        accStatisticsYearly.ImageOptions.Image = (Image)resources.GetObject("tabYearlyTable.ImageOptions.Image")!;
        accStatisticsMonthly.ImageOptions.Image = (Image)resources.GetObject("tabMonthlyTable.ImageOptions.Image")!;
        accStatisticsWeekly.ImageOptions.Image = (Image)resources.GetObject("tabWeeklyTable.ImageOptions.Image")!;
        accStatisticsDaily.ImageOptions.Image = (Image)resources.GetObject("tabDailyTable.ImageOptions.Image")!;
        accStatisticsProducts.ImageOptions.Image = (Image)resources.GetObject("tabProductTable.ImageOptions.Image")!;
        accStatisticsClients.ImageOptions.Image = (Image)resources.GetObject("tabClientsTable.ImageOptions.Image")!;
        accDahsboard.ImageOptions.Image = (Image)resources.GetObject("btnChart.ImageOptions.LargeImage")!;
    }

    private void accStatisticsBordereaux_Click(object sender, EventArgs e)
    {
        NavigateToStatistics(sender, StatisticsSection.Bordereaux);
    }

    private void accStatisticsYearly_Click(object sender, EventArgs e)
    {
        NavigateToStatistics(sender, StatisticsSection.Yearly);
    }

    private void accStatisticsMonthly_Click(object sender, EventArgs e)
    {
        NavigateToStatistics(sender, StatisticsSection.Monthly);
    }

    private void accStatisticsWeekly_Click(object sender, EventArgs e)
    {
        NavigateToStatistics(sender, StatisticsSection.Weekly);
    }

    private void accStatisticsDaily_Click(object sender, EventArgs e)
    {
        NavigateToStatistics(sender, StatisticsSection.Daily);
    }

    private void accStatisticsProducts_Click(object sender, EventArgs e)
    {
        NavigateToStatistics(sender, StatisticsSection.Products);
    }

    private void accStatisticsClients_Click(object sender, EventArgs e)
    {
        NavigateToStatistics(sender, StatisticsSection.Clients);
    }

    private void accUsers_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<UsersUc>();
    }

    private void acHome_Click(object sender, EventArgs e)
    {
        sender.NavigateTo<HomeUc>();
    }

    private void ChangeTitle()
    {
        var license = LicenseGate.TitleText();
        Text =
            $@"SmartCHIFA [V : {Application.ProductVersion.Split("+")[0]}] " +
            (license is null ? string.Empty : $" [Licence : {license}]");
    }

    private async void frmMain_Load(object sender, EventArgs e)
    {
        try
        {
            if (!await EnsureDatabaseConnectionAsync())
                return;

            if (Environment.GetCommandLineArgs().Contains("minimized"))
            {
                _ = MinimizeApp();//to hide it only
            }

            this.NavigateTo<HomeUc>();
            await Task.Yield();
            await Task.Delay(500);
            _ = LoadServerInfo();
            _ = Updater.UpdateNowAsync();
            Updater.StartHourlyCheck();
            await UpdateMobileServiceAsync();
        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }

    /// <summary>
    /// After a SmartCHIFA update the Windows service still runs the previous agent, and keeps answering the
    /// phones with it. Only an administrator may replace it, so Windows asks once per update.
    /// </summary>
    private async Task UpdateMobileServiceAsync()
    {
        // The service query and the DLL version reads stay off the UI thread while the dashboard paints.
        if (!Mobile.MobileLink.IsLinked || await Task.Run(() => Mobile.AgentService.State) != Mobile.AgentServiceState.Outdated)
            return;

        var answer = XtraMessageBox.Show(this,
            "SmartCHIFA a été mis à jour. Le service qui répond aux téléphones doit l'être aussi." + Environment.NewLine +
            "Windows va vous demander l'autorisation.",
            "Application mobile", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
        if (answer != DialogResult.OK)
            return;

        try
        {
            await Mobile.AgentService.InstallAsync();
        }
        catch (Mobile.MobileLinkException ex)
        {
            XtraMessageBox.Show(this, ex.Message + Environment.NewLine + "Vous pourrez le faire depuis « Application mobile ».",
                "Application mobile", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private async Task<bool> EnsureDatabaseConnectionAsync()
    {
        // Program.Main has just connected: a third connection before the first screen only delays it.
        if (DbChecker.IsConnected || await DbChecker.CheckDbConnectionAsync())
            return true;

        using var dialog = new ConnectionForm();
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return false;

        return await DbChecker.CheckDbConnectionAsync();
    }

    private async Task LoadServerInfo()
    {
        try
        {
            txtServer.Text = ChifaDb.Server;

            var officine = await ChifaService.Instance.GetFirstOfficineAsync();
            txtCodePs.Text = officine?.CodePs ?? "";
            txtPharmacie.Text = officine?.Nom + @" " + officine?.Prenom;

        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }

    private void TabContainer_CloseButtonClick(object sender, EventArgs e)
    {
        try
        {
            var index = tabContainer.SelectedTabPageIndex;
            if (((ClosePageButtonEventArgs)e).Page is not XtraTabPage page ||
                page.Controls.OfType<HomeUc>().Any() ||
                page.Text.Contains("ACCUEIL", StringComparison.InvariantCultureIgnoreCase) ||
                page.Text.Contains("Home", StringComparison.InvariantCultureIgnoreCase))
                return;

            tabContainer.SelectedTabPageIndex = index > 1 ? index - 1 : index + 1;
            tabContainer.TabPages.Remove(page, true);
        }
        catch (Exception ex)
        {
            ex.Log();
        }

    }


    #region Bring Single Instance To Front

    protected override void WndProc(ref Message m)
    {
        try
        {
            if (m.Msg == SingleInstance.WM_SHOWFIRSTINSTANCE)
            {
                Show();

                Notification.Visible = false;

                if (WindowState == FormWindowState.Minimized)
                    WindowState = FormWindowState.Maximized;

                Activate();
            }
        }
        catch (Exception)
        {
            //ignore
        }

        base.WndProc(ref m);
    }

    #endregion

    private void timer_Tick(object sender, EventArgs e)
    {
        var now = DateTime.Now.ToString("dddd d MMMM yyyy · HH:mm:ss");
        txtSpring.Text = char.ToUpper(now[0]) + now[1..];
    }

    private async void FrmMain_FormClosing(object sender, FormClosingEventArgs e)
    {
        try
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                switch (CloseAppForm.Ask(this))
                {
                    case CloseChoice.Minimize:
                        await MinimizeApp();
                        break;
                    case CloseChoice.Exit:
                        Application.Exit();
                        break;
                }
            }
            else
            {
                Notification.Visible = false;
            }
        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }

    private async Task MinimizeApp()
    {
        Hide();
        Notification.Visible = true;
        await ShowNotification("Application réduite dans la zone de notification.");
    }

    private void Notification_MouseDoubleClick(object sender, MouseEventArgs e) => RestoreFromTray();

    private void menuOpen_Click(object sender, EventArgs e) => RestoreFromTray();

    private void RestoreFromTray()
    {
        try
        {
            Show();
            WindowState = FormWindowState.Maximized;
            Notification.Visible = false;
        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }

    public async Task ShowBordereauxNotifications()
    {
        try
        {
            foreach (var message in await Task.Run(BordereauAlerts.GetMessagesAsync))
                await ShowNotification(message, ToolTipIcon.Warning);
        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }

    private async Task ShowNotification(string message, string text, ToolTipIcon icon = ToolTipIcon.Info)
    {
        Notification.ShowBalloonTip(5, message, text, icon);
        await Task.Yield();
        await Task.Delay(200);
    }


    private async Task ShowNotification(string message, ToolTipIcon icon = ToolTipIcon.Info)
    {
        await ShowNotification(message, "SmartCHIFA", icon);
    }


    private void menuExit_Click(object sender, EventArgs e)
    {
        Application.Exit();
    }

    private void accDahsboard_Click(object sender, EventArgs e)
    {
        NavigateToStatistics(sender,StatisticsSection.Dashboard);
    }
}
