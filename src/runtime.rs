//! WinUI-facing runtime state, command handling, and event translation.
//!
//! The runtime is interface-agnostic: it owns one backend per account and
//! speaks only JSON commands and events with the host process.

use std::path::Path;
use std::time::{SystemTime, UNIX_EPOCH};

use base64::Engine as _;
use serde::{Deserialize, Serialize};
use serde_json::Value;

pub const VERSION: &str = env!("CARGO_PKG_VERSION");

pub fn unix_now() -> i64 {
    SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|since| since.as_secs() as i64)
        .unwrap_or(0)
}

fn non_empty(value: &str) -> Option<String> {
    let trimmed = value.trim();
    (!trimmed.is_empty()).then(|| trimmed.to_owned())
}

fn path_string(path: &Path) -> String {
    path.to_string_lossy().into_owned()
}

fn domain_of(url: &str) -> Option<String> {
    let without_scheme = url.split_once("://").map(|(_, rest)| rest).unwrap_or(url);
    let host = without_scheme
        .split(['/', '?', '#'])
        .next()
        .unwrap_or_default()
        .trim();
    non_empty(host)
}

#[derive(Clone, Debug, Default, Deserialize)]
#[serde(default)]
pub struct InitConfigDto {
    pub target: Option<String>,
    pub verbose: bool,
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct StateSnapshotDto {
    pub settings: SettingsDto,
    pub accounts: Vec<AccountSummaryDto>,
    pub active_account_id: String,
    pub app_locked: bool,
    pub app_lock_configured: bool,
    pub theme_presets: Vec<ThemePresetDto>,
    pub version: String,
}

impl Default for StateSnapshotDto {
    fn default() -> Self {
        Self {
            settings: SettingsDto::default(),
            accounts: Vec::new(),
            active_account_id: "1".into(),
            app_locked: false,
            app_lock_configured: false,
            theme_presets: Vec::new(),
            version: VERSION.into(),
        }
    }
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct AccountSummaryDto {
    pub id: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub name: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub phone: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub about: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub avatar_path: Option<String>,
    pub link_status: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub qr_payload: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub pair_code: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub pairing_phone: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub status_detail: Option<String>,
    pub syncing: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub sync_percent: Option<u32>,
    pub unread_chats: i32,
    pub active: bool,
    pub locked_chats_exist: bool,
    pub archived_chats_exist: bool,
    pub account_settings: AccountSettingsDto,
}

impl Default for AccountSummaryDto {
    fn default() -> Self {
        Self {
            id: "1".into(),
            name: None,
            phone: None,
            about: None,
            avatar_path: None,
            link_status: "starting".into(),
            qr_payload: None,
            pair_code: None,
            pairing_phone: None,
            status_detail: None,
            syncing: false,
            sync_percent: None,
            unread_chats: 0,
            active: false,
            locked_chats_exist: false,
            archived_chats_exist: false,
            account_settings: AccountSettingsDto::default(),
        }
    }
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct AccountSettingsDto {
    pub send_read_receipts: bool,
    pub send_typing: bool,
    pub link_previews_disabled: bool,
    pub keep_chats_archived: bool,
}

impl Default for AccountSettingsDto {
    fn default() -> Self {
        Self {
            send_read_receipts: true,
            send_typing: true,
            link_previews_disabled: false,
            keep_chats_archived: false,
        }
    }
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct ThemePresetDto {
    pub id: String,
    pub name: String,
    pub dark: bool,
    pub accent: String,
    pub sidebar: String,
    pub chat: String,
    pub panel: String,
    pub outgoing: String,
    pub incoming: String,
    pub text: String,
    pub muted: String,
}

impl Default for ThemePresetDto {
    fn default() -> Self {
        Self {
            id: String::new(),
            name: String::new(),
            dark: false,
            accent: "#00A884".into(),
            sidebar: "#111B21".into(),
            chat: "#0B141A".into(),
            panel: "#202C33".into(),
            outgoing: "#005C4B".into(),
            incoming: "#202C33".into(),
            text: "#E9EDEF".into(),
            muted: "#8696A0".into(),
        }
    }
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct SettingsDto {
    pub theme: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub custom_theme: Option<String>,
    pub wallpaper_color: String,
    pub wallpaper_doodles: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub wallpaper_image: Option<String>,
    pub zoom: f32,
    pub notifications_enabled: bool,
    pub notification_preview: bool,
    pub notification_sound: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub download_dir: Option<String>,
    pub auto_download: bool,
    pub proxy: String,
    pub autostart: bool,
    pub start_hidden: bool,
    pub minimize_to_tray: bool,
    pub language: String,
    pub auto_lock: String,
    pub chat_export_allowed: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub call_mic_id: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub call_speaker_id: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub call_camera_id: Option<String>,
    pub prefetch_history: bool,
    pub group_calls_enabled: bool,
}

impl Default for SettingsDto {
    fn default() -> Self {
        Self {
            theme: "system".into(),
            custom_theme: None,
            wallpaper_color: "theme".into(),
            wallpaper_doodles: true,
            wallpaper_image: None,
            zoom: 1.0,
            notifications_enabled: true,
            notification_preview: true,
            notification_sound: "default".into(),
            download_dir: None,
            auto_download: true,
            proxy: String::new(),
            autostart: false,
            start_hidden: false,
            minimize_to_tray: true,
            language: "system".into(),
            auto_lock: "off".into(),
            chat_export_allowed: true,
            call_mic_id: None,
            call_speaker_id: None,
            call_camera_id: None,
            prefetch_history: true,
            group_calls_enabled: crate::calls::group_calls_enabled(),
        }
    }
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct LabelDto {
    pub id: String,
    pub name: String,
    pub color_hex: String,
    pub created_at: i64,
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct ChatDto {
    pub id: String,
    pub name: String,
    pub kind: String,
    pub last_activity: i64,
    pub unread: u32,
    pub archived: bool,
    pub pinned: bool,
    pub favorite: bool,
    pub locked: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub muted_until: Option<i64>,
    pub muted: bool,
    pub blocked: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub avatar_path: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub last_preview: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub last_sender: Option<String>,
    pub last_from_me: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub last_delivery: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub draft: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub activity_text: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub description: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub phone: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub disappearing_seconds: Option<u32>,
    pub labels: Vec<String>,
    pub participant_count: i32,
    pub announce_only: bool,
    pub locked_settings: bool,
    pub am_admin: bool,
}

impl Default for ChatDto {
    fn default() -> Self {
        Self {
            id: String::new(),
            name: String::new(),
            kind: "direct".into(),
            last_activity: 0,
            unread: 0,
            archived: false,
            pinned: false,
            favorite: false,
            locked: false,
            muted_until: None,
            muted: false,
            blocked: false,
            avatar_path: None,
            last_preview: None,
            last_sender: None,
            last_from_me: false,
            last_delivery: None,
            draft: None,
            activity_text: None,
            description: None,
            phone: None,
            disappearing_seconds: None,
            labels: Vec::new(),
            participant_count: 0,
            announce_only: false,
            locked_settings: false,
            am_admin: false,
        }
    }
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct ContactDto {
    pub id: String,
    pub name: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub phone: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub about: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub avatar_path: Option<String>,
    pub is_admin: bool,
    pub is_super_admin: bool,
    pub blocked: bool,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct QuotedDto {
    pub id: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub chat: Option<String>,
    pub sender: String,
    pub sender_name: String,
    pub from_me: bool,
    pub preview: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub thumbnail_path: Option<String>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct ReactionDto {
    pub sender: String,
    pub sender_name: String,
    pub emoji: String,
    pub from_me: bool,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct LinkPreviewDto {
    pub url: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub title: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub description: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub domain: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub thumbnail_path: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub thumbnail_base64: Option<String>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct PollOptionDto {
    pub index: i32,
    pub label: String,
    pub votes: i32,
    pub voted_by_me: bool,
    pub voters: Vec<PollVoterDto>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct PollVoterDto {
    pub id: String,
    pub name: String,
    pub timestamp: i64,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct InteractiveButtonDto {
    pub index: i32,
    pub label: String,
    pub kind: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub copy_code: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub url: Option<String>,
    pub enabled: bool,
    pub choices: Vec<InteractiveOptionDto>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct InteractiveOptionDto {
    pub index: i32,
    pub section: String,
    pub title: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub description: Option<String>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct InteractiveCardDto {
    #[serde(skip_serializing_if = "Option::is_none")]
    pub card_index: Option<i32>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub header: Option<String>,
    pub body: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub footer: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub image_path: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub thumbnail_base64: Option<String>,
    pub has_image: bool,
    pub buttons: Vec<InteractiveButtonDto>,
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct MessageDto {
    pub chat: String,
    pub id: String,
    pub sender: String,
    pub sender_name: String,
    pub from_me: bool,
    pub timestamp: i64,
    pub kind: String,
    pub text: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub caption: Option<String>,
    pub delivery: String,
    pub edited: bool,
    pub forwarded: bool,
    pub frequently_forwarded: bool,
    pub starred: bool,
    pub pinned: bool,
    pub view_once: bool,
    pub has_motion_clip: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub motion_path: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub media_path: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub thumbnail_path: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub thumbnail_base64: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub mime: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub file_name: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub file_size: Option<u64>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub duration_secs: Option<u32>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub width: Option<i32>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub height: Option<i32>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub waveform: Option<Vec<f32>>,
    pub downloading: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub download_percent: Option<u8>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub media_error: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub latitude: Option<f64>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub longitude: Option<f64>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub location_name: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub location_address: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub contact_name: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub contact_phone: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub poll_question: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub poll_max_choices: Option<i32>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub poll_options: Option<Vec<PollOptionDto>>,
    pub poll_incomplete: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub call_status: Option<String>,
    pub call_video: bool,
    pub call_group: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub interactive_footer: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub interactive_buttons: Option<Vec<InteractiveButtonDto>>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub interactive_cards: Option<Vec<InteractiveCardDto>>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub link_preview: Option<LinkPreviewDto>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub quoted: Option<QuotedDto>,
    pub reactions: Vec<ReactionDto>,
}

impl Default for MessageDto {
    fn default() -> Self {
        Self {
            chat: String::new(),
            id: String::new(),
            sender: String::new(),
            sender_name: String::new(),
            from_me: false,
            timestamp: 0,
            kind: "text".into(),
            text: String::new(),
            caption: None,
            delivery: "sent".into(),
            edited: false,
            forwarded: false,
            frequently_forwarded: false,
            starred: false,
            pinned: false,
            view_once: false,
            has_motion_clip: false,
            motion_path: None,
            media_path: None,
            thumbnail_path: None,
            thumbnail_base64: None,
            mime: None,
            file_name: None,
            file_size: None,
            duration_secs: None,
            width: None,
            height: None,
            waveform: None,
            downloading: false,
            download_percent: None,
            media_error: None,
            latitude: None,
            longitude: None,
            location_name: None,
            location_address: None,
            contact_name: None,
            contact_phone: None,
            poll_question: None,
            poll_max_choices: None,
            poll_options: None,
            poll_incomplete: false,
            call_status: None,
            call_video: false,
            call_group: false,
            interactive_footer: None,
            interactive_buttons: None,
            interactive_cards: None,
            link_preview: None,
            quoted: None,
            reactions: Vec::new(),
        }
    }
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct PinnedMessageDto {
    pub message_id: String,
    pub preview: String,
    pub sender_name: String,
    pub pinned_at: i64,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct StarredMessageDto {
    pub chat_id: String,
    pub chat_name: String,
    pub message: MessageDto,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct CallLogEntryDto {
    pub id: String,
    pub chat_id: String,
    pub chat_name: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub avatar_path: Option<String>,
    pub timestamp: i64,
    pub incoming: bool,
    pub video: bool,
    pub group: bool,
    pub status: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub duration_secs: Option<u32>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct CallParticipantDto {
    pub id: String,
    pub name: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub avatar_path: Option<String>,
    pub muted: bool,
    pub video: bool,
    pub state: String,
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct ActiveCallDto {
    pub account_id: String,
    pub call_id: String,
    pub chat_id: String,
    pub peer_name: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub peer_avatar_path: Option<String>,
    pub phase: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub outcome: Option<String>,
    pub video: bool,
    pub group: bool,
    pub muted: bool,
    pub local_video_on: bool,
    pub remote_video_on: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub connected_at_unix: Option<i64>,
    pub participants: Vec<CallParticipantDto>,
}

impl Default for ActiveCallDto {
    fn default() -> Self {
        Self {
            account_id: "1".into(),
            call_id: String::new(),
            chat_id: String::new(),
            peer_name: String::new(),
            peer_avatar_path: None,
            phase: "placing".into(),
            outcome: None,
            video: false,
            group: false,
            muted: false,
            local_video_on: false,
            remote_video_on: false,
            connected_at_unix: None,
            participants: Vec::new(),
        }
    }
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct AudioDeviceDto {
    pub id: String,
    pub name: String,
    pub is_default: bool,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct CallDevicesDto {
    pub microphones: Vec<AudioDeviceDto>,
    pub speakers: Vec<AudioDeviceDto>,
    pub cameras: Vec<AudioDeviceDto>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct ChatMediaSummaryDto {
    pub chat_id: String,
    pub media: Vec<MessageDto>,
    pub docs: Vec<MessageDto>,
    pub links: Vec<ChatLinkDto>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct ChatLinkDto {
    pub message_id: String,
    pub url: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub title: Option<String>,
    pub timestamp: i64,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct MessageReceiptsDto {
    pub chat_id: String,
    pub message_id: String,
    pub read: Vec<ReceiptEntryDto>,
    pub delivered: Vec<ReceiptEntryDto>,
    pub played: Vec<ReceiptEntryDto>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct ReceiptEntryDto {
    pub user_id: String,
    pub name: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub timestamp: Option<i64>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct StorageStatsDto {
    pub images: u64,
    pub videos: u64,
    pub audio: u64,
    pub documents: u64,
    pub stickers: u64,
    pub avatars: u64,
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct PrivacySnapshotDto {
    pub last_seen: String,
    pub online: String,
    pub profile_photo: String,
    pub about: String,
    pub groups: String,
    pub read_receipts: bool,
    pub call_silence_unknown: bool,
}

impl Default for PrivacySnapshotDto {
    fn default() -> Self {
        Self {
            last_seen: "contacts".into(),
            online: "all".into(),
            profile_photo: "contacts".into(),
            about: "contacts".into(),
            groups: "contacts".into(),
            read_receipts: true,
            call_silence_unknown: false,
        }
    }
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct GifDto {
    pub id: String,
    pub title: String,
    pub preview_url: String,
    pub full_url: String,
    pub width: i32,
    pub height: i32,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct StickerPackDto {
    pub name: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub author: Option<String>,
    pub paths: Vec<String>,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct AudioPlaybackDto {
    #[serde(skip_serializing_if = "Option::is_none")]
    pub chat_id: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub message_id: Option<String>,
    pub playing: bool,
    pub position_secs: f64,
    pub duration_secs: f64,
    pub speed: f32,
}

#[derive(Clone, Debug, Default, Serialize, Deserialize)]
#[serde(default)]
pub struct VoiceRecordingDto {
    pub active: bool,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub chat_id: Option<String>,
    pub elapsed_secs: f64,
    pub level: f32,
}

#[derive(Clone, Debug, Serialize, Deserialize)]
#[serde(default)]
pub struct UpdateStatusDto {
    pub state: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub latest_version: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub release_notes: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub error: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub download_percent: Option<u8>,
    /// Why this copy cannot install the release it found (the update is
    /// still announced): package-managed, no marker file, and so on.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub unsupported: Option<String>,
    /// The release page, for copies that must download their update by hand.
    #[serde(skip_serializing_if = "Option::is_none")]
    pub url: Option<String>,
}

impl Default for UpdateStatusDto {
    fn default() -> Self {
        Self {
            state: "idle".into(),
            latest_version: None,
            release_notes: None,
            error: None,
            download_percent: None,
            unsupported: None,
            url: None,
        }
    }
}

/// What an update worker thread reports back to the runtime. The workers
/// block on network and installer operations, so they run off the FFI
/// thread and speak only through this channel; `poll_events` drains it.
pub enum UpdateWorkerEvent {
    /// A check finished: up to date, or a newer release with the reason it
    /// cannot be installed here when there is one.
    Checked(Result<CheckOutcome, String>),
    /// Download progress: bytes received of the published size.
    Progress { received: u64, total: u64 },
    /// A download finished; the staged update moves into the runtime.
    Downloaded(Result<Box<crate::updates::Prepared>, String>),
    /// The handoff started the helper (`Ok`), or failed before it.
    Installed(Result<(), String>),
}

/// What a check learned, for [`UpdateWorkerEvent::Checked`].
pub enum CheckOutcome {
    UpToDate,
    Available {
        release: crate::updates::Release,
        unsupported: Option<String>,
    },
}

#[derive(Clone, Debug, Serialize)]
pub struct FfiEventEnvelope {
    #[serde(rename = "type")]
    pub kind: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    pub account_id: Option<String>,
    pub payload: Value,
}

impl FfiEventEnvelope {
    pub fn new(kind: &str, account: Option<&str>, payload: Value) -> Self {
        Self {
            kind: kind.into(),
            account_id: account.map(str::to_owned),
            payload,
        }
    }
}

fn rgb_hex(rgb: [u8; 3]) -> String {
    format!("#{:02x}{:02x}{:02x}", rgb[0], rgb[1], rgb[2])
}

pub fn theme_presets() -> Vec<ThemePresetDto> {
    crate::theme::presets()
        .map(|theme| {
            let palette = theme.palette;
            ThemePresetDto {
                id: theme
                    .filename
                    .trim_end_matches(".json")
                    .to_lowercase()
                    .replace(' ', "-"),
                name: theme.display_name().into(),
                dark: palette.dark,
                accent: rgb_hex(palette.accent),
                sidebar: rgb_hex(palette.panel),
                chat: rgb_hex(palette.chat),
                panel: rgb_hex(palette.panel),
                outgoing: rgb_hex(palette.bubble_out),
                incoming: rgb_hex(palette.bubble_in),
                text: rgb_hex(palette.text),
                muted: rgb_hex(palette.secondary),
            }
        })
        .collect()
}

#[derive(Clone)]
pub struct FfiWake {
    callback: std::sync::Arc<dyn Fn() + Send + Sync>,
}

impl FfiWake {
    pub fn new(callback: impl Fn() + Send + Sync + 'static) -> Self {
        Self {
            callback: std::sync::Arc::new(callback),
        }
    }
    pub fn noop() -> Self {
        Self::new(|| {})
    }
    pub fn wake(&self) {
        (self.callback)()
    }
    pub fn backend_waker(&self) -> crate::backend::Waker {
        let waker = crate::backend::Waker::default();
        waker.attach_callback(self.callback.clone());
        waker
    }
}

/// Size and modification time of a non-empty cached profile picture. `None`
/// covers both a missing file and the worker's empty known-no-picture marker.
type AvatarVersion = Option<(u64, Option<SystemTime>)>;

/// Minimum pause before asking the phone for older history again after an empty
/// or timed-out answer; doubles on consecutive misses up to ten minutes.
const PHONE_HISTORY_COOLDOWN: std::time::Duration = std::time::Duration::from_secs(2);
const PHONE_HISTORY_MAX_COOLDOWN: std::time::Duration = std::time::Duration::from_secs(600);

#[derive(Clone, Debug, Default)]
struct ChatHistoryState {
    archive_complete: bool,
    fetching_phone: bool,
    phone_explicit: bool,
    phone_exhausted: bool,
    phone_answered: Option<std::time::Instant>,
    phone_misses: u32,
    phone_delivered: bool,
}

pub struct Runtime {
    pub settings: crate::settings::Settings,
    pub roster: crate::settings::AccountRoster,
    pub roster_writable: bool,
    pub dirs: crate::paths::AppDirs,
    pub backends: std::collections::BTreeMap<String, crate::backend::Backend>,
    pub summaries: std::collections::BTreeMap<String, AccountSummaryDto>,
    pub chats: std::collections::BTreeMap<String, Vec<ChatDto>>,
    pub contacts: std::collections::BTreeMap<String, Vec<ContactDto>>,
    pub labels: std::collections::BTreeMap<String, Vec<LabelDto>>,
    /// Canonical id each account reported as its own, for its profile picture.
    pub self_ids: std::collections::BTreeMap<String, String>,
    /// Every profile-picture id already asked for, so a chat or contact that
    /// appears repeatedly does not queue the same lookup again.
    pub avatar_requests: std::collections::BTreeMap<String, std::collections::HashSet<String>>,
    /// Profile pictures waiting for a lookup slot. The worker starts one
    /// network task per command, so the runtime sends only a few at a time.
    /// `avatar_queue` is for people and groups shown in the chat shell;
    /// contacts queue behind them so a large address book cannot hold back
    /// the rows on screen.
    pub avatar_queue: std::collections::BTreeMap<String, std::collections::VecDeque<String>>,
    pub avatar_contact_queue:
        std::collections::BTreeMap<String, std::collections::VecDeque<String>>,
    pub avatar_in_flight: std::collections::BTreeMap<String, std::collections::HashSet<String>>,
    /// Length and modification time of each remembered preview file. The file
    /// name stays the same when a picture changes, so the path alone cannot
    /// tell a refresh the interface must redraw from one it must not.
    avatar_versions:
        std::collections::BTreeMap<String, std::collections::BTreeMap<String, AvatarVersion>>,
    chat_history:
        std::collections::BTreeMap<String, std::collections::BTreeMap<String, ChatHistoryState>>,
    pub queued: std::collections::VecDeque<FfiEventEnvelope>,
    pub wake: FfiWake,
    pub app_locked: bool,
    pub app_lock_configured: bool,
    pub local_frame: Option<crate::rgba::RgbaImage>,
    pub remote_frame: Option<crate::rgba::RgbaImage>,
    pub update_status: UpdateStatusDto,
    /// The newer release the last check found, kept for `download_update`.
    pub update_release: Option<crate::updates::Release>,
    /// The verified download, waiting for the user's explicit restart.
    pub update_prepared: Option<Box<crate::updates::Prepared>>,
    /// The running check, download or install worker's report channel.
    /// `Some` doubles as the busy flag: only one update operation at a time.
    update_events: Option<std::sync::mpsc::Receiver<UpdateWorkerEvent>>,
    /// When the next automatic check is due, while the setting is on.
    next_update_check: Option<SystemTime>,
    /// Carried into the relaunched app's command line on install.
    verbose: bool,
}

/// Profile-picture lookups one account may have running at once. A cached
/// answer comes back immediately, but a missing or stale picture costs a
/// network lookup; the queue keeps a large contact list from starting all of
/// them together.
const AVATAR_LOOKUPS_AT_ONCE: usize = 4;

impl Runtime {
    pub fn new(config: &InitConfigDto, wake: FfiWake) -> Self {
        let dirs = crate::paths::AppDirs::discover();
        let settings = crate::settings::Settings::load(&dirs.settings_file());
        crate::proxy::configure(&settings.proxy);

        let roster_path = dirs.accounts_file();
        let roster_file_exists = roster_path.exists();
        let (mut roster, roster_readable) = match crate::settings::AccountRoster::load(&roster_path)
        {
            Ok(roster) => (roster, true),
            Err(error) => {
                log::warn!("accounts.json is unreadable; not overwriting it: {error}");
                (crate::settings::AccountRoster::default(), false)
            }
        };
        // A first run, or a hand-written roster with no entries, starts the
        // first account so its backend can pair the phone. Never repair an
        // unreadable roster by overwriting it: it may be the only record of
        // the existing accounts.
        let mut persist_roster = false;
        if roster.order.is_empty() {
            roster = crate::settings::AccountRoster::default();
            persist_roster = roster_readable;
        }
        persist_roster |= roster_readable && !roster_file_exists;
        if persist_roster && let Err(error) = save_roster_to(&dirs, &roster) {
            log::warn!("could not save accounts.json: {error}");
        }

        let mut runtime = Self {
            settings,
            roster,
            roster_writable: roster_readable,
            dirs,
            backends: Default::default(),
            summaries: Default::default(),
            chats: Default::default(),
            contacts: Default::default(),
            labels: Default::default(),
            self_ids: Default::default(),
            avatar_requests: Default::default(),
            avatar_queue: Default::default(),
            avatar_contact_queue: Default::default(),
            avatar_in_flight: Default::default(),
            avatar_versions: Default::default(),
            chat_history: Default::default(),
            queued: Default::default(),
            wake,
            app_locked: false,
            app_lock_configured: false,
            local_frame: None,
            remote_frame: None,
            update_status: UpdateStatusDto::default(),
            update_release: None,
            update_prepared: None,
            update_events: None,
            // The first automatic check waits a moment so startup traffic
            // (linking, history sync) is not competing with it.
            next_update_check: Some(SystemTime::now() + std::time::Duration::from_secs(20)),
            verbose: config.verbose,
        };
        runtime.spawn_accounts();
        runtime
    }

    fn spawn_accounts(&mut self) {
        let ids = self.roster.order.clone();
        for id in ids {
            if let Err(error) = self.spawn_account(&id) {
                log::warn!("could not start account {id}: {error}");
                self.summaries.insert(
                    id.clone(),
                    AccountSummaryDto {
                        id,
                        link_status: "failed".into(),
                        status_detail: Some(format!(
                            "Could not open the account's folders: {error}"
                        )),
                        ..AccountSummaryDto::default()
                    },
                );
            }
        }
    }

    fn spawn_account(&mut self, id: &str) -> std::io::Result<()> {
        if self.backends.contains_key(id) {
            return Ok(());
        }
        let Some(account_id) = crate::model::AccountId::parse(id) else {
            return Err(std::io::Error::new(
                std::io::ErrorKind::InvalidInput,
                "unsafe account id",
            ));
        };
        let account_dirs = self.dirs.account(&account_id);
        account_dirs.ensure()?;
        // Until the worker reports, an existing session is treated as a
        // linked account reconnecting. A missing one is certainly unlinked,
        // so a first run opens directly on pairing instead of flashing the
        // chat shell. The worker's own device-linked marker refines the
        // aborted-pairing case as soon as it starts.
        let had_session = account_dirs.session_db().exists();
        let mut backend = crate::backend::Backend::spawn(account_dirs, self.wake.backend_waker());
        backend.send(crate::backend::Command::SetDownloadFolder(
            self.settings.download_folder.clone(),
        ));
        backend.send(crate::backend::Command::SetKeepChatsArchived(
            self.settings.keep_chats_archived,
        ));
        backend.start();
        self.backends.insert(id.to_owned(), backend);
        self.summaries
            .entry(id.to_owned())
            .or_insert_with(|| AccountSummaryDto {
                id: id.to_owned(),
                link_status: if had_session {
                    "connecting".into()
                } else {
                    "unlinked".into()
                },
                ..AccountSummaryDto::default()
            });
        Ok(())
    }

    fn summary_for(&self, id: &str) -> AccountSummaryDto {
        let mut summary = self
            .summaries
            .get(id)
            .cloned()
            .unwrap_or_else(|| AccountSummaryDto {
                id: id.to_owned(),
                link_status: "starting".into(),
                ..AccountSummaryDto::default()
            });
        summary.active = id == self.roster.active.as_str();
        summary.unread_chats = self
            .chats
            .get(id)
            .map(|chats| {
                chats
                    .iter()
                    .filter(|chat| !chat.archived && !chat.locked && chat.unread > 0)
                    .count() as i32
            })
            .unwrap_or(0);
        summary.locked_chats_exist = self
            .chats
            .get(id)
            .is_some_and(|chats| chats.iter().any(|chat| chat.locked));
        summary.archived_chats_exist = self
            .chats
            .get(id)
            .is_some_and(|chats| chats.iter().any(|chat| chat.archived));
        summary
    }

    fn account_summaries(&self) -> Vec<AccountSummaryDto> {
        self.roster
            .order
            .iter()
            .map(|id| self.summary_for(id))
            .collect()
    }

    fn emit_accounts_updated(&mut self) {
        let accounts = self.account_summaries();
        self.queued.push_back(FfiEventEnvelope::new(
            "accounts_updated",
            None,
            serde_json::json!(accounts),
        ));
        self.wake.wake();
    }

    fn emit_cached_account_state(&mut self, account_id: &str) {
        let chats = self.chats.get(account_id).cloned().unwrap_or_default();
        let contacts = self.contacts.get(account_id).cloned().unwrap_or_default();
        let labels = self.labels.get(account_id).cloned().unwrap_or_default();
        self.queued.push_back(FfiEventEnvelope::new(
            "chats",
            Some(account_id),
            serde_json::json!(chats),
        ));
        self.queued.push_back(FfiEventEnvelope::new(
            "contacts",
            Some(account_id),
            serde_json::json!(contacts),
        ));
        self.queued.push_back(FfiEventEnvelope::new(
            "labels",
            Some(account_id),
            serde_json::json!(labels),
        ));
        self.wake.wake();
    }

    fn avatar_version(path: &Path) -> AvatarVersion {
        let metadata = std::fs::metadata(path).ok()?;
        (metadata.len() > 0).then(|| (metadata.len(), metadata.modified().ok()))
    }

    /// The non-empty preview picture already on disk, shown while the worker
    /// decides whether it is still fresh. An empty file is a negative cache
    /// entry, not a picture. Remember its version too: a later picture change
    /// rewrites this same file name, and the interface still has to redraw it.
    fn cached_avatar_path(&mut self, account_id: &str, id: &str) -> Option<String> {
        let account = crate::model::AccountId::parse(account_id)?;
        let path = self.dirs.account(&account).avatar_file(id, false);
        let version = Self::avatar_version(&path);
        let has_picture = version.is_some();
        self.avatar_versions
            .entry(account_id.to_owned())
            .or_default()
            .entry(id.to_owned())
            .or_insert(version);
        has_picture.then(|| path_string(&path))
    }

    fn chat_dto_for(&mut self, account_id: &str, chat: &crate::model::Chat) -> ChatDto {
        let mut dto = chat_dto(chat);
        dto.avatar_path = self.cached_avatar_path(account_id, &chat.id);
        dto
    }

    fn contact_dto_for(&mut self, account_id: &str, contact: &crate::model::Contact) -> ContactDto {
        let mut dto = contact_dto(contact);
        dto.avatar_path = self.cached_avatar_path(account_id, &contact.id);
        dto
    }

    /// Queues one lookup for a profile picture. Even when a file is already
    /// cached, the worker answers a fresh one without network traffic and
    /// revalidates a stale one, so this first request is what keeps pictures
    /// current. `avatar_requests` keeps the request itself once per runtime.
    fn request_avatar(&mut self, account_id: &str, id: &str, shell_row: bool) {
        if id.is_empty() {
            return;
        }
        let first = self
            .avatar_requests
            .entry(account_id.to_owned())
            .or_default()
            .insert(id.to_owned());
        if !first {
            if shell_row {
                self.promote_avatar(account_id, id);
            }
            return;
        }
        let queue = if shell_row {
            &mut self.avatar_queue
        } else {
            &mut self.avatar_contact_queue
        };
        queue
            .entry(account_id.to_owned())
            .or_default()
            .push_back(id.to_owned());
    }

    /// Moves a contact-list lookup behind the chat rows it belongs to when
    /// the contact later appears as a chat. Finished or running lookups need
    /// no move: they are already ahead of anything still queued.
    fn promote_avatar(&mut self, account_id: &str, id: &str) {
        if self
            .avatar_in_flight
            .get(account_id)
            .is_some_and(|ids| ids.contains(id))
            || self
                .avatar_queue
                .get(account_id)
                .is_some_and(|queue| queue.iter().any(|queued| queued.as_str() == id))
        {
            return;
        }
        let queued = self
            .avatar_contact_queue
            .get_mut(account_id)
            .and_then(|queue| {
                let position = queue.iter().position(|queued| queued.as_str() == id)?;
                queue.remove(position)
            });
        let Some(id) = queued else {
            return;
        };
        self.avatar_queue
            .entry(account_id.to_owned())
            .or_default()
            .push_back(id);
    }

    /// Starts lookups only after a batch of worker events has been translated.
    /// Contacts often arrive just before the chat list at startup; waiting for
    /// the batch keeps those address-book lookups behind the rows on screen.
    fn pump_queued_avatars(&mut self) {
        let mut account_ids = std::collections::BTreeSet::new();
        account_ids.extend(self.avatar_queue.keys().cloned());
        account_ids.extend(self.avatar_contact_queue.keys().cloned());
        for account_id in account_ids {
            self.pump_avatars(&account_id);
        }
    }

    fn pump_avatars(&mut self, account_id: &str) {
        loop {
            let in_flight = self
                .avatar_in_flight
                .get(account_id)
                .map_or(0, |ids| ids.len());
            if in_flight >= AVATAR_LOOKUPS_AT_ONCE {
                break;
            }
            let next = if let Some(id) = self
                .avatar_queue
                .get_mut(account_id)
                .and_then(|queue| queue.pop_front())
            {
                Some(id)
            } else {
                self.avatar_contact_queue
                    .get_mut(account_id)
                    .and_then(|queue| queue.pop_front())
            };
            let Some(id) = next else {
                break;
            };
            // A backend is never missing while its events are being translated;
            // account removal clears these queues instead.
            let Some(backend) = self.backends.get(account_id) else {
                break;
            };
            backend.send(crate::backend::Command::FetchAvatar {
                id: id.clone(),
                full: false,
            });
            self.avatar_in_flight
                .entry(account_id.to_owned())
                .or_default()
                .insert(id);
        }
    }

    fn remove_queued_avatar(&mut self, account_id: &str, id: &str) -> bool {
        let shell = self.avatar_queue.get_mut(account_id).and_then(|queue| {
            let position = queue.iter().position(|queued| queued.as_str() == id)?;
            queue.remove(position)
        });
        if shell.is_some() {
            return true;
        }
        let contact = self
            .avatar_contact_queue
            .get_mut(account_id)
            .and_then(|queue| {
                let position = queue.iter().position(|queued| queued.as_str() == id)?;
                queue.remove(position)
            });
        contact.is_some()
    }

    fn finish_avatar_request(&mut self, account_id: &str, id: &str) {
        // A stale cached picture is reported before its network refresh. That
        // first answer is enough to free the priority slot: the row already has
        // a picture, and the refresh's second answer updates it when it lands.
        let _ = self.remove_queued_avatar(account_id, id);
        if let Some(ids) = self.avatar_in_flight.get_mut(account_id) {
            ids.remove(id);
        }
    }

    fn clear_avatar_state(&mut self, account_id: &str) {
        self.self_ids.remove(account_id);
        self.avatar_requests.remove(account_id);
        self.avatar_queue.remove(account_id);
        self.avatar_contact_queue.remove(account_id);
        self.avatar_in_flight.remove(account_id);
        self.avatar_versions.remove(account_id);
    }

    fn save_roster(&self) -> std::io::Result<()> {
        if !self.roster_writable {
            return Err(std::io::Error::new(
                std::io::ErrorKind::InvalidData,
                "accounts.json is unreadable; not overwriting it",
            ));
        }
        save_roster_to(&self.dirs, &self.roster)
    }

    pub fn snapshot(&mut self) -> StateSnapshotDto {
        self.drain_backend_events();
        StateSnapshotDto {
            settings: settings_dto(&self.settings),
            accounts: self.account_summaries(),
            active_account_id: self.roster.active.clone(),
            app_locked: self.app_locked,
            app_lock_configured: self.app_lock_configured,
            theme_presets: theme_presets(),
            version: VERSION.into(),
        }
    }

    pub fn shutdown(&mut self) {
        for backend in self.backends.values_mut() {
            backend.request_shutdown();
        }
        self.backends.clear();
    }

    pub fn video_frame(
        &self,
        kind: i32,
        participant: Option<&str>,
    ) -> Option<crate::rgba::RgbaImage> {
        let _ = participant;
        match kind {
            0 => self.local_frame.clone(),
            _ => self.remote_frame.clone(),
        }
    }
}

fn save_roster_to(
    dirs: &crate::paths::AppDirs,
    roster: &crate::settings::AccountRoster,
) -> std::io::Result<()> {
    let path = dirs.accounts_file();
    if let Some(parent) = path.parent() {
        std::fs::create_dir_all(parent)?;
    }
    let contents = serde_json::to_string_pretty(roster).map_err(std::io::Error::other)?;
    fastframe_file::write(&path, contents)
}

fn settings_dto(settings: &crate::settings::Settings) -> SettingsDto {
    serde_json::to_value(settings)
        .ok()
        .and_then(|value| serde_json::from_value(value).ok())
        .unwrap_or_default()
}

fn delivery(status: crate::model::Delivery) -> String {
    match status {
        crate::model::Delivery::None => "none",
        crate::model::Delivery::Pending => "pending",
        crate::model::Delivery::Sent => "sent",
        crate::model::Delivery::Delivered => "delivered",
        crate::model::Delivery::Read => "read",
        crate::model::Delivery::Played => "played",
        crate::model::Delivery::Failed => "failed",
    }
    .into()
}

fn chat_dto(chat: &crate::model::Chat) -> ChatDto {
    ChatDto {
        id: chat.id.clone(),
        name: chat.name.clone(),
        kind: match chat.kind {
            crate::model::ChatKind::Direct => "direct",
            crate::model::ChatKind::Group => "group",
            crate::model::ChatKind::Broadcast => "broadcast",
        }
        .into(),
        last_activity: chat.last_activity,
        unread: chat.unread,
        archived: chat.archived,
        pinned: chat.pinned,
        favorite: chat.favorite,
        locked: chat.locked,
        muted_until: chat.muted_until,
        muted: chat
            .muted_until
            .is_some_and(|until| until == 0 || until > unix_now()),
        blocked: false,
        avatar_path: None,
        last_preview: chat.last.as_ref().map(|last| last.summary.clone()),
        last_sender: chat.last.as_ref().and_then(|last| last.sender_name.clone()),
        last_from_me: chat.last.as_ref().is_some_and(|last| last.from_me),
        last_delivery: chat.last.as_ref().map(|last| delivery(last.status)),
        draft: None,
        activity_text: None,
        description: chat.group_description.clone(),
        phone: (chat.kind == crate::model::ChatKind::Direct)
            .then(|| chat.id.split('@').next().unwrap_or_default().to_owned()),
        disappearing_seconds: chat.ephemeral_expiration.filter(|seconds| *seconds > 0),
        labels: chat.labels.clone(),
        participant_count: chat.participants.len() as i32,
        announce_only: chat.read_only,
        locked_settings: chat.info_locked.unwrap_or(false),
        am_admin: chat.admin,
    }
}

fn contact_dto(contact: &crate::model::Contact) -> ContactDto {
    ContactDto {
        id: contact.id.clone(),
        name: contact
            .display_name()
            .unwrap_or_else(|| contact.id.split('@').next().unwrap_or(&contact.id))
            .to_owned(),
        phone: Some(contact.id.split('@').next().unwrap_or_default().to_owned()),
        about: None,
        avatar_path: None,
        is_admin: false,
        is_super_admin: false,
        blocked: false,
    }
}

fn label_dto(label: &crate::model::Label) -> LabelDto {
    LabelDto {
        id: label.id.clone(),
        name: label.name.clone(),
        color_hex: label.color_hex.clone(),
        created_at: label.created_at,
    }
}

fn message_dto(message: &crate::model::Message) -> MessageDto {
    use crate::model::{Content, MediaState};
    let mut dto = MessageDto {
        chat: message.chat.clone(),
        id: message.id.clone(),
        sender: message.sender.clone(),
        sender_name: message.sender_name.clone().unwrap_or_else(|| {
            if message.from_me {
                "You".into()
            } else {
                message
                    .sender
                    .split('@')
                    .next()
                    .unwrap_or(&message.sender)
                    .into()
            }
        }),
        from_me: message.from_me,
        timestamp: message.timestamp,
        delivery: delivery(message.status),
        edited: message.edited,
        forwarded: message.forwarded,
        quoted: message.quoted.as_ref().map(|quoted| QuotedDto {
            id: quoted.id.clone(),
            chat: quoted.chat.clone(),
            sender: quoted.sender.clone(),
            sender_name: quoted
                .sender_name
                .clone()
                .unwrap_or_else(|| quoted.sender.clone()),
            from_me: false,
            preview: quoted.summary.clone(),
            thumbnail_path: None,
        }),
        reactions: message
            .reactions
            .iter()
            .map(|reaction| ReactionDto {
                sender: reaction.sender.clone(),
                sender_name: reaction.sender.clone(),
                emoji: reaction.emoji.clone(),
                from_me: reaction.from_me,
            })
            .collect(),
        ..MessageDto::default()
    };
    let media_fields = |dto: &mut MessageDto, media: &crate::model::Media| {
        dto.media_path = media.path.as_ref().map(|path| path_string(path));
        dto.mime = Some(media.mime.clone());
        dto.file_size = Some(media.size);
        dto.width = media.width.map(|v| v as i32);
        dto.height = media.height.map(|v| v as i32);
        dto.downloading = matches!(media.state, MediaState::Downloading);
        dto.media_error = match &media.state {
            MediaState::Failed(error) => Some(error.clone()),
            _ => None,
        };
    };
    let encode_thumbnail = |bytes: Option<&Vec<u8>>| {
        bytes
            .filter(|data| !data.is_empty())
            .map(|data| base64::engine::general_purpose::STANDARD.encode(data))
    };
    let interactive_buttons = |buttons: &[crate::model::InteractiveButton]| {
        buttons
            .iter()
            .enumerate()
            .map(|(index, button)| {
                let (kind, copy_code, url, choices, enabled) = match &button.action {
                    crate::model::InteractiveAction::Reply => {
                        ("reply".into(), None, None, Vec::new(), true)
                    }
                    crate::model::InteractiveAction::Copy(code) => {
                        ("copy".into(), Some(code.clone()), None, Vec::new(), true)
                    }
                    crate::model::InteractiveAction::Select(options) => (
                        "list".into(),
                        None,
                        None,
                        options
                            .iter()
                            .enumerate()
                            .map(|(opt_index, option)| InteractiveOptionDto {
                                index: opt_index as i32,
                                section: option.section.clone(),
                                title: option.title.clone(),
                                description: non_empty(&option.description),
                            })
                            .collect(),
                        !options.is_empty(),
                    ),
                    crate::model::InteractiveAction::Unavailable => {
                        if let Some(url) = &button.url {
                            ("url".into(), None, Some(url.clone()), Vec::new(), true)
                        } else {
                            ("unsupported".into(), None, None, Vec::new(), false)
                        }
                    }
                };
                InteractiveButtonDto {
                    index: index as i32,
                    label: button.label.clone(),
                    kind,
                    copy_code,
                    url,
                    enabled,
                    choices,
                }
            })
            .collect::<Vec<_>>()
    };
    match &message.content {
        Content::Text { text, preview } => {
            dto.kind = "text".into();
            dto.text = text.clone();
            dto.link_preview = preview.as_ref().map(|link| LinkPreviewDto {
                url: link.url.clone(),
                title: link.title.clone(),
                description: link.description.clone(),
                domain: domain_of(&link.url),
                thumbnail_path: None,
                thumbnail_base64: encode_thumbnail(message.thumbnail.as_ref()),
            });
        }
        Content::Interactive { text, card } => {
            dto.kind = "interactive".into();
            if let Some(card) = card {
                dto.text = if !card.body.is_empty() {
                    card.body.clone()
                } else {
                    text.clone()
                };
                dto.interactive_buttons = Some(interactive_buttons(&card.buttons));
                if !card.carousel.is_empty() {
                    dto.interactive_cards = Some(
                        card.carousel
                            .iter()
                            .enumerate()
                            .map(|(index, item)| InteractiveCardDto {
                                card_index: Some(index as i32),
                                header: None,
                                body: item.body.clone(),
                                footer: None,
                                image_path: item
                                    .image
                                    .as_ref()
                                    .and_then(|media| media.path.as_ref().map(|p| path_string(p))),
                                thumbnail_base64: encode_thumbnail(item.thumbnail.as_ref()),
                                has_image: item.image.is_some(),
                                buttons: interactive_buttons(&item.buttons),
                            })
                            .collect(),
                    );
                } else if card.image.is_some() {
                    dto.interactive_cards = Some(vec![InteractiveCardDto {
                        card_index: None,
                        header: None,
                        body: String::new(),
                        footer: None,
                        image_path: card
                            .image
                            .as_ref()
                            .and_then(|media| media.path.as_ref().map(|p| path_string(p))),
                        thumbnail_base64: encode_thumbnail(
                            card.thumbnail.as_ref().or(message.thumbnail.as_ref()),
                        ),
                        has_image: true,
                        buttons: Vec::new(),
                    }]);
                }
            } else {
                dto.text = text.clone();
                dto.interactive_buttons = Some(Vec::new());
            }
        }
        Content::Image {
            caption,
            media,
            motion,
        } => {
            dto.kind = "image".into();
            dto.caption = caption.clone();
            dto.text = caption.clone().unwrap_or_default();
            dto.has_motion_clip = motion.is_some();
            dto.motion_path = motion
                .as_ref()
                .and_then(|m| m.path.as_ref().map(|path| path_string(path)));
            media_fields(&mut dto, media);
        }
        Content::Video {
            caption,
            media,
            seconds,
            note,
            ..
        } => {
            dto.kind = if *note { "video_note" } else { "video" }.into();
            dto.caption = caption.clone();
            dto.text = caption.clone().unwrap_or_default();
            dto.duration_secs = *seconds;
            media_fields(&mut dto, media);
        }
        Content::Audio {
            media,
            seconds,
            voice_note,
            waveform,
        } => {
            dto.kind = if *voice_note { "voice" } else { "audio" }.into();
            dto.duration_secs = *seconds;
            dto.waveform = Some(waveform.iter().map(|v| *v as f32 / 255.0).collect());
            media_fields(&mut dto, media);
        }
        Content::Document {
            media,
            file_name,
            caption,
            ..
        } => {
            dto.kind = "document".into();
            dto.file_name = Some(file_name.clone());
            dto.caption = caption.clone();
            dto.text = caption.clone().unwrap_or_else(|| file_name.clone());
            media_fields(&mut dto, media);
        }
        Content::Sticker { media, .. } => {
            dto.kind = "sticker".into();
            media_fields(&mut dto, media);
        }
        Content::StickerPack {
            name,
            publisher,
            count,
            caption,
        } => {
            dto.kind = "sticker_pack".into();
            dto.text = format!("{name} by {publisher} ({count} stickers)");
            dto.caption = caption.clone();
        }
        Content::Location {
            latitude,
            longitude,
            name,
            address,
        } => {
            dto.kind = "location".into();
            dto.latitude = Some(*latitude);
            dto.longitude = Some(*longitude);
            dto.location_name = name.clone();
            dto.location_address = address.clone();
        }
        Content::LiveLocation {
            latitude,
            longitude,
            ..
        } => {
            dto.kind = "location".into();
            dto.latitude = Some(*latitude);
            dto.longitude = Some(*longitude);
        }
        Content::Contact {
            display_name,
            vcard,
        } => {
            dto.kind = "contact".into();
            dto.contact_name = Some(display_name.clone());
            dto.contact_phone = vcard
                .lines()
                .find_map(|line| {
                    line.strip_prefix("TEL:")
                        .or_else(|| line.strip_prefix("TEL;TYPE=CELL:"))
                })
                .map(str::to_owned);
        }
        Content::Poll {
            question, options, ..
        } => {
            dto.kind = "poll".into();
            dto.poll_question = Some(question.clone());
            dto.poll_max_choices = Some(1);
            dto.poll_options = Some(
                options
                    .iter()
                    .enumerate()
                    .map(|(i, label)| PollOptionDto {
                        index: i as i32,
                        label: label.clone(),
                        votes: 0,
                        voted_by_me: false,
                        voters: Vec::new(),
                    })
                    .collect(),
            );
            dto.text = format!("Poll: {question}");
        }
        Content::Revoked => {
            dto.kind = "revoked".into();
            dto.text = "This message was deleted".into();
        }
        Content::DisappearingTimer { seconds } => {
            dto.kind = "system".into();
            dto.text = format!("Disappearing messages timer: {seconds} seconds");
        }
        Content::Unsupported { what } => {
            dto.kind = "unsupported".into();
            dto.text = what.clone();
        }
        Content::PhoneOnly { view_once, .. } => {
            dto.kind = "phone_only".into();
            dto.view_once = *view_once;
            dto.text = if *view_once {
                "View once message"
            } else {
                "Open on your phone"
            }
            .into();
        }
        Content::Call {
            video,
            status,
            duration,
            group,
            ..
        } => {
            dto.kind = "call".into();
            dto.call_video = *video;
            dto.call_group = *group;
            dto.duration_secs = Some(*duration as u32);
            dto.call_status = Some(format!("{status:?}").to_lowercase());
            dto.text = format!("{} call", if *video { "Video" } else { "Voice" });
        }
    }
    if let Some(thumbnail) = &message.thumbnail {
        dto.thumbnail_base64 = Some(base64::engine::general_purpose::STANDARD.encode(thumbnail));
    }
    dto
}
impl Runtime {
    fn backend_for(&mut self, account: Option<&str>) -> Option<(&str, &crate::backend::Backend)> {
        let id = account.unwrap_or(&self.roster.active).to_owned();
        self.backends
            .get_key_value(&id)
            .map(|(id, backend)| (id.as_str(), backend))
    }

    fn add_account(&mut self) -> serde_json::Value {
        let previous = self.roster.clone();
        let id = self.roster.allocate().to_string();
        if let Err(error) = self.spawn_account(&id) {
            self.roster = previous;
            return serde_json::json!({"ok":false,"error":format!("could not add account: {error}")});
        }
        if let Err(error) = self.save_roster() {
            if let Some(mut backend) = self.backends.remove(&id) {
                backend.shutdown();
            }
            self.summaries.remove(&id);
            self.roster = previous;
            return serde_json::json!({"ok":false,"error":format!("could not save the account roster: {error}")});
        }
        self.emit_accounts_updated();
        serde_json::json!({"ok":true,"account_id":id})
    }

    fn switch_account(&mut self, id: &str) -> serde_json::Value {
        if !self
            .roster
            .order
            .iter()
            .any(|existing| existing.as_str() == id)
        {
            return serde_json::json!({"ok":false,"error":"account not found"});
        }
        if self.roster.active == id {
            self.emit_cached_account_state(id);
            return serde_json::json!({"ok":true});
        }
        let previous = self.roster.active.clone();
        self.roster.active = id.to_owned();
        if let Err(error) = self.save_roster() {
            self.roster.active = previous;
            self.emit_accounts_updated();
            return serde_json::json!({"ok":false,"error":format!("could not save the account roster: {error}")});
        }
        self.emit_accounts_updated();
        self.emit_cached_account_state(id);
        serde_json::json!({"ok":true})
    }

    fn remove_account(&mut self, id: &str) -> serde_json::Value {
        if crate::model::AccountId::parse(id).is_none()
            || !self
                .roster
                .order
                .iter()
                .any(|existing| existing.as_str() == id)
        {
            return serde_json::json!({"ok":false,"error":"account not found"});
        }
        if self.roster.order.len() <= 1 {
            if let Some((_, backend)) = self.backend_for(Some(id)) {
                backend.send(crate::backend::Command::Unlink);
            }
            return serde_json::json!({"ok":true,"unlinked_only":true});
        }
        if let Some((_, backend)) = self.backend_for(Some(id)) {
            backend.send(crate::backend::Command::RemoveAccount);
        } else {
            // A backend that never started cannot still have the files open.
            self.finish_removed_account(id);
        }
        serde_json::json!({"ok":true})
    }

    /// Deletes exactly the removed account's folders, and only after its
    /// backend thread has stopped. The archive keyring entry is forgotten
    /// once the archive itself is gone, as in the desktop shell.
    fn finish_removed_account(&mut self, id: &str) {
        if self.roster.order.len() <= 1 {
            return;
        }
        let Some(account_id) = crate::model::AccountId::parse(id) else {
            return;
        };
        let Some(index) = self
            .roster
            .order
            .iter()
            .position(|existing| existing.as_str() == id)
        else {
            return;
        };
        if let Some(mut backend) = self.backends.remove(id) {
            backend.shutdown();
        }

        let dirs = self.dirs.account(&account_id);
        let key = crate::archive::archive_key_identity(&dirs.archive_db()).ok();
        let state_error = std::fs::remove_dir_all(&dirs.state)
            .err()
            .filter(|error| error.kind() != std::io::ErrorKind::NotFound);
        let cache_error = std::fs::remove_dir_all(&dirs.cache)
            .err()
            .filter(|error| error.kind() != std::io::ErrorKind::NotFound);
        if let Some(identity) = key
            && !dirs.archive_db().exists()
            && cfg!(not(test))
            && let Err(error) = crate::archive::forget_archive_key(&identity)
        {
            log::warn!("could not delete a removed account's archive key: {error:#}");
        }

        self.roster.order.remove(index);
        let active_changed = self.roster.active == id;
        if active_changed {
            let next = index.min(self.roster.order.len().saturating_sub(1));
            self.roster.active = self
                .roster
                .order
                .get(next)
                .cloned()
                .unwrap_or_else(|| "1".into());
        } else if !self
            .roster
            .order
            .iter()
            .any(|existing| existing == &self.roster.active)
        {
            self.roster.active = self
                .roster
                .order
                .first()
                .cloned()
                .unwrap_or_else(|| "1".into());
        }
        self.summaries.remove(id);
        self.chats.remove(id);
        self.contacts.remove(id);
        self.labels.remove(id);
        self.clear_avatar_state(id);
        if let Err(error) = self.save_roster() {
            log::warn!("could not save accounts.json: {error}");
        }
        self.emit_accounts_updated();
        if active_changed {
            let active = self.roster.active.clone();
            self.emit_cached_account_state(&active);
        }
        if let Some(error) = state_error.or(cache_error) {
            self.queued.push_back(FfiEventEnvelope::new(
                "toast",
                None,
                serde_json::json!({
                    "message": format!("Could not delete the removed account's files: {error}"),
                    "error": true,
                }),
            ));
            self.wake.wake();
        }
    }

    fn emit_update_status(&mut self) {
        let status = self.update_status.clone();
        self.queued.push_back(FfiEventEnvelope::new(
            "update_status",
            None,
            serde_json::json!(status),
        ));
    }

    /// Starts a release check on a worker thread. A check already running,
    /// or a download or install in progress, makes this a no-op: the update
    /// state machine runs one operation at a time.
    pub fn check_updates(&mut self) -> serde_json::Value {
        if self.update_events.is_some() {
            return serde_json::json!({"ok": true});
        }
        self.update_release = None;
        self.update_status = UpdateStatusDto {
            state: "checking".into(),
            ..UpdateStatusDto::default()
        };
        self.emit_update_status();
        let (tx, rx) = std::sync::mpsc::channel();
        self.update_events = Some(rx);
        let wake = self.wake.clone();
        std::thread::spawn(move || {
            let outcome = (|| -> anyhow::Result<CheckOutcome> {
                let updater = crate::updates::updater()?;
                let Some(release) = updater.check()? else {
                    return Ok(CheckOutcome::UpToDate);
                };
                // Announce only a release whose signed checksums verify and
                // name this system's download; whether this copy may install
                // it decides which button the interface shows, not whether
                // it hears about the release.
                let verified = updater.verify(&release)?;
                let unsupported = updater
                    .installable(&verified)
                    .err()
                    .map(|reason| reason.to_string());
                Ok(CheckOutcome::Available {
                    release,
                    unsupported,
                })
            })();
            let _ = tx.send(UpdateWorkerEvent::Checked(
                outcome.map_err(|error| format!("{error:#}")),
            ));
            wake.wake();
        });
        serde_json::json!({"ok": true})
    }

    /// Downloads the release the last check found, on a worker thread.
    /// Refused for a copy that cannot install it: the interface offers the
    /// release page instead.
    pub fn download_update(&mut self) -> serde_json::Value {
        if self.update_events.is_some() {
            return serde_json::json!({"ok": false, "error": "an update operation is already running"});
        }
        let Some(release) = self.update_release.clone() else {
            return serde_json::json!({"ok": false, "error": "no update has been found yet"});
        };
        if self.update_status.unsupported.is_some() {
            return serde_json::json!({"ok": false, "error": "this installation cannot update itself"});
        }
        self.update_status.state = "downloading".into();
        self.update_status.download_percent = Some(0);
        self.emit_update_status();
        let (tx, rx) = std::sync::mpsc::channel();
        self.update_events = Some(rx);
        let wake = self.wake.clone();
        std::thread::spawn(move || {
            let progress = tx.clone();
            let wake_progress = wake.clone();
            let before = crate::updates::staging_folders();
            let result = crate::updates::updater().and_then(|updater| {
                updater.download(&release, move |received, total| {
                    let _ = progress.send(UpdateWorkerEvent::Progress { received, total });
                    wake_progress.wake();
                })
            });
            if result.is_ok() {
                // The helper the handoff copies into the staging folder is
                // this same .NET apphost; it cannot start without the runtime
                // configuration, which is not a .dll and so never comes along.
                crate::updates::supplement_staging(&before);
            }
            let _ = tx.send(UpdateWorkerEvent::Downloaded(
                result.map(Box::new).map_err(|error| format!("{error:#}")),
            ));
            wake.wake();
        });
        serde_json::json!({"ok": true})
    }

    /// Hands the downloaded update to the helper and reports `installing`.
    /// The interface must quit the process right after: the helper waits
    /// one minute for it to exit, then installs and relaunches the app.
    pub fn install_update(&mut self) -> serde_json::Value {
        if self.update_events.is_some() {
            return serde_json::json!({"ok": false, "error": "an update operation is already running"});
        }
        let Some(prepared) = self.update_prepared.take() else {
            return serde_json::json!({"ok": false, "error": "no update has been downloaded yet"});
        };
        let (tx, rx) = std::sync::mpsc::channel();
        self.update_events = Some(rx);
        let wake = self.wake.clone();
        let verbose = self.verbose;
        std::thread::spawn(move || {
            let mut arguments = Vec::new();
            if verbose {
                arguments.push("--verbose".to_owned());
            }
            let result =
                crate::updates::updater().and_then(|updater| updater.handoff(*prepared, arguments));
            let _ = tx.send(UpdateWorkerEvent::Installed(
                result.map_err(|error| format!("{error:#}")),
            ));
            wake.wake();
        });
        serde_json::json!({"ok": true})
    }

    /// Applies what update workers reported since the last poll. Terminal
    /// answers close the operation; progress only moves the percent.
    fn drain_update_events(&mut self) {
        let mut events = Vec::new();
        if let Some(rx) = &self.update_events {
            while let Ok(event) = rx.try_recv() {
                events.push(event);
            }
        }
        for event in events {
            match event {
                UpdateWorkerEvent::Checked(Ok(CheckOutcome::UpToDate)) => {
                    self.update_events = None;
                    self.update_release = None;
                    self.update_status = UpdateStatusDto {
                        state: "up_to_date".into(),
                        ..UpdateStatusDto::default()
                    };
                    self.emit_update_status();
                }
                UpdateWorkerEvent::Checked(Ok(CheckOutcome::Available {
                    release,
                    unsupported,
                })) => {
                    self.update_events = None;
                    self.update_status = UpdateStatusDto {
                        state: "available".into(),
                        latest_version: Some(release.version.clone()),
                        url: Some(release.url.clone()),
                        unsupported,
                        ..UpdateStatusDto::default()
                    };
                    self.update_release = Some(release);
                    self.emit_update_status();
                    // The restart stays explicit either way; only the
                    // download may happen in the background.
                    if self.settings.download_updates_automatically
                        && self.update_status.unsupported.is_none()
                    {
                        self.download_update();
                    }
                }
                UpdateWorkerEvent::Checked(Err(error)) => {
                    self.update_events = None;
                    self.update_status.state = "error".into();
                    self.update_status.error = Some(error);
                    self.emit_update_status();
                }
                UpdateWorkerEvent::Progress { received, total } => {
                    if let Some(percent) = received
                        .saturating_mul(100)
                        .checked_div(total)
                        .map(|ratio| ratio.min(100) as u8)
                        && self.update_status.download_percent != Some(percent)
                    {
                        self.update_status.download_percent = Some(percent);
                        self.emit_update_status();
                    }
                }
                UpdateWorkerEvent::Downloaded(Ok(prepared)) => {
                    self.update_events = None;
                    self.update_status.state = "ready".into();
                    self.update_status.download_percent = None;
                    self.update_prepared = Some(prepared);
                    self.emit_update_status();
                }
                UpdateWorkerEvent::Downloaded(Err(error)) => {
                    self.update_events = None;
                    self.update_status.state = "error".into();
                    self.update_status.download_percent = None;
                    self.update_status.error = Some(error);
                    self.emit_update_status();
                }
                UpdateWorkerEvent::Installed(Ok(())) => {
                    self.update_events = None;
                    self.update_status.state = "installing".into();
                    self.emit_update_status();
                }
                UpdateWorkerEvent::Installed(Err(error)) => {
                    self.update_events = None;
                    self.update_status.state = "error".into();
                    self.update_status.error = Some(error);
                    self.emit_update_status();
                }
            }
        }
    }

    /// The once-a-day automatic check the settings ask for, driven by the
    /// host's polling so it never blocks startup or the FFI thread: the
    /// check itself runs on its own worker thread either way.
    fn pump_update_schedule(&mut self) {
        let Some(due) = self.next_update_check else {
            return;
        };
        if SystemTime::now() < due {
            return;
        }
        self.next_update_check = Some(SystemTime::now() + crate::updates::CHECK_INTERVAL);
        if self.settings.check_for_updates
            && self.update_events.is_none()
            && self.update_prepared.is_none()
        {
            self.check_updates();
        }
    }

    fn phone_history_cooldown(misses: u32) -> std::time::Duration {
        let factor = 1u32.checked_shl(misses.min(7)).unwrap_or(128);
        PHONE_HISTORY_COOLDOWN
            .saturating_mul(factor)
            .min(PHONE_HISTORY_MAX_COOLDOWN)
    }

    fn emit_older_fetched(
        &mut self,
        account_id: &str,
        chat: &str,
        has_more: bool,
        silent: bool,
        cooldown_ms: u64,
    ) {
        self.queued.push_back(FfiEventEnvelope::new(
            "older_fetched",
            Some(account_id),
            serde_json::json!({
                "chat_id": chat,
                "has_more": has_more,
                "silent": silent,
                "cooldown_ms": cooldown_ms,
            }),
        ));
    }

    /// Requests older messages from the phone when the local archive has no
    /// earlier rows. Returns whether a request is now in flight.
    fn request_phone_older(&mut self, account_id: &str, chat: &str, explicit: bool) -> bool {
        let connected = self
            .summaries
            .get(account_id)
            .is_some_and(|summary| summary.link_status == "connected");
        let state = self
            .chat_history
            .entry(account_id.to_owned())
            .or_default()
            .entry(chat.to_owned())
            .or_default();
        if state.phone_exhausted {
            self.emit_older_fetched(account_id, chat, false, false, 0);
            return false;
        }
        if state.fetching_phone {
            if explicit && !state.phone_explicit {
                state.phone_explicit = true;
                if let Some(backend) = self.backends.get(account_id) {
                    backend.send(crate::backend::Command::FetchOlder {
                        chat: chat.to_owned(),
                        explicit: true,
                    });
                }
            }
            return true;
        }
        if !connected {
            self.emit_older_fetched(account_id, chat, true, false, 0);
            return false;
        }
        let cooldown = Self::phone_history_cooldown(state.phone_misses);
        if let Some(answered) = state.phone_answered {
            let elapsed = answered.elapsed();
            if elapsed < cooldown {
                let remaining_ms = (cooldown - elapsed).as_millis() as u64;
                self.emit_older_fetched(account_id, chat, true, false, remaining_ms);
                return false;
            }
        }
        state.fetching_phone = true;
        state.phone_explicit = explicit;
        state.phone_delivered = false;
        if let Some(backend) = self.backends.get(account_id) {
            backend.send(crate::backend::Command::FetchOlder {
                chat: chat.to_owned(),
                explicit,
            });
            true
        } else {
            state.fetching_phone = false;
            self.emit_older_fetched(account_id, chat, false, false, 0);
            false
        }
    }

    pub fn dispatch(
        &mut self,
        kind: &str,
        account: Option<&str>,
        payload: &serde_json::Value,
    ) -> serde_json::Value {
        use crate::backend::Command;
        let strv = |key: &str| {
            payload
                .get(key)
                .and_then(serde_json::Value::as_str)
                .unwrap_or_default()
                .to_owned()
        };
        let boolv = |key: &str| {
            payload
                .get(key)
                .and_then(serde_json::Value::as_bool)
                .unwrap_or(false)
        };
        let chat = strv("chat_id");
        let message = strv("message_id");
        if kind == "unlock_app" {
            self.app_locked = false;
            self.queued.push_back(FfiEventEnvelope::new(
                "app_lock",
                None,
                serde_json::json!({"locked":false,"configured":self.app_lock_configured}),
            ));
            return serde_json::json!({"ok":true});
        }
        if kind == "lock_app" {
            if self.app_lock_configured {
                self.app_locked = true;
            }
            self.queued.push_back(FfiEventEnvelope::new(
                "app_lock",
                None,
                serde_json::json!({"locked":self.app_locked,"configured":self.app_lock_configured}),
            ));
            return serde_json::json!({"ok":true});
        }
        if kind == "check_updates" {
            return self.check_updates();
        }
        if kind == "download_update" {
            return self.download_update();
        }
        if kind == "install_update" {
            return self.install_update();
        }
        // Account lifecycle commands are process-level and must be handled
        // before resolving a backend. In particular, there is no backend for
        // the account being added and the active account may not be the one
        // being removed.
        if kind == "add_account" {
            return self.add_account();
        }
        if kind == "switch_account" {
            let id = payload
                .get("account_id")
                .and_then(serde_json::Value::as_str)
                .or(account)
                .unwrap_or_default();
            if id.is_empty() {
                return serde_json::json!({"ok":false,"error":"account id required"});
            }
            return self.switch_account(id);
        }
        if kind == "remove_account" {
            let id = payload
                .get("account_id")
                .and_then(serde_json::Value::as_str)
                .or(account)
                .unwrap_or_default();
            if id.is_empty() {
                return serde_json::json!({"ok":false,"error":"account id required"});
            }
            return self.remove_account(id);
        }
        if kind == "open_chat" {
            let account_id = account.unwrap_or(&self.roster.active).to_owned();
            if !self.backends.contains_key(&account_id) {
                return serde_json::json!({"ok":false,"error":"account not found"});
            }
            self.chat_history
                .entry(account_id.clone())
                .or_default()
                .entry(chat.clone())
                .or_default()
                .archive_complete = false;
            if let Some(backend) = self.backends.get(&account_id) {
                backend.send(Command::LoadChat {
                    chat: chat.clone(),
                    before: None,
                });
                backend.send(Command::LoadPins(chat));
            }
            return serde_json::json!({"ok":true});
        }
        if kind == "load_older" {
            let account_id = account.unwrap_or(&self.roster.active).to_owned();
            if !self.backends.contains_key(&account_id) {
                return serde_json::json!({"ok":false,"error":"account not found"});
            }
            let before = match (
                payload
                    .get("before_timestamp")
                    .and_then(serde_json::Value::as_i64),
                payload
                    .get("before_id")
                    .and_then(serde_json::Value::as_str)
                    .filter(|id| !id.is_empty()),
            ) {
                (Some(timestamp), Some(id)) => Some((timestamp, id.to_owned())),
                _ => None,
            };
            let explicit = payload
                .get("explicit")
                .and_then(serde_json::Value::as_bool)
                .unwrap_or(true);
            let archive_complete = self
                .chat_history
                .get(&account_id)
                .and_then(|chats| chats.get(&chat))
                .is_some_and(|state| state.archive_complete);
            if !archive_complete && let Some(before) = before {
                if let Some(backend) = self.backends.get(&account_id) {
                    backend.send(Command::LoadChat {
                        chat,
                        before: Some(before),
                    });
                }
            } else {
                self.request_phone_older(&account_id, &chat, explicit);
            }
            return serde_json::json!({"ok":true});
        }
        let Some((_, backend)) = self.backend_for(account) else {
            return serde_json::json!({"ok":false,"error":"account not found"});
        };
        match kind {
            "load_initial" => {
                backend.send(Command::FetchBlocklist);
                backend.send(Command::RecentStickers);
                backend.send(Command::LoadCallLog);
                return serde_json::json!({"ok":true});
            }
            "send_text" => backend.send(Command::SendText {
                chat,
                text: strv("text"),
                quoting: None,
                mentions: Vec::new(),
                preview: None,
            }),
            "edit_message" => backend.send(Command::EditText {
                chat,
                id: message,
                text: strv("text"),
                mentions: Vec::new(),
            }),
            "react" => backend.send(Command::React {
                chat,
                message,
                emoji: strv("emoji"),
            }),
            "delete_for_me" => backend.send(Command::DeleteLocal { chat, id: message }),
            "delete_for_everyone" => backend.send(Command::Revoke { chat, id: message }),
            "star_message" => backend.send(Command::SetStar {
                chat,
                message,
                starred: boolv("starred"),
            }),
            "pin_message" => backend.send(Command::SetMessagePinned {
                chat,
                message,
                pinned: boolv("pinned"),
            }),
            "download_media" => backend.send(Command::Download {
                manual: payload
                    .get("manual")
                    .and_then(serde_json::Value::as_bool)
                    .unwrap_or(true),
                card: payload
                    .get("card_index")
                    .and_then(serde_json::Value::as_u64)
                    .map(|v| v as usize),
                chat,
                message,
            }),
            "download_motion" => backend.send(Command::DownloadMotion { chat, message }),
            "create_poll" => backend.send(Command::CreatePoll {
                chat,
                draft: crate::model::PollDraft {
                    question: strv("question"),
                    options: payload
                        .get("options")
                        .and_then(serde_json::Value::as_array)
                        .map(|options| {
                            options
                                .iter()
                                .filter_map(serde_json::Value::as_str)
                                .map(str::to_owned)
                                .collect()
                        })
                        .unwrap_or_default(),
                    multiple: boolv("allow_multiple"),
                },
            }),
            "vote_poll" => backend.send(Command::VotePoll {
                chat,
                message,
                choices: payload
                    .get("choices")
                    .and_then(serde_json::Value::as_array)
                    .map(|a| {
                        a.iter()
                            .filter_map(serde_json::Value::as_u64)
                            .map(|v| v as usize)
                            .collect()
                    })
                    .unwrap_or_default(),
            }),
            "reply_interactive" => backend.send(Command::ReplyInteractive {
                chat,
                message,
                button: payload
                    .get("button")
                    .and_then(serde_json::Value::as_u64)
                    .unwrap_or(0) as usize,
                choice: payload
                    .get("choice")
                    .and_then(serde_json::Value::as_u64)
                    .map(|v| v as usize),
            }),
            "send_location" => backend.send(Command::SendLocation {
                chat,
                latitude: payload
                    .get("latitude")
                    .and_then(serde_json::Value::as_f64)
                    .unwrap_or(0.0),
                longitude: payload
                    .get("longitude")
                    .and_then(serde_json::Value::as_f64)
                    .unwrap_or(0.0),
                quoting: None,
            }),
            "save_draft" => backend.send(Command::SaveDraft {
                chat,
                text: strv("text"),
            }),
            "composing" => backend.send(Command::Composing {
                chat,
                composing: boolv("composing"),
            }),
            "pin_chat" => backend.send(Command::SetPinned(chat, boolv("pinned"))),
            "archive_chat" => backend.send(Command::SetArchived(chat, boolv("archived"))),
            "favorite_chat" => backend.send(Command::SetFavorite(chat, boolv("favorite"))),
            "lock_chat" => backend.send(Command::SetLocked(chat, boolv("locked"))),
            "mute_chat" => backend.send(Command::SetMuted(
                chat,
                payload.get("until").and_then(serde_json::Value::as_i64),
            )),
            "mark_read" => {
                if payload
                    .get("read")
                    .and_then(serde_json::Value::as_bool)
                    .unwrap_or(true)
                {
                    backend.send(Command::MarkRead {
                        chat,
                        receipts: true,
                    })
                } else {
                    backend.send(Command::MarkUnread(chat))
                }
            }
            "clear_chat" => backend.send(Command::ClearChat(chat)),
            "delete_chat" => backend.send(Command::DeleteChat(chat)),
            "leave_group" => backend.send(Command::LeaveGroup {
                chat,
                archive: true,
            }),
            "set_blocked" => backend.send(Command::SetBlocked {
                chat,
                blocked: boolv("blocked"),
            }),
            "set_disappearing" => backend.send(Command::SetDisappearingTimer {
                chat,
                seconds: payload
                    .get("seconds")
                    .and_then(serde_json::Value::as_u64)
                    .unwrap_or(0) as u32,
            }),
            "search_messages" => backend.send(Command::SearchMessages {
                query: strv("query"),
            }),
            "search_in_chat" => backend.send(Command::SearchChatMessages {
                chat,
                query: strv("query"),
                from: payload.get("from").and_then(serde_json::Value::as_i64),
                until: payload.get("until").and_then(serde_json::Value::as_i64),
            }),
            "load_starred" => backend.send(Command::LoadStarred),
            "load_stickers" => backend.send(Command::RecentStickers),
            "load_call_log" => backend.send(Command::LoadCallLog),
            "refresh_call_devices" => backend.send(Command::RefreshCallDevices),
            "answer_call" => backend.send(Command::AnswerCall),
            "decline_call" => backend.send(Command::DeclineCall),
            "hangup_call" => backend.send(Command::HangupCall),
            "toggle_call_mute" => backend.send(Command::SetCallMuted(boolv("muted"))),
            "toggle_call_video" => backend.send(Command::SetCallCamera(boolv("video"))),
            "select_call_device" => match strv("kind").as_str() {
                "microphone" => backend.send(Command::SetCallMicrophone(Some(strv("id")))),
                "speaker" => backend.send(Command::SetCallSpeaker(Some(strv("id")))),
                "camera" => backend.send(Command::SetCallCameraDevice(Some(strv("id")))),
                _ => {}
            },
            "pair_phone" => backend.send(Command::PairWithPhone(strv("phone"))),
            "reconnect" => backend.send(Command::Reconnect),
            "unlink" => backend.send(Command::Unlink),
            "fetch_blocklist" => backend.send(Command::FetchBlocklist),
            _ => {
                return serde_json::json!({"ok":false,"error":format!("unsupported live command: {kind}")});
            }
        }
        serde_json::json!({"ok":true})
    }

    pub fn drain_backend_events(&mut self) {
        let drained: Vec<(String, Vec<crate::backend::Event>)> = self
            .backends
            .iter()
            .map(|(id, backend)| (id.clone(), backend.drain_events()))
            .collect();
        let mut removed = Vec::new();
        for (account_id, events) in drained {
            for event in events {
                if matches!(event, crate::backend::Event::AccountRemoved) {
                    if !removed.contains(&account_id) {
                        removed.push(account_id.clone());
                    }
                } else {
                    self.translate_backend_event(&account_id, event);
                }
            }
        }
        for account_id in removed {
            self.finish_removed_account(&account_id);
        }
        self.pump_queued_avatars();
    }

    fn translate_backend_event(&mut self, account_id: &str, event: crate::backend::Event) {
        use crate::backend::Event;
        let emit = |this: &mut Self, kind: &str, payload: serde_json::Value| {
            this.queued
                .push_back(FfiEventEnvelope::new(kind, Some(account_id), payload));
        };
        match event {
            Event::Link(status) => {
                if matches!(&status, crate::backend::LinkStatus::LoggedOut) {
                    // Unlinking removes the account's avatar cache. A later
                    // link may be a different WhatsApp account, so its picture
                    // requests and canonical identity start over.
                    self.clear_avatar_state(account_id);
                    self.chat_history.remove(account_id);
                    if let Some(summary) = self.summaries.get_mut(account_id) {
                        summary.avatar_path = None;
                    }
                }
                let summary =
                    self.summaries
                        .entry(account_id.into())
                        .or_insert_with(|| AccountSummaryDto {
                            id: account_id.into(),
                            ..AccountSummaryDto::default()
                        });
                match status {
                    crate::backend::LinkStatus::Starting => {
                        summary.link_status = "starting".into();
                    }
                    crate::backend::LinkStatus::Unlinked {
                        qr,
                        pair_code,
                        pairing_phone,
                    } => {
                        summary.link_status = "unlinked".into();
                        summary.qr_payload = qr;
                        summary.pair_code = pair_code;
                        summary.pairing_phone = pairing_phone;
                        summary.status_detail = None;
                    }
                    crate::backend::LinkStatus::Connecting => {
                        summary.link_status = "connecting".into();
                        summary.qr_payload = None;
                        summary.pair_code = None;
                    }
                    crate::backend::LinkStatus::Connected => {
                        summary.link_status = "connected".into();
                        summary.qr_payload = None;
                        summary.pair_code = None;
                        summary.status_detail = None;
                    }
                    crate::backend::LinkStatus::Disconnected { reason } => {
                        summary.link_status = "disconnected".into();
                        summary.status_detail = Some(reason);
                    }
                    crate::backend::LinkStatus::LoggedOut => {
                        summary.link_status = "logged_out".into();
                        summary.qr_payload = None;
                        summary.pair_code = None;
                        summary.pairing_phone = None;
                        summary.status_detail = None;
                    }
                    crate::backend::LinkStatus::Failed(error) => {
                        summary.link_status = "failed".into();
                        summary.status_detail = Some(error);
                    }
                }
                let summary = summary.clone();
                emit(self, "account_status", serde_json::json!(summary));
                self.emit_accounts_updated();
            }
            Event::Me {
                id, name, about, ..
            } => {
                self.self_ids.insert(account_id.into(), id.clone());
                self.request_avatar(account_id, &id, true);
                let avatar_path = self.cached_avatar_path(account_id, &id);
                let summary = {
                    let summary = self.summaries.entry(account_id.into()).or_insert_with(|| {
                        AccountSummaryDto {
                            id: account_id.into(),
                            ..AccountSummaryDto::default()
                        }
                    });
                    summary.phone = Some(id.split('@').next().unwrap_or(id.as_str()).to_owned());
                    summary.name = name;
                    summary.about = about;
                    summary.avatar_path = avatar_path;
                    summary.clone()
                };
                emit(self, "account_status", serde_json::json!(summary));
                self.emit_accounts_updated();
            }
            Event::Syncing(syncing) => {
                let summary = {
                    let summary = self.summaries.entry(account_id.into()).or_insert_with(|| {
                        AccountSummaryDto {
                            id: account_id.into(),
                            ..AccountSummaryDto::default()
                        }
                    });
                    summary.syncing = syncing;
                    if !syncing {
                        summary.sync_percent = None;
                    }
                    summary.clone()
                };
                emit(self, "account_status", serde_json::json!(summary));
            }
            Event::SyncProgress(percent) => {
                let summary = {
                    let summary = self.summaries.entry(account_id.into()).or_insert_with(|| {
                        AccountSummaryDto {
                            id: account_id.into(),
                            ..AccountSummaryDto::default()
                        }
                    });
                    summary.sync_percent = Some(percent);
                    summary.clone()
                };
                emit(self, "account_status", serde_json::json!(summary));
            }
            Event::Chats(chats) => {
                let mut dtos = Vec::with_capacity(chats.len());
                for chat in &chats {
                    dtos.push(self.chat_dto_for(account_id, chat));
                }
                for chat in &chats {
                    self.request_avatar(account_id, &chat.id, true);
                }
                self.chats.insert(account_id.into(), dtos.clone());
                emit(self, "chats", serde_json::json!(dtos));
            }
            Event::ChatUpdated(chat) => {
                let dto = self.chat_dto_for(account_id, &chat);
                self.request_avatar(account_id, &chat.id, true);
                let payload = {
                    let list = self.chats.entry(account_id.into()).or_default();
                    if let Some(old) = list.iter_mut().find(|c| c.id == dto.id) {
                        *old = dto.clone()
                    } else {
                        list.push(dto.clone())
                    };
                    list.clone()
                };
                emit(self, "chats", serde_json::json!(payload));
            }
            Event::Labels(labels) => {
                let dtos: Vec<_> = labels.iter().map(label_dto).collect();
                self.labels.insert(account_id.into(), dtos.clone());
                emit(self, "labels", serde_json::json!(dtos));
            }
            Event::Contacts(contacts) => {
                let mut dtos = Vec::with_capacity(contacts.len());
                for contact in &contacts {
                    dtos.push(self.contact_dto_for(account_id, contact));
                }
                for contact in &contacts {
                    self.request_avatar(account_id, &contact.id, false);
                }
                // Startup carries the whole contacts map, but later syncs carry
                // only the contacts that changed. Merge those instead of
                // treating every one-contact update as a complete list.
                let payload = {
                    let list = self.contacts.entry(account_id.into()).or_default();
                    if contacts.is_empty() {
                        list.clear();
                    } else {
                        for dto in dtos {
                            if let Some(old) = list.iter_mut().find(|contact| contact.id == dto.id)
                            {
                                *old = dto
                            } else {
                                list.push(dto)
                            }
                        }
                    }
                    list.clone()
                };
                emit(self, "contacts", serde_json::json!(payload));
            }
            // `Worker::archive_message` reports one live row through
            // `Event::Messages`; it is not a transcript page. A real newest page
            // cannot hold exactly one row while being incomplete: the archive
            // query asks for one row beyond the page, so such a page is complete.
            // Forwarding the live row as a page made the interface replace its
            // whole transcript with only that row whenever a message was sent.
            Event::Messages {
                chat: _,
                messages,
                older: false,
                complete: false,
            } if messages.len() == 1 => {
                emit(
                    self,
                    "message_upsert",
                    serde_json::json!(message_dto(&messages[0])),
                );
            }
            Event::Messages {
                chat,
                messages,
                older,
                complete,
            } => {
                let messages_empty = messages.is_empty();
                let (has_more, chain_phone, bare_chat) = {
                    let state = self
                        .chat_history
                        .entry(account_id.to_owned())
                        .or_default()
                        .entry(chat.clone())
                        .or_default();
                    if older && !messages_empty {
                        state.phone_delivered = true;
                    }
                    state.archive_complete = complete || (older && messages_empty);
                    let chain_phone = older && complete && messages_empty && !state.fetching_phone;
                    let bare_chat = !older && complete && messages_empty;
                    (
                        !state.archive_complete || !state.phone_exhausted,
                        chain_phone,
                        bare_chat,
                    )
                };
                if chain_phone {
                    self.request_phone_older(account_id, &chat, true);
                } else {
                    let dtos: Vec<_> = messages.iter().map(message_dto).collect();
                    emit(
                        self,
                        "messages",
                        serde_json::json!({"chat_id":chat,"prepend":older,"has_more":has_more,"messages":dtos}),
                    );
                    if bare_chat {
                        self.request_phone_older(account_id, &chat, false);
                    }
                }
            }
            Event::OlderFetched { chat, more, silent } => {
                if silent {
                    self.chat_history
                        .entry(account_id.to_owned())
                        .or_default()
                        .entry(chat.clone())
                        .or_default()
                        .archive_complete = false;
                    self.emit_older_fetched(account_id, &chat, true, true, 0);
                } else {
                    let (has_more, cooldown_ms) = {
                        let state = self
                            .chat_history
                            .entry(account_id.to_owned())
                            .or_default()
                            .entry(chat.clone())
                            .or_default();
                        state.fetching_phone = false;
                        state.phone_explicit = false;
                        state.phone_exhausted = !more;
                        state.phone_answered = Some(std::time::Instant::now());
                        let delivered = state.phone_delivered;
                        state.phone_delivered = false;
                        if delivered {
                            state.phone_misses = 0;
                            state.archive_complete = false;
                        } else {
                            state.phone_misses = (state.phone_misses + 1).min(7);
                            if !more {
                                state.archive_complete = true;
                            }
                        }
                        let has_more = !state.archive_complete || !state.phone_exhausted;
                        let cooldown_ms = if delivered || !has_more {
                            0
                        } else {
                            Self::phone_history_cooldown(state.phone_misses).as_millis() as u64
                        };
                        (has_more, cooldown_ms)
                    };
                    self.emit_older_fetched(account_id, &chat, has_more, false, cooldown_ms);
                }
            }
            Event::HistoryUnavailable { chat, error } => {
                self.emit_older_fetched(account_id, &chat, false, false, 0);
                emit(
                    self,
                    "toast",
                    serde_json::json!({"message":error,"error":true}),
                );
            }
            Event::MessageUpdated(message) => emit(
                self,
                "message_upsert",
                serde_json::json!(message_dto(&message)),
            ),
            Event::Incoming { message, .. } => emit(
                self,
                "message_upsert",
                serde_json::json!(message_dto(&message)),
            ),
            Event::Avatar { id, full, path } => {
                // The interface has one avatar for each row: the preview size.
                // Full-size lookups are only for profile dialogs and do not
                // complete the preview requests queued here. The worker reports
                // the account's identity before a linked session can produce a
                // picture answer; requiring it here keeps a download that finishes
                // after logout from reseeding the next account's request state.
                if !full {
                    self.finish_avatar_request(account_id, &id);
                    if self.self_ids.contains_key(account_id) {
                        // Even a lookup the worker started itself, after a picture
                        // change on the phone, answers this id for the lifetime of
                        // the runtime. In particular, do not look again just because
                        // the answer was that the person has no picture.
                        self.avatar_requests
                            .entry(account_id.to_owned())
                            .or_default()
                            .insert(id.clone());
                        let avatar_path = path.as_ref().map(|path| path_string(path));
                        // A new picture reuses the same file name, so compare
                        // the file itself as well as the path string.
                        let avatar_version =
                            path.as_ref().and_then(|path| Self::avatar_version(path));
                        let avatar_changed = {
                            let versions = self
                                .avatar_versions
                                .entry(account_id.to_owned())
                                .or_default();
                            let previous: AvatarVersion =
                                versions.get(&id).cloned().unwrap_or(None);
                            let changed = previous != avatar_version;
                            versions.insert(id.clone(), avatar_version);
                            changed
                        };
                        let chats_payload = {
                            let mut changed = false;
                            let mut payload = None;
                            if let Some(list) = self.chats.get_mut(account_id) {
                                for row in
                                    list.iter_mut().filter(|row| row.id.as_str() == id.as_str())
                                {
                                    if row.avatar_path.as_deref() != avatar_path.as_deref()
                                        || avatar_changed
                                    {
                                        row.avatar_path = avatar_path.clone();
                                        changed = true;
                                    }
                                }
                                if changed {
                                    payload = Some(list.clone());
                                }
                            }
                            payload
                        };
                        let contacts_payload = {
                            let mut changed = false;
                            let mut payload = None;
                            if let Some(list) = self.contacts.get_mut(account_id) {
                                for row in
                                    list.iter_mut().filter(|row| row.id.as_str() == id.as_str())
                                {
                                    if row.avatar_path.as_deref() != avatar_path.as_deref()
                                        || avatar_changed
                                    {
                                        row.avatar_path = avatar_path.clone();
                                        changed = true;
                                    }
                                }
                                if changed {
                                    payload = Some(list.clone());
                                }
                            }
                            payload
                        };
                        let mut self_changed = false;
                        if self
                            .self_ids
                            .get(account_id)
                            .is_some_and(|me| me.as_str() == id.as_str())
                            && let Some(summary) = self.summaries.get_mut(account_id)
                            && (summary.avatar_path.as_deref() != avatar_path.as_deref()
                                || avatar_changed)
                        {
                            summary.avatar_path = avatar_path.clone();
                            self_changed = true;
                        }
                        if let Some(payload) = chats_payload {
                            emit(self, "chats", serde_json::json!(payload));
                        }
                        if let Some(payload) = contacts_payload {
                            emit(self, "contacts", serde_json::json!(payload));
                        }
                        if self_changed {
                            if let Some(summary) = self.summaries.get(account_id).cloned() {
                                emit(self, "account_status", serde_json::json!(summary));
                            }
                            self.emit_accounts_updated();
                        }
                    }
                }
            }
            Event::Media {
                card,
                chat,
                message,
                result,
            } => {
                let (path, error) = match result {
                    Ok(path) => (Some(path_string(&path)), None),
                    Err(error) => (None, Some(error)),
                };
                emit(
                    self,
                    "media",
                    serde_json::json!({"chat_id":chat,"message_id":message,"card_index":card,"path":path,"error":error}),
                );
            }
            Event::DownloadProgress {
                chat,
                message,
                percent,
            } => emit(
                self,
                "media_progress",
                serde_json::json!({"chat_id":chat,"message_id":message,"percent":percent}),
            ),
            Event::MessageDeleted { chat, id } => emit(
                self,
                "message_deleted",
                serde_json::json!({"chat_id":chat,"message_id":id}),
            ),
            Event::ChatRemoved { chat } => {
                if let Some(history) = self.chat_history.get_mut(account_id) {
                    history.remove(&chat);
                }
                let payload = {
                    if let Some(list) = self.chats.get_mut(account_id) {
                        list.retain(|c| c.id != chat);
                        Some(list.clone())
                    } else {
                        None
                    }
                };
                if let Some(payload) = payload {
                    emit(self, "chats", serde_json::json!(payload));
                }
            }
            Event::ChatCleared { chat, .. } => {
                if let Some(history) = self.chat_history.get_mut(account_id) {
                    history.remove(&chat);
                }
                emit(
                    self,
                    "messages",
                    serde_json::json!({"chat_id":chat,"prepend":false,"has_more":false,"messages":[]}),
                );
            }
            Event::Pins { chat, items } => {
                let pins: Vec<_> = items
                    .iter()
                    .map(|pin| PinnedMessageDto {
                        message_id: pin.id.clone(),
                        preview: pin.text.clone(),
                        sender_name: String::new(),
                        pinned_at: pin.pinned_at,
                    })
                    .collect();
                emit(
                    self,
                    "pinned_messages",
                    serde_json::json!({"chat_id":chat,"pins":pins}),
                );
            }
            Event::SearchHits { messages, .. } => emit(
                self,
                "search_hits",
                serde_json::json!(messages.iter().map(message_dto).collect::<Vec<_>>()),
            ),
            Event::ChatHits { messages, .. } => emit(
                self,
                "in_chat_search_hits",
                serde_json::json!(messages.iter().map(message_dto).collect::<Vec<_>>()),
            ),
            Event::StarredList(items) => {
                let starred: Vec<_> = items
                    .iter()
                    .map(|item| {
                        let message = message_dto(&item.message);
                        StarredMessageDto {
                            chat_id: message.chat.clone(),
                            chat_name: message.chat.clone(),
                            message,
                        }
                    })
                    .collect();
                emit(self, "starred", serde_json::json!(starred));
            }
            Event::StorageStats {
                stats: Some(stats), ..
            } => {
                emit(
                    self,
                    "storage_stats",
                    serde_json::json!(StorageStatsDto {
                        images: stats.image_bytes,
                        videos: stats.video_bytes,
                        audio: 0,
                        documents: stats.other_bytes,
                        stickers: stats.sticker_bytes,
                        avatars: 0
                    }),
                );
            }
            Event::LinkPreview { url, preview } => emit(
                self,
                "link_preview",
                serde_json::json!(preview.map(|p| {
                    LinkPreviewDto {
                        url: url.clone(),
                        title: p.preview.title,
                        description: p.preview.description,
                        domain: domain_of(&url),
                        thumbnail_path: None,
                        thumbnail_base64: p
                            .thumbnail
                            .filter(|data| !data.is_empty())
                            .map(|data| base64::engine::general_purpose::STANDARD.encode(data)),
                    }
                })),
            ),
            Event::Gifs { .. } => {}
            Event::Stickers { recent, .. } => emit(
                self,
                "stickers",
                serde_json::json!({"recent":recent,"packs":[]}),
            ),
            Event::PollCreated {
                error: Some(error), ..
            } => emit(
                self,
                "toast",
                serde_json::json!({"message":error,"error":true}),
            ),
            Event::Error(message) => emit(
                self,
                "toast",
                serde_json::json!({"message":message,"error":true}),
            ),
            Event::Info(message) => emit(
                self,
                "toast",
                serde_json::json!({"message":message,"error":false}),
            ),
            _ => {}
        }
    }

    pub fn poll_events(&mut self) -> Vec<FfiEventEnvelope> {
        self.drain_backend_events();
        self.drain_update_events();
        self.pump_update_schedule();
        self.queued.drain(..).collect()
    }
}

#[cfg(test)]
mod tests {
    use std::path::Path;

    use serde_json::json;

    use super::{FfiWake, Runtime};
    use crate::backend::{Backend, Command, Event};

    fn runtime_for_test(root: &Path) -> Runtime {
        Runtime {
            settings: crate::settings::Settings::default(),
            roster: crate::settings::AccountRoster::default(),
            roster_writable: true,
            dirs: crate::paths::AppDirs::under(root),
            backends: Default::default(),
            summaries: Default::default(),
            chats: Default::default(),
            contacts: Default::default(),
            labels: Default::default(),
            self_ids: Default::default(),
            avatar_requests: Default::default(),
            avatar_queue: Default::default(),
            avatar_contact_queue: Default::default(),
            avatar_in_flight: Default::default(),
            avatar_versions: Default::default(),
            chat_history: Default::default(),
            queued: Default::default(),
            wake: FfiWake::noop(),
            app_locked: false,
            app_lock_configured: false,
            local_frame: None,
            remote_frame: None,
            update_status: Default::default(),
            update_release: None,
            update_prepared: None,
            update_events: None,
            next_update_check: None,
            verbose: false,
        }
    }

    #[test]
    fn create_poll_reaches_the_backend_with_its_draft() {
        let directory = tempfile::tempdir().unwrap();
        let mut runtime = runtime_for_test(directory.path());
        let (backend, mut commands, _events) = Backend::capture_commands();
        runtime.backends.insert("1".into(), backend);

        let response = runtime.dispatch(
            "create_poll",
            Some("1"),
            &json!({
                "chat_id": "12345@s.whatsapp.net",
                "question": "Lunch?",
                "options": ["Yes", "No"],
                "allow_multiple": true
            }),
        );

        assert_eq!(response, json!({"ok": true}));
        let command = commands.try_recv().expect("create_poll command");
        let Command::CreatePoll { chat, draft } = command else {
            panic!("expected CreatePoll, got {command:?}");
        };
        assert_eq!(chat, "12345@s.whatsapp.net");
        assert_eq!(draft.question, "Lunch?");
        assert_eq!(draft.options, vec!["Yes".to_owned(), "No".to_owned()]);
        assert!(draft.multiple);
    }

    #[test]
    fn media_results_reach_the_interface() {
        let directory = tempfile::tempdir().unwrap();
        let mut runtime = runtime_for_test(directory.path());
        let (backend, _commands, events) = Backend::capture_commands();
        runtime.backends.insert("1".into(), backend);
        events
            .send(Event::Media {
                card: None,
                chat: "12345@s.whatsapp.net".into(),
                message: "image-1".into(),
                result: Ok(std::path::PathBuf::from("downloaded-image.jpg")),
            })
            .unwrap();
        events
            .send(Event::DownloadProgress {
                chat: "12345@s.whatsapp.net".into(),
                message: "image-2".into(),
                percent: 42,
            })
            .unwrap();

        let emitted = runtime.poll_events();

        assert!(emitted.iter().any(|event| {
            event.kind == "media"
                && event.account_id.as_deref() == Some("1")
                && event.payload
                    == json!({
                        "chat_id": "12345@s.whatsapp.net",
                        "message_id": "image-1",
                        "card_index": null,
                        "path": "downloaded-image.jpg",
                        "error": null
                    })
        }));
        assert!(emitted.iter().any(|event| {
            event.kind == "media_progress"
                && event.account_id.as_deref() == Some("1")
                && event.payload
                    == json!({
                        "chat_id": "12345@s.whatsapp.net",
                        "message_id": "image-2",
                        "percent": 42
                    })
        }));
    }

    #[test]
    fn thumbnails_reach_the_interface_as_base64() {
        let message = crate::model::Message {
            id: "image-1".into(),
            chat: "12345@s.whatsapp.net".into(),
            sender: "12345@s.whatsapp.net".into(),
            sender_name: None,
            from_me: false,
            timestamp: 1,
            history_order: None,
            content: crate::model::Content::Text {
                text: String::new(),
                preview: None,
            },
            status: crate::model::Delivery::None,
            delivered_at: None,
            read_at: None,
            quoted: None,
            reactions: Vec::new(),
            edited: false,
            mentions: Vec::new(),
            forwarded: false,
            thumbnail: Some(vec![1, 2, 3]),
        };

        let dto = super::message_dto(&message);

        assert_eq!(dto.thumbnail_base64.as_deref(), Some("AQID"));
    }

    #[test]
    fn load_older_pages_archive_then_asks_the_phone_until_exhausted() {
        let directory = tempfile::tempdir().unwrap();
        let mut runtime = runtime_for_test(directory.path());
        let (backend, mut commands, events) = Backend::capture_commands();
        runtime.backends.insert("1".into(), backend);
        runtime.summaries.insert(
            "1".into(),
            super::AccountSummaryDto {
                id: "1".into(),
                link_status: "connected".into(),
                ..Default::default()
            },
        );
        let chat = "12345@s.whatsapp.net";
        let sample = |id: &str, ts: i64| crate::model::Message {
            id: id.into(),
            chat: chat.into(),
            sender: chat.into(),
            sender_name: None,
            from_me: false,
            timestamp: ts,
            history_order: None,
            content: crate::model::Content::Text {
                text: id.into(),
                preview: None,
            },
            status: crate::model::Delivery::None,
            delivered_at: None,
            read_at: None,
            quoted: None,
            reactions: Vec::new(),
            edited: false,
            mentions: Vec::new(),
            forwarded: false,
            thumbnail: None,
        };

        runtime.dispatch("open_chat", Some("1"), &json!({ "chat_id": chat }));
        while commands.try_recv().is_ok() {}

        // Even when the local archive fits on one page (`complete: true`), the
        // phone may still hold older history, so `has_more` stays true.
        events
            .send(Event::Messages {
                chat: chat.into(),
                messages: vec![sample("m2", 20), sample("m3", 30)],
                older: false,
                complete: true,
            })
            .unwrap();
        let emitted = runtime.poll_events();
        assert!(emitted.iter().any(|event| {
            event.kind == "messages"
                && event.payload["chat_id"] == chat
                && event.payload["has_more"] == true
        }));

        // Scrolling up now asks the phone rather than re-reading an exhausted archive.
        runtime.dispatch(
            "load_older",
            Some("1"),
            &json!({ "chat_id": chat, "before_timestamp": 20, "before_id": "m2", "explicit": true }),
        );
        assert!(matches!(
            commands.try_recv(),
            Ok(Command::FetchOlder {
                chat: ref target,
                explicit: true
            }) if target == chat
        ));

        // The phone answers with an older message and says nothing older remains.
        events
            .send(Event::Messages {
                chat: chat.into(),
                messages: vec![sample("m1", 10)],
                older: true,
                complete: false,
            })
            .unwrap();
        events
            .send(Event::OlderFetched {
                chat: chat.into(),
                more: false,
                silent: false,
            })
            .unwrap();
        let emitted = runtime.poll_events();
        assert!(emitted.iter().any(|event| {
            event.kind == "messages"
                && event.payload["prepend"] == true
                && event.payload["messages"][0]["id"] == "m1"
        }));

        // After the archive has no earlier rows and the phone is exhausted,
        // `older_fetched` reports `has_more: false`.
        events
            .send(Event::Messages {
                chat: chat.into(),
                messages: Vec::new(),
                older: true,
                complete: true,
            })
            .unwrap();
        let emitted = runtime.poll_events();
        assert!(emitted.iter().any(|event| {
            event.kind == "older_fetched"
                && event.payload["chat_id"] == chat
                && event.payload["has_more"] == false
        }));
    }

    #[test]
    fn empty_archive_older_page_chains_into_phone_history_request() {
        let directory = tempfile::tempdir().unwrap();
        let mut runtime = runtime_for_test(directory.path());
        let (backend, mut commands, events) = Backend::capture_commands();
        runtime.backends.insert("1".into(), backend);
        runtime.summaries.insert(
            "1".into(),
            super::AccountSummaryDto {
                id: "1".into(),
                link_status: "connected".into(),
                ..Default::default()
            },
        );
        let chat = "12345@s.whatsapp.net";

        events
            .send(Event::Messages {
                chat: chat.into(),
                messages: Vec::new(),
                older: true,
                complete: true,
            })
            .unwrap();
        let emitted = runtime.poll_events();

        assert!(emitted.is_empty());
        assert!(matches!(
            commands.try_recv(),
            Ok(Command::FetchOlder {
                chat: ref target,
                explicit: true
            }) if target == chat
        ));
    }

    #[test]
    fn download_media_respects_manual_flag_and_card_index() {
        let directory = tempfile::tempdir().unwrap();
        let mut runtime = runtime_for_test(directory.path());
        let (backend, mut commands, _events) = Backend::capture_commands();
        runtime.backends.insert("1".into(), backend);

        runtime.dispatch(
            "download_media",
            Some("1"),
            &json!({
                "chat_id": "12345@s.whatsapp.net",
                "message_id": "img-1",
                "manual": false,
                "card_index": 2
            }),
        );

        assert!(matches!(
            commands.try_recv(),
            Ok(Command::Download {
                manual: false,
                card: Some(2),
                ref chat,
                ref message,
            }) if chat == "12345@s.whatsapp.net" && message == "img-1"
        ));
    }

    #[test]
    fn interactive_cards_and_link_previews_expose_images_and_thumbnails() {
        let interactive = crate::model::Message {
            id: "card-1".into(),
            chat: "12345@s.whatsapp.net".into(),
            sender: "12345@s.whatsapp.net".into(),
            sender_name: None,
            from_me: false,
            timestamp: 1,
            history_order: None,
            content: crate::model::Content::Interactive {
                text: "Catalog".into(),
                card: Some(Box::new(crate::model::InteractiveCard {
                    body: "Catalog".into(),
                    buttons: Vec::new(),
                    image: None,
                    needs_phone: false,
                    carousel: vec![crate::model::InteractiveCard {
                        body: "Item 1".into(),
                        buttons: Vec::new(),
                        image: Some(crate::model::Media {
                            mime: "image/jpeg".into(),
                            size: 120,
                            width: Some(100),
                            height: Some(80),
                            album: None,
                            path: Some(std::path::PathBuf::from("item1.jpg")),
                            state: crate::model::MediaState::Idle,
                        }),
                        needs_phone: false,
                        carousel: Vec::new(),
                        thumbnail: Some(vec![4, 5, 6]),
                    }],
                    thumbnail: None,
                })),
            },
            status: crate::model::Delivery::None,
            delivered_at: None,
            read_at: None,
            quoted: None,
            reactions: Vec::new(),
            edited: false,
            mentions: Vec::new(),
            forwarded: false,
            thumbnail: None,
        };

        let dto = super::message_dto(&interactive);
        let cards = dto.interactive_cards.expect("carousel cards");
        assert_eq!(cards.len(), 1);
        assert_eq!(cards[0].card_index, Some(0));
        assert!(cards[0].has_image);
        assert_eq!(cards[0].image_path.as_deref(), Some("item1.jpg"));
        assert_eq!(cards[0].thumbnail_base64.as_deref(), Some("BAUG"));
    }

    #[test]
    fn poll_creation_errors_reach_the_interface_as_error_toasts() {
        let directory = tempfile::tempdir().unwrap();
        let mut runtime = runtime_for_test(directory.path());
        let (backend, _commands, events) = Backend::capture_commands();
        runtime.backends.insert("1".into(), backend);
        events
            .send(Event::PollCreated {
                chat: "12345@s.whatsapp.net".into(),
                error: Some("Polls cannot be sent to this chat.".into()),
            })
            .unwrap();

        let emitted = runtime.poll_events();

        assert!(emitted.iter().any(|event| {
            event.kind == "toast"
                && event.account_id.as_deref() == Some("1")
                && event.payload
                    == json!({
                        "message": "Polls cannot be sent to this chat.",
                        "error": true
                    })
        }));
    }
}
