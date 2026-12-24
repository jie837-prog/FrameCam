using System.IO;
using System.Runtime.InteropServices;

namespace FrameCam;

/// <summary>快门音：运行时合成 WAV 放内存里，用 winmm 异步播放，不需要外部音频文件。</summary>
public static class ShutterSound
{
    [DllImport("winmm.dll", SetLastError = false)]
    private static extern bool PlaySound(byte[] data, IntPtr hmod, uint flags);

    private const uint SND_MEMORY = 0x0004;
    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;

    private static byte[]? _wav;

    public static void Play()
    {
        try
        {
            _wav ??= Build();
            PlaySound(_wav, IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
        }
        catch { }
    }

    private static byte[] Build()
    {
        const int rate = 44100;
        const double duration = 0.10;
        int samples = (int)(rate * duration);
        var pcm = new byte[samples * 2];

        uint seed = 0x9E3779B9;

        for (int i = 0; i < samples; i++)
        {
            double t = (double)i / rate;
            double v = Click(t, 0.0, ref seed) + 0.65 * Click(t, 0.058, ref seed);
            short s = (short)Math.Clamp(v * 11000, -32000, 32000);
            pcm[i * 2] = (byte)(s & 0xFF);
            pcm[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
        }

        using var ms = new MemoryStream(44 + pcm.Length);
        using var bw = new BinaryWriter(ms);

        bw.Write(new[] { 'R', 'I', 'F', 'F' });
        bw.Write(36 + pcm.Length);
        bw.Write(new[] { 'W', 'A', 'V', 'E' });
        bw.Write(new[] { 'f', 'm', 't', ' ' });
        bw.Write(16);
        bw.Write((short)1);          // PCM
        bw.Write((short)1);          // mono
        bw.Write(rate);
        bw.Write(rate * 2);          // byte rate
        bw.Write((short)2);          // block align
        bw.Write((short)16);         // bits
        bw.Write(new[] { 'd', 'a', 't', 'a' });
        bw.Write(pcm.Length);
        bw.Write(pcm);
        bw.Flush();

        return ms.ToArray();
    }

    private static double Click(double t, double start, ref uint seed)
    {
        double d = t - start;
        if (d < 0 || d > 0.014) return 0;

        seed = seed * 1664525u + 1013904223u;
        double noise = ((seed >> 8) & 0xFFFFFF) / 16777215.0 - 0.5;

        double env = Math.Exp(-d * 230);
        double tone = Math.Sin(2 * Math.PI * 2600 * d) * 0.55 + Math.Sin(2 * Math.PI * 900 * d) * 0.3;
        return env * (tone + noise * 0.9);
    }
}
