//! Platform-independent WapFast core.
//!
//! This crate contains the WhatsApp protocol worker, encrypted archive,
//! media and call pipelines, settings, and model types. It deliberately has
//! no windowing or immediate-mode UI dependency; host applications provide
//! their own interface and attach a wake callback to [`backend::Waker`].

pub mod app_lock;
pub mod archive;
pub mod audio;
pub mod autostart;
pub mod backend;
pub mod blocking;
pub mod call_audio;
pub mod call_diag;
pub mod call_tones;
pub mod calls;
pub mod camera;
pub mod diagnostics;
pub mod emoji;
pub mod ffi;
pub mod geo;
pub mod group_admin;
pub mod i18n;
pub mod lottie;
pub mod markup;
pub mod media_pause;
pub mod mentions;
pub mod model;
pub mod new_group;
pub mod opener;
pub mod paths;
pub mod privacy;
pub mod proxy;
pub mod qr;
pub mod rgba;
pub mod runtime;
pub mod safety;
pub mod settings;
pub mod single_instance;
pub mod sticker_meta;
pub mod sticker_search;
pub mod target;
pub mod theme;
pub mod timestretch;
pub mod transport;
pub mod updates;
pub mod util;
pub mod video_codec;
pub mod video_rate;
pub mod voice;
pub mod wallpaper_store;
