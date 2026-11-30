using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using WapFast.WinUI.Interop;

namespace WapFast.WinUI.Controls;

public sealed partial class QrCodeControl : UserControl
{
    public QrCodeControl()
    {
        InitializeComponent();
    }

    public void Render(CoreService core, string? payload)
    {
        QrCanvas.Children.Clear();
        if (string.IsNullOrWhiteSpace(payload))
        {
            LoadingRing.IsActive = true;
            LoadingRing.Visibility = Visibility.Visible;
            return;
        }

        var matrix = core.EncodeQr(payload);
        if (matrix is null || matrix.Size <= 0 || matrix.Modules.Count < matrix.Size * matrix.Size)
        {
            LoadingRing.IsActive = true;
            LoadingRing.Visibility = Visibility.Visible;
            return;
        }

        LoadingRing.IsActive = false;
        LoadingRing.Visibility = Visibility.Collapsed;

        int n = matrix.Size;
        double cell = 240.0 / n;
        var darkBrush = new SolidColorBrush(Colors.Black);

        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                if (!matrix.Modules[y * n + x]) continue;
                var rect = new Rectangle
                {
                    Width = cell + 0.35,
                    Height = cell + 0.35,
                    Fill = darkBrush,
                };
                Canvas.SetLeft(rect, x * cell);
                Canvas.SetTop(rect, y * cell);
                QrCanvas.Children.Add(rect);
            }
        }
    }
}
