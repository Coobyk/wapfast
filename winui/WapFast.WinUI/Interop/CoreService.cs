using System.Text.Json;
using Microsoft.UI.Dispatching;
using WapFast.WinUI.Models;

namespace WapFast.WinUI.Interop;

/// <summary>
/// Thread-safe managed wrapper around wapfast_core.dll.
/// Marshals Rust wake callbacks onto the WinUI DispatcherQueue and dispatches JSON commands.
/// </summary>
public sealed class CoreService : IDisposable
{
    private nint _handle;
    private NativeCore.WakeCallback? _wakeDelegate;
    private DispatcherQueue? _dispatcher;
    private DispatcherQueueTimer? _fallbackTimer;
    private int _drainScheduled;
    private bool _disposed;

    public bool IsInitialized => _handle != nint.Zero;
    public string? InitError { get; private set; }

    public event Action<FfiEventEnvelope>? EventReceived;

    public StateSnapshotDto? Initialize(InitConfigDto config, DispatcherQueue dispatcher)
    {
        _dispatcher = dispatcher;
        _wakeDelegate = OnNativeWake;

        try
        {
            var configJson = JsonSerializer.Serialize(config, CoreJson.Options);
            _handle = NativeCore.zf_init(configJson, _wakeDelegate, nint.Zero);
            if (_handle == nint.Zero)
            {
                InitError = "wapfast_core failed to initialize.";
                return null;
            }

            _fallbackTimer = dispatcher.CreateTimer();
            _fallbackTimer.Interval = TimeSpan.FromMilliseconds(150);
            _fallbackTimer.Tick += (_, _) => DrainEvents();
            _fallbackTimer.Start();

            var snapshotJson = NativeCore.ConsumeUtf8(NativeCore.zf_get_state_snapshot(_handle));
            if (string.IsNullOrEmpty(snapshotJson)) return new StateSnapshotDto();
            return JsonSerializer.Deserialize<StateSnapshotDto>(snapshotJson, CoreJson.Options);
        }
        catch (DllNotFoundException ex)
        {
            InitError = $"Native core library (wapfast_core.dll) not found: {ex.Message}";
            return null;
        }
        catch (Exception ex)
        {
            InitError = $"Failed to initialize WapFast core: {ex.Message}";
            return null;
        }
    }

    private void OnNativeWake(nint _)
    {
        if (_disposed || _dispatcher is null) return;
        if (Interlocked.Exchange(ref _drainScheduled, 1) == 0)
        {
            _dispatcher.TryEnqueue(DispatcherQueuePriority.Normal, () =>
            {
                Interlocked.Exchange(ref _drainScheduled, 0);
                DrainEvents();
            });
        }
    }

    public void DrainEvents()
    {
        if (_disposed || _handle == nint.Zero) return;
        try
        {
            var json = NativeCore.ConsumeUtf8(NativeCore.zf_poll_events(_handle));
            if (string.IsNullOrEmpty(json)) return;
            var events = JsonSerializer.Deserialize<List<FfiEventEnvelope>>(json, CoreJson.Options);
            if (events is null || events.Count == 0) return;

            foreach (var ev in events)
            {
                EventReceived?.Invoke(ev);
            }
        }
        catch
        {
            // Keep UI alive even if a malformed event arrives.
        }
    }

    public JsonDocument? Dispatch(string type, object? payload = null, string? accountId = null)
    {
        if (_disposed || _handle == nint.Zero) return null;
        try
        {
            var envelope = new Dictionary<string, object?>
            {
                ["type"] = type,
            };
            if (!string.IsNullOrEmpty(accountId))
            {
                envelope["account_id"] = accountId;
            }
            if (payload is not null)
            {
                envelope["payload"] = payload;
            }

            var json = JsonSerializer.Serialize(envelope, CoreJson.Options);
            var response = NativeCore.ConsumeUtf8(NativeCore.zf_dispatch(_handle, json));
            if (string.IsNullOrEmpty(response)) return null;
            return JsonDocument.Parse(response);
        }
        catch
        {
            return null;
        }
    }

    public (int Width, int Height, byte[] Pixels)? TryGetVideoFrame(int kind, string? participantId = null)
    {
        if (_disposed || _handle == nint.Zero) return null;
        try
        {
            int status = NativeCore.zf_get_video_frame(_handle, kind, participantId, out int w, out int h, null, 0);
            if (w <= 0 || h <= 0) return null;
            int needed = w * h * 4;
            var buf = new byte[needed];
            status = NativeCore.zf_get_video_frame(_handle, kind, participantId, out w, out h, buf, buf.Length);
            return status == 1 ? (w, h, buf) : null;
        }
        catch
        {
            return null;
        }
    }

    public QrMatrixDto? EncodeQr(string payload)
    {
        try
        {
            var json = NativeCore.ConsumeUtf8(NativeCore.zf_encode_qr(payload));
            if (string.IsNullOrEmpty(json)) return null;
            return JsonSerializer.Deserialize<QrMatrixDto>(json, CoreJson.Options);
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _fallbackTimer?.Stop();
        _fallbackTimer = null;
        if (_handle != nint.Zero)
        {
            var h = _handle;
            _handle = nint.Zero;
            try { NativeCore.zf_shutdown(h); } catch { }
        }
        _wakeDelegate = null;
    }
}

public sealed class QrMatrixDto
{
    public int Size { get; set; }
    public List<bool> Modules { get; set; } = new();
}
