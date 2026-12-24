using System.Diagnostics;

namespace FrameCam.Services;

public enum FilterPreset
{
    None,
    Mono,
    MonoHard,
    Film,
    Cool,
    Warm,
    TealOrange,
    Sakura,
    Fade,
    Neon,
    Noir,
    Infrared,
    GoldenHour,
    Dusk,
    Autumn,
    Bleach,
    Olive,
    Ice,
    Steel,
    Pastel,
    Candy,
    Velvet,
    Sepia,
    Pacific,
    Cyber,
    Mint,
}

public sealed class FilterSettings
{
    public FilterPreset Preset { get; set; } = FilterPreset.None;
    public double Strength { get; set; } = 1.0;      // 0..1
    public double Exposure { get; set; } = 0;        // -3..+3 EV
    public double Contrast { get; set; } = 0;        // -1..+1
    public double Saturation { get; set; } = 0;      // -1..+1
    public int Kelvin { get; set; } = 5600;          // 2500..9000
    public double Gain { get; set; } = 1.0;          // ISO 模拟 1..8

    public bool AnyEffect =>
        Preset != FilterPreset.None || Exposure != 0 || Contrast != 0 ||
        Saturation != 0 || Kelvin != 5600 || Gain != 1.0;

    public FilterSettings Clone() => (FilterSettings)MemberwiseClone();
}

/// <summary>
/// 预览与成片共用的滤镜链。
/// 设计要点：所有预设都压成「3 张 256 色查找表 + 可选 3×3 通道矩阵」，
/// 一帧只需要查表（黑白类再乘一次矩阵），720p 大约 4~8ms，够 30fps。
/// </summary>
public static class FilterChain
{
    private sealed class Lut
    {
        public bool Diagonal = true;             // 单位矩阵：只查表
        public double M00, M01, M02, M10, M11, M12, M20, M21, M22;
        public byte[] R = new byte[256];
        public byte[] G = new byte[256];
        public byte[] B = new byte[256];
        public double Strength = 1.0;
    }

    private static Lut? _cache;
    private static string _cacheKey = "";

    public static FilterPreset[] Presets { get; } =
    {
        FilterPreset.None, FilterPreset.Mono, FilterPreset.MonoHard, FilterPreset.Film,
        FilterPreset.Cool, FilterPreset.Warm, FilterPreset.TealOrange, FilterPreset.Sakura,
        FilterPreset.Fade, FilterPreset.Neon, FilterPreset.Noir, FilterPreset.Infrared,
        FilterPreset.GoldenHour, FilterPreset.Dusk, FilterPreset.Autumn, FilterPreset.Bleach,
        FilterPreset.Olive, FilterPreset.Ice, FilterPreset.Steel, FilterPreset.Pastel,
        FilterPreset.Candy, FilterPreset.Velvet, FilterPreset.Sepia, FilterPreset.Pacific,
        FilterPreset.Cyber, FilterPreset.Mint,
    };

    public static string DisplayName(FilterPreset p) => p switch
    {
        FilterPreset.None => "原片",
        FilterPreset.Mono => "黑白",
        FilterPreset.MonoHard => "硬黑白",
        FilterPreset.Film => "胶片",
        FilterPreset.Cool => "冷调",
        FilterPreset.Warm => "暖调",
        FilterPreset.TealOrange => "青橙",
        FilterPreset.Sakura => "樱粉",
        FilterPreset.Fade => "褪色",
        FilterPreset.Neon => "霓虹",
        FilterPreset.Noir => "夜视",
        FilterPreset.Infrared => "红外",
        FilterPreset.GoldenHour => "金时",
        FilterPreset.Dusk => "暮色",
        FilterPreset.Autumn => "秋日",
        FilterPreset.Bleach => "漂白",
        FilterPreset.Olive => "橄榄",
        FilterPreset.Ice => "冰蓝",
        FilterPreset.Steel => "钢灰",
        FilterPreset.Pastel => "糖霜",
        FilterPreset.Candy => "糖果",
        FilterPreset.Velvet => "丝绒",
        FilterPreset.Sepia => "褐调",
        FilterPreset.Pacific => "青碧",
        FilterPreset.Cyber => "赛博",
        FilterPreset.Mint => "薄荷",
        _ => "原片"
    };

    public static string Name(FilterPreset p) => p switch
    {
        FilterPreset.None => UiText.L5("原片", "Neutral", "원본", "原片", "Оригинал"),
        FilterPreset.Mono => UiText.L5("黑白", "Mono", "흑백", "黑白", "Ч/Б"),
        FilterPreset.MonoHard => UiText.L5("硬黑白", "Mono HC", "하드 흑백", "硬黑白", "Контрастное Ч/Б"),
        FilterPreset.Film => UiText.L5("胶片", "Film", "필름", "膠片", "Плёнка"),
        FilterPreset.Cool => UiText.L5("冷调", "Cool", "쿨", "冷調", "Холодный"),
        FilterPreset.Warm => UiText.L5("暖调", "Warm", "웜", "暖調", "Тёплый"),
        FilterPreset.TealOrange => UiText.L5("青橙", "Teal / Orange", "틸·오렌지", "青橙", "Бирюза / оранж"),
        FilterPreset.Sakura => UiText.L5("樱粉", "Sakura", "사쿠라", "櫻粉", "Сакура"),
        FilterPreset.Fade => UiText.L5("褪色", "Fade", "페이드", "褪色", "Выцветший"),
        FilterPreset.Neon => UiText.L5("霓虹", "Neon", "네온", "霓虹", "Неон"),
        FilterPreset.Noir => UiText.L5("夜视", "Noir", "야간", "夜視", "Ночной"),
        FilterPreset.Infrared => UiText.L5("红外", "Infrared", "적외선", "紅外", "Инфракрасный"),
        FilterPreset.GoldenHour => UiText.L5("金时", "Golden Hour", "골든아워", "金時", "Золотой час"),
        FilterPreset.Dusk => UiText.L5("暮色", "Dusk", "황혼", "暮色", "Сумерки"),
        FilterPreset.Autumn => UiText.L5("秋日", "Autumn", "가을", "秋日", "Осень"),
        FilterPreset.Bleach => UiText.L5("漂白", "Bleach", "블리치", "漂白", "Отбеливание"),
        FilterPreset.Olive => UiText.L5("橄榄", "Olive", "올리브", "橄欖", "Олива"),
        FilterPreset.Ice => UiText.L5("冰蓝", "Ice", "아이스", "冰藍", "Лёд"),
        FilterPreset.Steel => UiText.L5("钢灰", "Steel", "스틸", "鋼灰", "Сталь"),
        FilterPreset.Pastel => UiText.L5("糖霜", "Pastel", "파스텔", "糖霜", "Пастель"),
        FilterPreset.Candy => UiText.L5("糖果", "Candy", "캔디", "糖果", "Конфета"),
        FilterPreset.Velvet => UiText.L5("丝绒", "Velvet", "벨벳", "絲絨", "Бархат"),
        FilterPreset.Sepia => UiText.L5("褐调", "Sepia", "세피아", "褐調", "Сепия"),
        FilterPreset.Pacific => UiText.L5("青碧", "Pacific", "퍼시픽", "青碧", "Пацифика"),
        FilterPreset.Cyber => UiText.L5("赛博", "Cyber", "사이버", "賽博", "Кибер"),
        FilterPreset.Mint => UiText.L5("薄荷", "Mint", "민트", "薄荷", "Мята"),
        _ => UiText.L5("原片", "Neutral", "원본", "原片", "Оригинал")
    };

    public static string EnglishName(FilterPreset p) => p switch
    {
        FilterPreset.None => "Neutral",
        FilterPreset.Mono => "Mono",
        FilterPreset.MonoHard => "Mono HC",
        FilterPreset.Film => "Film",
        FilterPreset.Cool => "Cool",
        FilterPreset.Warm => "Warm",
        FilterPreset.TealOrange => "Teal / Orange",
        FilterPreset.Sakura => "Sakura",
        FilterPreset.Fade => "Fade",
        FilterPreset.Neon => "Neon",
        FilterPreset.Noir => "Noir",
        FilterPreset.Infrared => "Infrared",
        FilterPreset.GoldenHour => "Golden Hour",
        FilterPreset.Dusk => "Dusk",
        FilterPreset.Autumn => "Autumn",
        FilterPreset.Bleach => "Bleach",
        FilterPreset.Olive => "Olive",
        FilterPreset.Ice => "Ice",
        FilterPreset.Steel => "Steel",
        FilterPreset.Pastel => "Pastel",
        FilterPreset.Candy => "Candy",
        FilterPreset.Velvet => "Velvet",
        FilterPreset.Sepia => "Sepia",
        FilterPreset.Pacific => "Pacific",
        FilterPreset.Cyber => "Cyber",
        FilterPreset.Mint => "Mint",
        _ => "Neutral"
    };

    /// <summary>把结果写进 dst（BGRA，stride = w*4）。dst 为空或尺寸不符时新建。</summary>
    public static byte[] Apply(byte[] src, int w, int h, int stride, byte[]? dst, FilterSettings st)
    {
        int need = w * h * 4;
        if (dst == null || dst.Length != need) dst = new byte[need];
        if (src.Length < need) return dst;

        var lut = GetLut(st);

        if (lut.Diagonal)
        {
            byte[] rl = lut.R, gl = lut.G, bl = lut.B;
            double s = lut.Strength, inv = 1.0 - s;
            for (int y = 0; y < h; y++)
            {
                int row = y * stride;
                int outRow = y * w * 4;
                for (int x = 0; x < w; x++)
                {
                    int i = row + x * 4;
                    int o = outRow + x * 4;
                    byte b = src[i], g = src[i + 1], r = src[i + 2];
                    dst[o] = s >= 1.0 ? bl[b] : (byte)(b * inv + bl[b] * s);
                    dst[o + 1] = s >= 1.0 ? gl[g] : (byte)(g * inv + gl[g] * s);
                    dst[o + 2] = s >= 1.0 ? rl[r] : (byte)(r * inv + rl[r] * s);
                    dst[o + 3] = 255;
                }
            }
            return dst;
        }

        // 矩阵路径：黑白 / 夜视 / 红外
        double m00 = lut.M00, m01 = lut.M01, m02 = lut.M02;
        double m10 = lut.M10, m11 = lut.M11, m12 = lut.M12;
        double m20 = lut.M20, m21 = lut.M21, m22 = lut.M22;
        byte[] R2 = lut.R, G2 = lut.G, B2 = lut.B;
        double st2 = lut.Strength, iv2 = 1.0 - st2;

        for (int y = 0; y < h; y++)
        {
            int row = y * stride;
            int outRow = y * w * 4;
            for (int x = 0; x < w; x++)
            {
                int i = row + x * 4;
                int o = outRow + x * 4;
                byte b0 = src[i], g0 = src[i + 1], r0 = src[i + 2];

                int rr = (int)(m00 * r0 + m01 * g0 + m02 * b0);
                int gg = (int)(m10 * r0 + m11 * g0 + m12 * b0);
                int bb = (int)(m20 * r0 + m21 * g0 + m22 * b0);
                if (rr < 0) rr = 0; else if (rr > 255) rr = 255;
                if (gg < 0) gg = 0; else if (gg > 255) gg = 255;
                if (bb < 0) bb = 0; else if (bb > 255) bb = 255;

                byte fr = R2[rr], fg = G2[gg], fb = B2[bb];
                dst[o] = (byte)(b0 * iv2 + fb * st2);
                dst[o + 1] = (byte)(g0 * iv2 + fg * st2);
                dst[o + 2] = (byte)(r0 * iv2 + fr * st2);
                dst[o + 3] = 255;
            }
        }
        return dst;
    }

    private static Lut GetLut(FilterSettings st)
    {
        string key = $"{st.Preset}|{st.Strength:0.00}|{st.Exposure:0.00}|{st.Contrast:0.00}|{st.Saturation:0.00}|{st.Kelvin}|{st.Gain:0.00}";
        if (_cache != null && key == _cacheKey) return _cache;

        var lut = new Lut { Strength = Math.Clamp(st.Strength, 0, 1) };

        // 基础调色：EV 增益 → 对比 → 饱和度 → 色温，全部折进每通道曲线里
        double gain = Math.Pow(2, st.Exposure) * Math.Clamp(st.Gain, 1, 8);
        double contrast = 1 + Math.Clamp(st.Contrast, -1, 1) * 0.9;
        double sat = 1 + Math.Clamp(st.Saturation, -1, 1) * 0.9;
        double kelvin = Math.Clamp(st.Kelvin, 2500, 9000);
        double warm = (5600 - kelvin) / 3100.0;          // <0 偏冷，>0 偏暖

        for (int i = 0; i < 256; i++)
        {
            double v = i;
            v = 128 + (v - 128) * contrast;
            v = 128 + (v - 128) * sat;
            v *= gain;
            v = Math.Clamp(v, 0, 255);

            double r = v + warm * 26 * (v / 255.0);
            double b = v - warm * 26 * (v / 255.0);

            PresetCurve(st.Preset, ref r, ref v, ref b, i);

            lut.R[i] = Clamp255(r);
            lut.G[i] = Clamp255(v);
            lut.B[i] = Clamp255(b);
        }

        switch (st.Preset)
        {
            case FilterPreset.Mono:
                SetMatrix(lut, 0.2126, 0.7152, 0.0722);
                break;
            case FilterPreset.MonoHard:
                SetMatrix(lut, 0.2126, 0.7152, 0.0722);
                SCurve(lut.R, 2.2); SCurve(lut.G, 2.2); SCurve(lut.B, 2.2);
                break;
            case FilterPreset.Noir:
                SetMatrix(lut, 0.10, 0.86, 0.04);
                Shade(lut.R, 1.06, 0, 12); Shade(lut.G, 1.12, 0, 18); Shade(lut.B, 1.04, 0, 10);
                break;
            case FilterPreset.Bleach:
                // 漂白：去饱和到 45%，再压一次 S 曲线做“过曝胶片”
                SetMatrix(lut,
                    0.45 * 0.2126 + 0.55, 0.45 * 0.7152, 0.45 * 0.0722,
                    0.45 * 0.2126, 0.45 * 0.7152 + 0.55, 0.45 * 0.0722,
                    0.45 * 0.2126, 0.45 * 0.7152, 0.45 * 0.0722 + 0.55);
                SCurve(lut.R, 1.55); SCurve(lut.G, 1.55); SCurve(lut.B, 1.55);
                break;

            case FilterPreset.Steel:
                // 钢灰：70% 去饱和 + 冷压
                SetMatrix(lut,
                    0.70 * 0.2126 + 0.30, 0.70 * 0.7152, 0.70 * 0.0722,
                    0.70 * 0.2126, 0.70 * 0.7152 + 0.30, 0.70 * 0.0722,
                    0.70 * 0.2126, 0.70 * 0.7152, 0.70 * 0.0722 + 0.30);
                Shade(lut.R, 0.96, 2, 6); Shade(lut.G, 1.0, 4, 4); Shade(lut.B, 1.06, 6, 2);
                break;

            case FilterPreset.Sepia:
                SetMatrix(lut,
                    0.393, 0.769, 0.189,
                    0.349, 0.686, 0.168,
                    0.272, 0.534, 0.131);
                Shade(lut.R, 1.02, 6, 4); Shade(lut.G, 1.0, 2, 6); Shade(lut.B, 0.96, 0, 8);
                break;

            case FilterPreset.Infrared:
                // R ← 蓝通道（红外伪彩），G 保留少量绿，B ← 红通道
                SetMatrix(lut, 0.02, 0.10, 1.06,
                               0.10, 0.88, 0.02,
                               1.10, 0.02, 0.00);
                break;
        }

        _cache = lut;
        _cacheKey = key;
        return lut;
    }

    private static void SetMatrix(Lut lut, double a, double b, double c)
    {
        lut.Diagonal = false;
        lut.M00 = a; lut.M01 = b; lut.M02 = c;
        lut.M10 = a; lut.M11 = b; lut.M12 = c;
        lut.M20 = a; lut.M21 = b; lut.M22 = c;
    }

    private static void SetMatrix(Lut lut, double a, double b, double c,
                                          double d, double e, double f,
                                          double g, double h, double i)
    {
        lut.Diagonal = false;
        lut.M00 = a; lut.M01 = b; lut.M02 = c;
        lut.M10 = d; lut.M11 = e; lut.M12 = f;
        lut.M20 = g; lut.M21 = h; lut.M22 = i;
    }

    private static byte Clamp255(double v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : Math.Round(v));

    private static void SCurve(byte[] tbl, double k)
    {
        for (int i = 0; i < 256; i++)
        {
            double v = i / 255.0;
            double s = 0.5 + (v - 0.5) * k;
            s = Math.Clamp(s, 0, 1);
            s = s * s * (3 - 2 * s);                     // smoothstep，避免断阶
            tbl[i] = Clamp255(s * 255);
        }
    }

    private static void Shade(byte[] tbl, double mul, double offset, double gammaK)
    {
        for (int i = 0; i < 256; i++)
        {
            double v = Math.Pow(i / 255.0, 1 + gammaK / 100.0) * 255 * mul + offset;
            tbl[i] = Clamp255(v);
        }
    }

    /// <summary>各预设的通道曲线：按亮度分段做分离调色，模拟真实滤镜的性格。</summary>
    private static void PresetCurve(FilterPreset p, ref double r, ref double g, ref double b, int i)
    {
        double t = i / 255.0;
        switch (p)
        {
            case FilterPreset.Film:
                // 青影 + 暖高光 + 提黑位（褪色感）
                r += 22 * t + 10;
                g += 8 - 12 * (1 - t);
                b += 28 * (1 - t) + 10;
                Lift(ref r, 20); Lift(ref g, 16); Lift(ref b, 22);
                break;

            case FilterPreset.Cool:
                r -= 20 * (0.4 + 0.6 * t);
                g += 4 * t;
                b += 30 * (0.5 + 0.5 * t);
                break;

            case FilterPreset.Warm:
                r += 32 * (0.4 + 0.6 * t);
                g += 10 * t;
                b -= 26 * (0.4 + 0.6 * t);
                break;

            case FilterPreset.TealOrange:
                if (t < 0.5)
                {
                    double k = (0.5 - t) * 2;
                    r -= 30 * k; g += 16 * k; b += 52 * k;      // 阴影压向青
                }
                else
                {
                    double k = (t - 0.5) * 2;
                    r += 58 * k; g += 22 * k; b -= 34 * k;      // 高光压向橙
                }
                break;

            case FilterPreset.Sakura:
                r += 26 * (0.35 + 0.65 * t);
                g -= 8 * (0.2 + 0.5 * t);
                b += 18 * (0.4 + 0.4 * t);
                Lift(ref r, 10); Lift(ref b, 14);
                break;

            case FilterPreset.Fade:
                Lift(ref r, 30); Lift(ref g, 28); Lift(ref b, 32);
                r = 128 + (r - 128) * 0.86;
                g = 128 + (g - 128) * 0.84;
                b = 128 + (b - 128) * 0.88;
                break;

            case FilterPreset.Neon:
                r = 128 + (r - 128) * 1.55 + 14;
                g = 128 + (g - 128) * 1.3 - 10;
                b = 128 + (b - 128) * 1.75 + 24;
                break;

            case FilterPreset.GoldenHour:
                // 金时：高光吃金、阴影留一点青
                r += 34 * t + 8;
                g += 18 * t + 2;
                b -= 16 * t + 4;
                Lift(ref r, 12); Lift(ref g, 8);
                break;

            case FilterPreset.Dusk:
                // 暮色：阴影紫、高光暖橙
                if (t < 0.5)
                {
                    double k = (0.5 - t) * 2;
                    r -= 4 * k; g -= 12 * k; b += 30 * k;
                }
                else
                {
                    double k = (t - 0.5) * 2;
                    r += 40 * k; g += 12 * k; b -= 6 * k;
                }
                break;

            case FilterPreset.Autumn:
                r += 26 * (0.5 + 0.5 * t);
                g += 7 * t;
                b -= 24 * (0.4 + 0.6 * t);
                Lift(ref r, 8);
                break;

            case FilterPreset.Olive:
                r += 14 * (0.5 + 0.5 * t);
                g += 12 * (0.4 + 0.6 * t);
                b -= 22 * (0.5 + 0.5 * t);
                Lift(ref g, 8);
                break;

            case FilterPreset.Ice:
                r -= 22 * (0.5 + 0.5 * t);
                g += 8 * t;
                b += 34 * (0.4 + 0.6 * t);
                Lift(ref b, 14); Lift(ref g, 6);
                break;

            case FilterPreset.Pastel:
                // 糖霜：低对比、整体提亮、轻微偏粉
                r = 128 + (r - 128) * 0.82 + 18;
                g = 128 + (g - 128) * 0.82 + 12;
                b = 128 + (b - 128) * 0.86 + 20;
                Lift(ref r, 18); Lift(ref b, 16);
                break;

            case FilterPreset.Candy:
                r = 128 + (r - 128) * 1.35 + 16;
                g = 128 + (g - 128) * 1.12 + 6;
                b = 128 + (b - 128) * 1.45 + 18;
                break;

            case FilterPreset.Velvet:
                r += 18 * t + 8;
                g -= 14 * (0.4 + 0.6 * t);
                b += 28 * (0.5 + 0.5 * t);
                Lift(ref b, 10);
                break;

            case FilterPreset.Pacific:
                // 青碧：阴影青绿、高光略暖
                r -= 26 * (0.6 + 0.4 * t);
                g += 16 * (0.4 + 0.6 * t);
                b += 18 * (0.5 + 0.5 * t);
                Lift(ref g, 10);
                break;

            case FilterPreset.Cyber:
                if (t < 0.5)
                {
                    double k = (0.5 - t) * 2;
                    r -= 8 * k; g += 2 * k; b += 42 * k;
                }
                else
                {
                    double k = (t - 0.5) * 2;
                    r += 46 * k; g += 6 * k; b += 26 * k;
                }
                break;

            case FilterPreset.Mint:
                r -= 16 * (0.4 + 0.6 * t);
                g += 24 * (0.5 + 0.5 * t);
                b += 10 * (0.4 + 0.6 * t);
                Lift(ref g, 14); Lift(ref b, 8);
                break;

            default:
                break;
        }
    }

    private static void Lift(ref double v, double amount)
    {
        // 把黑位抬高：v' = v + amount * (1 - v/255)
        v += amount * (1 - v / 255.0);
    }
}
