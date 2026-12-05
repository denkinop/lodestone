using System.Diagnostics;
using Android.App;
using Android.Content;

namespace Lodestone.App;

internal sealed class SocialNotifications : IDisposable
{
    private const string ChannelId = "rising-stones-messages";
    private const string PermissionRequested = "rising-stones-notification-permission-requested";
    private const int NotificationId = 1;
    private readonly Window window;
    private readonly Context context = global::Android.App.Application.Context;

    internal SocialNotifications(Window window)
    {
        this.window = window;
        window.Activated += Register;
    }

    private async void Register(object? sender, EventArgs args)
    {
        window.Activated -= Register;
        try
        {
            if (context.GetSystemService(Context.NotificationService) is not NotificationManager manager)
                return;
            using var channel = new NotificationChannel(ChannelId, "石之家消息", NotificationImportance.High);
            manager.CreateNotificationChannel(channel);

            if (OperatingSystem.IsAndroidVersionAtLeast(33) && !Preferences.Default.Get(PermissionRequested, false))
            {
                if (await Permissions.CheckStatusAsync<Permissions.PostNotifications>() != PermissionStatus.Granted)
                    await Permissions.RequestAsync<Permissions.PostNotifications>();
                Preferences.Default.Set(PermissionRequested, true);
            }
        }
        catch (Exception ex) when (IsUnavailable(ex)) { Debug.WriteLine(ex); }
    }

    internal bool TryShow(int count)
    {
        try
        {
            if (context.GetSystemService(Context.NotificationService) is not NotificationManager manager
                || !manager.AreNotificationsEnabled())
                return false;
            using var channel = manager.GetNotificationChannel(ChannelId);
            if (channel is null || channel.Importance == NotificationImportance.None)
                return false;

            using var intent = new Intent(context, typeof(MainActivity));
            intent.AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTop | ActivityFlags.SingleTop);
            using var pending = PendingIntent.GetActivity(context, NotificationId, intent, PendingIntentFlags.Immutable);
            using var builder = new Notification.Builder(context, ChannelId);
            using var notification = builder.SetSmallIcon(Resource.Drawable.social_notification)
                .SetContentTitle("石之家新消息")
                .SetContentText($"你有 {count} 条新消息，打开社交页查看。")
                .SetContentIntent(pending)
                .SetVisibility(NotificationVisibility.Private)
                .SetAutoCancel(true)
                .Build();
            manager.Notify(NotificationId, notification);
            return true;
        }
        catch (Exception ex) when (IsUnavailable(ex)) { Debug.WriteLine(ex); return false; }
    }

    public void Dispose() => window.Activated -= Register;

    private static bool IsUnavailable(Exception ex) => ex is Java.Lang.SecurityException or Java.Lang.IllegalStateException
        or InvalidOperationException or PermissionException;
}
