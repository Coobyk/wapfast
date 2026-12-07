using System.Runtime.InteropServices;

namespace WapFast.WinUI.Interop;

/// <summary>
/// P/Invoke bindings to the Rust native core library (wapfast_core.dll).
/// </summary>
public static class NativeCore
{
    private const string DllName = "wapfast_core";

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    public delegate void WakeCallback(nint userData);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern nint zf_init(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string configJson,
        WakeCallback? wakeCallback,
        nint userData);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void zf_shutdown(nint handle);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern nint zf_get_state_snapshot(nint handle);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern nint zf_dispatch(
        nint handle,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string commandJson);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern nint zf_poll_events(nint handle);

    /// <summary>
    /// Copies the latest video frame RGBA pixels into outBuffer.
    /// kind: 0 = local preview, 1 = remote peer.
    /// Returns 1 if a frame was copied, 0 if no frame available, -1 if buffer too small (outWidth/outHeight set).
    /// </summary>
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int zf_get_video_frame(
        nint handle,
        int kind,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string? participantId,
        out int outWidth,
        out int outHeight,
        byte[]? outBuffer,
        int bufferLen);

    /// <summary>
    /// Encodes a QR payload into a JSON matrix: { "size": N, "modules": [true/false...] }.
    /// </summary>
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern nint zf_encode_qr(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string payload);

    /// <summary>
    /// Decodes a local image by content (JPEG, PNG, WebP, GIF) and returns PNG bytes as base64 JSON.
    /// </summary>
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern nint zf_transcode_image_png(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        uint maxWidth);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void zf_free_string(nint ptr);

    /// <summary>
    /// Runs fastframe-update's launch interception and answers JSON:
    /// { "arguments": [...], "receipt": bool, "error": string|null, "failure": string|null }.
    /// When this process was started as the update helper the call never returns.
    /// Must be the first native call the process makes, before zf_init.
    /// </summary>
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern nint zf_update_intercept();

    /// <summary>
    /// Acknowledges the update receipt a relaunched app carries, telling the
    /// waiting helper the update started. A no-op without a receipt.
    /// </summary>
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void zf_update_acknowledge_receipt();

    public static string? ConsumeUtf8(nint ptr)
    {
        if (ptr == nint.Zero) return null;
        try
        {
            return Marshal.PtrToStringUTF8(ptr);
        }
        finally
        {
            zf_free_string(ptr);
        }
    }
}
