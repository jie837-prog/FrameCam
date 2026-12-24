using System;
using System.IO;
using OpenCvSharp;

namespace FrameCam.Services;

/// <summary>
/// 双摄拼图：把 A / B 两路成果合成「左 A 右 B」。
/// 照片走一次 HConcat；视频逐帧读取两个文件再横向拼接，
/// 某一路先播完时停在它的最后一帧，保证成片长度不被截断。
/// </summary>
public static class DualComposer
{
    public static string? MergeStills(string pathA, string pathB, string outPath, out string? error)
    {
        error = null;
        try
        {
            using var a = Cv2.ImRead(pathA, ImreadModes.Color);
            using var b = Cv2.ImRead(pathB, ImreadModes.Color);
            if (a.Empty() || b.Empty())
            {
                error = "读不到照片文件";
                return null;
            }

            int h = a.Rows;
            int bw = Math.Max(2, (int)Math.Round(b.Cols * (h / (double)b.Rows)));
            using var scaled = new Mat();
            if (bw != b.Cols || h != b.Rows) Cv2.Resize(b, scaled, new Size(bw, h), 0, 0, InterpolationFlags.Area);
            else b.CopyTo(scaled);

            using var dst = new Mat();
            Cv2.HConcat(a, scaled, dst);

            if (outPath.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                outPath.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))
                Cv2.ImWrite(outPath, dst, new ImageEncodingParam(ImwriteFlags.JpegQuality, 94));
            else
                Cv2.ImWrite(outPath, dst);

            if (!File.Exists(outPath))
            {
                error = "写文件失败";
                return null;
            }
            return outPath;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    public static string? MergeVideos(string pathA, string pathB, string outPath, out string? error)
    {
        error = null;
        try
        {
            using var ca = new VideoCapture(pathA);
            using var cb = new VideoCapture(pathB);
            if (!ca.IsOpened() || !cb.IsOpened())
            {
                error = "打不开其中一路录像";
                return null;
            }

            int ha = ca.FrameHeight;
            int wa = ca.FrameWidth;
            int wb = cb.FrameWidth;
            int hb = cb.FrameHeight;
            if (ha <= 0 || wa <= 0 || wb <= 0 || hb <= 0)
            {
                error = "录像尺寸异常";
                return null;
            }

            if (hb != ha)
            {
                wb = Math.Max(2, (int)Math.Round(wb * (ha / (double)hb)));
            }

            double fps = ca.Fps;
            if (fps <= 0 || fps > 120) fps = 30;

            string mp4 = Path.ChangeExtension(outPath, ".mp4");
            using var writer = new VideoWriter(mp4, VideoWriter.FourCC('m', 'p', '4', 'v'), fps,
                new Size(wa + wb, ha), true);
            if (!writer.IsOpened())
            {
                error = "编码器打不开";
                return null;
            }

            using var fa = new Mat();
            using var fb = new Mat();
            using var keepB = new Mat();
            using var fitB = new Mat();
            using var outMat = new Mat();

            while (ca.Read(fa) && !fa.Empty())
            {
                if (cb.Read(fb) && !fb.Empty())
                {
                    if (fb.Rows != ha || fb.Cols != wb)
                        Cv2.Resize(fb, fitB, new Size(wb, ha), 0, 0, InterpolationFlags.Area);
                    else
                        fb.CopyTo(fitB);
                    fitB.CopyTo(keepB);
                }
                else if (keepB.Empty())
                {
                    keepB.Create(ha, wb, MatType.CV_8UC3);
                    keepB.SetTo(Scalar.All(0));
                }

                Cv2.HConcat(fa, keepB, outMat);
                writer.Write(outMat);
            }

            writer.Release();
            if (!File.Exists(mp4))
            {
                error = "合并视频没有写出";
                return null;
            }
            return mp4;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }
}
