//! Windows 11 Fluent / Mica native installer and uninstaller for WapFast.
//! Uses real DWM Mica backdrop + GDI+ anti-aliased rendering with exact WinUI 3 Fluent tokens.

#![windows_subsystem = "windows"]

use serde::{Deserialize, Serialize};
use std::ffi::{OsStr, c_void};
use std::fs::{self, File, OpenOptions};
use std::io::{Read, Write};
use std::os::windows::ffi::OsStrExt;
use std::os::windows::process::CommandExt;
use std::path::{Path, PathBuf};
use std::process::Command;
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::Duration;
use wapfast_installer::bundle::{
    AttachedBundle, BundleManifest, extract_bundle, read_attached_bundle,
};

use windows_sys::Win32::Foundation::{HWND, LPARAM, LRESULT, POINT, PROPERTYKEY, RECT, WPARAM};
use windows_sys::Win32::Graphics::Dwm::{DwmExtendFrameIntoClientArea, DwmSetWindowAttribute};
use windows_sys::Win32::Graphics::Gdi::{
    BI_RGB, BITMAPINFO, BITMAPINFOHEADER, BeginPaint, BitBlt, CreateCompatibleDC, CreateDIBSection,
    DIB_RGB_COLORS, DeleteDC, DeleteObject, EndPaint, InvalidateRect, PAINTSTRUCT, SRCCOPY,
    SelectObject,
};
use windows_sys::Win32::System::Com::StructuredStorage::PROPVARIANT;
use windows_sys::Win32::System::Com::{
    CLSCTX_INPROC_SERVER, COINIT_APARTMENTTHREADED, CoCreateInstance, CoInitializeEx,
    CoUninitialize,
};
use windows_sys::Win32::System::LibraryLoader::GetModuleHandleW;
use windows_sys::Win32::System::Registry::{
    HKEY_CURRENT_USER, KEY_READ, REG_DWORD, REG_SZ, RegCloseKey, RegCreateKeyW, RegDeleteTreeW,
    RegOpenKeyExW, RegQueryValueExW, RegSetValueExW,
};
use windows_sys::Win32::System::Variant::VT_LPWSTR;
use windows_sys::Win32::UI::Controls::MARGINS;
use windows_sys::Win32::UI::HiDpi::{AdjustWindowRectExForDpi, GetDpiForWindow};
use windows_sys::Win32::UI::Shell::ShellLink;
use windows_sys::Win32::UI::WindowsAndMessaging::{
    CW_USEDEFAULT, CreateWindowExW, DefWindowProcW, DestroyIcon, DispatchMessageW, GWLP_USERDATA,
    GetClientRect, GetMessageW, GetSystemMetrics, GetWindowLongPtrW, IDC_ARROW, IDC_HAND,
    IMAGE_ICON, LR_DEFAULTCOLOR, LoadCursorW, LoadImageW, MB_ICONERROR, MB_OK, MSG, MessageBoxW,
    PostMessageW, PostQuitMessage, RegisterClassW, SM_CXSCREEN, SM_CYSCREEN, SW_SHOW, SetCursor,
    SetWindowLongPtrW, SetWindowPos, ShowWindow, TranslateMessage, WM_APP, WM_DESTROY,
    WM_ERASEBKGND, WM_LBUTTONDOWN, WM_LBUTTONUP, WM_MOUSEMOVE, WM_PAINT, WNDCLASSW, WS_CAPTION,
    WS_MINIMIZEBOX, WS_SYSMENU,
};
use windows_sys::core::GUID;

const CREATE_NO_WINDOW: u32 = 0x0800_0000;
const WM_APP_UPDATE: u32 = WM_APP + 1;
const DWMWA_USE_IMMERSIVE_DARK_MODE: u32 = 20;
const DWMWA_WINDOW_CORNER_PREFERENCE: u32 = 33;
const DWMWA_SYSTEMBACKDROP_TYPE: u32 = 38;
const DWMWCP_ROUND: u32 = 2;
const DWMSBT_MAINWINDOW: u32 = 2; // Real Windows 11 Mica

// ── Minimal GDI+ FFI for anti-aliased WinUI 3 Fluent vector rendering over Mica ──

#[repr(C)]
struct GdiplusStartupInput {
    gdiplus_version: u32,
    debug_event_callback: *const c_void,
    suppress_background_thread: i32,
    suppress_external_codecs: i32,
}

#[repr(C)]
#[derive(Clone, Copy)]
struct RectF {
    x: f32,
    y: f32,
    width: f32,
    height: f32,
}

#[link(name = "gdiplus")]
unsafe extern "system" {
    fn GdiplusStartup(
        token: *mut usize,
        input: *const GdiplusStartupInput,
        output: *mut c_void,
    ) -> i32;
    fn GdiplusShutdown(token: usize);
    fn GdipCreateFromHDC(hdc: *mut c_void, graphics: *mut *mut c_void) -> i32;
    fn GdipDeleteGraphics(graphics: *mut c_void) -> i32;
    fn GdipSetSmoothingMode(graphics: *mut c_void, mode: i32) -> i32;
    fn GdipSetPixelOffsetMode(graphics: *mut c_void, mode: i32) -> i32;
    fn GdipSetTextRenderingHint(graphics: *mut c_void, hint: i32) -> i32;
    fn GdipGraphicsClear(graphics: *mut c_void, color: u32) -> i32;
    fn GdipCreatePath(brush_mode: i32, path: *mut *mut c_void) -> i32;
    fn GdipDeletePath(path: *mut c_void) -> i32;
    fn GdipAddPathArc(
        path: *mut c_void,
        x: f32,
        y: f32,
        w: f32,
        h: f32,
        start: f32,
        sweep: f32,
    ) -> i32;
    fn GdipClosePathFigure(path: *mut c_void) -> i32;
    fn GdipCreateSolidFill(color: u32, brush: *mut *mut c_void) -> i32;
    fn GdipDeleteBrush(brush: *mut c_void) -> i32;
    fn GdipFillPath(graphics: *mut c_void, brush: *mut c_void, path: *mut c_void) -> i32;
    fn GdipCreatePen1(color: u32, width: f32, unit: i32, pen: *mut *mut c_void) -> i32;
    fn GdipSetPenStartCap(pen: *mut c_void, cap: i32) -> i32;
    fn GdipSetPenEndCap(pen: *mut c_void, cap: i32) -> i32;
    fn GdipSetPenLineJoin(pen: *mut c_void, join: i32) -> i32;
    fn GdipDeletePen(pen: *mut c_void) -> i32;
    fn GdipDrawPath(graphics: *mut c_void, pen: *mut c_void, path: *mut c_void) -> i32;
    fn GdipDrawLine(
        graphics: *mut c_void,
        pen: *mut c_void,
        x1: f32,
        y1: f32,
        x2: f32,
        y2: f32,
    ) -> i32;
    fn GdipCreateFontFamilyFromName(
        name: *const u16,
        collection: *mut c_void,
        family: *mut *mut c_void,
    ) -> i32;
    fn GdipDeleteFontFamily(family: *mut c_void) -> i32;
    fn GdipCreateFont(
        family: *mut c_void,
        em_size: f32,
        style: i32,
        unit: i32,
        font: *mut *mut c_void,
    ) -> i32;
    fn GdipDeleteFont(font: *mut c_void) -> i32;
    fn GdipCreateStringFormat(flags: i32, lang: u16, format: *mut *mut c_void) -> i32;
    fn GdipDeleteStringFormat(format: *mut c_void) -> i32;
    fn GdipSetStringFormatAlign(format: *mut c_void, align: i32) -> i32;
    fn GdipSetStringFormatLineAlign(format: *mut c_void, align: i32) -> i32;
    fn GdipSetStringFormatTrimming(format: *mut c_void, trimming: i32) -> i32;
    fn GdipDrawString(
        graphics: *mut c_void,
        string: *const u16,
        length: i32,
        font: *mut c_void,
        layout_rect: *const RectF,
        string_format: *mut c_void,
        brush: *mut c_void,
    ) -> i32;
    fn GdipCreateBitmapFromHICON(hicon: *mut c_void, bitmap: *mut *mut c_void) -> i32;
    fn GdipDrawImageRectI(
        graphics: *mut c_void,
        image: *mut c_void,
        x: i32,
        y: i32,
        w: i32,
        h: i32,
    ) -> i32;
    fn GdipDisposeImage(image: *mut c_void) -> i32;
}

const SMOOTHING_MODE_ANTIALIAS: i32 = 4;
const PIXEL_OFFSET_HIGH_QUALITY: i32 = 2;
const TEXT_HINT_ANTIALIAS_GRIDFIT: i32 = 3;
const UNIT_PIXEL: i32 = 2;
const FONT_REGULAR: i32 = 0;
const FONT_BOLD: i32 = 1;
const ALIGN_NEAR: i32 = 0;
const ALIGN_CENTER: i32 = 1;
const TRIM_ELLIPSIS_CHAR: i32 = 3;
const FORMAT_NO_WRAP: i32 = 0x1000;
const LINE_CAP_ROUND: i32 = 2;
const LINE_JOIN_ROUND: i32 = 2;

// ── Minimal COM shell-link interface for shortcuts with WapFast's AppUserModelID ──

const IID_ISHELLLINKW: GUID = GUID::from_u128(0x000214f9_0000_0000_c000_000000000046);
const IID_IPERSISTFILE: GUID = GUID::from_u128(0x0000010b_0000_0000_c000_000000000046);
const IID_IPROPERTYSTORE: GUID = GUID::from_u128(0x886d8eeb_8cf2_4446_8d02_cdba1dbdcf99);
const PKEY_APPUSERMODEL_ID: PROPERTYKEY = PROPERTYKEY {
    fmtid: GUID::from_u128(0x9f4c2855_9f79_4b39_a8d0_e1d42de1d5f3),
    pid: 5,
};
const APPUSERMODEL_ID: &str = "me.paolino.wapfast";
const LEGACY_UNINSTALL_KEY: &str = "{F2512314-384A-4002-9933-AB840FD01639}_is1";

type ComQueryInterface =
    unsafe extern "system" fn(*mut c_void, *const GUID, *mut *mut c_void) -> i32;
type ComAddRef = unsafe extern "system" fn(*mut c_void) -> u32;
type ComRelease = unsafe extern "system" fn(*mut c_void) -> u32;

#[repr(C)]
struct IUnknown {
    lp_vtbl: *const IUnknownVtbl,
}

#[repr(C)]
struct IUnknownVtbl {
    query_interface: ComQueryInterface,
    add_ref: ComAddRef,
    release: ComRelease,
}

#[repr(C)]
struct IShellLinkW {
    lp_vtbl: *const IShellLinkWVtbl,
}

#[repr(C)]
struct IShellLinkWVtbl {
    query_interface: ComQueryInterface,
    add_ref: ComAddRef,
    release: ComRelease,
    get_path: usize,
    get_id_list: usize,
    set_id_list: usize,
    get_description: usize,
    set_description: unsafe extern "system" fn(*mut c_void, *const u16) -> i32,
    get_working_directory: usize,
    set_working_directory: unsafe extern "system" fn(*mut c_void, *const u16) -> i32,
    get_arguments: usize,
    set_arguments: usize,
    get_hotkey: usize,
    set_hotkey: usize,
    get_show_cmd: usize,
    set_show_cmd: usize,
    get_icon_location: usize,
    set_icon_location: unsafe extern "system" fn(*mut c_void, *const u16, i32) -> i32,
    set_relative_path: usize,
    resolve: usize,
    set_path: unsafe extern "system" fn(*mut c_void, *const u16) -> i32,
}

#[repr(C)]
struct IPersistFile {
    lp_vtbl: *const IPersistFileVtbl,
}

#[repr(C)]
struct IPersistFileVtbl {
    query_interface: ComQueryInterface,
    add_ref: ComAddRef,
    release: ComRelease,
    get_class_id: usize,
    is_dirty: usize,
    load: unsafe extern "system" fn(*mut c_void, *const u16, u32) -> i32,
    save: unsafe extern "system" fn(*mut c_void, *const u16, i32) -> i32,
    save_completed: usize,
    get_cur_file: usize,
}

#[repr(C)]
struct IPropertyStore {
    lp_vtbl: *const IPropertyStoreVtbl,
}

#[repr(C)]
struct IPropertyStoreVtbl {
    query_interface: ComQueryInterface,
    add_ref: ComAddRef,
    release: ComRelease,
    get_count: usize,
    get_at: usize,
    get_value: unsafe extern "system" fn(*mut c_void, *const PROPERTYKEY, *mut PROPVARIANT) -> i32,
    set_value:
        unsafe extern "system" fn(*mut c_void, *const PROPERTYKEY, *const PROPVARIANT) -> i32,
    commit: unsafe extern "system" fn(*mut c_void) -> i32,
}

const fn argb(a: u8, r: u8, g: u8, b: u8) -> u32 {
    ((a as u32) << 24) | ((r as u32) << 16) | ((g as u32) << 8) | (b as u32)
}

#[derive(Debug, Clone, Serialize, Deserialize)]
struct UninstallMeta {
    app_name: String,
    version: String,
    install_dir: String,
    shortcut_name: String,
    uninstall_key: String,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum Mode {
    Install,
    Uninstall,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum Phase {
    Ready,
    Working,
    Done,
    Failed,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum HitZone {
    None,
    PrimaryBtn,
    SecondaryBtn,
    DesktopCheck,
    LaunchCheck,
}

#[derive(Debug, Clone, Default)]
struct SetupOptions {
    silent: bool,
    install_dir: Option<PathBuf>,
    log_path: Option<PathBuf>,
    desktop_shortcut: Option<bool>,
}

struct SharedState {
    mode: Mode,
    phase: Phase,
    app_name: String,
    version: String,
    install_dir: PathBuf,
    entry_exe: String,
    shortcut_name: String,
    uninstall_key: String,
    create_desktop_shortcut: bool,
    launch_after: bool,
    progress: f32,
    status: String,
    error: Option<String>,
    bundle: Option<AttachedBundle>,
    exe_path: PathBuf,
    log_path: Option<PathBuf>,
}

struct WindowData {
    state: Arc<Mutex<SharedState>>,
    dark: bool,
    mica: bool,
    hover: HitZone,
    pressed: HitZone,
    primary_rect: RECT,
    secondary_rect: RECT,
    desktop_rect: RECT,
    launch_rect: RECT,
}

fn wide(s: &str) -> Vec<u16> {
    OsStr::new(s).encode_wide().chain(Some(0)).collect()
}

fn is_dark_theme() -> bool {
    unsafe {
        let subkey = wide(r"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
        let val_name = wide("AppsUseLightTheme");
        let mut hkey = std::ptr::null_mut();
        if RegOpenKeyExW(HKEY_CURRENT_USER, subkey.as_ptr(), 0, KEY_READ, &mut hkey) != 0 {
            return true;
        }
        let mut data: u32 = 0;
        let mut size: u32 = 4;
        let mut ty: u32 = 0;
        let ok = RegQueryValueExW(
            hkey,
            val_name.as_ptr(),
            std::ptr::null_mut(),
            &mut ty,
            (&mut data as *mut u32).cast::<u8>(),
            &mut size,
        ) == 0;
        RegCloseKey(hkey);
        if ok { data == 0 } else { true }
    }
}

fn default_install_dir(dir_name: &str) -> PathBuf {
    let base = std::env::var_os("LOCALAPPDATA")
        .map(PathBuf::from)
        .unwrap_or_else(std::env::temp_dir);
    base.join("Programs").join(dir_name)
}

fn unquote(value: &str) -> &str {
    value
        .strip_prefix('"')
        .and_then(|rest| rest.strip_suffix('"'))
        .unwrap_or(value)
}

fn parse_setup_options(args: &[String]) -> SetupOptions {
    let mut options = SetupOptions::default();
    for arg in args {
        let lower = arg.to_ascii_lowercase();
        if matches!(
            lower.as_str(),
            "/s" | "/silent" | "/verysilent" | "--silent"
        ) {
            options.silent = true;
        } else if lower.starts_with("/dir=") {
            let raw = unquote(&arg["/dir=".len()..]);
            if !raw.is_empty() {
                options.install_dir = Some(PathBuf::from(raw));
            }
        } else if lower.starts_with("/log=") {
            let raw = unquote(&arg["/log=".len()..]);
            if !raw.is_empty() {
                options.log_path = Some(PathBuf::from(raw));
            }
        } else if let Some(value) = lower
            .strip_prefix("/tasks=")
            .or_else(|| lower.strip_prefix("/mergetasks="))
        {
            let tasks = unquote(value);
            options.desktop_shortcut = Some(
                tasks
                    .split(',')
                    .any(|task| task.trim().eq_ignore_ascii_case("desktopicon")),
            );
        }
    }
    options
}

fn reg_read_sz(subkey: &str, name: &str) -> Option<String> {
    unsafe {
        let subkey_w = wide(subkey);
        let name_w = wide(name);
        let mut hkey = std::ptr::null_mut();
        if RegOpenKeyExW(HKEY_CURRENT_USER, subkey_w.as_ptr(), 0, KEY_READ, &mut hkey) != 0 {
            return None;
        }
        let mut value_type = 0u32;
        let mut byte_len = 0u32;
        let status = RegQueryValueExW(
            hkey,
            name_w.as_ptr(),
            std::ptr::null_mut(),
            &mut value_type,
            std::ptr::null_mut(),
            &mut byte_len,
        );
        if status != 0 || value_type != REG_SZ || byte_len < 2 || !byte_len.is_multiple_of(2) {
            RegCloseKey(hkey);
            return None;
        }
        let mut buffer = vec![0u16; (byte_len as usize / 2) + 1];
        let mut actual_len = byte_len;
        let status = RegQueryValueExW(
            hkey,
            name_w.as_ptr(),
            std::ptr::null_mut(),
            &mut value_type,
            buffer.as_mut_ptr().cast::<u8>(),
            &mut actual_len,
        );
        RegCloseKey(hkey);
        if status != 0 || value_type != REG_SZ {
            return None;
        }
        let mut len = actual_len as usize / 2;
        while len > 0 && buffer[len - 1] == 0 {
            len -= 1;
        }
        let value = String::from_utf16_lossy(&buffer[..len]);
        (!value.is_empty()).then_some(value)
    }
}

fn existing_install_dir(uninstall_key: &str) -> Option<PathBuf> {
    let keys = if uninstall_key == LEGACY_UNINSTALL_KEY {
        vec![uninstall_key]
    } else {
        vec![uninstall_key, LEGACY_UNINSTALL_KEY]
    };
    for key in keys {
        if key.is_empty() {
            continue;
        }
        let subkey = format!(r"Software\Microsoft\Windows\CurrentVersion\Uninstall\{key}");
        for value in ["Inno Setup: App Path", "InstallLocation"] {
            if let Some(path) = reg_read_sz(&subkey, value) {
                return Some(PathBuf::from(path));
            }
        }
    }
    None
}

fn append_log(log_path: &Option<PathBuf>, message: &str) {
    let Some(path) = log_path else { return };
    if let Some(parent) = path.parent() {
        let _ = fs::create_dir_all(parent);
    }
    if let Ok(mut file) = OpenOptions::new().create(true).append(true).open(path) {
        let _ = writeln!(file, "{message}");
    }
}

fn start_menu_dir() -> Option<PathBuf> {
    let appdata = std::env::var_os("APPDATA").map(PathBuf::from)?;
    Some(
        appdata
            .join("Microsoft")
            .join("Windows")
            .join("Start Menu")
            .join("Programs"),
    )
}

fn desktop_shortcut_path(shortcut_name: &str) -> Option<PathBuf> {
    let profile = std::env::var_os("USERPROFILE").map(PathBuf::from)?;
    Some(profile.join("Desktop").join(format!("{shortcut_name}.lnk")))
}

fn escape_ps(s: &str) -> String {
    s.replace('\'', "''")
}

fn com_check(result: i32, what: &str) -> std::io::Result<()> {
    if result >= 0 {
        Ok(())
    } else {
        Err(std::io::Error::other(format!(
            "{what} failed (HRESULT 0x{:08x})",
            result as u32
        )))
    }
}

unsafe fn com_release(object: *mut c_void) {
    unsafe {
        if object.is_null() {
            return;
        }
        let unknown = object as *mut IUnknown;
        ((*(*unknown).lp_vtbl).release)(object);
    }
}

unsafe fn create_shortcut_com(
    lnk_path: &Path,
    target: &Path,
    workdir: &Path,
    description: &str,
) -> std::io::Result<()> {
    unsafe {
        let mut link: *mut c_void = std::ptr::null_mut();
        com_check(
            CoCreateInstance(
                &ShellLink,
                std::ptr::null_mut(),
                CLSCTX_INPROC_SERVER,
                &IID_ISHELLLINKW,
                &mut link,
            ),
            "creating the shell link",
        )?;
        if link.is_null() {
            return Err(std::io::Error::other(
                "creating the shell link returned no object",
            ));
        }

        let mut persist_file: *mut c_void = std::ptr::null_mut();
        let mut property_store: *mut c_void = std::ptr::null_mut();
        let result = (|| {
            let shell_link = link as *mut IShellLinkW;
            let link_vtbl = (*shell_link).lp_vtbl;
            let target_w = wide(&target.to_string_lossy());
            let workdir_w = wide(&workdir.to_string_lossy());
            let description_w = wide(description);
            com_check(
                ((*link_vtbl).set_path)(link, target_w.as_ptr()),
                "setting the shortcut target",
            )?;
            com_check(
                ((*link_vtbl).set_working_directory)(link, workdir_w.as_ptr()),
                "setting the shortcut working directory",
            )?;
            com_check(
                ((*link_vtbl).set_icon_location)(link, target_w.as_ptr(), 0),
                "setting the shortcut icon",
            )?;
            com_check(
                ((*link_vtbl).set_description)(link, description_w.as_ptr()),
                "setting the shortcut description",
            )?;

            com_check(
                ((*link_vtbl).query_interface)(link, &IID_IPROPERTYSTORE, &mut property_store),
                "opening the shortcut property store",
            )?;
            let store = property_store as *mut IPropertyStore;
            let store_vtbl = (*store).lp_vtbl;
            let aumid_w = wide(APPUSERMODEL_ID);
            let mut value = PROPVARIANT::default();
            value.Anonymous.Anonymous.vt = VT_LPWSTR;
            value.Anonymous.Anonymous.Anonymous.pwszVal = aumid_w.as_ptr() as *mut u16;
            com_check(
                ((*store_vtbl).set_value)(property_store, &PKEY_APPUSERMODEL_ID, &value),
                "setting the shortcut AppUserModelID",
            )?;
            com_check(
                ((*store_vtbl).commit)(property_store),
                "committing the shortcut properties",
            )?;

            com_check(
                ((*link_vtbl).query_interface)(link, &IID_IPERSISTFILE, &mut persist_file),
                "opening the shortcut writer",
            )?;
            let persist = persist_file as *mut IPersistFile;
            let persist_vtbl = (*persist).lp_vtbl;
            let lnk_w = wide(&lnk_path.to_string_lossy());
            com_check(
                ((*persist_vtbl).save)(persist_file, lnk_w.as_ptr(), 1),
                "saving the shortcut",
            )?;
            Ok(())
        })();

        com_release(property_store);
        com_release(persist_file);
        com_release(link);
        result
    }
}

fn create_shortcut(
    lnk_path: &Path,
    target: &Path,
    workdir: &Path,
    description: &str,
) -> std::io::Result<()> {
    if let Some(parent) = lnk_path.parent() {
        fs::create_dir_all(parent)?;
    }
    unsafe {
        let coinit = CoInitializeEx(std::ptr::null(), COINIT_APARTMENTTHREADED as u32);
        com_check(coinit, "initializing COM")?;
        let result = create_shortcut_com(lnk_path, target, workdir, description);
        if coinit == 0 {
            CoUninitialize();
        }
        result
    }
}

fn reg_set_sz(hkey: windows_sys::Win32::System::Registry::HKEY, name: &str, value: &str) {
    let wname = wide(name);
    let wval = wide(value);
    unsafe {
        RegSetValueExW(
            hkey,
            wname.as_ptr(),
            0,
            REG_SZ,
            wval.as_ptr().cast::<u8>(),
            (wval.len() * 2) as u32,
        );
    }
}

fn reg_set_dword(hkey: windows_sys::Win32::System::Registry::HKEY, name: &str, value: u32) {
    let wname = wide(name);
    unsafe {
        RegSetValueExW(
            hkey,
            wname.as_ptr(),
            0,
            REG_DWORD,
            (&value as *const u32).cast::<u8>(),
            4,
        );
    }
}

fn write_uninstall_registry(
    manifest: &BundleManifest,
    install_dir: &Path,
    entry_exe: &Path,
    uninstaller_exe: &Path,
) {
    let subkey = wide(&format!(
        r"Software\Microsoft\Windows\CurrentVersion\Uninstall\{}",
        manifest.uninstall_key
    ));
    unsafe {
        let mut hkey = std::ptr::null_mut();
        if RegCreateKeyW(HKEY_CURRENT_USER, subkey.as_ptr(), &mut hkey) == 0 {
            reg_set_sz(hkey, "DisplayName", &manifest.app_name);
            reg_set_sz(hkey, "DisplayVersion", &manifest.version);
            reg_set_sz(hkey, "Publisher", "Carmine Paolino");
            reg_set_sz(hkey, "InstallLocation", &install_dir.to_string_lossy());
            // The historical setup program's AppId value is the MSI's
            // upgrade-in-place contract; keep writing it under the same key.
            reg_set_sz(hkey, "Inno Setup: App Path", &install_dir.to_string_lossy());
            reg_set_sz(hkey, "DisplayIcon", &entry_exe.to_string_lossy());
            reg_set_sz(
                hkey,
                "UninstallString",
                &format!("\"{}\" --uninstall", uninstaller_exe.to_string_lossy()),
            );
            reg_set_sz(hkey, "URLInfoAbout", "https://github.com/Coobyk/wapfast");
            reg_set_dword(hkey, "NoModify", 1);
            reg_set_dword(hkey, "NoRepair", 1);
            let kb = (manifest.total_bytes / 1024).max(1) as u32;
            reg_set_dword(hkey, "EstimatedSize", kb);
            RegCloseKey(hkey);
        }
    }
}

fn delete_uninstall_registry(uninstall_key: &str) {
    let subkey = wide(&format!(
        r"Software\Microsoft\Windows\CurrentVersion\Uninstall\{uninstall_key}"
    ));
    unsafe {
        RegDeleteTreeW(HKEY_CURRENT_USER, subkey.as_ptr());
    }
}

fn copy_stub_as_uninstaller(exe_path: &Path, stub_len: u64, dest: &Path) -> std::io::Result<()> {
    let mut src = File::open(exe_path)?;
    let mut out = File::create(dest)?;
    let mut remaining = stub_len;
    let mut buf = [0u8; 65536];
    while remaining > 0 {
        let to_read = (remaining as usize).min(buf.len());
        let n = src.read(&mut buf[..to_read])?;
        if n == 0 {
            break;
        }
        out.write_all(&buf[..n])?;
        remaining -= n as u64;
    }
    out.flush()
}

fn fresh_sibling(install_dir: &Path, prefix: &str) -> Result<PathBuf, String> {
    let parent = install_dir
        .parent()
        .ok_or_else(|| format!("{} has no parent folder", install_dir.display()))?;
    for attempt in 0..100u32 {
        let candidate = parent.join(format!(".{prefix}-{}-{attempt}", std::process::id()));
        if !candidate.exists() {
            return Ok(candidate);
        }
    }
    Err(format!(
        "could not find a free temporary folder beside {}",
        install_dir.display()
    ))
}

fn looks_like_wapfast_install(install_dir: &Path) -> bool {
    if !install_dir.exists() {
        return true;
    }
    let empty = fs::read_dir(install_dir)
        .map(|mut entries| entries.next().is_none())
        .unwrap_or(false);
    if empty {
        return true;
    }
    [
        "wapfast.exe",
        "zapfast.exe",
        "fastsapp.exe",
        "wapfast-installer.txt",
        "unins000.exe",
        "unins000.dat",
    ]
    .iter()
    .any(|name| install_dir.join(name).exists())
}

fn paths_overlap(path: &Path, dir: &Path) -> bool {
    let canonical_path = path.canonicalize().unwrap_or_else(|_| path.to_path_buf());
    let canonical_dir = dir.canonicalize().unwrap_or_else(|_| dir.to_path_buf());
    canonical_path.starts_with(canonical_dir)
}

fn remove_dir_with_retries(path: &Path) -> std::io::Result<()> {
    for attempt in 0..10 {
        match fs::remove_dir_all(path) {
            Ok(()) => return Ok(()),
            Err(error) if attempt + 1 == 10 => return Err(error),
            Err(_) => thread::sleep(Duration::from_millis(200)),
        }
    }
    Ok(())
}

fn replace_install_dir(
    staging: &Path,
    install_dir: &Path,
    log_path: &Option<PathBuf>,
) -> Result<(), String> {
    if install_dir.exists() {
        let backup = fresh_sibling(install_dir, "wapfast-install-old")?;
        fs::rename(install_dir, &backup).map_err(|e| {
            format!(
                "Cannot move the existing installation aside. Quit WapFast, then try again: {e}"
            )
        })?;
        if let Err(error) = fs::rename(staging, install_dir) {
            return match fs::rename(&backup, install_dir) {
                Ok(()) => Err(format!(
                    "Cannot move the new installation into place; the previous one was restored: {error}"
                )),
                Err(rollback) => Err(format!(
                    "Cannot move the new installation into place ({error}), and restoring the previous one failed ({rollback}). The previous installation is in {}",
                    backup.display()
                )),
            };
        }
        if let Err(error) = remove_dir_with_retries(&backup) {
            append_log(
                log_path,
                &format!(
                    "warning: could not remove the previous installation copy {}: {error}",
                    backup.display()
                ),
            );
        }
    } else {
        fs::rename(staging, install_dir).map_err(|e| {
            format!(
                "Cannot move the new installation to {}: {e}",
                install_dir.display()
            )
        })?;
    }
    Ok(())
}

fn perform_install(state: &Arc<Mutex<SharedState>>, hwnd: Option<HWND>) -> Result<(), String> {
    let log_path = state.lock().unwrap().log_path.clone();
    append_log(&log_path, "WapFast setup started");
    let result = perform_install_inner(state, hwnd);
    match &result {
        Ok(()) => append_log(&log_path, "WapFast setup completed"),
        Err(error) => append_log(&log_path, &format!("WapFast setup failed: {error}")),
    }
    result
}

fn perform_install_inner(
    state: &Arc<Mutex<SharedState>>,
    hwnd: Option<HWND>,
) -> Result<(), String> {
    let (exe_path, bundle, install_dir, create_desktop, log_path) = {
        let s = state.lock().unwrap();
        let Some(bundle) = s.bundle.clone() else {
            return Err("Installer executable does not contain an embedded payload.".into());
        };
        (
            s.exe_path.clone(),
            bundle,
            s.install_dir.clone(),
            s.create_desktop_shortcut,
            s.log_path.clone(),
        )
    };

    let notify = |progress: f32, status: String| {
        if let Ok(mut s) = state.lock() {
            s.progress = progress;
            s.status = status;
        }
        if let Some(h) = hwnd {
            unsafe {
                PostMessageW(h, WM_APP_UPDATE, 0, 0);
            }
        }
    };

    notify(0.05, "Preparing installation directory…".into());
    append_log(
        &log_path,
        &format!("installing into {}", install_dir.display()),
    );
    if paths_overlap(&exe_path, &install_dir) {
        return Err(
            "The setup program is inside the installation folder. Move it elsewhere, then run it again."
                .into(),
        );
    }
    if !looks_like_wapfast_install(&install_dir) {
        return Err(format!(
            "{} is not empty and does not look like a WapFast installation. Choose an empty folder.",
            install_dir.display()
        ));
    }
    let parent = install_dir
        .parent()
        .ok_or_else(|| format!("{} has no parent folder", install_dir.display()))?;
    fs::create_dir_all(parent).map_err(|e| format!("Cannot create {}: {e}", parent.display()))?;
    let staging = fresh_sibling(&install_dir, "wapfast-install-new")?;

    let staged_install = (|| {
        let mut last_pct = 0usize;
        extract_bundle(&exe_path, &bundle, &staging, |done, total, rel| {
            let pct = (done * 100) / total.max(1);
            if pct != last_pct || done == total {
                last_pct = pct;
                let frac = 0.08 + 0.72 * (done as f32 / total.max(1) as f32);
                let short = Path::new(rel)
                    .file_name()
                    .map(|n| n.to_string_lossy().into_owned())
                    .unwrap_or_else(|| rel.to_string());
                notify(frac, format!("Extracting {short} ({pct}%)…"));
            }
        })
        .map_err(|e| format!("Extraction failed: {e}"))?;
        append_log(&log_path, "payload extracted");

        notify(0.83, "Installing uninstaller…".into());
        let uninstaller_exe = staging.join("Uninstall.exe");
        copy_stub_as_uninstaller(&exe_path, bundle.payload_offset, &uninstaller_exe)
            .map_err(|e| format!("Failed to write Uninstall.exe: {e}"))?;

        let meta = UninstallMeta {
            app_name: bundle.manifest.app_name.clone(),
            version: bundle.manifest.version.clone(),
            install_dir: install_dir.to_string_lossy().into_owned(),
            shortcut_name: bundle.manifest.shortcut_name.clone(),
            uninstall_key: bundle.manifest.uninstall_key.clone(),
        };
        let meta_json = serde_json::to_string_pretty(&meta).map_err(|e| e.to_string())?;
        fs::write(staging.join("uninstall-meta.json"), meta_json)
            .map_err(|e| format!("Failed to write uninstall metadata: {e}"))?;

        notify(0.89, "Replacing the previous installation…".into());
        replace_install_dir(&staging, &install_dir, &log_path)?;
        append_log(&log_path, "program files replaced");
        Ok::<(), String>(())
    })();
    if let Err(error) = staged_install {
        let _ = fs::remove_dir_all(&staging);
        return Err(error);
    }

    notify(0.93, "Creating shortcuts…".into());
    let entry_exe = install_dir.join(&bundle.manifest.entry_exe);
    let uninstaller_exe = install_dir.join("Uninstall.exe");
    if let Some(sm_dir) = start_menu_dir() {
        if let Err(error) = create_shortcut(
            &sm_dir.join(format!("{}.lnk", bundle.manifest.shortcut_name)),
            &entry_exe,
            &install_dir,
            "WhatsApp desktop client",
        ) {
            append_log(
                &log_path,
                &format!("warning: could not create the Start menu shortcut: {error}"),
            );
        }
        let _ = fs::remove_file(sm_dir.join("FastsApp.lnk"));
    }
    if create_desktop
        && let Some(desk_lnk) = desktop_shortcut_path(&bundle.manifest.shortcut_name)
        && let Err(error) = create_shortcut(
            &desk_lnk,
            &entry_exe,
            &install_dir,
            "WhatsApp desktop client",
        )
    {
        append_log(
            &log_path,
            &format!("warning: could not create the desktop shortcut: {error}"),
        );
    }
    if let Some(desk_lnk) = desktop_shortcut_path("FastsApp") {
        let _ = fs::remove_file(desk_lnk);
    }

    notify(0.97, "Registering in Windows Installed Apps…".into());
    write_uninstall_registry(&bundle.manifest, &install_dir, &entry_exe, &uninstaller_exe);

    notify(
        1.0,
        format!(
            "{} v{} is ready!",
            bundle.manifest.app_name, bundle.manifest.version
        ),
    );
    Ok(())
}

fn perform_uninstall(state: &Arc<Mutex<SharedState>>, hwnd: Option<HWND>) -> Result<(), String> {
    let (install_dir, shortcut_name, uninstall_key) = {
        let s = state.lock().unwrap();
        (
            s.install_dir.clone(),
            s.shortcut_name.clone(),
            s.uninstall_key.clone(),
        )
    };

    let notify = |progress: f32, status: String| {
        if let Ok(mut s) = state.lock() {
            s.progress = progress;
            s.status = status;
        }
        if let Some(h) = hwnd {
            unsafe {
                PostMessageW(h, WM_APP_UPDATE, 0, 0);
            }
        }
    };

    notify(0.25, "Removing shortcuts…".into());
    if let Some(sm_dir) = start_menu_dir() {
        let _ = fs::remove_file(sm_dir.join(format!("{shortcut_name}.lnk")));
        let _ = fs::remove_file(sm_dir.join("FastsApp.lnk"));
    }
    if let Some(desk_lnk) = desktop_shortcut_path(&shortcut_name) {
        let _ = fs::remove_file(desk_lnk);
    }
    if let Some(desk_lnk) = desktop_shortcut_path("FastsApp") {
        let _ = fs::remove_file(desk_lnk);
    }

    notify(0.55, "Removing Windows registry entries…".into());
    delete_uninstall_registry(&uninstall_key);

    notify(0.80, "Scheduling installation folder cleanup…".into());
    let pid = std::process::id();
    let script = format!(
        "Wait-Process -Id {pid} -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 400; Remove-Item -LiteralPath '{}' -Recurse -Force -ErrorAction SilentlyContinue",
        escape_ps(&install_dir.to_string_lossy())
    );
    let _ = Command::new("powershell.exe")
        .args([
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-Command",
            &script,
        ])
        .creation_flags(CREATE_NO_WINDOW)
        .spawn();

    notify(1.0, "Uninstall complete.".into());
    Ok(())
}

fn launch_installed_app(state: &SharedState) {
    let target = state.install_dir.join(&state.entry_exe);
    let _ = Command::new(target).current_dir(&state.install_dir).spawn();
}

fn point_in_rect(pt: POINT, r: RECT) -> bool {
    pt.x >= r.left && pt.x <= r.right && pt.y >= r.top && pt.y <= r.bottom
}

// ── Anti-aliased GDI+ Fluent drawing helpers ─────────────────────────────

unsafe fn create_rounded_path(x: f32, y: f32, w: f32, h: f32, r: f32) -> *mut c_void {
    unsafe {
        let mut path = std::ptr::null_mut();
        GdipCreatePath(0, &mut path);
        let d = (r * 2.0).min(w).min(h).max(1.0);
        GdipAddPathArc(path, x, y, d, d, 180.0, 90.0);
        GdipAddPathArc(path, x + w - d, y, d, d, 270.0, 90.0);
        GdipAddPathArc(path, x + w - d, y + h - d, d, d, 0.0, 90.0);
        GdipAddPathArc(path, x, y + h - d, d, d, 90.0, 90.0);
        GdipClosePathFigure(path);
        path
    }
}

unsafe fn gp_fill_round_rect(g: *mut c_void, r: RECT, radius: f32, fill: u32, border: Option<u32>) {
    let x = r.left as f32 + 0.5;
    let y = r.top as f32 + 0.5;
    let w = (r.right - r.left) as f32 - 1.0;
    let h = (r.bottom - r.top) as f32 - 1.0;
    if w <= 0.0 || h <= 0.0 {
        return;
    }
    unsafe {
        let path = create_rounded_path(x, y, w, h, radius);
        let mut brush = std::ptr::null_mut();
        GdipCreateSolidFill(fill, &mut brush);
        GdipFillPath(g, brush, path);
        GdipDeleteBrush(brush);

        if let Some(bc) = border {
            let mut pen = std::ptr::null_mut();
            GdipCreatePen1(bc, 1.0, UNIT_PIXEL, &mut pen);
            GdipDrawPath(g, pen, path);
            GdipDeletePen(pen);
        }
        GdipDeletePath(path);
    }
}

unsafe fn gp_make_font(family_name: &str, size_px: f32, bold: bool) -> (*mut c_void, *mut c_void) {
    unsafe {
        let mut fam = std::ptr::null_mut();
        let wname = wide(family_name);
        if GdipCreateFontFamilyFromName(wname.as_ptr(), std::ptr::null_mut(), &mut fam) != 0 {
            let fallback = wide("Segoe UI");
            GdipCreateFontFamilyFromName(fallback.as_ptr(), std::ptr::null_mut(), &mut fam);
        }
        let mut font = std::ptr::null_mut();
        GdipCreateFont(
            fam,
            size_px,
            if bold { FONT_BOLD } else { FONT_REGULAR },
            UNIT_PIXEL,
            &mut font,
        );
        (fam, font)
    }
}

#[allow(clippy::too_many_arguments)]
unsafe fn gp_draw_text(
    g: *mut c_void,
    text: &str,
    r: RECT,
    color: u32,
    font: *mut c_void,
    align: i32,
    line_align: i32,
    wrap: bool,
) {
    let mut w = wide(text);
    w.pop();
    let rf = RectF {
        x: r.left as f32,
        y: r.top as f32,
        width: (r.right - r.left).max(1) as f32,
        height: (r.bottom - r.top).max(1) as f32,
    };
    unsafe {
        let mut fmt = std::ptr::null_mut();
        GdipCreateStringFormat(if wrap { 0 } else { FORMAT_NO_WRAP }, 0, &mut fmt);
        GdipSetStringFormatAlign(fmt, align);
        GdipSetStringFormatLineAlign(fmt, line_align);
        if !wrap {
            GdipSetStringFormatTrimming(fmt, TRIM_ELLIPSIS_CHAR);
        }
        let mut brush = std::ptr::null_mut();
        GdipCreateSolidFill(color, &mut brush);
        GdipDrawString(g, w.as_ptr(), w.len() as i32, font, &rf, fmt, brush);
        GdipDeleteBrush(brush);
        GdipDeleteStringFormat(fmt);
    }
}

#[allow(clippy::too_many_arguments)]
unsafe fn gp_draw_checkbox(
    g: *mut c_void,
    row: RECT,
    box_sz: i32,
    radius: f32,
    checked: bool,
    hovered: bool,
    label: &str,
    accent: u32,
    accent_hover: u32,
    accent_fg: u32,
    unchecked_bg: u32,
    unchecked_border: u32,
    text_color: u32,
    font: *mut c_void,
    scale: f32,
) {
    let top = row.top + ((row.bottom - row.top) - box_sz) / 2;
    let bx = RECT {
        left: row.left,
        top,
        right: row.left + box_sz,
        bottom: top + box_sz,
    };
    unsafe {
        if checked {
            gp_fill_round_rect(
                g,
                bx,
                radius,
                if hovered { accent_hover } else { accent },
                None,
            );
            let mut pen = std::ptr::null_mut();
            GdipCreatePen1(accent_fg, (1.8 * scale).max(1.5), UNIT_PIXEL, &mut pen);
            GdipSetPenStartCap(pen, LINE_CAP_ROUND);
            GdipSetPenEndCap(pen, LINE_CAP_ROUND);
            GdipSetPenLineJoin(pen, LINE_JOIN_ROUND);
            let x0 = bx.left as f32 + box_sz as f32 * 0.25;
            let y0 = bx.top as f32 + box_sz as f32 * 0.52;
            let x1 = bx.left as f32 + box_sz as f32 * 0.43;
            let y1 = bx.top as f32 + box_sz as f32 * 0.70;
            let x2 = bx.left as f32 + box_sz as f32 * 0.76;
            let y2 = bx.top as f32 + box_sz as f32 * 0.31;
            GdipDrawLine(g, pen, x0, y0, x1, y1);
            GdipDrawLine(g, pen, x1, y1, x2, y2);
            GdipDeletePen(pen);
        } else {
            gp_fill_round_rect(
                g,
                bx,
                radius,
                unchecked_bg,
                Some(if hovered { accent } else { unchecked_border }),
            );
        }
        gp_draw_text(
            g,
            label,
            RECT {
                left: bx.right + (10.0 * scale).round() as i32,
                top: row.top,
                right: row.right,
                bottom: row.bottom,
            },
            text_color,
            font,
            ALIGN_NEAR,
            ALIGN_CENTER,
            false,
        );
    }
}

unsafe fn paint_window(hwnd: HWND, data: &mut WindowData) {
    unsafe {
        let mut ps: PAINTSTRUCT = std::mem::zeroed();
        let hdc = BeginPaint(hwnd, &mut ps);
        let mut client: RECT = std::mem::zeroed();
        GetClientRect(hwnd, &mut client);
        let w = (client.right - client.left).max(1);
        let h = (client.bottom - client.top).max(1);

        let dpi = GetDpiForWindow(hwnd).max(96) as f32;
        let scale = dpi / 96.0;
        let sc = |px: i32| -> i32 { ((px as f32) * scale).round() as i32 };

        // 32-bit top-down ARGB DIB so transparent pixels reveal real Windows 11 Mica backdrop!
        let bmi = BITMAPINFO {
            bmiHeader: BITMAPINFOHEADER {
                biSize: std::mem::size_of::<BITMAPINFOHEADER>() as u32,
                biWidth: w,
                biHeight: -h,
                biPlanes: 1,
                biBitCount: 32,
                biCompression: BI_RGB,
                biSizeImage: 0,
                biXPelsPerMeter: 0,
                biYPelsPerMeter: 0,
                biClrUsed: 0,
                biClrImportant: 0,
            },
            bmiColors: [std::mem::zeroed()],
        };
        let mut bits: *mut c_void = std::ptr::null_mut();
        let mem_dc = CreateCompatibleDC(hdc);
        let dib = CreateDIBSection(
            mem_dc,
            &bmi,
            DIB_RGB_COLORS,
            &mut bits,
            std::ptr::null_mut(),
            0,
        );
        let old_bmp = SelectObject(mem_dc, dib as _);

        let mut g = std::ptr::null_mut();
        GdipCreateFromHDC(mem_dc as _, &mut g);
        GdipSetSmoothingMode(g, SMOOTHING_MODE_ANTIALIAS);
        GdipSetPixelOffsetMode(g, PIXEL_OFFSET_HIGH_QUALITY);
        GdipSetTextRenderingHint(g, TEXT_HINT_ANTIALIAS_GRIDFIT);

        // Exact WinUI 3 Fluent Design System tokens (Dark & Light)
        let (
            bg_clear,
            card_fill,
            card_border,
            divider_col,
            text_primary,
            text_secondary,
            accent,
            accent_hover,
            accent_press,
            accent_fg,
            sec_fill,
            sec_hover,
            sec_border,
            check_bg,
            check_border,
            track_fill,
            success,
            danger,
            danger_fg,
        ) = if data.dark {
            (
                if data.mica {
                    argb(0, 0, 0, 0)
                } else {
                    argb(255, 32, 32, 32)
                },
                argb(220, 43, 43, 43),    // CardBackgroundFillColorDefaultBrush
                argb(255, 62, 62, 62),    // CardStrokeColorDefaultBrush
                argb(255, 56, 56, 56),    // DividerStrokeColorDefaultBrush
                argb(255, 255, 255, 255), // TextFillColorPrimaryBrush
                argb(200, 255, 255, 255), // TextFillColorSecondaryBrush
                argb(255, 96, 205, 255),  // WinUI 3 Dark AccentFillColorDefaultBrush (#60CDFF)
                argb(255, 88, 192, 240),  // AccentFillColorSecondaryBrush
                argb(255, 78, 174, 219),  // AccentFillColorTertiaryBrush
                argb(255, 0, 0, 0),       // TextOnAccentFillColorPrimaryBrush (BLACK!)
                argb(230, 52, 52, 52),    // ControlFillColorDefaultBrush
                argb(240, 62, 62, 62),    // ControlFillColorSecondaryBrush
                argb(255, 74, 74, 74),    // ControlStrokeColorDefaultBrush
                argb(180, 32, 32, 32),    // Unchecked checkbox fill
                argb(150, 255, 255, 255), // ControlStrongStrokeColorDefaultBrush
                argb(255, 58, 58, 58),    // ProgressBar track
                argb(255, 108, 203, 95),  // SystemFillColorSuccessBrush
                argb(255, 255, 153, 164), // SystemFillColorCriticalBrush
                argb(255, 0, 0, 0),
            )
        } else {
            (
                if data.mica {
                    argb(0, 0, 0, 0)
                } else {
                    argb(255, 243, 243, 243)
                },
                argb(235, 255, 255, 255),
                argb(255, 229, 229, 229),
                argb(255, 226, 226, 226),
                argb(255, 24, 24, 24),
                argb(165, 0, 0, 0),
                argb(255, 0, 95, 184), // WinUI 3 Light AccentFillColorDefaultBrush (#005FB8)
                argb(255, 24, 111, 193),
                argb(255, 49, 128, 202),
                argb(255, 255, 255, 255),
                argb(240, 251, 251, 251),
                argb(245, 244, 244, 244),
                argb(255, 214, 214, 214),
                argb(240, 255, 255, 255),
                argb(140, 0, 0, 0),
                argb(255, 222, 222, 222),
                argb(255, 15, 123, 15),
                argb(255, 196, 43, 28),
                argb(255, 255, 255, 255),
            )
        };

        GdipGraphicsClear(g, bg_clear);

        let (fam_disp, f_title) = gp_make_font("Segoe UI Variable Display", 20.0 * scale, true);
        let (fam_txt, f_body) = gp_make_font("Segoe UI Variable Text", 14.0 * scale, false);
        let (fam_sub, f_sub) = gp_make_font("Segoe UI Variable Text", 12.5 * scale, false);
        let (fam_btn, f_btn) = gp_make_font("Segoe UI Variable Text", 14.0 * scale, false);

        let pad = sc(24);
        let state = data.state.lock().unwrap().clone_ui();

        // Embedded crisp WapFast icon via GDI+ BitmapFromHICON (preserves alpha!)
        let icon_sz = sc(44);
        let hinst = GetModuleHandleW(std::ptr::null());
        let hicon = LoadImageW(
            hinst,
            std::ptr::without_provenance::<u16>(1),
            IMAGE_ICON,
            icon_sz,
            icon_sz,
            LR_DEFAULTCOLOR,
        );
        if !hicon.is_null() {
            let mut bmp = std::ptr::null_mut();
            if GdipCreateBitmapFromHICON(hicon as _, &mut bmp) == 0 && !bmp.is_null() {
                GdipDrawImageRectI(g, bmp, pad, sc(20), icon_sz, icon_sz);
                GdipDisposeImage(bmp);
            }
            DestroyIcon(hicon as _);
        }

        // Title + subtitle cleanly aligned to the 44px icon
        let title_x = pad + icon_sz + sc(14);
        let title_text = match (state.mode, state.phase) {
            (Mode::Install, Phase::Done) => format!("{} installed", state.app_name),
            (Mode::Install, _) => format!("Install {}", state.app_name),
            (Mode::Uninstall, Phase::Done) => format!("{} removed", state.app_name),
            (Mode::Uninstall, _) => format!("Uninstall {}", state.app_name),
        };
        gp_draw_text(
            g,
            &title_text,
            RECT {
                left: title_x,
                top: sc(18),
                right: w - pad,
                bottom: sc(44),
            },
            text_primary,
            f_title,
            ALIGN_NEAR,
            ALIGN_CENTER,
            false,
        );

        let subtitle = format!("v{} · WhatsApp desktop client", state.version);
        gp_draw_text(
            g,
            &subtitle,
            RECT {
                left: title_x,
                top: sc(44),
                right: w - pad,
                bottom: sc(64),
            },
            text_secondary,
            f_sub,
            ALIGN_NEAR,
            ALIGN_CENTER,
            false,
        );

        // Fluent Settings Card (8px radius)
        let card_rect = RECT {
            left: pad,
            top: sc(86),
            right: w - pad,
            bottom: sc(154),
        };
        gp_fill_round_rect(g, card_rect, 8.0 * scale, card_fill, Some(card_border));
        gp_draw_text(
            g,
            if state.mode == Mode::Install {
                "Install location"
            } else {
                "Installed folder"
            },
            RECT {
                left: card_rect.left + sc(16),
                top: card_rect.top + sc(12),
                right: card_rect.right - sc(16),
                bottom: card_rect.top + sc(30),
            },
            text_secondary,
            f_sub,
            ALIGN_NEAR,
            ALIGN_CENTER,
            false,
        );
        gp_draw_text(
            g,
            &state.install_dir.to_string_lossy(),
            RECT {
                left: card_rect.left + sc(16),
                top: card_rect.top + sc(32),
                right: card_rect.right - sc(16),
                bottom: card_rect.bottom - sc(10),
            },
            text_primary,
            f_body,
            ALIGN_NEAR,
            ALIGN_CENTER,
            false,
        );

        data.desktop_rect = RECT {
            left: 0,
            top: 0,
            right: 0,
            bottom: 0,
        };
        data.launch_rect = RECT {
            left: 0,
            top: 0,
            right: 0,
            bottom: 0,
        };
        data.primary_rect = RECT {
            left: 0,
            top: 0,
            right: 0,
            bottom: 0,
        };
        data.secondary_rect = RECT {
            left: 0,
            top: 0,
            right: 0,
            bottom: 0,
        };

        // Middle options / progress / completion area
        match state.phase {
            Phase::Ready if state.mode == Mode::Install => {
                let row1 = RECT {
                    left: pad,
                    top: sc(174),
                    right: w - pad,
                    bottom: sc(206),
                };
                let row2 = RECT {
                    left: pad,
                    top: sc(210),
                    right: w - pad,
                    bottom: sc(242),
                };
                data.desktop_rect = row1;
                data.launch_rect = row2;

                gp_draw_checkbox(
                    g,
                    row1,
                    sc(20),
                    4.0 * scale,
                    state.create_desktop_shortcut,
                    data.hover == HitZone::DesktopCheck,
                    "Create a desktop shortcut",
                    accent,
                    accent_hover,
                    accent_fg,
                    check_bg,
                    check_border,
                    text_primary,
                    f_body,
                    scale,
                );
                gp_draw_checkbox(
                    g,
                    row2,
                    sc(20),
                    4.0 * scale,
                    state.launch_after,
                    data.hover == HitZone::LaunchCheck,
                    &format!("Launch {} after installation", state.app_name),
                    accent,
                    accent_hover,
                    accent_fg,
                    check_bg,
                    check_border,
                    text_primary,
                    f_body,
                    scale,
                );
            }
            Phase::Ready => {
                gp_draw_text(
                    g,
                    "This removes the application files and shortcuts. Your WhatsApp account data is never affected.",
                    RECT {
                        left: pad,
                        top: sc(176),
                        right: w - pad,
                        bottom: sc(240),
                    },
                    text_secondary,
                    f_body,
                    ALIGN_NEAR,
                    ALIGN_NEAR,
                    true,
                );
            }
            Phase::Working => {
                gp_draw_text(
                    g,
                    &state.status,
                    RECT {
                        left: pad,
                        top: sc(182),
                        right: w - pad,
                        bottom: sc(206),
                    },
                    text_primary,
                    f_body,
                    ALIGN_NEAR,
                    ALIGN_CENTER,
                    false,
                );
                // WinUI 3 thin 4px pill ProgressBar
                let track = RECT {
                    left: pad,
                    top: sc(216),
                    right: w - pad,
                    bottom: sc(222),
                };
                gp_fill_round_rect(g, track, 3.0 * scale, track_fill, None);
                let fill_w =
                    (((track.right - track.left) as f32) * state.progress.clamp(0.03, 1.0)) as i32;
                let fill_r = RECT {
                    left: track.left,
                    top: track.top,
                    right: (track.left + fill_w).min(track.right),
                    bottom: track.bottom,
                };
                gp_fill_round_rect(g, fill_r, 3.0 * scale, accent, None);
            }
            Phase::Done => {
                let badge = RECT {
                    left: pad,
                    top: sc(178),
                    right: w - pad,
                    bottom: sc(230),
                };
                gp_fill_round_rect(g, badge, 8.0 * scale, card_fill, Some(success));
                gp_draw_text(
                    g,
                    &state.status,
                    RECT {
                        left: badge.left + sc(16),
                        top: badge.top,
                        right: badge.right - sc(16),
                        bottom: badge.bottom,
                    },
                    success,
                    f_body,
                    ALIGN_NEAR,
                    ALIGN_CENTER,
                    false,
                );
            }
            Phase::Failed => {
                let badge = RECT {
                    left: pad,
                    top: sc(172),
                    right: w - pad,
                    bottom: sc(244),
                };
                gp_fill_round_rect(g, badge, 8.0 * scale, card_fill, Some(danger));
                gp_draw_text(
                    g,
                    state.error.as_deref().unwrap_or("Operation failed."),
                    RECT {
                        left: badge.left + sc(14),
                        top: badge.top + sc(10),
                        right: badge.right - sc(14),
                        bottom: badge.bottom - sc(10),
                    },
                    danger,
                    f_sub,
                    ALIGN_NEAR,
                    ALIGN_NEAR,
                    true,
                );
            }
        }

        // WinUI 3 ContentDialog-style footer divider
        let divider_y = (h - sc(72)) as f32;
        let mut div_pen = std::ptr::null_mut();
        GdipCreatePen1(divider_col, 1.0, UNIT_PIXEL, &mut div_pen);
        GdipDrawLine(g, div_pen, 0.0, divider_y, w as f32, divider_y);
        GdipDeletePen(div_pen);

        // WinUI 3 standard 32px buttons with 4px corner radius
        let btn_h = sc(32);
        let btn_y = h - sc(20) - btn_h;
        let btn_r = 4.0 * scale;
        let gap = sc(8);

        match state.phase {
            Phase::Ready => {
                let primary = RECT {
                    left: w - pad - sc(120),
                    top: btn_y,
                    right: w - pad,
                    bottom: btn_y + btn_h,
                };
                let secondary = RECT {
                    left: primary.left - gap - sc(92),
                    top: btn_y,
                    right: primary.left - gap,
                    bottom: btn_y + btn_h,
                };
                data.primary_rect = primary;
                data.secondary_rect = secondary;

                let (p_col, p_fg) = if state.mode == Mode::Uninstall {
                    (danger, danger_fg)
                } else if data.pressed == HitZone::PrimaryBtn {
                    (accent_press, accent_fg)
                } else if data.hover == HitZone::PrimaryBtn {
                    (accent_hover, accent_fg)
                } else {
                    (accent, accent_fg)
                };
                gp_fill_round_rect(g, primary, btn_r, p_col, None);
                gp_draw_text(
                    g,
                    if state.mode == Mode::Install {
                        "Install"
                    } else {
                        "Uninstall"
                    },
                    primary,
                    p_fg,
                    f_btn,
                    ALIGN_CENTER,
                    ALIGN_CENTER,
                    false,
                );

                let s_col = if data.hover == HitZone::SecondaryBtn {
                    sec_hover
                } else {
                    sec_fill
                };
                gp_fill_round_rect(g, secondary, btn_r, s_col, Some(sec_border));
                gp_draw_text(
                    g,
                    "Cancel",
                    secondary,
                    text_primary,
                    f_btn,
                    ALIGN_CENTER,
                    ALIGN_CENTER,
                    false,
                );
            }
            Phase::Done => {
                if state.mode == Mode::Install {
                    let primary = RECT {
                        left: w - pad - sc(136),
                        top: btn_y,
                        right: w - pad,
                        bottom: btn_y + btn_h,
                    };
                    let secondary = RECT {
                        left: primary.left - gap - sc(92),
                        top: btn_y,
                        right: primary.left - gap,
                        bottom: btn_y + btn_h,
                    };
                    data.primary_rect = primary;
                    data.secondary_rect = secondary;

                    let p_col = if data.pressed == HitZone::PrimaryBtn {
                        accent_press
                    } else if data.hover == HitZone::PrimaryBtn {
                        accent_hover
                    } else {
                        accent
                    };
                    gp_fill_round_rect(g, primary, btn_r, p_col, None);
                    gp_draw_text(
                        g,
                        "Launch WapFast",
                        primary,
                        accent_fg,
                        f_btn,
                        ALIGN_CENTER,
                        ALIGN_CENTER,
                        false,
                    );

                    let s_col = if data.hover == HitZone::SecondaryBtn {
                        sec_hover
                    } else {
                        sec_fill
                    };
                    gp_fill_round_rect(g, secondary, btn_r, s_col, Some(sec_border));
                    gp_draw_text(
                        g,
                        "Close",
                        secondary,
                        text_primary,
                        f_btn,
                        ALIGN_CENTER,
                        ALIGN_CENTER,
                        false,
                    );
                } else {
                    let primary = RECT {
                        left: w - pad - sc(104),
                        top: btn_y,
                        right: w - pad,
                        bottom: btn_y + btn_h,
                    };
                    data.primary_rect = primary;
                    let p_col = if data.hover == HitZone::PrimaryBtn {
                        accent_hover
                    } else {
                        accent
                    };
                    gp_fill_round_rect(g, primary, btn_r, p_col, None);
                    gp_draw_text(
                        g,
                        "Close",
                        primary,
                        accent_fg,
                        f_btn,
                        ALIGN_CENTER,
                        ALIGN_CENTER,
                        false,
                    );
                }
            }
            Phase::Failed => {
                let secondary = RECT {
                    left: w - pad - sc(104),
                    top: btn_y,
                    right: w - pad,
                    bottom: btn_y + btn_h,
                };
                data.secondary_rect = secondary;
                let s_col = if data.hover == HitZone::SecondaryBtn {
                    sec_hover
                } else {
                    sec_fill
                };
                gp_fill_round_rect(g, secondary, btn_r, s_col, Some(sec_border));
                gp_draw_text(
                    g,
                    "Close",
                    secondary,
                    text_primary,
                    f_btn,
                    ALIGN_CENTER,
                    ALIGN_CENTER,
                    false,
                );
            }
            Phase::Working => {}
        }

        GdipDeleteFont(f_title);
        GdipDeleteFontFamily(fam_disp);
        GdipDeleteFont(f_body);
        GdipDeleteFontFamily(fam_txt);
        GdipDeleteFont(f_sub);
        GdipDeleteFontFamily(fam_sub);
        GdipDeleteFont(f_btn);
        GdipDeleteFontFamily(fam_btn);
        GdipDeleteGraphics(g);

        BitBlt(hdc, 0, 0, w, h, mem_dc, 0, 0, SRCCOPY);
        SelectObject(mem_dc, old_bmp);
        DeleteObject(dib as _);
        DeleteDC(mem_dc);
        EndPaint(hwnd, &ps);
    }
}

impl SharedState {
    fn clone_ui(&self) -> Self {
        Self {
            mode: self.mode,
            phase: self.phase,
            app_name: self.app_name.clone(),
            version: self.version.clone(),
            install_dir: self.install_dir.clone(),
            entry_exe: self.entry_exe.clone(),
            shortcut_name: self.shortcut_name.clone(),
            uninstall_key: self.uninstall_key.clone(),
            create_desktop_shortcut: self.create_desktop_shortcut,
            launch_after: self.launch_after,
            progress: self.progress,
            status: self.status.clone(),
            error: self.error.clone(),
            bundle: None,
            exe_path: self.exe_path.clone(),
            log_path: self.log_path.clone(),
        }
    }
}

fn hit_test(data: &WindowData, lparam: LPARAM) -> HitZone {
    let pt = POINT {
        x: (lparam & 0xffff) as i16 as i32,
        y: ((lparam >> 16) & 0xffff) as i16 as i32,
    };
    if point_in_rect(pt, data.primary_rect) {
        HitZone::PrimaryBtn
    } else if point_in_rect(pt, data.secondary_rect) {
        HitZone::SecondaryBtn
    } else if point_in_rect(pt, data.desktop_rect) {
        HitZone::DesktopCheck
    } else if point_in_rect(pt, data.launch_rect) {
        HitZone::LaunchCheck
    } else {
        HitZone::None
    }
}

fn start_background_work(hwnd: HWND, state: Arc<Mutex<SharedState>>) {
    {
        let mut s = state.lock().unwrap();
        s.phase = Phase::Working;
        s.progress = 0.05;
        s.status = if s.mode == Mode::Install {
            "Starting installation…".into()
        } else {
            "Starting uninstall…".into()
        };
    }
    unsafe {
        InvalidateRect(hwnd, std::ptr::null(), 0);
    }

    let hwnd_raw = hwnd as usize;
    std::thread::spawn(move || {
        let hwnd = hwnd_raw as HWND;
        let mode = state.lock().unwrap().mode;
        let res = match mode {
            Mode::Install => perform_install(&state, Some(hwnd)),
            Mode::Uninstall => perform_uninstall(&state, Some(hwnd)),
        };
        let auto_launch = {
            let mut s = state.lock().unwrap();
            match res {
                Ok(()) => {
                    s.phase = Phase::Done;
                    s.progress = 1.0;
                    s.mode == Mode::Install && s.launch_after
                }
                Err(e) => {
                    s.phase = Phase::Failed;
                    s.error = Some(e);
                    false
                }
            }
        };
        unsafe {
            PostMessageW(hwnd, WM_APP_UPDATE, if auto_launch { 1 } else { 0 }, 0);
        }
    });
}

unsafe extern "system" fn wnd_proc(
    hwnd: HWND,
    msg: u32,
    wparam: WPARAM,
    lparam: LPARAM,
) -> LRESULT {
    unsafe {
        let ptr = GetWindowLongPtrW(hwnd, GWLP_USERDATA) as *mut WindowData;
        if ptr.is_null() {
            return DefWindowProcW(hwnd, msg, wparam, lparam);
        }
        let data = &mut *ptr;

        match msg {
            WM_ERASEBKGND => 1,
            WM_PAINT => {
                paint_window(hwnd, data);
                0
            }
            WM_MOUSEMOVE => {
                let hit = hit_test(data, lparam);
                if hit != data.hover {
                    data.hover = hit;
                    InvalidateRect(hwnd, std::ptr::null(), 0);
                }
                let cursor = if hit != HitZone::None {
                    IDC_HAND
                } else {
                    IDC_ARROW
                };
                SetCursor(LoadCursorW(std::ptr::null_mut(), cursor));
                0
            }
            WM_LBUTTONDOWN => {
                data.pressed = hit_test(data, lparam);
                if data.pressed != HitZone::None {
                    InvalidateRect(hwnd, std::ptr::null(), 0);
                }
                0
            }
            WM_LBUTTONUP => {
                let released = hit_test(data, lparam);
                let clicked = if released == data.pressed {
                    released
                } else {
                    HitZone::None
                };
                data.pressed = HitZone::None;
                match clicked {
                    HitZone::DesktopCheck => {
                        let mut s = data.state.lock().unwrap();
                        s.create_desktop_shortcut = !s.create_desktop_shortcut;
                        InvalidateRect(hwnd, std::ptr::null(), 0);
                    }
                    HitZone::LaunchCheck => {
                        let mut s = data.state.lock().unwrap();
                        s.launch_after = !s.launch_after;
                        InvalidateRect(hwnd, std::ptr::null(), 0);
                    }
                    HitZone::PrimaryBtn => {
                        let (phase, mode) = {
                            let s = data.state.lock().unwrap();
                            (s.phase, s.mode)
                        };
                        match phase {
                            Phase::Ready => start_background_work(hwnd, data.state.clone()),
                            Phase::Done => {
                                if mode == Mode::Install {
                                    let s = data.state.lock().unwrap();
                                    launch_installed_app(&s);
                                }
                                PostQuitMessage(0);
                            }
                            _ => {}
                        }
                    }
                    HitZone::SecondaryBtn => {
                        PostQuitMessage(0);
                    }
                    HitZone::None => {
                        InvalidateRect(hwnd, std::ptr::null(), 0);
                    }
                }
                0
            }
            WM_APP_UPDATE => {
                InvalidateRect(hwnd, std::ptr::null(), 0);
                if wparam == 1 {
                    let s = data.state.lock().unwrap();
                    launch_installed_app(&s);
                    PostQuitMessage(0);
                }
                0
            }
            WM_DESTROY => {
                PostQuitMessage(0);
                0
            }
            _ => DefWindowProcW(hwnd, msg, wparam, lparam),
        }
    }
}

fn show_error(msg: &str) {
    let title = wide("WapFast Setup");
    let body = wide(msg);
    unsafe {
        MessageBoxW(
            std::ptr::null_mut(),
            body.as_ptr(),
            title.as_ptr(),
            MB_OK | MB_ICONERROR,
        );
    }
}

fn main() {
    let args: Vec<String> = std::env::args().skip(1).collect();
    let options = parse_setup_options(&args);
    let silent = options.silent;
    let uninstall_flag = args.iter().any(|a| a.eq_ignore_ascii_case("--uninstall"));

    let exe_path = match std::env::current_exe() {
        Ok(p) => p,
        Err(e) => {
            if !silent {
                show_error(&format!("Cannot locate setup executable: {e}"));
            }
            std::process::exit(1);
        }
    };

    let exe_is_uninstaller = exe_path
        .file_name()
        .and_then(|n| n.to_str())
        .is_some_and(|n| n.eq_ignore_ascii_case("Uninstall.exe"));

    let state = if uninstall_flag || exe_is_uninstaller {
        let dir = exe_path
            .parent()
            .map(Path::to_path_buf)
            .unwrap_or_else(|| default_install_dir("WapFast"));
        let meta: UninstallMeta = fs::read_to_string(dir.join("uninstall-meta.json"))
            .ok()
            .and_then(|s| serde_json::from_str(&s).ok())
            .unwrap_or_else(|| UninstallMeta {
                app_name: "WapFast".into(),
                version: env!("CARGO_PKG_VERSION").into(),
                install_dir: dir.to_string_lossy().into_owned(),
                shortcut_name: "WapFast".into(),
                uninstall_key: LEGACY_UNINSTALL_KEY.into(),
            });
        Arc::new(Mutex::new(SharedState {
            mode: Mode::Uninstall,
            phase: Phase::Ready,
            app_name: meta.app_name,
            version: meta.version,
            install_dir: PathBuf::from(meta.install_dir),
            entry_exe: String::new(),
            shortcut_name: meta.shortcut_name,
            uninstall_key: meta.uninstall_key,
            create_desktop_shortcut: false,
            launch_after: false,
            progress: 0.0,
            status: String::new(),
            error: None,
            bundle: None,
            exe_path,
            log_path: options.log_path.clone(),
        }))
    } else {
        let bundle = match read_attached_bundle(&exe_path) {
            Ok(Some(b)) => b,
            Ok(None) => {
                if !silent {
                    show_error("This installer does not contain an embedded payload.");
                }
                std::process::exit(1);
            }
            Err(e) => {
                if !silent {
                    show_error(&format!("Failed to read installer payload: {e}"));
                }
                std::process::exit(1);
            }
        };
        let install_dir = options
            .install_dir
            .clone()
            .or_else(|| existing_install_dir(&bundle.manifest.uninstall_key))
            .unwrap_or_else(|| default_install_dir(&bundle.manifest.install_dir_name));
        let desktop_exists =
            desktop_shortcut_path(&bundle.manifest.shortcut_name).is_some_and(|path| path.exists());
        let create_desktop_shortcut = options.desktop_shortcut.unwrap_or(desktop_exists);
        Arc::new(Mutex::new(SharedState {
            mode: Mode::Install,
            phase: Phase::Ready,
            app_name: bundle.manifest.app_name.clone(),
            version: bundle.manifest.version.clone(),
            install_dir,
            entry_exe: bundle.manifest.entry_exe.clone(),
            shortcut_name: bundle.manifest.shortcut_name.clone(),
            uninstall_key: bundle.manifest.uninstall_key.clone(),
            create_desktop_shortcut,
            launch_after: true,
            progress: 0.0,
            status: String::new(),
            error: None,
            bundle: Some(bundle),
            exe_path,
            log_path: options.log_path.clone(),
        }))
    };

    if silent {
        let mode = state.lock().unwrap().mode;
        let res = match mode {
            Mode::Install => perform_install(&state, None),
            Mode::Uninstall => perform_uninstall(&state, None),
        };
        std::process::exit(if res.is_ok() { 0 } else { 1 });
    }

    let dark = is_dark_theme();
    let title = {
        let s = state.lock().unwrap();
        if s.mode == Mode::Install {
            format!("{} Setup", s.app_name)
        } else {
            format!("Uninstall {}", s.app_name)
        }
    };

    unsafe {
        let mut gp_token: usize = 0;
        let gp_in = GdiplusStartupInput {
            gdiplus_version: 1,
            debug_event_callback: std::ptr::null(),
            suppress_background_thread: 0,
            suppress_external_codecs: 0,
        };
        GdiplusStartup(&mut gp_token, &gp_in, std::ptr::null_mut());

        let hinst = GetModuleHandleW(std::ptr::null());
        let class_name = wide("WapFastModernSetupClass");
        let hicon = LoadImageW(
            hinst,
            std::ptr::without_provenance::<u16>(1),
            IMAGE_ICON,
            0,
            0,
            LR_DEFAULTCOLOR,
        );
        let wc = WNDCLASSW {
            style: 0,
            lpfnWndProc: Some(wnd_proc),
            cbClsExtra: 0,
            cbWndExtra: 0,
            hInstance: hinst,
            hIcon: hicon as _,
            hCursor: LoadCursorW(std::ptr::null_mut(), IDC_ARROW),
            hbrBackground: std::ptr::null_mut(),
            lpszMenuName: std::ptr::null(),
            lpszClassName: class_name.as_ptr(),
        };
        RegisterClassW(&wc);

        let style = WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX;
        let wtitle = wide(&title);
        let hwnd = CreateWindowExW(
            0,
            class_name.as_ptr(),
            wtitle.as_ptr(),
            style,
            CW_USEDEFAULT,
            CW_USEDEFAULT,
            480,
            328,
            std::ptr::null_mut(),
            std::ptr::null_mut(),
            hinst,
            std::ptr::null(),
        );

        let dpi = GetDpiForWindow(hwnd).max(96);
        let mut desired = RECT {
            left: 0,
            top: 0,
            right: (480.0 * (dpi as f32) / 96.0).round() as i32,
            bottom: (328.0 * (dpi as f32) / 96.0).round() as i32,
        };
        AdjustWindowRectExForDpi(&mut desired, style, 0, 0, dpi);
        let win_w = desired.right - desired.left;
        let win_h = desired.bottom - desired.top;
        let screen_w = GetSystemMetrics(SM_CXSCREEN);
        let screen_h = GetSystemMetrics(SM_CYSCREEN);
        let x = (screen_w - win_w) / 2;
        let y = (screen_h - win_h) / 2;

        SetWindowPos(hwnd, std::ptr::null_mut(), x, y, win_w, win_h, 0);

        let dark_val: u32 = if dark { 1 } else { 0 };
        let _ = DwmSetWindowAttribute(
            hwnd,
            DWMWA_USE_IMMERSIVE_DARK_MODE,
            (&dark_val as *const u32).cast(),
            4,
        );
        let corner = DWMWCP_ROUND;
        let _ = DwmSetWindowAttribute(
            hwnd,
            DWMWA_WINDOW_CORNER_PREFERENCE,
            (&corner as *const u32).cast(),
            4,
        );
        let margins = MARGINS {
            cxLeftWidth: -1,
            cxRightWidth: -1,
            cyTopHeight: -1,
            cyBottomHeight: -1,
        };
        let _ = DwmExtendFrameIntoClientArea(hwnd, &margins);
        let backdrop = DWMSBT_MAINWINDOW;
        let mica = DwmSetWindowAttribute(
            hwnd,
            DWMWA_SYSTEMBACKDROP_TYPE,
            (&backdrop as *const u32).cast(),
            4,
        ) == 0;

        let data = Box::new(WindowData {
            state,
            dark,
            mica,
            hover: HitZone::None,
            pressed: HitZone::None,
            primary_rect: std::mem::zeroed(),
            secondary_rect: std::mem::zeroed(),
            desktop_rect: std::mem::zeroed(),
            launch_rect: std::mem::zeroed(),
        });
        let raw = Box::into_raw(data);
        SetWindowLongPtrW(hwnd, GWLP_USERDATA, raw as isize);

        ShowWindow(hwnd, SW_SHOW);
        let mut msg: MSG = std::mem::zeroed();
        while GetMessageW(&mut msg, std::ptr::null_mut(), 0, 0) > 0 {
            TranslateMessage(&msg);
            DispatchMessageW(&msg);
        }

        let _ = Box::from_raw(raw);
        GdiplusShutdown(gp_token);
    }
}
#[cfg(test)]
mod tests {
    use super::*;

    fn test_dir(name: &str) -> PathBuf {
        std::env::temp_dir().join(format!("wapfast-setup-test-{name}-{}", std::process::id()))
    }

    #[test]
    fn parses_inno_update_arguments() {
        let options = parse_setup_options(&[
            "/VERYSILENT".into(),
            "/SUPPRESSMSGBOXES".into(),
            "/NORESTART".into(),
            "/CLOSEAPPLICATIONS".into(),
            "/NORESTARTAPPLICATIONS".into(),
            r"/DIR=C:\Users\Ada\Apps\WapFast".into(),
            r"/LOG=C:\Users\Ada\update.log".into(),
        ]);
        assert!(options.silent);
        assert_eq!(
            options.install_dir,
            Some(PathBuf::from(r"C:\Users\Ada\Apps\WapFast"))
        );
        assert_eq!(
            options.log_path,
            Some(PathBuf::from(r"C:\Users\Ada\update.log"))
        );
        assert_eq!(options.desktop_shortcut, None);
    }

    #[test]
    fn parses_the_desktop_task_and_quoted_values() {
        let options = parse_setup_options(&[
            "/silent".into(),
            r#"/DIR="D:\Apps\WapFast""#.into(),
            "/TASKS=desktopicon,other".into(),
        ]);
        assert!(options.silent);
        assert_eq!(options.install_dir, Some(PathBuf::from(r"D:\Apps\WapFast")));
        assert_eq!(options.desktop_shortcut, Some(true));

        let options = parse_setup_options(&["/TASKS=other".into()]);
        assert_eq!(options.desktop_shortcut, Some(false));
    }

    #[test]
    fn replacing_an_installation_removes_the_old_tree() {
        let root = test_dir("replace");
        let _ = fs::remove_dir_all(&root);
        let install = root.join("WapFast");
        let staging = root.join("staging");
        fs::create_dir_all(&install).unwrap();
        fs::create_dir_all(&staging).unwrap();
        fs::write(install.join("old.dll"), b"old").unwrap();
        fs::write(staging.join("new.dll"), b"new").unwrap();

        replace_install_dir(&staging, &install, &None).unwrap();
        assert_eq!(fs::read(install.join("new.dll")).unwrap(), b"new");
        assert!(!install.join("old.dll").exists());
        assert!(!staging.exists());
        assert_eq!(fs::read_dir(&root).unwrap().count(), 1);
        let _ = fs::remove_dir_all(&root);
    }

    #[test]
    fn shortcuts_carry_the_app_user_model_id() {
        let root = test_dir("shortcut");
        let _ = fs::remove_dir_all(&root);
        fs::create_dir_all(&root).unwrap();
        let target = root.join("wapfast.exe");
        let link = root.join("WapFast.lnk");
        fs::write(&target, b"test").unwrap();
        create_shortcut(&link, &target, &root, "WhatsApp desktop client").unwrap();

        let bytes = fs::read(&link).unwrap();
        let aumid: Vec<u8> = APPUSERMODEL_ID
            .encode_utf16()
            .flat_map(u16::to_le_bytes)
            .collect();
        assert!(
            bytes.windows(aumid.len()).any(|window| window == aumid),
            "shortcut does not contain {APPUSERMODEL_ID}"
        );
        let _ = fs::remove_dir_all(&root);
    }
}
