using Raavi.Wiki.Editor;

namespace Raavi.Tests.Wiki;

public sealed class EmbedMediaTests
{
    [Theory]
    [InlineData("youtube", "dQw4w9WgXcQ", "youtube-nocookie.com/embed/dQw4w9WgXcQ")]
    [InlineData("vimeo", "123456789", "player.vimeo.com/video/123456789")]
    [InlineData("openstreetmap", "35.7,51.4", "openstreetmap.org/export/embed")]
    [InlineData("googlemaps", "https://www.google.com/maps/embed?pb=test", "google.com/maps/embed")]
    public void Allowlisted_providers_build_safe_src(string provider, string reference, string expectedHostFragment)
    {
        var src = EmbedMedia.BuildEmbedSrc(provider, reference);
        Assert.NotNull(src);
        Assert.Contains(expectedHostFragment, src, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("javascript:", src, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("youtube", "not valid")]
    [InlineData("vimeo", "abc")]
    [InlineData("googlemaps", "https://evil.example/x")]
    public void Invalid_references_return_null(string provider, string reference)
    {
        Assert.Null(EmbedMedia.BuildEmbedSrc(provider, reference));
    }

    [Fact]
    public void Validate_throws_for_invalid_embed()
    {
        Assert.Throws<Raavi.Domain.Common.DomainException>(() => EmbedMedia.Validate("youtube", "bad id"));
    }
}