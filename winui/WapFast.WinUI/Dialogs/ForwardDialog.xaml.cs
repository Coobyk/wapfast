using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WapFast.WinUI.Models;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Dialogs;

public sealed partial class ForwardDialog : ContentDialog
{
    private readonly AppState _state;
    private readonly string _fromChatId;
    private readonly List<string> _messageIds;
    private readonly List<ChatSelectionRow> _rows = new();
    private readonly ObservableCollection<ChatSelectionRow> _visibleRows = new();

    public ForwardDialog(AppState state, string fromChatId, List<string> messageIds)
    {
        _state = state;
        _fromChatId = fromChatId;
        _messageIds = new List<string>(messageIds);
        InitializeComponent();

        ChatsList.ItemsSource = _visibleRows;
        ReloadChats();

        _state.AllChats.CollectionChanged += OnChatsChanged;
        Closed += OnDialogClosed;
    }

    public sealed class ChatSelectionRow : ObservableObject
    {
        private bool _isSelected;

        public ChatSelectionRow(ChatItemVm chat) => Chat = chat;

        public ChatItemVm Chat { get; }
        public string Id => Chat.Id;
        public string Name => Chat.Name;
        public string Subtitle => Chat.IsGroup ? "Group" : (Chat.Data.Phone ?? Chat.Subtitle);
        public string? AvatarPath => Chat.AvatarPath;

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (SetField(ref _isSelected, value)) SelectionChanged?.Invoke(this, value);
            }
        }

        public event Action<ChatSelectionRow, bool>? SelectionChanged;
    }

    private void OnChatsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ReloadChats();

    private void ReloadChats()
    {
        var selected = SelectedChatIds().ToHashSet();
        foreach (var row in _rows) row.SelectionChanged -= OnRowSelectionChanged;
        _rows.Clear();

        foreach (var chat in _state.AllChats.OrderByDescending(c => c.LastActivity))
        {
            var row = new ChatSelectionRow(chat) { IsSelected = selected.Contains(chat.Id) };
            row.SelectionChanged += OnRowSelectionChanged;
            _rows.Add(row);
        }

        ApplyFilter();
        UpdateSelectedCount();
    }

    private void OnRowSelectionChanged(ChatSelectionRow row, bool selected) => UpdateSelectedCount();

    private void ApplyFilter()
    {
        var query = SearchBox.Text?.Trim() ?? "";
        _visibleRows.Clear();
        foreach (var row in _rows)
        {
            if (string.IsNullOrWhiteSpace(query)
                || row.Name.Contains(query, StringComparison.OrdinalIgnoreCase)
                || row.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase))
            {
                _visibleRows.Add(row);
            }
        }
        NoChatsText.Visibility = _visibleRows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void OnChatChecked(object sender, RoutedEventArgs e) => UpdateSelectedCount();

    private List<string> SelectedChatIds() => _rows.Where(r => r.IsSelected).Select(r => r.Id).ToList();

    private void UpdateSelectedCount()
    {
        var count = _rows.Count(r => r.IsSelected);
        SelectedCountText.Text = count switch
        {
            0 => "No chats selected",
            1 => "1 chat selected",
            _ => $"{count} chats selected",
        };
        IsPrimaryButtonEnabled = count > 0;
    }

    private void OnPrimaryClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var selected = SelectedChatIds();
        if (selected.Count == 0)
        {
            args.Cancel = true;
            return;
        }

        _state.ForwardMessages(_fromChatId, new List<string>(_messageIds), selected);
    }

    private void OnDialogClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        Closed -= OnDialogClosed;
        _state.AllChats.CollectionChanged -= OnChatsChanged;
        foreach (var row in _rows) row.SelectionChanged -= OnRowSelectionChanged;
    }
}
