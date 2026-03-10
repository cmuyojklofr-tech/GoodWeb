using GoodWeb.Core.Domain;

namespace GoodWeb.Diagnostics.ViewModels;

public sealed class SiteDiagnosticsItem : ObservableObject
{
    private SiteLifecycleState _state = SiteLifecycleState.Unplugged;
    private SiteLifecycleState? _intendedState;
    private string _urlSanitized = string.Empty;
    private DateTimeOffset _lastActiveUtc;
    private bool _isSuspended;
    private MemoryTargetMode _memoryTarget = MemoryTargetMode.Unknown;
    private int? _pid;
    private string _lastError = string.Empty;
    private DateTimeOffset _lastEventUtc;
    private string _attribution = "unknown";

    public Guid SiteId { get; init; }

    public string WorkspaceId { get; init; } = "default";

    public string DisplayName { get; init; } = string.Empty;

    public SiteLifecycleState State
    {
        get => _state;
        set
        {
            if (SetProperty(ref _state, value))
            {
                RaisePropertyChanged(nameof(StateDisplay));
                RaisePropertyChanged(nameof(TransitionDisplay));
            }
        }
    }

    public SiteLifecycleState? IntendedState
    {
        get => _intendedState;
        set
        {
            if (SetProperty(ref _intendedState, value))
            {
                RaisePropertyChanged(nameof(TransitionDisplay));
            }
        }
    }

    public string UrlSanitized
    {
        get => _urlSanitized;
        set => SetProperty(ref _urlSanitized, value);
    }

    public DateTimeOffset LastActiveUtc
    {
        get => _lastActiveUtc;
        set => SetProperty(ref _lastActiveUtc, value);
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

    public int? Pid
    {
        get => _pid;
        set => SetProperty(ref _pid, value);
    }

    public string LastError
    {
        get => _lastError;
        set => SetProperty(ref _lastError, value);
    }

    public DateTimeOffset LastEventUtc
    {
        get => _lastEventUtc;
        set => SetProperty(ref _lastEventUtc, value);
    }

    public string Attribution
    {
        get => _attribution;
        set
        {
            if (SetProperty(ref _attribution, value))
            {
                RaisePropertyChanged(nameof(AttributionDisplay));
            }
        }
    }

    public string StateDisplay => ToStateText(State);

    public string MemoryTargetDisplay => ToMemoryTargetText(MemoryTarget);

    public string AttributionDisplay => ToAttributionText(Attribution);

    public string TransitionDisplay => IntendedState is null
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

    private static string ToAttributionText(string attribution) => attribution switch
    {
        "per-site" => "可歸因（單站）",
        "shared/not-attributable" => "共享不可精準歸因",
        "not-attributable" => "不可歸因",
        _ => attribution,
    };
}
