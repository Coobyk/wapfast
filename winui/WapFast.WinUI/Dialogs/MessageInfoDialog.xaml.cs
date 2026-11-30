using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WapFast.WinUI.Models;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Dialogs;

public sealed partial class MessageInfoDialog : ContentDialog
{
    private readonly AppState _state;
    private readonly MessageItemVm _message;

    public MessageInfoDialog(AppState state, MessageItemVm message)
    {
        _state = state;
        _message = message;
        InitializeComponent();

        PopulatePreview();
        UpdateReceipts();

        _state.PropertyChanged += OnStatePropertyChanged;
        Closed += OnDialogClosed;

        if (!ReceiptsMatch(_state.LastReceipts))
        {
            _state.LoadMessageInfo(_message.Chat, _message.Id);
        }
    }

    public sealed class ReceiptRow
    {
        public ReceiptRow(ReceiptEntryDto receipt)
        {
            Name = receipt.Name;
            TimestampText = FormatTimestamp(receipt.Timestamp);
        }

        public string Name { get; }
        public string TimestampText { get; }

        private static string FormatTimestamp(long? unixSeconds)
        {
            if (unixSeconds is null or <= 0) return "Time unknown";
            return DateTimeOffset.FromUnixTimeSeconds(unixSeconds.Value).LocalDateTime.ToString("MMM d, HH:mm");
        }
    }

    private void PopulatePreview()
    {
        var data = _message.Data;
        KindText.Text = data.Kind.Replace('_', ' ').ToUpperInvariant();
        MessagePreviewText.Text = PreviewText(data);
        var time = _message.TimeText;
        var delivery = string.IsNullOrWhiteSpace(data.Delivery) ? "unknown" : data.Delivery;
        MessageMetaText.Text = string.IsNullOrWhiteSpace(time)
            ? $"Delivery: {delivery}"
            : $"Sent {time} • Delivery: {delivery}";
    }

    private static string PreviewText(MessageDto data)
    {
        var text = data.Kind switch
        {
            "text" => data.Text,
            "image" => !string.IsNullOrWhiteSpace(data.Caption) ? data.Caption! : "Photo",
            "video" => !string.IsNullOrWhiteSpace(data.Caption) ? data.Caption! : "Video",
            "video_note" => "Video note",
            "audio" => data.FileName ?? "Audio",
            "voice" => "Voice message",
            "document" => data.FileName ?? data.Caption ?? "Document",
            "sticker" => "Sticker",
            "location" => data.LocationName ?? data.LocationAddress ?? "Location",
            "contact" => data.ContactName ?? data.ContactPhone ?? "Contact",
            "poll" => data.PollQuestion ?? data.Text,
            "call" => "Call",
            "interactive" => data.Text,
            "view_once" => "View-once message",
            "deleted" => "This message was deleted",
            "system" => data.Text,
            _ => data.Text,
        };
        return string.IsNullOrWhiteSpace(text) ? "No preview available" : text;
    }

    private bool ReceiptsMatch(MessageReceiptsDto? receipts)
        => receipts is not null
            && string.Equals(receipts.MessageId, _message.Id, StringComparison.Ordinal)
            && string.Equals(receipts.ChatId, _message.Chat, StringComparison.Ordinal);

    private void OnStatePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.LastReceipts) or "")
        {
            UpdateReceipts();
        }
    }

    private void UpdateReceipts()
    {
        var receipts = _state.LastReceipts;
        if (!ReceiptsMatch(receipts))
        {
            LoadingRing.IsActive = true;
            LoadingRing.Visibility = Visibility.Visible;
            LoadingText.Visibility = Visibility.Visible;
            ReceiptsPanel.Visibility = Visibility.Collapsed;
            return;
        }

        LoadingRing.IsActive = false;
        LoadingRing.Visibility = Visibility.Collapsed;
        LoadingText.Visibility = Visibility.Collapsed;
        ReceiptsPanel.Visibility = Visibility.Visible;

        PopulateReceiptList(PlayedList, PlayedEmptyText, receipts!.Played);
        PopulateReceiptList(ReadList, ReadEmptyText, receipts.Read);
        PopulateReceiptList(DeliveredList, DeliveredEmptyText, receipts.Delivered);
    }

    private static void PopulateReceiptList(ItemsControl list, TextBlock emptyText, IEnumerable<ReceiptEntryDto> entries)
    {
        var rows = entries.Select(e => new ReceiptRow(e)).ToList();
        list.ItemsSource = rows;
        emptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnDialogClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
    {
        Closed -= OnDialogClosed;
        _state.PropertyChanged -= OnStatePropertyChanged;
    }
}
