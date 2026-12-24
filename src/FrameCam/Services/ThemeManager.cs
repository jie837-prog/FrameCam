using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FrameCam.Services;

/// <summary>
/// 主题：把整棵界面树里的「深色底 / 亮色字」按亮度映射成浅色，再一键还原。
/// 强调色（饱和度高的紫、橙）保留；预览画面、遮罩层冻结不动。每个根元素各存一份快照。
/// </summary>
public static class ThemeManager
{
    public static bool IsLight { get; private set; }

    private sealed class Snap
    {
        public DependencyObject O = null!;
        public DependencyProperty P = null!;
        public Brush? B;
    }

    private static readonly Dictionary<FrameworkElement, List<Snap>> Roots = new();

    private static readonly HashSet<string> Frozen = new()
    {
        "PreviewImage", "PreviewImageA", "PreviewImageB",
        "OverlayImage", "FlashLayer", "GlowCanvas", "CursorGlow",
    };

    /// <summary>在界面还没被任何主题逻辑改色之前调用，记录「深色基线」。</summary>
    public static void Capture(FrameworkElement root)
    {
        if (Roots.ContainsKey(root)) return;
        var snaps = new List<Snap>();
        Walk(root, snaps);
        Roots[root] = snaps;
    }

    /// <summary>深色模式下把还亮着的表面打到日志里，便于定位“白边”。</summary>
    public static void DumpLightSurfaces(FrameworkElement root)
    {
        var found = new List<string>();
        Probe(root, found, 0);
        App.Log("[theme] 深色下仍偏亮的表面: " + (found.Count == 0 ? "无" : string.Join(", ", found)));
    }

    private static void Probe(DependencyObject o, List<string> found, int depth)
    {
        if (depth > 14) return;
        if (o is FrameworkElement fe)
        {
            Brush? b =
                fe is Border bd ? bd.Background :
                fe is Panel pa ? pa.Background :
                fe is Control c ? c.Background : null;
            if (b is SolidColorBrush sb && sb.Color.A > 0x50)
            {
                double lum = (0.299 * sb.Color.R + 0.587 * sb.Color.G + 0.114 * sb.Color.B) / 255.0;
                if (lum > 0.82)
                {
                    string name = string.IsNullOrEmpty(fe.Name)
                        ? fe.GetType().Name + "(anon)"
                        : fe.GetType().Name + "#" + fe.Name;
                    found.Add(name + "=" + sb.Color.ToString());
                }
            }
        }
        foreach (var child in LogicalTreeHelper.GetChildren(o))
            if (child is DependencyObject d && !ReferenceEquals(d, o))
                Probe(d, found, depth + 1);
    }

    public static void Apply(FrameworkElement root, bool light)
    {
        if (!Roots.TryGetValue(root, out var snaps))
        {
            snaps = new List<Snap>();
            Walk(root, snaps);
            Roots[root] = snaps;
        }

        IsLight = light;
        foreach (var s in snaps)
        {
            if (s.B == null) continue;
            if (!light) { Set(s.O, s.P, s.B); continue; }
            if (s.B is not SolidColorBrush sb) continue;   // 渐变交给 XAML 自己
            var isText = s.P == TextBlock.ForegroundProperty || s.P == Control.ForegroundProperty;
            Set(s.O, s.P, new SolidColorBrush(Map(sb.Color, isText, s.P)));
        }
    }

    private static Color Map(Color c, bool isText, DependencyProperty p)
    {
        if (c.A < 10) return c;
        double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
        double max = Math.Max(c.R, Math.Max(c.G, c.B));
        double min = Math.Min(c.R, Math.Min(c.G, c.B));
        double sat = max <= 1 ? 0 : (max - min) / max;

        if (sat > 0.22) return c;    // 强调色保留

        bool isBorder = p == Border.BorderBrushProperty || p == Shape.StrokeProperty
                        || p == Control.BorderBrushProperty;

        if (isText)
            return lum > 0.60 ? Color.FromArgb(c.A, 0x1A, 0x1A, 0x22) : c;

        if (isBorder)
            return lum > 0.72 ? Color.FromArgb((byte)Math.Min((int)c.A, 0x30), 0x14, 0x14, 0x1C) : c;

        if (lum < 0.05) return Color.FromArgb(c.A, 0xFF, 0xFF, 0xFF);
        if (lum < 0.30) return Color.FromArgb(c.A, 0xF2, 0xF2, 0xF6);
        if (lum > 0.85 && c.A < 0x70) return Color.FromArgb(c.A, 0x10, 0x10, 0x18);
        return c;
    }

    private static void Set(DependencyObject o, DependencyProperty p, Brush? b)
    {
        switch (o)
        {
            case TextBlock t when p == TextBlock.ForegroundProperty: t.Foreground = b; break;
            case Control c when p == Control.ForegroundProperty: c.Foreground = b; break;
            case Control c when p == Control.BackgroundProperty: c.Background = b; break;
            case Control c when p == Control.BorderBrushProperty: c.BorderBrush = b; break;
            case Border bd when p == Border.BackgroundProperty: bd.Background = b; break;
            case Border bd when p == Border.BorderBrushProperty: bd.BorderBrush = b; break;
            case Panel pa when p == Panel.BackgroundProperty: pa.Background = b; break;
            case Shape sh when p == Shape.FillProperty: sh.Fill = b; break;
            case Shape sh when p == Shape.StrokeProperty: sh.Stroke = b; break;
        }
    }

    private static void Walk(DependencyObject o, List<Snap> snaps)
    {
        if (o is FrameworkElement fe && !Frozen.Contains(fe.Name))
        {
            switch (o)
            {
                case TextBlock t: Add(snaps, o, TextBlock.ForegroundProperty, t.Foreground); break;
                case Control c:
                    Add(snaps, o, Control.ForegroundProperty, c.Foreground);
                    Add(snaps, o, Control.BackgroundProperty, c.Background);
                    Add(snaps, o, Control.BorderBrushProperty, c.BorderBrush);
                    break;
                case Border bd:
                    Add(snaps, o, Border.BackgroundProperty, bd.Background);
                    Add(snaps, o, Border.BorderBrushProperty, bd.BorderBrush);
                    break;
                case Panel pa:
                    Add(snaps, o, Panel.BackgroundProperty, pa.Background);
                    break;
                case Shape sh:
                    Add(snaps, o, Shape.FillProperty, sh.Fill);
                    Add(snaps, o, Shape.StrokeProperty, sh.Stroke);
                    break;
            }
        }

        foreach (var child in LogicalTreeHelper.GetChildren(o))
            if (child is DependencyObject d && !ReferenceEquals(d, o))
                Walk(d, snaps);
    }

    private static void Add(List<Snap> snaps, DependencyObject o, DependencyProperty p, Brush? b)
    {
        if (b == null) return;
        foreach (var s in snaps)
            if (ReferenceEquals(s.O, o) && s.P == p) return;
        snaps.Add(new Snap { O = o, P = p, B = b });
    }

    /// <summary>Windows「应用使用浅色主题」开关。</summary>
    public static bool SystemPrefersLight()
    {
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return k?.GetValue("AppsUseLightTheme") is int i && i != 0;
        }
        catch { return false; }
    }

    /// <summary>选中态配色：果冻紫 / 白色经典 / 深色经典，随主题反相。</summary>
    public static (Color bg, Color fg, Color accent) Accent(bool light, string style)
    {
        if (style == "white")
        {
            return light
                ? (Color.FromRgb(0x16, 0x16, 0x1A), Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0x1A, 0x1A, 0x22))
                : (Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0x16, 0x16, 0x1A), Color.FromRgb(0xF2, 0xF2, 0xF7));
        }
        if (style == "dark")
        {
            return light
                ? (Color.FromRgb(0x16, 0x16, 0x1A), Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0x16, 0x16, 0x1A))
                : (Color.FromRgb(0x2C, 0x2C, 0x36), Color.FromRgb(0xFF, 0xFF, 0xFF), Color.FromRgb(0x45, 0x45, 0x52));
        }
        return (Color.FromRgb(0x5B, 0x4B, 0xFF), Color.FromRgb(0xFF, 0xFF, 0xFF),
                light ? Color.FromRgb(0x6A, 0x58, 0xFF) : Color.FromRgb(0x8B, 0x7C, 0xFF));
    }
}
