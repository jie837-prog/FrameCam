using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FrameCam;

public partial class App : Application
{
    private static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FrameCam", "log.txt");

    public static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}\r\n");
        }
        catch { }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            Log("UI 线程异常: " + args.Exception);
            MessageBox.Show("Frame Cam 遇到一个错误：\n\n" + args.Exception.Message + "\n\n日志：" + LogPath,
                "Frame Cam", MessageBoxButton.OK, MessageBoxImage.Warning);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            Log("未处理异常: " + args.ExceptionObject);
        };

        Log("启动，参数: " + string.Join(" ", e.Args));

        Theme.Apply(false);

        if (e.Args.Length >= 2 && e.Args[0] == "--theme-cycle")
        {
            _ = RunThemeCycleAsync(e.Args[1]);
            return;
        }

        if (e.Args.Length >= 2 && (e.Args[0] == "--shot" || e.Args[0] == "-s"))
        {
            _ = RunShotAsync(e.Args[1]);
            return;
        }

        if (e.Args.Length >= 2 && e.Args[0] == "--shot-settings")
        {
            int page = e.Args.Length >= 3 ? int.TryParse(e.Args[2], out var n) ? n : 0 : 0;
            string? lang = e.Args.Length >= 4 ? e.Args[3] : null;
            _ = RunSettingsShotAsync(e.Args[1], page, lang);
            return;
        }

        // 普通启动：必须走非自动化模式，否则托盘常驻与关闭隐藏都会失效
        var win = new MainWindow(false);
        win.Show();
    }

    private async Task RunSettingsShotAsync(string outputPath, int page, string? langCode)
    {
        MainWindow? main = null;
        SettingsWindow? settings = null;
        try
        {
            main = new MainWindow(true);
            main.Show();
            await Task.Delay(2200);
            settings = main.CreateSettingsForAutomation(page, langCode);
            await Task.Delay(900);
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
            Capture(settings, outputPath);
            Log("设置页截图已保存: " + outputPath);
        }
        catch (Exception ex)
        {
            Log("设置页截图失败: " + ex);
        }
        finally
        {
            try { settings?.Close(); } catch { }
            try { main?.CloseForAutomation(); } catch { }
            Shutdown();
        }
    }

    private static void Capture(FrameworkElement element, string outputPath)
    {
        var width = (int)Math.Max(1, element.ActualWidth);
        var height = (int)Math.Max(1, element.ActualHeight);
        var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rtb));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        using var fs = File.Create(outputPath);
        encoder.Save(fs);
    }

    private async Task RunThemeCycleAsync(string outputPath)
    {
        var win = new MainWindow(true);
        win.Show();
        await Task.Delay(2500);
        try { await win.ThemeCycleShotAsync(outputPath); }
        catch (Exception ex) { Log("主题自测失败: " + ex); }
        finally { win.CloseForAutomation(); Shutdown(); }
    }

    /// <summary>--shot &lt;png路径&gt;：启动后截图，用于自动化验证界面。</summary>
    private async Task RunShotAsync(string outputPath)
    {
        try
        {
            var win = new MainWindow(true);
            win.Show();

            // 等摄像头连接 + 首帧上屏
            await Task.Delay(4500);
            await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ContextIdle);
            await Task.Delay(600);

            var width = (int)Math.Max(1, win.ActualWidth);
            var height = (int)Math.Max(1, win.ActualHeight);
            var rtb = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(win);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
            using (var fs = File.Create(outputPath))
            {
                encoder.Save(fs);
            }

            Log("截图已保存: " + outputPath);
            win.CloseForAutomation();
        }
        catch (Exception ex)
        {
            Log("截图模式失败: " + ex);
            MessageBox.Show("截图失败: " + ex.Message, "Frame Cam");
        }
        finally
        {
            Shutdown();
        }
    }
}

