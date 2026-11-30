using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using WapFast.WinUI.Models;
using WapFast.WinUI.Services;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Views;

public sealed partial class LoginView : UserControl
{
    private readonly List<AccountVm> _hookedAccounts = new();
    private AppState? _state;
    private string? _renderedQrPayload;
    private bool _qrRenderPending = true;

    public LoginView()
    {
        InitializeComponent();
        PairingModeBar.SelectedItem = QrTabIndicator;
        ShowPairingMode(usePhone: false);
    }

    public void Bind(AppState state)
    {
        if (ReferenceEquals(_state, state)) return;
        _state = state;
        _state.PropertyChanged += (_, _) => RefreshState();
        _state.Accounts.CollectionChanged += (_, _) =>
        {
            HookAccounts();
            RefreshState();
        };
        HookAccounts();
        RefreshState();
    }

    private void HookAccounts()
    {
        foreach (var account in _hookedAccounts)
        {
            account.PropertyChanged -= Account_PropertyChanged;
        }
        _hookedAccounts.Clear();

        if (_state is null) return;
        foreach (var account in _state.Accounts)
        {
            account.PropertyChanged += Account_PropertyChanged;
            _hookedAccounts.Add(account);
        }
    }

    private void Account_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        => RefreshState();

    public void RefreshState()
    {
        if (_state is null) return;
        var account = _state.ActiveAccount;
        var status = account?.LinkStatus.ToLowerInvariant() ?? "starting";

        StatusText.Text = status switch
        {
            "starting" => "Starting…",
            "connecting" => "Connecting…",
            "connected" => "Connected",
            "disconnected" => "Reconnecting…",
            "offline" => "Offline",
            "logged_out" or "loggedout" => "Logged out",
            "error" or "failed" => "Connection error",
            _ => "Waiting for WhatsApp…",
        };

        var busy = status is "starting" or "connecting" or "disconnected";
        StatusRing.IsActive = busy;
        StatusRing.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;

        var detail = account?.StatusDetail;
        ErrorText.Text = detail ?? "";
        ErrorText.Visibility = string.IsNullOrWhiteSpace(detail) ? Visibility.Collapsed : Visibility.Visible;

        var canReconnect = status is "disconnected" or "offline" or "error" or "failed" or "logged_out" or "loggedout";
        RetryButton.Visibility = canReconnect ? Visibility.Visible : Visibility.Collapsed;
        RetryButton.Content = status is "error" or "failed" or "offline" ? "Retry" : "Reconnect";

        var payload = account?.QrPayload;
        if (_qrRenderPending || payload != _renderedQrPayload)
        {
            _qrRenderPending = false;
            _renderedQrPayload = payload;
            QrControl.Render(_state.Core, payload);
        }
        QrHintText.Text = string.IsNullOrWhiteSpace(payload)
            ? "Waiting for a QR code…"
            : "Point your phone camera at this code";

        var pairCode = account?.PairCode;
        PairCodeText.Text = pairCode ?? "";
        PairCodePanel.Visibility = string.IsNullOrWhiteSpace(pairCode) ? Visibility.Collapsed : Visibility.Visible;

        var linkedAlternative = _state.Accounts.FirstOrDefault(a => a.Id != account?.Id && a.IsLinked);
        SwitchLinkedButton.Visibility = linkedAlternative is null ? Visibility.Collapsed : Visibility.Visible;
        SwitchLinkedText.Text = linkedAlternative is null ? "" : $"Use {linkedAlternative.DisplayName}";
    }

    private void PairingMode_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
        => ShowPairingMode(usePhone: ReferenceEquals(sender.SelectedItem, PhoneTabIndicator));

    private void QrTab_Click(object sender, RoutedEventArgs e) => PairingModeBar.SelectedItem = QrTabIndicator;

    private void PhoneTab_Click(object sender, RoutedEventArgs e) => PairingModeBar.SelectedItem = PhoneTabIndicator;

    private void ShowPairingMode(bool usePhone)
    {
        QrPanel.Visibility = usePhone ? Visibility.Collapsed : Visibility.Visible;
        PhonePanel.Visibility = usePhone ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PairPhoneButton_Click(object sender, RoutedEventArgs e) => SubmitPairPhone();

    private void SubmitPairPhone()
    {
        if (_state is null) return;
        var phone = PhoneBox.Text.Trim();
        PhoneErrorText.Visibility = string.IsNullOrWhiteSpace(phone) ? Visibility.Visible : Visibility.Collapsed;
        if (string.IsNullOrWhiteSpace(phone)) return;
        _state.RequestPairCode(phone);
    }

    private void PhoneBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        SubmitPairPhone();
    }

    private void CopyPairCode_Click(object sender, RoutedEventArgs e)
    {
        var code = _state?.ActiveAccount?.PairCode;
        if (string.IsNullOrWhiteSpace(code)) return;
        MediaHelper.CopyText(code);
        _state?.ShowToast("Pairing code copied.");
    }

    private void RetryButton_Click(object sender, RoutedEventArgs e) => _state?.Reconnect();

    private void SwitchLinkedButton_Click(object sender, RoutedEventArgs e)
    {
        if (_state is null) return;
        var active = _state.ActiveAccount;
        var linkedAlternative = _state.Accounts.FirstOrDefault(a => a.Id != active?.Id && a.IsLinked);
        if (linkedAlternative is not null) _state.SwitchAccount(linkedAlternative.Id);
    }
}
