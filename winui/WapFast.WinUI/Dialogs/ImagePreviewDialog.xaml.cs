using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WapFast.WinUI.Services;

namespace WapFast.WinUI.Dialogs;

public sealed partial class ImagePreviewDialog : ContentDialog
{
    private const float MinZoom = 0.5f;
    private const float MaxZoom = 5.0f;
    private readonly string _mediaPath;

    public ImagePreviewDialog(string mediaPath, string caption)
    {
        _mediaPath = mediaPath;
        InitializeComponent();

        PreviewImage.Source = MediaHelper.LoadBitmap(mediaPath, onFailed: () => ErrorText.Visibility = Visibility.Visible);
        ErrorText.Visibility = PreviewImage.Source is null ? Visibility.Visible : Visibility.Collapsed;

        CaptionText.Text = caption ?? "";
        CaptionFooter.Visibility = string.IsNullOrWhiteSpace(caption) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnZoomInClick(object sender, RoutedEventArgs e) => ZoomBy(1.25f);

    private void OnZoomOutClick(object sender, RoutedEventArgs e) => ZoomBy(0.8f);

    private void OnResetZoomClick(object sender, RoutedEventArgs e)
    {
        ImageScrollViewer.ChangeView(null, null, 1.0f);
    }

    private void OnOpenExternalClick(object sender, RoutedEventArgs e) => MediaHelper.OpenExternal(_mediaPath);

    private void ZoomBy(float multiplier)
    {
        var target = Math.Clamp(ImageScrollViewer.ZoomFactor * multiplier, MinZoom, MaxZoom);
        ImageScrollViewer.ChangeView(null, null, target);
    }
}
