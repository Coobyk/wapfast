using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Views;

public sealed partial class AppLockView : UserControl
{
    private AppState? _state;

    public AppLockView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (Visibility == Visibility.Visible) FocusPasscodeBox();
        };
    }

    public void Bind(AppState state)
    {
        _state = state;
    }

    public void PrepareForShow()
    {
        PasscodeBox.Password = "";
        ErrorText.Visibility = Visibility.Collapsed;
        FocusPasscodeBox();
    }

    private void FocusPasscodeBox()
    {
        DispatcherQueue.TryEnqueue(() => PasscodeBox.Focus(FocusState.Programmatic));
    }

    private void UnlockButton_Click(object sender, RoutedEventArgs e) => TryUnlock();

    private void PasscodeBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        TryUnlock();
    }

    private void TryUnlock()
    {
        if (_state is null) return;
        var passcode = PasscodeBox.Password;
        if (string.IsNullOrEmpty(passcode))
        {
            ErrorText.Text = "Enter your passcode.";
            ErrorText.Visibility = Visibility.Visible;
            FocusPasscodeBox();
            return;
        }

        if (_state.TryUnlockApp(passcode))
        {
            PasscodeBox.Password = "";
            ErrorText.Visibility = Visibility.Collapsed;
            return;
        }

        ErrorText.Text = "Incorrect passcode.";
        ErrorText.Visibility = Visibility.Visible;
        PasscodeBox.SelectAll();
        FocusPasscodeBox();
    }
}
