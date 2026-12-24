using System.IO;
using System.Text.Json;

namespace FrameCam.Services;

/// <summary>本地配置：存 %LOCALAPPDATA%\FrameCam\settings.json。</summary>
public sealed class AppSettings
{
    /// <summary>主题：dark / light / system。LightTheme 为最终生效值。</summary>
    public string ThemeMode { get; set; } = "dark";
    public bool LightTheme { get; set; }

    /// <summary>快门键质感：jelly 果冻紫 / white 白色经典 / dark 深色经典。</summary>
    public string ShutterStyle { get; set; } = "jelly";

    /// <summary>双摄录像：true 左右合并成一个视频，false 两路分别出片。</summary>
    public bool DualCombine { get; set; } = true;

    /// <summary>界面语言：zh / en / ko / zh-Hant / ru。</summary>
    public string Language { get; set; } = "zh";

    /// <summary>关闭主窗时隐藏到托盘继续运行（右键托盘可拍照/设置/退出）。</summary>
    public bool MinimizeToTray { get; set; } = true;

    /// <summary>点击预览画面触发区域对焦。</summary>
    public bool ClickFocus { get; set; } = true;

    public string SaveFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "FrameCam");

    public string FileNamePattern { get; set; } = "FRAMECAM_{yyyyMMdd}_{hhmmss}";
    public string StillFormat { get; set; } = "JPG";      // JPG / PNG / RAW
    public string PixelTier { get; set; } = "FULL";       // FULL / HALF / QUARTER
    /// <summary>画面比例：1:1 / 3:2 / 2:3 / 4:3 / 3:4 / 9:16 / 16:9 / 9:21 / 21:9。</summary>
    public string AspectRatio { get; set; } = "16:9";

    /// <summary>快捷键（动作 → 组合键字符串，形如 Ctrl+Enter）。</summary>
    public Dictionary<string, string> Shortcuts { get; set; } = new()
    {
        ["shot"] = "Ctrl+Enter",
        ["video"] = "Ctrl+2",
        ["photo"] = "Ctrl+1",
        ["dual"] = "Ctrl+3",
        ["filterUp"] = "Ctrl+Up",
        ["filterDown"] = "Ctrl+Down",
        ["zoomIn"] = "Ctrl+=",
        ["zoomOut"] = "Ctrl+-",
        ["mirror"] = "Ctrl+M",
    };
    public bool ShutterSound { get; set; } = true;
    public bool Mirror { get; set; }
    public bool Denoise { get; set; }

    public string VideoCodec { get; set; } = "H264";      // H264 / HEVC
    public int VideoBitrateMbps { get; set; } = 24;
    public string VideoQuality { get; set; } = "HIGH";    // HIGH / MEDIUM / LOW

    public string GridMode { get; set; } = "THIRD";       // NONE / THIRD / NINE
    public bool LevelOn { get; set; } = true;
    public bool HistogramOn { get; set; } = false;
    public bool ZebraOn { get; set; }
    public int ZebraThreshold { get; set; } = 245;
    public bool PeakingOn { get; set; }
    public bool FalseColorOn { get; set; }

    public string? LutPath { get; set; }

    // 滤镜链
    public string FilterPreset { get; set; } = "None";
    public double FilterStrength { get; set; } = 0.8;
    public double FilterExposure { get; set; } = 0;
    public double FilterContrast { get; set; } = 0;
    public double FilterSaturation { get; set; } = 0;
    public int FilterKelvin { get; set; } = 5600;
    public double FilterGain { get; set; } = 1.0;

    /// <summary>旧版默认强度为 100%，首次升级时自动改成用户要求的 80%。</summary>
    public bool StrengthDefaultMigrated { get; set; }

    public string LastDeviceId { get; set; } = "";
    public string LastDeviceName { get; set; } = "";
    public string LastFormatKey { get; set; } = "";

    // ── 持久化 ─────────────────────────────────────────────────────────────

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FrameCam", "settings.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var json = File.ReadAllText(SettingsPath);
                var s = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts);
                if (s != null)
                {
                    // 旧配置里强度默认是 1.0；升级后统一落到 80%，但只迁移一次。
                    if (!s.StrengthDefaultMigrated && s.FilterStrength >= 0.999)
                        s.FilterStrength = 0.8;
                    s.StrengthDefaultMigrated = true;
                    return s;
                }
            }
        }
        catch { }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch { }
    }

    /// <summary>把 "16:9" 之类解析成数值比，解析失败回落到 16:9。</summary>
    public static double AspectOf(string ratio)
    {
        if (string.IsNullOrWhiteSpace(ratio)) return 16.0 / 9.0;
        var parts = ratio.Split(':');
        if (parts.Length == 2 &&
            double.TryParse(parts[0], out var w) && double.TryParse(parts[1], out var h) && h > 0)
            return w / h;
        return 16.0 / 9.0;
    }

    public string BuildStillPath(string ext, string suffix = "")
    {
        Directory.CreateDirectory(SaveFolder);
        string name = FileNamePattern
            .Replace("{yyyyMMdd}", DateTime.Now.ToString("yyyyMMdd"))
            .Replace("{hhmmss}", DateTime.Now.ToString("hhmmss"))
            .Replace("{ms}", DateTime.Now.ToString("fff"));
        if (name == FileNamePattern)
        {
            name = $"FRAMECAM_{DateTime.Now:yyyyMMdd}_{DateTime.Now:hhmmssfff}";
        }
        return Path.Combine(SaveFolder, name + suffix + "." + ext.TrimStart('.'));
    }

    public string BuildVideoPath(string suffix = "")
    {
        Directory.CreateDirectory(SaveFolder);
        return Path.Combine(SaveFolder, $"FRAMECAM_{DateTime.Now:yyyyMMdd}_{DateTime.Now:hhmmss}{suffix}.mp4");
    }
}
