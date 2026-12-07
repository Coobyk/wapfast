using System.Text.Json;
using System.Text.Json.Serialization;

namespace WapFast.WinUI.Models;

public static class CoreJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };
}

public sealed class InitConfigDto
{
    public string? Target { get; set; }
    public bool Verbose { get; set; }
}

public sealed class StateSnapshotDto
{
    public SettingsDto Settings { get; set; } = new();
    public List<AccountSummaryDto> Accounts { get; set; } = new();
    public string ActiveAccountId { get; set; } = "1";
    public bool AppLocked { get; set; }
    public bool AppLockConfigured { get; set; }
    public List<ThemePresetDto> ThemePresets { get; set; } = new();
    public string Version { get; set; } = "0.21.3";
}

public sealed class AccountSummaryDto
{
    public string Id { get; set; } = "1";
    public string? Name { get; set; }
    public string? Phone { get; set; }
    public string? About { get; set; }
    public string? AvatarPath { get; set; }
    public string LinkStatus { get; set; } = "starting";
    public string? QrPayload { get; set; }
    public string? PairCode { get; set; }
    public string? PairingPhone { get; set; }
    public string? StatusDetail { get; set; }
    public bool Syncing { get; set; }
    public uint? SyncPercent { get; set; }
    public int UnreadChats { get; set; }
    public bool Active { get; set; }
    public bool LockedChatsExist { get; set; }
    public bool ArchivedChatsExist { get; set; }
    public AccountSettingsDto AccountSettings { get; set; } = new();
}

public sealed class AccountSettingsDto
{
    public bool SendReadReceipts { get; set; } = true;
    public bool SendTyping { get; set; } = true;
    public bool LinkPreviewsDisabled { get; set; }
    public bool KeepChatsArchived { get; set; }
}

public sealed class ThemePresetDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool Dark { get; set; }
    public string Accent { get; set; } = "#00A884";
    public string Sidebar { get; set; } = "#111B21";
    public string Chat { get; set; } = "#0B141A";
    public string Panel { get; set; } = "#202C33";
    public string Outgoing { get; set; } = "#005C4B";
    public string Incoming { get; set; } = "#202C33";
    public string Text { get; set; } = "#E9EDEF";
    public string Muted { get; set; } = "#8696A0";
}

public sealed class SettingsDto
{
    public string Theme { get; set; } = "system";
    public string? CustomTheme { get; set; }
    public string WallpaperColor { get; set; } = "theme";
    public bool WallpaperDoodles { get; set; } = true;
    public string? WallpaperImage { get; set; }
    public float Zoom { get; set; } = 1.0f;
    public bool NotificationsEnabled { get; set; } = true;
    public bool NotificationPreview { get; set; } = true;
    public string NotificationSound { get; set; } = "default";
    public string? DownloadDir { get; set; }
    public bool AutoDownload { get; set; } = true;
    public string Proxy { get; set; } = string.Empty;
    public bool Autostart { get; set; }
    public bool StartHidden { get; set; }
    public bool MinimizeToTray { get; set; } = true;
    public string Language { get; set; } = "system";
    public string AutoLock { get; set; } = "off";
    public bool ChatExportAllowed { get; set; } = true;
    public string? CallMicId { get; set; }
    public string? CallSpeakerId { get; set; }
    public string? CallCameraId { get; set; }
    public bool PrefetchHistory { get; set; } = true;
    public bool GroupCallsEnabled { get; set; } = true;
}

public sealed class LabelDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "#00A884";
    public long CreatedAt { get; set; }
}

public sealed class ChatDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = "direct"; // direct | group | broadcast
    public long LastActivity { get; set; }
    public uint Unread { get; set; }
    public bool Archived { get; set; }
    public bool Pinned { get; set; }
    public bool Favorite { get; set; }
    public bool Locked { get; set; }
    public long? MutedUntil { get; set; }
    public bool Muted { get; set; }
    public bool Blocked { get; set; }
    public string? AvatarPath { get; set; }
    public string? LastPreview { get; set; }
    public string? LastSender { get; set; }
    public bool LastFromMe { get; set; }
    public string? LastDelivery { get; set; }
    public string? Draft { get; set; }
    public string? ActivityText { get; set; }
    public string? Description { get; set; }
    public string? Phone { get; set; }
    public uint? DisappearingSeconds { get; set; }
    public List<string> Labels { get; set; } = new();
    public int ParticipantCount { get; set; }
    public bool AnnounceOnly { get; set; }
    public bool LockedSettings { get; set; }
    public bool AmAdmin { get; set; }
}

public sealed class ContactDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? About { get; set; }
    public string? AvatarPath { get; set; }
    public bool IsAdmin { get; set; }
    public bool IsSuperAdmin { get; set; }
    public bool Blocked { get; set; }
}

public sealed class QuotedDto
{
    public string Id { get; set; } = string.Empty;
    public string? Chat { get; set; }
    public string Sender { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public bool FromMe { get; set; }
    public string Preview { get; set; } = string.Empty;
    public string? ThumbnailPath { get; set; }
}

public sealed class ReactionDto
{
    public string Sender { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public string Emoji { get; set; } = string.Empty;
    public bool FromMe { get; set; }
}

public sealed class LinkPreviewDto
{
    public string Url { get; set; } = string.Empty;
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? Domain { get; set; }
    public string? ThumbnailPath { get; set; }
    public string? ThumbnailBase64 { get; set; }
}

public sealed class PollOptionDto
{
    public int Index { get; set; }
    public string Label { get; set; } = string.Empty;
    public int Votes { get; set; }
    public bool VotedByMe { get; set; }
    public List<PollVoterDto> Voters { get; set; } = new();
}

public sealed class PollVoterDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public long Timestamp { get; set; }
}

public sealed class InteractiveButtonDto
{
    public int Index { get; set; }
    public string Label { get; set; } = string.Empty;
    public string Kind { get; set; } = "reply"; // reply | list | copy | url | unsupported
    public string? CopyCode { get; set; }
    public string? Url { get; set; }
    public bool Enabled { get; set; } = true;
    public List<InteractiveOptionDto> Choices { get; set; } = new();
}

public sealed class InteractiveOptionDto
{
    public int Index { get; set; }
    public string Section { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public sealed class InteractiveCardDto
{
    public int? CardIndex { get; set; }
    public string? Header { get; set; }
    public string Body { get; set; } = string.Empty;
    public string? Footer { get; set; }
    public string? ImagePath { get; set; }
    public string? ThumbnailBase64 { get; set; }
    public bool HasImage { get; set; }
    public List<InteractiveButtonDto> Buttons { get; set; } = new();
}

public sealed class MessageDto
{
    public string Chat { get; set; } = string.Empty;
    public string Id { get; set; } = string.Empty;
    public string Sender { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public bool FromMe { get; set; }
    public long Timestamp { get; set; }
    public string Kind { get; set; } = "text"; // text|image|video|video_note|audio|voice|document|sticker|location|contact|poll|call|interactive|view_once|deleted|system
    public string Text { get; set; } = string.Empty;
    public string? Caption { get; set; }
    public string Delivery { get; set; } = "sent"; // none|sending|sent|delivered|read|played|failed
    public bool Edited { get; set; }
    public bool Forwarded { get; set; }
    public bool FrequentlyForwarded { get; set; }
    public bool Starred { get; set; }
    public bool Pinned { get; set; }
    public bool ViewOnce { get; set; }
    public bool HasMotionClip { get; set; }
    public string? MotionPath { get; set; }
    public string? MediaPath { get; set; }
    public string? ThumbnailPath { get; set; }
    public string? ThumbnailBase64 { get; set; }
    public string? Mime { get; set; }
    public string? FileName { get; set; }
    public ulong? FileSize { get; set; }
    public uint? DurationSecs { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public List<float>? Waveform { get; set; }
    public bool Downloading { get; set; }
    public byte? DownloadPercent { get; set; }
    public string? MediaError { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? LocationName { get; set; }
    public string? LocationAddress { get; set; }
    public string? ContactName { get; set; }
    public string? ContactPhone { get; set; }
    public string? PollQuestion { get; set; }
    public int? PollMaxChoices { get; set; }
    public List<PollOptionDto>? PollOptions { get; set; }
    public bool PollIncomplete { get; set; }
    public string? CallStatus { get; set; }
    public bool CallVideo { get; set; }
    public bool CallGroup { get; set; }
    public string? InteractiveFooter { get; set; }
    public List<InteractiveButtonDto>? InteractiveButtons { get; set; }
    public List<InteractiveCardDto>? InteractiveCards { get; set; }
    public LinkPreviewDto? LinkPreview { get; set; }
    public QuotedDto? Quoted { get; set; }
    public List<ReactionDto> Reactions { get; set; } = new();
}

public sealed class PinnedMessageDto
{
    public string MessageId { get; set; } = string.Empty;
    public string Preview { get; set; } = string.Empty;
    public string SenderName { get; set; } = string.Empty;
    public long PinnedAt { get; set; }
}

public sealed class StarredMessageDto
{
    public string ChatId { get; set; } = string.Empty;
    public string ChatName { get; set; } = string.Empty;
    public MessageDto Message { get; set; } = new();
}

public sealed class CallLogEntryDto
{
    public string Id { get; set; } = string.Empty;
    public string ChatId { get; set; } = string.Empty;
    public string ChatName { get; set; } = string.Empty;
    public string? AvatarPath { get; set; }
    public long Timestamp { get; set; }
    public bool Incoming { get; set; }
    public bool Video { get; set; }
    public bool Group { get; set; }
    public string Status { get; set; } = "answered"; // answered|missed|declined|failed|cancelled
    public uint? DurationSecs { get; set; }
}

public sealed class CallParticipantDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? AvatarPath { get; set; }
    public bool Muted { get; set; }
    public bool Video { get; set; }
    public string State { get; set; } = "joined";
}

public sealed class ActiveCallDto
{
    public string AccountId { get; set; } = "1";
    public string CallId { get; set; } = string.Empty;
    public string ChatId { get; set; } = string.Empty;
    public string PeerName { get; set; } = string.Empty;
    public string? PeerAvatarPath { get; set; }
    public string Phase { get; set; } = "placing"; // placing|dialing|ringing|incoming|connecting|accepted|active|ended|failed
    public string? Outcome { get; set; }
    public bool Video { get; set; }
    public bool Group { get; set; }
    public bool Muted { get; set; }
    public bool LocalVideoOn { get; set; }
    public bool RemoteVideoOn { get; set; }
    public long? ConnectedAtUnix { get; set; }
    public List<CallParticipantDto> Participants { get; set; } = new();
}

public sealed class AudioDeviceDto
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public sealed class CallDevicesDto
{
    public List<AudioDeviceDto> Microphones { get; set; } = new();
    public List<AudioDeviceDto> Speakers { get; set; } = new();
    public List<AudioDeviceDto> Cameras { get; set; } = new();
}

public sealed class ChatMediaSummaryDto
{
    public string ChatId { get; set; } = string.Empty;
    public List<MessageDto> Media { get; set; } = new();
    public List<MessageDto> Docs { get; set; } = new();
    public List<ChatLinkDto> Links { get; set; } = new();
}

public sealed class ChatLinkDto
{
    public string MessageId { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? Title { get; set; }
    public long Timestamp { get; set; }
}

public sealed class MessageReceiptsDto
{
    public string ChatId { get; set; } = string.Empty;
    public string MessageId { get; set; } = string.Empty;
    public List<ReceiptEntryDto> Read { get; set; } = new();
    public List<ReceiptEntryDto> Delivered { get; set; } = new();
    public List<ReceiptEntryDto> Played { get; set; } = new();
}

public sealed class ReceiptEntryDto
{
    public string UserId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public long? Timestamp { get; set; }
}

public sealed class StorageStatsDto
{
    public ulong Images { get; set; }
    public ulong Videos { get; set; }
    public ulong Audio { get; set; }
    public ulong Documents { get; set; }
    public ulong Stickers { get; set; }
    public ulong Avatars { get; set; }
    public ulong Total => Images + Videos + Audio + Documents + Stickers + Avatars;
}

public sealed class PrivacySnapshotDto
{
    public string LastSeen { get; set; } = "contacts";
    public string Online { get; set; } = "all";
    public string ProfilePhoto { get; set; } = "contacts";
    public string About { get; set; } = "contacts";
    public string Groups { get; set; } = "contacts";
    public bool ReadReceipts { get; set; } = true;
    public bool CallSilenceUnknown { get; set; }
}

public sealed class GifDto
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string PreviewUrl { get; set; } = string.Empty;
    public string FullUrl { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }
}

public sealed class StickerPackDto
{
    public string Name { get; set; } = string.Empty;
    public string? Author { get; set; }
    public List<string> Paths { get; set; } = new();
}

public sealed class AudioPlaybackDto
{
    public string? ChatId { get; set; }
    public string? MessageId { get; set; }
    public bool Playing { get; set; }
    public double PositionSecs { get; set; }
    public double DurationSecs { get; set; }
    public float Speed { get; set; } = 1.0f;
}

public sealed class VoiceRecordingDto
{
    public bool Active { get; set; }
    public string? ChatId { get; set; }
    public double ElapsedSecs { get; set; }
    public float Level { get; set; }
}

public sealed class UpdateStatusDto
{
    public string State { get; set; } = "idle"; // idle|checking|up_to_date|available|downloading|ready|installing|error
    public string? LatestVersion { get; set; }
    public string? ReleaseNotes { get; set; }
    public string? Error { get; set; }
    public byte? DownloadPercent { get; set; }
    /// <summary>Why this copy cannot install the release it found, when it cannot.</summary>
    public string? Unsupported { get; set; }
    /// <summary>The release page, for copies that must download their update by hand.</summary>
    public string? Url { get; set; }
}

public sealed class FfiEventEnvelope
{
    public string Type { get; set; } = string.Empty;
    public string? AccountId { get; set; }
    public JsonElement Payload { get; set; }
}
