using GoodWeb.Core.Domain;
using GoodWeb.Diagnostics.ViewModels;

namespace GoodWeb.App.ViewModels;

public sealed class SiteViewModel : ObservableObject
{
    public const string DefaultFaviconSource = "pack://application:,,,/Assets/LogoNocolorDisplay.png";

    private string _workspaceId;
    private string _displayName;
    private Uri _url;
    private SiteLifecycleState _state;
    private DateTimeOffset _lastActiveUtc;
    private DateTimeOffset _lastEventUtc;
    private bool _isSuspended;
    private MemoryTargetMode _memoryTarget;
    private int? _browserProcessId;
    private string _lastError = string.Empty;
    private string _resourceSummary = string.Empty;
    private bool _isPinned;
    private bool _freezeFlash;
    private string _faviconSource = string.Empty;
    private SiteLifecycleState? _intendedState;
    private DateTimeOffset? _lastTransitionIntentUtc;
    private DateTimeOffset? _lastTransitionCommitUtc;
    private string _lastTransitionOperationId = string.Empty;
    private string _lastTransitionIdempotencyKey = string.Empty;

    public SiteViewModel(SiteContainerRecord model)
    {
        SiteId = model.SiteId;
        _workspaceId = model.WorkspaceId;
        _displayName = model.DisplayName;
        _url = model.Url;
        _state = model.State;
        _lastActiveUtc = model.LastActiveUtc;
        _lastEventUtc = model.LastEventUtc;
        _isSuspended = model.IsSuspended;
        _memoryTarget = model.MemoryTarget;
        _browserProcessId = model.BrowserProcessId;
        _lastError = model.LastError ?? string.Empty;
        _faviconSource = BuildFaviconSource(model.Url);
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
                if (string.IsNullOrWhiteSpace(_faviconSource)
                    || string.Equals(_faviconSource, DefaultFaviconSource, StringComparison.OrdinalIgnoreCase))
                {
                    FaviconSource = BuildFaviconSource(value);
                }
            }
        }
    }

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

    public DateTimeOffset LastActiveUtc
    {
        get => _lastActiveUtc;
        set => SetProperty(ref _lastActiveUtc, value);
    }

    public DateTimeOffset LastEventUtc
    {
        get => _lastEventUtc;
        set => SetProperty(ref _lastEventUtc, value);
    }

    public bool IsSuspended
    {
        get => _isSuspended;
        set => SetProperty(ref _isSuspended, value);
    }

    public MemoryTargetMode MemoryTarget
    {
        get => _memoryTarget;
        set
        {
            if (SetProperty(ref _memoryTarget, value))
            {
                RaisePropertyChanged(nameof(MemoryTargetDisplay));
            }
        }
    }

    public int? BrowserProcessId
    {
        get => _browserProcessId;
        set => SetProperty(ref _browserProcessId, value);
    }

    public string LastError
    {
        get => _lastError;
        set => SetProperty(ref _lastError, value);
    }

    public string ResourceSummary
    {
        get => _resourceSummary;
        set => SetProperty(ref _resourceSummary, value);
    }

    public bool IsPinned
    {
        get => _isPinned;
        set => SetProperty(ref _isPinned, value);
    }

    public bool FreezeFlash
    {
        get => _freezeFlash;
        set => SetProperty(ref _freezeFlash, value);
    }

    public string FaviconSource
    {
        get => _faviconSource;
        set => SetProperty(ref _faviconSource, value);
    }

    public SiteLifecycleState? IntendedState
    {
        get => _intendedState;
        set
        {
            if (SetProperty(ref _intendedState, value))
            {
                RaisePropertyChanged(nameof(TransitionStateDisplay));
            }
        }
    }

    public DateTimeOffset? LastTransitionIntentUtc
    {
        get => _lastTransitionIntentUtc;
        set => SetProperty(ref _lastTransitionIntentUtc, value);
    }

    public DateTimeOffset? LastTransitionCommitUtc
    {
        get => _lastTransitionCommitUtc;
        set => SetProperty(ref _lastTransitionCommitUtc, value);
    }

    public string LastTransitionOperationId
    {
        get => _lastTransitionOperationId;
        set => SetProperty(ref _lastTransitionOperationId, value);
    }

    public string LastTransitionIdempotencyKey
    {
        get => _lastTransitionIdempotencyKey;
        set => SetProperty(ref _lastTransitionIdempotencyKey, value);
    }

    public string StateDisplay => ToStateText(State);

    public string MemoryTargetDisplay => ToMemoryTargetText(MemoryTarget);

    public string TransitionStateDisplay => IntendedState is null
        ? $"生效狀態: {StateDisplay}"
        : $"意圖: {ToStateText(IntendedState.Value)} / 生效: {StateDisplay}";

    private static string ToStateText(SiteLifecycleState state) => state switch
    {
        SiteLifecycleState.Active => "前台",
        SiteLifecycleState.KeepAliveLowMem => "省記憶體",
        SiteLifecycleState.Suspended => "凍結",
        SiteLifecycleState.Unplugged => "卸載",
        _ => state.ToString(),
    };

    private static string ToMemoryTargetText(MemoryTargetMode target) => target switch
    {
        MemoryTargetMode.Normal => "正常",
        MemoryTargetMode.Low => "低",
        MemoryTargetMode.Unknown => "未知",
        _ => target.ToString(),
    };

    private static string BuildFaviconSource(Uri? uri)
    {
        return DefaultFaviconSource;
    }
}
