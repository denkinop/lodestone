using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Lodestone.Core.Community;

public sealed record SocialPerson(
    [property: JsonPropertyName("id")] string? Id, [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("world")] string? World, [property: JsonPropertyName("avatar")] string? Avatar);
public sealed record SocialCompany(
    [property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("world")] string? World, [property: JsonPropertyName("logo")] string? Logo,
    [property: JsonPropertyName("tag")] string? Tag, [property: JsonPropertyName("description")] string? Description,
    [property: JsonPropertyName("notice")] string? Notice, [property: JsonPropertyName("members")] int Members,
    [property: JsonPropertyName("activeMembers")] int ActiveMembers, [property: JsonPropertyName("rank")] string? Rank,
    [property: JsonPropertyName("grandCompany")] string? GrandCompany, [property: JsonPropertyName("house")] string? House);
public sealed record SocialPost(
    [property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("author")] SocialPerson Author,
    [property: JsonPropertyName("time")] string? Time, [property: JsonPropertyName("title")] string? Title,
    [property: JsonPropertyName("body")] string Body, [property: JsonPropertyName("images")] IReadOnlyList<string> Images,
    [property: JsonPropertyName("likes")] int Likes, [property: JsonPropertyName("comments")] int Comments);
public sealed record SocialMention(
    [property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("sender")] SocialPerson Sender,
    [property: JsonPropertyName("time")] string? Time, [property: JsonPropertyName("body")] string Body);
public sealed record SocialPage<T>(
    [property: JsonPropertyName("items")] IReadOnlyList<T> Items, [property: JsonPropertyName("more")] bool More);
public sealed record SocialUnread([property: JsonPropertyName("count")] int Count);

public sealed record SocialRequest
{
    private const string Api = "https://apiff14risingstones.web.sdo.com/api/home/";

    private SocialRequest(string url, Dictionary<string, string>? form = null)
    {
        Url = url;
        Form = form;
    }

    public string Url { get; }
    public IReadOnlyDictionary<string, string>? Form { get; }
    public static SocialRequest Binding { get; } = new(RisingStonesSession.BindingsUrl);
    public static SocialRequest GameFriends { get; } = new(Api + "userRelation/getUnFollowFriend");
    public static SocialRequest Unread { get; } = new(Api + "sysMsg/getTip");
    public static SocialRequest Following(int page) => new(Api + "userRelation/followList?" + Pagination(page, 50));
    public static SocialRequest Feed(int page) => new(Api + "dynamic/getFollowDynamicList?" + Pagination(page, 10));
    public static SocialRequest Inbox(int page) => new(Api + "sysMsg/atMyMsg?" + Pagination(page, 10));
    public static SocialRequest? Company(string id) => ForCompany("getGuildInfo", id);
    public static SocialRequest? Members(string id) => ForCompany("getGuildMember", id);
    public static SocialRequest? CompanyFeed(string id, int page) => ForCompany("guildMemberDynamic", id, "&" + Pagination(page, 10));

    public static SocialRequest? CreateMention(string recipientId, string name, string content)
    {
        if (!RisingStonesSocial.IsNumericId(recipientId) || string.IsNullOrWhiteSpace(name) || name.Length > 64
            || string.IsNullOrWhiteSpace(content) || content.Length > 500)
            return null;
        return new(Api + "dynamic/create", new()
        {
            ["atInfo[0][uuid]"] = recipientId,
            ["atInfo[0][character_name]"] = name,
            ["content"] = "<p>" + WebUtility.HtmlEncode(content.Trim()).ReplaceLineEndings("<br>") + "</p>",
            // Match the portal's public setting so a mention can reach a recipient outside the mutual follows.
            ["scope"] = "1",
            ["pic_url"] = "",
            ["tempsuid"] = Guid.NewGuid().ToString("D")
        });
    }

    private static SocialRequest? ForCompany(string endpoint, string id, string query = "") =>
        RisingStonesSocial.IsNumericId(id) ? new(Api + "guild/" + endpoint + "?guild_id=" + id + query) : null;

    private static string Pagination(int page, int size) => FormattableString.Invariant($"page={Math.Max(1, page)}&limit={size}");
}

public static partial class RisingStonesSocial
{
    public static JsonElement? Read(byte[]? body)
    {
        if (body is null || body.Length > RisingStonesSession.MaxProfileBytes)
            return null;
        try
        {
            using var json = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 24 });
            var root = json.RootElement;
            if (Text(root, "code") is not ("10000" or "10002"))
                return null;
            var data = Field(root, "data");
            return data.ValueKind == JsonValueKind.Undefined ? data : data.Clone();
        }
        catch (JsonException) { return null; }
    }

    public static bool TryCompanyId(JsonElement data, CommunityCharacter role, out string? id)
    {
        id = null;
        if (Text(data, "character_name") != role.Character || Text(data, "area_name") != role.Area
            || Text(data, "group_name") != role.World || Field(data, "characterDetail") is not { ValueKind: JsonValueKind.Object } detail)
            return false;
        var value = Text(detail, "fc_id");
        if (IsNumericId(value))
            id = value;
        return true;
    }

    public static SocialCompany? Company(JsonElement data) =>
        Text(data, "guild_id") is { } id && IsNumericId(id) && Text(data, "guild_name") is { } name
            ? new(id, name, Text(data, "group_name"), ImageUrl(Text(data, "guild_pic")), Text(data, "guild_tag"),
                Text(data, "guild_describe"), WebUtility.HtmlDecode(Text(data, "guild_board")), Count(data, "member_num"),
                Count(data, "active_member_num"), Rank(data), Text(data, "grand_parentname"), Text(data, "house_info"))
            : null;

    private static string? Rank(JsonElement data) => decimal.TryParse(Text(data, "guild_rank"), NumberStyles.Number,
        CultureInfo.InvariantCulture, out var rank) ? rank.ToString("0.##", CultureInfo.InvariantCulture) : null;

    public static SocialPage<SocialPost>? Posts(JsonElement data, int page) => Page(data, page, 10, Post);

    public static SocialPage<SocialPerson>? Following(JsonElement data, int page) => Page(data, page, 50, Person);

    public static IReadOnlyList<SocialPerson>? GameFriends(JsonElement data) => data.ValueKind == JsonValueKind.Array
        ? data.EnumerateArray().Where(row => Text(row, "recommend_type") == "游戏内好友").Select(Person).OfType<SocialPerson>().ToArray()
        : null;

    public static IReadOnlyList<SocialPerson>? Members(JsonElement data)
    {
        var registered = Field(data, "registered");
        var unregistered = Field(data, "unRegister");
        return registered.ValueKind != JsonValueKind.Undefined || unregistered.ValueKind != JsonValueKind.Undefined
            ? [.. People(registered), .. People(unregistered)] : null;
    }

    public static SocialUnread? Unread(JsonElement data) => Text(data, "atMsgNum") is null ? null : new(Count(data, "atMsgNum"));

    public static SocialPage<SocialMention>? Mentions(JsonElement data, int page) => Page(data, page, 10, Mention);

    private static SocialPost? Post(JsonElement row)
    {
        if (Text(row, "id") is not { } id || Person(row) is not { } author)
            return null;
        var linked = Field(row, "from_info");
        var rawBody = Text(row, "mask_content") ?? Text(linked, "content_pre");
        return new(id, author, Text(row, "created_at"), Text(linked, "title"), PlainText(rawBody),
            Images(Text(row, "pic_url"), Text(linked, "cover_pic"), rawBody), Count(row, "like_count"), Count(row, "comment_count"));
    }

    private static SocialMention? Mention(JsonElement row)
    {
        if (Person(row) is not { } sender || Text(row, "from_id") is not { } sourceId)
            return null;
        var time = Text(row, "created_at");
        var kind = Text(row, "from");
        var id = $"{kind}/{sourceId}/{time}/{sender.Id}";
        var body = (kind == "1" ? Text(row, "dynamic_content") : null) ?? Text(row, "content") ?? Text(row, "dynamic_content");
        return new(id, sender, time, PlainText(body));
    }

    private static SocialPerson? Person(JsonElement row) => Text(row, "character_name") is { } name
        ? new(IsNumericId(Text(row, "uuid")) ? Text(row, "uuid") : null, name, Text(row, "group_name"), ImageUrl(Text(row, "avatar"))) : null;

    private static SocialPerson[] People(JsonElement rows) => rows.ValueKind == JsonValueKind.Array
        ? rows.EnumerateArray().Select(Person).OfType<SocialPerson>().ToArray() : [];

    private static SocialPage<T>? Page<T>(JsonElement data, int page, int size, Func<JsonElement, T?> parse) where T : class
    {
        var rows = Field(data, "rows");
        if (rows.ValueKind != JsonValueKind.Array)
            return null;
        var items = rows.EnumerateArray().Select(parse).OfType<T>().ToArray();
        var more = Text(data, "count") is { } count && int.TryParse(count, out var total)
            ? total > (long)page * size : rows.GetArrayLength() >= size;
        return new(items, more);
    }

    internal static bool IsNumericId(string? value) => ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture,
        out var id) && id > 0;

    private static int Count(JsonElement node, string name) => int.TryParse(Text(node, name), NumberStyles.None,
        CultureInfo.InvariantCulture, out var count) ? count : 0;

    private static JsonElement Field(JsonElement node, string name) =>
        node.ValueKind == JsonValueKind.Object && node.TryGetProperty(name, out var value) ? value : default;

    private static string? Text(JsonElement node, string name)
    {
        var value = Field(node, name);
        var text = value.ValueKind is JsonValueKind.String or JsonValueKind.Number ? value.ToString().Trim() : null;
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static string PlainText(string? html)
    {
        var text = MarkupLineBreak().Replace(html ?? "", "\n");
        return WebUtility.HtmlDecode(MarkupTag().Replace(text, "")).Replace('\u00a0', ' ').Trim();
    }

    private static string[] Images(string? pictures, string? cover, string? html) => PictureUrl()
        .Matches((pictures ?? "") + "\n" + cover + "\n" + string.Join("\n", ImageTag().Matches(html ?? "")
            .Select(match => match.Groups[1].Value)))
        .Select(match => ImageUrl(match.Value)).OfType<string>().Distinct().Take(9).ToArray();

    private static string? ImageUrl(string? source)
    {
        var decoded = WebUtility.HtmlDecode(source);
        return Uri.TryCreate(decoded, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            && uri.IsDefaultPort && uri.UserInfo.Length == 0 && (uri.Host == "ff14risingstones.gcloud.com.cn"
                || uri.Host.EndsWith(".web.sdo.com", StringComparison.Ordinal)) ? uri.AbsoluteUri : null;
    }

    [GeneratedRegex(@"<\s*(?:br\b[^>]*|/\s*(?:p|div|li)\s*)>", RegexOptions.IgnoreCase)]
    private static partial Regex MarkupLineBreak();
    [GeneratedRegex(@"</?[a-z][^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex MarkupTag();
    [GeneratedRegex("<img\\b[^>]*\\ssrc\\s*=\\s*['\"]([^'\"]+)['\"]", RegexOptions.IgnoreCase)]
    private static partial Regex ImageTag();
    [GeneratedRegex("https://[^\\s,|;<>\\\"'\\]\\[]+", RegexOptions.IgnoreCase)]
    private static partial Regex PictureUrl();
}
