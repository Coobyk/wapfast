using System.Collections.Specialized;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WapFast.WinUI.Models;
using WapFast.WinUI.Services;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Views;

public sealed partial class ChatListView : UserControl
{
    private AppState? _state;
    private Window? _window;
    private bool _updatingSearch;
    private bool _syncingFilterBar;
    private bool _syncingChatSelection;

    public event Action? NewChatRequested;
    public event Action? ManageLabelsRequested;

    public ChatListView()
    {
        InitializeComponent();
        NewChatButton.Click += (_, _) => NewChatRequested?.Invoke();
        ManageLabelsButton.Click += (_, _) => ManageLabelsRequested?.Invoke();
        SearchHitsList.ItemClick += (_, e) =>
        {
            if (e.ClickedItem is MessageItemVm hit) _state?.SelectChat(hit.Chat, hit.Id);
        };
        StarredList.ItemClick += (_, e) =>
        {
            if (e.ClickedItem is StarredMessageDto starred) _state?.SelectChat(starred.ChatId, starred.Message.Id);
        };
    }

    public void Bind(AppState state, Window window)
    {
        if (_state is not null)
        {
            _state.PropertyChanged -= OnStatePropertyChanged;
            _state.Labels.CollectionChanged -= OnLabelsChanged;
            _state.SearchMessageHits.CollectionChanged -= OnSearchHitsChanged;
        }
        _state = state;
        _window = window;
        state.PropertyChanged -= OnStatePropertyChanged;
        state.PropertyChanged += OnStatePropertyChanged;
        state.Labels.CollectionChanged -= OnLabelsChanged;
        state.Labels.CollectionChanged += OnLabelsChanged;
        state.SearchMessageHits.CollectionChanged -= OnSearchHitsChanged;
        state.SearchMessageHits.CollectionChanged += OnSearchHitsChanged;
        state.FilteredChats.CollectionChanged -= OnFilteredChatsChanged;
        state.FilteredChats.CollectionChanged += OnFilteredChatsChanged;
        ChatsList.Loaded -= OnChatsListLoaded;
        ChatsList.Loaded += OnChatsListLoaded;

        ChatsList.ItemsSource = state.FilteredChats;
        SearchHitsList.ItemsSource = state.SearchMessageHits;
        StarredList.ItemsSource = state.StarredMessages;
        _updatingSearch = true;
        SearchBox.Text = state.ChatSearchQuery;
        _updatingSearch = false;
        RebuildFilterBar();
        Refresh();
        SyncChatSelection();
    }

    private void OnLabelsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildFilterBar();
    private void OnSearchHitsChanged(object? sender, NotifyCollectionChangedEventArgs e) => Refresh();

    private void OnFilteredChatsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // RefreshFilteredChats clears and refills the collection, which silently drops the
        // ListView's selection; re-assert it once the layout pass settles.
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, SyncChatSelection);
    }

    private void OnChatsListLoaded(object sender, RoutedEventArgs e) => SyncChatSelection();

    private void OnStatePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.CurrentPage) or nameof(AppState.ChatFilter) or nameof(AppState.ActiveLabelFilter))
        {
            UpdateFilterBarSelection();
            Refresh();
        }
        else if (e.PropertyName == nameof(AppState.ChatSearchQuery))
        {
            if (SearchBox.Text != _state?.ChatSearchQuery)
            {
                _updatingSearch = true;
                SearchBox.Text = _state?.ChatSearchQuery ?? "";
                _updatingSearch = false;
            }
            Refresh();
        }
        else if (e.PropertyName == nameof(AppState.OpenChat))
        {
            SyncChatSelection();
        }
    }

    private void Refresh()
    {
        if (_state is null) return;
        TitleText.Text = _state.CurrentPage switch
        {
            NavPage.Archived => "Archived",
            NavPage.Locked => "Locked",
            NavPage.Starred => "Starred",
            _ => "Chats",
        };

        var starred = _state.CurrentPage == NavPage.Starred;
        StarredList.Visibility = starred ? Visibility.Visible : Visibility.Collapsed;
        NormalContent.Visibility = starred ? Visibility.Collapsed : Visibility.Visible;
        if (starred) _state.LoadStarred();

        MessagesSection.Visibility = !string.IsNullOrWhiteSpace(_state.ChatSearchQuery) && _state.SearchMessageHits.Count > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void SearchBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (_updatingSearch || _state is null) return;
        if (args.Reason is AutoSuggestionBoxTextChangeReason.UserInput or AutoSuggestionBoxTextChangeReason.ProgrammaticChange)
        {
            _state.ChatSearchQuery = sender.Text;
        }
    }

    // ── SelectorBar filter chips ──────────────────────────────────────────

    private void RebuildFilterBar()
    {
        if (_state is null) return;
        _syncingFilterBar = true;
        try
        {
            FilterBar.Items.Clear();
            AddFilterItem("All", "chip:All");
            AddFilterItem("Unread", "chip:Unread");
            AddFilterItem("Private", "chip:Private");
            AddFilterItem("Favorites", "chip:Favorites");
            AddFilterItem("Groups", "chip:Groups");
            AddFilterItem("Channels", "chip:Channels");
            foreach (var label in _state.Labels)
            {
                AddFilterItem(label.Name, $"label:{label.Id}");
            }
        }
        finally
        {
            _syncingFilterBar = false;
        }
        UpdateFilterBarSelection();
    }

    private void AddFilterItem(string text, string tag)
    {
        FilterBar.Items.Add(new SelectorBarItem { Text = text, Tag = tag });
    }

    private void UpdateFilterBarSelection()
    {
        if (_state is null) return;
        var wantedTag = _state.ActiveLabelFilter is string labelId
            ? $"label:{labelId}"
            : $"chip:{_state.ChatFilter}";

        _syncingFilterBar = true;
        try
        {
            var match = FilterBar.Items.OfType<SelectorBarItem>().FirstOrDefault(i => i.Tag as string == wantedTag);
            FilterBar.SelectedItem = match ?? FilterBar.Items.OfType<SelectorBarItem>().FirstOrDefault();
        }
        finally
        {
            _syncingFilterBar = false;
        }
    }

    private void FilterScroll_PointerWheelChanged(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        // ScrollViewer never translates the vertical mouse wheel into horizontal scrolling
        // on its own — do it manually so the filter chips can be wheeled through.
        var point = e.GetCurrentPoint(FilterScroll);
        var delta = point.Properties.MouseWheelDelta;
        if (delta == 0) return;
        FilterScroll.ChangeView(FilterScroll.HorizontalOffset - delta * 0.48, null, null, disableAnimation: false);
        e.Handled = true;
    }

    private void FilterBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_syncingFilterBar || _state is null) return;
        if (sender.SelectedItem is not SelectorBarItem { Tag: string tag }) return;

        if (tag.StartsWith("label:", StringComparison.Ordinal))
        {
            _state.ActiveLabelFilter = tag["label:".Length..];
        }
        else if (tag.StartsWith("chip:", StringComparison.Ordinal)
            && Enum.TryParse<ChatFilterChip>(tag["chip:".Length..], out var chip))
        {
            _state.ActiveLabelFilter = null;
            _state.ChatFilter = chip;
        }
    }

    // ── Open-chat selection sync ──────────────────────────────────────────

    private void SyncChatSelection()
    {
        if (_state is null) return;
        _syncingChatSelection = true;
        try
        {
            var openId = _state.OpenChat?.Id;
            var current = (ChatsList.SelectedItem as ChatItemVm)?.Id;
            if (openId != current)
            {
                ChatsList.SelectedItem = openId is null
                    ? null
                    : _state.FilteredChats.FirstOrDefault(c => c.Id == openId);
            }
        }
        finally
        {
            _syncingChatSelection = false;
        }
    }

    private void ChatsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingChatSelection || _state is null) return;

        if (ChatsList.SelectedItem is ChatItemVm chat)
        {
            _state.SelectChat(chat.Id);
        }
        else if (_state.OpenChat is not null && e.AddedItems.Count == 0)
        {
            // Master/detail: do not allow the open chat to lose its selection highlight.
            SyncChatSelection();
        }
    }

    // ── Context menu ──────────────────────────────────────────────────────

    private void ChatRow_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (_state is null || sender is not FrameworkElement element || element.DataContext is not ChatItemVm chat) return;
        ShowChatMenu(chat, element);
        e.Handled = true;
    }

    private void ShowChatMenu(ChatItemVm chat, FrameworkElement target)
    {
        if (_state is null) return;
        var flyout = new MenuFlyout();
        AddItem(flyout, chat.Pinned ? "Unpin chat" : "Pin chat", () => _state.TogglePinChat(chat.Id, !chat.Pinned));

        var mute = new MenuFlyoutSubItem { Text = chat.Muted ? "Muted" : "Mute" };
        AddItem(mute, "Mute for 8 hours", () => _state.MuteChat(chat.Id, DateTimeOffset.Now.AddHours(8).ToUnixTimeSeconds()));
        AddItem(mute, "Mute for 1 week", () => _state.MuteChat(chat.Id, DateTimeOffset.Now.AddDays(7).ToUnixTimeSeconds()));
        AddItem(mute, "Mute always", () => _state.MuteChat(chat.Id, DateTimeOffset.Now.AddYears(20).ToUnixTimeSeconds()));
        if (chat.Muted) AddItem(mute, "Unmute", () => _state.MuteChat(chat.Id, null));
        flyout.Items.Add(mute);

        var markRead = chat.Unread > 0;
        AddItem(flyout, markRead ? "Mark as read" : "Mark as unread", () => _state.MarkChatRead(chat.Id, markRead));
        AddItem(flyout, chat.Favorite ? "Remove from favorites" : "Add to favorites", () => _state.ToggleFavoriteChat(chat.Id, !chat.Favorite));
        AddItem(flyout, chat.Archived ? "Unarchive chat" : "Archive chat", () => _state.ToggleArchiveChat(chat.Id, !chat.Archived));
        AddItem(flyout, chat.Locked ? "Unlock chat" : "Lock chat", () => _state.ToggleLockChat(chat.Id, !chat.Locked));

        if (_state.Labels.Count > 0)
        {
            var labels = new MenuFlyoutSubItem { Text = "Labels" };
            foreach (var label in _state.Labels)
            {
                var assigned = chat.Data.Labels.Contains(label.Id);
                var item = new ToggleMenuFlyoutItem { Text = label.Name, IsChecked = assigned };
                item.Click += (_, _) => _state.SetChatLabel(chat.Id, label.Id, !assigned);
                labels.Items.Add(item);
            }
            flyout.Items.Add(labels);
        }

        flyout.Items.Add(new MenuFlyoutSeparator());
        AddItem(flyout, "Clear chat", () => _state.ClearChat(chat.Id));
        AddItem(flyout, "Delete chat", () => _state.DeleteChat(chat.Id));
        flyout.ShowAt(target);
    }

    private static void AddItem(MenuFlyout flyout, string text, Action action)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += (_, _) => action();
        flyout.Items.Add(item);
    }

    private static void AddItem(MenuFlyoutSubItem flyout, string text, Action action)
    {
        var item = new MenuFlyoutItem { Text = text };
        item.Click += (_, _) => action();
        flyout.Items.Add(item);
    }
}

public sealed class ChatListBoolVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
        => value is bool b && b ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}

public sealed class ChatListActivityBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var active = value is ChatItemVm chat && (chat.HasActivity || chat.HasDraft);
        var key = active ? "ZapAccentBrush" : "TextFillColorSecondaryBrush";
        var fallback = active ? Color.FromArgb(255, 0, 168, 132) : Color.FromArgb(255, 134, 150, 160);
        try
        {
            if (Application.Current?.Resources is ResourceDictionary resources &&
                resources.TryGetValue(key, out var resource) && resource is Brush brush) return brush;
        }
        catch { }
        return new SolidColorBrush(fallback);
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}

public sealed class ChatListUnreadAccentConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var key = value is true ? "ZapAccentBrush" : "TextFillColorSecondaryBrush";
        try
        {
            if (Application.Current?.Resources is ResourceDictionary resources &&
                resources.TryGetValue(key, out var resource) && resource is Brush brush) return brush;
        }
        catch { }
        return value is true
            ? new SolidColorBrush(Color.FromArgb(255, 37, 211, 102))
            : new SolidColorBrush(Color.FromArgb(255, 134, 150, 160));
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}

public sealed class ChatListMessagePreviewConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var data = value switch
        {
            MessageItemVm message => message.Data,
            StarredMessageDto starred => starred.Message,
            _ => null,
        };
        if (data is null) return "";
        if (!string.IsNullOrWhiteSpace(data.Text)) return data.Text;
        if (!string.IsNullOrWhiteSpace(data.Caption)) return data.Caption;
        return data.Kind switch
        {
            "image" => "Photo",
            "video" => "Video",
            "video_note" => "Video note",
            "voice" => "Voice message",
            "audio" => "Audio",
            "sticker" => "Sticker",
            "document" => data.FileName ?? "Document",
            "location" => "Location",
            "contact" => "Contact",
            "poll" => data.PollQuestion ?? "Poll",
            "call" => "Call",
            "interactive" => "Interactive message",
            "view_once" => "View once message",
            "deleted" => "This message was deleted",
            _ => data.Kind,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}

public sealed class ChatListUnixTimeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not long unix || unix <= 0) return "";
        var dt = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
        return dt.Date == DateTime.Today ? dt.ToString("HH:mm") : dt.ToString("d");
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}
