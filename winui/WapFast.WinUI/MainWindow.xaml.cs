using System.ComponentModel;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI.Core;
using WapFast.WinUI.Dialogs;
using WapFast.WinUI.Models;
using WapFast.WinUI.Services;
using WapFast.WinUI.State;

namespace WapFast.WinUI;

public sealed partial class MainWindow : Window
{
    private const double NarrowBreakpoint = 780;

    private readonly AppState _state;
    private readonly TrayAndNotifyService _notifications;
    private bool _dialogOpen;
    private bool _appLockWasVisible;
    private string? _pendingNotificationChatId;

    public MainWindow(AppState state, TrayAndNotifyService notifications)
    {
        _state = state;
        _notifications = notifications;

        InitializeComponent();

        Title = "WapFast";
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        ConfigureWindowIcon();

        ToastHost.ItemsSource = _state.Toasts;
        BindHostedViews();
        WireStateEvents();
        WireHostedViewEvents();
        WireNotificationEvents();

        RootGrid.SizeChanged += (_, _) => UpdateResponsiveLayout();
        RootGrid.Loaded += (_, _) =>
        {
            UpdateShell();
            RootGrid.Focus(FocusState.Programmatic);
        };

        ThemeService.Apply(this, RootGrid, _state.Settings, _state.ThemePresets);
        UpdateShell();
    }

    private void ConfigureWindowIcon()
    {
        try
        {
            AppWindow.Title = "WapFast";
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "wapfast.ico");
            if (File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
        }
        catch
        {
            // The executable icon remains in place if the runtime cannot apply the window icon.
        }

        // Work around the WinUI 3 platform bug where a maximized window at non-100%
        // display scaling shows a white strip along the top edge (microsoft-ui-xaml#10371):
        // extending the DWM frame one pixel into the client area makes DWM paint that
        // strip with the dark frame instead of the light window-class background.
        // Moving between monitors with different DPI scaling resets the frame margins,
        // so reapply whenever the window position or size changes and on activation.
        ApplyFrameExtension();
        try
        {
            AppWindow.Changed += (_, _) => ApplyFrameExtension();
            Activated += (_, _) => ApplyFrameExtension();
        }
        catch
        {
            // Cosmetic mitigation only.
        }
    }

    private void ApplyFrameExtension()
    {
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var margins = new MARGINS { cxLeftWidth = 0, cxRightWidth = 0, cyBottomHeight = 0, cyTopHeight = 1 };
            DwmExtendFrameIntoClientArea(hwnd, ref margins);
        }
        catch
        {
            // Cosmetic mitigation only — ignore when DWM is unavailable.
        }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct MARGINS
    {
        public int cxLeftWidth;
        public int cxRightWidth;
        public int cyTopHeight;
        public int cyBottomHeight;
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(System.IntPtr hWnd, ref MARGINS pMarInset);

    private void BindHostedViews()
    {
        ChatList.Bind(_state, this);
        Conversation.Bind(_state, this);
        ChatSearch.Bind(_state);
        InfoPanel.Bind(_state, this);
        Calls.Bind(_state);
        ActiveCallOverlayControl.Bind(_state);
        Settings.Bind(_state, this);
        LoginOverlay.Bind(_state);
        AppLockOverlay.Bind(_state);
    }

    private void WireStateEvents()
    {
        _state.PropertyChanged += OnStatePropertyChanged;
        _state.SettingsChanged += settings => ThemeService.Apply(this, RootGrid, settings, _state.ThemePresets);
        _state.PageChanged += OnPageChanged;
        _state.OpenChatChanged += _ => UpdateShell();
        _state.ActiveCallChanged += _ => UpdateShell();

        _state.ImagePreviewRequested += (mediaPath, caption) =>
            OpenDialog(() => new ImagePreviewDialog(mediaPath, caption));
        _state.MessageInfoRequested += message =>
            OpenDialog(() => new MessageInfoDialog(_state, message));
        _state.PollVotesRequested += message =>
            OpenDialog(() => new PollVotesDialog(message));
        _state.ForwardRequested += OpenForwardDialog;
        _state.DesktopNotificationRequested += _notifications.ShowMessageNotification;
    }

    private void WireHostedViewEvents()
    {
        ChatList.NewChatRequested += OpenNewChatDialog;
        ChatList.ManageLabelsRequested += () =>
            OpenDialog(() => new LabelsDialog(_state));

        Conversation.BackRequested += ReturnToList;
        Conversation.CreatePollRequested += () =>
        {
            if (_state.OpenChat is not null)
                OpenDialog(() => new CreatePollDialog(_state, _state.OpenChat.Id));
        };
        Conversation.ShareLocationRequested += () =>
        {
            if (_state.OpenChat is not null)
                OpenDialog(() => new LocationDialog(_state, _state.OpenChat.Id));
        };

        ChatSearch.CloseRequested += () => _state.ShowChatSearch = false;
        InfoPanel.CloseRequested += (_, _) => _state.ShowInfoPanel = false;
        InfoPanel.ManageLabelsRequested += (_, _) =>
            OpenDialog(() => new LabelsDialog(_state, _state.OpenChat?.Id));
        Settings.ShortcutsRequested += (_, _) =>
            OpenDialog(() => new ShortcutsDialog(_state.Version));
    }

    private void WireNotificationEvents()
    {
        _notifications.NotificationActivated += chatId => DispatcherQueue.TryEnqueue(() =>
        {
            try
            {
                if (AppWindow.Presenter is OverlappedPresenter presenter) presenter.Restore(true);
                else Activate();
            }
            catch
            {
                Activate();
            }

            if (_state.AppLocked)
            {
                _pendingNotificationChatId = chatId;
            }
            else
            {
                _state.SelectChat(chatId);
            }
        });
    }

    private void OnStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppState.ActiveAccount):
            case nameof(AppState.ActiveCall):
            case nameof(AppState.AppLocked):
            case nameof(AppState.AppLockConfigured):
            case nameof(AppState.CurrentPage):
            case nameof(AppState.HasArchivedChats):
            case nameof(AppState.HasLockedChats):
            case nameof(AppState.HasOtherAccountUnread):
            case nameof(AppState.OpenChat):
            case nameof(AppState.ShowChatSearch):
            case nameof(AppState.ShowInfoPanel):
            case nameof(AppState.TotalUnreadChats):
                UpdateShell();
                break;
        }
    }

    private void OnPageChanged(NavPage page)
    {
        if (page == NavPage.Calls) _state.LoadCallLog();
        if (page == NavPage.Starred) _state.LoadStarred();
        UpdateShell();
    }

    private void UpdateShell()
    {
        if (!_state.AppLocked && _pendingNotificationChatId is string pendingChatId)
        {
            _pendingNotificationChatId = null;
            _state.SelectChat(pendingChatId);
        }

        UpdateChrome();
        UpdateResponsiveLayout();
        UpdateOverlays();
    }

    private void UpdateChrome()
    {
        var account = _state.ActiveAccount;

        var unread = _state.TotalUnreadChats;
        UnreadBadge.Visibility = unread > 0 ? Visibility.Visible : Visibility.Collapsed;
        UnreadBadge.Value = unread;

        NavArchived.Visibility = _state.HasArchivedChats ? Visibility.Visible : Visibility.Collapsed;
        NavLocked.Visibility = _state.HasLockedChats ? Visibility.Visible : Visibility.Collapsed;
        NavLockNow.Visibility = _state.AppLockConfigured ? Visibility.Visible : Visibility.Collapsed;

        SyncNavSelection();

        AccountAvatar.DisplayName = account?.DisplayName ?? "Account";
        AccountAvatar.AvatarPath = account?.AvatarPath;
        AccountAvatar.ShowBadge = _state.HasOtherAccountUnread;
        AccountNameText.Text = account?.DisplayName ?? "Account";

        var syncing = account?.Syncing == true;
        SyncProgress.IsActive = syncing;
        SyncProgress.Visibility = syncing ? Visibility.Visible : Visibility.Collapsed;
        SyncPercentText.Text = account?.SyncPercent is uint percent ? $"{percent}%" : "";
        SyncPercentText.Visibility = syncing && account?.SyncPercent is not null ? Visibility.Visible : Visibility.Collapsed;

        var status = account?.LinkStatus.ToLowerInvariant() ?? "";
        string? connectionText = status switch
        {
            "starting" or "connecting" => "Connecting",
            "disconnected" => "Reconnecting",
            "offline" or "error" or "failed" or "logged_out" or "loggedout" => "Offline",
            _ => null,
        };
        ConnectionPill.Visibility = connectionText is null ? Visibility.Collapsed : Visibility.Visible;
        ConnectionText.Text = connectionText ?? "";
    }

    private bool _syncingNavSelection;

    private void SyncNavSelection()
    {
        if (_syncingNavSelection) return;
        _syncingNavSelection = true;
        try
        {
            if (_state.CurrentPage == NavPage.Settings)
            {
                NavView.SelectedItem = NavView.SettingsItem;
            }
            else
            {
                NavigationViewItem? target = _state.CurrentPage switch
                {
                    NavPage.Chats => NavChats,
                    NavPage.Calls => NavCalls,
                    NavPage.Starred => NavStarred,
                    NavPage.Archived => NavArchived,
                    NavPage.Locked => NavLocked,
                    _ => NavChats,
                };
                NavView.SelectedItem = target;
            }
        }
        finally
        {
            _syncingNavSelection = false;
        }
    }

    private void NavView_ItemInvoked(NavigationView sender, NavigationViewItemInvokedEventArgs args)
    {
        if (args.IsSettingsInvoked)
        {
            NavigateTo(NavPage.Settings);
            return;
        }

        if (args.InvokedItemContainer is NavigationViewItem item)
        {
            if (item == NavLockNow)
            {
                _state.LockAppNow();
                return;
            }

            if (item.Tag is string tag && Enum.TryParse<NavPage>(tag, out var page))
            {
                NavigateTo(page);
            }
        }
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        // Navigation is driven by ItemInvoked + AppState; selection itself is visual only.
    }

    private bool? _navWideApplied;

    private void ApplyNavPaneSizing(double width)
    {
        if (width <= 0) return;
        // Wide windows get the expanded labeled pane; narrower ones collapse to the
        // compact icon rail (WhatsApp-style). Only applied when crossing the threshold
        // so a manual hamburger toggle is not immediately overridden.
        var wide = width >= 1000;
        if (_navWideApplied == wide) return;
        _navWideApplied = wide;
        NavView.IsPaneOpen = wide;
    }

    private void UpdateResponsiveLayout()
    {
        ApplyNavPaneSizing(RootGrid.ActualWidth);
        var narrow = RootGrid.ActualWidth > 0 && RootGrid.ActualWidth < NarrowBreakpoint;
        var settingsPage = _state.CurrentPage == NavPage.Settings;
        var callsPage = _state.CurrentPage == NavPage.Calls;
        var hasOpenChat = _state.OpenChat is not null;
        var listVisible = !settingsPage && (!narrow || !hasOpenChat);
        var workspaceVisible = !settingsPage && (!narrow || hasOpenChat);

        if (settingsPage)
        {
            ListColumn.Width = new GridLength(0);
            WorkspaceColumn.Width = new GridLength(1, GridUnitType.Star);
        }
        else if (narrow)
        {
            ListColumn.Width = listVisible ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
            WorkspaceColumn.Width = workspaceVisible ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        }
        else
        {
            ListColumn.Width = new GridLength(360);
            WorkspaceColumn.Width = new GridLength(1, GridUnitType.Star);
        }

        SettingsHost.Visibility = settingsPage ? Visibility.Visible : Visibility.Collapsed;
        ListPane.Visibility = listVisible ? Visibility.Visible : Visibility.Collapsed;
        ChatList.Visibility = listVisible && !callsPage ? Visibility.Visible : Visibility.Collapsed;
        Calls.Visibility = listVisible && callsPage ? Visibility.Visible : Visibility.Collapsed;
        Conversation.Visibility = workspaceVisible && hasOpenChat ? Visibility.Visible : Visibility.Collapsed;
        EmptyState.Visibility = workspaceVisible && !hasOpenChat ? Visibility.Visible : Visibility.Collapsed;
        ChatSearch.Visibility = !settingsPage && !narrow && hasOpenChat && _state.ShowChatSearch
            ? Visibility.Visible
            : Visibility.Collapsed;
        InfoPanel.Visibility = !settingsPage && !narrow && hasOpenChat && _state.ShowInfoPanel
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void UpdateOverlays()
    {
        var account = _state.ActiveAccount;
        var loginVisible = account is null || !account.IsLinked;
        var lockVisible = _state.AppLocked;

        ActiveCallOverlayControl.Visibility = _state.ActiveCall is not null ? Visibility.Visible : Visibility.Collapsed;
        BaseShell.Visibility = loginVisible || lockVisible ? Visibility.Collapsed : Visibility.Visible;
        LoginOverlay.Visibility = loginVisible ? Visibility.Visible : Visibility.Collapsed;
        AppLockOverlay.Visibility = lockVisible ? Visibility.Visible : Visibility.Collapsed;

        if (loginVisible) LoginOverlay.RefreshState();
        if (lockVisible && !_appLockWasVisible) AppLockOverlay.PrepareForShow();
        _appLockWasVisible = lockVisible;
    }

    private void OpenForwardDialog(List<string> messageIds)
    {
        var fromChatId = _state.OpenChat?.Id
            ?? _state.OpenMessages.FirstOrDefault(m => messageIds.Contains(m.Id))?.Chat;
        if (string.IsNullOrEmpty(fromChatId) || messageIds.Count == 0) return;
        OpenDialog(() => new ForwardDialog(_state, fromChatId, new List<string>(messageIds)));
    }

    private void OpenNewChatDialog() => OpenDialog(() => new NewChatDialog(_state));

    private void OpenDialog(Func<ContentDialog> createDialog)
    {
        if (_dialogOpen)
        {
            _state.ShowToast("Close the open dialog first.");
            return;
        }

        if (Content?.XamlRoot is not { } xamlRoot)
        {
            _state.ShowToast("The window is not ready yet.", isError: true);
            return;
        }

        ContentDialog dialog;
        try
        {
            dialog = createDialog();
        }
        catch
        {
            _state.ShowToast("Could not open the dialog.", isError: true);
            return;
        }

        _dialogOpen = true;
        dialog.XamlRoot = xamlRoot;
        _ = ShowDialogAsync(dialog);
    }

    private async Task ShowDialogAsync(ContentDialog dialog)
    {
        try
        {
            await dialog.ShowAsync();
        }
        catch
        {
            _state.ShowToast("Could not open the dialog.", isError: true);
        }
        finally
        {
            _dialogOpen = false;
        }
    }

    private void RootGrid_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        var controlState = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);
        var controlDown = (controlState & CoreVirtualKeyStates.Down) == CoreVirtualKeyStates.Down;

        if (!controlDown && e.Key == VirtualKey.Escape)
        {
            if (HandleEscape()) e.Handled = true;
            return;
        }

        if (!controlDown || !CanUseShell()) return;

        if (e.Key == VirtualKey.N)
        {
            OpenNewChatDialog();
            e.Handled = true;
        }
        else if (e.Key == (VirtualKey)188)
        {
            NavigateTo(NavPage.Settings);
            e.Handled = true;
        }
        else if (e.Key == VirtualKey.F)
        {
            if (_state.OpenChat is not null)
            {
                _state.ShowChatSearch = true;
                e.Handled = true;
            }
        }
        else if (e.Key == VirtualKey.L && _state.AppLockConfigured)
        {
            _state.LockAppNow();
            e.Handled = true;
        }
    }

    private bool CanUseShell()
        => !_state.AppLocked && _state.ActiveAccount?.IsLinked == true;

    private bool HandleEscape()
    {
        if (!CanUseShell()) return false;
        if (_state.ShowInfoPanel)
        {
            _state.ShowInfoPanel = false;
            return true;
        }
        if (_state.ShowChatSearch)
        {
            _state.ShowChatSearch = false;
            return true;
        }
        if (_state.CurrentPage is NavPage.Settings or NavPage.Calls or NavPage.Starred or NavPage.Archived or NavPage.Locked)
        {
            NavigateTo(NavPage.Chats);
            return true;
        }
        return false;
    }

    private void NavigateTo(NavPage page) => _state.CurrentPage = page;

    private void ReturnToList() => _state.CloseOpenChat();

    private void EmptyNewChat_Click(object sender, RoutedEventArgs e) => OpenNewChatDialog();

    private void Toast_CloseButtonClick(InfoBar sender, object args)
    {
        if (sender.DataContext is ToastItemVm toast) _state.Toasts.Remove(toast);
    }

    private void AccountMenu_Opening(object sender, object e)
    {
        AccountMenu.Items.Clear();
        foreach (var account in _state.Accounts)
        {
            var unreadText = account.UnreadChats == 1
                ? "1 unread chat"
                : $"{account.UnreadChats} unread chats";
            var text = account.UnreadChats > 0
                ? $"{account.DisplayName} · {unreadText}"
                : account.DisplayName;
            var item = new MenuFlyoutItem
            {
                Text = text,
                Tag = account.Id,
            };
            if (account.Id == _state.ActiveAccountId)
            {
                item.Icon = new FontIcon { Glyph = "\uE73E", FontSize = 12 };
            }
            item.Click += AccountMenuItem_Click;
            AccountMenu.Items.Add(item);
        }

        AccountMenu.Items.Add(new MenuFlyoutSeparator());
        var addItem = new MenuFlyoutItem
        {
            Text = "Add account",
            Icon = new FontIcon { Glyph = "\uE710", FontSize = 12 },
        };
        addItem.Click += (_, _) => _state.AddAccount();
        AccountMenu.Items.Add(addItem);
    }

    private void AccountMenuItem_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem { Tag: string accountId }) _state.SwitchAccount(accountId);
    }
}

public sealed class BoolToInfoBarSeverityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? InfoBarSeverity.Error : InfoBarSeverity.Informational;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}

public sealed class BoolVisConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is true ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
