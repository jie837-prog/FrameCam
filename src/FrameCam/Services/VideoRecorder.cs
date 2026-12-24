using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using OpenCvSharp;

namespace FrameCam.Services;

/// <summary>
/// 用 OpenCV VideoWriter 直接写采集帧成片，不再依赖 MediaCapture 的录制管线
/// （那条管线在这类 USB 摄像头上会抛 E_INVALIDARG，录像一直是废的）。
/// 优先 mp4(mp4v)，打不开就退回 AVI(MJPG)，两条都能在系统播放器里播。
/// </summary>
public sealed class VideoRecorder : IDisposable
{
    private readonly CameraService _cam;
    private readonly string _basePath;
    private readonly FilterSettings _filter;

    private VideoWriter? _writer;
    private Mat? _bgra;
    private Mat? _bgr;
    private Thread? _thread;
    private volatile bool _running;
    private long _lastVersion = -1;
    private int _frames;
    private int _fps = 30;
    private int _w;
    private int _h;

    public VideoRecorder(CameraService cam, string basePath, FilterSettings filter)
    {
        _cam = cam;
        _basePath = basePath;
        _filter = filter;
    }

    public bool IsRunning => _running;
    public int FramesWritten => _frames;
    public string? FilePath { get; private set; }
    public string? Error { get; private set; }

    public bool Start()
    {
        if (_running) return true;

        if (!_cam.TryTakeFrame(out var first, out int w, out int h, out _, out _) || w <= 1)
        {
            Error = "还没有画面，无法开始录像";
            return false;
        }

        _w = w - (w % 2);
        _h = h - (h % 2);
        _fps = _cam.CurrentFormat?.Fps > 0 ? (int)Math.Round(_cam.CurrentFormat.Fps) : 30;
        if (_fps < 5 || _fps > 120) _fps = 30;

        if (!OpenWriter())
        {
            Error = "视频编码器不可用（mp4v / MJPG 都打不开）";
            return false;
        }

        _bgra = new Mat(_h, _w, MatType.CV_8UC4);
        _bgr = new Mat(_h, _w, MatType.CV_8UC3);

        _running = true;
        _thread = new Thread(Loop)
        {
            IsBackground = true,
            Name = "FrameCam-Recorder",
        };
        _thread.Start();
        return true;
    }

    private bool OpenWriter()
    {
        string mp4 = Path.ChangeExtension(_basePath, ".mp4");
        try
        {
            _writer = new VideoWriter(mp4, VideoWriter.FourCC('m', 'p', '4', 'v'), _fps, new Size(_w, _h), true);
            if (_writer.IsOpened())
            {
                FilePath = mp4;
                return true;
            }
            _writer.Release();
            _writer.Dispose();
            _writer = null;
        }
        catch { }
        try { if (File.Exists(mp4)) File.Delete(mp4); } catch { }

        string avi = Path.ChangeExtension(_basePath, ".avi");
        try
        {
            _writer = new VideoWriter(avi, VideoWriter.FourCC('M', 'J', 'P', 'G'), _fps, new Size(_w, _h), true);
            if (_writer.IsOpened())
            {
                FilePath = avi;
                return true;
            }
            _writer.Release();
            _writer.Dispose();
            _writer = null;
        }
        catch { }

        return false;
    }

    private void Loop()
    {
        var buf = new byte[_w * _h * 4];
        var filt = new byte[_w * _h * 4];
        var sw = Stopwatch.StartNew();
        double frameMs = 1000.0 / _fps;

        while (_running)
        {
            if (!_cam.TryTakeFrame(out var src, out int w, out int h, out int stride, out long version))
            {
                Thread.Sleep(6);
                continue;
            }

            if (version == _lastVersion || w != _w || h != _h)
            {
                Thread.Sleep(4);
                continue;
            }
            _lastVersion = version;

            for (int y = 0; y < _h; y++)
                Buffer.BlockCopy(src, y * stride, buf, y * _w * 4, _w * 4);

            byte[] use = buf;
            if (_filter.AnyEffect)
                use = FilterChain.Apply(buf, _w, _h, _w * 4, filt, _filter);

            try
            {
                Marshal.Copy(use, 0, _bgra!.Data, _w * _h * 4);
                Cv2.CvtColor(_bgra, _bgr, ColorConversionCodes.BGRA2BGR);
                _writer!.Write(_bgr);
                _frames++;
            }
            catch (Exception ex)
            {
                Debug.WriteLine("record write failed: " + ex.Message);
            }

            // 按目标帧率节流，避免录像跑得比实时快
            int due = (int)(_frames * frameMs);
            int now = (int)sw.ElapsedMilliseconds;
            if (due > now) Thread.Sleep(Math.Min(60, due - now));
        }
    }

    public string? Stop()
    {
        _running = false;
        var t = _thread;
        if (t != null && t.IsAlive) { try { t.Join(1200); } catch { } }
        _thread = null;

        try { _writer?.Release(); } catch { }
        try { _writer?.Dispose(); } catch { }
        _writer = null;
        try { _bgra?.Dispose(); _bgr?.Dispose(); } catch { }
        _bgra = null;
        _bgr = null;

        return FilePath;
    }

    public void Dispose() => Stop();
}
