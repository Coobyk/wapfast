//! Self-update from GitHub releases, through fastframe-update.
//!
//! The crate checks for a newer release, refuses package-managed copies,
//! downloads and verifies the update against the publisher signature, and
//! hands it to a helper that installs it and rolls back if it does not start.
//! WapFast keeps its names, its key, its proxy and its interface.

pub use fastframe_update::{
    CHECK_INTERVAL, DownloadState, Installation, Kind, Prepared, Release, Source, Unsupported,
    Updater,
};
use fastframe_update::{MacConfig, ReqwestTransport, UpdateConfig};

/// WapFast's releases and the names its installations have had.
pub const CONFIG: UpdateConfig = UpdateConfig {
    // Cask and bundle names from before the renames. This also accepts
    // fastsapp-* marker files and `fastsapp <version>` answers, which no
    // release produces.
    legacy_names: &["zapfast", "fastsapp"],
    macos: MacConfig {
        bundle_ids: &["me.paolino.wapfast", "me.paolino.fastsapp"],
        executable_names: &[],
        legacy_bundle_names: &["ZapFast.app", "FastsApp.app"],
    },
    publisher_key: Some(include_str!("../assets/update-public-key.hex")),
    // The next release key, backed up outside GitHub. Releases stay signed
    // with the current key until installs trust this one too.
    additional_publisher_keys: &[include_str!("../assets/update-public-key-next.hex")],
    ..UpdateConfig::new(
        "Coobyk/wapfast",
        "WapFast",
        "wapfast",
        env!("CARGO_PKG_VERSION"),
    )
};

/// An updater on the proxy-aware reqwest client.
pub fn updater() -> anyhow::Result<Updater> {
    let mut builder = reqwest::blocking::Client::builder();
    if let Some(proxy) = crate::proxy::reqwest_proxy() {
        builder = builder.proxy(proxy);
    }
    Ok(Updater::new(CONFIG, ReqwestTransport::new(builder)?))
}

/// The staging folders beside the installation's folder, by name.
///
/// fastframe-update stages every download in a fresh
/// `.<slug>-update-<16 hex digits>` folder next to the install folder, and
/// keeps the exact layout private. The only way to tell which folder a
/// download created is to diff the folder list around it.
pub fn staging_folders() -> std::collections::BTreeSet<std::path::PathBuf> {
    let mut folders = std::collections::BTreeSet::new();
    let Ok(executable) = std::env::current_exe() else {
        return folders;
    };
    let Some(install) = executable.parent() else {
        return folders;
    };
    let Some(parent) = install.parent() else {
        return folders;
    };
    let Ok(entries) = std::fs::read_dir(parent) else {
        return folders;
    };
    for entry in entries.flatten() {
        let name = entry.file_name();
        let Some(name) = name.to_str() else { continue };
        let is_staging = std::iter::once(CONFIG.slug)
            .chain(CONFIG.legacy_names.iter().copied())
            .any(|slug| {
                name.strip_prefix(&format!(".{slug}-update-"))
                    .is_some_and(|suffix| {
                        suffix.len() == 16
                            && suffix
                                .bytes()
                                .all(|byte| byte.is_ascii_digit() || (b'a'..=b'f').contains(&byte))
                    })
            });
        if is_staging && entry.file_type().is_ok_and(|kind| kind.is_dir()) {
            folders.insert(entry.path());
        }
    }
    folders
}

/// Copies the files the update helper's copy of the app needs to start
/// into the staging folder a download just created.
///
/// The handoff copies the running executable into the staging folder as
/// `helper.exe` plus every `.dll` beside it (fastframe-update
/// `helper::copy_libraries`), then starts it as the update helper. WapFast's
/// executable is a .NET apphost: it cannot even reach the managed entry
/// point without `wapfast.runtimeconfig.json` beside it, which is not a
/// `.dll` and so never comes along. The copy under `helper.exe`'s own name
/// covers hosts that resolve the runtime configuration from the executable
/// name instead of the embedded library name; the files are a few
/// kilobytes. Nothing else is needed: the helper exits inside
/// `zf_update_intercept`, before the interface loads any XAML or WinUI
/// dependency.
pub fn supplement_staging(before: &std::collections::BTreeSet<std::path::PathBuf>) {
    let Ok(executable) = std::env::current_exe() else {
        return;
    };
    let Some(install) = executable.parent() else {
        return;
    };
    for folder in staging_folders().difference(before) {
        for name in ["wapfast.runtimeconfig.json", "wapfast.deps.json"] {
            let source = install.join(name);
            if !source.is_file() {
                continue;
            }
            let helper_named = name.replace("wapfast.", "helper.");
            for alias in [name, helper_named.as_str()] {
                if let Err(error) = std::fs::copy(&source, folder.join(alias)) {
                    log::warn!("could not copy {name} into the update staging folder: {error}");
                }
            }
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn update_config_is_valid() {
        CONFIG.validate().unwrap();
        assert_eq!(CONFIG.current_version, env!("CARGO_PKG_VERSION"));
        assert_eq!(CONFIG.slug, "wapfast");
    }

    #[test]
    fn the_updater_starts_on_github() {
        assert!(updater().unwrap().source().is_github());
    }
}
