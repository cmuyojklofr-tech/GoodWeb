using GoodWeb.Core.Domain;
using GoodWeb.Linux.Services;

namespace GoodWeb.Linux.ViewModels;

public sealed class LinuxSiteViewModel : ObservableObject
{
    private string _workspaceId;
    private string _displayName;
    private Uri _url;
    private SiteLifecycleState _state;
    private DateTimeOffset _lastOpenedUtc;
    private string _lastError = string.Empty;

    public LinuxSiteViewModel(SiteContainerRecord model)
    {
        SiteId = model.SiteId;
        _workspaceId = model.WorkspaceId;
        _displayName = model.DisplayName;
        _url = model.Url;
        _state = model.State;
        _lastOpenedUtc = model.LastActiveUtc;
    }

    public Guid SiteId { get; }

    public string WorkspaceId
    {
        get => _workspaceId;
        set => SetProperty(ref _workspaceId, value);
    }

    public string DisplayName
    {
        get => _displayName;
        set => SetProperty(ref _displayName, value);
    }

    public Uri Url
    {
        get => _url;
        set
        {
            if (SetProperty(ref _url, value))
            {
                RaisePropertyChanged(nameof(Host));
            }
        }
    }

    public string Host => Url.Host;

    public SiteLifecycleState State
    {
        get => _state;
        set
        {
            if (SetProperty(ref _state, value))
            {
                RaisePropertyChanged(nameof(StateDisplay));
            }
        }
    }

    public DateTimeOffset LastOpenedUtc
    {
        get => _lastOpenedUtc;
        set
        {
            if (SetProperty(ref _lastOpenedUtc, value))
            {
                RaisePropertyChanged(nameof(LastOpenedDisplay));
            }
        }
    }

    public string LastOpenedDisplay => LastOpenedUtc == default
        ? "未開啟"
        : LastOpenedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");

    public string LastError
    {
        get => _lastError;
        set => SetProperty(ref _lastError, value);
    }

    public string StateDisplay => State switch
    {
        SiteLifecycleState.Active => "Active",
        SiteLifecycleState.KeepAliveLowMem => "Low Memory",
        SiteLifecycleState.Suspended => "Suspended",
        SiteLifecycleState.Unplugged => "Unplugged",
        _ => State.ToString(),
    };
}
