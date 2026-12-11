global using System.Diagnostics;
global using System.Globalization;
global using System.IO;
global using System.Linq.Expressions;
global using System.Reflection;
global using System.Runtime.InteropServices;

global using CHIFA.Pro.Helpers;
global using CHIFA.Pro.Views;

global using DataModel;

global using DevExpress.XtraEditors;
global using DevExpress.XtraGrid.Views.Base;

global using LinqToDB;
global using Serilog;

using DevExpress.LookAndFeel;

namespace CHIFA.Pro;
internal static partial class Program
{
    private static TelemetrySession? _telemetry;
    internal static TelemetrySession? Telemetry => _telemetry; 

    [STAThread]
    private static void Main()
    {
        try
        {
            if (SingleInstance.AppIsRunning()) return;

            Log.Logger = new LoggerConfiguration()
                .Enrich.FromLogContext()
#if DEBUG
                .WriteTo.Debug()
#endif
                .WriteTo.File("../logs/log.txt", rollingInterval: RollingInterval.Day,
                    fileSizeLimitBytes: 10 * 1024 * 1024, rollOnFileSizeLimit: true, retainedFileCountLimit: 20)
                .CreateLogger();
            RenameMigration.CopySettings();

            SetExceptionHandling();
            SetTelemetry();

            // Velopack replaces the exe at the same path: without this, Explorer keeps the previous version's
            // taskbar icon (the generic one, before Icon.ico had small sizes) until the user signs out.
            Velopack.VelopackApp.Build()
                .OnAfterInstallFastCallback(_ => RefreshShellIcons())
                .OnAfterUpdateFastCallback(_ => RefreshShellIcons())
                .Run();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            SetCulture();
            SetLookAndFeel();
            if (RenameMigration.HandOverToNewInstall()) return;

            ChifaDb.ConString = DatabaseDefaults.ForDesktop(ChifaDb.ConString);
            if (!DbChecker.EnsureConnectedAtStartup()) return;
            if (!LicenseGate.EnsureLicensed()) return;

            RenameMigration.CleanUpOldInstallInBackground();
            DesktopPaiements.Start();
            Application.Run(new FrmMain());
        }
        catch (Exception ex)
        {
            try
            {
                ex.Log();
            }
            catch
            {
                MessageBox.Show(ex.Message, "Erreur fatale", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            DesktopPaiements.Stop();
            LicenseGate.Dispose();
            DisposeTelemetry();
            Log.CloseAndFlush();
        }
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    /// <summary>SHCNE_ASSOCCHANGED: Explorer drops its cached icons and reads them again from the files.</summary>
    private static void RefreshShellIcons() => SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);

    private static void SetTelemetry()
    {
        try
        {
            _telemetry = TelemetryFactory.Create(options =>
            {
                options.Application = "chifa-pro";
#if DEBUG
                options.Endpoint = "http://localhost:5000";
#else
                options.Endpoint = "https://telemetry.smartappdz.org";
#endif
                options.Version = Application.ProductVersion.Split("+")[0];
            });

            TelemetryExceptionHooks.AttachProcessWide(_telemetry);
            _telemetry.TrackAppStarted();

            Application.ApplicationExit += (_, _) =>
            {
                _telemetry.TrackAppClosed();
                DisposeTelemetry();
            };
        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }

    private static void DisposeTelemetry()
    {
        if (_telemetry is null) return;
        try
        {
            _telemetry.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            ex.Log();
        }
        finally
        {
            _telemetry = null;
        }
    }

    private static void SetExceptionHandling()
    {
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        Application.ThreadException += ThreadException_Handler;
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error(e.Exception, "Unobserved task exception");
            e.SetObserved();
        };
    }

    private static void ThreadException_Handler(object sender, ThreadExceptionEventArgs e)
    {
        // Application.ThreadException is NOT covered by TelemetryExceptionHooks.AttachProcessWide,
        // so ex.Log() must report to telemetry (reportToTelemetry: true via default).
        e.Exception.Log();
    }

    /// <summary>
    /// DevExpress Style by default; the skin and palette picked in Paramètres or the title bar are kept for the next start.
    /// No form may hold a DefaultLookAndFeel component: it replaces UserLookAndFeel.Default with a fresh "Basic" one.
    /// </summary>
    private static void SetLookAndFeel()
    {
        WindowsFormsSettings.DefaultFont = new Font("Segoe UI", 10F);
        DevExpress.XtraGrid.Localization.GridLocalizer.Active = new FrenchGridLocalizer();
        DevExpress.XtraEditors.Controls.Localizer.Active = new FrenchEditorsLocalizer();
        var settings = Helpers.Settings.AppSettings.Default;
        if (!settings.SkinMigrated)
        {
            if (settings.Skin == "WXI")
            {
                settings.Skin = Helpers.Settings.AppSettings.DefaultSkin;
                settings.SkinPalette = "";
            }
            settings.SkinMigrated = true;
            settings.Save();
        }

        var skin = string.IsNullOrWhiteSpace(settings.Skin) ? Helpers.Settings.AppSettings.DefaultSkin : settings.Skin;
        try
        {
            if (settings.SkinPalette.Length > 0)
                UserLookAndFeel.Default.SetSkinStyle(skin, settings.SkinPalette);
            else
                UserLookAndFeel.Default.SetSkinStyle(skin);
        }
        catch (Exception ex)
        {
            ex.Log();
            UserLookAndFeel.Default.SetSkinStyle(SkinStyle.DevExpress);
        }

        UserLookAndFeel.Default.StyleChanged += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(UserLookAndFeel.Default.SkinName)) return;
            settings.Skin = UserLookAndFeel.Default.SkinName;
            settings.SkinPalette = UserLookAndFeel.Default.ActiveSvgPaletteName ?? "";
            settings.Save();
        };
    }

    private static void SetCulture()
    {
        CultureInfo frCulture = new("fr-FR");
        Thread.CurrentThread.CurrentCulture = frCulture;
        Thread.CurrentThread.CurrentUICulture = frCulture;
    }

    private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        var ex = (Exception)e.ExceptionObject;
        // AppDomain.UnhandledException IS covered by TelemetryExceptionHooks.AttachProcessWide -> avoid double-report.
        ex.Log(reportToTelemetry: false);
        if (ex is Npgsql.NpgsqlException)
            MessageBox.Show(@"Impossible de se connecter à la base de données. Vérifiez votre serveur.", @"Erreur de connexion", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
