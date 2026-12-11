using Microsoft.Win32;
using Velopack;
using Velopack.Windows;

namespace CHIFA.Pro.Helpers;

/// <summary>
/// CHIFA.Pro becomes SmartCHIFA in two steps, both shipped in the same build:
/// 1. In the old install (Velopack id CHIFA.Pro, fed by the chifa-pro container), the app installs SmartCHIFA
///    from its own feed and hands over to it.
/// 2. In the new install (id SmartCHIFA), the app removes what is left of CHIFA.Pro.
/// </summary>
internal static class RenameMigration
{
    private const string OldId = "CHIFA.Pro";
    private const string NewId = "SmartCHIFA";
    private const string FeedRoot = "https://nadirsmartapp.blob.core.windows.net";
    private const string NewSetupUrl = FeedRoot + "/smartchifa/SmartCHIFA-win-Setup.exe";
    private const string OldSettingsKey = @"SOFTWARE\CHIFA.Pro";
    private const string NewSettingsKey = @"SOFTWARE\SmartCHIFA";
    private const string RunKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
    private const string OldUninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\CHIFA.Pro";

    private static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    private static readonly string OldRoot = Path.Combine(LocalAppData, OldId);
    private static readonly string NewExe = Path.Combine(LocalAppData, NewId, "current", "SmartCHIFA.exe");

    private static readonly Lazy<string?> InstalledId = new(() =>
    {
        try
        {
            var mgr = new UpdateManager(FeedRoot);
            return mgr.IsInstalled ? mgr.AppId : null;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Velopack install not identified");
            return null;
        }
    });

    private static bool IsOldInstall => InstalledId.Value == OldId;

    public static string UpdateFeedUrl => $"{FeedRoot}/{(IsOldInstall ? "chifa-pro" : "smartchifa")}";

    /// <summary>Settings live under HKCU\SOFTWARE\{assembly name}, which was CHIFA.Pro. Must run before AppSettings is read.</summary>
    public static void CopySettings()
    {
        try
        {
            using var old = Registry.CurrentUser.OpenSubKey(OldSettingsKey);
            if (old is null) return;
            using (var existing = Registry.CurrentUser.OpenSubKey(NewSettingsKey))
                if (existing is not null) return;

            using var target = Registry.CurrentUser.CreateSubKey(NewSettingsKey);
            CopyKey(old, target);
            Log.Information("Settings copied from {Old} to {New}", OldSettingsKey, NewSettingsKey);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Settings not copied to {Key}", NewSettingsKey);
        }
    }

    /// <summary>
    /// Step 1, in the CHIFA.Pro install: installs SmartCHIFA and starts it. True when this process must exit;
    /// false keeps CHIFA.Pro running (offline, setup failed...) and the next start tries again.
    /// </summary>
    public static bool HandOverToNewInstall()
    {
        if (!IsOldInstall) return false;

        var exe = Environment.ProcessPath!;
        // The bridge package renamed the exe: shortcuts to current\CHIFA.Pro.exe are broken until SmartCHIFA takes over.
        RepointShortcuts(target => IsUnder(target, OldRoot) && !File.Exists(target), exe, aumid: null);
        FixStartupEntry(exe);

        if (!File.Exists(NewExe))
        {
            DevExpress.XtraSplashScreen.SplashScreenManager.ShowDefaultWaitForm("SmartCHIFA", "Installation de la nouvelle version…");
            try
            {
                Task.Run(InstallNewAsync).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "SmartCHIFA not installed, CHIFA.Pro keeps running");
                return false;
            }
            finally
            {
                DevExpress.XtraSplashScreen.SplashScreenManager.CloseDefaultWaitForm();
            }
        }

        if (!File.Exists(NewExe))
        {
            Log.Warning("SmartCHIFA setup finished without {Exe}", NewExe);
            return false;
        }

        // Setup may already have started SmartCHIFA, which then found our mutex and quit: start it again without it.
        SingleInstance.Release();
        Process.Start(new ProcessStartInfo(NewExe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(NewExe) });
        Log.Information("Handed over to SmartCHIFA");
        return true;
    }

    /// <summary>Step 2, in the SmartCHIFA install: removes the CHIFA.Pro install. What fails is retried at the next start.</summary>
    public static void CleanUpOldInstallInBackground()
    {
        if (InstalledId.Value != NewId) return;
        Task.Run(() =>
        {
            try
            {
                CleanUpOldInstall();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "CHIFA.Pro cleanup incomplete, retried at the next start");
            }
        });
    }

    private static void CleanUpOldInstall()
    {
        // The settings key goes last: once it is gone, the migration is over on this PC.
        using (var settings = Registry.CurrentUser.OpenSubKey(OldSettingsKey))
            if (settings is null && !Directory.Exists(OldRoot)) return;

        var exe = Environment.ProcessPath!;
        RepointShortcuts(target => IsUnder(target, OldRoot), exe, aumid: $"velopack.{NewId}");
        FixStartupEntry(exe);

        Registry.CurrentUser.DeleteSubKeyTree(OldUninstallKey, throwOnMissingSubKey: false);
        if (Directory.Exists(OldRoot))
        {
            Directory.Delete(OldRoot, recursive: true);
            Log.Information("CHIFA.Pro install removed from {Folder}", OldRoot);
        }
        Registry.CurrentUser.DeleteSubKeyTree(OldSettingsKey, throwOnMissingSubKey: false);
    }

    private static async Task InstallNewAsync()
    {
        var setup = Path.Combine(Path.GetTempPath(), "SmartCHIFA-win-Setup.exe");
        using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
        await using (var source = await http.GetStreamAsync(NewSetupUrl))
        await using (var file = File.Create(setup))
            await source.CopyToAsync(file);

        using var process = Process.Start(new ProcessStartInfo(setup, "--silent") { UseShellExecute = false })!;
        await process.WaitForExitAsync();
        TryDelete(setup);
        if (process.ExitCode != 0)
            throw new InvalidOperationException($"SmartCHIFA setup exited with code {process.ExitCode}");
    }

    private static void RepointShortcuts(Func<string, bool> isOld, string exe, string? aumid)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string[] folders =
        [
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.Startup),
            Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar")
        ];
        var taskbar = folders[^1];
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };

        foreach (var folder in folders.Where(Directory.Exists))
        foreach (var lnk in Directory.EnumerateFiles(folder, "*.lnk", options))
        {
            try
            {
                using var link = new ShellLink(lnk);
                if (string.IsNullOrEmpty(link.Target) || !isOld(link.Target)) continue;

                // SmartCHIFA's setup already put its own shortcut next to this one. Pins are kept: deleting one unpins it.
                var folderOfLink = Path.GetDirectoryName(lnk)!;
                if (!IsUnder(folderOfLink, taskbar) &&
                    Directory.EnumerateFiles(folderOfLink, "*.lnk").Any(other => other != lnk && SameFile(TargetOf(other), exe)))
                {
                    File.Delete(lnk);
                    Log.Information("Duplicate shortcut {Link} removed", lnk);
                    continue;
                }

                link.Target = exe;
                link.WorkingDirectory = Path.GetDirectoryName(exe)!;
                link.IconPath = exe;
                link.IconIndex = 0;
                if (aumid is not null) link.SetAppUserModelId(aumid);
                link.Save();
                Log.Information("Shortcut {Link} now opens {Exe}", lnk, exe);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Shortcut {Link} not updated", lnk);
            }
        }
    }

    /// <summary>"Lancer au démarrage" wrote the exe path under the assembly name: CHIFA.Pro before, SmartCHIFA now.</summary>
    private static void FixStartupEntry(string exe)
    {
        try
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (run is null) return;
            var stale = run.GetValue(OldId) is not null ||
                        run.GetValue(NewId) is string command && !command.Contains(exe, StringComparison.OrdinalIgnoreCase);
            if (!stale) return;

            run.DeleteValue(OldId, throwOnMissingValue: false);
            AppStartup.AddApplicationToStartup();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Startup entry not updated");
        }
    }

    private static void CopyKey(RegistryKey from, RegistryKey to)
    {
        foreach (var name in from.GetValueNames())
            to.SetValue(name, from.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)!, from.GetValueKind(name));
        foreach (var name in from.GetSubKeyNames())
        {
            using var source = from.OpenSubKey(name)!;
            using var target = to.CreateSubKey(name);
            CopyKey(source, target);
        }
    }

    private static string? TargetOf(string lnk)
    {
        try
        {
            using var link = new ShellLink(lnk);
            return link.Target;
        }
        catch
        {
            return null;
        }
    }

    private static bool IsUnder(string path, string folder) =>
        Path.GetFullPath(path).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase);

    private static bool SameFile(string? a, string b) =>
        !string.IsNullOrEmpty(a) && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "{File} not deleted", file);
        }
    }
}
