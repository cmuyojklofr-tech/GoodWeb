using GoodWeb.Core.Domain;

namespace GoodWeb.App.Models;

public sealed record SiteCombatSnapshot(
    Guid SiteId,
    string DisplayName,
    string WorkspaceId,
    SiteLifecycleState State,
    string FaviconSource,
    string SourceUrl);
