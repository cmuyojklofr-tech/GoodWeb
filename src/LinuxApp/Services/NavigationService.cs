using System.Globalization;
using System.Net;

namespace GoodWeb.Linux.Services;

public sealed class NavigationService
{
    private const string DefaultSearchUrlTemplate = "https://duckduckgo.com/?q={0}";

    public NavigationInputResult ResolveAddressInput(string? raw)
    {
        var input = raw?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(input))
        {
            return new NavigationInputResult(null, string.Empty, false);
        }

        var direct = TryBuildUri(input);
        if (direct is not null && LooksLikeUrlInput(input, direct))
        {
            return new NavigationInputResult(direct, direct.Host, true);
        }

        var searchUri = new Uri(string.Format(
            CultureInfo.InvariantCulture,
            DefaultSearchUrlTemplate,
            Uri.EscapeDataString(input)));

        var shortTerm = input.Length > 24 ? input[..24] + "..." : input;
        return new NavigationInputResult(searchUri, $"搜尋：{shortTerm}", false);
    }

    public Uri? TryBuildUri(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var normalized = raw.Trim();
        if (!normalized.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            && !normalized.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            normalized = "https://" + normalized;
        }

        return Uri.TryCreate(normalized, UriKind.Absolute, out var uri) ? uri : null;
    }

    private static bool LooksLikeUrlInput(string input, Uri uri)
    {
        var host = uri.Host;
        if (string.IsNullOrWhiteSpace(host))
        {
            return false;
        }

        if (host.Contains('.', StringComparison.Ordinal)
            || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || IPAddress.TryParse(host, out _))
        {
            return true;
        }

        return input.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || input.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
    }
}

public sealed record NavigationInputResult(Uri? Uri, string DisplayName, bool IsDirectUrl);
