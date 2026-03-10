using GoodWeb.Core.Policies;

namespace GoodWeb.Core.Tests;

public sealed class UrlSanitizerTests
{
    [Fact]
    public void Sanitize_Default_RemovesQueryAndFragment()
    {
        var uri = new Uri("https://example.com/path?a=1#frag");
        var value = UrlSanitizer.Sanitize(uri);
        Assert.Equal("https://example.com/path", value);
    }

    [Fact]
    public void Sanitize_OptIn_IncludesQueryAndFragment()
    {
        var uri = new Uri("https://example.com/path?a=1#frag");
        var value = UrlSanitizer.Sanitize(uri, includeQuery: true, includeFragment: true);
        Assert.Equal("https://example.com/path?a=1#frag", value);
    }
}
