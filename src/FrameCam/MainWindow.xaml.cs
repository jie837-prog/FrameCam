using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Drawing = System.Drawing;
using FrameCam.Controls;
using FrameCam.Services;

namespace FrameCam;

public partial class MainWindow : Window
{
    private readonly CameraService _cam = new();
    private AppSettings _settings;
    private CaptureEngine? _engine;

    private WriteableBitmap? _bitmap;
    private int _bmpWidth;
    private int _bmpHeight;
    private long _lastVersion = -1;
    private long _lastDrawnTick;

    private int _framesInSecond;
    private DateTime _fpsWindowAt = DateTime.Now;
    private double _fps;
    private double _latencyMs;

    private DateTime _lastAnalysisAt = DateTime.MinValue;
    private readonly Dictionary<string, ParamFlyout> _flyouts = new();
    private readonly FilterSettings _filter = new();
    private readonly Dictionary<FilterPreset, Border> _filterChips = new();
    private byte[]? _filterBuf;
    private bool _demo;

    // 双摄：第二路相机独立实例，两路各自一条采集/滤镜/录制管线
    private readonly CameraService _camB = new();
    private CaptureEngine? _engineB;
    private WriteableBitmap? _bitmapB;
    private byte[]? _filterBufB;
    private int _bmpBW, _bmpBH;
    private long _lastVersionB = -1;
    private bool _dual;
    private bool _dualPrompt;
    private long _dualToggleAt;

    private readonly bool _automation;
    private bool _reallyExit;
    private Forms.NotifyIcon? _tray;
    private Forms.ToolStripMenuItem? _trayShowItem;
    private Forms.ToolStripMenuItem? _trayShotItem;
    private Forms.ToolStripMenuItem? _traySettingsItem;
    private Forms.ToolStripMenuItem? _trayExitItem;

    private bool _recording;
    private bool _initializing;
    private double _zoom = 1.0;
    private string _lastShotPath = "";

    // 1.3.0 新布局：三段模式 / 连拍 / 色温 / 数字变焦
    private int _mode = 1;          // 0 录像 · 1 拍照（双摄是叠加开关，独立于它）
    private int _burstCount = 1;    // 快门一次拍几张（1~5，5 张在 1 秒内）
    private int _kelvin = 5600;     // 色温 2000~10000K
    private bool _dualCombine = true;  // 双摄录像：true 左右合并 · false 两路分别


    private readonly DispatcherTimer _hudTimer = new() { Interval = TimeSpan.FromMilliseconds(350) };

    public MainWindow() : this(false) { }

    public MainWindow(bool automation)
    {
        _automation = automation;
        InitializeComponent();
        _settings = AppSettings.Load();
        UiText.Set(UiText.FromCode(_settings.Language));

        Loaded += OnLoaded;
        Closing += OnClosing;
        Closed += OnClosed;
        MouseMove += OnWindowMouseMove;
        MouseLeave += (_, _) => FadeGlow(0);
        PreviewKeyDown += OnPreviewKey;

        _cam.StatusChanged += OnCameraStatus;
        _hudTimer.Tick += (_, _) => UpdateHud();

        ApplySettingsToUi();
        ApplyLanguage();
    }

    /// <summary>自动化截图用：绕过后台常驻，真正关闭窗口。</summary>
    public void CloseForAutomation()
    {
        _reallyExit = true;
        Close();
    }

    // ══════════════ 语言 ══════════════

    private void ApplyLanguage()
    {
        LblBurst.Text = UiText.T("param.burst");
        LblKelvin.Text = UiText.T("param.kelvin");
        LblEv.Text = UiText.T("param.ev");
        LblDevice.Text = UiText.T("param.device");
        LblAuto.Text = UiText.T("param.auto");

        ModeVideoText.Text = UiText.T("mode.video");
        ModePhotoText.Text = UiText.T("mode.photo");
        ModeDualText.Text = UiText.T("mode.dual");

        SettingsCaption.Text = UiText.T("ui.settings");
        HelpCaption.Text = UiText.T("ui.help");
        StrengthCaption.Text = UiText.T("ui.strength");
        FilterTitle.Text = UiText.T("ui.filter");
        KelvinTitle.Text = UiText.T("param.kelvinTitle");
        BurstTitle.Text = UiText.T("ui.burstPanelTitle");
        EvTitle.Text = UiText.T("ui.evPanelTitle");
        DevicePanelTitle.Text = UiText.T("ui.devicePanelTitle");
        DevicePanelHint.Text = UiText.T("ui.devicePanelHint");
        DeviceDualText.Text = UiText.T("ui.openDual");
        DualMissingTitle.Text = UiText.T("ui.dualMissing");
        DualMissingSub.Text = UiText.T("ui.dualMissingSub");
        DualMissingBackTx.Text = UiText.L5("返回单摄", "Back to single", "단일 카메라로", "返回單攝", "К обычной съёмке");
        HelpTitle.Text = UiText.T("ui.helpTitle");
        HelpSub.Text = UiText.T("ui.helpSub");
        ZoomHint.Text = (_mode == 0 ? "20x" : "40x");
        SettingsButton.ToolTip = UiText.T("ui.settings");
        HelpButton.ToolTip = UiText.T("ui.help");
        EmptyTitle.Text = UiText.L5("正在寻找摄像头…", "Searching for a camera…", "카메라 찾는 중…", "正在尋找鏡頭…", "Поиск камеры…");
        if (_cam.Device == null)
            DeviceNameText.Text = UiText.L5("未连接", "Not connected", "연결 안 됨", "未連接", "Не подключено");
        StatusText.Text = UiText.T("ui.ready");
        BuildHelp();
        ApplyTrayState();
        RefreshParamValues();
        RefreshFilterNames();
        ApplyModeVisual();
    }

    /// <summary>自动化截图用：打开指定页与语言的设置窗口，不落盘。</summary>
    public SettingsWindow CreateSettingsForAutomation(int page, string? langCode)
    {
        var w = new SettingsWindow(_settings, _cam) { Owner = this };
        w.AutomationPrepare(page, langCode);
        w.Show();
        return w;
    }

    private void OpenSettings()
    {
        var w = new SettingsWindow(_settings, _cam) { Owner = this };
        w.ShowDialog();

        // 设置页直接改的是同一个配置对象，回来自重画一遍即可
        ApplyTheme();
        ApplyShutterStyle();
        ApplyLanguage();
        ApplyPixelTierLabel();
        ApplyTrayState();
    }

    private void ApplyTheme()
    {
        // 必须在任何显式改色之前抓一次深色基线，否则快照会记成白色，切回深色时白边残留
        ThemeManager.Capture(RootGrid);

        bool light = _settings.ThemeMode == "light" ||
                     (_settings.ThemeMode == "system" && SystemPrefersLight());
        _settings.LightTheme = light;

        Background = new SolidColorBrush(light ? Color.FromRgb(0xFF, 0xFF, 0xFF) : Color.FromRgb(0x05, 0x05, 0x06));
        RootGrid.Background = new SolidColorBrush(light ? Color.FromRgb(0xFF, 0xFF, 0xFF) : Color.FromRgb(0x05, 0x05, 0x06));
        Stage.Background = new SolidColorBrush(light ? Color.FromRgb(0xFF, 0xFF, 0xFF) : Color.FromRgb(0x00, 0x00, 0x00));
        DualRoot.Background = new SolidColorBrush(light ? Color.FromRgb(0xFF, 0xFF, 0xFF) : Color.FromRgb(0x00, 0x00, 0x00));
        CenterCol.Background = new SolidColorBrush(light ? Color.FromRgb(0xFF, 0xFF, 0xFF) : Color.FromRgb(0x00, 0x00, 0x00));
        var toggleBg = new SolidColorBrush(light ? Color.FromRgb(0xE7, 0xE7, 0xEE) : Color.FromArgb(0xF2, 0x0C, 0x0C, 0x12));
        foreach (var t in new[] { FlashBtn, DenoiseBtn, MirrorBtn })
            if (t != null) t.Background = toggleBg;
        PaintChips(toggleBg);

        // 顶部压暗蒙层：浅色下彻底透明，白底不再出现灰黑渐变
        if (TopScrim != null) TopScrim.Opacity = light ? 0.0 : 1.0;

        ThemeManager.Apply(RootGrid, light);
        if (!light) ThemeManager.DumpLightSurfaces(RootGrid);
        RefreshFilterChips();
        ApplyShutterStyle();
        ApplyModeVisual();
        ApplyMirror();
    }

    /// <summary>自测：浅色 → 深色来回切换后截图，用于验证深色无白边。</summary>
    public async Task ThemeCycleShotAsync(string outPath)
    {
        _settings.ThemeMode = "light"; ApplyTheme();
        await Task.Delay(500);
        _settings.ThemeMode = "dark"; ApplyTheme();
        await Task.Delay(700);

        var w = (int)Math.Max(1, ActualWidth);
        var h = (int)Math.Max(1, ActualHeight);
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        rtb.Render(this);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(outPath))!);
        using (var fs = System.IO.File.Create(outPath)) enc.Save(fs);
        App.Log("theme cycle shot: " + outPath);
    }

    private static bool SystemPrefersLight()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int i && i != 0;
        }
        catch { return false; }
    }

    private void ApplyShutterStyle()
    {
        if (ShutterButton == null) return;
        ShutterButton.ApplyTemplate();
        if (ShutterButton.Template?.FindName("outer", ShutterButton) is not System.Windows.Shapes.Ellipse outer) return;
        if (ShutterButton.Template?.FindName("core", ShutterButton) is not System.Windows.Shapes.Ellipse core) return;

        bool light = ThemeManager.IsLight;
        Color ring, fill;
        switch (_settings.ShutterStyle)
        {
            case "white":
                ring = light ? Color.FromRgb(0x16, 0x16, 0x1A) : Color.FromRgb(0xF4, 0xF4, 0xF8);
                fill = Color.FromRgb(0xFF, 0xFF, 0xFF);
                break;
            case "dark":
                ring = light ? Color.FromRgb(0x16, 0x16, 0x1A) : Color.FromRgb(0xE6, 0xE6, 0xEE);
                fill = light ? Color.FromRgb(0x16, 0x16, 0x1A) : Color.FromRgb(0x2E, 0x2E, 0x3A);
                break;
            default:
                ring = light ? Color.FromRgb(0x6A, 0x58, 0xFF) : Color.FromRgb(0xB5, 0xAA, 0xFF);
                fill = light ? Color.FromRgb(0x6A, 0x58, 0xFF) : Color.FromRgb(0x8B, 0x7C, 0xFF);
                break;
        }

        outer.Stroke = new SolidColorBrush(ring);
        core.Fill = new SolidColorBrush(fill);
    }

    // ══════════════ 启动 ══════════════

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 按当前缩放比把窗口塞进工作区并居中，避免右栏被屏幕右边缘裁掉
        var wa = SystemParameters.WorkArea;
        Width = Math.Min(Width, Math.Max(MinWidth, wa.Width - 48));
        Height = Math.Min(Height, Math.Max(MinHeight, wa.Height - 48));

        ApplyWindowChrome();
        CompositionTarget.Rendering += OnRendering;

        _hudTimer.Start();

        BuildFilterChips();
        ApplyTheme();
        ApplyModeVisual();
        InitTray();

        var devices = await CameraService.EnumerateAsync();
        if (devices.Count == 0)
        {
            StartDemoUi(UiText.L5("没有检测到摄像头 · 已切到演示画面，插上 USB 摄像头后点「设备」切换",
                "No camera found — demo view. Plug in a USB camera, then pick it under Device.",
                "카메라를 찾지 못했습니다 — 데모 화면입니다. USB 카메라를 연결한 뒤 «장치»에서 선택하세요.",
                "沒有偵測到鏡頭 · 已切到演示畫面，插上 USB 鏡頭後點「裝置」切換",
                "Камера не найдена — демо-режим. Подключите USB-камеру и выберите её в «Устройство»."));
            return;
        }

        var preferred = devices.FirstOrDefault(d => d.Id == _settings.LastDeviceId) ?? devices[0];
        await OpenDeviceAsync(preferred);
    }

    private async Task OpenDeviceAsync(CameraDeviceInfo device)
    {
        if (_initializing) return;
        _initializing = true;
        EmptyState.Visibility = Visibility.Visible;
        EmptyHint.Text = UiText.L5("正在连接 ", "Connecting ", "연결 중 ", "正在連接 ", "Подключение: ") + device.Name + " …";

        try
        {
            var cachedFormat = _settings.LastFormatKey;
            var want = cachedFormat.Length == 0
                ? null
                : _cam.Formats.FirstOrDefault(f => f.Width + "x" + f.Height == cachedFormat);

            bool ok = await _cam.OpenAsync(device, want);
            if (!ok)
            {
                string why = string.IsNullOrWhiteSpace(_cam.LastOpenError)
                    ? UiText.L5("打开失败。若摄像头正被其他程序占用，请先关掉它。", "Could not open it. If another app is using the camera, close that app first.", "열 수 없습니다. 다른 앱이 카메라를 사용 중이면 먼저 종료하세요.", "開啟失敗。若鏡頭正被其他程式佔用，請先關掉它。", "Не удалось открыть. Если камера занята другим приложением, закройте его.")
                    : _cam.LastOpenError!;
                App.Log("open failed: " + why);
                StartDemoUi(why);
                return;
            }

            _settings.LastDeviceId = device.Id;
            _settings.LastDeviceName = device.Name;
            if (_cam.CurrentFormat != null)
                _settings.LastFormatKey = $"{_cam.CurrentFormat.Width}x{_cam.CurrentFormat.Height}";
            _settings.Save();

            _engine = new CaptureEngine(_cam, _settings);
            _engine.Filter = _filter;
            _engine.DenoiseEnabled = _settings.Denoise;
            ApplyZoomToEngines();
            if (!string.IsNullOrWhiteSpace(_settings.LutPath))
                _engine.Lut = CubeLut.Load(_settings.LutPath!);

            EmptyState.Visibility = Visibility.Collapsed;
            DeviceNameText.Text = device.Name;

            if (_cam.CurrentFormat != null)
            {
                FormatInfoText.Text = $"{_cam.CurrentFormat.Label} · {_cam.CurrentFormat.FriendlySubtype} · {_cam.CurrentFormat.Megapixels}";
                PixelText.Text = _cam.CurrentFormat.Megapixels;
            }

            BuildFlyouts();
            RefreshParamValues();
            ApplyAspectToStage();
            ApplyPixelTierLabel();
            SyncZoomUi();
            StatusText.Text = UiText.L5("已连接 · ", "Connected · ", "연결됨 · ", "已連接 · ", "Подключено · ") + _cam.CurrentFormat?.Label;
        }
        finally
        {
            _initializing = false;
        }
    }

    private void ApplyWindowChrome()
    {
        try
        {
            var helper = new WindowInteropHelper(this).Handle;
            if (helper == IntPtr.Zero) return;
            int attr = 33; // DWMWA_WINDOW_CORNER_PREFERENCE
            int pref = 2;  // round
            _ = DwmSetWindowAttribute(helper, attr, ref pref, sizeof(int));
        }
        catch { }
    }

    [System.Runtime.InteropServices.DllImport("dwmapi.dll", SetLastError = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    // ══════════════ 设置恢复 ══════════════

    private void ApplySettingsToUi()
    {
        AspectText.Text = _settings.AspectRatio;
        FormatText.Text = _settings.StillFormat;
        DenoiseBtn.IsChecked = _settings.Denoise;
        GridOverlay.Visibility = _settings.GridMode == "NONE" ? Visibility.Collapsed : Visibility.Visible;
        LevelOverlay.Visibility = _settings.LevelOn ? Visibility.Visible : Visibility.Collapsed;
        HistoPanel.Visibility = _settings.HistogramOn ? Visibility.Visible : Visibility.Collapsed;

        _filter.Preset = Enum.TryParse<FilterPreset>(_settings.FilterPreset, out var fp) ? fp : FilterPreset.None;
        _filter.Strength = Math.Clamp(_settings.FilterStrength, 0, 1);
        _filter.Exposure = _settings.FilterExposure;
        _filter.Contrast = _settings.FilterContrast;
        _filter.Saturation = _settings.FilterSaturation;
        _filter.Kelvin = _settings.FilterKelvin;
        _filter.Gain = Math.Clamp(_settings.FilterGain, 1, 8);
        FilterStrengthSlider.Value = _filter.Strength * 100;
        FilterStrengthText.Text = ((int)Math.Round(_filter.Strength * 100)).ToString();

        _kelvin = Math.Clamp(_settings.FilterKelvin, 2000, 10000);
        KelvinSlider.Value = _kelvin;
        KelvinValue.Text = _kelvin + "K";
        _zoom = 1.0;
        ZoomSlider.Value = 1.0;
        _burstCount = 1;
        ModePhotoBtn.IsChecked = true;
        ModeVideoBtn.IsChecked = false;
        ModeDualBtn.IsChecked = false;
        _dualCombine = _settings.DualCombine;
        ApplyTheme();
        ApplyShutterStyle();
        ApplyModeVisual();
        RefreshParamValues();
        UpdateDualBar();
    }

    private void ApplyAspectToStage()
    {
        // 画幅只影响导出裁切；预览层按窗口自适应铺满（Uniform），不再绑定 1920×1080 画布
        if (_cam.CurrentFormat == null) return;
        var ratio = _settings.AspectRatio;
        App.Log("preview aspect " + ratio + " · " + _cam.CurrentFormat.Label);
    }

    private void ApplyPixelTierLabel()
    {
        if (_cam.CurrentFormat == null) return;
        var basePx = _cam.CurrentFormat.Pixels;
        long px = _settings.PixelTier switch
        {
            "HALF" => basePx / 4,
            "QUARTER" => basePx / 16,
            _ => basePx,
        };
        PixelText.Text = (px / 1_000_000.0).ToString("0.#") + "MP";
    }

    // ══════════════ 渲染 ══════════════

    private void OnRendering(object? sender, EventArgs e)
    {
        if (_dual)
        {
            // 双摄：两路各自比版本号，只有采集线程真的推进了才拷帧与上屏
            if (_cam.TryTakeFrameSince(_lastVersion, out var bA, out int wA, out int hA, out int sA, out long vA))
            {
                _lastVersion = vA;
                DrawFrame(bA, wA, hA, sA, PreviewImageA);
                _framesInSecond++;
                _latencyMs = Math.Max(0, Environment.TickCount64 - _cam.LastFrameTick);
                TickFps();
            }

            if (_camB.TryTakeFrameSince(_lastVersionB, out var bB, out int wB, out int hB, out int sB, out long vB))
            {
                _lastVersionB = vB;
                DrawFrameB(bB, wB, hB, sB);
            }
            return;
        }

        if (!_cam.TryTakeFrameSince(_lastVersion, out var buffer, out int w, out int h, out int stride, out long version))
            return;

        _lastVersion = version;
        DrawFrame(buffer, w, h, stride);
        _lastDrawnTick = Environment.TickCount64;
        _framesInSecond++;
        _latencyMs = Math.Max(0, Environment.TickCount64 - _cam.LastFrameTick);
        TickFps();
        UpdateAnalysis(buffer, w, h, stride);
    }

    private void TickFps()
    {
        var now = DateTime.Now;
        var span = (now - _fpsWindowAt).TotalSeconds;
        if (span >= 1.0)
        {
            _fps = _framesInSecond / span;
            _framesInSecond = 0;
            _fpsWindowAt = now;
        }
    }


    // ===== 镜像 =====


    /// <summary>统一刷新所有 MiniChip / MiniToggle 胶囊底色（选中态保持紫色）。</summary>
    private void PaintChips(Brush bg)
    {
        var chip = (Style)FindResource("MiniChip");
        var toggle = (Style)FindResource("MiniToggle");
        var accent = new SolidColorBrush(Color.FromRgb(0x6C, 0x8B, 0xFF));
        Walk(RootGrid);

        void Walk(DependencyObject node)
        {
            int n = VisualTreeHelper.GetChildrenCount(node);
            for (int i = 0; i < n; i++)
            {
                var child = VisualTreeHelper.GetChild(node, i);
                if (child is Button b && b.Style == chip) b.Background = bg;
                else if (child is ToggleButton tb && tb.Style == toggle)
                    tb.Background = tb.IsChecked == true ? accent : bg;
                Walk(child);
            }
        }
    }

    private void Mirror_Click(object sender, RoutedEventArgs e)
    {
        _settings.Mirror = !_settings.Mirror;
        _settings.Save();
        ApplyMirror();
    }

    private void ApplyMirror()
    {
        var t = new ScaleTransform(_settings.Mirror ? -1 : 1, 1);
        foreach (var img in new[] { PreviewImage, PreviewImageA, PreviewImageB })
        {
            if (img == null) continue;
            img.RenderTransformOrigin = new Point(0.5, 0.5);
            img.RenderTransform = new ScaleTransform(_settings.Mirror ? -1 : 1, 1);
        }
        if (MirrorBtn != null)
        {
            MirrorBtn.IsChecked = _settings.Mirror;
            MirrorBtn.Background = _settings.Mirror
                ? new SolidColorBrush(Color.FromRgb(0x6C, 0x8B, 0xFF))
                : new SolidColorBrush(_settings.LightTheme ? Color.FromRgb(0xE7, 0xE7, 0xEE) : Color.FromArgb(0xF2, 0x0C, 0x0C, 0x12));
        }
    }

    private void DrawFrame(byte[] buffer, int w, int h, int stride, Image? target = null)
    {
        if (w <= 1 || h <= 1) return;

        target ??= PreviewImage;

        byte[] use = buffer;
        int useStride = stride;
        if (_filter.Strength > 0 && _filter.AnyEffect)
        {
            _filterBuf = FilterChain.Apply(buffer, w, h, stride, _filterBuf, _filter);
            use = _filterBuf;
            useStride = w * 4;
        }

        // 数字变焦：硬件已经吃掉的倍率不再重复裁，只裁剩余部分
        double digital = Math.Max(1.0, _engine?.DigitalZoom ?? _zoom);
        int cw = w, ch = h, ox = 0, oy = 0;
        if (digital > 1.02)
        {
            cw = ((int)(w / digital)) & ~1;
            ch = ((int)(h / digital)) & ~1;
            if (cw < 2 || ch < 2) { cw = w; ch = h; }
            else { ox = (w - cw) / 2; oy = (h - ch) / 2; }
        }

        if (_bitmap == null || _bmpWidth != cw || _bmpHeight != ch)
        {
            _bmpWidth = cw;
            _bmpHeight = ch;
            _bitmap = new WriteableBitmap(cw, ch, 96, 96, PixelFormats.Bgra32, null);
            target.Source = _bitmap;
        }
        else if (target.Source != _bitmap)
        {
            target.Source = _bitmap;
        }

        int offset = oy * useStride + ox * 4;
        _bitmap.WritePixels(new Int32Rect(0, 0, cw, ch), use, useStride, offset);
    }

    /// <summary>第二路画面，自己一张位图与一份滤镜缓冲，避免和 A 路互相覆盖。</summary>
    private void DrawFrameB(byte[] buffer, int w, int h, int stride)
    {
        if (w <= 1 || h <= 1) return;

        byte[] use = buffer;
        int useStride = stride;
        if (_filter.Strength > 0 && _filter.AnyEffect)
        {
            _filterBufB = FilterChain.Apply(buffer, w, h, stride, _filterBufB, _filter);
            use = _filterBufB;
            useStride = w * 4;
        }

        double digitalB = Math.Max(1.0, _engineB?.DigitalZoom ?? _zoom);
        int cw = w, ch = h, ox = 0, oy = 0;
        if (digitalB > 1.02)
        {
            cw = ((int)(w / digitalB)) & ~1;
            ch = ((int)(h / digitalB)) & ~1;
            if (cw < 2 || ch < 2) { cw = w; ch = h; }
            else { ox = (w - cw) / 2; oy = (h - ch) / 2; }
        }

        if (_bitmapB == null || _bmpBW != cw || _bmpBH != ch)
        {
            _bmpBW = cw;
            _bmpBH = ch;
            _bitmapB = new WriteableBitmap(cw, ch, 96, 96, PixelFormats.Bgra32, null);
            PreviewImageB.Source = _bitmapB;
        }

        int offset = oy * useStride + ox * 4;
        _bitmapB.WritePixels(new Int32Rect(0, 0, cw, ch), use, useStride, offset);
    }


    // ══════════════ 演示画面 ══════════════

    private void StartDemoUi(string reason)
    {
        _demo = true;
        _cam.StartDemo();

        _engine = new CaptureEngine(_cam, _settings) { Filter = _filter };
        _engine.DenoiseEnabled = _settings.Denoise;
        ApplyZoomToEngines();

        EmptyState.Visibility = Visibility.Collapsed;
        DeviceNameText.Text = UiText.L5("演示画面 · 未连接摄像头", "Demo · no camera", "데모 · 카메라 연결 안 됨", "演示畫面 · 未連接鏡頭", "Демо · камера не подключена");
        FormatInfoText.Text = "1280×720 · DEMO · 30fps";
        PixelText.Text = "0.9MP";
        StatusText.Text = reason;
        RecBadge.Visibility = Visibility.Collapsed;

        BuildFlyouts();
        RefreshParamValues();
        ApplyAspectToStage();
        SyncZoomUi();
        BuildFilterChips();
    }

    // ══════════════ 滤镜条 ══════════════

    private void BuildFilterChips()
    {
        FilterStrip.Children.Clear();
        _filterChips.Clear();

        foreach (var p in FilterChain.Presets)
        {
            // 竖排列表：整条撑满左栏宽度，鼠标滚轮上下切换
            var chip = new Border
            {
                CornerRadius = new CornerRadius(13),
                Padding = new Thickness(12, 6, 10, 6),
                Margin = new Thickness(0, 0, 0, 4),
                Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = ChipRestBrush(),
                Child = new TextBlock
                {
                    Text = FilterChain.Name(p),
                    FontSize = 11,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Foreground = new SolidColorBrush(ChipRestFore()),
                    FontFamily = new FontFamily("Microsoft YaHei UI"),
                },
            };

            var preset = p;
            chip.MouseLeftButtonUp += (_, _) => SelectFilter(preset);
            chip.MouseEnter += (_, _) => { if (_filter.Preset != preset) chip.Background = ChipHoverBrush(); };
            chip.MouseLeave += (_, _) => { if (_filter.Preset != preset) chip.Background = ChipRestBrush(); };

            FilterStrip.Children.Add(chip);
            _filterChips[p] = chip;
        }

        RefreshFilterChips();
        // 布局完成后才知道是否溢出，稍后更新右侧渐隐
        Dispatcher.BeginInvoke(new Action(UpdateFilterFade), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private void SelectFilter(FilterPreset p)
    {
        _filter.Preset = p;
        RefreshFilterChips();
        if (_filterChips.TryGetValue(p, out var chip)) chip.BringIntoView();
        _settings.FilterPreset = p.ToString();
        _settings.Save();
        StatusText.Text = UiText.L5("滤镜 · ", "Filter · ", "필터 · ", "濾鏡 · ", "Фильтр · ") + FilterChain.Name(p) + " (" + FilterChain.EnglishName(p) + ")";
    }

    private void RefreshFilterNames()
    {
        foreach (var (p, chip) in _filterChips)
            if (chip.Child is TextBlock t) t.Text = FilterChain.Name(p);
    }

    private void RefreshFilterChips()
    {
        var light = ThemeManager.IsLight;
        var (selBg, selFg, _) = ThemeManager.Accent(light, _settings.ShutterStyle);

        foreach (var (p, chip) in _filterChips)
        {
            bool on = p == _filter.Preset;
            chip.Background = on ? new SolidColorBrush(selBg) : ChipRestBrush();
            if (chip.Child is TextBlock t)
            {
                t.Foreground = new SolidColorBrush(on ? selFg : ChipRestFore());
                t.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }
    }

    private byte ChipRestAlpha() => (byte)(ThemeManager.IsLight ? 0x12 : 0x14);

    private SolidColorBrush ChipRestBrush()
    {
        var a = ChipRestAlpha();
        return ThemeManager.IsLight
            ? new SolidColorBrush(Color.FromArgb(a, 0x00, 0x00, 0x00))
            : new SolidColorBrush(Color.FromArgb(a, 0xFF, 0xFF, 0xFF));
    }

    private SolidColorBrush ChipHoverBrush() => ThemeManager.IsLight
        ? new SolidColorBrush(Color.FromArgb(0x20, 0x00, 0x00, 0x00))
        : new SolidColorBrush(Color.FromArgb(0x24, 0xFF, 0xFF, 0xFF));

    private Color ChipRestFore() => ThemeManager.IsLight
        ? Color.FromRgb(0x4E, 0x4E, 0x5A)
        : Color.FromRgb(0xA6, 0xA6, 0xB4);

    private void FilterStrength_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (FilterStrengthText == null) return;
        _filter.Strength = Math.Clamp(e.NewValue / 100.0, 0, 1);
        FilterStrengthText.Text = ((int)Math.Round(e.NewValue)).ToString();
        if (IsLoaded)
        {
            _settings.FilterStrength = _filter.Strength;
        }
    }

    /// <summary>把「光圈 / 快门 / ISO / EV / 白平衡 / 对比度 / 亮度」这些参数真接到画面上。</summary>
    private void SyncFilterFromKnob(string key, double v)
    {
        switch (key)
        {
            case "Ev":
                _filter.Exposure = v;
                _settings.FilterExposure = v;
                break;
            case "Iso":
                _filter.Gain = Math.Clamp(v / 200.0, 1, 8);
                _settings.FilterGain = _filter.Gain;
                break;
            case "WhiteBalance":
            case "Wb":
                _filter.Kelvin = (int)Math.Round(v);
                _settings.FilterKelvin = _filter.Kelvin;
                break;
            case "Contrast":
                _filter.Contrast = Math.Clamp(v / 100.0, -1, 1);
                _settings.FilterContrast = _filter.Contrast;
                break;
            case "Brightness":
                _filter.Saturation = Math.Clamp(v / 400.0, -1, 1);
                break;
            case "Shutter":
            case "Exposure":
                // 快门在软件模拟里换算成增益，1/30s ≈ 1x，越长越亮
                _filter.Exposure = Math.Clamp(Math.Log2(Math.Max(1, v) / 2.0), -3, 3);
                break;
            default:
                return;
        }

        _settings.Save();
    }

    /// <summary>把按键拼成 Ctrl+Up 这种字符串。</summary>
    private static string ComboOf(Key k)
    {
        var parts = new List<string>();
        var m = Keyboard.Modifiers;
        if ((m & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((m & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((m & ModifierKeys.Shift) != 0) parts.Add("Shift");
        parts.Add(k switch
        {
            Key.OemPlus => "=",
            Key.OemMinus => "-",
            Key.Enter or Key.Return => "Enter",
            Key.Escape => "Esc",
            _ => k.ToString(),
        });
        return string.Join("+", parts);
    }

    private bool Hit(string action, KeyEventArgs e)
    {
        var combo = _settings.Shortcuts.TryGetValue(action, out var v) ? v : null;
        return !string.IsNullOrWhiteSpace(combo) && ComboOf(e.Key) == combo;
    }

    /// <summary>键盘快捷：快捷键表 + [ ] 切滤镜、+ - 调强度。</summary>
    private void OnPreviewKey(object sender, KeyEventArgs e)
    {
        if (Hit("shot", e)) { Shutter_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
        if (Hit("video", e)) { SetMode(0); e.Handled = true; return; }
        if (Hit("photo", e)) { SetMode(1); e.Handled = true; return; }
        if (Hit("dual", e)) { ModeDual_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
        if (Hit("mirror", e)) { Mirror_Click(this, new RoutedEventArgs()); e.Handled = true; return; }
        if (Hit("filterUp", e) || Hit("filterDown", e))
        {
            var all = FilterChain.Presets;
            int i = Array.IndexOf(all, _filter.Preset);
            int step = Hit("filterDown", e) ? 1 : all.Length - 1;
            SelectFilter(all[(i + step) % all.Length]);
            e.Handled = true;
            return;
        }
        if (Hit("zoomIn", e) || Hit("zoomOut", e))
        {
            double max = ZoomSlider.Maximum;
            ZoomSlider.Value = Math.Clamp(ZoomSlider.Value + (Hit("zoomIn", e) ? 0.5 : -0.5), 1.0, max);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.OemOpenBrackets || e.Key == Key.OemCloseBrackets)
        {
            var all = FilterChain.Presets;
            int i = Array.IndexOf(all, _filter.Preset);
            int step = e.Key == Key.OemCloseBrackets ? 1 : all.Length - 1;
            SelectFilter(all[(i + step) % all.Length]);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Add || e.Key == Key.OemPlus)
        {
            FilterStrengthSlider.Value = Math.Min(100, FilterStrengthSlider.Value + 10);
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Subtract || e.Key == Key.OemMinus)
        {
            FilterStrengthSlider.Value = Math.Max(0, FilterStrengthSlider.Value - 10);
            e.Handled = true;
            return;
        }
    }

    // ══════════════ 分析叠加层 ══════════════

    private void UpdateAnalysis(byte[] buffer, int w, int h, int stride)
    {
        bool wantGrid = _settings.HistogramOn || _settings.ZebraOn || _settings.PeakingOn || _settings.FalseColorOn;
        if (!wantGrid) { OverlayImage.Source = null; return; }

        var now = DateTime.Now;
        if ((now - _lastAnalysisAt).TotalMilliseconds < 120) return;
        _lastAnalysisAt = now;

        try
        {
            var opts = new FrameAnalysisOptions
            {
                WantHistogram = _settings.HistogramOn,
                WantZebra = _settings.ZebraOn,
                ZebraThreshold = _settings.ZebraThreshold,
                WantPeaking = _settings.PeakingOn,
                WantFalseColor = _settings.FalseColorOn,
                TargetWidth = 480,
            };

            var result = ImageProcessor.Analyze(buffer, w, h, stride, opts);

            if (_settings.HistogramOn)
                DrawHistogram(result);

            if (result.Overlay != null && result.Overlay.Length > 0)
            {
                var bmp = new WriteableBitmap(result.OverlayW, result.OverlayH, 96, 96, PixelFormats.Bgra32, null);
                bmp.WritePixels(new Int32Rect(0, 0, result.OverlayW, result.OverlayH), result.Overlay,
                    result.OverlayW * 4, 0);
                OverlayImage.Source = bmp;
            }

            ExposureHint.Text = $"亮 {result.MeanLum:0} · 过曝 {result.OverRatio:0.0}%";
        }
        catch { }
    }

    private void DrawHistogram(FrameAnalysisResult r)
    {
        HistoCanvas.Children.Clear();
        double cw = HistoCanvas.Width;
        double ch = HistoCanvas.Height;

        int max = 1;
        for (int i = 0; i < 256; i++)
        {
            if (r.HistR[i] > max) max = r.HistR[i];
            if (r.HistG[i] > max) max = r.HistG[i];
            if (r.HistB[i] > max) max = r.HistB[i];
        }
        foreach (var (channels, color) in new[]
                 {
                     (r.HistR, Color.FromArgb(0xCC, 0xFF, 0x5C, 0x6A)),
                     (r.HistG, Color.FromArgb(0xCC, 0x5C, 0xE0, 0x9A)),
                     (r.HistB, Color.FromArgb(0xCC, 0x64, 0x8C, 0xFF)),
                 })
        {
            var pts = new PointCollection();
            for (int i = 0; i < 256; i++)
            {
                double x = i / 255.0 * cw;
                double y = ch - (channels[i] / (double)max) * ch;
                pts.Add(new Point(x, y));
            }

            var pl = new System.Windows.Shapes.Polyline
            {
                Points = pts,
                Stroke = new SolidColorBrush(color),
                StrokeThickness = 1,
                Opacity = 0.85,
            };
            HistoCanvas.Children.Add(pl);
        }
    }

    // ══════════════ HUD ══════════════

    private void UpdateHud()
    {
        var live = _dual ? Math.Max(_fps, _camB.MeasuredFps) : _fps;
        FpsText.Text = $"{live:0} fps · {_latencyMs:0} ms";
        RefreshParamValues();

        if (_recording)
        {
            var elapsed = _engine?.RecordElapsed ?? TimeSpan.Zero;
            RecTimeText.Text = $"{elapsed:mm\\:ss}";
        }
    }

    private void OnCameraStatus(string status)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => OnCameraStatus(status));
            return;
        }
        StatusText.Text = status;
        App.Log(status);
    }

    // ══════════════ 参数面板 ══════════════

    private void BuildFlyouts()
    {
        _flyouts.Clear();

        _flyouts["Aperture"] = MakeFlyout("Aperture", "光圈", _formatAperture);
        _flyouts["Exposure"] = MakeFlyout("Exposure", "快门", _formatExposure);
        _flyouts["Iso"] = MakeFlyout("Iso", "感光度 ISO", v => $"ISO {v:0}");
        _flyouts["Ev"] = MakeFlyout("Ev", "曝光补偿", v => $"{v:+0.0;-0.0;0.0} EV");
        _flyouts["WhiteBalance"] = MakeFlyout("WhiteBalance", "白平衡", v => $"{v:0} K");
        _flyouts["Focus"] = MakeFlyout("Focus", "手动对焦", v => $"{v:0}");
        _flyouts["Brightness"] = MakeFlyout("Brightness", "亮度", v => $"{v:0}");
        _flyouts["Contrast"] = MakeFlyout("Contrast", "对比度", v => $"{v:0}");
    }

    private static string _formatExposure(double v)
    {
        var sec = v / 10_000_000.0;
        if (sec <= 0) return "自动";
        return sec >= 0.4 ? $"{sec:0.0} s" : $"1/{Math.Round(1 / sec):0} s";
    }

    private static string _formatAperture(double v) => $"f/{v:0.0}";

    private ParamFlyout MakeFlyout(string key, string title, Func<double, string> format)
    {
        var flyout = new ParamFlyout(title, key, format);
        flyout.ValueChanged += v =>
        {
            if (_cam.SetKnob(key, v))
            {
                App.Log($"{key} → {v}");
                SyncFilterFromKnob(key, v);
            }
            RefreshParamValues();
        };
        flyout.AutoChanged += a =>
        {
            if (_cam.SetKnobAuto(key, a)) App.Log($"{key} auto → {a}");
            RefreshParamValues();
        };
        return flyout;
    }

    private void ShowFlyout(string key, UIElement anchor)
    {
        var knob = _cam.GetKnob(key);
        var flyout = _flyouts.GetValueOrDefault(key);
        if (flyout == null) return;

        flyout.Configure(knob ?? Knob.Unsupported(key));
        flyout.PlacementTarget = anchor;
        flyout.IsOpen = true;
    }

    /// <summary>顶部只留硬件真能用的五项：连拍张数 / 色温 / 曝光 / 摄像头 / 自动。</summary>
    private void RefreshParamValues()
    {
        if (ValBurst == null) return;

        ValBurst.Text = _burstCount == 1
            ? UiText.T("param.oneShot")
            : string.Format(UiText.T("param.nShots"), _burstCount);

        ValKelvin.Text = _kelvin + "K";
        ValEv.Text = _filter.Exposure.ToString("+0.0;-0.0;0.0");
        if (EvValueText != null) EvValueText.Text = ValEv.Text + " EV";

        var name = _cam.Device?.Name ?? _settings.LastDeviceName ?? "—";
        ValDevice.Text = name.Length > 16 ? name.Substring(0, 15) + "…" : name;

        ValAuto.Text = UiText.T("param.auto");
    }

    // ══════════════ 顶部五参数交互 ══════════════

    /// <summary>快门：点一下弹出 1~5 张，再点一下收回；不再使用系统白菜单。</summary>
    private void Burst_Click(object sender, RoutedEventArgs e)
    {
        if (BurstPanel.Visibility == Visibility.Visible)
        {
            BurstPanel.Visibility = Visibility.Collapsed;
            return;
        }
        CloseParamPanels(BurstPanel);
        BurstOptions.Children.Clear();
        for (int n = 1; n <= 5; n++)
        {
            int c = n;
            var b = new Button
            {
                Style = (Style)FindResource("MiniChip"),
                Margin = new Thickness(n == 1 ? 0 : 7, 0, 0, 0),
                Content = c == 1 ? UiText.T("param.oneShot") : string.Format(UiText.T("param.nShots"), c),
                Foreground = new SolidColorBrush(c == _burstCount ? Color.FromRgb(0x9C, 0xB0, 0xFF) : Color.FromRgb(0xC8, 0xC8, 0xD4)),
            };
            b.Click += (_, _) =>
            {
                _burstCount = c;
                BurstPanel.Visibility = Visibility.Collapsed;
                RefreshParamValues();
                StatusText.Text = c == 1 ? UiText.L5("快门 · 单张", "Shutter · single", "셔터 · 단일", "快門 · 單張", "Затвор · один кадр")
                    : string.Format(UiText.L5("快门 · 1 秒连拍 {0} 张", "Shutter · {0} frames in 1 s", "셔터 · 1초 {0}장", "快門 · 1 秒連拍 {0} 張", "Затвор · {0} кадров за 1 с"), c);
            };
            BurstOptions.Children.Add(b);
        }
        BurstPanel.Visibility = Visibility.Visible;
    }

    private void Kelvin_Click(object sender, RoutedEventArgs e)
    {
        bool show = KelvinPanel.Visibility != Visibility.Visible;
        CloseParamPanels(KelvinPanel);
        KelvinPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Kelvin_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (KelvinValue == null || _settings == null) return;
        _kelvin = (int)Math.Round(e.NewValue);
        _filter.Kelvin = _kelvin;
        _settings.FilterKelvin = _kelvin;
        KelvinValue.Text = _kelvin + "K";
        RefreshParamValues();
    }

    private void KelvinReset_Click(object sender, RoutedEventArgs e) => SetKelvin(5600);

    private void KelvinPreset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag && int.TryParse(tag, out var k)) SetKelvin(k);
    }

    private void SetKelvin(int kelvin)
    {
        _kelvin = Math.Clamp(kelvin, 2000, 10000);
        _filter.Kelvin = _kelvin;
        _settings.FilterKelvin = _kelvin;
        KelvinSlider.Value = _kelvin;
        KelvinValue.Text = _kelvin + "K";
        _settings.Save();
        RefreshParamValues();
        StatusText.Text = UiText.L5("色温 ", "Temperature ", "색온도 ", "色溫 ", "Температура ") + _kelvin + "K";
    }

    /// <summary>曝光：点一下展开可拖动进度条，再点一下收回。</summary>
    private void Ev_Click(object sender, RoutedEventArgs e)
    {
        if (EvPanel.Visibility == Visibility.Visible)
        {
            EvPanel.Visibility = Visibility.Collapsed;
            return;
        }
        CloseParamPanels(EvPanel);
        EvSlider.Value = Math.Clamp(_filter.Exposure, -3, 3);
        EvPanel.Visibility = Visibility.Visible;
    }

    private void EvSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (EvValueText == null || _settings == null) return;
        double ev = Math.Round(e.NewValue * 2) / 2;
        _filter.Exposure = ev;
        _settings.FilterExposure = ev;
        if (EvValueText != null) EvValueText.Text = ev.ToString("+0.0;-0.0;0.0") + " EV";
        RefreshParamValues();
        _settings.Save();
    }

    /// <summary>一键回自动：曝光 0、5600K、1.0x、单张、关补光。</summary>
    private void Auto_Click(object sender, RoutedEventArgs e)
    {
        _filter.Exposure = 0;
        _settings.FilterExposure = 0;
        _settings.FilterKelvin = 5600;
        _kelvin = 5600;
        KelvinSlider.Value = 5600;
        _zoom = 1.0;
        ZoomSlider.Value = 1.0;
        _burstCount = 1;
        FlashBtn.IsChecked = false;
        try { _cam.SetTorch(false); } catch { }
        ApplyZoomToEngines();
        _settings.Save();
        RefreshParamValues();
        SyncZoomUi();
        StatusText.Text = "已恢复自动（曝光 0 · 5600K · 1.0x）";
    }

    // ══════════════ 左侧胶囊 ══════════════

    /// <summary>画幅：点开下拉，一列可选比例。</summary>
    private void Aspect_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        foreach (var r in new[] { "1:1", "3:2", "2:3", "4:3", "3:4", "9:16", "16:9", "9:21", "21:9" })
        {
            var caption = r == "16:9" ? r + "（默认）" : r;
            var item = new MenuItem { Header = caption, Tag = r, IsCheckable = true };
            item.IsChecked = _settings.AspectRatio == r;
            item.Click += (_, _) =>
            {
                _settings.AspectRatio = r;
                AspectText.Text = r;
                _settings.Save();
                ApplyAspectToStage();
                StatusText.Text = "画幅已切换：" + r;
            };
            menu.Items.Add(item);
        }
        ShowMenu(menu, sender);
    }

    /// <summary>格式：点开下拉，一列可选。</summary>
    private void Format_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();
        foreach (var f in new[] { "JPG", "PNG", "WEBP" })
        {
            var item = new MenuItem { Header = f, Tag = f, IsCheckable = true };
            item.IsChecked = _settings.StillFormat == f;
            item.Click += (_, _) =>
            {
                _settings.StillFormat = f;
                FormatText.Text = f;
                _settings.Save();
                StatusText.Text = "照片格式：" + f;
            };
            menu.Items.Add(item);
        }
        ShowMenu(menu, sender);
    }

    private void ShowMenu(ContextMenu menu, object sender)
    {
        if (sender is FrameworkElement fe)
        {
            menu.PlacementTarget = fe;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            menu.IsOpen = true;
        }
    }

    private void Pixel_Click(object sender, RoutedEventArgs e)
    {
        _settings.PixelTier = _settings.PixelTier switch
        {
            "FULL" => "HALF",
            "HALF" => "QUARTER",
            _ => "FULL",
        };
        _settings.Save();
        ApplyPixelTierLabel();
    }

    private void Flash_Click(object sender, RoutedEventArgs e)
    {
        if (!_cam.TorchSupported)
        {
            FlashBtn.IsChecked = false;
            StatusText.Text = "此摄像头不支持闪光灯 / 补光";
            return;
        }
        _cam.SetTorch(FlashBtn.IsChecked == true);
    }

    private void Denoise_Click(object sender, RoutedEventArgs e)
    {
        _settings.Denoise = DenoiseBtn.IsChecked == true;
        if (_engine != null) _engine.DenoiseEnabled = _settings.Denoise;
        _settings.Save();
    }

    private void Lut_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择 .cube LUT",
            Filter = "Cube LUT (*.cube)|*.cube|所有文件|*.*",
        };
        if (dlg.ShowDialog() != true) return;

        var lut = CubeLut.Load(dlg.FileName);
        if (lut == null)
        {
            StatusText.Text = "LUT 解析失败";
            return;
        }

        _settings.LutPath = dlg.FileName;
        _settings.Save();
        if (_engine != null) _engine.Lut = lut;

        LutText.Text = "LUT · 已载";
        LutText.Foreground = new SolidColorBrush(Color.FromRgb(0x7D, 0xFF, 0xB0));
        StatusText.Text = "已加载 LUT：" + Path.GetFileName(dlg.FileName);
    }

    // ══════════════ 变焦：硬件优先，剩余部分才做数码裁切 ══════════════

    private void Zoom_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ZoomText == null) return;
        _zoom = Math.Clamp(e.NewValue, 1.0, _mode == 0 ? 20.0 : 40.0);
        ApplyZoomToEngines();
        ZoomText.Text = _zoom.ToString("0.0") + "x";
        _lastVersion = -1;
        _lastVersionB = -1;
    }

    private void SyncZoomUi()
    {
        if (ZoomText == null) return;
        ZoomSlider.Maximum = _mode == 0 ? 20.0 : 40.0;
        ZoomHint.Text = (_mode == 0 ? "20x" : "40x");
        ZoomText.Text = _zoom.ToString("0.0") + "x";
        if (Math.Abs(ZoomSlider.Value - _zoom) > 0.01) ZoomSlider.Value = _zoom;
        ApplyZoomToEngines();
    }

    /// <summary>把目标倍率拆成“相机硬件倍率 + 剩余数码裁切”，避免预览与拍照重复裁切。</summary>
    private void ApplyZoomToEngines()
    {
        ApplyZoomOne(_cam, _engine);
        if (_dual && _engineB != null) ApplyZoomOne(_camB, _engineB);
    }

    private void ApplyZoomOne(CameraService cam, CaptureEngine? engine)
    {
        if (engine == null) return;
        double hwMax = 1.0;
        try
        {
            if (cam.ZoomSupported && cam.ZoomMax > 0)
            {
                hwMax = cam.ZoomMax <= 10.0 ? cam.ZoomMax : cam.ZoomMax / 100.0;
                hwMax = Math.Clamp(hwMax, 1.0, 20.0);
            }
        }
        catch { hwMax = 1.0; }

        double hw = Math.Min(_zoom, hwMax);
        bool ok = false;
        if (hw > 1.02)
        {
            try { ok = cam.SetZoom(hw * 100.0); } catch { ok = false; }
        }
        else hw = 1.0;

        engine.HardwareZoomActive = ok && hw > 1.02;
        engine.HardwareZoom = engine.HardwareZoomActive ? hw : 1.0;
        engine.DigitalZoom = Math.Max(1.0, _zoom / engine.HardwareZoom);
    }

    // ══════════════ 快门 / 三模式 ══════════════

    private void ModePhoto_Click(object sender, RoutedEventArgs e) => SetMode(1);
    private void ModeVideo_Click(object sender, RoutedEventArgs e) => SetMode(0);

    /// <summary>双摄是叠加开关：亮着时「拍照」变拼图、「录像」变双路/合并，再点一下取消。</summary>
    private void ModeDual_Click(object sender, RoutedEventArgs e)
    {
        if (_dual) { CloseDual(); return; }
        if (_dualPrompt) { HideDualPrompt(); SetMode(1); return; }
        Dual_Click(this, new RoutedEventArgs());
    }

    private void SetMode(int mode)
    {
        if (mode != 0 && mode != 1) return;
        _mode = mode;
        ModeVideoBtn.IsChecked = mode == 0;
        ModePhotoBtn.IsChecked = mode == 1;
        if (ZoomSlider != null)
        {
            ZoomSlider.Maximum = mode == 0 ? 20.0 : 40.0;
            ZoomHint.Text = (mode == 0 ? "20x" : "40x");
            if (_zoom > ZoomSlider.Maximum) { _zoom = ZoomSlider.Maximum; ZoomSlider.Value = _zoom; }
        }
        ApplyModeVisual();
        UpdateDualBar();
    }

    private void ApplyModeVisual()
    {
        var light = ThemeManager.IsLight;
        var (selBg, selFg, _) = ThemeManager.Accent(light, _settings.ShutterStyle);
        var muted = light ? Color.FromRgb(0x6E, 0x6E, 0x7A) : Color.FromRgb(0x8A, 0x8A, 0x98);
        var clear = new SolidColorBrush(Colors.Transparent);

        PaintMode(ModeVideoBtn, ModeVideoGlyph, ModeVideoText, _mode == 0, selBg, selFg, muted, clear);
        PaintMode(ModePhotoBtn, ModePhotoGlyph, ModePhotoText, _mode == 1, selBg, selFg, muted, clear);
        PaintMode(ModeDualBtn, ModeDualGlyph, ModeDualText, _dual || _dualPrompt, selBg, selFg, muted, clear);
    }

    private static void PaintMode(ToggleButton btn, TextBlock glyph, TextBlock label,
        bool on, Color selBg, Color selFg, Color muted, Brush clear)
    {
        btn.ApplyTemplate();
        if (btn.Template?.FindName("bd", btn) is Border bd)
            bd.Background = on ? new SolidColorBrush(selBg) : clear;
        var fg = new SolidColorBrush(on ? selFg : muted);
        glyph.Foreground = fg;
        label.Foreground = fg;
    }

    private void UpdateDualBar()
    {
        if (DualBar == null) return;
        DualBar.Visibility = _dual && _mode == 0 ? Visibility.Visible : Visibility.Collapsed;
        CombineBtn.IsChecked = _dualCombine;
        SplitBtn.IsChecked = !_dualCombine;
    }

    private void Combine_Click(object sender, RoutedEventArgs e)
    {
        _dualCombine = true;
        _settings.DualCombine = true;
        _settings.Save();
        UpdateDualBar();
        StatusText.Text = "双摄录像：左右合并成一个视频";
    }

    private void Split_Click(object sender, RoutedEventArgs e)
    {
        _dualCombine = false;
        _settings.DualCombine = false;
        _settings.Save();
        UpdateDualBar();
        StatusText.Text = "双摄录像：两路分别出片";
    }

    private async void Shutter_Click(object sender, RoutedEventArgs e)
    {
        if (_engine == null)
        {
            StatusText.Text = "相机还没连上";
            return;
        }

        if (_recording)
        {
            var path = _engine.StopRecording();
            string? pathB = null;
            if (_engineB?.IsRecording == true) pathB = _engineB.StopRecording();
            _recording = false;
            RecBadge.Visibility = Visibility.Collapsed;

            string? mergeError = null;
            if (_dual && _dualCombine && path != null && pathB != null)
            {
                string outPath = Path.Combine(Path.GetDirectoryName(path) ?? _settings.SaveFolder,
                    Path.GetFileNameWithoutExtension(path) + "_DUAL.mp4");
                var merged = DualComposer.MergeVideos(path, pathB, outPath, out mergeError);
                if (merged != null)
                {
                    try { File.Delete(path); File.Delete(pathB); } catch { }
                    path = merged;
                    pathB = null;
                }
            }

            if (path != null) ShowThumb(path);
            if (mergeError != null)
                StatusText.Text = "合并失败（" + mergeError + "），两路原片已保留";
            else if (pathB != null)
                StatusText.Text = $"两路录像已保存：{Path.GetFileName(path ?? "")} ＋ {Path.GetFileName(pathB)}";
            else if (_dual && _dualCombine)
                StatusText.Text = "双摄录像已合并：" + Path.GetFileName(path ?? "");
            else
                StatusText.Text = "录像已保存：" + Path.GetFileName(path ?? "");
            return;
        }

        // 录制模式下点快门开始录像
        if (_mode == 0)
        {
            var path = _engine.StartRecording();
            if (path == null)
            {
                StatusText.Text = "录像启动失败：" + (_engine.LastError ?? "未知原因");
                return;
            }

            if (_dual && _engineB != null)
            {
                if (_engineB.StartRecording() == null)
                    StatusText.Text = "主路已录 · B 路启动失败：" + (_engineB.LastError ?? "未知原因");
            }

            _recording = true;
            RecBadge.Visibility = Visibility.Visible;
            StatusText.Text = _dual
                ? (_dualCombine ? "双摄录制中 · 左右合并…" : "双摄录制中 · 两路分别…")
                : "录制中…";
            return;
        }

        PlayShutterFlash();
        if (_settings.ShutterSound) ShutterSound.Play();

        // 连拍：n 张全部在约 1 秒内完成，间隔 = 1000 / n 毫秒
        int shots = Math.Max(1, _burstCount);
        int gap = shots > 1 ? (int)(1000.0 / shots) : 0;
        var saved = new List<string>();

        for (int i = 0; i < shots; i++)
        {
            if (_dual && _engineB != null)
            {
                // 双摄拍照 = 拼图：左 A 右 B 合成一张
                var a = await _engine.CaptureStillAsync();
                var b = await _engineB.CaptureStillAsync();
                if (a != null && b != null)
                {
                    var outPath = _settings.BuildStillPath("jpg", "_DUAL");
                    var merged = DualComposer.MergeStills(a, b, outPath, out var why);
                    if (merged != null)
                    {
                        try { File.Delete(a); File.Delete(b); } catch { }
                        saved.Add(merged);
                    }
                    else
                    {
                        saved.Add(a);
                        saved.Add(b);
                        StatusText.Text = "拼图失败（" + (why ?? "未知") + "），已保留两路原片";
                    }
                }
                else if (a != null) saved.Add(a);
                else if (b != null) saved.Add(b);
            }
            else
            {
                var still = await _engine.CaptureStillAsync();
                if (still != null) saved.Add(still);
            }
            if (gap > 0 && i < shots - 1) await Task.Delay(gap);
        }

        if (saved.Count == 0)
        {
            StatusText.Text = UiText.T("ui.shotFail");
            return;
        }

        _lastShotPath = saved[0];
        ShowThumb(saved[0]);

        if (shots > 1)
        {
            StatusText.Text = $"连拍 {shots} 张 · 已存 {saved.Count} 个文件（{Path.GetFileName(saved[0])} …）";
        }
        else if (_dual)
        {
            StatusText.Text = "双摄拼图已保存：" + Path.GetFileName(saved[0]);
        }
        else
        {
            StatusText.Text = "已保存 " + Path.GetFileName(saved[0]);
        }
    }

    private void PlayShutterFlash()
    {
        var anim = new DoubleAnimation(0.0, 0.80, TimeSpan.FromMilliseconds(40))
        {
            AutoReverse = true,
        };
        FlashLayer.BeginAnimation(OpacityProperty, anim);
    }

    private void ShowThumb(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.DecodePixelWidth = 180;
            bmp.EndInit();
            bmp.Freeze();
            ThumbImage.Source = bmp;
            ThumbBorder.Visibility = Visibility.Visible;
        }
        catch { }
    }

    private void Thumb_Click(object sender, MouseButtonEventArgs e)
    {
        var folder = _settings.SaveFolder;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch { }
    }

    // ══════════════ 设置入口（原「菜单 + 更多」合并成一个） ══════════════

    private void Settings_Click(object sender, RoutedEventArgs e)
    {
        CloseAllParamPanels();
        OpenSettings();
    }

    private void Help_Click(object sender, RoutedEventArgs e)
    {
        CloseAllParamPanels();
        HelpOverlay.Visibility = Visibility.Visible;
    }

    private void HelpClose_Click(object sender, RoutedEventArgs e) => HelpOverlay.Visibility = Visibility.Collapsed;

    private void FilterScroll_Wheel(object sender, MouseWheelEventArgs e)
    {
        FilterScroll.ScrollToVerticalOffset(FilterScroll.VerticalOffset - e.Delta / 2.0);
        e.Handled = true;
    }

    private void UpdateFilterFade()
    {
        // 竖排列表不再需要右侧渐隐，留空以兼容旧调用
    }

    private void OpenFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusText.Text = "打开文件夹失败：" + ex.Message;
        }
    }

    private void ShowAbout()
    {
        MessageBox.Show(
            "Frame Cam · 极帧相机\n\n" +
            "把 PC 摄像头当摄影器材用的桌面专业相机。\n" +
            "硬件直控曝光 / 白平衡 / ISO / 对焦，硬件不支持时自动转为软件模拟并明确标注。\n\n" +
            "极帧社 FrameLab FY · TXJ\n" +
            $"界面引擎：WPF + Windows.Media.Capture\n保存目录：{_settings.SaveFolder}",
            "关于 Frame Cam", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    // ══════════════ 窗口 ══════════════

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_reallyExit || _automation || !_settings.MinimizeToTray || _tray == null) return;
        e.Cancel = true;
        Hide();
        _tray.BalloonTipTitle = "Frame Cam";
        _tray.BalloonTipText = UiText.L5("相机还在后台运行，右键托盘图标可拍照或退出。",
            "Frame Cam is still running in the tray. Right-click for capture or exit.",
            "카메라는 트레이에서 계속 실행 중입니다. 우클릭으로 촬영/종료하세요.",
            "相機還在後台執行，右鍵托盤圖示可拍照或退出。",
            "Камера работает в фоне. Щёлкните правой кнопкой в трее для снимка или выхода.");
        try { _tray.ShowBalloonTip(3000); } catch { }
    }

    private void TitleBar_Drag(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            Maximize_Click(sender, e);
            return;
        }
        try { DragMove(); } catch { }
    }

    private async void Device_Click(object sender, RoutedEventArgs e)
    {
        if (DevicePanel.Visibility == Visibility.Visible)
        {
            DevicePanel.Visibility = Visibility.Collapsed;
            return;
        }
        CloseParamPanels(DevicePanel);
        DevicePanel.Visibility = Visibility.Visible;
        DeviceListPanel.Children.Clear();
        DevicePanelCount.Text = "…";

        var devices = await CameraService.EnumerateAsync();
        DevicePanelCount.Text = devices.Count.ToString();
        DeviceDualButton.Visibility = devices.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        if (devices.Count == 0)
        {
            DeviceListPanel.Children.Add(new TextBlock
            {
                Text = UiText.L5("没有可用摄像头", "No camera available", "사용 가능한 카메라 없음", "沒有可用鏡頭", "Нет доступных камер"),
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(0x8A, 0x8A, 0x98)),
                Margin = new Thickness(0, 8, 0, 4),
            });
            return;
        }

        foreach (var d in devices)
        {
            bool live = d.Id == _cam.Device?.Id;
            var btn = new Button
            {
                Style = (Style)FindResource("MiniChip"),
                Margin = new Thickness(0, 0, 0, 6),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Padding = new Thickness(12, 9, 12, 9),
                Tag = d,
                Background = new SolidColorBrush(live ? Color.FromArgb(0x24, 0x6C, 0x8B, 0xFF) : Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)),
            };
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel();
            left.Children.Add(new TextBlock
            {
                Text = (live ? "●  " : "○  ") + d.Name,
                FontSize = 12,
                Foreground = new SolidColorBrush(Color.FromRgb(0xF0, 0xF0, 0xF6)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 260,
            });
            left.Children.Add(new TextBlock
            {
                Text = UiText.T("ui.camIndex") + " " + d.Index,
                FontSize = 9.5,
                Foreground = new SolidColorBrush(Color.FromRgb(0x7E, 0x7E, 0x8C)),
                Margin = new Thickness(0, 2, 0, 0),
            });
            Grid.SetColumn(left, 0);
            row.Children.Add(left);
            var badge = new TextBlock
            {
                Text = live ? "ON" : "",
                FontSize = 9,
                Foreground = new SolidColorBrush(Color.FromRgb(0x9C, 0xB0, 0xFF)),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(badge, 1);
            row.Children.Add(badge);
            btn.Content = row;
            var dev = d;
            btn.Click += async (_, _) =>
            {
                DevicePanel.Visibility = Visibility.Collapsed;
                if (_dual) CloseDual();
                HideDualPrompt();
                await OpenDeviceAsync(dev);
            };
            DeviceListPanel.Children.Add(btn);
        }
    }

    private async void DeviceDual_Click(object sender, RoutedEventArgs e)
    {
        DevicePanel.Visibility = Visibility.Collapsed;
        await OpenDualAsync();
    }

    // ══════════════ 双摄 ══════════════

    private async void Dual_Click(object sender, RoutedEventArgs e) => await OpenDualAsync();

    private async Task OpenDualAsync()
    {
        if (_dual) { CloseDual(); return; }

        if (_engine == null)
        {
            StatusText.Text = UiText.L5("主相机还没连上，先接一台再开双摄", "Main camera is not connected yet", "메인 카메라가 아직 연결되지 않았습니다", "主相機還沒連上，先接一台再開雙攝", "Основная камера ещё не подключена");
            return;
        }

        var devices = await CameraService.EnumerateAsync();
        if (devices.Count < 2)
        {
            ShowDualMissing();
            return;
        }

        var other = devices.FirstOrDefault(d => d.Id != _cam.Device?.Id) ?? devices[1];
        StatusText.Text = UiText.L5("正在打开第二路：", "Opening second camera: ", "두 번째 채널 여는 중: ", "正在開啟第二路：", "Открытие второго канала: ") + other.Name;

        bool ok = await _camB.OpenAsync(other, null);
        if (!ok)
        {
            StatusText.Text = UiText.L5("第二路打开失败：", "Second camera failed: ", "두 번째 채널 실패: ", "第二路開啟失敗：", "Второй канал не открылся: ") + (string.IsNullOrWhiteSpace(_camB.LastOpenError)
                ? UiText.L5("可能被别的程序占用了", "it may be used by another app", "다른 앱이 사용 중일 수 있습니다", "可能被別的程式佔用了", "возможно, занят другим приложением") : _camB.LastOpenError);
            ShowDualMissing();
            return;
        }

        HideDualPrompt();
        _engineB = new CaptureEngine(_camB, _settings) { Filter = _filter, DenoiseEnabled = _settings.Denoise, PathSuffix = "_B" };
        _lastVersion = -1;
        _lastVersionB = -1;

        _dual = true;
        ApplyZoomToEngines();
        ModeDualBtn.IsChecked = true;
        PreviewImage.Visibility = Visibility.Collapsed;
        DualRoot.Visibility = Visibility.Visible;
        if (_bitmap != null) PreviewImageA.Source = _bitmap;

        DualNameA.Text = _cam.Device?.Name ?? "A";
        DualNameB.Text = other.Name;

        ApplyModeVisual();
        UpdateDualBar();
        StatusText.Text = UiText.L5("双摄已开 · A：", "Dual on · A: ", "듀얼 켜짐 · A: ", "雙攝已開 · A：", "Двойная включена · A: ") + $"{_cam.Device?.Name} / B: {other.Name}";
    }

    private void ShowDualMissing()
    {
        _dualPrompt = true;
        DualMissingOverlay.Visibility = Visibility.Visible;
        DualRoot.Visibility = Visibility.Collapsed;
        PreviewImage.Visibility = Visibility.Collapsed;
        ApplyModeVisual();
        StatusText.Text = UiText.T("ui.oneCam");
    }

    private void HideDualPrompt()
    {
        _dualPrompt = false;
        DualMissingOverlay.Visibility = Visibility.Collapsed;
        if (!_dual) PreviewImage.Visibility = Visibility.Visible;
    }

    private void DualMissingBack_Click(object sender, RoutedEventArgs e)
    {
        HideDualPrompt();
        SetMode(1);
    }

    private void CloseDual()
    {
        if (_engineB?.IsRecording == true) _engineB.StopRecording();

        _dual = false;
        _dualPrompt = false;
        DualMissingOverlay.Visibility = Visibility.Collapsed;
        DualRoot.Visibility = Visibility.Collapsed;
        PreviewImage.Visibility = Visibility.Visible;
        DualNameA.Text = "A";
        DualNameB.Text = "B";

        _engineB = null;
        _bitmapB = null;
        _filterBufB = null;
        _lastVersionB = -1;
        _ = _camB.CloseAsync();

        if (_bitmap != null) PreviewImage.Source = _bitmap;
        ModeDualBtn.IsChecked = false;
        ApplyModeVisual();
        UpdateDualBar();
        StatusText.Text = "已退出双摄";
    }

    // ══════════════ 柔光晕 ══════════════

    private void OnWindowMouseMove(object sender, MouseEventArgs e)
    {
        try
        {
            var p = e.GetPosition(GlowCanvas);
            Canvas.SetLeft(CursorGlow, p.X - CursorGlow.Width / 2);
            Canvas.SetTop(CursorGlow, p.Y - CursorGlow.Height / 2);
            CursorGlow.Opacity = 1;
        }
        catch { }
    }

    private void FadeGlow(double to)
    {
        CursorGlow.BeginAnimation(OpacityProperty,
            new DoubleAnimation(to, TimeSpan.FromMilliseconds(240)));
    }


    // ══════════════ 自绘参数面板 ══════════════

    private void CloseParamPanels(UIElement? keep)
    {
        foreach (var panel in new UIElement[] { KelvinPanel, BurstPanel, EvPanel, DevicePanel })
        {
            if (panel != keep && panel != null && panel.Visibility == Visibility.Visible)
                panel.Visibility = Visibility.Collapsed;
        }
    }

    private void CloseAllParamPanels() => CloseParamPanels(null);

    /// <summary>点预览画面：区域对焦 + 一个短促的对焦框，硬件只能中心对焦时如实提示。</summary>
    private void Stage_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || !_settings.ClickFocus) return;
        if (_demo || !_cam.IsOpen) return;

        var p = e.GetPosition(Stage);
        double w = Math.Max(1, Stage.ActualWidth);
        double h = Math.Max(1, Stage.ActualHeight);
        int result = _cam.FocusAt(p.X / w, p.Y / h);
        ShowFocusRing(p.X, p.Y, result > 0);

        StatusText.Text = result switch
        {
            2 => string.Format(UiText.T("ui.focusAt"), $"{p.X:0},{p.Y:0}"),
            1 => UiText.T("ui.focusCenter"),
            _ => UiText.T("ui.focusUnsupported"),
        };
    }

    private void ShowFocusRing(double x, double y, bool ok)
    {
        try
        {
            var ring = new System.Windows.Shapes.Ellipse
            {
                Width = 64,
                Height = 64,
                Stroke = new SolidColorBrush(ok ? Color.FromRgb(0x9C, 0xB0, 0xFF) : Color.FromRgb(0xFF, 0xA0, 0x70)),
                StrokeThickness = 2,
                Fill = new SolidColorBrush(Color.FromArgb(0x10, 0x9C, 0xB0, 0xFF)),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false,
                RenderTransform = new TranslateTransform(x - 32, y - 32),
            };
            Panel.SetZIndex(ring, 60);
            Stage.Children.Add(ring);
            var anim = new DoubleAnimation(0.92, 0, TimeSpan.FromMilliseconds(650));
            anim.Completed += (_, _) => { try { Stage.Children.Remove(ring); } catch { } };
            ring.BeginAnimation(OpacityProperty, anim);
        }
        catch { }
    }

    // ══════════════ 帮助 ══════════════

    private void BuildHelp()
    {
        if (HelpBody == null || _settings == null) return;
        HelpBody.Children.Clear();

        AddHelpSection(
            UiText.L5("连接摄像头", "Connect a camera", "카메라 연결", "連接鏡頭", "Подключение камеры"),
            UiText.L5(
                "把 USB 摄像头插好，点预览顶部「切换」打开黑色设备面板，点一台即可切到它。只接一台也能正常拍照和录像；接上第二台后，双摄会出现在同一个面板里。",
                "Plug in a USB camera, tap Camera at the top of the preview, and choose one in the black panel. One camera is enough for photo and video; when a second one is connected, Dual appears in the same panel.",
                "USB 카메라를 연결하고 미리보기 상단의 «카메라»를 눌러 검은 패널에서 하나를 선택하세요. 한 대만으로도 사진·영상이 가능하며, 두 대를 연결하면 같은 패널에 듀얼이 나타납니다.",
                "把 USB 鏡頭插好，點預覽頂部「切換」開啟黑色裝置面板，點一台即可切到它。只接一台也能正常拍照和錄影；接上第二台後，雙攝會出現在同一個面板裡。",
                "Подключите USB-камеру, нажмите «Камера» над превью и выберите её в чёрной панели. Одной камеры достаточно для фото и видео; при подключении второй в этой же панели появится двойная съёмка."),
            UiText.L5("只有一台相机也完全可用。", "One camera is fully usable.", "카메라 한 대로도 충분합니다.", "只有一台相機也完全可用。", "Одной камеры вполне достаточно."));

        AddHelpSection(
            UiText.L5("拍照与录像", "Photo and video", "사진과 영상", "拍攝與錄影", "Фото и видео"),
            UiText.L5(
                "右侧三个模式：录像、拍摄、双摄。拍照时按右侧大快门即可；连拍在顶部「快门」里选 1~5 张。录像时同一颗快门变成录制/停止，左上角出现计时。所有成片自动存到设置里的保存目录。",
                "Three modes on the right: Video, Photo, Dual. Tap the large shutter to shoot; choose 1–5 frames under Shutter at the top for burst. In Video the same shutter starts and stops recording, with a timer at the top left. Files go to the save folder in Settings.",
                "오른쪽 세 모드: 영상, 사진, 듀얼. 큰 셔터를 누르면 촬영됩니다. 상단 «셔터»에서 1~5장 연사를 고르세요. 영상 모드에서는 같은 셔터가 녹화 시작/정지로 바뀌고 왼쪽 위에 타이머가 표시됩니다. 결과물은 설정의 저장 폴더에 저장됩니다.",
                "右側三個模式：錄影、拍攝、雙攝。拍照時按右側大快門即可；連拍在頂部「快門」裡選 1~5 張。錄影時同一顆快門變成錄製/停止，左上角出現計時。所有成片自動存到設定裡的儲存目錄。",
                "Справа три режима: видео, фото и двойная. Большой затвор делает снимок; серию 1–5 кадров выберите в «Затвор» сверху. В режиме видео тот же затвор запускает и останавливает запись, слева сверху идёт таймер. Файлы сохраняются в папку из настроек."),
            UiText.L5("拍照前先确认右下角状态不是「演示画面」。", "Make sure the status is not Demo before shooting.", "촬영 전 상태가 «데모»가 아닌지 확인하세요.", "拍攝前先確認右下角狀態不是「演示畫面」。", "Перед съёмкой убедитесь, что статус не «Демо»."));

        AddHelpSection(
            UiText.L5("双摄：两路同时拍", "Dual: two cameras at once", "듀얼: 두 카메라 동시 촬영", "雙攝：兩路同時拍", "Двойная: две камеры одновременно"),
            UiText.L5(
                "接第二台 USB 摄像头后，点右侧「双摄」打开两路预览。拍照会拼成一张，录像可选「合并」或「分别」。如果只识别到一台，点双摄会进入黑屏提示页，不会闪退；插好第二台再点一次即可。",
                "With a second USB camera, tap Dual on the right for two live views. Photos are combined into one image; video can be merged or saved separately. If only one camera is found, Dual opens a black notice instead of crashing; plug in the second one and tap again.",
                "두 번째 USB 카메라를 연결한 뒤 오른쪽 «듀얼»을 누르면 두 화면이 나옵니다. 사진은 한 장으로 합쳐지고, 영상은 «합치기» 또는 «따로»를 고를 수 있습니다. 한 대만 인식되면 듀얼을 눌러도 검은 안내 화면이 뜨며 종료되지 않습니다. 두 번째를 연결한 뒤 다시 누르세요.",
                "接第二台 USB 鏡頭後，點右側「雙攝」開啟兩路預覽。拍照會拼成一張，錄影可選「合併」或「分別」。如果只識別到一台，點雙攝會進入黑屏提示頁，不會閃退；插好第二台再點一次即可。",
                "Со второй USB-камерой нажмите «Двойная» справа, чтобы видеть два канала. Фото объединяются в один снимок, видео можно объединить или сохранить отдельно. Если найдена одна камера, откроется чёрное пояснение без вылета; подключите вторую и нажмите снова."),
            UiText.L5("双摄不会改变单摄的正常使用。", "Dual never blocks normal single-camera use.", "듀얼은 일반 단일 촬영을 방해하지 않습니다.", "雙攝不會改變單攝的正常使用。", "Двойная не мешает обычной съёмке."));

        AddHelpSection(
            UiText.L5("变焦：拍照 40× / 录像 20×", "Zoom: 40× photo / 20× video", "줌: 사진 40× / 영상 20×", "變焦：拍照 40× / 錄影 20×", "Зум: фото 40× / видео 20×"),
            UiText.L5(
                "右侧竖滑杆往上拉放大。软件先让摄像头自己变焦，硬件变焦不够的部分才做数码裁切，所以同一倍率下比纯软件拉伸清楚。拍照最高 40 倍，录像最高 20 倍；40 倍时画面会明显变软，属于正常物理限制。",
                "Drag the vertical slider on the right up to zoom. Frame Cam first asks the camera to zoom in hardware, and only crops digitally for the remaining amount, so it stays clearer than pure software scaling. Photo goes to 40×, video to 20×; at 40× the image softens, which is a physical limit.",
                "오른쪽 세로 슬라이더를 위로 올려 줌합니다. 먼저 카메라 하드웨어 줌을 사용하고 남는 배율만 디지털 크롭하므로 순수 소프트웨어 확대보다 선명합니다. 사진 최대 40배, 영상 최대 20배이며 40배에서는 화질이 부드러워지는 것이 정상입니다.",
                "右側豎滑桿往上拉放大。軟體先讓鏡頭自己變焦，硬體變焦不夠的部分才做數位裁切，所以同一倍率下比純軟體拉伸清楚。拍照最高 40 倍，錄影最高 20 倍；40 倍時畫面會明顯變軟，屬於正常物理限制。",
                "Тяните вертикальный ползунок справа вверх. Сначала используется аппаратный зум камеры, и только остаток докручивается цифровым кропом — так чётче, чем чисто программное увеличение. Фото до 40×, видео до 20×; на 40× картинка мягче, это физическое ограничение."),
            UiText.L5("硬件变焦能力由摄像头决定，不支持时自动退回数码裁切。", "Hardware zoom depends on the camera; otherwise digital crop is used.", "하드웨어 줌은 카메라 성능에 따라 다릅니다.", "硬體變焦能力由鏡頭決定，不支援時自動退回數位裁切。", "Аппаратный зум зависит от камеры; иначе используется цифровой кроп."));

        AddHelpSection(
            UiText.L5("顶部参数：点一下开，再点一下关", "Top controls: tap to open, tap again to close", "상단 조절: 한 번 열고 다시 눌러 닫기", "頂部參數：點一下開，再點一下關", "Верхние параметры: нажатие открывает и закрывает"),
            UiText.L5(
                "「快门」弹连拍张数；「色温」弹冷暖滑杆和预设；「曝光」弹可拖动的曝光补偿进度条；「切换」弹黑色摄像头面板；「自动」一键回到 0 EV、5600K、1.0×。每个面板再点同一个按钮就会收起，不会一直挡着画面。",
                "Shutter opens burst count; Temp opens warm/cool slider and presets; EV opens a draggable exposure bar; Camera opens the black device panel; Auto resets to 0 EV, 5600K and 1.0×. Tapping the same button again closes the panel.",
                "«셔터»는 연사 수, «색온도»는 난색/한색 슬라이더와 프리셋, «노출»은 드래그 가능한 노출 보정 바, «카메라»는 검은 기기 패널, «자동»은 0 EV·5600K·1.0×로 복귀합니다. 같은 버튼을 다시 누르면 패널이 닫힙니다.",
                "「快門」彈連拍張數；「色溫」彈冷暖滑桿和預設；「曝光」彈可拖動的曝光補償進度條；「切換」彈黑色鏡頭面板；「自動」一鍵回到 0 EV、5600K、1.0×。每個面板再點同一個按鈕就會收起，不會一直擋著畫面。",
                "«Затвор» — число кадров; «Темп.» — тёплый/холодный ползунок и пресеты; «Экспозиция» — перетаскиваемая полоса компенсации; «Камера» — чёрная панель устройств; «Авто» — сброс на 0 EV, 5600K и 1.0×. Повторное нажатие закрывает панель."),
            UiText.L5("所有参数都即时生效，不需要确认。", "Every change applies immediately.", "모든 변경은 즉시 적용됩니다.", "所有參數都即時生效，不需要確認。", "Все изменения применяются сразу."));

        AddHelpSection(
            UiText.L5("左侧滤镜与强度", "Filters and strength on the left", "왼쪽 필터와 강도", "左側濾鏡與強度", "Фильтры и сила слева"),
            UiText.L5(
                "左侧竖排是滤镜包，滚轮或上下拖动切换；选中后下方「强度」滑杆实时预览。强度默认 80，既能看出风格又不会过火。导入 .cube LUT 会出现在同一列。",
                "The left column is the filter rail; scroll or drag to switch. The Strength slider below previews in real time. Strength starts at 80 so the look is visible without going too far. Imported .cube LUTs appear in the same rail.",
                "왼쪽 세로 줄은 필터 레일입니다. 스크롤하거나 드래그해 전환하고 아래 «강도» 슬라이더로 실시간 미리보기하세요. 강도 기본값은 80이며, .cube LUT도 같은 줄에 나타납니다.",
                "左側豎排是濾鏡包，滾輪或上下拖動切換；選中後下方「強度」滑桿即時預覽。強度預設 80，既能看出風格又不會過火。匯入 .cube LUT 會出現在同一列。",
                "Слева вертикальная лента фильтров: прокрутите или потяните, чтобы переключить. Ползунок «Сила» ниже показывает результат сразу. По умолчанию 80 — стиль виден, но не перегружен. Импортированные .cube LUT появляются там же."),
            UiText.L5("强度 0 等于原片，100 为滤镜全量。", "0 is the original, 100 is full filter strength.", "0은 원본, 100은 필터 최대입니다.", "強度 0 等於原片，100 為濾鏡全量。", "0 — оригинал, 100 — полная сила фильтра."));

        AddHelpSection(
            UiText.L5("点击画面对焦与测光", "Tap the preview to focus and meter", "미리보기를 눌러 초점·측광", "點擊畫面對焦與測光", "Нажмите на превью для фокуса и замера"),
            UiText.L5(
                "在预览画面任意位置点一下，会出现一个对焦框：支持的摄像头会把对焦和测光区域移到那个点；只支持中心对焦的摄像头会退回单次中心对焦，并在底部状态栏说明。对焦框只是反馈，不会录进成片。",
                "Tap anywhere on the preview and a focus box appears. Supported cameras move focus and metering to that point; cameras with center-only focus fall back to one central autofocus and say so in the status bar. The box is feedback only and never appears in the file.",
                "미리보기의 원하는 지점을 누르면 초점 상자가 나타납니다. 지원되는 카메라는 초점과 측광 영역을 그 지점으로 옮기고, 중앙 초점만 지원하면 중앙 단일 AF로 대체하며 상태 표시줄에 알립니다. 상자는 안내용이며 결과물에 포함되지 않습니다.",
                "在預覽畫面任意位置點一下，會出現一個對焦框：支援的鏡頭會把對焦和測光區域移到那個點；只支援中心對焦的鏡頭會退回單次中心對焦，並在底部狀態列說明。對焦框只是回饋，不會錄進成片。",
                "Нажмите в любом месте превью — появится рамка фокуса. Поддерживаемая камера перенесёт туда фокус и замер; при поддержке только центрального фокуса выполнится однократная центральная автофокусировка, а в строке состояния будет пояснение. Рамка — только подсказка, в файл она не попадает."),
            UiText.L5("摄像头完全不支持对焦时，画面不会假装对焦。", "If focus is unsupported, the app does not pretend to focus.", "초점을 지원하지 않으면 가짜로 맞추지 않습니다.", "鏡頭完全不支援對焦時，畫面不會假裝對焦。", "Если фокус не поддерживается, приложение не имитирует его."));

        AddHelpSection(
            UiText.L5("设置、帮助与更新", "Settings, help and updates", "설정, 도움말, 업데이트", "設定、說明與更新", "Настройки, помощь и обновления"),
            UiText.L5(
                "设置里可以改保存目录、主题、快门质感、语言、网格、水平仪、直方图、降噪和快捷键。语言支持简体中文、English、한국어、繁體中文和 Русский。「检查更新」会显示进度条并给出新版本入口。",
                "Settings covers save folder, theme, shutter style, language, grid, level, histogram, denoise and shortcuts. Languages: Simplified Chinese, English, Korean, Traditional Chinese and Russian. Check update shows a progress bar and a link to the new version.",
                "설정에서 저장 폴더, 테마, 셔터 스타일, 언어, 그리드, 수평계, 히스토그램, 노이즈 감소, 단축키를 바꿀 수 있습니다. 언어는 중국어 간체, English, 한국어, 번체 중국어, Русский를 지원합니다. 업데이트 확인은 진행률과 새 버전 링크를 보여줍니다.",
                "設定裡可以改儲存目錄、主題、快門質感、語言、網格、水平儀、直方圖、降噪和快捷鍵。語言支援簡體中文、English、한국어、繁體中文和 Русский。「檢查更新」會顯示進度條並給出新版本入口。",
                "В настройках меняются папка сохранения, тема, стиль затвора, язык, сетка, уровень, гистограмма, шумоподавление и горячие клавиши. Языки: упрощённый китайский, English, 한국어, традиционный китайский и русский. «Проверить обновления» показывает прогресс и ссылку на новую версию."),
            UiText.L5("设置和帮助都可以随时打开，不打断取景。", "Settings and help open anytime without stopping the preview.", "설정과 도움말은 미리보기를 멈추지 않고 열 수 있습니다.", "設定和說明都可以隨時開啟，不打断取景。", "Настройки и помощь открываются в любой момент, не останавливая превью."));

        AddHelpSection(
            UiText.L5("关闭后仍在后台运行", "Keeps running after closing", "닫아도 백그라운드 실행", "關閉後仍在後台執行", "Работает в фоне после закрытия"),
            UiText.L5(
                "点右上角关闭只会把窗口收进托盘，相机与设置都还在。托盘图标右键可以「显示相机」「拍照」「设置」「退出」；双击图标直接回到取景器。要彻底结束请用托盘里的退出。",
                "Closing the window hides it to the tray; the camera and settings keep running. Right-click the tray icon for Show camera, Capture, Settings and Exit; double-click returns to the viewfinder. Use Exit in the tray menu to really quit.",
                "창을 닫으면 트레이로 숨겨지고 카메라와 설정은 계속 실행됩니다. 트레이 아이콘을 우클릭하면 «카메라 표시», «촬영», «설정», «종료»가 나옵니다. 더블클릭하면 바로 돌아옵니다. 완전히 끄려면 트레이의 종료를 사용하세요.",
                "點右上角關閉只會把視窗收進托盤，相機與設定都還在。托盤圖示右鍵可以「顯示相機」「拍照」「設定」「退出」；雙擊圖示直接回到取景器。要徹底結束請用托盤裡的退出。",
                "Закрытие окна сворачивает его в трей; камера и настройки продолжают работать. Правый клик по значку: показать камеру, снимок, настройки, выход; двойной клик возвращает окно. Полностью завершить работу можно через «Выход» в трее."),
            UiText.L5("这是桌面版区别于手机版的常驻能力。", "This background mode is unique to the desktop version.", "이 상주 기능은 데스크톱 버전 전용입니다.", "這是桌面版區別於手機版的常駐能力。", "Этот фоновый режим есть только в настольной версии."));

        AddHelpSection(
            UiText.L5("快捷键", "Keyboard shortcuts", "단축키", "快捷鍵", "Горячие клавиши"),
            UiText.L5(
                "Ctrl+Enter 拍照；Ctrl+1 拍照模式；Ctrl+2 录像模式；Ctrl+3 双摄；Ctrl+↑ / Ctrl+↓ 切换滤镜；Ctrl+= / Ctrl+- 变焦；Ctrl+M 镜像。所有组合键都能在设置里重新录制。",
                "Ctrl+Enter capture; Ctrl+1 Photo; Ctrl+2 Video; Ctrl+3 Dual; Ctrl+↑ / Ctrl+↓ filter; Ctrl+= / Ctrl+- zoom; Ctrl+M mirror. Every shortcut can be re-recorded in Settings.",
                "Ctrl+Enter 촬영, Ctrl+1 사진, Ctrl+2 영상, Ctrl+3 듀얼, Ctrl+↑/Ctrl+↓ 필터, Ctrl+=/Ctrl+- 줌, Ctrl+M 미러. 모든 단축키는 설정에서 다시 지정할 수 있습니다.",
                "Ctrl+Enter 拍照；Ctrl+1 拍照模式；Ctrl+2 錄影模式；Ctrl+3 雙攝；Ctrl+↑ / Ctrl+↓ 切換濾鏡；Ctrl+= / Ctrl+- 變焦；Ctrl+M 鏡像。所有組合鍵都能在設定裡重新錄製。",
                "Ctrl+Enter — снимок; Ctrl+1 — фото; Ctrl+2 — видео; Ctrl+3 — двойная; Ctrl+↑/↓ — фильтр; Ctrl+= / Ctrl+- — зум; Ctrl+M — зеркало. Все сочетания переназначаются в настройках."),
            UiText.L5("输入框录音时按 Esc 取消。", "Press Esc to cancel while recording a shortcut.", "단축키 지정 중 Esc로 취소합니다.", "輸入框錄音時按 Esc 取消。", "Esc отменяет запись сочетания."));
    }

    private void AddHelpSection(string title, string body, string tip)
    {
        var border = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(16, 13, 16, 14),
            Margin = new Thickness(0, 0, 0, 10),
        };
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF8)),
            FontFamily = new FontFamily("Microsoft YaHei UI"),
        });
        stack.Children.Add(new TextBlock
        {
            Text = body,
            FontSize = 11.5,
            LineHeight = 19,
            Foreground = new SolidColorBrush(Color.FromRgb(0xB8, 0xB8, 0xC6)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 6, 0, 0),
            FontFamily = new FontFamily("Microsoft YaHei UI"),
        });
        stack.Children.Add(new TextBlock
        {
            Text = tip,
            FontSize = 10,
            Foreground = new SolidColorBrush(Color.FromRgb(0x8C, 0xA0, 0xFF)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 7, 0, 0),
            FontFamily = new FontFamily("Microsoft YaHei UI"),
        });
        border.Child = stack;
        HelpBody.Children.Add(border);
    }

    // ══════════════ 托盘常驻 ══════════════

    private void InitTray() => ApplyTrayState();

    /// <summary>设置页切换“驻留托盘”后立即生效，不必重启。</summary>
    public void RefreshTrayState() => ApplyTrayState();

    private void ApplyTrayState()
    {
        if (_automation) return;
        if (!_settings.MinimizeToTray)
        {
            if (_tray != null) _tray.Visible = false;
            return;
        }
        if (_tray == null)
        {
            var menu = new Forms.ContextMenuStrip();
            _trayShowItem = new Forms.ToolStripMenuItem();
            _trayShowItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(ShowFromTray));
            _trayShotItem = new Forms.ToolStripMenuItem();
            _trayShotItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(async () =>
            {
                ShowFromTray();
                await Task.Delay(120);
                CaptureFromTray();
            }));
            _traySettingsItem = new Forms.ToolStripMenuItem();
            _traySettingsItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
            {
                ShowFromTray();
                OpenSettings();
            }));
            _trayExitItem = new Forms.ToolStripMenuItem();
            _trayExitItem.Click += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
            {
                _reallyExit = true;
                Close();
            }));

            menu.Items.Add(_trayShowItem);
            menu.Items.Add(_trayShotItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_traySettingsItem);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add(_trayExitItem);

            _tray = new Forms.NotifyIcon
            {
                Icon = LoadTrayIcon(),
                Text = "Frame Cam",
                Visible = true,
                ContextMenuStrip = menu,
            };
            _tray.DoubleClick += (_, _) => Dispatcher.BeginInvoke(new Action(ShowFromTray));
        }
        else
        {
            _tray.Visible = true;
        }

        if (_trayShowItem != null) _trayShowItem.Text = UiText.L5("显示相机", "Show camera", "카메라 표시", "顯示相機", "Показать камеру");
        if (_trayShotItem != null) _trayShotItem.Text = UiText.L5("拍照", "Capture", "촬영", "拍照", "Снимок");
        if (_traySettingsItem != null) _traySettingsItem.Text = UiText.L5("设置", "Settings", "설정", "設定", "Настройки");
        if (_trayExitItem != null) _trayExitItem.Text = UiText.L5("退出", "Exit", "종료", "退出", "Выход");
        if (_tray != null)
        {
            _tray.BalloonTipTitle = "Frame Cam";
            _tray.BalloonTipText = UiText.L5("相机在后台运行，右键托盘图标可拍照或退出。",
                "Frame Cam is running in the tray. Right-click for capture or exit.",
                "카메라는 트레이에서 실행 중입니다. 우클릭으로 촬영/종료하세요.",
                "相機在後台執行，右鍵托盤圖示可拍照或退出。",
                "Камера работает в трее. Правый клик — снимок или выход.");
        }
    }

    private void CaptureFromTray()
    {
        if (_recording)
        {
            StatusText.Text = UiText.L5("录制中，先按快门停止录像再拍照。", "Recording — stop recording before taking a photo.", "녹화 중입니다. 먼저 녹화를 멈추세요.", "錄製中，先按快門停止錄影再拍照。", "Идёт запись — сначала остановите её.");
            return;
        }
        if (_mode != 1) SetMode(1);
        Shutter_Click(this, new RoutedEventArgs());
    }

    private void ShowFromTray()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    private static Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var sri = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/FrameCam;component/Assets/app.ico"));
            if (sri != null)
            {
                using var src = new Drawing.Icon(sri.Stream);
                return new Drawing.Icon(src, 32, 32);
            }
        }
        catch { }
        return Drawing.SystemIcons.Application;
    }

    // ══════════════ 收尾 ══════════════

    private async void OnClosed(object? sender, EventArgs e)
    {
        CompositionTarget.Rendering -= OnRendering;
        _hudTimer.Stop();
        try { if (_dual) CloseDual(); } catch { }
        try { _settings.Save(); } catch { }
        try { await _cam.CloseAsync(); } catch { }
        try { await _camB.CloseAsync(); } catch { }
        _camB.Dispose();
        _cam.Dispose();
        try { _tray?.Dispose(); } catch { }

        // 主窗关闭模式是 OnExplicitShutdown；只有真正退出或关闭驻留时才结束进程
        if (_reallyExit || !_settings.MinimizeToTray)
        {
            try { Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown())); } catch { }
        }
    }
}


