namespace CHIFA.Pro.Views;

public enum CloseChoice
{
    Cancel,
    Minimize,
    Exit
}

/// <summary>Asks whether closing the main window quits SmartCHIFA or only sends it to the notification area.</summary>
public partial class CloseAppForm : XtraForm
{
    public CloseChoice Choice { get; private set; } = CloseChoice.Cancel;

    public CloseAppForm()
    {
        InitializeComponent();
        Shown += (_, _) => btnMinimize.Focus();
    }

    public static CloseChoice Ask(IWin32Window owner)
    {
        using var form = new CloseAppForm();
        form.ShowDialog(owner);
        return form.Choice;
    }

    private void btnMinimize_Click(object sender, EventArgs e) => Choice = CloseChoice.Minimize;

    private void btnExit_Click(object sender, EventArgs e) => Choice = CloseChoice.Exit;
}
