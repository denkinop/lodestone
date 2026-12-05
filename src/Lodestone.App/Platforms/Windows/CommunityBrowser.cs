using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using Lodestone.Core.Auth;
using Lodestone.Core.Community;
using Microsoft.Web.WebView2.Core;

namespace Lodestone.App;

internal sealed class CommunityBrowser
{
    private const ulong HwndMessage = unchecked((ulong)-3);
    private CoreWebView2Controller? controller;
    private bool opening;
    private RisingStonesSession? session;
    private IReadOnlyList<CommunityLoginCookie> federatedCookies = [];
    private Func<SavedCommunityCookie[], Task>? saveCookies;
    private int generation;
    private Uri? jobReadUri;
    private Uri? jobLoginCheckUri;
    private Uri? allowedRoleChange;
    private readonly Dictionary<Uri, string> socialRequests = [];
    private bool selectingRole;

    private bool HasBrowser => opening || controller is not null;

    internal async Task<byte[]?> SocialAsync(SocialRequest request, CommunityCharacter role, Func<bool> isCurrent)
    {
        if (controller?.CoreWebView2 is not { } core || session is not { } current || !InPortal(core)
            || selectingRole || !current.HasSelectedRole(role) || !isCurrent())
            return null;
        var uri = OfficialRequest(request.Url);
        socialRequests.Add(uri, request.Form is null ? "GET" : "POST");
        try
        {
            var result = await FetchOfficialAsync(core, uri, request.Form);
            return !selectingRole && current.HasSelectedRole(role) && isCurrent() ? result : null;
        }
        finally { socialRequests.Remove(uri); }
    }

    internal void SetSession(RisingStonesSession? replacement, IReadOnlyList<CommunityLoginCookie> cookies,
        Func<SavedCommunityCookie[], Task>? save = null)
    {
        Close();
        session = replacement;
        federatedCookies = cookies;
        saveCookies = save;
    }

    internal async Task ResumeAsync(Uri? callback, int? code)
    {
        if (session is not { } current || HasBrowser)
            return;
        if (callback is null && federatedCookies.Count == 0)
        {
            current.RequireConfirmation(code);
            return;
        }
        if (!await OpenAsync(callback ?? RisingStonesSession.Entry, ticketOnlyProfile: callback is not null)
            && ReferenceEquals(session, current) && !HasBrowser)
            current.RequireConfirmation(code);
    }

    internal async Task ResumeSavedAsync(IReadOnlyList<SavedCommunityCookie> cookies)
    {
        if (session is not { } current || HasBrowser)
            return;
        if ((cookies.Count == 0 || !await OpenAsync(RisingStonesSession.Portal, ticketOnlyProfile: true, cookies))
            && ReferenceEquals(session, current) && !HasBrowser)
            current.RequireConfirmation();
    }

    private async Task<bool> ReadJobsAsync()
    {
        if (controller?.CoreWebView2 is not { } core || session is not { } current || !InPortal(core) || !current.BeginJobRead())
            return false;
        var revision = generation;
        var request = jobReadUri = OfficialRequest(RisingStonesSession.ProfileUrl);
        var response = await FetchOfficialAsync(core, request);
        if (generation == revision && jobReadUri == request)
        {
            if (response is null)
                current.JobReadFailed();
            else
                current.ObserveCurrentRole(response);

            if (current.Snapshot is { State: "connected", JobsStatus: "unavailable" } && InPortal(core))
                await CheckJobLoginAsync(core, current, revision);
            if (response is not null && generation == revision && InPortal(core))
                await SaveVerifiedCookiesAsync(core, current, revision);
        }
        return true;
    }

    private async Task CheckJobLoginAsync(CoreWebView2 core, RisingStonesSession current, int revision)
    {
        var request = jobLoginCheckUri = OfficialRequest(RisingStonesSession.StatusUrl);
        try
        {
            var status = await FetchOfficialAsync(core, request);
            if (status is not null && generation == revision && InPortal(core))
                current.ObserveLoginCheck(status);
        }
        finally
        {
            if (jobLoginCheckUri == request)
                jobLoginCheckUri = null;
        }
    }

    internal async Task<string?> SelectRoleAsync(CommunityCharacter target, Func<bool> isCurrentCharacter)
    {
        if (controller?.CoreWebView2 is not { } core || session is not { CanSelectRole: true } current || !InPortal(core))
            return "石之家登录验证后才能切换角色。";
        if (selectingRole || jobLoginCheckUri is not null || current.Snapshot.JobsStatus == "loading")
            return "石之家正在读取角色信息。";
        if (current.HasSelectedRole(target))
        {
            if (current.Snapshot.JobsStatus != "ready")
                await ReadJobsAsync();
            return null;
        }
        var revision = generation;
        bool CanContinue() => generation == revision && current.CanSelectRole && InPortal(core) && isCurrentCharacter();
        selectingRole = true;
        try
        {
            var areaReply = await FetchOfficialAsync(core, OfficialRequest(RisingStonesSession.AreasUrl));
            if (!CanContinue())
                return "游戏或石之家会话已变化，请重新选择角色。";
            if (areaReply is null || RisingStonesSession.FindAreaId(areaReply, target.Area) is not { } areaId)
                return "无法在石之家核对所选角色的大区。";

            var rolesUrl = RisingStonesSession.CharactersUrl + "?AreaID=" + areaId.ToString(CultureInfo.InvariantCulture);
            var rolesReply = await FetchOfficialAsync(core, OfficialRequest(rolesUrl));
            if (!CanContinue())
                return "游戏或石之家会话已变化，请重新选择角色。";
            if (rolesReply is null || RisingStonesSession.FindCharacterId(rolesReply, target) is not { } characterId)
                return "石之家角色列表中未找到同一大区和服务器的角色。";

            var changeUri = OfficialRequest(RisingStonesSession.SelectRoleUrl);
            var body = new Dictionary<string, string>
            {
                ["character_id"] = characterId,
                ["platform"] = "2",
                ["tempsuid"] = Guid.NewGuid().ToString("D")
            };
            allowedRoleChange = changeUri;
            var changeReply = await FetchOfficialAsync(core, changeUri, body);
            if (!CanContinue())
                return "石之家会话已变化，请重新读取角色信息。";
            if (changeReply is null || !current.ObserveRoleChange(changeReply, target))
                return "未能确认石之家角色切换。";

            await ReadJobsAsync();
            return null;
        }
        finally
        {
            if (generation == revision)
            {
                allowedRoleChange = null;
                selectingRole = false;
            }
        }
    }

    private async Task<bool> OpenAsync(Uri entry, bool ticketOnlyProfile, IReadOnlyList<SavedCommunityCookie>? savedCookies = null)
    {
        if (session is not { } current)
            return false;
        if (HasBrowser)
            return true;
        var revision = ++generation;
        opening = true;
        bool AllowsPage(Uri uri) => savedCookies is not null ? RisingStonesSession.IsPortal(uri)
            : RisingStonesSession.IsAllowedPage(uri) && (!ticketOnlyProfile || uri.Host != "login.u.sdo.com");
        _ = WaitForSessionAsync(revision, current);

        try
        {
            var environment = await CoreWebView2Environment.CreateWithOptionsAsync(null,
                Path.Combine(FileSystem.CacheDirectory, "community-webview"), null);
            if (generation != revision)
                return false;
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.IsInPrivateModeEnabled = true;
            options.ProfileName = "LodestoneCommunity-" + Guid.NewGuid().ToString("N");
            // WebView2 accepts HWND_MESSAGE for a browser that can never appear on screen.
            var parent = CoreWebView2ControllerWindowReference.CreateFromWindowHandle(HwndMessage);
            var created = await environment.CreateCoreWebView2ControllerAsync(parent, options);
            if (generation != revision)
            {
                created.Close();
                return false;
            }

            controller = created;
            var core = created.CoreWebView2;
            core.Settings.IsWebMessageEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            foreach (var cookie in ticketOnlyProfile ? [] : federatedCookies)
            {
                if (cookie.Expires is { } expires && expires <= DateTime.UtcNow)
                    continue;
                var scoped = core.CookieManager.CreateCookie(cookie.Name, cookie.Value, cookie.Domain, cookie.Path);
                scoped.IsSecure = true;
                scoped.IsHttpOnly = cookie.HttpOnly;
                scoped.SameSite = CoreWebView2CookieSameSiteKind.Strict;
                if (cookie.Expires is { } expiration)
                    scoped.Expires = new DateTimeOffset(expiration).ToUnixTimeSeconds();
                core.CookieManager.AddOrUpdateCookie(scoped);
            }
            foreach (var cookie in savedCookies ?? [])
            {
                var sameSite = (CoreWebView2CookieSameSiteKind)cookie.SameSite;
                if (!cookie.IsUsable(DateTimeOffset.UtcNow) || !Enum.IsDefined(sameSite))
                    continue;
                var restored = core.CookieManager.CreateCookie(cookie.Name, cookie.Value, cookie.Domain, cookie.Path);
                restored.IsSecure = true;
                restored.IsHttpOnly = cookie.HttpOnly;
                restored.SameSite = sameSite;
                if (cookie.Expires is { } expires)
                    restored.Expires = expires.ToUnixTimeSeconds();
                core.CookieManager.AddOrUpdateCookie(restored);
            }
            core.NewWindowRequested += (_, args) =>
            {
                args.Handled = true;
                if (Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) && AllowsPage(uri))
                    core.Navigate(uri.AbsoluteUri);
            };
            core.NavigationStarting += (_, args) =>
            {
                args.Cancel = !Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) || !AllowsPage(uri);
                if (args.Cancel && ticketOnlyProfile && uri is not null && RisingStonesSession.IsPassportPage(uri))
                    current.RequireConfirmation();
            };
            if (ticketOnlyProfile)
            {
                core.FrameNavigationStarting += (_, args) =>
                {
                    args.Cancel = !Uri.TryCreate(args.Uri, UriKind.Absolute, out var uri) || !AllowsPage(uri);
                };
            }
            core.AddWebResourceRequestedFilter("https://apiff14risingstones.web.sdo.com/api/home/*", CoreWebView2WebResourceContext.All);
            if (savedCookies is not null)
            {
                core.AddWebResourceRequestedFilter("https://login.u.sdo.com/*", CoreWebView2WebResourceContext.All);
                core.AddWebResourceRequestedFilter("https://cas.sdo.com/*", CoreWebView2WebResourceContext.All);
            }
            core.WebResourceRequested += (_, args) =>
            {
                if (Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var uri))
                {
                    if (generation == revision && current.CanSelectRole && !selectingRole && InPortal(core)
                        && socialRequests.TryGetValue(uri, out var socialMethod)
                        && (args.Request.Method == socialMethod || args.Request.Method == "OPTIONS"))
                    {
                        if (args.Request.Method == socialMethod)
                            socialRequests.Remove(uri);
                        return;
                    }
                    if (generation == revision && current.CanSelectRole && InPortal(core) && allowedRoleChange == uri
                        && args.Request.Method is "POST" or "OPTIONS")
                    {
                        if (args.Request.Method == "POST")
                            allowedRoleChange = null;
                        return;
                    }
                    if (current.AllowsApiRequest(uri, args.Request.Method, allowSignIn: savedCookies is null))
                        return;
                }
                args.Response = core.Environment.CreateWebResourceResponse(null, 403, "Forbidden", "");
            };
            var statusRequested = false;
            var bindingsRequested = false;
            var jobsRequested = false;
            var cookiesSaved = false;
            core.NavigationCompleted += async (_, args) =>
            {
                if (!args.IsSuccess || statusRequested || generation != revision || !InPortal(core))
                    return;
                statusRequested = true;
                await ReadOfficialEndpointAsync(core, RisingStonesSession.StatusUrl);
            };
            core.WebResourceResponseReceived += async (_, args) =>
            {
                if (generation != revision || !InPortal(core) || args.Request.Method != "GET"
                    || !Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var uri) || uri == jobLoginCheckUri)
                    return;
                var login = RisingStonesSession.IsLoginStatus(uri);
                if (!login && !RisingStonesSession.IsBindingStatus(uri))
                    return;

                try
                {
                    var status = args.Response.StatusCode;
                    var bytes = status is 200 or 403 ? await ReadResponseAsync(args.Response, 64 * 1024) : null;
                    if (generation != revision || !InPortal(core))
                        return;
                    if (current.ObserveAuthenticationFailure(status, bytes) || status != 200 || bytes is null)
                        return;
                    if (login)
                    {
                        current.ObserveLogin(bytes, ticketOnlyProfile);
                        if (!cookiesSaved && current.CanSelectRole)
                        {
                            cookiesSaved = true;
                            await SaveVerifiedCookiesAsync(core, current, revision);
                        }
                        if (generation != revision)
                            return;
                        if (!bindingsRequested && current.Snapshot.State is "connected" or "unbound")
                        {
                            bindingsRequested = true;
                            await ReadOfficialEndpointAsync(core, RisingStonesSession.BindingsUrl);
                        }
                    }
                    else
                        current.ObserveBindings(bytes);

                    if (!jobsRequested && generation == revision && current.Snapshot is { State: "connected", JobsStatus: "idle" })
                    {
                        jobsRequested = true;
                        await ReadJobsAsync();
                    }
                }
                catch (Exception ex) when (ex is COMException or IOException or InvalidOperationException)
                {
                    // Navigation or closing the WebView can invalidate the response stream.
                }
            };
            core.Navigate(entry.AbsoluteUri);
            return true;
        }
        catch (Exception ex) when (ex is COMException or IOException or InvalidOperationException or ArgumentException)
        {
            if (generation == revision)
                Close();
            return false;
        }
        finally
        {
            if (generation == revision)
                opening = false;
        }
    }

    private async Task SaveVerifiedCookiesAsync(CoreWebView2 core, RisingStonesSession current, int revision)
    {
        if (saveCookies is not { } save || !current.CanSelectRole)
            return;
        try
        {
            var cookies = new Dictionary<(string Host, string Path, string Name), SavedCommunityCookie>();
            foreach (var uri in new[] { new Uri(RisingStonesSession.StatusUrl), new Uri(RisingStonesSession.ProfileUrl), RisingStonesSession.Portal })
            {
                var entries = await core.CookieManager.GetCookiesAsync(uri.AbsoluteUri);
                if (generation != revision || !current.CanSelectRole)
                    return;
                foreach (var entry in entries)
                {
                    var expires = entry.IsSession ? (DateTimeOffset?)null : DateTimeOffset.FromUnixTimeSeconds((long)entry.Expires);
                    var cookie = new SavedCommunityCookie(entry.Name, entry.Value, uri.Host, entry.Path, entry.IsHttpOnly,
                        expires, (int)entry.SameSite);
                    if (cookie.IsUsable(DateTimeOffset.UtcNow))
                        cookies.TryAdd((cookie.Domain, cookie.Path, cookie.Name), cookie);
                }
            }
            await save(cookies.Values.ToArray());
        }
        catch (Exception ex) when (ex is COMException or IOException or InvalidOperationException or ArgumentException)
        {
            // The verified WebView session can continue if cookies cannot be saved.
        }
    }

    private async Task WaitForSessionAsync(int revision, RisingStonesSession current)
    {
        await Task.Delay(TimeSpan.FromSeconds(18));
        if (generation == revision && current.Snapshot.State == "starting")
            current.RequireConfirmation();
    }

    private static bool InPortal(CoreWebView2 core) =>
        Uri.TryCreate(core.Source, UriKind.Absolute, out var source) && RisingStonesSession.IsPortal(source);

    private static Uri OfficialRequest(string url) => new(url + (url.Contains('?') ? '&' : '?')
        + "tempsuid=" + Guid.NewGuid().ToString("D"));

    private async Task<byte[]?> FetchOfficialAsync(CoreWebView2 core, Uri request, IReadOnlyDictionary<string, string>? form = null)
    {
        var method = form is null ? "GET" : "POST";
        var revision = generation;
        var current = session;
        var response = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        async void Receive(CoreWebView2 sender, CoreWebView2WebResourceResponseReceivedEventArgs args)
        {
            if (args.Request.Method != method || !Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var uri) || uri != request)
                return;
            try
            {
                var status = args.Response.StatusCode;
                var bytes = status is 200 or 403 ? await ReadResponseAsync(args.Response, RisingStonesSession.MaxProfileBytes) : null;
                if (generation != revision || !InPortal(sender) || current?.ObserveAuthenticationFailure(status, bytes) == true)
                    response.TrySetResult(null);
                else
                    response.TrySetResult(status == 200 ? bytes : null);
            }
            catch (Exception ex) when (ex is COMException or IOException or InvalidOperationException)
            {
                response.TrySetResult(null);
            }
        }

        core.WebResourceResponseReceived += Receive;
        try
        {
            var address = JsonSerializer.Serialize(request.AbsoluteUri);
            var body = form is null ? "" : ", body: new URLSearchParams(" + JsonSerializer.Serialize(form) + ")";
            await core.ExecuteScriptAsync($$"""
                void fetch({{address}}, { method: '{{method}}', credentials: 'include', cache: 'no-store',
                  signal: AbortSignal.timeout(15000){{body}} }).catch(() => {})
                """);
            return await response.Task.WaitAsync(TimeSpan.FromSeconds(16));
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException or TimeoutException)
        {
            return null;
        }
        finally
        {
            // Closing the controller releases its event handlers.
            if (generation == revision)
                core.WebResourceResponseReceived -= Receive;
        }
    }

    private static async Task<byte[]?> ReadResponseAsync(CoreWebView2WebResourceResponseView response, int maxLength)
    {
        using var content = await response.GetContentAsync();
        if (content is null)
            return null;
        using var stream = content.AsStreamForRead();
        var bytes = new byte[maxLength + 1];
        var count = await stream.ReadAtLeastAsync(bytes, bytes.Length, false);
        return count == bytes.Length ? null : bytes[..count];
    }

    private static async Task ReadOfficialEndpointAsync(CoreWebView2 core, string address)
    {
        try
        {
            await core.ExecuteScriptAsync($$"""
                void fetch('{{address}}', { credentials: 'include', cache: 'no-store' }).catch(() => {})
                """);
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            // The WebView may already have been closed or navigated away.
        }
    }

    private void Close()
    {
        generation++;
        var browser = controller;
        controller = null;
        opening = false;
        jobReadUri = null;
        jobLoginCheckUri = null;
        allowedRoleChange = null;
        socialRequests.Clear();
        selectingRole = false;
        browser?.Close();
    }
}
