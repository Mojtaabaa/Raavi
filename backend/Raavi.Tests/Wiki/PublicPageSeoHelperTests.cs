using System.Text.Json;
using Raavi.Wiki.Application;

namespace Raavi.Tests.Wiki;

public sealed class PublicPageSeoHelperTests
{
    [Fact]
    public void MeasureDisplayLengths_flags_long_title_and_short_description()
    {
        var title = new string('x', 61);
        var lengths = PublicPageSeoHelper.MeasureDisplayLengths(title, "Page", "hi", null);
        Assert.Equal(61, lengths.TitleLength);
        Assert.True(lengths.TitleLong);
        Assert.True(lengths.DescriptionShort);
        Assert.False(lengths.DescriptionLong);
    }

    [Fact]
    public void CountImagesMissingAlt_counts_null_alt()
    {
        using var doc = JsonDocument.Parse("""
            {"doc":{"type":"doc","content":[{"type":"image","attrs":{"alt":null}},{"type":"image","attrs":{"alt":"ok"}}]}}
            """);
        Assert.Equal(1, PublicPageSeoHelper.CountImagesMissingAlt(doc.RootElement));
    }

    [Fact]
    public void BuildRobotsContent_respects_index_and_noarchive()
    {
        Assert.Equal("index,follow,noarchive", PublicPageSeoHelper.BuildRobotsContent(true, true, false));
        Assert.Equal("noindex,nofollow", PublicPageSeoHelper.BuildRobotsContent(true, false, true));
    }
}