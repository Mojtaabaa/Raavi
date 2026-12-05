using Raavi.Wiki.Editor;

namespace Raavi.Tests.Wiki;

public sealed class PdfExtractedTextNormalizerTests
{
    [Theory]
    [InlineData("یدربراک", "کاربردی")]
    [InlineData("هدافتسا", "استفاده")]
    [InlineData("نابز", "زبان")]
    [InlineData("لدم", "مدل")]
    public void Reorders_reversed_persian_word_runs(string reversed, string expected)
    {
        var actual = PdfExtractedTextNormalizer.Normalize(reversed);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Leaves_english_unchanged()
    {
        const string line = "TECHNICAL ENCYCLOPEDIA / AI ENGINEERING";
        Assert.Equal(line, PdfExtractedTextNormalizer.Normalize(line));
    }

    [Fact]
    public void Fixes_mixed_latin_and_reversed_persian_token()
    {
        const string input = "GUIDE / 01یدربراک";
        var actual = PdfExtractedTextNormalizer.Normalize(input);
        Assert.Contains("کاربردی", actual, StringComparison.Ordinal);
        Assert.Contains("GUIDE", actual, StringComparison.Ordinal);
    }
}