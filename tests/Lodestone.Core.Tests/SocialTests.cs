using Lodestone.Core.Community;
using Xunit;

namespace Lodestone.Core.Tests;

public sealed class SocialTests
{
    [Fact]
    public void PublishesAnEscapedBodyAndPassesTheRecipientInTheForm()
    {
        var request = Assert.IsType<SocialRequest>(SocialRequest.CreateMention("12345", "示例朋友", "纯正文\n<石之家>"));
        Assert.Equal("https://apiff14risingstones.web.sdo.com/api/home/dynamic/create", request.Url);
        Assert.NotNull(request.Form);
        Assert.Equal("12345", request.Form["atInfo[0][uuid]"]);
        Assert.Equal("示例朋友", request.Form["atInfo[0][character_name]"]);
        Assert.Equal("1", request.Form["scope"]);
        Assert.Equal("<p>纯正文<br>&lt;石之家&gt;</p>", request.Form["content"]);
        Assert.True(Guid.TryParse(request.Form["tempsuid"], out _));
        Assert.NotNull(RisingStonesSocial.Read("""{"code":10000}"""u8.ToArray()));
    }

    [Fact]
    public void ReadsMentionRowsWithoutAnIdAndUsesTheOriginalDynamicBody()
    {
        var data = RisingStonesSocial.Read("""
            {"code":10000,"data":{"count":"1","rows":[{"uuid":"12345","character_name":"示例朋友","group_name":"示例世界",
            "created_at":"2026-12-04 11:01:00","from":1,"from_id":"88","from_root_id":"0","content":"@示例角色",
            "dynamic_content":"<p>内容<br>另起一行</p>"}]}}
            """u8.ToArray());
        Assert.NotNull(data);
        var page = RisingStonesSocial.Mentions(data.Value, 1);
        Assert.NotNull(page);
        Assert.False(page.More);
        var mention = Assert.Single(page.Items);
        Assert.Equal("12345", mention.Sender.Id);
        Assert.Equal("内容\n另起一行", mention.Body);
    }

    [Fact]
    public void BindsTheCompanyToTheSelectedRoleAndPreservesNoticeSymbols()
    {
        var binding = RisingStonesSocial.Read("""
            {"code":10000,"data":{"character_name":"示例角色","area_name":"示例大区","group_name":"示例世界",
            "characterDetail":{"fc_id":"9388457110695576365"}}}
            """u8.ToArray());
        Assert.NotNull(binding);
        Assert.False(RisingStonesSocial.TryCompanyId(binding.Value, new("示例角色", "其他大区", "示例世界"), out _));
        Assert.True(RisingStonesSocial.TryCompanyId(binding.Value, new("示例角色", "示例大区", "示例世界"), out var id));
        Assert.Equal("9388457110695576365", id);

        var guild = RisingStonesSocial.Read("""
            {"code":10000,"data":{"guild_id":"9388457110695576365","guild_name":"示例部队","guild_rank":"30.0",
            "guild_board":"\ue05d <STAR>\n\ue034","guild_pic":"https://ff14risingstones.gcloud.com.cn/avatar/sample.png"}}
            """u8.ToArray());
        Assert.NotNull(guild);
        var company = RisingStonesSocial.Company(guild.Value);
        Assert.NotNull(company);
        Assert.Equal("30", company.Rank);
        Assert.Equal("\ue05d <STAR>\n\ue034", company.Notice);
        Assert.NotNull(company.Logo);
    }
}
