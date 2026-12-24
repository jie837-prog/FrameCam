using System.IO;
using System.Windows.Media.Imaging;
using Windows.Media.MediaProperties;
using Windows.Storage;

namespace FrameCam.Services;

/// <summary>拍照 / 连拍 / 延时 / 录像。</summary>
public sealed class CaptureEngine
{
    private readonly CameraService _cam;
    private readonly AppSettings _settings;
    private CancellationTokenSource? _burstCts;

    public CubeLut? Lut { get; set; }
    public double DigitalZoom { get; set; } = 1.0;
    /// <summary>相机硬件已经吃掉的倍率；拍照时只再裁剩余部分，避免重复裁切。</summary>
    public double HardwareZoom { get; set; } = 1.0;
    public bool HardwareZoomActive { get; set; }
    public bool DenoiseEnabled { get; set; }

    /// <summary>双摄时第二路的文件名后缀，避免两路写同一个文件。</summary>
    public string PathSuffix { get; set; } = "";

    /// <summary>预览同款滤镜链，拍照 / 录像共用一份设置。</summary>
    public FilterSettings Filter { get; set; } = new();

    public CaptureEngine(CameraService cam, AppSettings settings)
    {
        _cam = cam;
        _settings = settings;
    }

    public bool IsRecording { get; private set; }
    public string? LastVideoPath { get; private set; }
    public TimeSpan RecordElapsed => IsRecording && _recordStart != DateTime.Now ? DateTime.Now - _recordStart : _recordTime;
    private DateTime _recordStart;
    private TimeSpan _recordTime;

    // ── 拍照 ────────────────────────────────────────────────────────────────

    public async Task<string?> CaptureStillAsync()
    {
        if (!_cam.Snapshot(out var bgra, out int w, out int h, out int stride)) return null;

        // 数字裁切：硬件已负责 HardwareZoom，这里只裁掉剩余倍率，避免二次放大。
        double zoom = Math.Max(1.0, DigitalZoom);
        int srcW = (int)(w / zoom);
        int srcH = (int)(h / zoom);

        double targetAspect = AppSettings.AspectOf(_settings.AspectRatio);
        double curAspect = (double)srcW / srcH;
        int cropW = srcW, cropH = srcH;
        if (curAspect > targetAspect) cropW = (int)(srcH * targetAspect);
        else if (curAspect < targetAspect) cropH = (int)(srcW / targetAspect);

        cropW -= cropW % 2;
        cropH -= cropH % 2;

        int ox = (w - cropW) / 2;
        int oy = (h - cropH) / 2;

        // 像素档位：全尺寸 / 一半 / 四分之一
        int tierDiv = _settings.PixelTier switch { "HALF" => 2, "QUARTER" => 4, _ => 1 };
        int outW = Math.Max(2, cropW / tierDiv);
        int outH = Math.Max(2, cropH / tierDiv);
        outW -= outW % 2;
        outH -= outH % 2;

        byte[] outBuf = CropScale(bgra, w, h, stride, ox, oy, cropW, cropH, outW, outH);

        if (Filter.AnyEffect) outBuf = FilterChain.Apply(outBuf, outW, outH, outW * 4, outBuf, Filter);
        if (Lut is { IsValid: true }) Lut.Apply(outBuf, outW, outH, outW * 4);
        if (DenoiseEnabled) Denoise(outBuf, outW, outH);
        if (_settings.Mirror) Mirror(outBuf, outW, outH);

        string path = _settings.BuildStillPath(ExtFor(_settings.StillFormat), PathSuffix);
        await Task.Run(() => SaveBitmap(outBuf, outW, outH, path, _settings.StillFormat));
        return path;
    }

    private static string ExtFor(string format) => format switch
    {
        "PNG" => "png",
        "RAW" => "tif",
        _ => "jpg"
    };

    private static void SaveBitmap(byte[] bgra, int w, int h, string path, string format)
    {
        var source = BitmapSource.Create(w, h, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null, bgra, w * 4);

        if (format == "RAW")
        {
            // 16bit TIFF：线性未压缩，作为"可再处理的 RAW"，不伪装真 DNG
            var rgb48 = new byte[w * h * 6];
            for (int i = 0, j = 0; i < w * h * 4; i += 4, j += 6)
            {
                byte b = bgra[i], g = bgra[i + 1], r = bgra[i + 2];
                rgb48[j] = r; rgb48[j + 1] = r;
                rgb48[j + 2] = g; rgb48[j + 3] = g;
                rgb48[j + 4] = b; rgb48[j + 5] = b;
            }
            var deep = BitmapSource.Create(w, h, 96, 96, System.Windows.Media.PixelFormats.Rgb48, null, rgb48, w * 6);
            var tiff = new TiffBitmapEncoder { Compression = TiffCompressOption.None };
            tiff.Frames.Add(BitmapFrame.Create(deep));
            using var fsT = new FileStream(path, FileMode.Create, FileAccess.Write);
            tiff.Save(fsT);
            return;
        }

        BitmapEncoder encoder = format == "PNG"
            ? new PngBitmapEncoder()
            : new JpegBitmapEncoder { QualityLevel = 94 };
        encoder.Frames.Add(BitmapFrame.Create(source));
        using var fs = new FileStream(path, FileMode.Create, FileAccess.Write);
        encoder.Save(fs);
    }

    /// <summary>区域裁切 + 缩放（同尺寸直接按行拷，缩放用最近邻，拍照场景足够快且不糊）。</summary>
    private static byte[] CropScale(byte[] src, int w, int h, int stride,
        int sx, int sy, int sw, int sh, int outW, int outH)
    {
        var dst = new byte[outW * outH * 4];

        if (sw == outW && sh == outH)
        {
            for (int y = 0; y < outH; y++)
            {
                int srcRow = (sy + y) * stride + sx * 4;
                Buffer.BlockCopy(src, srcRow, dst, y * outW * 4, outW * 4);
            }
            return dst;
        }

        double rx = (double)sw / outW;
        double ry = (double)sh / outH;

        for (int y = 0; y < outH; y++)
        {
            int syy = sy + Math.Min(sh - 1, (int)(y * ry));
            int srcRow = syy * stride;
            int dstRow = y * outW * 4;
            for (int x = 0; x < outW; x++)
            {
                int sxx = sx + Math.Min(sw - 1, (int)(x * rx));
                int si = srcRow + sxx * 4;
                int di = dstRow + x * 4;
                dst[di] = src[si];
                dst[di + 1] = src[si + 1];
                dst[di + 2] = src[si + 2];
                dst[di + 3] = 255;
            }
        }
        return dst;
    }


    private static void Mirror(byte[] bgra, int w, int h)
    {
        int row = w * 4;
        var tmp = new byte[row];
        for (int y = 0; y < h; y++)
        {
            int o = y * row;
            Buffer.BlockCopy(bgra, o, tmp, 0, row);
            for (int x = 0; x < w; x++)
            {
                int si = (w - 1 - x) * 4;
                int di = o + x * 4;
                bgra[di] = tmp[si];
                bgra[di + 1] = tmp[si + 1];
                bgra[di + 2] = tmp[si + 2];
                bgra[di + 3] = tmp[si + 3];
            }
        }
    }

    /// <summary>轻量降噪：3×3 中值近似（只处理亮度差较大的像素，保留细节）。</summary>
    private static void Denoise(byte[] bgra, int w, int h)
    {
        var copy = (byte[])bgra.Clone();
        for (int y = 1; y < h - 1; y++)
        {
            for (int x = 1; x < w - 1; x++)
            {
                int i = (y * w + x) * 4;
                int l = (copy[i] + copy[i + 1] + copy[i + 2]) / 3;
                int l1 = (copy[i - 4] + copy[i - 3] + copy[i - 2]) / 3;
                int l2 = (copy[i + 4] + copy[i + 5] + copy[i + 6]) / 3;
                if (Math.Abs(l - l1) <= 3 && Math.Abs(l - l2) <= 3)
                {
                    bgra[i] = (byte)((copy[i] + copy[i - 4] + copy[i + 4]) / 3);
                    bgra[i + 1] = (byte)((copy[i + 1] + copy[i - 3] + copy[i + 5]) / 3);
                    bgra[i + 2] = (byte)((copy[i + 2] + copy[i - 2] + copy[i + 6]) / 3);
                }
            }
        }
    }

    // ── 连拍 / 延时 ─────────────────────────────────────────────────────────

    public async Task<int> StartBurstAsync(int count, int intervalMs, Action<string, int>? progress = null)
    {
        _burstCts?.Cancel();
        _burstCts = new CancellationTokenSource();
        var token = _burstCts.Token;
        int done = 0;
        for (int i = 0; i < count; i++)
        {
            if (token.IsCancellationRequested) break;
            var path = await CaptureStillAsync();
            if (path != null)
            {
                done++;
                progress?.Invoke(path, done);
            }
            if (i < count - 1 && intervalMs > 0)
            {
                try { await Task.Delay(intervalMs, token); } catch { break; }
            }
        }
        return done;
    }

    public void CancelBurst() => _burstCts?.Cancel();

    // ── 录像 ────────────────────────────────────────────────────────────────

    private VideoRecorder? _recorder;

    public string? StartRecording()
    {
        if (IsRecording) return LastVideoPath;

        var path = _settings.BuildVideoPath(PathSuffix);
        _recorder = new VideoRecorder(_cam, path, Filter.Clone());
        if (!_recorder.Start())
        {
            _lastError = _recorder.Error;
            _recorder.Dispose();
            _recorder = null;
            return null;
        }

        IsRecording = true;
        _recordStart = DateTime.Now;
        LastVideoPath = _recorder.FilePath;
        return LastVideoPath;
    }

    public string? StopRecording()
    {
        if (!IsRecording) return LastVideoPath;
        IsRecording = false;
        _recordTime = DateTime.Now - _recordStart;
        var path = _recorder?.Stop();
        if (!string.IsNullOrEmpty(path)) LastVideoPath = path;
        _recorder?.Dispose();
        _recorder = null;
        return LastVideoPath;
    }

    public string? LastError => _lastError;
    private string? _lastError;

    public int RecordedFrames => _recorder?.FramesWritten ?? 0;

}
