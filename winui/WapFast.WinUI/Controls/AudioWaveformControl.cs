using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace WapFast.WinUI.Controls;

public sealed class AudioWaveformControl : UserControl
{
    private const int BarCount = 44;
    private readonly Canvas _canvas;
    private readonly Grid _root;
    private List<float>? _waveform;
    private double _progress;
    private bool _seeking;

    public event Action<double>? SeekRequested;

    public AudioWaveformControl()
    {
        Height = 38;
        MinWidth = 140;
        _canvas = new Canvas();
        _root = new Grid
        {
            Background = new SolidColorBrush(Colors.Transparent),
        };
        _root.Children.Add(_canvas);
        Content = _root;

        _root.SizeChanged += (_, _) => Render();
        _root.PointerPressed += OnPointerPressed;
        _root.PointerMoved += OnPointerMoved;
        _root.PointerReleased += OnPointerReleased;
        _root.PointerCaptureLost += (_, _) => _seeking = false;
    }

    public double Progress
    {
        get => _progress;
        set
        {
            var clamped = Math.Clamp(value, 0.0, 1.0);
            if (Math.Abs(clamped - _progress) < 0.001) return;
            _progress = clamped;
            Render();
        }
    }

    public void SetWaveform(List<float>? waveform, double progress = 0)
    {
        _waveform = waveform;
        _progress = Math.Clamp(progress, 0.0, 1.0);
        Render();
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _seeking = true;
        _root.CapturePointer(e.Pointer);
        SeekToPointer(e, false);
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_seeking) return;
        if (e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse &&
            !e.GetCurrentPoint(_root).Properties.IsLeftButtonPressed)
        {
            return;
        }
        SeekToPointer(e, false);
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_seeking) return;
        SeekToPointer(e, true);
        _seeking = false;
        _root.ReleasePointerCapture(e.Pointer);
    }

    private void SeekToPointer(PointerRoutedEventArgs e, bool notify)
    {
        var point = e.GetCurrentPoint(_root).Position;
        var fraction = _root.ActualWidth <= 0 ? 0 : Math.Clamp(point.X / _root.ActualWidth, 0.0, 1.0);
        Progress = fraction;
        if (notify) SeekRequested?.Invoke(fraction);
        e.Handled = true;
    }

    private void Render()
    {
        _canvas.Children.Clear();
        var width = _root.ActualWidth;
        var height = _root.ActualHeight;
        if (width <= 4 || height <= 4)
        {
            width = Math.Max(width, 180);
            height = Math.Max(height, Height);
        }

        var values = BuildValues();
        var gap = Math.Max(2.0, width / BarCount * 0.28);
        var slot = width / BarCount;
        var barWidth = Math.Max(2.0, slot - gap);
        var centerY = height / 2.0;
        var playedBrush = ResolveBrush("ZapAccentBrush", Color.FromArgb(255, 0, 168, 132));
        var pendingBrush = ResolveBrush("ZapBubbleMetaBrush", Color.FromArgb(120, 134, 150, 160));

        for (var i = 0; i < BarCount; i++)
        {
            var magnitude = Math.Clamp(values[i], 0.08f, 1.0f);
            var barHeight = Math.Max(4.0, magnitude * (height - 5));
            var x = i * slot + (slot - barWidth) / 2.0;
            var fractionCenter = (i + 0.5) / BarCount;
            var rect = new Rectangle
            {
                Width = barWidth,
                Height = barHeight,
                RadiusX = barWidth / 2.0,
                RadiusY = barWidth / 2.0,
                Fill = fractionCenter <= _progress ? playedBrush : pendingBrush,
            };
            Canvas.SetLeft(rect, x);
            Canvas.SetTop(rect, centerY - barHeight / 2.0);
            _canvas.Children.Add(rect);
        }
    }

    private float[] BuildValues()
    {
        var result = new float[BarCount];
        if (_waveform is { Count: > 0 })
        {
            var max = Math.Max(0.001f, _waveform.Max(Math.Abs));
            for (var i = 0; i < BarCount; i++)
            {
                var sourceIndex = (int)Math.Round((i / (double)(BarCount - 1)) * (_waveform.Count - 1));
                result[i] = Math.Abs(_waveform[sourceIndex]) / max;
            }
            return result;
        }

        for (var i = 0; i < BarCount; i++)
        {
            var x = i * 0.61;
            result[i] = 0.26f + 0.55f * Math.Abs((float)(Math.Sin(x) * 0.55 + Math.Sin(x * 2.17) * 0.30 + Math.Cos(x * 0.37) * 0.15));
        }
        return result;
    }

    private static Brush ResolveBrush(string key, Color fallback)
    {
        try
        {
            if (Application.Current?.Resources is ResourceDictionary resources &&
                resources.TryGetValue(key, out var value) && value is Brush brush)
            {
                return brush;
            }
        }
        catch { }
        return new SolidColorBrush(fallback);
    }
}
