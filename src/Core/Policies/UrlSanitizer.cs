namespace GoodWeb.Core.Policies;

public static class UrlSanitizer
{
    public static string Sanitize(Uri? uri, bool includeQuery = false, bool includeFragment = false)
    {
        if (uri is null)
        {
            return string.Empty;
        }

        var builder = new UriBuilder(uri)
        {
            Query = includeQuery ? uri.Query.TrimStart('?') : string.Empty,
            Fragment = includeFragment ? uri.Fragment.TrimStart('#') : string.Empty,
        };

        return builder.Uri.GetLeftPart(UriPartial.Path)
            + (includeQuery && !string.IsNullOrWhiteSpace(builder.Query) ? builder.Query : string.Empty)
            + (includeFragment && !string.IsNullOrWhiteSpace(builder.Fragment) ? builder.Fragment : string.Empty);
    }
}
