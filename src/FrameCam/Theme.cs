using System.Windows;
using System.Windows.Media;

namespace FrameCam;

/// <summary>应用配色：哑光专业黑 / 浅色两套，切换时只换资源字典里的画刷，控件全部走 DynamicResource。</summary>
public static class Theme
{
    public static bool Light { get; private set; }

    public static event Action? Changed;

    public static readonly Color AccentDark = Color.FromRgb(0x6E, 0x8B, 0xFF);
    public static readonly Color AccentLight = Color.FromRgb(0x3D, 0x5B, 0xE8);

    public static Color Accent => Light ? AccentLight : AccentDark;

    public static void Apply(bool light)
    {
        Light = light;
        var r = Application.Current.Resources;

        if (light)
        {
            r["BgBrush"] = New(0xF3, 0xF4, 0xF8);
            r["StageBrush"] = New(0xE8, 0xEA, 0xF0);
            r["PanelBrush"] = Solid(0xFC, 0xFC, 0xFE, 0.92);
            r["PanelAltBrush"] = Solid(0xF4, 0xF5, 0xF9, 0.95);
            r["ChipBrush"] = Solid(0xEA, 0xEC, 0xF3, 0.90);
            r["LineBrush"] = Solid(0x1A, 0x1B, 0x22, 0.10);
            r["TextBrush"] = New(0x16, 0x17, 0x1C);
            r["DimBrush"] = New(0x6A, 0x6C, 0x78);
            r["AccentBrush"] = New(0x3D, 0x5B, 0xE8);
            r["AccentSoftBrush"] = Solid(0x3D, 0x5B, 0xE8, 0.14);
            r["WarnBrush"] = New(0xE0, 0x3A, 0x4E);
            r["GlassTopBrush"] = Solid(0xFF, 0xFF, 0xFF, 0.55);
            r["ShadowBrush"] = Solid(0x10, 0x12, 0x18, 0.16);
        }
        else
        {
            r["BgBrush"] = New(0x08, 0x08, 0x0A);
            r["StageBrush"] = New(0x00, 0x00, 0x00);
            r["PanelBrush"] = Solid(0x14, 0x14, 0x19, 0.86);
            r["PanelAltBrush"] = Solid(0x1C, 0x1C, 0x23, 0.92);
            r["ChipBrush"] = Solid(0x22, 0x22, 0x2B, 0.90);
            r["LineBrush"] = Solid(0xFF, 0xFF, 0xFF, 0.09);
            r["TextBrush"] = New(0xF2, 0xF2, 0xF7);
            r["DimBrush"] = New(0x8C, 0x8E, 0x9C);
            r["AccentBrush"] = New(0x6E, 0x8B, 0xFF);
            r["AccentSoftBrush"] = Solid(0x6E, 0x8B, 0xFF, 0.16);
            r["WarnBrush"] = New(0xFF, 0x47, 0x57);
            r["GlassTopBrush"] = Solid(0xFF, 0xFF, 0xFF, 0.06);
            r["ShadowBrush"] = Solid(0x00, 0x00, 0x00, 0.45);
        }

        Changed?.Invoke();
    }

    private static SolidColorBrush New(byte r, byte g, byte b) => new(Color.FromRgb(r, g, b));

    private static SolidColorBrush Solid(byte r, byte g, byte b, double alpha)
    {
        var brush = new SolidColorBrush(Color.FromArgb((byte)Math.Round(alpha * 255), r, g, b));
        brush.Freeze();
        return brush;
    }
}
