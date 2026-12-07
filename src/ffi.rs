//! C ABI for native host shells such as the WinUI 3 frontend.
//!
//! Every returned string is UTF-8 JSON allocated by Rust and owned by the
//! caller until exactly one `zf_free_string` call.

use std::ffi::{CStr, CString, c_char};
use std::io::Cursor;
use std::panic::{AssertUnwindSafe, catch_unwind};
use std::sync::Mutex;

use base64::Engine as _;
use serde_json::Value;

use crate::runtime::{FfiWake, InitConfigDto, Runtime};

pub struct ZfHandle {
    runtime: Mutex<Runtime>,
}

fn c_string(input: *const c_char) -> Option<String> {
    if input.is_null() {
        return None;
    }
    unsafe { CStr::from_ptr(input) }
        .to_str()
        .ok()
        .map(str::to_owned)
}

fn json_string(value: impl serde::Serialize) -> *mut c_char {
    let text = serde_json::to_string(&value).unwrap_or_else(|_| "null".into());
    CString::new(text).map_or(std::ptr::null_mut(), CString::into_raw)
}

fn handle<'a>(ptr: *mut ZfHandle) -> Option<&'a ZfHandle> {
    unsafe { ptr.as_ref() }
}

fn run_json(ptr: *mut ZfHandle, f: impl FnOnce(&mut Runtime) -> Value) -> *mut c_char {
    let Some(handle) = handle(ptr) else {
        return json_string(serde_json::json!({"ok":false,"error":"invalid handle"}));
    };
    let result = catch_unwind(AssertUnwindSafe(|| {
        let mut runtime = handle
            .runtime
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        f(&mut runtime)
    }));
    json_string(result.unwrap_or_else(|_| serde_json::json!({"ok":false,"error":"panic"})))
}

/// # Safety
///
/// config_json must be a valid NUL-terminated UTF-8 string or null; the returned handle must eventually be passed to zf_shutdown.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_init(
    config_json: *const c_char,
    wake_cb: Option<extern "C" fn(usize)>,
    user_data: usize,
) -> *mut ZfHandle {
    let config = c_string(config_json)
        .and_then(|text| serde_json::from_str::<InitConfigDto>(&text).ok())
        .unwrap_or_default();
    let wake = FfiWake::new(move || {
        if let Some(callback) = wake_cb {
            callback(user_data);
        }
    });
    match catch_unwind(AssertUnwindSafe(|| Runtime::new(&config, wake))) {
        Ok(runtime) => Box::into_raw(Box::new(ZfHandle {
            runtime: Mutex::new(runtime),
        })),
        Err(_) => std::ptr::null_mut(),
    }
}

/// # Safety
///
/// handle must be a live handle returned by zf_init or null; it is consumed and must not be used afterwards.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_shutdown(handle: *mut ZfHandle) {
    if handle.is_null() {
        return;
    }
    let _ = catch_unwind(AssertUnwindSafe(|| {
        let handle = unsafe { Box::from_raw(handle) };
        if let Ok(mut runtime) = handle.runtime.lock() {
            runtime.shutdown();
        }
    }));
}

/// # Safety
///
/// handle must be a live handle from zf_init; the returned string must be freed with zf_free_string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_get_state_snapshot(handle: *mut ZfHandle) -> *mut c_char {
    run_json(handle, |runtime| serde_json::json!(runtime.snapshot()))
}

/// # Safety
///
/// handle must be a live handle from zf_init and command_json a valid NUL-terminated UTF-8 string; the returned string must be freed with zf_free_string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_dispatch(
    handle: *mut ZfHandle,
    command_json: *const c_char,
) -> *mut c_char {
    let text = c_string(command_json).unwrap_or_default();
    let command =
        serde_json::from_str::<Value>(&text).unwrap_or_else(|_| serde_json::json!({"type": text}));
    let kind = command
        .get("type")
        .and_then(Value::as_str)
        .unwrap_or_default()
        .to_owned();
    let account = command
        .get("account_id")
        .and_then(Value::as_str)
        .map(str::to_owned);
    let payload = command
        .get("payload")
        .cloned()
        .unwrap_or_else(|| serde_json::json!({}));
    run_json(handle, |runtime| {
        runtime.dispatch(&kind, account.as_deref(), &payload)
    })
}

/// # Safety
///
/// handle must be a live handle from zf_init; the returned string must be freed with zf_free_string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_poll_events(handle: *mut ZfHandle) -> *mut c_char {
    run_json(handle, |runtime| serde_json::json!(runtime.poll_events()))
}

/// # Safety
///
/// handle must be a live handle from zf_init; out_width/out_height must be valid writable pointers or null, and out_buffer must point to at least out_buffer_len writable bytes.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_get_video_frame(
    handle: *mut ZfHandle,
    kind: i32,
    participant_id: *const c_char,
    out_width: *mut i32,
    out_height: *mut i32,
    out_buffer: *mut u8,
    buffer_len: i32,
) -> i32 {
    if handle.is_null() || out_width.is_null() || out_height.is_null() {
        return 0;
    }
    unsafe {
        *out_width = 0;
        *out_height = 0;
    }
    let participant = c_string(participant_id);
    let frame = catch_unwind(AssertUnwindSafe(|| {
        let runtime = unsafe { &*handle }
            .runtime
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner());
        runtime.video_frame(kind, participant.as_deref())
    }))
    .ok()
    .flatten();
    let Some(frame) = frame else {
        return 0;
    };
    let width = frame.width as i32;
    let height = frame.height as i32;
    unsafe {
        *out_width = width;
        *out_height = height;
    }
    let needed = frame.pixels.len() as i32;
    if out_buffer.is_null() || buffer_len < needed {
        return -1;
    }
    unsafe {
        std::ptr::copy_nonoverlapping(frame.pixels.as_ptr(), out_buffer, frame.pixels.len());
    }
    1
}

/// # Safety
///
/// payload must be a valid NUL-terminated UTF-8 string; the returned string must be freed with zf_free_string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_encode_qr(payload: *const c_char) -> *mut c_char {
    let Some(payload) = c_string(payload) else {
        return json_string(serde_json::json!({"size":0,"modules":[]}));
    };
    let result = crate::qr::Qr::encode(&payload)
        .map(|qr| serde_json::json!({"size":qr.width(),"modules":qr.modules()}));
    json_string(result.unwrap_or_else(|| serde_json::json!({"size":0,"modules":[]})))
}

fn transcode_image_png_bytes(path: &str, max_width: u32) -> Result<Vec<u8>, String> {
    let metadata = std::fs::metadata(path).map_err(|error| error.to_string())?;
    if !metadata.is_file() || metadata.len() == 0 {
        return Err("image file is empty or missing".into());
    }
    if metadata.len() > crate::model::ATTACHMENT_DOWNLOAD_LIMIT {
        return Err("image file exceeds decode size limit".into());
    }
    let reader = image::ImageReader::open(path)
        .map_err(|error| error.to_string())?
        .with_guessed_format()
        .map_err(|error| error.to_string())?;
    let mut decoded = reader.decode().map_err(|error| error.to_string())?;
    if max_width > 0 && decoded.width() > max_width {
        decoded = decoded.thumbnail(max_width, max_width);
    }
    let mut out = Cursor::new(Vec::new());
    decoded
        .write_to(&mut out, image::ImageFormat::Png)
        .map_err(|error| error.to_string())?;
    Ok(out.into_inner())
}

/// Decodes a local image file by sniffing its actual bytes (supporting JPEG,
/// PNG, WebP, and GIF even when Windows WIC lacks a codec or the extension
/// does not match) and returns standard PNG bytes encoded as base64 JSON.
/// # Safety
///
/// path must be a valid NUL-terminated UTF-8 string; the returned string must be freed with zf_free_string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_transcode_image_png(
    path: *const c_char,
    max_width: u32,
) -> *mut c_char {
    let Some(path) = c_string(path) else {
        return json_string(serde_json::json!({"ok":false,"error":"missing path"}));
    };
    let result = catch_unwind(AssertUnwindSafe(|| {
        transcode_image_png_bytes(&path, max_width)
    }));
    match result {
        Ok(Ok(bytes)) => json_string(serde_json::json!({
            "ok": true,
            "png_base64": base64::engine::general_purpose::STANDARD.encode(bytes),
        })),
        Ok(Err(error)) => json_string(serde_json::json!({"ok":false,"error":error})),
        Err(_) => json_string(serde_json::json!({"ok":false,"error":"panic"})),
    }
}

/// # Safety
///
/// ptr must be a string previously returned by this library and not yet freed, or null.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_free_string(ptr: *mut c_char) {
    if !ptr.is_null() {
        unsafe {
            drop(CString::from_raw(ptr));
        }
    }
}

// ---------------------------------------------------------------------------
// Self-update launch interception
//
// fastframe-update's contract wants `intercept` to be the first thing the
// process runs: with `--apply-update <job>` this process is the update
// helper, runs the install inside `intercept` and exits there. The WinUI
// entry point (`Program.Main`) therefore calls `zf_update_intercept` before
// touching XAML, single-instance state or the core runtime. In a normal
// launch the call returns the command line without the update flags, plus
// whatever a relaunch after an update carried.
// ---------------------------------------------------------------------------

/// The receipt a relaunched-after-update app acknowledges once its window
/// is up. Held here because `fastframe_update::Receipt` is neither cloneable
/// nor serializable; it is consumed by exactly one acknowledge call.
static UPDATE_RECEIPT: Mutex<Option<fastframe_update::Receipt>> = Mutex::new(None);

/// The intercepted launch, computed once: a second call must not parse the
/// command line again nor hand out a second receipt.
static UPDATE_LAUNCH: std::sync::OnceLock<serde_json::Value> = std::sync::OnceLock::new();

fn intercept_launch() -> serde_json::Value {
    let launch = fastframe_update::intercept(&crate::updates::CONFIG);
    let receipt = launch.receipt.is_some();
    if let Some(receipt) = launch.receipt {
        *UPDATE_RECEIPT
            .lock()
            .unwrap_or_else(|poisoned| poisoned.into_inner()) = Some(receipt);
    }
    serde_json::json!({
        "arguments": launch.arguments.iter().map(|argument| argument.to_string_lossy()).collect::<Vec<_>>(),
        "receipt": receipt,
        "error": launch.error,
        "failure": launch.failure,
    })
}

/// Runs fastframe-update's launch interception and answers JSON:
/// `{arguments, receipt, error, failure}`. When this process was started as
/// the update helper (`wapfast.exe --apply-update <job>`) the call never
/// returns: the helper installs the update inside it and the process exits.
/// Must be the first native call the process makes, before `zf_init`.
/// # Safety
///
/// must be called before any other library use; the returned string must be freed with zf_free_string.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_update_intercept() -> *mut c_char {
    let result = catch_unwind(AssertUnwindSafe(|| {
        UPDATE_LAUNCH.get_or_init(intercept_launch).clone()
    }));
    json_string(result.unwrap_or_else(|_| serde_json::json!({
        "arguments": std::env::args_os().map(|argument| argument.to_string_lossy().into_owned()).collect::<Vec<_>>(),
        "receipt": false,
        "error": serde_json::Value::Null,
        "failure": serde_json::Value::Null,
    })))
}

/// Acknowledges the update receipt a relaunched app carries, on its own
/// thread so the interface never blocks. Tells the waiting helper the
/// update started; without it the helper rolls the install back after a
/// minute. A no-op when this launch carries no receipt.
/// # Safety
///
/// must be called at most once, after a launch whose zf_update_intercept answer carried a receipt.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn zf_update_acknowledge_receipt() {
    let receipt = UPDATE_RECEIPT
        .lock()
        .unwrap_or_else(|poisoned| poisoned.into_inner())
        .take();
    let Some(receipt) = receipt else { return };
    std::thread::spawn(move || {
        if let Err(error) = receipt.acknowledge() {
            log::warn!("could not acknowledge the update receipt: {error:#}");
        }
    });
}

#[cfg(test)]
mod tests {
    use super::*;

    fn raw(text: &str) -> CString {
        CString::new(text).unwrap()
    }
    fn take(ptr: *mut c_char) -> Value {
        assert!(!ptr.is_null());
        let text = unsafe { CStr::from_ptr(ptr) }.to_str().unwrap().to_owned();
        unsafe { zf_free_string(ptr) };
        serde_json::from_str(&text).unwrap()
    }

    #[test]
    fn qr_matrix_is_square_json() {
        let payload = raw("2@pairing,abcdef,1234");
        let json = take(unsafe { zf_encode_qr(payload.as_ptr()) });
        let size = json["size"].as_u64().unwrap() as usize;
        assert!(size >= 21);
        assert_eq!(json["modules"].as_array().unwrap().len(), size * size);
    }

    #[test]
    fn transcode_image_decodes_webp_even_with_mismatched_extension() {
        let dir = tempfile::tempdir().unwrap();
        let file = dir.path().join("photo#1.jpg");
        let img = image::RgbaImage::from_pixel(12, 8, image::Rgba([20, 140, 90, 255]));
        img.save_with_format(&file, image::ImageFormat::WebP)
            .unwrap();

        let path = raw(file.to_str().unwrap());
        let json = take(unsafe { zf_transcode_image_png(path.as_ptr(), 8) });
        assert_eq!(json["ok"], true);
        let bytes = base64::engine::general_purpose::STANDARD
            .decode(json["png_base64"].as_str().unwrap())
            .unwrap();
        assert!(bytes.starts_with(b"\x89PNG\r\n\x1a\n"));
        let decoded = image::load_from_memory(&bytes).unwrap();
        assert_eq!(decoded.width(), 8);
    }

    #[test]
    fn transcode_image_rejects_missing_or_invalid_files_cleanly() {
        let missing = raw("nonexistent-image-file.webp");
        let json = take(unsafe { zf_transcode_image_png(missing.as_ptr(), 0) });
        assert_eq!(json["ok"], false);

        let dir = tempfile::tempdir().unwrap();
        let bad = dir.path().join("corrupt.jpg");
        std::fs::write(&bad, b"not an image").unwrap();
        let bad_path = raw(bad.to_str().unwrap());
        let json = take(unsafe { zf_transcode_image_png(bad_path.as_ptr(), 0) });
        assert_eq!(json["ok"], false);
    }

    #[test]
    fn null_handles_are_rejected_without_panicking() {
        unsafe { zf_shutdown(std::ptr::null_mut()) };
        let response = take(unsafe {
            zf_dispatch(
                std::ptr::null_mut(),
                raw(r#"{"type":"load_initial"}"#).as_ptr(),
            )
        });
        assert_eq!(response["ok"], false);
        assert_eq!(response["error"], "invalid handle");
        let mut width = 1;
        let mut height = 1;
        assert_eq!(
            unsafe {
                zf_get_video_frame(
                    std::ptr::null_mut(),
                    0,
                    std::ptr::null(),
                    &mut width,
                    &mut height,
                    std::ptr::null_mut(),
                    0,
                )
            },
            0
        );
    }
}
