using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using WapFast.WinUI.Models;
using WapFast.WinUI.Services;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Views;

public sealed class InfoMediaTile
{
    public required MessageDto Message { get; init; }
    public required ImageSource? Thumbnail { get; init; }
    public required string KindGlyph { get; init; }
}

public sealed class InfoDocRow
{
    public required MessageDto Message { get; init; }
    public required string FileName { get; init; }
    public required string DetailText { get; init; }
}

public sealed class InfoLinkRow
{
    public required ChatLinkDto Link { get; init; }
    public required string Title { get; init; }
    public required string Url { get; init; }
}

public sealed class InfoParticipantRow
{
    public required ContactDto Contact { get; init; }
    public required string Name { get; init; }
    public required string? AvatarPath { get; init; }
    public required string Phone { get; init; }
    public required string AdminText { get; init; }
    public required Visibility AdminVisibility { get; init; }
    public required Visibility ManageVisibility { get; init; }
}

public sealed partial class InfoPanelView : UserControl
{
    private enum SharedTab
    {
        Media,
        Docs,
        Links,
    }

    private AppState? _state;
    private Window? _window;
    private ChatItemVm? _observedChat;
    private SharedTab _sharedTab = SharedTab.Media;
    private bool _updatingControls;
    private bool _syncingSharedTab;
    private bool _editingName;
    private bool _editingDescription;
    private string? _editingDescriptionChatId;

    public event EventHandler? CloseRequested;
    public event EventHandler? ManageLabelsRequested;

    public InfoPanelView()
    {
        InitializeComponent();
        _syncingSharedTab = true;
        try
        {
            SharedTabBar.SelectedItem = MediaTabItem;
        }
        finally
        {
            _syncingSharedTab = false;
        }
    }

    public void Bind(AppState state, Window window)
    {
        if (ReferenceEquals(_state, state) && ReferenceEquals(_window, window)) return;
        DetachState();
        _state = state;
        _window = window;
        _state.OpenChatChanged += OpenChatChanged;
        _state.PropertyChanged += State_PropertyChanged;
        _state.OpenChatParticipants.CollectionChanged += Participants_CollectionChanged;
        _state.Labels.CollectionChanged += Labels_CollectionChanged;
        _state.Contacts.CollectionChanged += Contacts_CollectionChanged;
        AttachChat(_state.OpenChat);
        RefreshAll();
    }

    private void DetachState()
    {
        if (_state is null) return;
        _state.OpenChatChanged -= OpenChatChanged;
        _state.PropertyChanged -= State_PropertyChanged;
        _state.OpenChatParticipants.CollectionChanged -= Participants_CollectionChanged;
        _state.Labels.CollectionChanged -= Labels_CollectionChanged;
        _state.Contacts.CollectionChanged -= Contacts_CollectionChanged;
        AttachChat(null);
    }

    private void OpenChatChanged(ChatItemVm? chat)
    {
        _editingDescription = false;
        _editingDescriptionChatId = null;
        AttachChat(chat);
        RefreshAll();
    }

    private void AttachChat(ChatItemVm? chat)
    {
        if (_observedChat is not null)
        {
            _observedChat.PropertyChanged -= ObservedChat_PropertyChanged;
        }
        _observedChat = chat;
        if (_observedChat is not null)
        {
            _observedChat.PropertyChanged += ObservedChat_PropertyChanged;
        }
    }

    private void ObservedChat_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
        => RefreshAll();

    private void State_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.OpenChatMedia) or nameof(AppState.Settings) or "")
        {
            RefreshAll();
        }
    }

    private void Participants_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RefreshParticipants();

    private void Labels_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RefreshChatSettings();

    private void Contacts_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RefreshProfile();

    private void RefreshAll()
    {
        RefreshProfile();
        RefreshMedia();
        RefreshParticipants();
        RefreshChatSettings();
        RefreshDangerActions();
    }

    private ChatItemVm? CurrentChat => _state?.OpenChat;

    private void RefreshProfile()
    {
        var state = _state;
        var chat = CurrentChat;
        if (state is null || chat is null)
        {
            HeaderText.Text = "Chat info";
            DisplayNameText.Text = "";
            ProfileSubtitleText.Text = "";
            AboutText.Text = "";
            AboutText.Visibility = Visibility.Collapsed;
            AboutEmptyText.Visibility = Visibility.Collapsed;
            _editingDescription = false;
            _editingDescriptionChatId = null;
            UpdateDescriptionVisualState();
            return;
        }

        var isGroup = chat.IsGroup;
        HeaderText.Text = isGroup ? "Group info" : "Contact info";
        ProfileAvatar.DisplayName = chat.Name;
        ProfileAvatar.AvatarPath = chat.AvatarPath;
        DisplayNameText.Text = chat.Name;
        if (!_editingName)
        {
            NameEditBox.Text = chat.Name;
        }

        var contact = state.Contacts.FirstOrDefault(c =>
            c.Id == chat.Id ||
            (!string.IsNullOrWhiteSpace(chat.Data.Phone) && c.Phone == chat.Data.Phone));

        ProfileSubtitleText.Text = isGroup
            ? $"{Math.Max(chat.Data.ParticipantCount, state.OpenChatParticipants.Count)} participants"
            : (chat.Data.Phone ?? contact?.Phone ?? "");

        AboutTitleText.Text = isGroup ? "Group description" : "About";
        var aboutText = isGroup
            ? chat.Data.Description
            : contact?.About ?? chat.Data.Description;
        var hasAboutText = !string.IsNullOrWhiteSpace(aboutText);
        AboutText.Text = hasAboutText ? aboutText! : "";
        AboutText.Visibility = hasAboutText ? Visibility.Visible : Visibility.Collapsed;
        AboutEmptyText.Text = isGroup ? "Add a description" : "No about information";
        AboutEmptyText.Visibility = hasAboutText ? Visibility.Collapsed : Visibility.Visible;
        if (_editingDescription && _editingDescriptionChatId != chat.Id)
        {
            _editingDescription = false;
            _editingDescriptionChatId = null;
        }
        if (!_editingDescription)
        {
            DescriptionEditBox.Text = aboutText ?? "";
        }
        UpdateDescriptionVisualState();

        FavoriteButtonText.Text = chat.Favorite ? "Unfavorite" : "Favorite";
    }

    private void RefreshMedia()
    {
        var state = _state;
        var chat = CurrentChat;
        var summary = state?.OpenChatMedia;
        var valid = state is not null && chat is not null && summary is not null && summary.ChatId == chat.Id;

        var mediaRows = valid
            ? summary!.Media.Select(CreateMediaTile).ToList()
            : new List<InfoMediaTile>();
        var docRows = valid
            ? summary!.Docs.Select(CreateDocRow).ToList()
            : new List<InfoDocRow>();
        var linkRows = valid
            ? summary!.Links.Select(CreateLinkRow).ToList()
            : new List<InfoLinkRow>();

        MediaGrid.ItemsSource = mediaRows;
        DocsList.ItemsSource = docRows;
        LinksList.ItemsSource = linkRows;
        MediaEmptyText.Visibility = mediaRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        DocsEmptyText.Visibility = docRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        LinksEmptyText.Visibility = linkRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateSharedTabVisuals();
    }

    private static InfoMediaTile CreateMediaTile(MessageDto message)
    {
        var thumbnailPath = message.ThumbnailPath;
        if (string.IsNullOrWhiteSpace(thumbnailPath) && message.Kind == "image")
        {
            thumbnailPath = message.MediaPath;
        }

        var glyph = message.Kind switch
        {
            "image" => "\uE91B",       // Photo
            "video" => "\uE714",       // Video
            "video_note" => "\uE714",  // Video
            "audio" or "voice" => "\uEC4F", // Music note
            "sticker" => "\uF4AA",     // Sticker
            _ => "\uE8A5",             // Document
        };
        return new InfoMediaTile
        {
            Message = message,
            Thumbnail = MediaHelper.LoadBitmap(thumbnailPath, 184) ?? MediaHelper.LoadBitmapBase64(message.ThumbnailBase64),
            KindGlyph = glyph,
        };
    }

    private static InfoDocRow CreateDocRow(MessageDto message)
    {
        var size = MessageItemVm.FormatSize(message.FileSize);
        var mime = string.IsNullOrWhiteSpace(message.Mime) ? "Document" : message.Mime!;
        var detail = string.IsNullOrWhiteSpace(size) ? mime : $"{mime} • {size}";
        return new InfoDocRow
        {
            Message = message,
            FileName = string.IsNullOrWhiteSpace(message.FileName) ? "Document" : message.FileName!,
            DetailText = detail,
        };
    }

    private static InfoLinkRow CreateLinkRow(ChatLinkDto link)
        => new()
        {
            Link = link,
            Title = string.IsNullOrWhiteSpace(link.Title) ? link.Url : link.Title!,
            Url = link.Url,
        };

    private void RefreshParticipants()
    {
        var state = _state;
        var chat = CurrentChat;
        if (state is null || chat is null || !chat.IsGroup)
        {
            ParticipantsCard.Visibility = Visibility.Collapsed;
            ParticipantsList.ItemsSource = null;
            return;
        }

        ParticipantsCard.Visibility = Visibility.Visible;
        ParticipantsHeaderText.Text = $"Participants • {Math.Max(chat.Data.ParticipantCount, state.OpenChatParticipants.Count)}";
        var canManage = chat.Data.AmAdmin;
        ParticipantsList.ItemsSource = state.OpenChatParticipants.Select(p => new InfoParticipantRow
        {
            Contact = p,
            Name = string.IsNullOrWhiteSpace(p.Name) ? (p.Phone ?? p.Id) : p.Name,
            AvatarPath = p.AvatarPath,
            Phone = p.Phone ?? "",
            AdminText = p.IsSuperAdmin ? "Owner" : "Admin",
            AdminVisibility = p.IsAdmin || p.IsSuperAdmin ? Visibility.Visible : Visibility.Collapsed,
            ManageVisibility = canManage && !p.IsSuperAdmin ? Visibility.Visible : Visibility.Collapsed,
        }).ToList();
    }

    private void RefreshChatSettings()
    {
        var state = _state;
        var chat = CurrentChat;
        if (state is null || chat is null) return;

        _updatingControls = true;
        try
        {
            DisappearingBox.SelectedIndex = chat.Data.DisappearingSeconds switch
            {
                null or 0 => 0,
                86400 => 1,
                604800 => 2,
                7776000 => 3,
                _ => -1,
            };
            LockSwitch.IsOn = chat.Locked;
            MuteSwitch.IsOn = chat.Muted;
        }
        finally
        {
            _updatingControls = false;
        }

        var names = chat.Data.Labels.Select(id =>
            state.Labels.FirstOrDefault(l => l.Id == id)?.Name ?? id).ToList();
        LabelsText.Text = names.Count == 0 ? "No labels" : string.Join(", ", names);
    }

    private void RefreshDangerActions()
    {
        var state = _state;
        var chat = CurrentChat;
        if (state is null || chat is null) return;
        var direct = !chat.IsGroup && !chat.IsBroadcast;
        BlockCard.Visibility = direct ? Visibility.Visible : Visibility.Collapsed;
        BlockTitleText.Text = chat.Blocked ? "Blocked contact" : "Block contact";
        BlockButton.Content = chat.Blocked ? "Unblock" : "Block";
        LeaveGroupCard.Visibility = chat.IsGroup ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateSharedTabVisuals()
    {
        MediaPanel.Visibility = _sharedTab == SharedTab.Media ? Visibility.Visible : Visibility.Collapsed;
        DocsPanel.Visibility = _sharedTab == SharedTab.Docs ? Visibility.Visible : Visibility.Collapsed;
        LinksPanel.Visibility = _sharedTab == SharedTab.Links ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateDescriptionVisualState()
    {
        var canEditDescription = CurrentChat?.IsGroup == true;
        if (!canEditDescription)
        {
            _editingDescription = false;
            _editingDescriptionChatId = null;
        }

        var editing = _editingDescription && canEditDescription;
        DescriptionReadPanel.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
        DescriptionEditPanel.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
        EditDescriptionButton.Visibility = canEditDescription && !editing ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
        => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void ManageLabels_Click(object sender, RoutedEventArgs e)
        => ManageLabelsRequested?.Invoke(this, EventArgs.Empty);

    private void EditName_Click(object sender, RoutedEventArgs e)
    {
        var chat = CurrentChat;
        if (chat is null) return;
        _editingName = true;
        NameEditBox.Text = chat.Name;
        DisplayNameText.Visibility = Visibility.Collapsed;
        EditNameButton.Visibility = Visibility.Collapsed;
        NameEditBox.Visibility = Visibility.Visible;
        NameEditActions.Visibility = Visibility.Visible;
        NameEditBox.Focus(FocusState.Programmatic);
        NameEditBox.SelectAll();
    }

    private void SaveName_Click(object sender, RoutedEventArgs e)
    {
        var state = _state;
        var chat = CurrentChat;
        if (state is null || chat is null) return;
        var name = NameEditBox.Text.Trim();
        if (!string.IsNullOrWhiteSpace(name) && name != chat.Name)
        {
            if (chat.IsGroup) state.UpdateGroupSubject(chat.Id, name);
            else state.RenameContact(chat.Id, name);
        }
        FinishNameEdit();
    }

    private void CancelName_Click(object sender, RoutedEventArgs e) => FinishNameEdit();

    private void FinishNameEdit()
    {
        _editingName = false;
        DisplayNameText.Visibility = Visibility.Visible;
        EditNameButton.Visibility = Visibility.Visible;
        NameEditBox.Visibility = Visibility.Collapsed;
        NameEditActions.Visibility = Visibility.Collapsed;
        RefreshProfile();
    }

    private void EditDescription_Click(object sender, RoutedEventArgs e)
    {
        var chat = CurrentChat;
        if (chat is null || !chat.IsGroup) return;
        _editingDescription = true;
        _editingDescriptionChatId = chat.Id;
        DescriptionEditBox.Text = chat.Data.Description ?? "";
        UpdateDescriptionVisualState();
        DescriptionEditBox.Focus(FocusState.Programmatic);
        DescriptionEditBox.SelectAll();
    }

    private void SaveDescription_Click(object sender, RoutedEventArgs e)
    {
        var state = _state;
        var chat = CurrentChat;
        if (state is null || chat is null || !chat.IsGroup) return;
        state.UpdateGroupDescription(chat.Id, DescriptionEditBox.Text.Trim());
        FinishDescriptionEdit();
    }

    private void CancelDescription_Click(object sender, RoutedEventArgs e) => FinishDescriptionEdit();

    private void FinishDescriptionEdit()
    {
        _editingDescription = false;
        _editingDescriptionChatId = null;
        UpdateDescriptionVisualState();
        RefreshProfile();
    }

    private void VoiceCall_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentChat is { } chat) _state?.StartCall(chat.Id, video: false);
    }

    private void VideoCall_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentChat is { } chat) _state?.StartCall(chat.Id, video: true);
    }

    private void MuteSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_updatingControls || CurrentChat is not { } chat) return;
        _state?.MuteChat(chat.Id, MuteSwitch.IsOn ? 0L : null);
    }

    private void FavoriteChat_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentChat is { } chat)
        {
            _state?.ToggleFavoriteChat(chat.Id, !chat.Favorite);
        }
    }

    private void SharedTabBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_syncingSharedTab || sender.SelectedItem is not SelectorBarItem { Tag: string tag }) return;
        _sharedTab = tag switch
        {
            "docs" => SharedTab.Docs,
            "links" => SharedTab.Links,
            _ => SharedTab.Media,
        };
        UpdateSharedTabVisuals();
    }

    private void MediaGrid_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not InfoMediaTile tile) return;
        var path = tile.Message.MediaPath ?? tile.Message.ThumbnailPath;
        if (!string.IsNullOrWhiteSpace(path))
        {
            _state?.RequestImagePreview(path, tile.Message.Caption ?? tile.Message.Text);
        }
    }

    private void DocsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is InfoDocRow row && !string.IsNullOrWhiteSpace(row.Message.MediaPath))
        {
            MediaHelper.OpenExternal(row.Message.MediaPath!);
        }
    }

    private void LinksList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is InfoLinkRow row)
        {
            MediaHelper.OpenExternal(row.Url);
        }
    }

    private void ParticipantActions_Click(object sender, RoutedEventArgs e)
    {
        if (_state is null || CurrentChat is not { } chat) return;
        if (sender is not Button { Tag: InfoParticipantRow row } button) return;

        var flyout = new MenuFlyout();
        var adminItem = new MenuFlyoutItem
        {
            Text = row.Contact.IsAdmin ? "Dismiss admin" : "Make admin",
        };
        adminItem.Click += (_, _) => _state.GroupParticipantAction(
            chat.Id,
            row.Contact.Id,
            row.Contact.IsAdmin ? "dismiss_admin" : "make_admin");
        flyout.Items.Add(adminItem);

        var removeItem = new MenuFlyoutItem { Text = "Remove from group" };
        removeItem.Click += (_, _) => _state.GroupParticipantAction(chat.Id, row.Contact.Id, "remove");
        flyout.Items.Add(removeItem);
        flyout.ShowAt(button);
    }

    private void DisappearingBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_updatingControls || _state is null || CurrentChat is not { } chat) return;
        if (DisappearingBox.SelectedItem is ComboBoxItem { Tag: string tag } &&
            uint.TryParse(tag, out var seconds))
        {
            _state.SetDisappearing(chat.Id, seconds);
        }
    }

    private void LockSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_updatingControls || _state is null || CurrentChat is not { } chat) return;
        _state.ToggleLockChat(chat.Id, LockSwitch.IsOn);
    }

    private void ExportText_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentChat is { } chat) _state?.ExportChat(chat.Id, includeMedia: false);
    }

    private void ExportMedia_Click(object sender, RoutedEventArgs e)
    {
        if (CurrentChat is { } chat) _state?.ExportChat(chat.Id, includeMedia: true);
    }

    private async void Block_Click(object sender, RoutedEventArgs e)
    {
        var state = _state;
        if (state is null || CurrentChat is not { } chat) return;
        var block = !chat.Blocked;
        if (!block || await ConfirmAsync(
                "Block contact?",
                $"{chat.Name} will no longer be able to call you or send you messages.",
                "Block"))
        {
            state.SetBlocked(chat.Id, block);
        }
    }

    private async void ClearChat_Click(object sender, RoutedEventArgs e)
    {
        if (_state is null || CurrentChat is not { } chat) return;
        if (await ConfirmAsync("Clear chat?", $"Clear all messages in {chat.Name}? This cannot be undone.", "Clear chat"))
        {
            _state.ClearChat(chat.Id);
        }
    }

    private async void LeaveGroup_Click(object sender, RoutedEventArgs e)
    {
        if (_state is null || CurrentChat is not { } chat) return;
        if (await ConfirmAsync("Leave group?", $"Leave {chat.Name}?", "Leave group"))
        {
            _state.LeaveGroup(chat.Id);
        }
    }

    private async void DeleteChat_Click(object sender, RoutedEventArgs e)
    {
        if (_state is null || CurrentChat is not { } chat) return;
        if (await ConfirmAsync("Delete chat?", $"Delete {chat.Name} from this device? This cannot be undone.", "Delete chat"))
        {
            _state.DeleteChat(chat.Id);
        }
    }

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
