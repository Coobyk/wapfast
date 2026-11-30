using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using WapFast.WinUI.Models;
using WapFast.WinUI.State;

namespace WapFast.WinUI.Views;

public sealed partial class ActiveCallOverlay : UserControl
{
    private AppState? _state;
    private readonly DispatcherQueueTimer _durationTimer;
    private WriteableBitmap? _remoteBitmap;
    private WriteableBitmap? _localBitmap;
    private byte[]? _remoteConversionBuffer;
    private byte[]? _localConversionBuffer;
    private bool _hasRemoteFrame;
    private bool _hasLocalFrame;
    private bool _updatingDevices;
    private string? _flyoutMicId;
    private string? _flyoutSpeakerId;
    private string? _flyoutCameraId;

    public ActiveCallOverlay()
    {
        InitializeComponent();
        _durationTimer = DispatcherQueue.CreateTimer();
        _durationTimer.Interval = TimeSpan.FromSeconds(1);
        _durationTimer.IsRepeating = true;
        _durationTimer.Tick += (_, _) => UpdateTimerText();
        Unloaded += (_, _) => _durationTimer.Stop();
    }

    public void Bind(AppState state)
    {
        if (ReferenceEquals(_state, state)) return;
        if (_state is not null)
        {
            _state.ActiveCallChanged -= ActiveCallChanged;
            _state.VideoFrameUpdated -= VideoFrameUpdated;
            _state.PropertyChanged -= State_PropertyChanged;
        }

        _state = state;
        _flyoutMicId = null;
        _flyoutSpeakerId = null;
        _flyoutCameraId = null;
        _state.ActiveCallChanged += ActiveCallChanged;
        _state.VideoFrameUpdated += VideoFrameUpdated;
        _state.PropertyChanged += State_PropertyChanged;
        _state.RefreshCallDevices();
        PopulateDeviceSelectors();
        UpdateVisualState();
    }

    private void ActiveCallChanged(ActiveCallDto? call) => UpdateVisualState();

    private void VideoFrameUpdated() => UpdateVideoFrames();

    private void State_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AppState.CallOverlayMinimized) or "")
        {
            UpdateVisualState();
        }
        else if (e.PropertyName is nameof(AppState.CallDevices) or nameof(AppState.Settings))
        {
            PopulateDeviceSelectors();
        }
    }

    private void UpdateVisualState()
    {
        var call = _state?.ActiveCall;
        if (call is null)
        {
            Visibility = Visibility.Collapsed;
            FullSurface.Visibility = Visibility.Collapsed;
            MinimizedStrip.Visibility = Visibility.Collapsed;
            RemoteVideoImage.Source = null;
            LocalVideoImage.Source = null;
            _hasRemoteFrame = false;
            _hasLocalFrame = false;
            _durationTimer.Stop();
            return;
        }

        Visibility = Visibility.Visible;
        var minimized = _state?.CallOverlayMinimized == true;
        MinimizedStrip.Visibility = minimized ? Visibility.Visible : Visibility.Collapsed;
        FullSurface.Visibility = minimized ? Visibility.Collapsed : Visibility.Visible;

        var status = FormatCallStatus(call);
        PeerNameText.Text = call.PeerName;
        VideoPeerNameText.Text = call.PeerName;
        StripPeerNameText.Text = call.PeerName;
        CallStatusText.Text = status;
        StripStatusText.Text = status;
        PeerAvatar.DisplayName = call.PeerName;
        PeerAvatar.AvatarPath = call.PeerAvatarPath;
        StripAvatar.DisplayName = call.PeerName;
        StripAvatar.AvatarPath = call.PeerAvatarPath;

        var incoming = IsIncoming(call);
        IncomingControlBar.Visibility = incoming ? Visibility.Visible : Visibility.Collapsed;
        IncomingControls.Visibility = incoming ? Visibility.Visible : Visibility.Collapsed;
        ActiveControlBar.Visibility = incoming ? Visibility.Collapsed : Visibility.Visible;
        ActiveControls.Visibility = incoming ? Visibility.Collapsed : Visibility.Visible;
        StripAcceptButton.Visibility = incoming ? Visibility.Visible : Visibility.Collapsed;

        MuteToggle.IsChecked = call.Muted;
        StripMuteToggle.IsChecked = call.Muted;
        MuteGlyph.Glyph = call.Muted ? "\uEC54" : "\uE720";
        StripMuteGlyph.Glyph = call.Muted ? "\uEC54" : "\uE720";
        MuteGlyph.Opacity = call.Muted ? 0.48 : 1.0;
        StripMuteGlyph.Opacity = call.Muted ? 0.48 : 1.0;
        CameraToggle.IsChecked = call.LocalVideoOn;
        CameraGlyph.Opacity = call.LocalVideoOn ? 1.0 : 0.48;

        ParticipantsStrip.ItemsSource = call.Participants;
        ParticipantsStrip.Visibility = call.Group && call.Participants.Count > 0
            ? Visibility.Visible
            : Visibility.Collapsed;

        if (UsesDuration(call))
        {
            _durationTimer.Start();
        }
        else
        {
            _durationTimer.Stop();
        }

        UpdateVideoFrames();
    }

    private static bool IsIncoming(ActiveCallDto call)
        => string.Equals(call.Phase, "incoming", StringComparison.OrdinalIgnoreCase);

    private static bool UsesDuration(ActiveCallDto call)
        => call.ConnectedAtUnix is not null &&
           call.Phase is "accepted" or "active" or "connecting";

    private string FormatCallStatus(ActiveCallDto call)
    {
        if (IsIncoming(call))
        {
            var kind = call.Video ? "video" : "voice";
            return call.Group ? $"Incoming group {kind} call" : $"Incoming {kind} call";
        }

        if (UsesDuration(call) && call.ConnectedAtUnix is long connectedAt)
        {
            return FormatElapsed(connectedAt);
        }

        return call.Phase switch
        {
            "placing" => "Connecting…",
            "dialing" => "Connecting…",
            "connecting" => "Connecting…",
            "ringing" => "Ringing…",
            "accepted" => "Connecting…",
            "ended" => "Call ended",
            "failed" => "Call failed",
            _ => call.Phase,
        };
    }

    private void UpdateTimerText()
    {
        var call = _state?.ActiveCall;
        if (call is null) return;
        var status = FormatCallStatus(call);
        CallStatusText.Text = status;
        StripStatusText.Text = status;
    }

    private static string FormatElapsed(long connectedAtUnix)
    {
        var started = DateTimeOffset.FromUnixTimeSeconds(connectedAtUnix);
        var elapsed = DateTimeOffset.UtcNow - started;
        if (elapsed < TimeSpan.Zero) elapsed = TimeSpan.Zero;
        return elapsed.TotalHours >= 1
            ? elapsed.ToString(@"h\:mm\:ss")
            : elapsed.ToString(@"m\:ss");
    }

    private void UpdateVideoFrames()
    {
        var call = _state?.ActiveCall;
        if (_state is null || call is null) return;

        if (call.Video && call.RemoteVideoOn)
        {
            var wrote = TryWriteVideoFrame(kind: 1, ref _remoteBitmap, ref _remoteConversionBuffer, RemoteVideoImage);
            _hasRemoteFrame = wrote || (_hasRemoteFrame && RemoteVideoImage.Source is not null);
        }
        else
        {
            _hasRemoteFrame = false;
            RemoteVideoImage.Source = null;
        }

        if (call.LocalVideoOn)
        {
            var wrote = TryWriteVideoFrame(kind: 0, ref _localBitmap, ref _localConversionBuffer, LocalVideoImage);
            _hasLocalFrame = wrote || (_hasLocalFrame && LocalVideoImage.Source is not null);
        }
        else
        {
            _hasLocalFrame = false;
            LocalVideoImage.Source = null;
        }

        var remoteVideoVisible = call.Video && call.RemoteVideoOn && _hasRemoteFrame;
        RemoteVideoImage.Visibility = remoteVideoVisible ? Visibility.Visible : Visibility.Collapsed;
        VideoPeerBadge.Visibility = remoteVideoVisible ? Visibility.Visible : Visibility.Collapsed;
        AvatarStage.Visibility = remoteVideoVisible ? Visibility.Collapsed : Visibility.Visible;
        AvatarHintText.Text = call.Video
            ? (call.RemoteVideoOn ? "Starting video…" : "Camera is off")
            : "Audio call";
        LocalPip.Visibility = call.LocalVideoOn ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool TryWriteVideoFrame(int kind, ref WriteableBitmap? bitmap, ref byte[]? conversionBuffer, Image target)
    {
        var frame = _state?.Core.TryGetVideoFrame(kind);
        if (frame is null) return false;

        var (width, height, rgba) = frame.Value;
        if (width <= 0 || height <= 0 || rgba.Length < 4) return false;

        if (bitmap is null || bitmap.PixelWidth != width || bitmap.PixelHeight != height)
        {
            bitmap = new WriteableBitmap(width, height);
        }

        var byteCount = width * height * 4;
        if (conversionBuffer is null || conversionBuffer.Length != byteCount)
        {
            conversionBuffer = new byte[byteCount];
        }

        var bgra = conversionBuffer;
        var copyCount = Math.Min(byteCount, rgba.Length - (rgba.Length % 4));
        for (var i = 0; i < copyCount; i += 4)
        {
            bgra[i] = rgba[i + 2];
            bgra[i + 1] = rgba[i + 1];
            bgra[i + 2] = rgba[i];
            bgra[i + 3] = rgba[i + 3];
        }

        using var stream = bitmap.PixelBuffer.AsStream();
        stream.Seek(0, SeekOrigin.Begin);
        stream.Write(bgra, 0, byteCount);
        bitmap.Invalidate();
        target.Source = bitmap;
        return true;
    }

    private void PopulateDeviceSelectors()
    {
        if (_state is null) return;
        _updatingDevices = true;
        try
        {
            var devices = _state.CallDevices;
            FlyoutMicBox.ItemsSource = devices.Microphones;
            FlyoutSpeakerBox.ItemsSource = devices.Speakers;
            FlyoutCameraBox.ItemsSource = devices.Cameras;
            SelectDevice(FlyoutMicBox, _flyoutMicId ?? _state.Settings.CallMicId, devices.Microphones);
            SelectDevice(FlyoutSpeakerBox, _flyoutSpeakerId ?? _state.Settings.CallSpeakerId, devices.Speakers);
            SelectDevice(FlyoutCameraBox, _flyoutCameraId ?? _state.Settings.CallCameraId, devices.Cameras);
        }
        finally
        {
            _updatingDevices = false;
        }
    }

    private static void SelectDevice(ComboBox box, string? preferredId, List<AudioDeviceDto> devices)
    {
        box.SelectedItem = devices.FirstOrDefault(d => d.Id == preferredId)
            ?? devices.FirstOrDefault(d => d.IsDefault)
            ?? devices.FirstOrDefault();
    }

    private void DeviceFlyout_Opened(object? sender, object e)
    {
        _state?.RefreshCallDevices();
        PopulateDeviceSelectors();
    }

    private void FlyoutMic_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => SelectFlyoutDevice("microphone", FlyoutMicBox);

    private void FlyoutSpeaker_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => SelectFlyoutDevice("speaker", FlyoutSpeakerBox);

    private void FlyoutCamera_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => SelectFlyoutDevice("camera", FlyoutCameraBox);

    private void SelectFlyoutDevice(string kind, ComboBox box)
    {
        if (_updatingDevices || _state is null) return;
        if (box.SelectedItem is AudioDeviceDto device && !string.IsNullOrWhiteSpace(device.Id))
        {
            switch (kind)
            {
                case "microphone": _flyoutMicId = device.Id; break;
                case "speaker": _flyoutSpeakerId = device.Id; break;
                case "camera": _flyoutCameraId = device.Id; break;
            }
            _state.SelectCallDevice(kind, device.Id);
        }
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        if (_state is not null) _state.CallOverlayMinimized = true;
    }

    private void Expand_Click(object sender, RoutedEventArgs e)
    {
        if (_state is not null) _state.CallOverlayMinimized = false;
    }

    private void Accept_Click(object sender, RoutedEventArgs e) => _state?.AnswerCall();

    private void Decline_Click(object sender, RoutedEventArgs e) => _state?.DeclineCall();

    private void Hangup_Click(object sender, RoutedEventArgs e) => _state?.HangupCall();

    private void StripEnd_Click(object sender, RoutedEventArgs e)
    {
        if (_state?.ActiveCall is not null && IsIncoming(_state.ActiveCall)) _state.DeclineCall();
        else _state?.HangupCall();
    }

    private void Mute_Click(object sender, RoutedEventArgs e) => _state?.ToggleCallMute();

    private void Camera_Click(object sender, RoutedEventArgs e) => _state?.ToggleCallVideo();
}
