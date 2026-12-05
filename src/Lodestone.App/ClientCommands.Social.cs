using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lodestone.Core.Community;

namespace Lodestone.App;

internal sealed partial class ClientCommands
{
    private SocialUnreadWatch? socialUnreadWatch;

    public Task<SocialResult<SocialPage<SocialPost>>> GetSocialFeed(string contentId, bool company, int page) =>
        UseSocial<SocialPage<SocialPost>>(contentId, async read =>
        {
            if (!company)
                return Parse(await read.ReadAsync(SocialRequest.Feed(page)), data => RisingStonesSocial.Posts(data, page));
            var (checkedRole, companyId) = await read.CompanyIdAsync();
            if (!checkedRole)
                return new(Error: "无法读取所选角色的部队。");
            return companyId is not null && SocialRequest.CompanyFeed(companyId, page) is { } request
                ? Parse(await read.ReadAsync(request), data => RisingStonesSocial.Posts(data, page)) : new(new([], false));
        });

    public Task<SocialResult<IReadOnlyList<SocialPerson>>> GetSocialFriends(string contentId) =>
        UseSocial<IReadOnlyList<SocialPerson>>(contentId, async read =>
        {
            var recommended = read.ReadAsync(SocialRequest.GameFriends);
            var people = new List<SocialPerson>();
            for (var page = 1; ; page++)
            {
                if (await read.ReadAsync(SocialRequest.Following(page)) is not { } data || RisingStonesSocial.Following(data, page) is not { } following)
                    return new(Error: "暂时无法读取石之家好友。");
                people.AddRange(following.Items);
                if (!following.More || following.Items.Count == 0)
                    break;
            }
            if (await recommended is { } friends && RisingStonesSocial.GameFriends(friends) is { } gameFriends)
                people.AddRange(gameFriends);
            return new(people.DistinctBy(person => person.Id ?? $"{person.World}/{person.Name}").ToArray());
        });

    public Task<SocialResult<SocialCompanyView>> GetSocialCompany(string contentId) =>
        UseSocial<SocialCompanyView>(contentId, async read =>
        {
            var (checkedRole, companyId) = await read.CompanyIdAsync();
            if (!checkedRole)
                return new(Error: "无法读取所选角色的部队。");
            return companyId is not null && SocialRequest.Company(companyId) is { } request
                ? Parse(await read.ReadAsync(request), data => RisingStonesSocial.Company(data) is { } company ? new SocialCompanyView(company) : null)
                : new(new(null));
        });

    public Task<SocialResult<IReadOnlyList<SocialPerson>>> GetSocialMembers(string contentId) =>
        UseSocial<IReadOnlyList<SocialPerson>>(contentId, async read =>
        {
            var (checkedRole, companyId) = await read.CompanyIdAsync();
            if (!checkedRole || companyId is null || SocialRequest.Members(companyId) is not { } request)
                return new(Error: "无法读取所选角色的部队成员。");
            return Parse(await read.ReadAsync(request), RisingStonesSocial.Members);
        });

    public Task<SocialResult<SocialPage<SocialMention>>> GetSocialInbox(string contentId, int page) =>
        UseSocial(contentId, async read => Parse(await read.ReadAsync(SocialRequest.Inbox(page)), data => RisingStonesSocial.Mentions(data, page)));

    public Task<SocialResult<SocialUnread>> GetSocialUnread(string contentId) => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        if (FindSocialScope(contentId) is not { } scope)
            return new SocialResult<SocialUnread>(Error: "请先登录石之家并同步所选角色。");

        var watch = Volatile.Read(ref socialUnreadWatch);
        if (watch?.Scope != scope)
        {
            StopSocialUnreadWatch();
            watch = new SocialUnreadWatch(scope);
            Volatile.Write(ref socialUnreadWatch, watch);
            _ = MonitorSocialUnreadAsync(watch);
        }
        return await ReadSocialUnreadAsync(watch);
    });

    private async Task MonitorSocialUnreadAsync(SocialUnreadWatch watch)
    {
        while (await watch.Timer.WaitForNextTickAsync().ConfigureAwait(false))
        {
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                if (!ReferenceEquals(watch, Volatile.Read(ref socialUnreadWatch)))
                    return;
                if (FindSocialScope(watch.Scope.ContentId) != watch.Scope)
                    StopSocialUnreadWatch();
                else
                    await ReadSocialUnreadAsync(watch);
            }).ConfigureAwait(false);
        }
    }

    private async Task<SocialResult<SocialUnread>> ReadSocialUnreadAsync(SocialUnreadWatch watch)
    {
        var request = ++watch.Request;
        var result = await UseSocial(watch.Scope.ContentId,
            async read => Parse(await read.ReadAsync(SocialRequest.Unread), RisingStonesSocial.Unread));
        if (request == watch.Request && ReferenceEquals(watch, Volatile.Read(ref socialUnreadWatch)) && result.Data is { } unread)
        {
            var count = Math.Max(0, unread.Count);
            Volatile.Write(ref watch.Count, count);
            var sent = watch.Scope.Connection.NotifiedUnread;
            var previous = sent.GetValueOrDefault(watch.Scope.Role);
            if (count <= previous || socialNotifications.TryShow(count - previous))
                sent[watch.Scope.Role] = count;
        }
        return result;
    }

    private int CachedSocialUnread(CommunityConnection connection, CommunityCharacter role) =>
        Volatile.Read(ref socialUnreadWatch) is { } watch && ReferenceEquals(watch.Scope.Connection, connection) && watch.Scope.Role == role
            ? Volatile.Read(ref watch.Count) : 0;

    private void StopSocialUnreadWatch() => Interlocked.Exchange(ref socialUnreadWatch, null)?.Timer.Dispose();

    public async Task<string?> SendSocialMention(string contentId, string recipientId, string encodedName, string encodedBody)
    {
        if (encodedBody is null || encodedBody.Length > 2000 || encodedName is null || encodedName.Length > 600)
            return "消息格式无效。";
        string body;
        try { body = new UTF8Encoding(false, true).GetString(Convert.FromBase64String(encodedBody)); }
        catch (Exception ex) when (ex is FormatException or DecoderFallbackException) { return "消息格式无效。"; }
        if (SocialRequest.CreateMention(recipientId, Uri.UnescapeDataString(encodedName), body) is not { } request)
            return "消息或收件人无效。";
        var result = await UseSocial<string>(contentId, async read => await read.ReadAsync(request) is not null
            ? new("已发送") : new(Error: "未能确认发送结果，请在石之家检查动态后再试。"));
        return result.Error;
    }

    private Task<SocialResult<T>> UseSocial<T>(string contentId, Func<SocialReader, Task<SocialResult<T>>> action) where T : class =>
        MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (FindSocialScope(contentId) is not { } scope)
                return new SocialResult<T>(Error: "请先登录石之家并同步所选角色。");

            bool IsCurrent() => FindSocialScope(contentId) == scope;
            var result = await action(new SocialReader(browser, scope.Role, IsCurrent));
            return IsCurrent() ? result : new SocialResult<T>(Error: "石之家会话或角色已变化，请重试。");
        });

    private SocialScope? FindSocialScope(string contentId) =>
        Volatile.Read(ref community) is { } active && game.FindCommunityCharacter(contentId) is { } selection
            && ReferenceEquals(selection.Owner, active.Owner) && active.Session.HasSelectedRole(selection.Character)
            ? new(active, selection.Character, contentId) : null;

    private static SocialResult<T> Parse<T>(JsonElement? response, Func<JsonElement, T?> parse) where T : class =>
        response is { } data && parse(data) is { } value ? new(value) : new(Error: "暂时无法读取石之家数据。");

    private sealed class SocialReader(CommunityBrowser browser, CommunityCharacter role, Func<bool> isCurrent)
    {
        internal async Task<JsonElement?> ReadAsync(SocialRequest request) =>
            RisingStonesSocial.Read(await browser.SocialAsync(request, role, isCurrent));

        internal async Task<(bool CheckedRole, string? CompanyId)> CompanyIdAsync() =>
            await ReadAsync(SocialRequest.Binding) is { } data && RisingStonesSocial.TryCompanyId(data, role, out var id)
                ? (true, id) : (false, null);
    }

    private sealed record SocialScope(CommunityConnection Connection, CommunityCharacter Role, string ContentId);

    private sealed class SocialUnreadWatch(SocialScope scope)
    {
        internal SocialScope Scope { get; } = scope;
        internal PeriodicTimer Timer { get; } = new(TimeSpan.FromMinutes(5));
        internal int Count;
        internal int Request;
    }
}

internal sealed record SocialResult<T>(
    [property: JsonPropertyName("data")] T? Data = null,
    [property: JsonPropertyName("error")] string? Error = null) where T : class;
internal sealed record SocialCompanyView([property: JsonPropertyName("company")] SocialCompany? Company);
