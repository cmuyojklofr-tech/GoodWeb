using GoodWeb.App.Models;
using GoodWeb.Core.Domain;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GoodWeb.App;

public partial class PixelShooterWindow : Window
{
    private const int NormalFrameMs = 16;
    private const int HeavyFrameMs = 24;
    private readonly Func<IReadOnlyList<SiteCombatSnapshot>> _snapshotProvider;
    private readonly Func<Guid, SiteLifecycleState, Task<bool>> _applyState;
    private readonly DispatcherTimer _renderTimer = new() { Interval = TimeSpan.FromMilliseconds(NormalFrameMs) };
    private readonly DispatcherTimer _autoFireTimer = new() { Interval = TimeSpan.FromMilliseconds(95) };
    private readonly List<TargetProjection> _targets = [];
    private readonly Dictionary<string, ImageSource?> _iconCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly ImageSource? _defaultNoColorIcon;

    private Point _crosshairCenter;
    private double _yaw;
    private double _pitch;
    private double _muzzleFlash;
    private bool _isPauseMenuOpen;
    private bool _suppressMouseMove;
    private bool _isShooting;

    public PixelShooterWindow(
        Func<IReadOnlyList<SiteCombatSnapshot>> snapshotProvider,
        Func<Guid, SiteLifecycleState, Task<bool>> applyState)
    {
        InitializeComponent();
        _defaultNoColorIcon = LoadImageSource("pack://application:,,,/Assets/LogoNocolorDisplay.png");
        _snapshotProvider = snapshotProvider;
        _applyState = applyState;

        _renderTimer.Tick += (_, _) => RenderScene();
        _autoFireTimer.Tick += async (_, _) => await ShootAsync();
        Loaded += (_, _) =>
        {
            UpdateCrosshairCenter();
            EnterCombatInputMode();
            // Let window present first, then start scene loop to reduce "enter stutter".
            Dispatcher.BeginInvoke(new Action(() =>
            {
                RenderScene();
                _renderTimer.Start();
            }), DispatcherPriority.ContextIdle);
        };
        SizeChanged += (_, _) => RefreshMouseClip();
        LocationChanged += (_, _) => RefreshMouseClip();
        Activated += (_, _) =>
        {
            if (!_isPauseMenuOpen)
            {
                EnterCombatInputMode();
            }
        };
        Deactivated += (_, _) => ExitCombatInputMode(false);
    }

    private sealed record TargetProjection(SiteCombatSnapshot Site, Rect Rect, double Depth, Point3D World);

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNative
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RectNative rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ClipCursor(ref RectNative rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool ClipCursor(IntPtr rect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetCursorPos(int x, int y);

    private SiteLifecycleState SelectedBulletMode => ModeActiveRadio.IsChecked == true
        ? SiteLifecycleState.Active
        : ModeLowMemRadio.IsChecked == true
            ? SiteLifecycleState.KeepAliveLowMem
            : SiteLifecycleState.Suspended;

    private void UpdateCrosshairCenter()
    {
        _crosshairCenter = new Point(
            Math.Max(12, ArenaCanvas.ActualWidth / 2),
            Math.Max(12, ArenaCanvas.ActualHeight / 2));
    }

    private void EnterCombatInputMode()
    {
        _isPauseMenuOpen = false;
        PauseOverlay.Visibility = Visibility.Collapsed;
        Mouse.OverrideCursor = Cursors.None;
        Mouse.Capture(this, CaptureMode.Element);
        RefreshMouseClip();
        CenterCursorInWindow();
    }

    private void ExitCombatInputMode(bool showCursor)
    {
        StopAutoFire();
        Mouse.Capture(null);
        ReleaseMouseClip();
        Mouse.OverrideCursor = showCursor ? null : Cursors.None;
        _suppressMouseMove = false;
    }

    private void RefreshMouseClip()
    {
        if (_isPauseMenuOpen || !IsActive)
        {
            ReleaseMouseClip();
            return;
        }

        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        if (GetWindowRect(handle, out var rect))
        {
            ClipCursor(ref rect);
        }
    }

    private static void ReleaseMouseClip()
    {
        ClipCursor(IntPtr.Zero);
    }

    private void CenterCursorInWindow()
    {
        if (!IsVisible || _isPauseMenuOpen)
        {
            return;
        }

        var center = PointToScreen(new Point(ActualWidth / 2.0, ActualHeight / 2.0));
        _suppressMouseMove = true;
        SetCursorPos((int)center.X, (int)center.Y);
    }

    private void OpenPauseMenu()
    {
        _isPauseMenuOpen = true;
        StopAutoFire();
        PauseOverlay.Visibility = Visibility.Visible;
        ExitCombatInputMode(true);
    }

    private void ResumeCombatButton_Click(object sender, RoutedEventArgs e)
    {
        EnterCombatInputMode();
        RenderScene();
    }

    private void ExitShooterButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void RenderScene()
    {
        ArenaCanvas.Children.Clear();
        _targets.Clear();
        UpdateCrosshairCenter();
        _muzzleFlash *= 0.78;

        DrawFloorGrid();

        var snapshots = _snapshotProvider();
        UpdateRenderInterval(snapshots.Count);
        if (snapshots.Count == 0)
        {
            HintTextBlock.Text = "目前沒有開啟網站，先回主畫面新增。";
            DrawFixedPixelAk47();
            DrawCrosshair();
            return;
        }

        for (var i = 0; i < snapshots.Count; i++)
        {
            var site = snapshots[i];
            // Spread sites in a wider 3D lattice (X + Y + Z) so large sets are not flattened into one row.
            var columns = snapshots.Count >= 48 ? 7 : snapshots.Count >= 36 ? 6 : snapshots.Count >= 24 ? 5 : 4;
            var verticalLanes = snapshots.Count >= 48 ? 6 : snapshots.Count >= 36 ? 5 : snapshots.Count >= 24 ? 4 : 3;
            var layerCapacity = columns * verticalLanes;
            var laneIndex = i % layerCapacity;
            var column = laneIndex % columns;
            var band = laneIndex / columns;
            var layer = i / layerCapacity;

            var xSpacing = snapshots.Count >= 36 ? 4.3 : snapshots.Count >= 24 ? 3.6 : 3.0;
            var ySpacing = snapshots.Count >= 36 ? 1.55 : snapshots.Count >= 24 ? 1.25 : 0.95;
            var zSpacing = snapshots.Count >= 36 ? 3.8 : snapshots.Count >= 24 ? 3.2 : 2.5;

            var centeredBand = band - ((verticalLanes - 1) / 2.0);
            var x = (column - ((columns - 1) / 2.0)) * xSpacing;
            var y = 1.15 + (centeredBand * ySpacing) + ((layer % 2 == 0) ? 0.12 : -0.12);
            var z = 8.0 + (layer * zSpacing) + (((column + band) % 2) * 0.30);
            var world = new Point3D(x, y, z);

            if (!TryProjectWorld(world, out var center, out var depth, out var scale))
            {
                continue;
            }

            var width = Math.Clamp(320 * scale, 56, 250);
            var height = Math.Clamp(240 * scale, 44, 190);
            var rect = new Rect(center.X - width / 2, center.Y - height, width, height);
            _targets.Add(new TargetProjection(site, rect, depth, world));
        }

        var compactTargets = snapshots.Count >= 24;
        foreach (var target in _targets.OrderByDescending(x => x.Depth))
        {
            DrawTarget(target, compactTargets);
        }

        DrawFixedPixelAk47();
        DrawCrosshair();
        HintTextBlock.Text = $"3D 瞄準：滑鼠上下左右 / 左鍵按住連發 / 右鍵開設定 / 滾輪切子彈，目標：{snapshots.Count}";
    }

    private bool TryProjectWorld(Point3D world, out Point screen, out double depth, out double scale)
    {
        var dx = world.X;
        var dy = world.Y - 1.55; // camera height
        var dz = world.Z;

        var cosYaw = Math.Cos(_yaw);
        var sinYaw = Math.Sin(_yaw);
        var x1 = (cosYaw * dx) - (sinYaw * dz);
        var z1 = (sinYaw * dx) + (cosYaw * dz);

        var cosPitch = Math.Cos(_pitch);
        var sinPitch = Math.Sin(_pitch);
        var y2 = (cosPitch * dy) - (sinPitch * z1);
        var z2 = (sinPitch * dy) + (cosPitch * z1);

        if (z2 <= 0.35)
        {
            screen = default;
            depth = 0;
            scale = 0;
            return false;
        }

        var focal = Math.Max(360, ArenaCanvas.ActualWidth * 0.44);
        var cx = ArenaCanvas.ActualWidth / 2.0;
        var cy = ArenaCanvas.ActualHeight * 0.56;
        screen = new Point(cx + ((x1 / z2) * focal), cy - ((y2 / z2) * focal));
        depth = z2;
        scale = 1.0 / z2;
        return true;
    }

    private void DrawFloorGrid()
    {
        var h = ArenaCanvas.ActualHeight;
        var w = ArenaCanvas.ActualWidth;
        var horizon = Math.Clamp((h * 0.58) + (_pitch * 120.0), h * 0.30, h * 0.78);

        var sky = new Rectangle
        {
            Width = w,
            Height = horizon,
            Fill = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#120A10"),
                (Color)ColorConverter.ConvertFromString("#2A111B"),
                new Point(0.5, 0),
                new Point(0.5, 1)),
        };
        Canvas.SetLeft(sky, 0);
        Canvas.SetTop(sky, 0);
        ArenaCanvas.Children.Add(sky);

        var floor = new Rectangle
        {
            Width = w,
            Height = h - horizon,
            Fill = new LinearGradientBrush(
                (Color)ColorConverter.ConvertFromString("#090A0D"),
                (Color)ColorConverter.ConvertFromString("#140C10"),
                new Point(0.5, 0),
                new Point(0.5, 1)),
        };
        Canvas.SetLeft(floor, 0);
        Canvas.SetTop(floor, horizon);
        ArenaCanvas.Children.Add(floor);

        for (var i = 0; i <= 10; i++)
        {
            var y = horizon + i * ((h - horizon) / 10);
            var line = new Line
            {
                X1 = 0,
                X2 = w,
                Y1 = y,
                Y2 = y,
                StrokeThickness = 1,
                Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#332028")),
            };
            ArenaCanvas.Children.Add(line);
        }
    }

    private void UpdateRenderInterval(int snapshotCount)
    {
        var targetInterval = snapshotCount >= 24 ? HeavyFrameMs : NormalFrameMs;
        var target = TimeSpan.FromMilliseconds(targetInterval);
        if (_renderTimer.Interval != target)
        {
            _renderTimer.Interval = target;
        }
    }

    private void DrawTarget(TargetProjection target, bool compact)
    {
        var (fill, border) = target.Site.State switch
        {
            SiteLifecycleState.Active => ("#1D7F4A", "#59E58C"),
            SiteLifecycleState.KeepAliveLowMem => ("#6F6729", "#FFD86A"),
            SiteLifecycleState.Suspended => ("#185B86", "#66E8FF"),
            _ => ("#3A3A3A", "#A0A0A0"),
        };

        var body = new Border
        {
            Width = target.Rect.Width,
            Height = target.Rect.Height,
            Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fill)),
            BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(border)),
            BorderThickness = new Thickness(2),
            CornerRadius = new CornerRadius(2),
        };

        var panel = new StackPanel
        {
            Margin = new Thickness(6, 4, 6, 0),
            Orientation = Orientation.Vertical,
        };

        var icon = new Ellipse
        {
            Width = compact ? 22 : 28,
            Height = compact ? 22 : 28,
            Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#CFE7FF")),
            StrokeThickness = 0.6,
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        var iconSource = ResolveTargetIcon(target.Site);
        icon.Fill = iconSource is null
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2A4362"))
            : new ImageBrush(iconSource) { Stretch = Stretch.UniformToFill };
        panel.Children.Add(icon);

        if (!compact || target.Rect.Width >= 110)
        {
            panel.Children.Add(new TextBlock
            {
                Margin = new Thickness(6, 4, 6, 0),
                Text = target.Site.DisplayName,
                Foreground = Brushes.White,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }
        body.Child = panel;

        Canvas.SetLeft(body, target.Rect.X);
        Canvas.SetTop(body, target.Rect.Y);
        ArenaCanvas.Children.Add(body);
    }

    private ImageSource? ResolveTargetIcon(SiteCombatSnapshot site)
    {
        var fromSite = GetCachedIcon(site.FaviconSource);
        if (fromSite is not null)
        {
            return fromSite;
        }

        var directFavicon = BuildDirectFaviconUri(site.SourceUrl);
        var fromDirect = GetCachedIcon(directFavicon);
        if (fromDirect is not null)
        {
            return fromDirect;
        }

        return _defaultNoColorIcon;
    }

    private ImageSource? GetCachedIcon(string? iconSource)
    {
        if (string.IsNullOrWhiteSpace(iconSource))
        {
            return null;
        }

        if (_iconCache.TryGetValue(iconSource, out var cached))
        {
            return cached;
        }

        var loaded = LoadImageSource(iconSource);
        _iconCache[iconSource] = loaded;
        return loaded;
    }

    private static string? BuildDirectFaviconUri(string? sourceUrl)
    {
        if (string.IsNullOrWhiteSpace(sourceUrl) || !Uri.TryCreate(sourceUrl, UriKind.Absolute, out var source))
        {
            return null;
        }

        if (source.Scheme != Uri.UriSchemeHttp && source.Scheme != Uri.UriSchemeHttps)
        {
            return null;
        }

        var builder = new UriBuilder(source.Scheme, source.Host, source.IsDefaultPort ? -1 : source.Port, "/favicon.ico");
        return builder.Uri.AbsoluteUri;
    }

    private static ImageSource? LoadImageSource(string? iconSource)
    {
        if (string.IsNullOrWhiteSpace(iconSource))
        {
            return null;
        }

        try
        {
            var uri = new Uri(iconSource, UriKind.Absolute);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.UriSource = uri;
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private void DrawCrosshair()
    {
        var halo = new Ellipse
        {
            Width = 12,
            Height = 12,
            Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#33FF5B6E")),
            Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#66FFD6DE")),
            StrokeThickness = 0.8,
        };
        Canvas.SetLeft(halo, _crosshairCenter.X - 6);
        Canvas.SetTop(halo, _crosshairCenter.Y - 6);
        ArenaCanvas.Children.Add(halo);

        var dot = new Ellipse
        {
            Width = 4,
            Height = 4,
            Fill = Brushes.White,
            Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF5B6E")),
            StrokeThickness = 1,
        };

        Canvas.SetLeft(dot, _crosshairCenter.X - 2);
        Canvas.SetTop(dot, _crosshairCenter.Y - 2);
        ArenaCanvas.Children.Add(dot);
    }

    private void DrawFixedPixelAk47()
    {
        var w = ArenaCanvas.ActualWidth;
        var h = ArenaCanvas.ActualHeight;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        var u = 4.2;
        var spriteW = 186 * u;
        var spriteH = 118 * u;
        var ox = Math.Max(0, w - spriteW - 18);
        var oy = Math.Max(0, h - spriteH + 18);

        void Block(int x, int y, int bw, int bh, string color, string? stroke = null, double opacity = 1.0)
        {
            var rect = new Rectangle
            {
                Width = bw * u,
                Height = bh * u,
                Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)),
                Stroke = stroke is null ? null : new SolidColorBrush((Color)ColorConverter.ConvertFromString(stroke)),
                StrokeThickness = stroke is null ? 0 : 0.55,
                Opacity = opacity,
            };
            Canvas.SetLeft(rect, ox + (x * u));
            Canvas.SetTop(rect, oy + (y * u));
            ArenaCanvas.Children.Add(rect);
        }

        // soft silhouette shadow to anchor the weapon instead of floating sprite blocks
        Block(14, 44, 146, 10, "#110D11", null, 0.58);
        Block(58, 54, 58, 14, "#110D11", null, 0.48);
        Block(108, 72, 24, 18, "#110D11", null, 0.42);

        // stock
        Block(132, 26, 34, 18, "#7B5644", "#D4B198");
        Block(126, 30, 10, 12, "#6A4838");
        Block(140, 22, 20, 4, "#AB8167");
        Block(144, 44, 14, 5, "#56392C");

        // receiver
        Block(86, 25, 40, 19, "#2A303B", "#A4B6C8");
        Block(84, 22, 42, 4, "#435062");
        Block(92, 27, 13, 2, "#C5D4E3", null, 0.55);
        Block(118, 30, 6, 7, "#171C23");

        // rear sight + upper body
        Block(77, 24, 9, 4, "#566274");
        Block(76, 28, 12, 3, "#2C3644");

        // pistol grip
        Block(108, 43, 8, 16, "#1B2028");
        Block(112, 58, 10, 14, "#243241");
        Block(103, 42, 7, 3, "#37414E");

        // magazine curve
        Block(84, 44, 12, 6, "#1B222C");
        Block(80, 50, 12, 7, "#232E3B");
        Block(75, 57, 11, 7, "#293847");
        Block(71, 64, 10, 8, "#314253");
        Block(68, 72, 8, 8, "#39506A");

        // handguard + gas tube
        Block(56, 28, 22, 12, "#8C603F", "#DBB08A");
        Block(56, 24, 24, 4, "#B1825B");
        Block(48, 29, 8, 9, "#516170");
        Block(40, 30, 8, 8, "#3E4F61");

        // barrel + muzzle brake
        Block(18, 30, 22, 5, "#34414F");
        Block(12, 31, 7, 4, "#27313B");
        Block(8, 28, 4, 10, "#1B232B");
        Block(5, 31, 3, 5, "#C9D7E5");

        // foregrip / under rail detail
        Block(48, 38, 20, 3, "#5C412F");
        Block(55, 41, 8, 8, "#734F39", "#C18D67");

        // trigger guard and body detail
        Block(98, 58, 12, 8, "#10151B");
        Block(99, 59, 10, 6, "#0E1419", "#506074", 0.9);

        // shoulder and fore wood accents
        Block(116, 66, 24, 16, "#9C7359", "#D2AB92");
        Block(58, 63, 22, 12, "#946B52", "#C69B7E");
        Block(61, 66, 7, 6, "#6B4937");
        Block(122, 71, 8, 7, "#7E5944");

        if (_muzzleFlash > 0.04)
        {
            var mx = ox + (6 * u);
            var my = oy + (33 * u);
            var r = (18 * u) * Math.Clamp(_muzzleFlash, 0.2, 1.0);
            var outer = new Ellipse
            {
                Width = r,
                Height = r,
                Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#66FF9B5E")),
                Opacity = Math.Clamp(_muzzleFlash, 0.0, 0.78),
            };
            Canvas.SetLeft(outer, mx - (r * 0.55));
            Canvas.SetTop(outer, my - (r * 0.38));
            ArenaCanvas.Children.Add(outer);

            var flash = new Polygon
            {
                Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFE08A")),
                Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFF7D6")),
                StrokeThickness = 0.5,
                Opacity = Math.Clamp(_muzzleFlash, 0.0, 0.95),
                Points = new PointCollection
                {
                    new(mx - (4 * u), my),
                    new(mx + (4 * u), my - (5 * u)),
                    new(mx + (12 * u), my - (1 * u)),
                    new(mx + (6 * u), my + (2 * u)),
                    new(mx + (12 * u), my + (5 * u)),
                    new(mx + (3 * u), my + (4 * u)),
                },
            };
            ArenaCanvas.Children.Add(flash);
        }
    }

    private async Task ShootAsync()
    {
        if (_isPauseMenuOpen || _isShooting)
        {
            return;
        }

        _isShooting = true;

        try
        {
            var hit = _targets
                .Where(t => t.Rect.Contains(_crosshairCenter))
                .OrderBy(t => t.Depth)
                .FirstOrDefault();

            _muzzleFlash = 1.0;

            if (hit is null)
            {
                HintTextBlock.Text = "未命中。";
                return;
            }

            var mode = SelectedBulletMode;
            var ok = await _applyState(hit.Site.SiteId, mode);
            HintTextBlock.Text = ok
                ? $"命中：{hit.Site.DisplayName} -> {mode}"
                : $"命中但切換失敗：{hit.Site.DisplayName}";
            RenderScene();
        }
        finally
        {
            _isShooting = false;
        }
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        if (_isPauseMenuOpen)
        {
            return;
        }

        if (_suppressMouseMove)
        {
            _suppressMouseMove = false;
            return;
        }

        var p = e.GetPosition(this);
        var cx = ActualWidth / 2.0;
        var cy = ActualHeight / 2.0;
        var dx = p.X - cx;
        var dy = p.Y - cy;

        if (Math.Abs(dx) < 0.2 && Math.Abs(dy) < 0.2)
        {
            return;
        }

        const double yawSensitivity = 0.0032;
        const double pitchSensitivity = 0.0025;

        _yaw += dx * yawSensitivity;
        if (_yaw > Math.PI)
        {
            _yaw -= Math.PI * 2;
        }
        else if (_yaw < -Math.PI)
        {
            _yaw += Math.PI * 2;
        }

        _pitch = Math.Clamp(_pitch - (dy * pitchSensitivity), -1.05, 1.05);
        CenterCursorInWindow();
    }

    private async void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isPauseMenuOpen)
        {
            return;
        }

        _autoFireTimer.Start();
        await ShootAsync();
        e.Handled = true;
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        StopAutoFire();
        e.Handled = true;
    }

    private void Window_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_isPauseMenuOpen)
        {
            return;
        }

        OpenPauseMenu();
        e.Handled = true;
    }

    private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (_isPauseMenuOpen)
        {
            return;
        }

        var index = ModeActiveRadio.IsChecked == true ? 2 : ModeLowMemRadio.IsChecked == true ? 1 : 0;
        index = e.Delta > 0 ? (index + 2) % 3 : (index + 1) % 3;

        ModeFreezeRadio.IsChecked = index == 0;
        ModeLowMemRadio.IsChecked = index == 1;
        ModeActiveRadio.IsChecked = index == 2;

        HintTextBlock.Text = $"已切換子彈模式：{GetBulletModeLabel(SelectedBulletMode)}";
        e.Handled = true;
    }

    private static string GetBulletModeLabel(SiteLifecycleState mode) => mode switch
    {
        SiteLifecycleState.Suspended => "凍結",
        SiteLifecycleState.KeepAliveLowMem => "省記憶體",
        SiteLifecycleState.Active => "前台啟用",
        _ => mode.ToString(),
    };

    private async void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (_isPauseMenuOpen)
            {
                EnterCombatInputMode();
            }
            else
            {
                OpenPauseMenu();
            }
            e.Handled = true;
            return;
        }

        if (_isPauseMenuOpen)
        {
            return;
        }

        if (e.Key == Key.A || e.Key == Key.Left)
        {
            _yaw -= 0.08;
            return;
        }

        if (e.Key == Key.D || e.Key == Key.Right)
        {
            _yaw += 0.08;
            return;
        }

        if (e.Key == Key.Up)
        {
            _pitch = Math.Clamp(_pitch + 0.05, -1.05, 1.05);
            return;
        }

        if (e.Key == Key.Down)
        {
            _pitch = Math.Clamp(_pitch - 0.05, -1.05, 1.05);
            return;
        }

        if (e.Key == Key.Space)
        {
            await ShootAsync();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        StopAutoFire();
        _autoFireTimer.Stop();
        _renderTimer.Stop();
        ReleaseMouseClip();
        Mouse.OverrideCursor = null;
        base.OnClosed(e);
    }

    private void StopAutoFire()
    {
        if (_autoFireTimer.IsEnabled)
        {
            _autoFireTimer.Stop();
        }
    }
}
