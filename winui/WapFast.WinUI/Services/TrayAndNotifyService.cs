using System.Runtime.InteropServices;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace WapFast.WinUI.Services;

/// <summary>
/// Native Windows App Notifications (Windows App SDK) and optional taskbar/tray notifications.
/// </summary>
public sealed class TrayAndNotifyService : IDisposable
{
    private bool _registered;
    public event Action<string>? NotificationActivated;

    public void Initialize()
    {
        try
        {
            var mgr = AppNotificationManager.Default;
            mgr.NotificationInvoked += OnNotificationInvoked;
            mgr.Register();
            _registered = true;
        }
        catch
        {
            // Unpackaged app notification registration can fail in restricted environments; degrade gracefully.
            _registered = false;
        }
    }

    private void OnNotificationInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args)
    {
        if (args.Arguments.TryGetValue("chatId", out var chatId) && !string.IsNullOrEmpty(chatId))
        {
            NotificationActivated?.Invoke(chatId);
        }
    }

    public void ShowMessageNotification(string title, string body, string chatId)
    {
        if (!_registered) return;
        try
        {
            var notification = new AppNotificationBuilder()
                .AddArgument("chatId", chatId)
                .AddText(title)
                .AddText(body)
                .BuildNotification();
            AppNotificationManager.Default.Show(notification);
        }
        catch { }
    }

    public void Dispose()
    {
        if (!_registered) return;
        try
        {
            AppNotificationManager.Default.NotificationInvoked -= OnNotificationInvoked;
            AppNotificationManager.Default.Unregister();
        }
        catch { }
        _registered = false;
    }
}
