namespace FrameCam.Services;

public sealed class FrameAnalysisOptions
{
    public bool WantHistogram { get; set; } = true;
    public bool WantZebra { get; set; }
    public int ZebraThreshold { get; set; } = 245;
    public bool WantPeaking { get; set; }
    public bool WantFalseColor { get; set; }
    public int TargetWidth { get; set; } = 480;
}

public sealed class FrameAnalysisResult
{
    public int[] HistR { get; } = new int[256];
    public int[] HistG { get; } = new int[256];
    public int[] HistB { get; } = new int[256];
    public int MaxBucket { get; set; } = 1;
    public double MeanLum { get; set; }
    public double OverRatio { get; set; }
    public double UnderRatio { get; set; }

    public int OverlayW { get; set; }
    public int OverlayH { get; set; }
    /// <summary>BGRA 叠加层；全透明表示该像素没有辅助信息。</summary>
    public byte[]? Overlay { get; set; }
}

/// <summary>
/// 低分辨率分析（默认 480 宽）：一次遍历同时算出直方图、过曝比例、斑马纹、峰值对焦、RGB 假色。
/// 主画面不做逐帧处理，保证预览帧率。
/// </summary>
public static class ImageProcessor
{
    public static FrameAnalysisResult Analyze(byte[] src, int width, int height, int stride, FrameAnalysisOptions opt)
    {
        var result = new FrameAnalysisResult();
        if (width <= 0 || height <= 0 || src.Length == 0) return result;

        int sw = Math.Min(opt.TargetWidth, width);
        int sh = Math.Max(1, (int)((long)height * sw / width));
        result.OverlayW = sw;
        result.OverlayH = sh;

        bool needOverlay = opt.WantZebra || opt.WantPeaking || opt.WantFalseColor;
        byte[]? overlay = needOverlay ? new byte[sw * sh * 4] : null;
        if (overlay != null) result.Overlay = overlay;

        // 缩略亮度图，供峰值对焦与斑马纹共同使用
        byte[] lum = new byte[sw * sh];
        long sumLum = 0;
        long over = 0, under = 0;
        int sx = Math.Max(1, width / sw);
        int sy = Math.Max(1, height / sh);

        for (int y = 0; y < sh; y++)
        {
            int srcY = Math.Min(height - 1, y * sy);
            int rowBase = srcY * stride;
            int outRow = y * sw;
            for (int x = 0; x < sw; x++)
            {
                int srcX = Math.Min(width - 1, x * sx);
                int i = rowBase + srcX * 4;
                byte b = src[i], g = src[i + 1], r = src[i + 2];
                int l = (int)(0.2126 * r + 0.7152 * g + 0.0722 * b);
                if (l > 255) l = 255;
                lum[outRow + x] = (byte)l;
                sumLum += l;
                if (l >= 250) over++;
                if (l <= 6) under++;

                if (opt.WantHistogram)
                {
                    result.HistR[r]++;
                    result.HistG[g]++;
                    result.HistB[b]++;
                }
            }
        }

        int total = sw * sh;
        result.MeanLum = total == 0 ? 0 : (double)sumLum / total;
        result.OverRatio = total == 0 ? 0 : (double)over / total;
        result.UnderRatio = total == 0 ? 0 : (double)under / total;

        if (opt.WantHistogram)
        {
            int max = 1;
            for (int i = 0; i < 256; i++)
            {
                if (result.HistR[i] > max) max = result.HistR[i];
                if (result.HistG[i] > max) max = result.HistG[i];
                if (result.HistB[i] > max) max = result.HistB[i];
            }
            result.MaxBucket = max;
        }

        if (overlay != null)
        {
            int zebraT = Math.Clamp(opt.ZebraThreshold, 100, 255);

            for (int y = 0; y < sh; y++)
            {
                int row = y * sw;
                for (int x = 0; x < sw; x++)
                {
                    int l = lum[row + x];
                    int o = (row + x) * 4;

                    if (opt.WantFalseColor)
                    {
                        FalseColor(l, out byte fr, out byte fg, out byte fb);
                        overlay[o] = fb;
                        overlay[o + 1] = fg;
                        overlay[o + 2] = fr;
                        overlay[o + 3] = (byte)(opt.WantZebra && l >= zebraT ? 255 : 170);
                        if (opt.WantZebra && l >= zebraT)
                        {
                            if (((x + y) >> 1) % 2 == 0)
                            {
                                overlay[o] = 30;
                                overlay[o + 1] = 30;
                                overlay[o + 2] = 255;
                            }
                        }
                        continue;
                    }

                    if (opt.WantPeaking)
                    {
                        // 四邻域差分：边缘越硬，差值越大
                        int lx = x > 0 ? lum[row + x - 1] : l;
                        int rx = x < sw - 1 ? lum[row + x + 1] : l;
                        int ly = y > 0 ? lum[row - sw + x] : l;
                        int ry = y < sh - 1 ? lum[row + sw + x] : l;
                        int edge = Math.Abs(rx - lx) + Math.Abs(ry - ly);
                        if (edge > 42)
                        {
                            overlay[o] = 255;
                            overlay[o + 1] = 255;
                            overlay[o + 2] = 255;
                            overlay[o + 3] = 255;
                            continue;
                        }
                    }

                    if (opt.WantZebra && l >= zebraT && ((x + y) >> 1) % 2 == 0)
                    {
                        overlay[o] = 40;
                        overlay[o + 1] = 40;
                        overlay[o + 2] = 255;
                        overlay[o + 3] = 230;
                    }
                }
            }
        }

        return result;
    }

    private static void FalseColor(int lum, out byte r, out byte g, out byte b)
    {
        if (lum < 12) { r = 110; g = 30; b = 180; return; }        // 死黑：紫
        if (lum < 64) { r = 30; g = 60; b = 230; return; }         // 暗部：蓝
        if (lum < 110) { r = 20; g = 190; b = 210; return; }       // 欠曝：青
        if (lum < 160) { r = 40; g = 200; b = 70; return; }        // 中性：绿
        if (lum < 205) { r = 210; g = 200; b = 40; return; }       // 略亮：黄
        if (lum < 245) { r = 235; g = 130; b = 30; return; }       // 亮部：橙
        r = 240; g = 30; b = 40;                                    // 过曝：红
    }
}
