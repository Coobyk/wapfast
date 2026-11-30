using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using WapFast.WinUI.Models;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Views;

public sealed partial class ChatSearchPane : UserControl
{
    private AppState? _state;
    private bool _updatingSearch;
    private bool _searchPending;

    public event Action? CloseRequested;
    public static event Action<string>? JumpToMessageRequested;

    public ChatSearchPane()
    {
        InitializeComponent();
        CloseButton.Click += (_, _) => CloseRequested?.Invoke();
        SearchBox.TextChanged += (_, _) =>
        {
            if (!_updatingSearch && _state is not null) _state.InChatSearchQuery = SearchBox.Text;
        };
        ResultsList.ItemClick += (_, e) =>
        {
            if (e.ClickedItem is not MessageItemVm hit || _state is null) return;
            if (hit.Chat == _state.OpenChat?.Id && JumpToMessageRequested is not null) JumpToMessageRequested.Invoke(hit.Id);
            else _state.SelectChat(hit.Chat, hit.Id);
        };
    }

    public void Bind(AppState state)
    {
        if (_state is not null)
        {
            _state.PropertyChanged -= OnStatePropertyChanged;
            _state.InChatSearchResults.CollectionChanged -= InChatSearchResults_CollectionChanged;
        }
        _state = state;
        state.PropertyChanged -= OnStatePropertyChanged;
        state.PropertyChanged += OnStatePropertyChanged;
        state.InChatSearchResults.CollectionChanged -= InChatSearchResults_CollectionChanged;
        state.InChatSearchResults.CollectionChanged += InChatSearchResults_CollectionChanged;
        ResultsList.ItemsSource = state.InChatSearchResults;
        _updatingSearch = true;
        SearchBox.Text = state.InChatSearchQuery;
        _updatingSearch = false;
        _searchPending = false;
        RefreshEmptyState();
    }

    private void InChatSearchResults_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _searchPending = false;
        RefreshEmptyState();
    }

    private void RefreshEmptyState()
    {
        var hasResults = (_state?.InChatSearchResults.Count ?? 0) > 0;
        var hasQuery = !string.IsNullOrWhiteSpace(_state?.InChatSearchQuery);
        ResultsList.Visibility = hasResults ? Visibility.Visible : Visibility.Collapsed;
        SearchEmptyState.Visibility = hasResults ? Visibility.Collapsed : Visibility.Visible;
        EmptyStateTitle.Text = !hasQuery ? "Search this chat" : (_searchPending ? "Searching..." : "No results");
        EmptyStateBody.Text = !hasQuery
            ? "Type to find messages in this conversation."
            : (_searchPending
                ? "Looking for matching messages."
                : "No messages match your search. Try a different word or phrase.");
    }

    private void OnStatePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(AppState.InChatSearchQuery)) return;
        _searchPending = !string.IsNullOrWhiteSpace(_state?.InChatSearchQuery);
        if (SearchBox.Text != _state?.InChatSearchQuery)
        {
            _updatingSearch = true;
            SearchBox.Text = _state?.InChatSearchQuery ?? "";
            _updatingSearch = false;
        }
        RefreshEmptyState();
    }
}

public sealed class ChatSearchMessagePreviewConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not MessageItemVm message) return "";
        var data = message.Data;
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

public sealed class ChatSearchUnixTimeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not long unix || unix <= 0) return "";
        var dt = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
        return dt.Date == DateTime.Today ? dt.ToString("HH:mm") : dt.ToString("d");
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) => throw new NotSupportedException();
}
