using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WapFast.WinUI.Services;

namespace WapFast.WinUI.Controls;

public sealed partial class AvatarControl : UserControl
{
    public static readonly DependencyProperty DisplayNameProperty =
        DependencyProperty.Register(nameof(DisplayName), typeof(string), typeof(AvatarControl),
            new PropertyMetadata("", OnVisualChanged));

    public static readonly DependencyProperty AvatarPathProperty =
        DependencyProperty.Register(nameof(AvatarPath), typeof(string), typeof(AvatarControl),
            new PropertyMetadata(null, OnVisualChanged));

    public static readonly DependencyProperty SizeProperty =
        DependencyProperty.Register(nameof(Size), typeof(double), typeof(AvatarControl),
            new PropertyMetadata(40.0, OnVisualChanged));

    public static readonly DependencyProperty ShowBadgeProperty =
        DependencyProperty.Register(nameof(ShowBadge), typeof(bool), typeof(AvatarControl),
            new PropertyMetadata(false, OnVisualChanged));

    public AvatarControl()
    {
        InitializeComponent();
    }

    public string DisplayName
    {
        get => (string)GetValue(DisplayNameProperty);
        set => SetValue(DisplayNameProperty, value);
    }

    public string? AvatarPath
    {
        get => (string?)GetValue(AvatarPathProperty);
        set => SetValue(AvatarPathProperty, value);
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    public bool ShowBadge
    {
        get => (bool)GetValue(ShowBadgeProperty);
        set => SetValue(ShowBadgeProperty, value);
    }

    private static void OnVisualChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AvatarControl c) c.Refresh();
    }

    private void Refresh()
    {
        RootGrid.Width = Size;
        RootGrid.Height = Size;
        Picture.Width = Size;
        Picture.Height = Size;
        Picture.DisplayName = DisplayName;
        Picture.Initials = MediaHelper.GetInitials(DisplayName);
        Picture.ProfilePicture = MediaHelper.LoadBitmap(AvatarPath, (int)Math.Ceiling(Size * 2));
        BadgeDot.Visibility = ShowBadge ? Visibility.Visible : Visibility.Collapsed;
    }
}
