using System.Collections.Specialized;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WapFast.WinUI.Models;
using WapFast.WinUI.Services;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Views;

public sealed class SettingsAccountRow
{
    public required AccountVm Account { get; init; }
    public required string DisplayName { get; init; }
    public required string? AvatarPath { get; init; }
    public required string DetailText { get; init; }
    public required Visibility ActiveVisibility { get; init; }
    public required bool CanSwitch { get; init; }
}

public sealed class ThemePresetRow
{
    public required ThemePresetDto Preset { get; init; }
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string ModeText { get; init; }
    public required Brush AccentBrush { get; init; }
    public required Brush SidebarBrush { get; init; }
    public required Brush ChatBrush { get; init; }
}

public sealed partial class SettingsView : UserControl
{
    private AppState? _state;
    private Window? _window;
    private bool _updatingControls;
    private readonly List<AccountVm> _observedAccounts = new();

    public event EventHandler? ShortcutsRequested;

    public SettingsView()
    {
        InitializeComponent();
    }

    public void Bind(AppState state, Window window)
    {
        if (ReferenceEquals(_state, state) && ReferenceEquals(_window, window)) return;
        DetachState();
        _state = state;
        _window = window;
        _state.PropertyChanged += State_PropertyChanged;
        _state.Accounts.CollectionChanged += Accounts_CollectionChanged;
        _state.BlockedContacts.CollectionChanged += BlockedContacts_CollectionChanged;
        _state.ThemePresets.CollectionChanged += ThemePresets_CollectionChanged;
        _state.LoadSettingsData();
        RefreshAll();
    }

    private void DetachState()
    {
        if (_state is null) return;
        _state.PropertyChanged -= State_PropertyChanged;
        _state.Accounts.CollectionChanged -= Accounts_CollectionChanged;
        _state.BlockedContacts.CollectionChanged -= BlockedContacts_CollectionChanged;
        _state.ThemePresets.CollectionChanged -= ThemePresets_CollectionChanged;
        ObserveAccounts(Array.Empty<AccountVm>());
    }

    private void State_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(AppState.Settings):
                RefreshSettingsControls();
                PopulateDeviceSelectors();
                break;
            case nameof(AppState.Privacy):
                RefreshPrivacyControls();
                break;
            case nameof(AppState.StorageStats):
                RefreshStorageStats();
                break;
            case nameof(AppState.UpdateStatus):
                RefreshUpdateStatus();
                break;
            case nameof(AppState.CallDevices):
                PopulateDeviceSelectors();
                break;
            case nameof(AppState.ActiveAccountId):
            case nameof(AppState.ActiveAccount):
                RefreshAccounts();
                break;
            case "":
                RefreshAll();
                break;
        }
    }

    private void Accounts_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => RefreshAccounts();

    private void BlockedContacts_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => RefreshBlockedContacts();

    private void ThemePresets_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => RefreshThemePresets();

    private void RefreshAll()
    {
        RefreshAccounts();
        RefreshSettingsControls();
        RefreshThemePresets();
        RefreshPrivacyControls();
        RefreshBlockedContacts();
        PopulateDeviceSelectors();
        RefreshStorageStats();
        RefreshUpdateStatus();
    }

    private void RefreshAccounts()
    {
        var state = _state;
        if (state is null) return;

        ObserveAccounts(state.Accounts);
        AccountsList.ItemsSource = state.Accounts.Select(account =>
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(account.Phone)) parts.Add(account.Phone!);
            parts.Add(account.LinkStatus);
            if (account.UnreadChats > 0) parts.Add($"{account.UnreadChats} unread");
            var active = account.Active || account.Id == state.ActiveAccountId;
            return new SettingsAccountRow
            {
                Account = account,
                DisplayName = account.DisplayName,
                AvatarPath = account.AvatarPath,
                DetailText = string.Join(" • ", parts),
                ActiveVisibility = active ? Visibility.Visible : Visibility.Collapsed,
                CanSwitch = !active,
            };
        }).ToList();

        var active = state.ActiveAccount;
        if (active is not null)
        {
            if (ProfileNameBox.FocusState == FocusState.Unfocused) ProfileNameBox.Text = active.Name;
            if (ProfileAboutBox.FocusState == FocusState.Unfocused) ProfileAboutBox.Text = active.About ?? "";
        }
    }

    private void ObserveAccounts(IEnumerable<AccountVm> accounts)
    {
        foreach (var account in _observedAccounts)
        {
            account.PropertyChanged -= Account_PropertyChanged;
        }
        _observedAccounts.Clear();
        foreach (var account in accounts)
        {
            account.PropertyChanged += Account_PropertyChanged;
            _observedAccounts.Add(account);
        }
    }

    private void Account_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (!_updatingControls) RefreshAccounts();
    }

    private void RefreshSettingsControls()
    {
        var state = _state;
        if (state is null) return;
        var settings = state.Settings;

        _updatingControls = true;
        try
        {
            SelectComboByTag(ThemeModeBox, settings.Theme, fallbackIndex: 0);
            WallpaperDoodlesSwitch.IsOn = settings.WallpaperDoodles;
            ZoomSlider.Value = Math.Clamp(settings.Zoom, 0.8f, 1.5f);
            ZoomValueText.Text = $"{settings.Zoom:0.##}×";

            NotificationsSwitch.IsOn = settings.NotificationsEnabled;
            NotificationPreviewSwitch.IsOn = settings.NotificationPreview;
            SelectComboByTag(NotificationSoundBox, settings.NotificationSound, fallbackIndex: 0);

            GroupCallsSwitch.IsOn = settings.GroupCallsEnabled;
            ChatExportSwitch.IsOn = settings.ChatExportAllowed;
            PrefetchHistorySwitch.IsOn = settings.PrefetchHistory;

            if (ProxyBox.FocusState == FocusState.Unfocused) ProxyBox.Text = settings.Proxy;
            SelectComboByTag(LanguageBox, settings.Language, fallbackIndex: 0);
            AutostartSwitch.IsOn = settings.Autostart;
            StartHiddenSwitch.IsOn = settings.StartHidden;
            MinimizeToTraySwitch.IsOn = settings.MinimizeToTray;
            SelectComboByTag(AutoLockBox, settings.AutoLock, fallbackIndex: 0);

            DownloadFolderText.Text = string.IsNullOrWhiteSpace(settings.DownloadDir)
                ? "System Downloads folder"
                : settings.DownloadDir;

            RemoveAppLockButton.IsEnabled = state.AppLockConfigured;
            SetAppLockButton.Content = state.AppLockConfigured ? "Change passcode" : "Set passcode";
        }
        finally
        {
            _updatingControls = false;
        }

        RefreshSelectedThemeText();
    }

    private void RefreshThemePresets()
    {
        var state = _state;
        if (state is null) return;
        ThemePresetList.ItemsSource = state.ThemePresets.Select(preset => new ThemePresetRow
        {
            Preset = preset,
            Id = preset.Id,
            Name = preset.Name,
            ModeText = preset.Dark ? "Dark" : "Light",
            AccentBrush = BrushFromHex(preset.Accent, Color.FromArgb(255, 0, 168, 132)),
            SidebarBrush = BrushFromHex(preset.Sidebar, Color.FromArgb(255, 17, 27, 33)),
            ChatBrush = BrushFromHex(preset.Chat, Color.FromArgb(255, 11, 20, 26)),
        }).ToList();
        RefreshSelectedThemeText();
    }

    private static Brush BrushFromHex(string? hex, Color fallback)
        => ThemeService.TryParseHex(hex, out var color) ? new SolidColorBrush(color) : new SolidColorBrush(fallback);

    private void RefreshSelectedThemeText()
    {
        var state = _state;
        if (state is null) return;
        var custom = state.Settings.CustomTheme;
        var preset = state.ThemePresets.FirstOrDefault(p => p.Id == custom);
        SelectedThemeText.Text = preset is null
            ? "Using the default WapFast theme."
            : $"Using {preset.Name}.";
    }

    private void RefreshPrivacyControls()
    {
        var state = _state;
        if (state is null) return;
        var privacy = state.Privacy;
        _updatingControls = true;
        try
        {
            ReadReceiptsSwitch.IsOn = privacy.ReadReceipts;
            SelectComboByTag(LastSeenBox, privacy.LastSeen, fallbackIndex: 1);
            SelectComboByTag(OnlineBox, privacy.Online, fallbackIndex: 0);
            SelectComboByTag(ProfilePhotoBox, privacy.ProfilePhoto, fallbackIndex: 1);
            SelectComboByTag(AboutPrivacyBox, privacy.About, fallbackIndex: 1);
            SelectComboByTag(GroupsPrivacyBox, privacy.Groups, fallbackIndex: 1);
        }
        finally
        {
            _updatingControls = false;
        }
    }

    private void RefreshBlockedContacts()
    {
        var state = _state;
        if (state is null) return;
        BlockedList.ItemsSource = state.BlockedContacts;
        NoBlockedText.Visibility = state.BlockedContacts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void PopulateDeviceSelectors()
    {
        var state = _state;
        if (state is null) return;
        _updatingControls = true;
        try
        {
            var devices = state.CallDevices;
            SettingsMicBox.ItemsSource = devices.Microphones;
            SettingsSpeakerBox.ItemsSource = devices.Speakers;
            SettingsCameraBox.ItemsSource = devices.Cameras;
            SelectDevice(SettingsMicBox, state.Settings.CallMicId, devices.Microphones);
            SelectDevice(SettingsSpeakerBox, state.Settings.CallSpeakerId, devices.Speakers);
            SelectDevice(SettingsCameraBox, state.Settings.CallCameraId, devices.Cameras);
        }
        finally
        {
            _updatingControls = false;
        }
    }

    private static void SelectDevice(ComboBox box, string? preferredId, List<AudioDeviceDto> devices)
    {
        box.SelectedItem = devices.FirstOrDefault(d => d.Id == preferredId)
            ?? devices.FirstOrDefault(d => d.IsDefault)
            ?? devices.FirstOrDefault();
    }

    private void RefreshStorageStats()
    {
        var stats = _state?.StorageStats ?? new StorageStatsDto();
        ImagesSizeText.Text = FormatBytes(stats.Images);
        VideosSizeText.Text = FormatBytes(stats.Videos);
        AudioSizeText.Text = FormatBytes(stats.Audio);
        DocumentsSizeText.Text = FormatBytes(stats.Documents);
        StickersSizeText.Text = FormatBytes(stats.Stickers);
        AvatarsSizeText.Text = FormatBytes(stats.Avatars);
        TotalCacheText.Text = $"Total cache: {FormatBytes(stats.Total)}";
    }

    private static string FormatBytes(ulong bytes) => MessageItemVm.FormatSize(bytes);

    private void RefreshUpdateStatus()
    {
        var state = _state;
        if (state is null) return;
        var update = state.UpdateStatus;
        VersionText.Text = $"Version {state.Version}";

        UpdateStatusText.Text = update.State switch
        {
            "checking" => "Checking for updates…",
            "up_to_date" => "WapFast is up to date.",
            "available" when update.Unsupported is { Length: > 0 } unsupported
                => $"Version {update.LatestVersion ?? "unknown"} is available. {unsupported}",
            "available" => $"Version {update.LatestVersion ?? "unknown"} is available.",
            "downloading" => $"Downloading update… {update.DownloadPercent ?? 0}%",
            "ready" => "The update is ready to install.",
            "installing" => "Installing the update…",
            "error" => $"Update failed: {update.Error ?? "unknown error"}",
            _ => "Check whether a newer WapFast release is available.",
        };
        CheckUpdatesButton.IsEnabled = update.State is not "checking" and not "downloading" and not "installing";
        // The one button follows the update through its states: download
        // what a check found, restart once it is verified and staged. A copy
        // that cannot update itself offers the release page instead.
        var actionable = update.State is "available" or "ready";
        DownloadUpdateButton.Visibility = actionable
            ? Visibility.Visible
            : Visibility.Collapsed;
        DownloadUpdateButton.IsEnabled = actionable;
        DownloadUpdateButton.Content = (update.State, update.Unsupported) switch
        {
            ("ready", _) => "Restart to update",
            ("available", { Length: > 0 }) => "Download from the release page",
            _ => "Download update",
        };
    }

    private static void SelectComboByTag(ComboBox box, string? tag, int fallbackIndex)
    {
        for (var i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is ComboBoxItem item && string.Equals(item.Tag as string, tag, StringComparison.OrdinalIgnoreCase))
            {
                box.SelectedIndex = i;
                return;
            }
        }
        box.SelectedIndex = box.Items.Count > fallbackIndex ? fallbackIndex : -1;
    }

    private SettingsDto CloneSettings()
    {
        var settings = _state?.Settings ?? new SettingsDto();
        var json = JsonSerializer.Serialize(settings, CoreJson.Options);
        return JsonSerializer.Deserialize<SettingsDto>(json, CoreJson.Options) ?? new SettingsDto();
    }

    private void UpdateSettings(Action<SettingsDto> change)
    {
        if (_state is null || _updatingControls) return;
        var updated = CloneSettings();
        change(updated);
        _state.UpdateSettings(updated);
    }

    private void SwitchAccount_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: SettingsAccountRow row })
        {
            _state?.SwitchAccount(row.Account.Id);
        }
    }

    private void AddAccount_Click(object sender, RoutedEventArgs e) => _state?.AddAccount();

    private void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        var name = string.IsNullOrWhiteSpace(ProfileNameBox.Text) ? null : ProfileNameBox.Text.Trim();
        var about = string.IsNullOrWhiteSpace(ProfileAboutBox.Text) ? null : ProfileAboutBox.Text.Trim();
        _state?.UpdateProfile(name, about);
    }

    private async void UnlinkAccount_Click(object sender, RoutedEventArgs e)
    {
        if (_state is null) return;
        if (await ConfirmAsync("Unlink device?", "This WhatsApp account will be unlinked from WapFast.", "Unlink"))
        {
            _state.Unlink();
        }
    }

    private async void RemoveAccount_Click(object sender, RoutedEventArgs e)
    {
        var state = _state;
        var account = state?.ActiveAccount;
        if (state is null || account is null) return;
        if (await ConfirmAsync("Remove account?", $"Remove {account.DisplayName} and its local data from this device?", "Remove account"))
        {
            state.RemoveAccount(account.Id);
        }
    }

    private void ThemeModeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => UpdateSettings(settings => settings.Theme = SelectedTag(ThemeModeBox) ?? "system");

    private void ThemePreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ThemePresetRow row })
        {
            UpdateSettings(settings => settings.CustomTheme = row.Id);
        }
    }

    private void WallpaperDoodlesSwitch_Toggled(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.WallpaperDoodles = WallpaperDoodlesSwitch.IsOn);

    private void ZoomSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (ZoomValueText is null) return;
        ZoomValueText.Text = $"{ZoomSlider.Value:0.##}×";
        if (_updatingControls) return;
        UpdateSettings(settings => settings.Zoom = (float)Math.Round(ZoomSlider.Value, 2));
    }

    private void ReadReceiptsSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (!_updatingControls) _state?.SetReadReceipts(ReadReceiptsSwitch.IsOn);
    }

    private void PrivacyBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingControls || _state is null || sender is not ComboBox box) return;
        var category = box.Tag as string;
        var value = SelectedTag(box);
        if (!string.IsNullOrWhiteSpace(category) && !string.IsNullOrWhiteSpace(value))
        {
            _state.SetPrivacy(category, value);
        }
    }

    private void SetAppLock_Click(object sender, RoutedEventArgs e)
    {
        if (_state is null) return;
        var passcode = AppLockPasswordBox.Password;
        if (string.IsNullOrWhiteSpace(passcode))
        {
            _state.ShowToast("Enter a passcode first.", isError: true);
            return;
        }
        _state.SetAppLockPasscode(passcode);
        AppLockPasswordBox.Password = "";
    }

    private async void RemoveAppLock_Click(object sender, RoutedEventArgs e)
    {
        if (_state is null) return;
        if (await ConfirmAsync("Remove app lock?", "WapFast will no longer ask for a passcode.", "Remove"))
        {
            _state.SetAppLockPasscode(null);
        }
    }

    private void AutoLockBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => UpdateSettings(settings => settings.AutoLock = SelectedTag(AutoLockBox) ?? "off");

    private void UnblockContact_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: ContactDto contact })
        {
            _state?.SetBlocked(contact.Id, blocked: false);
        }
    }

    private void NotificationsSwitch_Toggled(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.NotificationsEnabled = NotificationsSwitch.IsOn);

    private void NotificationPreviewSwitch_Toggled(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.NotificationPreview = NotificationPreviewSwitch.IsOn);

    private void NotificationSoundBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => UpdateSettings(settings => settings.NotificationSound = SelectedTag(NotificationSoundBox) ?? "default");

    private void RefreshDevices_Click(object sender, RoutedEventArgs e) => _state?.RefreshCallDevices();

    private void SettingsMicBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SettingsMicBox.SelectedItem is AudioDeviceDto device)
        {
            UpdateSettings(settings => settings.CallMicId = device.Id);
        }
    }

    private void SettingsSpeakerBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SettingsSpeakerBox.SelectedItem is AudioDeviceDto device)
        {
            UpdateSettings(settings => settings.CallSpeakerId = device.Id);
        }
    }

    private void SettingsCameraBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SettingsCameraBox.SelectedItem is AudioDeviceDto device)
        {
            UpdateSettings(settings => settings.CallCameraId = device.Id);
        }
    }

    private void GroupCallsSwitch_Toggled(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.GroupCallsEnabled = GroupCallsSwitch.IsOn);

    private async void ChangeDownloadFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_state is null || _window is null) return;
        var folder = await MediaHelper.PickFolderAsync(_window);
        if (!string.IsNullOrWhiteSpace(folder))
        {
            UpdateSettings(settings => settings.DownloadDir = folder);
        }
    }

    private void ClearMediaCache_Click(object sender, RoutedEventArgs e) => _state?.ClearMediaCache();

    private void ChatExportSwitch_Toggled(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.ChatExportAllowed = ChatExportSwitch.IsOn);

    private void PrefetchHistorySwitch_Toggled(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.PrefetchHistory = PrefetchHistorySwitch.IsOn);

    private void SaveProxy_Click(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.Proxy = ProxyBox.Text.Trim());

    private void LanguageBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => UpdateSettings(settings => settings.Language = SelectedTag(LanguageBox) ?? "system");

    private void AutostartSwitch_Toggled(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.Autostart = AutostartSwitch.IsOn);

    private void StartHiddenSwitch_Toggled(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.StartHidden = StartHiddenSwitch.IsOn);

    private void MinimizeToTraySwitch_Toggled(object sender, RoutedEventArgs e)
        => UpdateSettings(settings => settings.MinimizeToTray = MinimizeToTraySwitch.IsOn);

    private void CheckUpdates_Click(object sender, RoutedEventArgs e) => _state?.CheckForUpdates();

    private async void DownloadUpdate_Click(object sender, RoutedEventArgs e)
    {
        var state = _state;
        if (state is null) return;
        var update = state.UpdateStatus;
        // The one button follows the update through its states: restart into
        // a staged download, download what a check found, or open the release
        // page for a copy that cannot update itself.
        if (update.State == "ready")
        {
            state.InstallUpdate();
            return;
        }
        if (update.State == "available" && update.Unsupported is { Length: > 0 })
        {
            if (update.Url is { Length: > 0 } url && Uri.TryCreate(url, UriKind.Absolute, out var page))
            {
                await Windows.System.Launcher.LaunchUriAsync(page);
            }
            return;
        }
        state.DownloadUpdate();
    }

    private void Shortcuts_Click(object sender, RoutedEventArgs e)
        => ShortcutsRequested?.Invoke(this, EventArgs.Empty);

    private static string? SelectedTag(ComboBox box)
        => (box.SelectedItem as ComboBoxItem)?.Tag as string;

    private async Task<bool> ConfirmAsync(string title, string content, string primaryText)
    {
        if (XamlRoot is null) return false;
        try
        {
            var dialog = new ContentDialog
            {
                Title = title,
                Content = content,
                PrimaryButtonText = primaryText,
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot,
            };
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        catch
        {
            return false;
        }
    }
}
