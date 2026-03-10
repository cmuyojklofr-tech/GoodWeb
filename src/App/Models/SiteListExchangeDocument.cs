namespace GoodWeb.App.Models;

public sealed class SiteListExchangeDocument
{
    public int SchemaVersion { get; set; } = 1;

    public List<SiteListExchangeItem> Sites { get; set; } = [];
}

public sealed class SiteListExchangeItem
{
    public string Name { get; set; } = string.Empty;

    public string Url { get; set; } = string.Empty;

    public string WorkspaceId { get; set; } = "default";

    public bool IsPinned { get; set; }
}
