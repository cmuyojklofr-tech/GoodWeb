using System.Collections.ObjectModel;
using System.Linq;

namespace GoodWeb.Diagnostics.ViewModels;

public sealed class DiagnosticsStore
{
    public ObservableCollection<SiteDiagnosticsItem> Items { get; } = [];

    public SiteDiagnosticsItem GetOrCreate(Guid siteId, string workspaceId, string displayName)
    {
        var found = Items.FirstOrDefault(x => x.SiteId == siteId);
        if (found is not null)
        {
            return found;
        }

        found = new SiteDiagnosticsItem
        {
            SiteId = siteId,
            WorkspaceId = workspaceId,
            DisplayName = displayName,
        };

        Items.Add(found);
        return found;
    }
}
