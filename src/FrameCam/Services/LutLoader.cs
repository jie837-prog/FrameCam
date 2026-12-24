using System.IO;
using System.Globalization;

namespace FrameCam.Services;

/// <summary>.cube 3D LUT：解析 + 实时预览（nearest 采样）。</summary>
public sealed class CubeLut
{
    public int Size { get; private set; }
    public float[] Table { get; private set; } = Array.Empty<float>();
    public string Title { get; private set; } = "LUT";
    public bool IsValid => Size > 1 && Table.Length >= Size * Size * Size * 3;

    public static CubeLut Load(string path)
    {
        var lut = new CubeLut { Title = Path.GetFileNameWithoutExtension(path) };
        int size = 0;
        var values = new List<float>(33 * 33 * 33 * 3);

        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;

            if (line.StartsWith("LUT_3D_SIZE", StringComparison.OrdinalIgnoreCase))
            {
                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2) int.TryParse(parts[1], out size);
                continue;
            }
            if (line.StartsWith("TITLE", StringComparison.OrdinalIgnoreCase))
            {
                var q = line.IndexOf('"');
                if (q > 0 && line.Length > q)
                {
                    var end = line.IndexOf('"', q + 1);
                    if (end > q) lut.Title = line.Substring(q + 1, end - q - 1);
                }
                continue;
            }
            if (line.StartsWith("LUT_1D_SIZE", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("DOMAIN_MIN", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("DOMAIN_MAX", StringComparison.OrdinalIgnoreCase))
                continue;

            var tokens = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 3) continue;
            for (int i = 0; i < 3; i++)
            {
                if (!float.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return new CubeLut();
                values.Add(v);
            }
        }

        if (size < 2 || values.Count < size * size * size * 3) return new CubeLut();
        lut.Size = size;
        lut.Table = values.ToArray();
        return lut;
    }

    /// <summary>预览用：每个像素一次查表（最近邻），足够快，1080p 也只占一帧的一小部分时间。</summary>
    public void Apply(byte[] bgra, int width, int height, int stride, double strength = 1.0)
    {
        if (!IsValid) return;
        int n = Size;
        int max = n - 1;

        for (int y = 0; y < height; y++)
        {
            int row = y * stride;
            for (int x = 0; x < width; x++)
            {
                int i = row + x * 4;
                byte b = bgra[i], g = bgra[i + 1], r = bgra[i + 2];

                int ri = (int)((r * max + 0.5) / 255.0);
                int gi = (int)((g * max + 0.5) / 255.0);
                int bi = (int)((b * max + 0.5) / 255.0);

                int idx = ((bi * n + gi) * n + ri) * 3;
                float nr = Table[idx] * 255f;
                float ng = Table[idx + 1] * 255f;
                float nb = Table[idx + 2] * 255f;

                byte outR = (byte)Math.Clamp(r + (nr - r) * strength, 0, 255);
                byte outG = (byte)Math.Clamp(g + (ng - g) * strength, 0, 255);
                byte outB = (byte)Math.Clamp(b + (nb - b) * strength, 0, 255);

                bgra[i] = outB;
                bgra[i + 1] = outG;
                bgra[i + 2] = outR;
            }
        }
    }
}
