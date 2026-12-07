using System.Collections.ObjectModel;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using WapFast.WinUI.Interop;
using WapFast.WinUI.Models;

namespace WapFast.WinUI.State;

public enum NavPage
{
    Chats,
    Calls,
    Starred,
    Archived,
    Locked,
    Settings,
}

public enum ChatFilterChip
{
    All,
    Unread,
    Private,
    Favorites,
    Groups,
    Channels,
}

public sealed class StagedAttachment
{
    public string FilePath { get; set; } = "";
    public string FileName { get; set; } = "";
    public string Mime { get; set; } = "application/octet-stream";
    public bool IsImage { get; set; }
    public bool ViewOnce { get; set; }
}

/// <summary>
/// Central reactive application state for WapFast WinUI 3.
/// All views bind to or observe this store and send user actions through its command methods.
/// </summary>
public sealed class AppState : ObservableObject
{
    public CoreService Core { get; }
    private DispatcherQueue? _dispatcher;

    // App-wide state
    private SettingsDto _settings = new();
    private string _activeAccountId = "1";
    private bool _appLocked;
    private bool _appLockConfigured;
    private string _version = "0.21.3";
    private NavPage _currentPage = NavPage.Chats;
    private ChatFilterChip _chatFilter = ChatFilterChip.All;
    private string? _activeLabelFilter;
    private string _chatSearchQuery = "";
    private string _inChatSearchQuery = "";
    private bool _showInfoPanel;
    private bool _showChatSearch;
    private bool _lockedChatsUnlocked;
    private bool _selectionMode;
    private string _callFilter = "all"; // all | missed
    private bool _callOverlayMinimized;

    // Active conversation state
    private ChatItemVm? _openChat;
    private MessageItemVm? _replyingTo;
    private MessageItemVm? _editingMessage;
    private StagedAttachment? _stagedAttachment;
    private LinkPreviewDto? _composerLinkPreview;
    private bool _loadingOlder;
    private bool _hasMoreOlder = true;
    private bool _openChatPageLoaded;
    private long _nextOlderLoadAllowedAt;

    // Live audio / call / update state
    private ActiveCallDto? _activeCall;
    private CallDevicesDto _callDevices = new();
    private AudioPlaybackDto _audioPlayback = new();
    private VoiceRecordingDto _voiceRecording = new();
    private StorageStatsDto? _storageStats;
    private PrivacySnapshotDto _privacy = new();
    private UpdateStatusDto _updateStatus = new();
    private ChatMediaSummaryDto? _openChatMedia;
    private MessageReceiptsDto? _lastReceipts;

    public ObservableCollection<AccountVm> Accounts { get; } = new();
    public ObservableCollection<ThemePresetDto> ThemePresets { get; } = new();
    public ObservableCollection<ChatItemVm> AllChats { get; } = new();
    public ObservableCollection<ChatItemVm> FilteredChats { get; } = new();
    public ObservableCollection<MessageItemVm> SearchMessageHits { get; } = new();
    public ObservableCollection<MessageItemVm> OpenMessages { get; } = new();
    public ObservableCollection<PinnedMessageDto> OpenChatPins { get; } = new();
    public ObservableCollection<ContactDto> OpenChatParticipants { get; } = new();
    public ObservableCollection<MessageItemVm> InChatSearchResults { get; } = new();
    public ObservableCollection<LabelDto> Labels { get; } = new();
    public ObservableCollection<StarredMessageDto> StarredMessages { get; } = new();
    public ObservableCollection<CallLogEntryDto> CallLog { get; } = new();
    public ObservableCollection<ContactDto> Contacts { get; } = new();
    public ObservableCollection<ContactDto> BlockedContacts { get; } = new();
    public ObservableCollection<StickerPackDto> StickerPacks { get; } = new();
    public ObservableCollection<string> RecentStickers { get; } = new();
    public ObservableCollection<GifDto> GifResults { get; } = new();
    public ObservableCollection<ToastItemVm> Toasts { get; } = new();
    public HashSet<string> SelectedMessageIds { get; } = new();

    public SettingsDto Settings { get => _settings; private set { if (SetField(ref _settings, value)) SettingsChanged?.Invoke(value); } }
    public string ActiveAccountId { get => _activeAccountId; private set { if (SetField(ref _activeAccountId, value)) OnPropertyChanged(nameof(ActiveAccount)); } }
    public AccountVm? ActiveAccount => Accounts.FirstOrDefault(a => a.Id == _activeAccountId) ?? Accounts.FirstOrDefault();
    public bool AppLocked { get => _appLocked; set => SetField(ref _appLocked, value); }
    public bool AppLockConfigured { get => _appLockConfigured; set => SetField(ref _appLockConfigured, value); }
    public string Version { get => _version; private set => SetField(ref _version, value); }

    public NavPage CurrentPage { get => _currentPage; set { if (SetField(ref _currentPage, value)) { RefreshFilteredChats(); PageChanged?.Invoke(value); } } }
    public ChatFilterChip ChatFilter { get => _chatFilter; set { if (SetField(ref _chatFilter, value)) { _activeLabelFilter = null; OnPropertyChanged(nameof(ActiveLabelFilter)); RefreshFilteredChats(); } } }
    public string? ActiveLabelFilter { get => _activeLabelFilter; set { if (SetField(ref _activeLabelFilter, value)) RefreshFilteredChats(); } }
    public string ChatSearchQuery { get => _chatSearchQuery; set { if (SetField(ref _chatSearchQuery, value)) { RefreshFilteredChats(); RequestArchiveSearch(value); } } }
    public string InChatSearchQuery { get => _inChatSearchQuery; set { if (SetField(ref _inChatSearchQuery, value)) RequestInChatSearch(value); } }
    public bool ShowInfoPanel { get => _showInfoPanel; set { if (SetField(ref _showInfoPanel, value) && value && _openChat is not null) LoadChatInfo(_openChat.Id); } }
    public bool ShowChatSearch { get => _showChatSearch; set => SetField(ref _showChatSearch, value); }
    public bool LockedChatsUnlocked { get => _lockedChatsUnlocked; set { if (SetField(ref _lockedChatsUnlocked, value)) RefreshFilteredChats(); } }
    public bool SelectionMode { get => _selectionMode; set { if (SetField(ref _selectionMode, value) && !value) ClearMessageSelection(); } }
    public string CallFilter { get => _callFilter; set => SetField(ref _callFilter, value); }
    public bool CallOverlayMinimized { get => _callOverlayMinimized; set => SetField(ref _callOverlayMinimized, value); }

    public ChatItemVm? OpenChat { get => _openChat; private set { if (SetField(ref _openChat, value)) OpenChatChanged?.Invoke(value); } }
    public MessageItemVm? ReplyingTo { get => _replyingTo; set => SetField(ref _replyingTo, value); }
    public MessageItemVm? EditingMessage { get => _editingMessage; set => SetField(ref _editingMessage, value); }
    public StagedAttachment? StagedAttachment { get => _stagedAttachment; set => SetField(ref _stagedAttachment, value); }
    public LinkPreviewDto? ComposerLinkPreview { get => _composerLinkPreview; set => SetField(ref _composerLinkPreview, value); }
    public bool LoadingOlder { get => _loadingOlder; private set => SetField(ref _loadingOlder, value); }
    public bool HasMoreOlder { get => _hasMoreOlder; private set => SetField(ref _hasMoreOlder, value); }

    public ActiveCallDto? ActiveCall { get => _activeCall; private set { if (SetField(ref _activeCall, value)) ActiveCallChanged?.Invoke(value); } }
    public CallDevicesDto CallDevices { get => _callDevices; private set => SetField(ref _callDevices, value); }
    public AudioPlaybackDto AudioPlayback { get => _audioPlayback; private set => SetField(ref _audioPlayback, value); }
    public VoiceRecordingDto VoiceRecording { get => _voiceRecording; private set => SetField(ref _voiceRecording, value); }
    public StorageStatsDto? StorageStats { get => _storageStats; private set => SetField(ref _storageStats, value); }
    public PrivacySnapshotDto Privacy { get => _privacy; private set => SetField(ref _privacy, value); }
    public UpdateStatusDto UpdateStatus { get => _updateStatus; private set => SetField(ref _updateStatus, value); }
    public ChatMediaSummaryDto? OpenChatMedia { get => _openChatMedia; private set => SetField(ref _openChatMedia, value); }
    public MessageReceiptsDto? LastReceipts { get => _lastReceipts; private set => SetField(ref _lastReceipts, value); }

    public bool HasOtherAccountUnread => Accounts.Any(a => a.Id != _activeAccountId && a.UnreadChats > 0);
    public bool HasArchivedChats => AllChats.Any(c => c.Archived);
    public bool HasLockedChats => AllChats.Any(c => c.Locked);
    public int TotalUnreadChats => AllChats.Count(c => !c.Archived && !c.Locked && c.Unread > 0);

    public event Action<SettingsDto>? SettingsChanged;
    public event Action<NavPage>? PageChanged;
    /// <summary>The update helper has been started and waits for this
    /// process to exit. The shell subscribes and quits.</summary>
    public event Action? UpdateInstalling;
    public event Action<ChatItemVm?>? OpenChatChanged;
    public event Action? AccountConnected;
    public event Action<ActiveCallDto?>? ActiveCallChanged;
    public event Action? VideoFrameUpdated;
    public event Action<string>? ScrollToMessageRequested;
    public event Action<string, string, string>? DesktopNotificationRequested; // title, body, chatId
    public event Action<string, string>? ImagePreviewRequested; // mediaPath, caption
    public event Action<MessageItemVm>? MessageInfoRequested;
    public event Action<MessageItemVm>? PollVotesRequested;
    public event Action<List<string>>? ForwardRequested;

    public AppState(CoreService core)
    {
        Core = core;
        Core.EventReceived += HandleCoreEvent;
    }

    public bool Initialize(InitConfigDto config, DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
        var snapshot = Core.Initialize(config, dispatcher);
        if (snapshot is null)
        {
            ShowToast(Core.InitError ?? "Could not start WapFast core.", isError: true);
            return false;
        }
        ApplySnapshot(snapshot);
        Core.Dispatch("load_initial", null, _activeAccountId);
        return true;
    }

    private void ApplySnapshot(StateSnapshotDto snap)
    {
        Version = snap.Version;
        AppLocked = snap.AppLocked;
        AppLockConfigured = snap.AppLockConfigured;
        Settings = snap.Settings;

        ThemePresets.Clear();
        foreach (var preset in snap.ThemePresets) ThemePresets.Add(preset);

        Accounts.Clear();
        foreach (var acc in snap.Accounts) Accounts.Add(AccountVm.FromDto(acc));
        ActiveAccountId = snap.ActiveAccountId;
        NotifyAccountAggregates();
    }

    private void NotifyAccountAggregates()
    {
        OnPropertyChanged(nameof(ActiveAccount));
        OnPropertyChanged(nameof(HasOtherAccountUnread));
        OnPropertyChanged(nameof(HasArchivedChats));
        OnPropertyChanged(nameof(HasLockedChats));
        OnPropertyChanged(nameof(TotalUnreadChats));
    }

    private void ResetActiveAccountView()
    {
        OpenChat = null;
        ReplyingTo = null;
        EditingMessage = null;
        StagedAttachment = null;
        ComposerLinkPreview = null;
        SelectionMode = false;
        ShowInfoPanel = false;
        ShowChatSearch = false;
        LoadingOlder = false;
        HasMoreOlder = true;
        _openChatPageLoaded = false;
        _nextOlderLoadAllowedAt = 0;

        AllChats.Clear();
        FilteredChats.Clear();
        OpenMessages.Clear();
        OpenChatPins.Clear();
        OpenChatParticipants.Clear();
        OpenChatMedia = null;
        SearchMessageHits.Clear();
        InChatSearchResults.Clear();
        Contacts.Clear();
        Labels.Clear();
        StarredMessages.Clear();
        CallLog.Clear();
        BlockedContacts.Clear();
        StickerPacks.Clear();
        RecentStickers.Clear();
        GifResults.Clear();
        StorageStats = null;
        Privacy = new PrivacySnapshotDto();
    }

    // -----------------------------------------------------------------------
    // Event handling from Rust core
    // -----------------------------------------------------------------------

    private static bool IsActiveAccountViewEvent(string type) => type is
        "chats" or "messages" or "older_fetched" or "message_upsert" or "message_deleted" or
        "media" or "media_progress" or "pinned_messages" or "chat_participants" or "chat_media" or
        "contacts" or "labels" or "starred" or "call_log" or
        "search_hits" or "in_chat_search_hits" or "audio_playback" or
        "voice_recording" or "storage_stats" or "privacy" or "blocklist" or
        "stickers" or "gifs" or "link_preview" or "message_receipts";

    private void HandleCoreEvent(FfiEventEnvelope ev)
    {
        // Backends keep running for accounts that are not on screen. Their
        // account status and call offers still matter, but chats, contacts,
        // searches and other view data belong to the account that emitted
        // them and must not overwrite the active account's view.
        if (ev.AccountId is not null && ev.AccountId != _activeAccountId && IsActiveAccountViewEvent(ev.Type)) return;

        switch (ev.Type)
        {
            case "accounts_updated":
            {
                var list = ev.Payload.Deserialize<List<AccountSummaryDto>>(CoreJson.Options);
                if (list is null) break;
                var previousActiveId = _activeAccountId;
                Accounts.Clear();
                foreach (var dto in list) Accounts.Add(AccountVm.FromDto(dto));
                var active = list.FirstOrDefault(a => a.Active);
                if (active is not null) ActiveAccountId = active.Id;
                if (previousActiveId != _activeAccountId) ResetActiveAccountView();
                NotifyAccountAggregates();
                break;
            }
            case "account_status":
            {
                var dto = ev.Payload.Deserialize<AccountSummaryDto>(CoreJson.Options);
                if (dto is null) break;
                var existing = Accounts.FirstOrDefault(a => a.Id == dto.Id);
                var wasConnected = existing?.LinkStatus == "connected";
                if (existing is null)
                {
                    Accounts.Add(AccountVm.FromDto(dto));
                }
                else
                {
                    existing.Name = dto.Name ?? existing.Name;
                    existing.Phone = dto.Phone ?? existing.Phone;
                    existing.About = dto.About;
                    existing.AvatarPath = dto.AvatarPath;
                    existing.LinkStatus = dto.LinkStatus;
                    existing.QrPayload = dto.QrPayload;
                    existing.PairCode = dto.PairCode;
                    existing.StatusDetail = dto.StatusDetail;
                    existing.Syncing = dto.Syncing;
                    existing.SyncPercent = dto.SyncPercent;
                    existing.UnreadChats = dto.UnreadChats;
                }
                NotifyAccountAggregates();
                if (!wasConnected && dto.LinkStatus == "connected" && dto.Id == _activeAccountId)
                {
                    _nextOlderLoadAllowedAt = 0;
                    foreach (var message in OpenMessages)
                    {
                        message.ClearTransientOfflineError();
                    }
                    AccountConnected?.Invoke();
                }
                break;
            }
            case "chats":
            {
                if (ev.AccountId is not null && ev.AccountId != _activeAccountId) break;
                var list = ev.Payload.Deserialize<List<ChatDto>>(CoreJson.Options);
                if (list is null) break;
                var byId = AllChats.ToDictionary(c => c.Id);
                AllChats.Clear();
                foreach (var dto in list)
                {
                    if (byId.TryGetValue(dto.Id, out var existing))
                    {
                        existing.Update(dto);
                        AllChats.Add(existing);
                    }
                    else
                    {
                        AllChats.Add(new ChatItemVm(dto));
                    }
                }
                if (_openChat is not null)
                {
                    var refreshed = AllChats.FirstOrDefault(c => c.Id == _openChat.Id);
                    if (refreshed is not null) OpenChat = refreshed;
                }
                RefreshFilteredChats();
                NotifyAccountAggregates();
                break;
            }
            case "messages":
            {
                if (ev.AccountId is not null && ev.AccountId != _activeAccountId) break;
                var chatId = ev.Payload.TryGetProperty("chat_id", out var cp) ? cp.GetString() : null;
                if (chatId != _openChat?.Id) break;
                var appendOlder = ev.Payload.TryGetProperty("prepend", out var pp) && pp.GetBoolean();
                var hasMore = !ev.Payload.TryGetProperty("has_more", out var hm) || hm.GetBoolean();
                var list = ev.Payload.TryGetProperty("messages", out var mp)
                    ? mp.Deserialize<List<MessageDto>>(CoreJson.Options)
                    : null;
                LoadingOlder = false;
                HasMoreOlder = hasMore;
                if (list is null) break;
                if (appendOlder)
                {
                    // Older pages can overlap rows already shown when a phone-history
                    // answer replays part of the archive. Keep the payload's order and
                    // update overlaps in place rather than dropping or duplicating them.
                    var byId = new Dictionary<string, MessageItemVm>(OpenMessages.Count);
                    foreach (var existingItem in OpenMessages) byId[existingItem.Id] = existingItem;
                    int idx = 0;
                    foreach (var m in list)
                    {
                        if (byId.TryGetValue(m.Id, out var existing))
                        {
                            existing.Update(m);
                        }
                        else
                        {
                            var vm = new MessageItemVm(m);
                            OpenMessages.Insert(Math.Min(idx, OpenMessages.Count), vm);
                            byId[m.Id] = vm;
                        }
                        idx++;
                    }
                }
                else
                {
                    _openChatPageLoaded = true;
                    if (list.Count == 0)
                    {
                        // An empty non-prepend page is also how a cleared chat is reported.
                        OpenMessages.Clear();
                    }
                    else if (OpenMessages.Count == 0)
                    {
                        foreach (var m in list) OpenMessages.Add(new MessageItemVm(m));
                    }
                    else
                    {
                        // A refreshed newest page overlaps the transcript already loaded
                        // here. Upsert it instead of replacing the collection, so rows
                        // paged in earlier are not thrown away.
                        MergeHeadMessages(list);
                    }
                }
                RecomputeMessageHeaders();
                break;
            }
            case "older_fetched":
            {
                if (ev.AccountId is not null && ev.AccountId != _activeAccountId) break;
                var chatId = ev.Payload.TryGetProperty("chat_id", out var cp) ? cp.GetString() : null;
                if (chatId != _openChat?.Id) break;
                var silent = ev.Payload.TryGetProperty("silent", out var sp) && sp.GetBoolean();
                var hasMore = !ev.Payload.TryGetProperty("has_more", out var hm) || hm.GetBoolean();
                var cooldownMs = ev.Payload.TryGetProperty("cooldown_ms", out var cm) && cm.TryGetInt64(out var ms) ? ms : 0;
                if (silent)
                {
                    if (hasMore)
                    {
                        _nextOlderLoadAllowedAt = 0;
                        HasMoreOlder = true;
                    }
                }
                else
                {
                    LoadingOlder = false;
                    HasMoreOlder = hasMore;
                    _nextOlderLoadAllowedAt = cooldownMs > 0 ? Environment.TickCount64 + cooldownMs : 0;
                }
                break;
            }
            case "message_upsert":
            {
                if (ev.AccountId is not null && ev.AccountId != _activeAccountId) break;
                var msg = ev.Payload.Deserialize<MessageDto>(CoreJson.Options);
                if (msg is null || msg.Chat != _openChat?.Id) break;
                UpsertOpenMessage(msg);
                RecomputeMessageHeaders();
                break;
            }
            case "media_progress":
            {
                if (ev.AccountId is not null && ev.AccountId != _activeAccountId) break;
                var chatId = ev.Payload.TryGetProperty("chat_id", out var cp) ? cp.GetString() : null;
                var msgId = ev.Payload.TryGetProperty("message_id", out var mp) ? mp.GetString() : null;
                var percent = ev.Payload.TryGetProperty("percent", out var pp) ? pp.GetByte() : (byte)0;
                var item = OpenMessages.FirstOrDefault(m => m.Chat == chatId && m.Id == msgId);
                item?.UpdateDownload(null, null, true, percent);
                break;
            }
            case "media":
            {
                if (ev.AccountId is not null && ev.AccountId != _activeAccountId) break;
                int? cardIndex = ev.Payload.TryGetProperty("card_index", out var ci) && ci.ValueKind == JsonValueKind.Number
                    ? ci.GetInt32()
                    : null;
                var chatId = ev.Payload.TryGetProperty("chat_id", out var cp) ? cp.GetString() : null;
                var msgId = ev.Payload.TryGetProperty("message_id", out var mp) ? mp.GetString() : null;
                var path = ev.Payload.TryGetProperty("path", out var pp) && pp.ValueKind == JsonValueKind.String ? pp.GetString() : null;
                var error = ev.Payload.TryGetProperty("error", out var ep) && ep.ValueKind == JsonValueKind.String ? ep.GetString() : null;
                var item = OpenMessages.FirstOrDefault(m => m.Chat == chatId && m.Id == msgId);
                if (item is null) break;
                if (cardIndex is not null || item.Kind == "interactive")
                {
                    item.UpdateCardDownload(cardIndex, path, error);
                }
                else
                {
                    item.UpdateDownload(path, error, false, null);
                }
                break;
            }
            case "message_deleted":
            {
                var chatId = ev.Payload.TryGetProperty("chat_id", out var cp) ? cp.GetString() : null;
                var msgId = ev.Payload.TryGetProperty("message_id", out var mp) ? mp.GetString() : null;
                if (chatId == _openChat?.Id && msgId is not null)
                {
                    var existing = OpenMessages.FirstOrDefault(m => m.Id == msgId);
                    if (existing is not null) OpenMessages.Remove(existing);
                    RecomputeMessageHeaders();
                }
                break;
            }
            case "pinned_messages":
            {
                var chatId = ev.Payload.TryGetProperty("chat_id", out var cp) ? cp.GetString() : null;
                if (chatId != _openChat?.Id) break;
                var pins = ev.Payload.TryGetProperty("pins", out var pp)
                    ? pp.Deserialize<List<PinnedMessageDto>>(CoreJson.Options)
                    : null;
                OpenChatPins.Clear();
                if (pins is not null) foreach (var p in pins) OpenChatPins.Add(p);
                break;
            }
            case "chat_participants":
            {
                var chatId = ev.Payload.TryGetProperty("chat_id", out var cp) ? cp.GetString() : null;
                if (chatId != _openChat?.Id) break;
                var list = ev.Payload.TryGetProperty("participants", out var pp)
                    ? pp.Deserialize<List<ContactDto>>(CoreJson.Options)
                    : null;
                OpenChatParticipants.Clear();
                if (list is not null) foreach (var p in list) OpenChatParticipants.Add(p);
                break;
            }
            case "chat_media":
            {
                var summary = ev.Payload.Deserialize<ChatMediaSummaryDto>(CoreJson.Options);
                if (summary is not null && summary.ChatId == _openChat?.Id) OpenChatMedia = summary;
                break;
            }
            case "contacts":
            {
                var list = ev.Payload.Deserialize<List<ContactDto>>(CoreJson.Options);
                if (list is null) break;
                Contacts.Clear();
                foreach (var c in list) Contacts.Add(c);
                break;
            }
            case "labels":
            {
                var list = ev.Payload.Deserialize<List<LabelDto>>(CoreJson.Options);
                if (list is null) break;
                Labels.Clear();
                foreach (var l in list) Labels.Add(l);
                break;
            }
            case "starred":
            {
                var list = ev.Payload.Deserialize<List<StarredMessageDto>>(CoreJson.Options);
                if (list is null) break;
                StarredMessages.Clear();
                foreach (var s in list) StarredMessages.Add(s);
                break;
            }
            case "call_log":
            {
                var list = ev.Payload.Deserialize<List<CallLogEntryDto>>(CoreJson.Options);
                if (list is null) break;
                CallLog.Clear();
                foreach (var c in list) CallLog.Add(c);
                break;
            }
            case "active_call":
            {
                if (ev.Payload.ValueKind == JsonValueKind.Null)
                {
                    ActiveCall = null;
                    CallOverlayMinimized = false;
                }
                else
                {
                    var call = ev.Payload.Deserialize<ActiveCallDto>(CoreJson.Options);
                    ActiveCall = call;
                }
                break;
            }
            case "call_video_frame":
            {
                VideoFrameUpdated?.Invoke();
                break;
            }
            case "call_devices":
            {
                var devices = ev.Payload.Deserialize<CallDevicesDto>(CoreJson.Options);
                if (devices is not null) CallDevices = devices;
                break;
            }
            case "search_hits":
            {
                var list = ev.Payload.Deserialize<List<MessageDto>>(CoreJson.Options);
                SearchMessageHits.Clear();
                if (list is not null) foreach (var m in list) SearchMessageHits.Add(new MessageItemVm(m));
                break;
            }
            case "in_chat_search_hits":
            {
                var list = ev.Payload.Deserialize<List<MessageDto>>(CoreJson.Options);
                InChatSearchResults.Clear();
                if (list is not null) foreach (var m in list) InChatSearchResults.Add(new MessageItemVm(m));
                break;
            }
            case "audio_playback":
            {
                var pb = ev.Payload.Deserialize<AudioPlaybackDto>(CoreJson.Options);
                if (pb is not null) AudioPlayback = pb;
                break;
            }
            case "voice_recording":
            {
                var rec = ev.Payload.Deserialize<VoiceRecordingDto>(CoreJson.Options);
                if (rec is not null) VoiceRecording = rec;
                break;
            }
            case "settings":
            {
                var s = ev.Payload.Deserialize<SettingsDto>(CoreJson.Options);
                if (s is not null) Settings = s;
                break;
            }
            case "app_lock":
            {
                if (ev.Payload.TryGetProperty("locked", out var l)) AppLocked = l.GetBoolean();
                if (ev.Payload.TryGetProperty("configured", out var c)) AppLockConfigured = c.GetBoolean();
                break;
            }
            case "storage_stats":
            {
                StorageStats = ev.Payload.Deserialize<StorageStatsDto>(CoreJson.Options);
                break;
            }
            case "privacy":
            {
                var p = ev.Payload.Deserialize<PrivacySnapshotDto>(CoreJson.Options);
                if (p is not null) Privacy = p;
                break;
            }
            case "blocklist":
            {
                var list = ev.Payload.Deserialize<List<ContactDto>>(CoreJson.Options);
                BlockedContacts.Clear();
                if (list is not null) foreach (var b in list) BlockedContacts.Add(b);
                break;
            }
            case "stickers":
            {
                if (ev.Payload.TryGetProperty("recent", out var rp))
                {
                    var rec = rp.Deserialize<List<string>>(CoreJson.Options);
                    RecentStickers.Clear();
                    if (rec is not null) foreach (var s in rec) RecentStickers.Add(s);
                }
                if (ev.Payload.TryGetProperty("packs", out var pp))
                {
                    var packs = pp.Deserialize<List<StickerPackDto>>(CoreJson.Options);
                    StickerPacks.Clear();
                    if (packs is not null) foreach (var pk in packs) StickerPacks.Add(pk);
                }
                break;
            }
            case "gifs":
            {
                var list = ev.Payload.Deserialize<List<GifDto>>(CoreJson.Options);
                GifResults.Clear();
                if (list is not null) foreach (var g in list) GifResults.Add(g);
                break;
            }
            case "link_preview":
            {
                ComposerLinkPreview = ev.Payload.ValueKind == JsonValueKind.Null
                    ? null
                    : ev.Payload.Deserialize<LinkPreviewDto>(CoreJson.Options);
                break;
            }
            case "message_receipts":
            {
                LastReceipts = ev.Payload.Deserialize<MessageReceiptsDto>(CoreJson.Options);
                break;
            }
            case "update_status":
            {
                var u = ev.Payload.Deserialize<UpdateStatusDto>(CoreJson.Options);
                if (u is not null)
                {
                    UpdateStatus = u;
                    // The handoff has started the update helper: it installs
                    // the moment this process exits and waits only one minute,
                    // so the shell must quit right away.
                    if (u.State == "installing") UpdateInstalling?.Invoke();
                }
                break;
            }
            case "toast":
            {
                var msg = ev.Payload.TryGetProperty("message", out var mp) ? mp.GetString() ?? "" : "";
                var isErr = ev.Payload.TryGetProperty("error", out var ep) && ep.GetBoolean();
                if (!string.IsNullOrWhiteSpace(msg)) ShowToast(msg, isErr);
                break;
            }
            case "notification":
            {
                var title = ev.Payload.TryGetProperty("title", out var tp) ? tp.GetString() ?? "WapFast" : "WapFast";
                var body = ev.Payload.TryGetProperty("body", out var bp) ? bp.GetString() ?? "" : "";
                var chatId = ev.Payload.TryGetProperty("chat_id", out var cp) ? cp.GetString() ?? "" : "";
                DesktopNotificationRequested?.Invoke(title, body, chatId);
                break;
            }
        }
    }

    // -----------------------------------------------------------------------
    // Filtering & UI helpers
    // -----------------------------------------------------------------------

    public void RefreshFilteredChats()
    {
        IEnumerable<ChatItemVm> query = AllChats;

        if (CurrentPage == NavPage.Archived)
        {
            query = query.Where(c => c.Archived && !c.Locked);
        }
        else if (CurrentPage == NavPage.Locked)
        {
            query = query.Where(c => c.Locked);
        }
        else
        {
            query = query.Where(c => !c.Archived && !c.Locked);
            if (!string.IsNullOrEmpty(ActiveLabelFilter))
            {
                query = query.Where(c => c.Data.Labels.Contains(ActiveLabelFilter));
            }
            else
            {
                query = ChatFilter switch
                {
                    ChatFilterChip.Unread => query.Where(c => c.Unread > 0 && !c.IsBroadcast),
                    ChatFilterChip.Private => query.Where(c => !c.IsGroup && !c.IsBroadcast),
                    ChatFilterChip.Favorites => query.Where(c => c.Favorite && !c.IsBroadcast),
                    ChatFilterChip.Groups => query.Where(c => c.IsGroup),
                    ChatFilterChip.Channels => query.Where(c => c.IsBroadcast),
                    _ => query.Where(c => !c.IsBroadcast),
                };
            }
        }

        if (!string.IsNullOrWhiteSpace(ChatSearchQuery))
        {
            var q = ChatSearchQuery.Trim();
            query = query.Where(c =>
                c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                c.Subtitle.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (c.Data.Phone?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        var ordered = query
            .OrderByDescending(c => c.Pinned)
            .ThenByDescending(c => c.HasDraft)
            .ThenByDescending(c => c.LastActivity)
            .ToList();

        // Reconcile in place instead of Clear+Add: a full collection reset replays the
        // ListView entrance animations on every chat switch and drops the selection,
        // while a diff touches only the rows that actually changed.
        for (var i = FilteredChats.Count - 1; i >= 0; i--)
        {
            if (!ordered.Contains(FilteredChats[i])) FilteredChats.RemoveAt(i);
        }
        for (var i = 0; i < ordered.Count; i++)
        {
            var item = ordered[i];
            var currentIndex = FilteredChats.IndexOf(item);
            if (currentIndex < 0)
            {
                FilteredChats.Insert(Math.Min(i, FilteredChats.Count), item);
            }
            else if (currentIndex != i)
            {
                FilteredChats.Move(currentIndex, i);
            }
        }
    }

    private void MergeHeadMessages(List<MessageDto> messages)
    {
        var byId = OpenMessages.ToDictionary(m => m.Id);
        foreach (var message in messages)
        {
            if (byId.TryGetValue(message.Id, out var existing))
            {
                existing.Update(message);
            }
            else
            {
                var item = new MessageItemVm(message);
                OpenMessages.Insert(InsertionIndexFor(message), item);
                byId[message.Id] = item;
            }
        }
    }

    private void UpsertOpenMessage(MessageDto message)
    {
        var existing = OpenMessages.FirstOrDefault(m => m.Id == message.Id);
        if (existing is not null)
        {
            existing.Update(message);
            return;
        }
        OpenMessages.Insert(InsertionIndexFor(message), new MessageItemVm(message));
    }

    private int InsertionIndexFor(MessageDto message)
    {
        // Transcripts are ascending by timestamp. Insert after rows in the same
        // second: live rows then stay in arrival order, while a late or replayed
        // row still lands in the transcript instead of wiping or duplicating it.
        var low = 0;
        var high = OpenMessages.Count;
        while (low < high)
        {
            var mid = low + ((high - low) / 2);
            if (OpenMessages[mid].Data.Timestamp <= message.Timestamp)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }
        return low;
    }

    private void RecomputeMessageHeaders()
    {
        string? prevDate = null;
        string? prevSender = null;
        bool isGroup = _openChat?.IsGroup ?? false;

        foreach (var m in OpenMessages)
        {
            var dateStr = MessageItemVm.FormatDateHeader(m.Data.Timestamp);
            m.ShowDateHeader = !string.IsNullOrEmpty(dateStr) && dateStr != prevDate;
            m.DateHeaderText = dateStr;
            m.ShowSenderName = isGroup && !m.FromMe && m.Kind != "system" && (m.ShowDateHeader || m.Data.Sender != prevSender);
            prevDate = dateStr;
            prevSender = m.Data.Sender;
        }
    }

    public void ShowToast(string message, bool isError = false)
    {
        var toast = new ToastItemVm { Message = message, IsError = isError };
        Toasts.Add(toast);
        while (Toasts.Count > 4) Toasts.RemoveAt(0);
        if (_dispatcher is not null)
        {
            var timer = _dispatcher.CreateTimer();
            timer.Interval = TimeSpan.FromMilliseconds(isError ? 5000 : 3200);
            timer.IsRepeating = false;
            timer.Tick += (_, _) => Toasts.Remove(toast);
            timer.Start();
        }
    }

    // -----------------------------------------------------------------------
    // User Commands (dispatched to Rust core)
    // -----------------------------------------------------------------------

    public void SelectChat(string chatId, string? jumpToMessageId = null)
    {
        var chat = AllChats.FirstOrDefault(c => c.Id == chatId);
        OpenChat = chat;
        ReplyingTo = null;
        EditingMessage = null;
        StagedAttachment = null;
        ComposerLinkPreview = null;
        SelectionMode = false;
        OpenMessages.Clear();
        OpenChatPins.Clear();
        OpenChatParticipants.Clear();
        OpenChatMedia = null;
        LoadingOlder = false;
        HasMoreOlder = true;
        _openChatPageLoaded = false;
        _nextOlderLoadAllowedAt = 0;

        Core.Dispatch("open_chat", new { chat_id = chatId }, _activeAccountId);
        if (ShowInfoPanel) LoadChatInfo(chatId);
        if (!string.IsNullOrEmpty(jumpToMessageId))
        {
            ScrollToMessageRequested?.Invoke(jumpToMessageId);
        }
    }

    public void CloseOpenChat()
    {
        OpenChat = null;
        ShowInfoPanel = false;
        ShowChatSearch = false;
    }

    public void LoadOlderMessages(bool explicitRequest = true)
    {
        if (_openChat is null || LoadingOlder || !HasMoreOlder || !_openChatPageLoaded) return;
        if (Environment.TickCount64 < _nextOlderLoadAllowedAt) return;
        var oldest = OpenMessages.FirstOrDefault();
        LoadingOlder = true;
        Core.Dispatch("load_older", new
        {
            chat_id = _openChat.Id,
            before_timestamp = oldest?.Data.Timestamp,
            before_id = oldest?.Id,
            @explicit = explicitRequest,
        }, _activeAccountId);
    }

    public void SendText(string text)
    {
        if (_openChat is null || string.IsNullOrWhiteSpace(text)) return;
        if (EditingMessage is not null)
        {
            Core.Dispatch("edit_message", new
            {
                chat_id = _openChat.Id,
                message_id = EditingMessage.Id,
                text = text.Trim(),
            }, _activeAccountId);
            EditingMessage = null;
            return;
        }

        Core.Dispatch("send_text", new
        {
            chat_id = _openChat.Id,
            text = text.Trim(),
            reply_to = ReplyingTo?.Id,
            reply_chat = ReplyingTo?.Chat != _openChat.Id ? ReplyingTo?.Chat : null,
            preview = ComposerLinkPreview,
        }, _activeAccountId);
        ReplyingTo = null;
        ComposerLinkPreview = null;
    }

    public void SendAttachment(string filePath, string? caption, bool viewOnce = false)
    {
        if (_openChat is null || string.IsNullOrWhiteSpace(filePath)) return;
        Core.Dispatch("send_attachment", new
        {
            chat_id = _openChat.Id,
            path = filePath,
            caption = string.IsNullOrWhiteSpace(caption) ? null : caption.Trim(),
            reply_to = ReplyingTo?.Id,
            view_once = viewOnce,
        }, _activeAccountId);
        ReplyingTo = null;
        StagedAttachment = null;
    }

    public void SetDraft(string chatId, string draft)
        => Core.Dispatch("save_draft", new { chat_id = chatId, text = draft }, _activeAccountId);

    public void SetComposing(string chatId, bool composing)
        => Core.Dispatch("composing", new { chat_id = chatId, composing }, _activeAccountId);

    public void React(string chatId, string messageId, string emoji)
        => Core.Dispatch("react", new { chat_id = chatId, message_id = messageId, emoji }, _activeAccountId);

    public void DeleteMessage(string chatId, string messageId, bool forEveryone)
        => Core.Dispatch(forEveryone ? "delete_for_everyone" : "delete_for_me",
            new { chat_id = chatId, message_id = messageId }, _activeAccountId);

    public void ToggleStar(string chatId, string messageId, bool starred)
        => Core.Dispatch("star_message", new { chat_id = chatId, message_id = messageId, starred }, _activeAccountId);

    public void TogglePinMessage(string chatId, string messageId, bool pinned)
        => Core.Dispatch("pin_message", new { chat_id = chatId, message_id = messageId, pinned }, _activeAccountId);

    public void DownloadMedia(string chatId, string messageId, int? cardIndex = null, bool manual = true)
    {
        if (cardIndex is null)
        {
            var item = OpenMessages.FirstOrDefault(m => m.Chat == chatId && m.Id == messageId);
            item?.UpdateDownload(null, null, true, 0);
        }
        Core.Dispatch("download_media", new { chat_id = chatId, message_id = messageId, card_index = cardIndex, manual }, _activeAccountId);
    }

    public void DownloadMotion(string chatId, string messageId)
        => Core.Dispatch("download_motion", new { chat_id = chatId, message_id = messageId }, _activeAccountId);

    public void VotePoll(string chatId, string messageId, List<int> choices)
        => Core.Dispatch("vote_poll", new { chat_id = chatId, message_id = messageId, choices }, _activeAccountId);

    public void CreatePoll(string chatId, string question, List<string> options, bool allowMultiple)
        => DispatchAndReportErrors("create_poll", new { chat_id = chatId, question, options, allow_multiple = allowMultiple }, _activeAccountId, "Could not send the poll.");

    public void ReplyInteractive(string chatId, string messageId, int buttonIndex, int? choiceIndex = null)
        => Core.Dispatch("reply_interactive", new { chat_id = chatId, message_id = messageId, button = buttonIndex, choice = choiceIndex }, _activeAccountId);

    public void SendLocation(string chatId, double lat, double lon)
        => Core.Dispatch("send_location", new { chat_id = chatId, latitude = lat, longitude = lon, reply_to = ReplyingTo?.Id }, _activeAccountId);

    public void ForwardMessages(string fromChatId, List<string> messageIds, List<string> toChatIds)
        => Core.Dispatch("forward_messages", new { from_chat = fromChatId, messages = messageIds, to_chats = toChatIds }, _activeAccountId);

    // Chat actions
    public void TogglePinChat(string chatId, bool pinned) => Core.Dispatch("pin_chat", new { chat_id = chatId, pinned }, _activeAccountId);
    public void ToggleArchiveChat(string chatId, bool archived) => Core.Dispatch("archive_chat", new { chat_id = chatId, archived }, _activeAccountId);
    public void ToggleFavoriteChat(string chatId, bool favorite) => Core.Dispatch("favorite_chat", new { chat_id = chatId, favorite }, _activeAccountId);
    public void ToggleLockChat(string chatId, bool locked) => Core.Dispatch("lock_chat", new { chat_id = chatId, locked }, _activeAccountId);
    public void MuteChat(string chatId, long? untilUnix) => Core.Dispatch("mute_chat", new { chat_id = chatId, until = untilUnix }, _activeAccountId);
    public void MarkChatRead(string chatId, bool read) => Core.Dispatch("mark_read", new { chat_id = chatId, read }, _activeAccountId);
    public void ClearChat(string chatId) => Core.Dispatch("clear_chat", new { chat_id = chatId }, _activeAccountId);
    public void DeleteChat(string chatId) => Core.Dispatch("delete_chat", new { chat_id = chatId }, _activeAccountId);
    public void SetBlocked(string chatId, bool blocked) => Core.Dispatch("set_blocked", new { chat_id = chatId, blocked }, _activeAccountId);
    public void SetDisappearing(string chatId, uint seconds) => Core.Dispatch("set_disappearing", new { chat_id = chatId, seconds }, _activeAccountId);
    public void ExportChat(string chatId, bool includeMedia) => Core.Dispatch("export_chat", new { chat_id = chatId, include_media = includeMedia }, _activeAccountId);
    public void LoadChatInfo(string chatId) => Core.Dispatch("load_chat_info", new { chat_id = chatId }, _activeAccountId);
    public void RenameContact(string chatId, string name) => Core.Dispatch("rename_contact", new { chat_id = chatId, name }, _activeAccountId);
    public void UpdateGroupSubject(string chatId, string subject) => Core.Dispatch("update_group_subject", new { chat_id = chatId, subject }, _activeAccountId);
    public void UpdateGroupDescription(string chatId, string description) => Core.Dispatch("update_group_description", new { chat_id = chatId, description }, _activeAccountId);
    public void GroupParticipantAction(string chatId, string participantId, string action)
        => Core.Dispatch("group_participant_action", new { chat_id = chatId, participant = participantId, action }, _activeAccountId);
    public void LeaveGroup(string chatId) => Core.Dispatch("leave_group", new { chat_id = chatId }, _activeAccountId);
    public void StartNewChat(string phone, string? name = null) => Core.Dispatch("start_new_chat", new { phone, name }, _activeAccountId);
    public void CreateGroup(string subject, List<string> participants) => Core.Dispatch("create_group", new { subject, participants }, _activeAccountId);

    // Labels
    public void CreateLabel(string name, string colorHex) => Core.Dispatch("create_label", new { name, color_hex = colorHex }, _activeAccountId);
    public void DeleteLabel(string labelId) => Core.Dispatch("delete_label", new { label_id = labelId }, _activeAccountId);
    public void SetChatLabel(string chatId, string labelId, bool assigned) => Core.Dispatch("set_chat_label", new { chat_id = chatId, label_id = labelId, assigned }, _activeAccountId);

    // Search
    private void RequestArchiveSearch(string query) => Core.Dispatch("search_messages", new { query }, _activeAccountId);
    private void RequestInChatSearch(string query)
    {
        if (_openChat is not null) Core.Dispatch("search_in_chat", new { chat_id = _openChat.Id, query }, _activeAccountId);
    }

    // Audio & Voice
    public void TogglePlayVoice(string chatId, string messageId, string path)
        => Core.Dispatch("play_voice", new { chat_id = chatId, message_id = messageId, path }, _activeAccountId);
    public void SeekVoice(double seconds) => Core.Dispatch("seek_voice", new { seconds }, _activeAccountId);
    public void CycleVoiceSpeed() => Core.Dispatch("cycle_voice_speed", null, _activeAccountId);
    public void StartVoiceRecording() { if (_openChat is not null) Core.Dispatch("start_recording", new { chat_id = _openChat.Id }, _activeAccountId); }
    public void StopVoiceRecording(bool send) => Core.Dispatch("stop_recording", new { send }, _activeAccountId);

    // Stickers & GIFs
    public void LoadStickers() => Core.Dispatch("load_stickers", null, _activeAccountId);
    public void SendSticker(string path) { if (_openChat is not null) Core.Dispatch("send_sticker", new { chat_id = _openChat.Id, path }, _activeAccountId); }
    public void SearchGifs(string query) => Core.Dispatch("search_gifs", new { query }, _activeAccountId);
    public void SendGif(GifDto gif) { if (_openChat is not null) Core.Dispatch("send_gif", new { chat_id = _openChat.Id, gif }, _activeAccountId); }

    // Calls
    public void LoadCallLog() => Core.Dispatch("load_call_log", null, _activeAccountId);
    public void RefreshCallDevices() => Core.Dispatch("refresh_call_devices", null, _activeAccountId);
    public void StartCall(string chatId, bool video) => Core.Dispatch("start_call", new { chat_id = chatId, video }, _activeAccountId);
    public void AnswerCall() => Core.Dispatch("answer_call", null, ActiveCall?.AccountId ?? _activeAccountId);
    public void DeclineCall() => Core.Dispatch("decline_call", null, ActiveCall?.AccountId ?? _activeAccountId);
    public void HangupCall() => Core.Dispatch("hangup_call", null, ActiveCall?.AccountId ?? _activeAccountId);
    public void ToggleCallMute() => Core.Dispatch("toggle_call_mute", null, ActiveCall?.AccountId ?? _activeAccountId);
    public void ToggleCallVideo() => Core.Dispatch("toggle_call_video", null, ActiveCall?.AccountId ?? _activeAccountId);
    public void SelectCallDevice(string kind, string deviceId) => Core.Dispatch("select_call_device", new { kind, device_id = deviceId }, ActiveCall?.AccountId ?? _activeAccountId);

    // Accounts & Auth
    private void DispatchAndReportErrors(string type, object? payload, string? accountId, string failure)
    {
        var response = Core.Dispatch(type, payload, accountId);
        if (response is null)
        {
            ShowToast(failure, isError: true);
            return;
        }
        try
        {
            var root = response.RootElement;
            if (root.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True) return;
            var message = root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.String
                ? error.GetString()
                : null;
            ShowToast(string.IsNullOrWhiteSpace(message) ? failure : message, isError: true);
        }
        finally
        {
            response.Dispose();
        }
    }

    public void SwitchAccount(string accountId)
    {
        if (accountId == _activeAccountId) return;
        ActiveAccountId = accountId;
        ResetActiveAccountView();
        DispatchAndReportErrors("switch_account", new { account_id = accountId }, accountId, "Could not switch account.");
    }
    public void AddAccount() => DispatchAndReportErrors("add_account", null, null, "Could not add account.");
    public void RemoveAccount(string accountId) => DispatchAndReportErrors("remove_account", new { account_id = accountId }, accountId, "Could not remove account.");
    public void RequestPairCode(string phone) => DispatchAndReportErrors("pair_phone", new { phone }, _activeAccountId, "Could not request a pairing code.");
    public void Reconnect() => DispatchAndReportErrors("reconnect", null, _activeAccountId, "Could not reconnect.");
    public void Unlink() => DispatchAndReportErrors("unlink", null, _activeAccountId, "Could not unlink this device.");
    public void UpdateProfile(string? name, string? about) => Core.Dispatch("update_profile", new { name, about }, _activeAccountId);

    // Settings, Privacy, App Lock, Updates
    public void UpdateSettings(SettingsDto updated)
    {
        Settings = updated;
        Core.Dispatch("update_settings", updated, _activeAccountId);
    }
    public void LoadSettingsData()
    {
        Core.Dispatch("load_storage_stats", null, _activeAccountId);
        Core.Dispatch("fetch_privacy", null, _activeAccountId);
        Core.Dispatch("fetch_blocklist", null, _activeAccountId);
        RefreshCallDevices();
    }
    public void ClearMediaCache() => Core.Dispatch("clear_cache", null, _activeAccountId);
    public void SetPrivacy(string category, string value) => Core.Dispatch("set_privacy", new { category, value }, _activeAccountId);
    public void SetReadReceipts(bool enabled) => Core.Dispatch("set_read_receipts", new { enabled }, _activeAccountId);
    public void LoadStarred() => Core.Dispatch("load_starred", null, _activeAccountId);
    public void LoadMessageInfo(string chatId, string messageId) => Core.Dispatch("load_message_info", new { chat_id = chatId, message_id = messageId }, _activeAccountId);
    public void CheckForUpdates() => Core.Dispatch("check_updates");
    public void DownloadUpdate() => Core.Dispatch("download_update");
    /// <summary>Hands the downloaded update to the helper. The core answers
    /// with the `installing` state and the shell quits for it.</summary>
    public void InstallUpdate() => Core.Dispatch("install_update");

    public bool TryUnlockApp(string passcode)
    {
        var doc = Core.Dispatch("unlock_app", new { passcode });
        var ok = doc is not null && doc.RootElement.TryGetProperty("ok", out var v) && v.GetBoolean();
        if (ok) AppLocked = false;
        return ok;
    }

    public void SetAppLockPasscode(string? passcode) => Core.Dispatch("set_app_lock", new { passcode });
    public void LockAppNow() { if (AppLockConfigured) { AppLocked = true; Core.Dispatch("lock_app"); } }

    // Selection helpers
    public void ToggleMessageSelected(MessageItemVm msg)
    {
        msg.IsSelected = !msg.IsSelected;
        if (msg.IsSelected) SelectedMessageIds.Add(msg.Id);
        else SelectedMessageIds.Remove(msg.Id);
        OnPropertyChanged(nameof(SelectedMessageIds));
    }

    public void ClearMessageSelection()
    {
        SelectedMessageIds.Clear();
        foreach (var m in OpenMessages) m.IsSelected = false;
        OnPropertyChanged(nameof(SelectedMessageIds));
    }

    // Dialog trigger helpers
    public void RequestImagePreview(string mediaPath, string? caption = null) => ImagePreviewRequested?.Invoke(mediaPath, caption ?? "");
    public void RequestMessageInfo(MessageItemVm msg) { LoadMessageInfo(msg.Chat, msg.Id); MessageInfoRequested?.Invoke(msg); }
    public void RequestPollVotes(MessageItemVm msg) => PollVotesRequested?.Invoke(msg);
    public void RequestForward(List<string> messageIds) => ForwardRequested?.Invoke(messageIds);
}
