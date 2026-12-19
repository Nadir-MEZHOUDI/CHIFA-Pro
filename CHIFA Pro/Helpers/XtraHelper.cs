using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;

using DevExpress.XtraBars;
using DevExpress.XtraBars.Alerter;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraGrid.Views.Grid.ViewInfo;

using Npgsql;

namespace CHIFA.Pro.Helpers;

public static class XtraHelper
{
    /// <summary>One load per grid: starting a new one cancels the query of the previous one.</summary>
    private static readonly ConditionalWeakTable<GridView, ReloadCancellation> GridLoads = new();

    private static readonly ConditionalWeakTable<GridView, ReloadCancellation> FocusMoves = new();
    private static readonly TimeSpan FocusSettleDelay = TimeSpan.FromMilliseconds(200);

    /// <summary>
    /// Runs <paramref name="action"/> once the focused row stops moving: holding an arrow key
    /// sends one query for the row it stops on, not one per row it passes.
    /// </summary>
    public static async Task WhenFocusSettlesAsync(this GridView gridView, Func<Task> action)
    {
        var token = FocusMoves.GetValue(gridView, _ => new ReloadCancellation()).Next();
        try
        {
            await Task.Delay(FocusSettleDelay, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        // The page may have closed during the delay: its views then have no GridControl.
        if (!CanUseControl(gridView.GridControl)) return;

        await action();
    }

    public static Task LoadDataAsync<T>(this GridView gridView, Func<ValueTask<IEnumerable<T>>> func,
        CancellationToken cancellationToken = default)
        => LoadDataAsync(gridView, _ => func(), cancellationToken);

    public static async Task LoadDataAsync<T>(this GridView gridView, Func<CancellationToken, ValueTask<IEnumerable<T>>> func,
        CancellationToken cancellationToken = default)
    {
        var gridControl = gridView.GridControl;
        if (!CanUseControl(gridControl) || cancellationToken.IsCancellationRequested) return;

        var gridToken = NextGridLoad(gridView);
        using var load = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, gridToken);
        var token = load.Token;
        try
        {
            gridView.ShowLoadingPanel();
            gridView.OptionsView.BestFitMaxRowCount = 40;

            // Keep a designer BindingSource: replacing it would unbind the controls that follow the current row.
            if (gridControl.DataSource is BindingSource existing)
                existing.DataSource = new List<T>();
            else
                gridControl.DataSource = new List<T>();

            var data = await func(token).ConfigureAwait(false);

            if (token.IsCancellationRequested) return;

            TryInvoke(gridControl, () =>
            {
                if (!CanUseControl(gridControl) || token.IsCancellationRequested) return;

                if (gridControl.DataSource is BindingSource bindingSource)
                    bindingSource.DataSource = data;
                else
                    gridControl.DataSource = data;

                if (token.IsCancellationRequested) return;

                gridView.FitColumns();
            });
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            ex.Log();
        }
        finally
        {
            HideLoadingPanel(gridView, gridToken);
        }
    }

    public static Task LoadDataAsync<T>(this BindingSource bindingSource, GridView gridView,
        Func<ValueTask<IEnumerable<T>>> func, CancellationToken cancellationToken = default)
        => LoadDataAsync(bindingSource, gridView, _ => func(), cancellationToken);

    public static async Task LoadDataAsync<T>(this BindingSource bindingSource, GridView gridView,
        Func<CancellationToken, ValueTask<IEnumerable<T>>> func, CancellationToken cancellationToken = default)
    {
        var gridControl = gridView.GridControl;
        if (!CanUseControl(gridControl) || cancellationToken.IsCancellationRequested) return;

        var gridToken = NextGridLoad(gridView);
        using var load = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, gridToken);
        var token = load.Token;
        try
        {
            gridView.ShowLoadingPanel();
            gridView.OptionsView.BestFitMaxRowCount = 40;

            var data = await func(token).ConfigureAwait(false);

            if (token.IsCancellationRequested) return;

            TryInvoke(gridControl, () =>
            {
                if (!CanUseControl(gridControl) || token.IsCancellationRequested) return;

                bindingSource.DataSource = data;

                if (token.IsCancellationRequested) return;

                gridView.FitColumns();
            });
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            ex.Log();
        }
        finally
        {
            HideLoadingPanel(gridView, gridToken);
        }
    }

    private static CancellationToken NextGridLoad(GridView gridView)
    {
        var loads = GridLoads.GetValue(gridView, static view =>
        {
            var reloads = new ReloadCancellation();
            if (view.GridControl is { } grid)
                grid.Disposed += (_, _) => reloads.Stop();
            return reloads;
        });
        return loads.Next();
    }

    /// <summary>A superseded load leaves the panel to the load that replaced it.</summary>
    private static void HideLoadingPanel(GridView gridView, CancellationToken gridToken)
    {
        if (gridToken.IsCancellationRequested) return;

        TryInvoke(gridView.GridControl, () =>
        {
            if (CanUseControl(gridView.GridControl))
                gridView.HideLoadingPanel();
        });
    }

    // A grid on a tab page not shown yet has no handle of its own: Invoke marshals through the nearest
    // parent that has one, so requiring the grid's own handle would drop its rows until a reload.
    private static bool CanUseControl(Control? control)
    {
        if (control is null or { IsDisposed: true } or { Disposing: true })
            return false;
        for (var c = control; c is not null; c = c.Parent)
            if (c.IsHandleCreated)
                return true;
        return false;
    }

    private static void TryInvoke(Control? control, Action action)
    {
        if (!CanUseControl(control)) return;

        try
        {
            if (control!.InvokeRequired)
                control.Invoke(action);
            else
                action();
        }
        catch (ObjectDisposedException)
        {
        }
        catch (InvalidOperationException)
        {
        }
    }

    /// <summary>
    /// Calls <paramref name="onText"/> with the text at each keystroke: a ribbon BarEditItem only posts
    /// its EditValue when the editor loses focus or Enter is pressed.
    /// </summary>
    public static void OnTyping(this BarEditItem item, Func<string, Task> onText)
    {
        item.Edit.EditValueChanged += async (sender, _) =>
        {
            try
            {
                await onText((sender as BaseEdit)?.Text ?? "");
            }
            catch (Exception ex)
            {
                ex.Log();
            }
        };
    }

    /// <summary>
    /// Drops the empty bar a ribbon shows above its items. FrmMain is an MDI container: the ribbon then keeps its
    /// page-header row for the MDI child buttons even with ShowPageHeadersMode = Hide. No MDI child is ever opened.
    /// </summary>
    public static void HideEmptyHeader(this DevExpress.XtraBars.Ribbon.RibbonControl ribbon)
    {
        ribbon.AllowMdiChildButtons = false;
        // Any of these buttons alone keeps the page-header row visible.
        ribbon.ShowExpandCollapseButton = DevExpress.Utils.DefaultBoolean.False;
        ribbon.ShowDisplayOptionsMenuButton = DevExpress.Utils.DefaultBoolean.False;
        ribbon.ShowFullScreenButton = DevExpress.Utils.DefaultBoolean.False;
        ribbon.ShowSearchItem = false;
    }

    /// <summary>Width the columns need at their best fit, kept per grid to decide again when it is resized.</summary>
    private static readonly ConditionalWeakTable<GridView, StrongBox<int>> BestFitWidths = new();

    /// <summary>
    /// Widens each column to its content. When they all fit, they stretch to fill the grid;
    /// when they don't, the grid scrolls instead of squeezing them.
    /// </summary>
    public static void FitColumns(this GridView view)
    {
        view.OptionsView.ColumnAutoWidth = false;
        view.BestFitColumns();

        if (!BestFitWidths.TryGetValue(view, out var needed))
        {
            needed = new StrongBox<int>();
            BestFitWidths.Add(view, needed);
            if (view.GridControl is { } grid)
                grid.SizeChanged += (_, _) => view.OptionsView.ColumnAutoWidth = needed.Value <= AvailableWidth(view);
        }
        needed.Value = view.VisibleColumns.Sum(c => c.Width);
        view.OptionsView.ColumnAutoWidth = needed.Value <= AvailableWidth(view);
    }

    private static int AvailableWidth(GridView view)
    {
        var columnPanel = (view.GetViewInfo() as GridViewInfo)?.ViewRects.ColumnPanel.Width ?? 0;
        return columnPanel > 0 ? columnPanel : view.GridControl?.ClientSize.Width ?? 0;
    }

    public static void SetOptions(this GridView? grid)
    {
        if (grid is null) return;
        grid.OptionsBehavior.ReadOnly = true;
        grid.OptionsBehavior.Editable = false;
        grid.OptionsFind.AlwaysVisible = true;
        grid.OptionsFind.FindNullPrompt = "...";
        grid.OptionsView.ShowFooter = true;
        grid.OptionsView.BestFitMaxRowCount = 40;
    }

    /// <summary>Bold on the shared <see cref="RowColors.KeyColumn"/> tint; a coloured row still shows its own colour.</summary>
    public static void Emphasize(params DevExpress.XtraGrid.Columns.GridColumn[] columns)
    {
        foreach (var column in columns)
        {
            column.AppearanceCell.BackColor = RowColors.KeyColumn;
            column.AppearanceCell.FontStyleDelta = FontStyle.Bold;
            column.AppearanceCell.Options.UseBackColor = true;
            column.AppearanceCell.Options.UseFont = true;
        }
    }

    /// <summary>Writes <paramref name="text"/> in the middle of the grid once it is loaded with no row.</summary>
    public static void ShowWhenEmpty(this GridView view, string text)
    {
        view.CustomDrawEmptyForeground += (_, e) =>
        {
            if (view.GridControl?.DataSource is null || view.RowCount > 0) return;
            using var font = new Font(e.Appearance.Font.FontFamily, 11F);
            TextRenderer.DrawText(e.Cache.Graphics, text, font, e.Bounds, Color.DimGray,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
        };
    }

    public static void Log(this Exception ex, bool showMessage = true, [CallerMemberName] string methodName = "",
        [CallerFilePath] string fileName = "", [CallerLineNumber] int lineNumber = 0, bool reportToTelemetry = true)
    {
        // A load superseded by a newer one, or by its screen closing: nothing went wrong.
        if (ex is OperationCanceledException)
        {
            Serilog.Log.Debug(ex, "Cancelled in {MethodName}", methodName);
            return;
        }

        // Server stopped, overloaded or slow: the customer's environment, not a bug. Every open screen
        // fails at once, so the user gets one notice and telemetry gets nothing.
        var dbError = DbErrors.Classify(ex);
        if (dbError != DbErrorKind.None)
        {
            Serilog.Log.Warning(ex, "Database {Kind} in method {MethodName}, file {FileName}, line {LineNumber}",
                dbError, methodName, Path.GetFileName(fileName), lineNumber);
            if (showMessage) NotifyDatabaseProblem(dbError);
            return;
        }

        Serilog.Log.Error(ex, "An error occurred in method {MethodName}, file {FileName}, line {LineNumber}", methodName, fileName, lineNumber);

        if (reportToTelemetry)
        {
            LogTelemetry(ex, methodName, fileName, lineNumber);
        }

        var result = ex.Message;

        if (Debugger.IsAttached)
            result = $"Method: {methodName}\nFile:{fileName}\nLine:{lineNumber}\n{ex}";
        if (showMessage)
            XtraMessageBox.Show(result, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private static readonly NoticeThrottle DatabaseNoticeThrottle = new(TimeSpan.FromMinutes(1));
    private static AlertControl? _databaseAlert;

    /// <summary>A toast that closes by itself, at most once a minute, whatever thread the failure came from.</summary>
    private static void NotifyDatabaseProblem(DbErrorKind kind)
    {
        try
        {
            var owner = Application.OpenForms.Cast<Form>()
                .FirstOrDefault(f => f is { IsDisposed: false, IsHandleCreated: true, Visible: true });
            if (owner is null || !DatabaseNoticeThrottle.TryEnter(DateTime.UtcNow)) return;

            owner.BeginInvoke(() =>
            {
                if (owner.IsDisposed) return;
                _databaseAlert ??= new AlertControl { AutoFormDelay = 10_000 };
                _databaseAlert.Show(owner, "Base de données indisponible", DbErrors.UserMessage(kind));
            });
        }
        catch (Exception notifyError) when (notifyError is InvalidOperationException or ObjectDisposedException)
        {
            // The form closed meanwhile; the failure is already in the log file.
        }
    }

    private static void LogTelemetry(Exception ex, string methodName, string fileName, int lineNumber)
    {
        try
        {
            Program.Telemetry?.TrackException(ex, new
            {
                methodName,
                fileName = Path.GetFileName(fileName),
                lineNumber
            });
        }
        catch
        {
            // Telemetry is fire-and-forget: never let it break the UI/logging path.
        }
    }

    public static string GetThis_PC_IP_Address()
    {
        var addresses = Dns.GetHostAddresses(Dns.GetHostName());
        var localIp = addresses.FirstOrDefault(ip => ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip));
        return localIp?.ToString() ?? "";
    }

    private static readonly TimeSpan NetworkScanLifetime = TimeSpan.FromMinutes(10);
    private static readonly Lock NetworkScanLock = new();
    private static Task<string[]>? _networkScan;
    private static DateTime _networkScanStarted;

    /// <summary>
    /// The PCs answering a ping on the local /24. The sweep (253 pings) is shared and reused for a few minutes,
    /// so opening Paramètres or the connection dialog again does not flood the network.
    /// </summary>
    public static Task<string[]> ListAllDevicesOnLocalNetwork()
    {
        lock (NetworkScanLock)
        {
            if (_networkScan is null || _networkScan.IsFaulted || DateTime.UtcNow - _networkScanStarted > NetworkScanLifetime)
            {
                _networkScanStarted = DateTime.UtcNow;
                _networkScan = ScanLocalNetworkAsync();
            }

            return _networkScan;
        }
    }

    private static async Task<string[]> ScanLocalNetworkAsync()
    {
        var activeIPs = new ConcurrentBag<string>();
        var localIp = GetThis_PC_IP_Address();

        if (!string.IsNullOrEmpty(localIp))
        {
            var baseIp = localIp[..(localIp.LastIndexOf('.') + 1)];
            await Parallel.ForEachAsync(Enumerable.Range(2, 253), new ParallelOptions { MaxDegreeOfParallelism = 64 },
                async (i, _) =>
                {
                    var ip = baseIp + i;
                    using var ping = new Ping();
                    try
                    {
                        var reply = await ping.SendPingAsync(ip, 500);
                        if (reply.Status == IPStatus.Success) activeIPs.Add(ip);
                    }
                    catch (PingException)
                    {
                    }
                });
        }

        activeIPs.Add("localhost");
        activeIPs.Add("127.0.0.1");
        return activeIPs.ToArray();
    }

    public static void SetServer(string server)
    {
        SetServerVariable(server);

        // Apply the new host to the live connection string as well, otherwise every query
        // would keep using the server captured when the process started.
        ApplyConnectionSettings(server, DbChecker.DefaultDbPort);
    }

    private static void SetServerVariable(string server)
    {
        Environment.SetEnvironmentVariable(ChifaDb.CHIFA_OFFICINE_SERVER, server, EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable(ChifaDb.CHIFA_OFFICINE_SERVER, server, EnvironmentVariableTarget.User);
    }

    /// <summary>
    /// Updates <see cref="ChifaDb.ConString"/> so connections opened after a settings change use the
    /// new server without restarting the application. Connections already opened keep their server.
    /// </summary>
    private static void ApplyConnectionSettings(string server, int port)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(server)) return;

            var connection = new NpgsqlConnectionStringBuilder(ChifaDb.ConString)
            {
                Host = server,
                Port = port
            };

            ChifaDb.ConString = DatabaseDefaults.ForDesktop(connection.ConnectionString);
            DbChecker.ResetServerState();
        }
        catch (Exception ex)
        {
            ex.Log();
        }
    }
}
