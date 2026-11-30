using System.Collections.ObjectModel;
using System.Collections.Specialized;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WapFast.WinUI.Models;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Views;

public sealed class CallLogRow
{
    public required CallLogEntryDto Entry { get; init; }
    public required string DisplayName { get; init; }
    public required string? AvatarPath { get; init; }
    public required string DirectionGlyph { get; init; }
    public required string StatusText { get; init; }
    public required string TimeText { get; init; }
    public required Visibility IncomingIconVisibility { get; init; }
    public required Visibility OutgoingIconVisibility { get; init; }
    public required Visibility MissedVisualVisibility { get; init; }
    public required Visibility NormalStatusVisibility { get; init; }
}

public sealed partial class CallsView : UserControl
{
    private readonly ObservableCollection<CallLogRow> _rows = new();
    private AppState? _state;
    private bool _suppressNextOpen;
    private bool _syncingFilterBar;

    public CallsView()
    {
        InitializeComponent();
        CallList.ItemsSource = _rows;
        _syncingFilterBar = true;
        try
        {
            CallFilterBar.SelectedItem = AllFilterItem;
        }
        finally
        {
            _syncingFilterBar = false;
        }
    }

    public void Bind(AppState state)
    {
        if (ReferenceEquals(_state, state)) return;
        if (_state is not null)
        {
            _state.PropertyChanged -= State_PropertyChanged;
            _state.CallLog.CollectionChanged -= CallLog_CollectionChanged;
        }

        _state = state;
        _state.PropertyChanged += State_PropertyChanged;
        _state.CallLog.CollectionChanged += CallLog_CollectionChanged;
        _state.LoadCallLog();
        RefreshRows();
    }

    private void State_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.CallFilter) or "")
        {
            RefreshRows();
        }
    }

    private void CallLog_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RefreshRows();

    private void RefreshRows()
    {
        if (_state is null) return;

        var missedOnly = string.Equals(_state.CallFilter, "missed", StringComparison.OrdinalIgnoreCase);
        IEnumerable<CallLogEntryDto> entries = _state.CallLog;
        if (missedOnly)
        {
            entries = entries.Where(c => string.Equals(c.Status, "missed", StringComparison.OrdinalIgnoreCase));
        }

        _rows.Clear();
        foreach (var entry in entries.OrderByDescending(c => c.Timestamp))
        {
            var missed = string.Equals(entry.Status, "missed", StringComparison.OrdinalIgnoreCase);
            var direction = entry.Incoming ? "Incoming" : "Outgoing";
            _rows.Add(new CallLogRow
            {
                Entry = entry,
                DisplayName = string.IsNullOrWhiteSpace(entry.ChatName) ? entry.ChatId : entry.ChatName,
                AvatarPath = entry.AvatarPath,
                DirectionGlyph = entry.Incoming ? "\uE77E" : "\uE7F2",
                IncomingIconVisibility = !missed && entry.Incoming ? Visibility.Visible : Visibility.Collapsed,
                OutgoingIconVisibility = !missed && !entry.Incoming ? Visibility.Visible : Visibility.Collapsed,
                MissedVisualVisibility = missed ? Visibility.Visible : Visibility.Collapsed,
                NormalStatusVisibility = missed ? Visibility.Collapsed : Visibility.Visible,
                StatusText = FormatStatus(entry, direction),
                TimeText = ChatItemVm.FormatTimestamp(entry.Timestamp),
            });
        }

        var empty = _rows.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        CallList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        UpdateFilterBarSelection(missedOnly);
    }

    private static string FormatStatus(CallLogEntryDto entry, string direction)
    {
        if (string.Equals(entry.Status, "answered", StringComparison.OrdinalIgnoreCase) && entry.DurationSecs is not null)
        {
            return $"{direction} • {MessageItemVm.FormatDuration(entry.DurationSecs)}";
        }

        var status = entry.Status switch
        {
            "missed" => "Missed",
            "declined" => "Declined",
            "failed" => "Failed",
            "cancelled" => "Cancelled",
            "answered" => "Answered",
            _ => entry.Status,
        };
        return $"{direction} • {status}";
    }

    private void UpdateFilterBarSelection(bool missedOnly)
    {
        _syncingFilterBar = true;
        try
        {
            CallFilterBar.SelectedItem = missedOnly ? MissedFilterItem : AllFilterItem;
        }
        finally
        {
            _syncingFilterBar = false;
        }
    }

    private void CallFilterBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_syncingFilterBar || _state is null) return;
        if (sender.SelectedItem is SelectorBarItem { Tag: string tag })
        {
            _state.CallFilter = tag;
        }
    }

    private void CallList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (_suppressNextOpen)
        {
            _suppressNextOpen = false;
            return;
        }
        if (_state is not null && e.ClickedItem is CallLogRow row)
        {
            _state.SelectChat(row.Entry.ChatId);
        }
    }

    private void AudioCall_Click(object sender, RoutedEventArgs e)
        => StartCallback(sender, video: false);

    private void VideoCall_Click(object sender, RoutedEventArgs e)
        => StartCallback(sender, video: true);

    private void StartCallback(object sender, bool video)
    {
        _suppressNextOpen = true;
        if (_state is not null && sender is FrameworkElement { Tag: CallLogRow row })
        {
            _state.StartCall(row.Entry.ChatId, video);
        }
    }
}
