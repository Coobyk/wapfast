using System.Diagnostics;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using WapFast.WinUI.Interop;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using WinRT.Interop;

namespace WapFast.WinUI.Services;

public static class MediaHelper
{
    public static BitmapImage? LoadBitmap(string? path, int decodeWidth = 0, Action? onFailed = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return null;
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch
        {
            return null;
        }
        var bmp = new BitmapImage
        {
            CreateOptions = BitmapCreateOptions.IgnoreImageCache,
        };
        if (decodeWidth > 0) bmp.DecodePixelWidth = decodeWidth;
        _ = LoadBitmapFromFileAsync(bmp, fullPath, decodeWidth, onFailed);
        return bmp;
    }

    public static BitmapImage? LoadBitmapBase64(string? encoded, Action? onFailed = null)
    {
        if (string.IsNullOrWhiteSpace(encoded)) return null;
        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(encoded);
        }
        catch
        {
            return null;
        }
        if (bytes.Length == 0) return null;
        var bmp = new BitmapImage();
        _ = SetBitmapBytesAsync(bmp, bytes, onFailed);
        return bmp;
    }

    private static async Task LoadBitmapFromFileAsync(BitmapImage bmp, string fullPath, int decodeWidth, Action? onFailed)
    {
        byte[] bytes;
        try
        {
            bytes = await File.ReadAllBytesAsync(fullPath);
        }
        catch
        {
            onFailed?.Invoke();
            return;
        }
        if (bytes.Length == 0)
        {
            onFailed?.Invoke();
            return;
        }
        if (await TrySetSourceAsync(bmp, bytes))
        {
            return;
        }

        // Fall back to the native core decoder when Windows WIC lacks a codec
        // (such as WebP) or rejects a mismatched file extension/color profile.
        var fallbackPng = await Task.Run(() => TryTranscodePngFallback(fullPath, decodeWidth));
        if (fallbackPng is { Length: > 0 } && await TrySetSourceAsync(bmp, fallbackPng))
        {
            return;
        }
        onFailed?.Invoke();
    }

    private static async Task SetBitmapBytesAsync(BitmapImage bmp, byte[] bytes, Action? onFailed)
    {
        if (!await TrySetSourceAsync(bmp, bytes))
        {
            onFailed?.Invoke();
        }
    }

    private static async Task<bool> TrySetSourceAsync(BitmapImage bmp, byte[] bytes)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
                writer.DetachStream();
            }
            stream.Seek(0);
            await bmp.SetSourceAsync(stream);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static byte[]? TryTranscodePngFallback(string fullPath, int decodeWidth)
    {
        try
        {
            var json = NativeCore.ConsumeUtf8(NativeCore.zf_transcode_image_png(fullPath, decodeWidth > 0 ? (uint)decodeWidth : 0u));
            if (string.IsNullOrWhiteSpace(json)) return null;
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("ok", out var ok) || !ok.GetBoolean()) return null;
            if (!doc.RootElement.TryGetProperty("png_base64", out var b64)) return null;
            var encoded = b64.GetString();
            return string.IsNullOrWhiteSpace(encoded) ? null : Convert.FromBase64String(encoded);
        }
        catch
        {
            return null;
        }
    }

    public static void OpenExternal(string target)
    {
        if (string.IsNullOrWhiteSpace(target)) return;
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch { }
    }

    public static void CopyText(string text)
    {
        try
        {
            var dp = new DataPackage();
            dp.SetText(text);
            Clipboard.SetContent(dp);
        }
        catch { }
    }

    public static async Task<string?> PickSingleFileAsync(Window window, params string[] extensions)
    {
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));
        picker.ViewMode = PickerViewMode.Thumbnail;
        if (extensions.Length == 0)
        {
            picker.FileTypeFilter.Add("*");
        }
        else
        {
            foreach (var ext in extensions) picker.FileTypeFilter.Add(ext);
        }
        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<string?> PickFolderAsync(Window window)
    {
        var picker = new FolderPicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));
        picker.FileTypeFilter.Add("*");
        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }

    public static string GetInitials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "?";
        var parts = name.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1) return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();
        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }
}
