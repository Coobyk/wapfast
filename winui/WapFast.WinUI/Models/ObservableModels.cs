using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace WapFast.WinUI.Models;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class AccountVm : ObservableObject
{
    public string Id { get; set; } = "1";
    private string _name = "WhatsApp Account";
    private string? _phone;
    private string? _about;
    private string? _avatarPath;
    private string _linkStatus = "starting";
    private string? _qrPayload;
    private string? _pairCode;
    private string? _statusDetail;
    private bool _syncing;
    private uint? _syncPercent;
    private int _unreadChats;
    private bool _active;

    public string Name { get => _name; set { if (SetField(ref _name, value)) OnPropertyChanged(nameof(DisplayName)); } }
    public string? Phone { get => _phone; set { if (SetField(ref _phone, value)) OnPropertyChanged(nameof(DisplayName)); } }
    public string? About { get => _about; set => SetField(ref _about, value); }
    public string? AvatarPath { get => _avatarPath; set => SetField(ref _avatarPath, value); }
    public string LinkStatus { get => _linkStatus; set { if (SetField(ref _linkStatus, value)) OnPropertyChanged(nameof(IsLinked)); } }
    public string? QrPayload { get => _qrPayload; set => SetField(ref _qrPayload, value); }
    public string? PairCode { get => _pairCode; set => SetField(ref _pairCode, value); }
    public string? StatusDetail { get => _statusDetail; set => SetField(ref _statusDetail, value); }
    public bool Syncing { get => _syncing; set => SetField(ref _syncing, value); }
    public uint? SyncPercent { get => _syncPercent; set => SetField(ref _syncPercent, value); }
    public int UnreadChats { get => _unreadChats; set => SetField(ref _unreadChats, value); }
    public bool Active { get => _active; set => SetField(ref _active, value); }

    public string DisplayName => !string.IsNullOrWhiteSpace(Name) ? Name : (!string.IsNullOrWhiteSpace(Phone) ? Phone! : $"Account {Id}");
    public bool IsLinked => LinkStatus is "connected" or "connecting" or "disconnected";

    public static AccountVm FromDto(AccountSummaryDto dto) => new()
    {
        Id = dto.Id,
        Name = dto.Name ?? dto.Phone ?? $"Account {dto.Id}",
        Phone = dto.Phone,
        About = dto.About,
        AvatarPath = dto.AvatarPath,
        LinkStatus = dto.LinkStatus,
        QrPayload = dto.QrPayload,
        PairCode = dto.PairCode,
        StatusDetail = dto.StatusDetail,
        Syncing = dto.Syncing,
        SyncPercent = dto.SyncPercent,
        UnreadChats = dto.UnreadChats,
        Active = dto.Active,
    };
}

public sealed class ChatItemVm : ObservableObject
{
    public ChatDto Data { get; private set; }

    public ChatItemVm(ChatDto dto) => Data = dto;

    public string Id => Data.Id;
    public string Name => string.IsNullOrWhiteSpace(Data.Name) ? Data.Id : Data.Name;
    public string Kind => Data.Kind;
    public bool IsGroup => Data.Kind == "group";
    public bool IsBroadcast => Data.Kind == "broadcast";
    public long LastActivity => Data.LastActivity;
    public uint Unread => Data.Unread;
    public bool HasUnread => Data.Unread > 0;
    public string UnreadBadgeText => Data.Unread > 99 ? "99+" : Data.Unread.ToString();
    public bool Archived => Data.Archived;
    public bool Pinned => Data.Pinned;
    public bool Favorite => Data.Favorite;
    public bool Locked => Data.Locked;
    public bool Muted => Data.Muted;
    public bool Blocked => Data.Blocked;
    public string? AvatarPath => Data.AvatarPath;
    public string? Draft => Data.Draft;
    public bool HasDraft => !string.IsNullOrWhiteSpace(Data.Draft);
    public string? ActivityText => Data.ActivityText;
    public bool HasActivity => !string.IsNullOrWhiteSpace(Data.ActivityText);

    public string Subtitle
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Data.ActivityText)) return Data.ActivityText!;
            if (!string.IsNullOrWhiteSpace(Data.Draft)) return $"Draft: {Data.Draft}";
            if (string.IsNullOrWhiteSpace(Data.LastPreview)) return "";
            if (Data.LastFromMe) return $"You: {Data.LastPreview}";
            if (IsGroup && !string.IsNullOrWhiteSpace(Data.LastSender)) return $"{Data.LastSender}: {Data.LastPreview}";
            return Data.LastPreview!;
        }
    }

    public string TimeText => FormatTimestamp(Data.LastActivity);

    public void Update(ChatDto dto)
    {
        Data = dto;
        OnPropertyChanged(string.Empty);
    }

    public static string FormatTimestamp(long unixSeconds)
    {
        if (unixSeconds <= 0) return "";
        var dt = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime;
        var now = DateTime.Now;
        if (dt.Date == now.Date) return dt.ToString("HH:mm");
        if (dt.Date == now.Date.AddDays(-1)) return "Yesterday";
        if ((now - dt).TotalDays < 7) return dt.ToString("ddd");
        return dt.ToString("d");
    }
}

public sealed class MessageItemVm : ObservableObject
{
    public MessageDto Data { get; private set; }
    private bool _isSelected;
    private bool _showDateHeader;
    private string _dateHeaderText = "";
    private bool _showSenderName;

    public MessageItemVm(MessageDto dto) => Data = dto;

    public string Id => Data.Id;
    public string Chat => Data.Chat;
    public bool FromMe => Data.FromMe;
    public string Kind => Data.Kind;
    public string SenderName => Data.SenderName;
    public string TimeText => Data.Timestamp > 0
        ? DateTimeOffset.FromUnixTimeSeconds(Data.Timestamp).LocalDateTime.ToString("HH:mm")
        : "";
    public bool IsSelected { get => _isSelected; set => SetField(ref _isSelected, value); }
    public bool ShowDateHeader { get => _showDateHeader; set => SetField(ref _showDateHeader, value); }
    public string DateHeaderText { get => _dateHeaderText; set => SetField(ref _dateHeaderText, value); }
    public bool ShowSenderName { get => _showSenderName; set => SetField(ref _showSenderName, value); }

    public string DeliveryGlyph => Data.Delivery switch
    {
        "sending" => "\uE823",   // Clock
        "sent" => "\uE73E",      // Single check
        "delivered" => "\uE73E", // Double check rendered in bubble
        "read" => "\uE73E",
        "played" => "\uE73E",
        "failed" => "\uE783",    // Error
        _ => ""
    };

    public bool IsDoubleTick => Data.Delivery is "delivered" or "read" or "played";
    public bool IsReadTick => Data.Delivery is "read" or "played";

    public byte? DownloadPercent => Data.DownloadPercent;

    public void Update(MessageDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.MediaPath) && !string.IsNullOrWhiteSpace(Data.MediaPath) && File.Exists(Data.MediaPath))
        {
            dto.MediaPath = Data.MediaPath;
        }
        if (string.IsNullOrWhiteSpace(dto.ThumbnailBase64) && !string.IsNullOrWhiteSpace(Data.ThumbnailBase64))
        {
            dto.ThumbnailBase64 = Data.ThumbnailBase64;
        }
        if (string.IsNullOrWhiteSpace(dto.MediaPath) && !dto.Downloading && Data.Downloading && string.IsNullOrWhiteSpace(dto.MediaError))
        {
            dto.Downloading = true;
            dto.DownloadPercent = Data.DownloadPercent;
        }
        Data = dto;
        OnPropertyChanged(string.Empty);
    }

    public void UpdateDownload(string? mediaPath, string? error, bool downloading, byte? percent)
    {
        if (Data.Downloading && downloading && string.IsNullOrWhiteSpace(mediaPath) && string.IsNullOrWhiteSpace(error))
        {
            if (Data.DownloadPercent == percent) return;
            Data.DownloadPercent = percent;
            OnPropertyChanged(nameof(DownloadPercent));
            return;
        }
        if (!string.IsNullOrWhiteSpace(mediaPath)) Data.MediaPath = mediaPath;
        Data.MediaError = error;
        Data.Downloading = downloading;
        Data.DownloadPercent = percent;
        OnPropertyChanged(string.Empty);
    }

    public void UpdateCardDownload(int? cardIndex, string? imagePath, string? error)
    {
        var cards = Data.InteractiveCards;
        if (cards is null || cards.Count == 0)
        {
            UpdateDownload(imagePath, error, false, null);
            return;
        }
        var card = cards.FirstOrDefault(c => c.CardIndex == cardIndex);
        if (card is not null && !string.IsNullOrWhiteSpace(imagePath))
        {
            card.ImagePath = imagePath;
        }
        if (!string.IsNullOrWhiteSpace(error)) Data.MediaError = error;
        OnPropertyChanged(string.Empty);
    }

    public bool ClearTransientOfflineError()
    {
        if (!string.Equals(Data.MediaError, "Not connected to WhatsApp", StringComparison.Ordinal)) return false;
        Data.MediaError = null;
        OnPropertyChanged(string.Empty);
        return true;
    }

    public static string FormatDateHeader(long unixSeconds)
    {
        if (unixSeconds <= 0) return "";
        var dt = DateTimeOffset.FromUnixTimeSeconds(unixSeconds).LocalDateTime.Date;
        var today = DateTime.Today;
        if (dt == today) return "Today";
        if (dt == today.AddDays(-1)) return "Yesterday";
        if (dt.Year == today.Year) return dt.ToString("dddd, MMM d");
        return dt.ToString("MMM d, yyyy");
    }

    public static string FormatSize(ulong? bytes)
    {
        if (bytes is null or 0) return "";
        double b = bytes.Value;
        if (b < 1024) return $"{b:0} B";
        if (b < 1024 * 1024) return $"{b / 1024:0.#} KB";
        if (b < 1024 * 1024 * 1024) return $"{b / (1024 * 1024):0.#} MB";
        return $"{b / (1024 * 1024 * 1024):0.##} GB";
    }

    public static string FormatDuration(uint? secs)
    {
        if (secs is null) return "0:00";
        var ts = TimeSpan.FromSeconds(secs.Value);
        return ts.TotalHours >= 1 ? ts.ToString(@"h\:mm\:ss") : ts.ToString(@"m\:ss");
    }
}

public sealed class ToastItemVm
{
    public Guid Id { get; } = Guid.NewGuid();
    public string Message { get; init; } = "";
    public bool IsError { get; init; }
    public Microsoft.UI.Xaml.Controls.InfoBarSeverity Severity => IsError
        ? Microsoft.UI.Xaml.Controls.InfoBarSeverity.Error
        : Microsoft.UI.Xaml.Controls.InfoBarSeverity.Informational;
}
