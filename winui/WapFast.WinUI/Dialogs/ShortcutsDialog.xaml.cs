using Microsoft.UI.Xaml.Controls;

namespace WapFast.WinUI.Dialogs;

public sealed partial class ShortcutsDialog : ContentDialog
{
    public ShortcutsDialog(string version)
    {
        InitializeComponent();
        VersionText.Text = $"WapFast v{version}";
    }
}
