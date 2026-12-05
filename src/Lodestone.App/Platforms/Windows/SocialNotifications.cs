using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;

namespace Lodestone.App;

internal sealed class SocialNotifications : IDisposable
{
    private readonly Window window;
    private AppNotificationManager? manager;

    internal SocialNotifications(Window window)
    {
        this.window = window;
        window.Created += Register;
    }

    private void Register(object? sender, EventArgs args)
    {
        try
        {
            if (!AppNotificationManager.IsSupported())
                return;
            var notifications = AppNotificationManager.Default;
            notifications.NotificationInvoked += OpenWindow;
            try
            {
                notifications.Register();
                manager = notifications;
            }
            catch
            {
                notifications.NotificationInvoked -= OpenWindow;
                throw;
            }
        }
        catch (Exception ex) when (IsUnavailable(ex)) { Debug.WriteLine(ex); }
    }

    internal bool TryShow(int count)
    {
        try
        {
            if (manager is not { Setting: AppNotificationSetting.Enabled } notifications)
                return false;
            var toast = new AppNotificationBuilder()
                .SetTag("rising-stones")
                .AddText("石之家新消息")
                .AddText($"你有 {count} 条新消息，打开社交页查看。")
                .BuildNotification();
            notifications.Show(toast);
            return toast.Id != 0;
        }
        catch (Exception ex) when (IsUnavailable(ex)) { Debug.WriteLine(ex); return false; }
    }

    private void OpenWindow(AppNotificationManager sender, AppNotificationActivatedEventArgs args) => window.Dispatcher.Dispatch(() =>
    {
        if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window nativeWindow)
            return;
        if (nativeWindow.AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } presenter)
            presenter.Restore();
        nativeWindow.Activate();
    });

    public void Dispose()
    {
        window.Created -= Register;
        if (manager is not { } notifications)
            return;
        manager = null;
        notifications.NotificationInvoked -= OpenWindow;
        try { notifications.Unregister(); }
        catch (Exception ex) when (IsUnavailable(ex)) { Debug.WriteLine(ex); }
    }

    private static bool IsUnavailable(Exception ex) => ex is COMException or InvalidOperationException or UnauthorizedAccessException;
}
