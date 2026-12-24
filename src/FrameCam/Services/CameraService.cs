using System.Diagnostics;
using OpenCvSharp;
using Windows.Devices.Enumeration;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;
using Windows.Media.Core;
using Windows.Media.Devices;
using Windows.Media.MediaProperties;

namespace FrameCam.Services;

/// <summary>一台可用的摄像头（来自 MediaFrameSourceGroup）。</summary>
public sealed class CameraDeviceInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required MediaFrameSourceGroup Group { get; init; }
    public int Index { get; init; }
    public bool LooksVirtual => Name.Contains("virtual", StringComparison.OrdinalIgnoreCase)
                                || Name.Contains("OBS", StringComparison.OrdinalIgnoreCase)
                                || Name.Contains("ManyCam", StringComparison.OrdinalIgnoreCase);
}

/// <summary>一个可选的采集格式（分辨率 + 帧率 + 子类型）。</summary>
public sealed class FrameFormatInfo
{
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required double Fps { get; init; }
    public required string Subtype { get; init; }
    public MediaFrameFormat? Format { get; init; }

    public long Pixels => (long)Width * Height;
    public string Label => $"{Width} × {Height}";
    public string SubLabel => $"{Fps:0.##} fps · {FriendlySubtype}";
    public string Megapixels => $"{(Pixels / 1_000_000.0):0.#}MP";

    public string FriendlySubtype => Subtype switch
    {
        "MJPG" => "MJPG",
        "NV12" => "NV12",
        "YUY2" => "YUY2",
        "H264" => "H.264",
        "RGB24" => "RGB",
        _ => Subtype
    };

    public override string ToString() => $"{Label} · {SubLabel}";
}

/// <summary>一个可调的相机参数。硬件支持与否、范围、是否自动都在这里。</summary>
public sealed class Knob
{
    public string Key { get; init; } = "";
    public bool Supported { get; init; }
    public bool SoftwareSimulated { get; init; }
    public double Min { get; init; }
    public double Max { get; init; }
    public double Step { get; init; }
    public double Default { get; init; }
    public double Current { get; set; }
    public bool IsAuto { get; set; }
    public bool AutoSupported { get; init; }
    public string Unit { get; init; } = "";

    internal Func<double, bool>? Setter { get; init; }
    internal Func<bool, bool>? AutoSetter { get; init; }

    public bool Usable => Supported || SoftwareSimulated;

    public static Knob Unsupported(string key) => new() { Key = key, Supported = false };
}

/// <summary>
/// 采集层：设备枚举 → MediaCapture 初始化 → MediaFrameReader 取帧 → UVC 参数控制。
/// 所有能力都先探测再暴露，界面按探测结果决定可用/置灰。
/// </summary>
public sealed class CameraService : IDisposable
{
    private MediaCapture? _capture;
    private MediaFrameReader? _reader;
    private VideoCapture? _openCv;
    private Thread? _cvThread;
    private volatile bool _cvRunning;
    private readonly object _cvLock = new();
    private string _backendLabel = "";
    private string _lastOpenError = "";
    private volatile bool _demoMode;
    private double _measuredFps;
    private MediaFrameSource? _source;
    private DeviceWatcher? _watcher;

    private readonly object _gate = new();
    private byte[] _latest = Array.Empty<byte>();
    private byte[] _spare = Array.Empty<byte>();
    private int _latestWidth;
    private int _latestHeight;
    private int _latestStride;
    private long _version;
    private long _lastFrameTick;
    private int _frameCount;
    private bool _disposed;

    public CameraDeviceInfo? Device { get; private set; }
    public IReadOnlyDictionary<string, Knob> Knobs { get; private set; } =
        new Dictionary<string, Knob>(StringComparer.OrdinalIgnoreCase);
    public FrameFormatInfo? CurrentFormat { get; private set; }
    public IReadOnlyList<FrameFormatInfo> Formats { get; private set; } = Array.Empty<FrameFormatInfo>();

    public bool IsOpen => (_openCv != null && _openCv.IsOpened()) || _demoMode;
    public bool IsDemo => _demoMode;
    public string BackendLabel => _demoMode ? "演示画面" : _backendLabel;
    public string LastOpenError => _lastOpenError;
    public double MeasuredFps => _measuredFps;
    public bool TorchSupported { get; private set; }
    public bool ZoomSupported { get; private set; }
    public double ZoomMin { get; private set; } = 100;
    public double ZoomMax { get; private set; } = 100;

    public event Action<string>? StatusChanged;
    public event Action? DevicesChanged;

    public long Version => Interlocked.Read(ref _version);
    public long LastFrameTick => Interlocked.Read(ref _lastFrameTick);
    public int FrameCount => _frameCount;

    public Knob? GetKnob(string key)
    {
        if (Knobs.TryGetValue(key, out var k)) return k;
        string alias = key switch
        {
            "Exposure" => "Shutter",
            "WhiteBalance" => "Wb",
            "ISO" => "Iso",
            _ => "",
        };
        return alias.Length > 0 && Knobs.TryGetValue(alias, out var a) ? a : null;
    }

    // ── 设备枚举 ────────────────────────────────────────────────────────────

    public static async Task<IReadOnlyList<CameraDeviceInfo>> EnumerateAsync()
    {
        var groups = await MediaFrameSourceGroup.FindAllAsync();
        var list = new List<CameraDeviceInfo>();
        foreach (var g in groups)
        {
            bool hasColor = g.SourceInfos.Any(s =>
                s.MediaStreamType == MediaStreamType.VideoRecord ||
                s.MediaStreamType == MediaStreamType.VideoPreview);
            if (!hasColor) continue;
            list.Add(new CameraDeviceInfo { Id = g.Id, Name = g.DisplayName, Group = g, Index = list.Count });
        }
        return list;
    }

    public void StartWatching()
    {
        if (_watcher != null) return;
        try
        {
            _watcher = DeviceInformation.CreateWatcher(DeviceClass.VideoCapture);
            _watcher.Added += (_, _) => DevicesChanged?.Invoke();
            _watcher.Removed += (_, _) => DevicesChanged?.Invoke();
            _watcher.Updated += (_, _) => DevicesChanged?.Invoke();
            _watcher.Start();
        }
        catch { }
    }

    // ── 初始化 ──────────────────────────────────────────────────────────────

    public async Task<bool> OpenAsync(CameraDeviceInfo device, FrameFormatInfo? preferred = null)
    {
        await CloseAsync();
        Device = device;
        _demoMode = false;
        StatusChanged?.Invoke($"正在打开 {device.Name} …");

        // OpenCV 打开设备是阻塞调用（还可能要试好几个后端），放到后台线程，
        // 免得 UI 在“正在打开”这几个字上冻住。
        bool opened = await Task.Run(() => OpenBestCandidate(device, preferred));
        if (!opened)
        {
            StatusChanged?.Invoke("打开失败：" + (_lastOpenError.Length > 0 ? _lastOpenError : "未知原因"));
            return false;
        }

        StartCvLoop();
        if (!await WaitFirstFrameAsync(2600))
        {
            _lastOpenError = "设备已经打开，但 2.6 秒内没收到任何画面帧：多数是摄像头被别的程序占用，或驱动只返回空帧。";
            StatusChanged?.Invoke(_lastOpenError);
            await CloseAsync();
            return false;
        }

        int w = _latestWidth > 0 ? _latestWidth : 1280;
        int h = _latestHeight > 0 ? _latestHeight : 720;

        Formats = new List<FrameFormatInfo>
        {
            new() { Width = 1920, Height = 1080, Fps = 30, Subtype = "MJPG" },
            new() { Width = 1280, Height = 720, Fps = 30, Subtype = "MJPG" },
            new() { Width = 1024, Height = 768, Fps = 30, Subtype = "MJPG" },
            new() { Width = 800, Height = 600, Fps = 30, Subtype = "MJPG" },
            new() { Width = 640, Height = 480, Fps = 30, Subtype = "MJPG" },
        };
        CurrentFormat = preferred != null
            ? MatchFormat(preferred)
            : Formats.OrderBy(f => Math.Abs(f.Width - w) + Math.Abs(f.Height - h)).First();
        Knobs = BuildSimulatedKnobs();

        StatusChanged?.Invoke($"已连接 · {device.Name} · {w}×{h} · {_backendLabel}");
        return true;
    }

    /// <summary>
    /// 依次试多种后端/编码/分辨率，取第一个真的能读到帧的组合。
    /// 顺序按通用性排：DSHOW + MJPG 最稳，其次 MSMF，最后不指定后端。
    /// </summary>
    private bool OpenBestCandidate(CameraDeviceInfo device, FrameFormatInfo? preferred)
    {
        int wantW = preferred?.Width ?? 1280;
        int wantH = preferred?.Height ?? 720;

        var tries = new List<(VideoCaptureAPIs api, int index, string fourcc, int w, int h, int waitMs)>
        {
            (VideoCaptureAPIs.DSHOW, device.Index, "MJPG", wantW, wantH, 1600),
            (VideoCaptureAPIs.DSHOW, device.Index, "MJPG", 1280, 720, 1400),
            (VideoCaptureAPIs.DSHOW, device.Index, "MJPG", 640, 480, 1200),
            (VideoCaptureAPIs.DSHOW, device.Index, "", 1280, 720, 1200),
            (VideoCaptureAPIs.DSHOW, device.Index, "YUY2", 640, 480, 1000),
            (VideoCaptureAPIs.MSMF, device.Index, "MJPG", wantW, wantH, 1200),
            (VideoCaptureAPIs.MSMF, device.Index, "", 640, 480, 1000),
            (VideoCaptureAPIs.ANY, device.Index, "", 640, 480, 900),
        };

        // 枚举顺序（MediaFrameSourceGroup）和 DirectShow 的序号不保证一致，
        // 所以设备序号试不出来时，把其它序号也扫一遍。
        for (int idx = 0; idx < 6; idx++)
        {
            if (idx == device.Index) continue;
            tries.Add((VideoCaptureAPIs.DSHOW, idx, "MJPG", 1280, 720, 900));
            tries.Add((VideoCaptureAPIs.DSHOW, idx, "", 640, 480, 800));
        }

        int n = 0;
        foreach (var t in tries)
        {
            n++;
            var cap = TryOpenOne(t.api, t.index, t.fourcc, t.w, t.h, t.waitMs);
            if (cap == null) continue;

            _openCv = cap;
            _backendLabel = $"#{t.index} · {BackendName(t.api)}{(t.fourcc.Length > 0 ? "/" + t.fourcc : "")}";
            App.Log($"第 {n} 个候选可用：{_backendLabel} 请求 {t.w}×{t.h}");
            return true;
        }

        _lastOpenError = "试过 DirectShow / MSMF 的多种编码与分辨率，都没能读到画面帧。常见原因：摄像头被其他程序独占、USB 供电或线材不稳、驱动异常。";
        return false;
    }

    private VideoCapture? TryOpenOne(VideoCaptureAPIs api, int index, string fourcc, int w, int h, int waitMs)
    {
        VideoCapture? cap = null;
        try
        {
            cap = new VideoCapture(index, api);
            if (!cap.IsOpened())
            {
                cap.Dispose();
                return null;
            }

            // 设置顺序很关键：先 FOURCC，再分辨率，最后帧率。
            if (fourcc.Length > 0)
                cap.Set(VideoCaptureProperties.FourCC, FourCC.FromString(fourcc));
            cap.Set(VideoCaptureProperties.FrameWidth, w);
            cap.Set(VideoCaptureProperties.FrameHeight, h);
            cap.Set(VideoCaptureProperties.Fps, 30);
            try { cap.Set(VideoCaptureProperties.BufferSize, 1); } catch { }

            // 真的读出一帧才算打开成功——很多摄像头上 IsOpened() 是 true，但永远不会出帧。
            using var probe = new Mat();
            int attempts = Math.Max(4, waitMs / 60);
            for (int i = 0; i < attempts; i++)
            {
                bool ok;
                try { ok = cap.Read(probe); } catch { ok = false; }
                if (ok && !probe.Empty())
                {
                    App.Log($"  探测成功 {probe.Cols}×{probe.Rows}");
                    return cap;
                }
                Thread.Sleep(60);
            }

            cap.Release();
            cap.Dispose();
            return null;
        }
        catch (Exception ex)
        {
            App.Log("  候选打开异常: " + ex.Message);
            try { cap?.Release(); } catch { }
            try { cap?.Dispose(); } catch { }
            return null;
        }
    }

    private static string BackendName(VideoCaptureAPIs api) => api switch
    {
        VideoCaptureAPIs.DSHOW => "DirectShow",
        VideoCaptureAPIs.MSMF => "MSMF",
        VideoCaptureAPIs.ANY => "Auto",
        _ => api.ToString()
    };

    private async Task<bool> WaitFirstFrameAsync(int timeoutMs)
    {
        int waited = 0;
        while (waited < timeoutMs)
        {
            if (_frameCount > 0) return true;
            await Task.Delay(50);
            waited += 50;
        }
        return _frameCount > 0;
    }

    private static IReadOnlyDictionary<string, Knob> BuildSimulatedKnobs()
    {
        // 摄像头没有对应的硬件控制项时，全部转成软件模拟，
        // 值直接进滤镜链（曝光 → EV 增益，ISO → 增益，白平衡 → 色温），所以拖动真的会改变画面。
        var d = new Dictionary<string, Knob>(StringComparer.OrdinalIgnoreCase)
        {
            ["Aperture"] = new() { Key = "Aperture", SoftwareSimulated = true, Min = 1.4, Max = 22, Step = 0.1, Default = 2.8, Current = 2.8, IsAuto = true, AutoSupported = true, Unit = "f", Setter = _ => true, AutoSetter = _ => true },
            ["Shutter"] = new() { Key = "Shutter", SoftwareSimulated = true, Min = 1, Max = 30, Step = 1, Default = 1, Current = 1, IsAuto = true, AutoSupported = true, Unit = "/s", Setter = _ => true, AutoSetter = _ => true },
            ["Iso"] = new() { Key = "Iso", SoftwareSimulated = true, Min = 100, Max = 3200, Step = 100, Default = 100, Current = 100, IsAuto = true, AutoSupported = true, Setter = _ => true, AutoSetter = _ => true },
            ["Ev"] = new() { Key = "Ev", SoftwareSimulated = true, Min = -3, Max = 3, Step = 0.1, Default = 0, Current = 0, IsAuto = false, AutoSupported = false, Setter = _ => true },
            ["Wb"] = new() { Key = "Wb", SoftwareSimulated = true, Min = 2000, Max = 8000, Step = 100, Default = 5500, Current = 5500, IsAuto = true, AutoSupported = true, Unit = "K", Setter = _ => true, AutoSetter = _ => true },
            ["Zoom"] = new() { Key = "Zoom", SoftwareSimulated = true, Min = 100, Max = 500, Step = 10, Default = 100, Current = 100, IsAuto = false, AutoSupported = false, Unit = "%", Setter = _ => true },
            ["Focus"] = new() { Key = "Focus", SoftwareSimulated = true, Min = 0, Max = 100, Step = 1, Default = 50, Current = 50, IsAuto = false, AutoSupported = false, Setter = _ => true },
            ["Brightness"] = new() { Key = "Brightness", SoftwareSimulated = true, Min = -100, Max = 100, Step = 1, Default = 0, Current = 0, IsAuto = false, AutoSupported = false, Setter = _ => true },
            ["Contrast"] = new() { Key = "Contrast", SoftwareSimulated = true, Min = -100, Max = 100, Step = 1, Default = 0, Current = 0, IsAuto = false, AutoSupported = false, Setter = _ => true },
        };
        return d;
    }

    public static string FriendlyError(Exception ex)
    {
        var text = ex.Message;
        if (text.Contains("0x80070005") || text.Contains("拒绝访问"))
            return "摄像头被其他程序占用（微信 / 浏览器 / 会议软件）。关掉占用它的程序后重试。";
        if (text.Contains("0xC00D3704"))
            return "设备已被独占，或驱动拒绝了这次配置。";
        if (text.Contains("no capture") || text.Contains("No capture"))
            return "系统没有可用的摄像头。";
        return text.Length > 160 ? text[..160] : text;
    }

    private static IReadOnlyList<FrameFormatInfo> BuildFormats(MediaFrameSource source)
    {
        var list = new List<FrameFormatInfo>();
        foreach (var f in source.SupportedFormats)
        {
            var v = f.VideoFormat;
            if (v == null) continue;

            double fps = 0;
            try
            {
                var r = f.FrameRate;
                if (r != null && r.Denominator != 0) fps = (double)r.Numerator / r.Denominator;
            }
            catch { }

            list.Add(new FrameFormatInfo
            {
                Width = (int)v.Width,
                Height = (int)v.Height,
                Fps = Math.Round(fps, 2),
                Subtype = f.Subtype ?? "",
                Format = f,
            });
        }

        return list
            .GroupBy(x => (x.Width, x.Height, x.Subtype, x.Fps))
            .Select(g => g.First())
            .OrderByDescending(x => x.Pixels)
            .ThenByDescending(x => x.Fps)
            .ToList();
    }

    private static readonly string[] ReaderSubtypes = { "NV12", "YUY2", "MJPG", "RGB24", "BGRA8" };

    /// <summary>
    /// 逐个试可用的输出格式。USB 摄像头普遍不提供 BGRA8 直出，
    /// 所以先要 NV12 / YUY2 / MJPG，再自己转成 BGRA。
    /// </summary>
    private async Task<MediaFrameReader?> TryCreateReaderAsync(MediaCapture capture)
    {
        foreach (var subtype in ReaderSubtypes)
        {
            MediaFrameReader? reader = null;
            try
            {
                reader = await capture.CreateFrameReaderAsync(_source!, subtype);
                reader.FrameArrived += OnProbeFrame;
                var status = await reader.StartAsync();
                reader.FrameArrived -= OnProbeFrame;

                if (status == MediaFrameReaderStartStatus.Success)
                {
                    App.Log($"采集格式采用 {subtype}（StartAsync = Success）");
                    _activeSubtype = subtype;

                    // 探测阶段启动过，必须停掉，否则主流程再 Start 一次会让
                    // TryAcquireLatestFrame 抛 E_INVALIDARG。
                    try { await reader.StopAsync(); } catch { }
                    return reader;
                }

                App.Log($"采集格式 {subtype} 不可用：{status}");
                try { reader.Dispose(); } catch { }
            }
            catch (Exception ex)
            {
                App.Log($"采集格式 {subtype} 抛异常：{ex.Message}");
                try { reader?.Dispose(); } catch { }
            }
        }

        return null;
    }

    private string _activeSubtype = "";

    private CancellationTokenSource? _pumpCts;

    /// <summary>
    /// MediaFrameReader 在部分 MJPG 摄像头上拿帧会抛 E_INVALIDARG，
    /// 这里用 MediaFrameSourceController.GetVideoFrameAsync 主动拉帧作为兜底通道。
    /// </summary>
    private void PushFrame(byte[] pixels, int w, int h, int stride)
    {
        lock (_gate)
        {
            var target = _spare;
            if (target.Length < pixels.Length) target = new byte[pixels.Length];
            _spare = _latest.Length == target.Length ? _latest : _spare;

            Buffer.BlockCopy(pixels, 0, target, 0, pixels.Length);
            _latest = target;
            _latestWidth = w;
            _latestHeight = h;
            _latestStride = stride;
            _lastFrameTick = Environment.TickCount64;
            _frameCount++;
            Interlocked.Increment(ref _version);

            if (_frameCount <= 5 || _frameCount % 60 == 1)
                App.Log($"帧 #{_frameCount} {w}×{h} stride={stride}");
        }
    }
    private void StartCvLoop()
    {
        _cvRunning = true;
        _cvThread = new Thread(CvLoop)
        {
            IsBackground = true,
            Name = "FrameCam-CvRead",
            Priority = ThreadPriority.AboveNormal,
        };
        _cvThread.Start();
        App.Log("视频流读帧线程启动");
    }

    /// <summary>
    /// 真正把摄像头画面读进来：OpenCV Read() 是阻塞的，必须放在独立线程，
    /// 而且不能和 UI 线程里的 Set() 并发，所以两个入口共用 _cvLock。
    /// </summary>
    private void CvLoop()
    {
        var mat = new Mat();
        int fails = 0;
        int recoveries = 0;
        long windowStart = Environment.TickCount64;
        int windowFrames = 0;

        while (_cvRunning)
        {
            var cap = _openCv;
            if (cap == null) break;

            bool ok;
            try
            {
                lock (_cvLock) { ok = cap.Read(mat); }
            }
            catch (Exception ex)
            {
                App.Log("Read 抛异常: " + ex.Message);
                ok = false;
            }

            if (!ok || mat.Empty())
            {
                fails++;
                if (fails == 8)
                {
                    App.Log("画面连续读不到，尝试重连");
                    StatusChanged?.Invoke("画面中断，正在重连…");
                }
                if (fails > 45)
                {
                    fails = 0;
                    recoveries++;
                    if (recoveries > 3 || !TryReopenCurrent())
                    {
                        StatusChanged?.Invoke("摄像头无响应，请重新插拔或换一个 USB 口后再点开相机。");
                        break;
                    }
                }
                Thread.Sleep(8);
                continue;
            }

            fails = 0;
            try { EmitMat(mat); }
            catch (Exception ex) { App.Log("成帧失败: " + ex.Message); }

            windowFrames++;
            long now = Environment.TickCount64;
            if (now - windowStart >= 1500)
            {
                _measuredFps = windowFrames * 1000.0 / Math.Max(1, now - windowStart);
                windowFrames = 0;
                windowStart = now;
            }
        }

        mat.Dispose();
        App.Log("读帧线程退出");
    }

    private byte[] _emitBuf = Array.Empty<byte>();
    private byte[] _demoBase = Array.Empty<byte>();

    /// <summary>
    /// 演示画面：没有摄像头（或摄像头打不开）时也能看清 UI、滤镜和参数效果。
    /// 合成一张带渐变、彩条、灰阶和运动扫描线的测试图，30fps 送进同一条渲染管线。
    /// </summary>
    public void StartDemo()
    {
        _cvRunning = false;
        var old = _cvThread;
        if (old != null && old.IsAlive) { try { old.Join(300); } catch { } }

        _demoMode = true;
        _measuredFps = 0;
        Formats = new List<FrameFormatInfo>
        {
            new() { Width = 1280, Height = 720, Fps = 30, Subtype = "DEMO" },
        };
        CurrentFormat = Formats[0];
        Knobs = BuildSimulatedKnobs();
        StatusChanged?.Invoke("演示画面 · 未检测到可用摄像头");

        _cvRunning = true;
        _cvThread = new Thread(DemoLoop)
        {
            IsBackground = true,
            Name = "FrameCam-Demo",
            Priority = ThreadPriority.Normal,
        };
        _cvThread.Start();
    }

    private void DemoLoop()
    {
        const int W = 1280, H = 720;
        int need = W * H * 4;
        if (_demoBase.Length != need) BuildDemoBase(W, H);
        var frame = new byte[need];

        long t0 = Environment.TickCount64;
        int frames = 0;
        long windowStart = t0;

        while (_cvRunning)
        {
            long ms = Environment.TickCount64 - t0;
            Buffer.BlockCopy(_demoBase, 0, frame, 0, need);

            // 运动的扫描线
            int scanY = (int)((ms / 11) % (H + 40)) - 20;
            for (int dy = 0; dy < 3; dy++)
            {
                int yy = scanY + dy;
                if (yy < 0 || yy >= H) continue;
                int row = yy * W * 4;
                for (int x = 0; x < W; x++)
                {
                    int i = row + x * 4;
                    frame[i] = 255; frame[i + 1] = 250; frame[i + 2] = 240; frame[i + 3] = 255;
                }
            }

            // 呼吸圆环
            double cx = W * 0.52, cy = H * 0.56;
            double radius = 150 + 55 * Math.Sin(ms / 620.0);
            for (int a = 0; a < 720; a++)
            {
                double th = a * Math.PI / 360.0;
                int x = (int)(cx + Math.Cos(th) * radius);
                int y = (int)(cy + Math.Sin(th) * radius);
                for (int ty = -1; ty <= 1; ty++)
                {
                    int yy = y + ty;
                    if (x < 1 || x >= W - 1 || yy < 0 || yy >= H) continue;
                    int i = (yy * W + x) * 4;
                    frame[i] = 120; frame[i + 1] = 220; frame[i + 2] = 255; frame[i + 3] = 255;
                }
            }

            // 四角定位标记
            DrawCorner(frame, W, H, 40, 40, 26);
            DrawCorner(frame, W, H, W - 40, H - 40, -26);

            PushFrame(frame, W, H, W * 4);

            frames++;
            long now = Environment.TickCount64;
            if (now - windowStart >= 1500)
            {
                _measuredFps = frames * 1000.0 / Math.Max(1, now - windowStart);
                frames = 0;
                windowStart = now;
            }

            Thread.Sleep(30);
        }
    }

    private void DrawCorner(byte[] b, int w, int h, int x, int y, int dir)
    {
        for (int k = 0; k < 26; k++)
        {
            for (int t = 0; t < 3; t++)
            {
                int px = x + k * Math.Sign(dir);
                int py = y + t;
                if (px >= 0 && px < w && py >= 0 && py < h)
                {
                    int i = (py * w + px) * 4;
                    b[i] = 200; b[i + 1] = 255; b[i + 2] = 190; b[i + 3] = 255;
                }
                py = y + k * Math.Sign(dir);
                px = x + t;
                if (px >= 0 && px < w && py >= 0 && py < h)
                {
                    int i = (py * w + px) * 4;
                    b[i] = 200; b[i + 1] = 255; b[i + 2] = 190; b[i + 3] = 255;
                }
            }
        }
    }

    private void BuildDemoBase(int w, int h)
    {
        var buf = new byte[w * h * 4];

        byte[,] bars =
        {
            { 235, 235, 235 }, { 235, 235, 40 }, { 40, 220, 220 }, { 40, 200, 60 },
            { 220, 50, 220 }, { 220, 60, 50 }, { 40, 60, 220 }, { 20, 20, 20 },
        };

        for (int y = 0; y < h; y++)
        {
            double fy = (double)y / h;
            int row = y * w * 4;
            for (int x = 0; x < w; x++)
            {
                double fx = (double)x / w;
                int i = row + x * 4;

                // 紫→蓝对角渐变
                byte r = (byte)Math.Clamp(18 + 60 * fx + 26 * fy, 0, 255);
                byte g = (byte)Math.Clamp(24 + 30 * (1 - fx) + 20 * fy, 0, 255);
                byte b = (byte)Math.Clamp(52 + 110 * (1 - fy) + 40 * fx, 0, 255);

                // 上部彩条
                if (y < h * 0.22)
                {
                    int bar = Math.Clamp((int)(fx * 8), 0, 7);
                    r = bars[bar, 0]; g = bars[bar, 1]; b = bars[bar, 2];
                }
                // 底部灰阶
                else if (y > h * 0.86)
                {
                    byte v = (byte)Math.Clamp((int)(fx * 255), 0, 255);
                    r = g = b = v;
                }

                // 细网格
                if (x % 160 == 0 || y % 120 == 0)
                {
                    r = (byte)Math.Min(255, r + 26);
                    g = (byte)Math.Min(255, g + 26);
                    b = (byte)Math.Min(255, b + 26);
                }

                buf[i] = b; buf[i + 1] = g; buf[i + 2] = r; buf[i + 3] = 255;
            }
        }

        _demoBase = buf;
    }



    /// <summary>BGR(Mat) → BGRA(byte[])，喂给 UI 侧的双缓冲。</summary>
    private void EmitMat(Mat bgr)
    {
        int w = bgr.Cols, h = bgr.Rows;
        if (w <= 1 || h <= 1) return;

        int need = w * h * 4;
        if (_emitBuf.Length != need) _emitBuf = new byte[need];

        using var bgra = new Mat(h, w, MatType.CV_8UC4);
        Cv2.CvtColor(bgr, bgra, ColorConversionCodes.BGR2BGRA);
        System.Runtime.InteropServices.Marshal.Copy(bgra.Data, _emitBuf, 0, need);

        PushFrame(_emitBuf, w, h, w * 4);
    }

    private bool TryReopenCurrent()
    {
        var device = Device;
        if (device == null) return false;

        try
        {
            var old = _openCv;
            lock (_cvLock)
            {
                _openCv = null;
                try { old?.Release(); } catch { }
                try { old?.Dispose(); } catch { }
            }

            var cap = TryOpenOne(VideoCaptureAPIs.DSHOW, device.Index, "MJPG", 1280, 720, 1600);
            if (cap == null)
                cap = TryOpenOne(VideoCaptureAPIs.MSMF, device.Index, "", 1280, 720, 1400);
            if (cap == null) return false;

            lock (_cvLock) { _openCv = cap; }
            App.Log("重连成功");
            return true;
        }
        catch (Exception ex)
        {
            App.Log("重连失败: " + ex.Message);
            return false;
        }
    }

    private void OnProbeFrame(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        // 仅用于验证 StartAsync 是否真的能出帧
    }

    private FrameFormatInfo MatchFormat(FrameFormatInfo want) =>
        Formats.FirstOrDefault(f => f.Width == want.Width && f.Height == want.Height && f.Subtype == want.Subtype)
        ?? Formats.FirstOrDefault(f => f.Width == want.Width && f.Height == want.Height)
        ?? ChooseBest(Formats)!;

    private static FrameFormatInfo? ChooseBest(IReadOnlyList<FrameFormatInfo> formats)
    {
        if (formats.Count == 0) return null;

        // 默认不要最高分辨率：USB 摄像头的超高像素档几乎都是插值，
        // 每帧转 BGRA 的体积过大（4208×3120 ≈ 52MB/帧），会直接把预览拖到 0 fps。
        // 优先 1080p 一档，其次 720p~1440p 区间里最大的。
        var sweet = formats
            .Where(f => f.Pixels >= 1280 * 720 && f.Pixels <= 2560 * 1440)
            .OrderByDescending(f => f.Pixels == 1920L * 1080 ? 1 : 0)
            .ThenByDescending(f => f.Pixels)
            .ThenByDescending(f => f.Subtype == "MJPG" ? 1 : 0)
            .ThenByDescending(f => f.Fps)
            .FirstOrDefault();

        if (sweet != null) return sweet;

        return formats
            .OrderBy(f => f.Pixels)
            .ThenByDescending(f => f.Subtype == "MJPG" ? 1 : 0)
            .ThenByDescending(f => f.Fps)
            .First();
    }

    public async Task<bool> SetFormatAsync(FrameFormatInfo format)
    {
        if (_openCv == null) return false;
        try
        {
            _openCv.Set(VideoCaptureProperties.FrameWidth, format.Width);
            _openCv.Set(VideoCaptureProperties.FrameHeight, format.Height);
            await Task.CompletedTask;
            CurrentFormat = format;
            StatusChanged?.Invoke($"{format.Label} · {format.SubLabel}");
            return true;
        }
        catch (Exception ex)
        {
            StatusChanged?.Invoke("切换格式失败：" + FriendlyError(ex));
            return false;
        }
    }

    // ── 取帧 ────────────────────────────────────────────────────────────────

    private int _decoding;

    private async void OnFrameArrived(MediaFrameReader sender, MediaFrameArrivedEventArgs args)
    {
        // 上一帧还在解码时直接丢弃新帧，避免任务堆叠把线程池打爆
        if (Interlocked.CompareExchange(ref _decoding, 1, 0) != 0) return;

        try
        {
            using var frame = sender.TryAcquireLatestFrame();
            if (frame == null) { _arrivedNull++; return; }

            // MJPG 摄像头：VideoMediaFrame 往往直接抛 E_INVALIDARG，必须走 BufferMediaFrame
            Windows.Media.Capture.Frames.BufferMediaFrame? bufferFrame = null;
            try { bufferFrame = frame.BufferMediaFrame; }
            catch (Exception ex) { if (_diag < 4) App.Log("BufferMediaFrame 抛: " + ex.Message); }

            string diag = $"diag#{_diag++} bmf={(bufferFrame != null)}";

            byte[]? pixels = null;
            int w = 0, h = 0, stride = 0;

            if (bufferFrame != null)
            {
                var buffer = bufferFrame.Buffer;
                diag += $" bytes={buffer.Length}";

                using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
                await stream.WriteAsync(buffer);
                stream.Seek(0);

                var decoder = await BitmapDecoder.CreateAsync(stream);
                using var decoded = await decoder.GetSoftwareBitmapAsync(
                    BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);

                diag += $" decoded={decoded.PixelWidth}x{decoded.PixelHeight}";

                if (PixelReader.TryRead(decoded, out var px, out w, out h, out stride))
                    pixels = px;
                else
                    _arrivedReadFail++;
            }
            else
            {
                SoftwareBitmap? bitmap = null;
                try { bitmap = frame.VideoMediaFrame?.SoftwareBitmap; }
                catch (Exception ex) { diag += " vmf抛:" + ex.Message; }

                if (bitmap != null &&
                    PixelReader.TryRead(bitmap, out var px, out w, out h, out stride))
                    pixels = px;
                else
                    _arrivedNoBitmap++;
            }

            if (_diag <= 4) App.Log(diag);
            if (pixels == null || w <= 0 || h <= 0) return;

            PushFrame(pixels, w, h, stride);

        }
        catch (Exception ex)
        {
            if (_arrivedReadFail < 5)
            {
                _arrivedReadFail++;
                App.Log("取帧异常: " + ex.Message);
            }
        }
        finally
        {
            Volatile.Write(ref _decoding, 0);
        }
    }

    private int _arrivedNull;
    private int _arrivedNoVideo;
    private int _arrivedNoBitmap;
    private int _arrivedReadFail;
    private int _diag;

    // 每帧在锁内拷一份给调用方：UI 画图时采集线程还在写同一块内存，
    // 直接返回引用会出现「上半帧旧、下半帧新」的撕裂，滤镜一加大对比度就很明显。
    [ThreadStatic] private static byte[]? _readScratch;

    public bool TryTakeFrame(out byte[] buffer, out int width, out int height, out int stride, out long version)
    {
        lock (_gate)
        {
            version = _version;
            if (_latest.Length < 4 || _latestWidth <= 1 || _latestHeight <= 1)
            {
                buffer = Array.Empty<byte>();
                width = height = stride = 0;
                return false;
            }

            if (_readScratch == null || _readScratch.Length != _latest.Length)
                _readScratch = new byte[_latest.Length];
            Buffer.BlockCopy(_latest, 0, _readScratch, 0, _latest.Length);

            buffer = _readScratch;
            width = _latestWidth;
            height = _latestHeight;
            stride = _latestStride;
        }
        return true;
    }

    /// <summary>
    /// 只在采集线程推进了新版本时才拷一份；版本没变直接返回 false。
    /// UI 的 CompositionTarget.Rendering 是 60Hz，摄像头只有 10~30fps，
    /// 老写法每帧都整块拷 3.6MB，既白烧内存带宽又把 _gate 锁占满，是卡顿的主因。
    /// </summary>
    public bool TryTakeFrameSince(long sinceVersion, out byte[] buffer, out int width, out int height, out int stride, out long version)
    {
        lock (_gate)
        {
            version = _version;
            if (version == sinceVersion || _latest.Length < 4 || _latestWidth <= 1 || _latestHeight <= 1)
            {
                buffer = Array.Empty<byte>();
                width = height = stride = 0;
                return false;
            }

            if (_readScratch == null || _readScratch.Length != _latest.Length)
                _readScratch = new byte[_latest.Length];
            Buffer.BlockCopy(_latest, 0, _readScratch, 0, _latest.Length);

            buffer = _readScratch;
            width = _latestWidth;
            height = _latestHeight;
            stride = _latestStride;
        }
        return true;
    }

    public bool Snapshot(out byte[] buffer, out int width, out int height, out int stride)
    {
        lock (_gate)
        {
            if (_latest.Length == 0)
            {
                buffer = Array.Empty<byte>();
                width = height = stride = 0;
                return false;
            }
            buffer = new byte[_latestStride * _latestHeight];
            Buffer.BlockCopy(_latest, 0, buffer, 0, buffer.Length);
            width = _latestWidth;
            height = _latestHeight;
            stride = _latestStride;
            return true;
        }
    }

    internal MediaCapture? Capture => _capture;

    // ── 能力探测 ────────────────────────────────────────────────────────────

    private void Probe(MediaCapture capture)
    {
        var vdc = capture.VideoDeviceController;
        var map = new Dictionary<string, Knob>(StringComparer.OrdinalIgnoreCase);

        // 光圈：笔记本/外接摄像头物理上没有可变光圈，这里做软件模拟（PRD 要求明确标注）
        double apertureValue = 2.8;
        map["Aperture"] = new Knob
        {
            Key = "Aperture",
            Supported = false,
            SoftwareSimulated = true,
            Min = 1.4,
            Max = 22,
            Step = 0.1,
            Default = 2.8,
            Current = 2.8,
            IsAuto = true,
            AutoSupported = true,
            Unit = "f",
            Setter = v => { apertureValue = v; return true; },
            AutoSetter = a => { if (a) apertureValue = 2.8; return true; },
        };

        map["Exposure"] = FromDeviceControl("Exposure", Safe(() => vdc.Exposure));
        map["Brightness"] = FromDeviceControl("Brightness", Safe(() => vdc.Brightness));
        map["Contrast"] = FromDeviceControl("Contrast", Safe(() => vdc.Contrast));
        map["Backlight"] = FromDeviceControl("Backlight", Safe(() => vdc.BacklightCompensation));
        map["Focus"] = FromDeviceControl("Focus", Safe(() => vdc.Focus));

        map["Iso"] = FromIso(SafeIso(capture));
        map["WhiteBalance"] = FromWhiteBalance(SafeWb(capture));
        map["Ev"] = FromEv(SafeEv(capture));

        try
        {
            var zc = vdc.ZoomControl;
            if (zc != null && zc.Supported)
            {
                ZoomSupported = true;
                ZoomMin = zc.Min;
                ZoomMax = zc.Max;
            }
            else
            {
                var z = vdc.Zoom;
                if (z != null && z.Capabilities.Supported)
                {
                    ZoomSupported = true;
                    ZoomMin = z.Capabilities.Min;
                    ZoomMax = z.Capabilities.Max;
                }
            }
        }
        catch { ZoomSupported = false; }

        try { TorchSupported = vdc.TorchControl?.Supported == true; } catch { TorchSupported = false; }

        Knobs = map;
    }

    private static T? Safe<T>(Func<T> get) where T : class
    {
        try { return get(); } catch { return null; }
    }

    private IsoSpeedControl? SafeIso(MediaCapture capture)
    {
        try { return capture.VideoDeviceController.IsoSpeedControl; } catch { return null; }
    }

    private WhiteBalanceControl? SafeWb(MediaCapture capture)
    {
        try { return capture.VideoDeviceController.WhiteBalanceControl; } catch { return null; }
    }

    private ExposureCompensationControl? SafeEv(MediaCapture capture)
    {
        try { return capture.VideoDeviceController.ExposureCompensationControl; } catch { return null; }
    }

    private static Knob FromDeviceControl(string key, MediaDeviceControl? ctl)
    {
        if (ctl == null) return Knob.Unsupported(key);
        try
        {
            var caps = ctl.Capabilities;
            if (!caps.Supported) return Knob.Unsupported(key);

            ctl.TryGetValue(out double current);
            ctl.TryGetAuto(out bool isAuto);

            return new Knob
            {
                Key = key,
                Supported = true,
                Min = caps.Min,
                Max = caps.Max,
                Step = caps.Step <= 0 ? 1 : caps.Step,
                Default = caps.Default,
                Current = current,
                IsAuto = isAuto,
                AutoSupported = caps.AutoModeSupported,
                Setter = v => { try { return ctl.TrySetValue(v); } catch { return false; } },
                AutoSetter = a => { try { return ctl.TrySetAuto(a); } catch { return false; } },
            };
        }
        catch { return Knob.Unsupported(key); }
    }

    private static Knob FromIso(IsoSpeedControl? iso)
    {
        if (iso == null) return Knob.Unsupported("Iso");
        try
        {
            if (!iso.Supported) return Knob.Unsupported("Iso");
            double step = iso.Step <= 0 ? 1 : iso.Step;
            return new Knob
            {
                Key = "Iso",
                Supported = true,
                Min = iso.Min,
                Max = iso.Max,
                Step = step,
                Default = iso.Min,
                Current = iso.Value,
                IsAuto = iso.Auto,
                AutoSupported = true,
                Setter = v =>
                {
                    try { _ = iso.SetValueAsync((uint)Math.Clamp((int)v, (int)iso.Min, (int)iso.Max)); return true; }
                    catch { return false; }
                },
                AutoSetter = a =>
                {
                    if (!a) return false; // 关自动需要写具体值，交给滑块
                    try { _ = iso.SetAutoAsync(); return true; }
                    catch { return false; }
                },
            };
        }
        catch { return Knob.Unsupported("Iso"); }
    }

    private static Knob FromWhiteBalance(WhiteBalanceControl? wb)
    {
        if (wb == null) return Knob.Unsupported("WhiteBalance");
        try
        {
            if (!wb.Supported) return Knob.Unsupported("WhiteBalance");
            double step = wb.Step <= 0 ? 50 : wb.Step;
            return new Knob
            {
                Key = "WhiteBalance",
                Supported = true,
                Min = wb.Min,
                Max = wb.Max,
                Step = step,
                Default = 5600,
                Current = wb.Value,
                IsAuto = true,
                AutoSupported = true,
                Setter = v =>
                {
                    try { _ = wb.SetValueAsync((uint)Math.Clamp((int)v, (int)wb.Min, (int)wb.Max)); return true; }
                    catch { return false; }
                },
                AutoSetter = a =>
                {
                    if (!a) return false;
                    try
                    {
                        _ = wb.SetPresetAsync(ColorTemperaturePreset.Auto);
                        return true;
                    }
                    catch { return false; }
                },
            };
        }
        catch { return Knob.Unsupported("WhiteBalance"); }
    }

    private static Knob FromEv(ExposureCompensationControl? ev)
    {
        if (ev == null) return Knob.Unsupported("Ev");
        try
        {
            if (!ev.Supported) return Knob.Unsupported("Ev");
            return new Knob
            {
                Key = "Ev",
                Supported = true,
                Min = ev.Min,
                Max = ev.Max,
                Step = ev.Step <= 0 ? 0.33 : ev.Step,
                Default = 0,
                Current = ev.Value,
                IsAuto = false,
                AutoSupported = false,
                Unit = "EV",
                Setter = v => { try { _ = ev.SetValueAsync((float)v); return true; } catch { return false; } },
            };
        }
        catch { return Knob.Unsupported("Ev"); }
    }

    // ── 参数写入 ────────────────────────────────────────────────────────────

    public bool SetKnob(string key, double value)
    {
        var k = GetKnob(key);
        if (k == null || !k.Usable || k.Setter == null) return false;
        double v = Math.Clamp(value, k.Min, k.Max);
        if (k.Step > 0) v = k.Min + Math.Round((v - k.Min) / k.Step) * k.Step;
        bool ok = k.Setter(v);
        if (ok)
        {
            k.Current = v;
            k.IsAuto = false;
        }
        return ok;
    }

    public bool SetKnobAuto(string key, bool auto)
    {
        var k = GetKnob(key);
        if (k == null || !k.Usable || !k.AutoSupported || k.AutoSetter == null) return false;
        bool ok = k.AutoSetter(auto);
        if (ok) k.IsAuto = auto;
        return ok;
    }

    public double KnobValue(string key)
    {
        var k = GetKnob(key);
        return k is { Supported: true } ? k.Current : 0;
    }

    public bool SetZoom(double zoomPercent)
    {
        try
        {
            var vdc = _capture?.VideoDeviceController;
            if (vdc == null) return false;

            // 优先 MediaDeviceControl.Zoom（100 = 1x），这是最通用的 UVC 口径
            if (vdc.Zoom.Capabilities.Supported)
                return vdc.Zoom.TrySetValue(zoomPercent);

            var zc = vdc.ZoomControl;
            if (zc is { Supported: true })
            {
                zc.Value = (float)(zoomPercent / 100.0);
                return true;
            }
        }
        catch { }
        return false;
    }

    public bool SetTorch(bool on)
    {
        try
        {
            var t = _capture?.VideoDeviceController.TorchControl;
            if (t == null || !t.Supported) return false;
            t.Enabled = on;
            if (on && t.PowerSupported)
            {
                try { t.PowerPercent = Math.Min(50f, 100f); } catch { }
            }
            return true;
        }
        catch { return false; }
    }

    /// <summary>测光区域：矩阵=全画面，中心/点测=中间一小块。</summary>
    public bool SetMetering(int mode)
    {
        try
        {
            var roi = _capture?.VideoDeviceController.RegionsOfInterestControl;
            if (roi == null || roi.MaxRegions == 0) return false;

            if (mode == 0)
            {
                _ = roi.ClearRegionsAsync();
                return true;
            }

            double size = mode == 1 ? 0.34 : 0.14;
            var region = new RegionOfInterest
            {
                AutoExposureEnabled = roi.AutoExposureSupported,
                AutoFocusEnabled = roi.AutoFocusSupported,
                AutoWhiteBalanceEnabled = roi.AutoWhiteBalanceSupported,
                BoundsNormalized = true,
                Bounds = new Windows.Foundation.Rect(0.5 - size / 2, 0.5 - size / 2, size, size),
                Weight = 1,
            };
            _ = roi.SetRegionsAsync(new[] { region });
            return true;
        }
        catch { return false; }
    }

    /// <summary>
    /// 按预览归一化坐标对焦。返回 2=区域对焦成功，1=硬件只支持中心对焦，0=对焦不可用。
    /// 区域同时带上自动曝光/白平衡时，点哪里就优先测哪里，避免画面中间亮、边上暗。
    /// </summary>
    public int FocusAt(double x, double y)
    {
        try
        {
            x = Math.Clamp(x, 0.12, 0.88);
            y = Math.Clamp(y, 0.12, 0.88);

            bool roiFocus = false;
            var roi = _capture?.VideoDeviceController.RegionsOfInterestControl;
            if (roi != null && roi.MaxRegions > 0)
            {
                const double size = 0.14;
                var region = new RegionOfInterest
                {
                    AutoExposureEnabled = roi.AutoExposureSupported,
                    AutoFocusEnabled = roi.AutoFocusSupported,
                    AutoWhiteBalanceEnabled = roi.AutoWhiteBalanceSupported,
                    BoundsNormalized = true,
                    Bounds = new Windows.Foundation.Rect(x - size / 2, y - size / 2, size, size),
                    Weight = 1,
                };
                _ = roi.SetRegionsAsync(new[] { region });
                roiFocus = roi.AutoFocusSupported;
            }

            var fc = _capture?.VideoDeviceController.FocusControl;
            if (fc is { Supported: true })
            {
                fc.Configure(new FocusSettings
                {
                    Mode = FocusMode.Auto,
                    AutoFocusRange = AutoFocusRange.FullRange,
                    WaitForFocus = false,
                });
                return roiFocus ? 2 : 1;
            }
            return roiFocus ? 2 : 0;
        }
        catch { return 0; }
    }

    /// <summary>对焦模式：0 连续(AF-C) 1 单次(AF-S) 2 手动(MF)。</summary>
    public bool SetFocusMode(int mode)
    {
        try
        {
            var fc = _capture?.VideoDeviceController.FocusControl;
            if (fc == null || !fc.Supported) return false;

            if (mode == 2)
            {
                fc.Configure(new FocusSettings
                {
                    Mode = FocusMode.Manual,
                    Value = (uint)Math.Clamp(fc.Value, fc.Min, fc.Max),
                    WaitForFocus = false,
                });
            }
            else if (mode == 1)
            {
                fc.Configure(new FocusSettings
                {
                    Mode = FocusMode.Auto,
                    AutoFocusRange = AutoFocusRange.FullRange,
                    WaitForFocus = true,
                });
            }
            else
            {
                fc.Configure(new FocusSettings
                {
                    Mode = FocusMode.Continuous,
                    AutoFocusRange = AutoFocusRange.FullRange,
                    WaitForFocus = false,
                });
            }

            return true;
        }
        catch { return false; }
    }

    // ── 关闭 ────────────────────────────────────────────────────────────────

    public async Task CloseAsync()
    {
        _cvRunning = false;
        var thread = _cvThread;
        _cvThread = null;
        if (thread != null && thread.IsAlive)
        {
            try { thread.Join(400); } catch { }
        }
        _demoMode = false;

        var reader = _reader;
        _reader = null;
        if (reader != null)
        {
            try
            {
                reader.FrameArrived -= OnFrameArrived;
                await reader.StopAsync();
                reader.Dispose();
            }
            catch { }
        }

        var capture = _capture;
        _capture = null;
        if (capture != null)
        {
            try { capture.Dispose(); } catch { }
        }

        var openCv = _openCv;
        _openCv = null;
        if (openCv != null)
        {
            try { openCv.Release(); } catch { }
            try { openCv.Dispose(); } catch { }
        }

        _source = null;
        CurrentFormat = null;
        Knobs = new Dictionary<string, Knob>(StringComparer.OrdinalIgnoreCase);

        lock (_gate)
        {
            _latest = Array.Empty<byte>();
            _latestWidth = 0;
            _latestHeight = 0;
            Interlocked.Increment(ref _version);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { _watcher?.Stop(); } catch { }
        try { CloseAsync().Wait(500); } catch { }
    }
}
