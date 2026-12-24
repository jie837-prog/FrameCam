using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FrameCam.Services;

namespace FrameCam;

public partial class SettingsWindow : Window
{
    public const string SiteUrl = "https://4m2x6h2yhmrpr.doubao.link/app/app_17ec9jcbwrg";
    public const string RepoUrl = "https://github.com/jie837-prog";

    private readonly AppSettings _settings;
    private readonly CameraService? _cam;
    private IReadOnlyList<CameraDeviceInfo> _devices = new List<CameraDeviceInfo>();
    private string? _captureAction;
    private int _page;

    public event Action<UiLang>? LanguageChanged;

    public SettingsWindow(AppSettings settings, CameraService? cam = null)
    {
        InitializeComponent();
        ThemeManager.Capture(Shell);
        PreviewKeyDown += ShortcutCapture_Key;
        _settings = settings;
        _cam = cam;

        var ver = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        string vs = $"v{ver.Major}.{ver.Minor}.{ver.Build}";
        VerValue.Text = vs;
        VerMini.Text = vs;

        FolderInput.Text = _settings.SaveFolder;
        SoundToggle.IsChecked = _settings.ShutterSound;
        GridToggle.IsChecked = _settings.GridMode != "NONE";
        LevelToggle.IsChecked = _settings.LevelOn;
        HistoToggle.IsChecked = _settings.HistogramOn;
        DenoiseToggle.IsChecked = _settings.Denoise;
        TrayToggle.IsChecked = _settings.MinimizeToTray;
        ClickFocusToggle.IsChecked = _settings.ClickFocus;

        UiText.Set(UiText.FromCode(_settings.Language));
        RefreshShortcutLabels();
        ApplyLang();
        ApplyThemeNow();
        SetPage(0);

        Loaded += async (_, _) =>
        {
            ApplyCapabilities();
            await ReloadDevicesAsync();
        };
    }

    /// <summary>自动化截图用：切页与语言，只在内存中生效。</summary>
    public void AutomationPrepare(int page, string? langCode)
    {
        if (!string.IsNullOrWhiteSpace(langCode))
            UiText.Set(UiText.FromCode(langCode));
        SetPage(page);
        ApplyLang();
        RefreshChips();
        ApplyCapabilities();
    }

    public static string VersionString()
    {
        var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
        return $"{v.Major}.{v.Minor}.{v.Build}";
    }

    private static string T(string zh, string en, string ko) => UiText.Current switch
    {
        UiLang.En => en,
        UiLang.Ko => ko,
        UiLang.ZhHant => UiText.Hant(zh),
        UiLang.Ru => RuText(zh, en),
        _ => zh,
    };

    private static readonly Dictionary<string, string> RuMap = new()
    {
        ["设置"] = "Настройки",
        ["极帧相机 · Frame Cam"] = "Frame Cam · настольная камера",
        ["通用"] = "Общие",
        ["外观"] = "Внешний вид",
        ["语言"] = "Язык",
        ["功能"] = "Функции",
        ["关于"] = "О программе",
        ["保存位置与默认摄像头"] = "Папка сохранения и камера по умолчанию",
        ["保存目录"] = "Папка сохранения",
        ["应用"] = "Применить",
        ["打开目录"] = "Открыть папку",
        ["默认摄像头"] = "Камера по умолчанию",
        ["下次启动优先连接这一台"] = "Эта камера подключается первой при запуске",
        ["重新扫描"] = "Сканировать снова",
        ["主题与快门质感"] = "Тема и стиль затвора",
        ["主题"] = "Тема",
        ["深色"] = "Тёмная",
        ["浅色"] = "Светлая",
        ["跟随系统"] = "Как в системе",
        ["浅色模式会把整页变白，文字与图标自动反相"] = "Светлая тема делает страницу белой и инвертирует текст и значки",
        ["快门键质感"] = "Стиль кнопки затвора",
        ["果冻紫"] = "Желейный фиолетовый",
        ["白色经典"] = "Классический белый",
        ["深色经典"] = "Классический тёмный",
        ["只改选中态与快门的配色，不影响画面本身"] = "Меняет только цвет выбора и затвора, не влияя на кадр",
        ["界面语言"] = "Язык интерфейса",
        ["切换后立即生效"] = "Применяется сразу",
        ["取景辅助与设备能力"] = "Помощь при съёмке и возможности камеры",
        ["快门声音"] = "Звук затвора",
        ["九宫格辅助线"] = "Сетка третей",
        ["水平仪"] = "Уровень",
        ["直方图"] = "Гистограмма",
        ["拍照降噪"] = "Шумоподавление фото",
        ["关闭后驻留托盘"] = "Оставаться в трее после закрытия",
        ["点击画面对焦"] = "Фокус по нажатию на кадр",
        ["当前设备能力"] = "Возможности устройства",
        ["版本、更新与链接"] = "Версия, обновления и ссылки",
        ["当前版本"] = "Версия",
        [".NET 内置"] = "встроенный .NET",
        ["快捷键"] = "Горячие клавиши",
        ["点一下右侧组合键，再按新的按键"] = "Нажмите сочетание и введите новые клавиши",
        ["拍照"] = "Снимок",
        ["录像模式"] = "Режим видео",
        ["拍照模式"] = "Режим фото",
        ["双摄开关"] = "Двойная камера",
        ["滤镜 上一条"] = "Фильтр назад",
        ["滤镜 下一条"] = "Фильтр вперёд",
        ["变焦 +"] = "Увеличить",
        ["变焦 −"] = "Уменьшить",
        ["镜像开关"] = "Зеркало",
        ["检查更新"] = "Проверить обновления",
        ["查看新版本"] = "Новая версия",
        ["打开官网"] = "Сайт",
        ["打开 GitHub"] = "GitHub",
        ["实时日志"] = "Живой журнал",
        ["更新日志"] = "История изменений",
        ["完成"] = "Готово",
        ["极帧社 FrameLab FY · TXJ"] = "FrameLab FY · TXJ",
        ["没有检测到摄像头"] = "Камера не найдена",
        ["USB 索引 "] = "USB-индекс ",
        ["默认"] = "по умолчанию",
        ["未连接摄像头（演示画面）"] = "Камера не подключена (демо)",
        ["设备："] = "Устройство: ",
        ["接口："] = "Интерфейс: ",
        ["当前："] = "Сейчас: ",
        ["可选格式："] = "Форматы: ",
        [" 种"] = "",
        ["硬件变焦："] = "Аппаратный зум: ",
        ["支持"] = "есть",
        ["不支持（用软件变焦）"] = "нет (программный зум)",
        ["补光灯："] = "Подсветка: ",
        ["不支持"] = "нет",
        ["可调参数："] = "Настройки: ",
        ["由驱动控制"] = "управляется драйвером",
        ["实测帧率："] = "Измеренный FPS: ",
        ["正在检查..."] = "Проверка...",
        ["发现新版本 "] = "Новая версия ",
        ["已是最新版本"] = "Установлена последняя версия",
        ["检查失败，稍后再试"] = "Не удалось проверить, попробуйте позже",
        ["网络不可用，检查失败"] = "Сеть недоступна, проверка не удалась",
        ["保存目录已更新"] = "Папка сохранения обновлена",
        ["路径不可用："] = "Путь недоступен: ",
        ["快捷键已更新："] = "Сочетание сохранено: ",
        ["按键中…"] = "Нажмите клавиши…",
        ["拍照"] = "Снимок",
        ["录像模式"] = "Видео",
        ["拍照模式"] = "Фото",
        ["双摄开关"] = "Двойная камера",
        ["滤镜 上一条"] = "Фильтр вверх",
        ["滤镜 下一条"] = "Фильтр вниз",
        ["变焦 +"] = "Зум +",
        ["变焦 −"] = "Зум −",
        ["镜像开关"] = "Зеркало",
    };

    private static string RuText(string zh, string en)
    {
        if (RuMap.TryGetValue(zh, out var ru)) return ru;
        if (zh.StartsWith("发现新版本 ")) return "Новая версия " + zh.Substring(6);
        return en;
    }

// ===== 文案 =====

    private void ApplyLang()
    {
        Title = T("设置", "Settings", "설정");
        SetTitle.Text = T("设置", "Settings", "설정");
        SetSubtitle.Text = T("极帧相机 · Frame Cam", "Frame Cam · desktop camera", "Frame Cam · 데스크톱 카메라");

        NavGenTx.Text = T("通用", "General", "일반");
        NavAppTx.Text = T("外观", "Appearance", "외형");
        NavLangTx.Text = T("语言", "Language", "언어");
        NavFnTx.Text = T("功能", "Features", "기능");
        NavAboutTx.Text = T("关于", "About", "정보");

        GenTitle.Text = T("通用", "General", "일반");
        GenSub.Text = T("保存位置与默认摄像头", "Save folder and default camera", "저장 위치와 기본 카메라");
        FolderTitle.Text = T("保存目录", "Save folder", "저장 폴더");
        BtnFolderApplyTx.Text = T("应用", "Apply", "적용");
        BtnFolderTx.Text = T("打开目录", "Open folder", "폴더 열기");
        DevTitle.Text = T("默认摄像头", "Default camera", "기본 카메라");
        DevHint.Text = T("下次启动优先连接这一台", "This camera is tried first on launch", "다음 실행 시 이 카메라를 먼저 연결합니다");
        BtnRefreshTx.Text = T("重新扫描", "Rescan", "다시 검색");

        AppTitle.Text = T("外观", "Appearance", "외형");
        AppSub.Text = T("主题与快门质感", "Theme and shutter finish", "테마와 셔터 스타일");
        ThemeTitle.Text = T("主题", "Theme", "테마");
        ThemeDarkTx.Text = T("深色", "Dark", "다크");
        ThemeLightTx.Text = T("浅色", "Light", "라이트");
        ThemeSysTx.Text = T("跟随系统", "System", "시스템");
        ThemeHint.Text = T("浅色模式会把整页变白，文字与图标自动反相",
            "Light mode turns the page white and flips text and icons",
            "라이트 모드는 페이지를 흰색으로 바꾸고 글자와 아이콘을 반전합니다");
        StyleTitle.Text = T("快门键质感", "Shutter finish", "셔터 스타일");
        StyleJellyTx.Text = T("果冻紫", "Jelly purple", "젤리 퍼플");
        StyleWhiteTx.Text = T("白色经典", "White classic", "화이트 클래식");
        StyleDarkTx.Text = T("深色经典", "Dark classic", "다크 클래식");
        StyleHint.Text = T("只改选中态与快门的配色，不影响画面本身",
            "Only changes selection and shutter colors, never the image",
            "선택 상태와 셔터 색만 바뀌고 화면에는 영향이 없습니다");

        LangTitle.Text = T("语言", "Language", "언어");
        LangSub.Text = T("界面语言", "Interface language", "인터페이스 언어");
        LangCardTitle.Text = T("切换后立即生效", "Applied immediately", "즉시 적용됩니다");

        FnTitle.Text = T("功能", "Features", "기능");
        FnSub.Text = T("取景辅助与设备能力", "Shooting aids and device capability", "촬영 보조와 장치 성능");
        SoundLbl.Text = T("快门声音", "Shutter sound", "셔터 소리");
        GridLbl.Text = T("九宫格辅助线", "Rule-of-thirds grid", "3분할 그리드");
        LevelLbl.Text = T("水平仪", "Level gauge", "수평계");
        HistoLbl.Text = T("直方图", "Histogram", "히스토그램");
        DenoiseLbl.Text = T("拍照降噪", "Photo denoise", "사진 노이즈 제거");
        TrayLbl.Text = T("关闭后驻留托盘", "Keep running in tray", "닫아도 트레이에서 실행");
        ClickFocusLbl.Text = T("点击画面对焦", "Tap-to-focus", "화면을 눌러 초점");
        CapTitle.Text = T("当前设备能力", "Current device capability", "현재 장치 성능");

        AboutTitle.Text = T("关于", "About", "정보");
        AboutSub.Text = T("版本、更新与链接", "Version, updates and links", "버전, 업데이트, 링크");
        VerLabel.Text = T("当前版本", "Version", "버전");
        VerBuild.Text = "win-x64 · " + T(".NET 内置", "built-in .NET", ".NET 내장");
        BtnCheckTx.Text = T("检查更新", "Check update", "업데이트 확인");
        BtnNewTx.Text = T("查看新版本", "View new version", "새 버전 보기");
        BtnSiteTx.Text = T("打开官网", "Website", "웹사이트");
        BtnRepoTx.Text = T("打开 GitHub", "GitHub", "GitHub");
        BtnLogTx.Text = T("实时日志", "Live log", "실시간 로그");
        LogTitle.Text = T("更新日志", "Changelog", "변경 기록");
        LogText.Text = Changelog();
        BtnDoneTx.Text = T("完成", "Done", "완료");
        FooterText.Text = T("极帧社 FrameLab FY · TXJ", "FrameLab FY · TXJ", "FrameLab FY · TXJ");
        RefreshShortcutLabels();
    }

    private string Changelog()
    {
        if (UiText.Current == UiLang.ZhHant)
            return UiText.Hant("v1.4.0 · 2026-12-24\n" +
                   "· 拍照变焦最高 40 倍，录像最高 20 倍，优先使用硬件变焦\n" +
                   "· 新增繁體中文与 Русский 两种界面语言\n" +
                   "· 设置旁新增帮助问号，逐项说明全部功能\n" +
                   "· 顶部参数改为点一下开、再点一下关，曝光改为可拖动进度条\n" +
                   "· 关闭窗口后驻留托盘，右键可拍照、设置或退出\n" +
                   "· 点击预览画面即可对焦，支持区域对焦时自动跟随\n" +
                   "· 双摄缺少第二台相机时显示黑色提示页，不会闪退\n" +
                   "· 所有滤镜强度默认 80，窗口与面板更圆润并加入沉浸光感\n\n" +
                   "v1.3.1 · 2026-12-23\n" +
                   "· 画幅与格式胶囊改为点开下拉列表选择\n" +
                   "· 变焦上限：录像 10 倍、拍照 20 倍\n" +
                   "· 新增快捷键设置与深色主题残留白面修复");

        if (UiText.Current == UiLang.Ru)
            return "v1.4.0 · 2026-12-24\n" +
                   "· Зум фото до 40×, видео до 20×, сначала аппаратный зум\n" +
                   "· Добавлены традиционный китайский и русский языки\n" +
                   "· Рядом с настройками появился знак помощи\n" +
                   "· Верхние параметры открываются и закрываются повторным нажатием\n" +
                   "· Экспозиция стала перетаскиваемой полосой\n" +
                   "· После закрытия программа остаётся в трее\n" +
                   "· Фокус по нажатию на превью\n" +
                   "· Чёрное пояснение, если вторая камера не найдена\n" +
                   "· Сила фильтра по умолчанию 80, более мягкие скругления и свет\n\n" +
                   "v1.3.1 · 2026-12-23\n" +
                   "· Списки формата и соотношения\n" +
                   "· Зум видео 10×, фото 20×\n" +
                   "· Горячие клавиши и исправление белых поверхностей";

        if (UiText.Current == UiLang.En)
            return "v1.4.0 · 2026-12-24\n" +
                   "· Photo zoom up to 40×, video up to 20×, hardware zoom first\n" +
                   "· Added Traditional Chinese and Russian\n" +
                   "· Help button next to Settings explains every feature\n" +
                   "· Top controls toggle open/close; exposure is a draggable bar\n" +
                   "· Closing keeps Frame Cam in the tray with capture/settings/exit\n" +
                   "· Tap the preview to focus, region AF when supported\n" +
                   "· Black notice instead of a crash when the second camera is missing\n" +
                   "· Default filter strength 80, softer corners and immersive glow\n\n" +
                   "v1.3.1 · 2026-12-23\n" +
                   "· Aspect and format chips open a dropdown list instead of cycling\n" +
                   "· Video zoom up to 10x, photo zoom up to 20x\n" +
                   "· New shortcut settings: shutter, video/photo/dual, filter up-down, zoom, mirror\n" +
                   "· Dark mode no longer leaves white surfaces after a theme switch\n\n" +
                   "v1.3.0 · 2026-12-23\n" +
                   "· Dual-cam collage photo (A left, B right); merged or separate video\n" +
                   "· Real digital zoom on the preview\n" +
                   "· Settings split into General / Appearance / Language / Features / About\n" +
                   "· Light theme plus jelly-purple, white and dark shutter finishes\n" +
                   "· Fixed fake FPS readout and window buttons that missed clicks\n\n" +
                   "v1.2.0 · 2026-12-22\n" +
                   "· 26 filters, dual preview, three-language settings\n" +
                   "· Frame tearing and drag lag fixed\n\n" +
                   "v1.1.0 · 2026-12-21\n" +
                   "· Camera actually streams; self-contained EXE released";

        if (UiText.Current == UiLang.Ko)
            return "v1.4.0 · 2026-12-24\n" +
                   "· 사진 최대 40배, 영상 최대 20배, 하드웨어 줌 우선\n" +
                   "· 번체 중국어와 러시아어 추가\n" +
                   "· 설정 옆 도움말 버튼으로 모든 기능 설명\n" +
                   "· 상단 파라미터는 다시 눌러 닫기, 노출은 드래그 바\n" +
                   "· 창을 닫아도 트레이에서 실행\n" +
                   "· 미리보기를 눌러 초점\n" +
                   "· 두 번째 카메라가 없으면 검은 안내\n" +
                   "· 필터 강도 기본 80, 더 부드러운 모서리와 빛\n\n" +
                   "v1.3.1 · 2026-12-23\n" +
                   "· 화면 비율·포맷 칩이 드롭다운 목록으로 열립니다\n" +
                   "· 동영상 최대 10배, 사진 최대 20배 줌\n" +
                   "· 단축키 설정 추가: 촬영 / 동영상·사진·듀얼 / 필터 위아래 / 줌 / 미러\n" +
                   "· 테마 전환 후 다크 모드에 흰색 면이 남지 않습니다\n\n" +
                   "v1.3.0 · 2026-12-23\n" +
                   "· 듀얼 카메라 콜라주 사진(왼쪽 A, 오른쪽 B), 동영상 합치기 또는 개별 저장\n" +
                   "· 미리보기 실제 디지털 줌\n" +
                   "· 설정을 일반 / 외관 / 언어 / 기능 / 정보 5페이지로 분리\n" +
                   "· 라이트 테마와 젤리 퍼플·화이트·다크 셔터 스타일\n" +
                   "· 가짜 FPS 표시와 창 버튼 오작동 수정\n\n" +
                   "v1.2.0 · 2026-12-22\n" +
                   "· 필터 26종, 듀얼 미리보기, 3개 언어 설정\n" +
                   "· 화면 찢어짐과 드래그 지연 수정\n\n" +
                   "v1.1.0 · 2026-12-21\n" +
                   "· 카메라 실시간 스트리밍, 단일 EXE 배포";

        return "v1.4.0 · 2026-12-24\n" +
               "· 拍照变焦最高 40 倍，录像最高 20 倍，优先使用硬件变焦\n" +
               "· 新增繁體中文与 Русский 两种界面语言\n" +
               "· 设置旁新增帮助问号，逐项说明全部功能\n" +
               "· 顶部参数改为点一下开、再点一下关，曝光改为可拖动进度条\n" +
               "· 关闭窗口后驻留托盘，右键可拍照、设置或退出\n" +
               "· 点击预览画面即可对焦，支持区域对焦时自动跟随\n" +
               "· 双摄缺少第二台相机时显示黑色提示页，不会闪退\n" +
               "· 所有滤镜强度默认 80，窗口与面板更圆润并加入沉浸光感\n\n" +
               "v1.3.1 · 2026-12-23\n" +
               "· 画幅与格式胶囊改为点开下拉列表选择\n" +
               "· 变焦上限：录像 10 倍、拍照 20 倍\n" +
               "· 新增快捷键设置：拍照 / 录像·拍照·双摄 / 滤镜上下 / 变焦 / 镜像\n" +
               "· 修复切换主题后深色模式残留白面（含白边）的问题\n\n" +
               "v1.3.0 · 2026-12-23\n" +
               "· 双摄拼图：拍照合成一张（左 A 右 B），录像可合并也可分开\n" +
               "· 预览数字变焦真正放大\n" +
               "· 设置拆成通用 / 外观 / 语言 / 功能 / 关于五页\n" +
               "· 浅色主题，果冻紫 / 白色经典 / 深色经典三套快门质感\n" +
               "· 修复帧率虚标与窗口按钮偶发点不动\n\n" +
               "v1.2.0 · 2026-12-22\n" +
               "· 26 档滤镜、双摄预览、三语言设置项\n" +
               "· 修复画面撕裂与拖动卡顿\n\n" +
               "v1.1.0 · 2026-12-21\n" +
               "· 摄像头首次真正出画面，自包含 EXE 上线";
    }

    // ===== 导航 =====

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string s && int.TryParse(s, out var i)) SetPage(i);
    }


    // ===== 快捷键 =====

    private static readonly Dictionary<string, string[]> KeyNames = new()
    {
        ["shot"] = new[] { "拍照", "Shutter", "촬영" },
        ["video"] = new[] { "录像模式", "Video mode", "동영상 모드" },
        ["photo"] = new[] { "拍照模式", "Photo mode", "사진 모드" },
        ["dual"] = new[] { "双摄开关", "Dual-cam", "듀얼 카메라" },
        ["filterUp"] = new[] { "滤镜 上一条", "Filter up", "필터 위로" },
        ["filterDown"] = new[] { "滤镜 下一条", "Filter down", "필터 아래로" },
        ["zoomIn"] = new[] { "变焦 +", "Zoom in", "줌 인" },
        ["zoomOut"] = new[] { "变焦 −", "Zoom out", "줌 아웃" },
        ["mirror"] = new[] { "镜像开关", "Mirror", "미러" },
    };

    private static string ShowCombo(string combo) => combo
        .Replace("OemPlus", "=").Replace("OemMinus", "-")
        .Replace("Return", "Enter");

    private void RefreshShortcutLabels()
    {
        KeyTitle.Text = T("快捷键", "Shortcuts", "단축키");
        KeyHint.Text = T("点一下右侧组合键，再按新的按键", "Click the combo, then press new keys", "조합 키를 누른 뒤 새 키를 입력");
        foreach (var kv in KeyNames)
        {
            var key = "Key" + char.ToUpper(kv.Key[0]) + kv.Key.Substring(1);
            var btn = FindName(key) as Button;
            if (btn == null) continue;
            // 左侧动作名跟着语言切换
            if (btn.Parent is Grid g)
            {
                var lbl = g.Children.OfType<TextBlock>().FirstOrDefault();
                if (lbl != null) lbl.Text = T(kv.Value[0], kv.Value[1], kv.Value[2]);
            }
            var combo = _settings.Shortcuts.TryGetValue(kv.Key, out var v) ? v : "";
            if (btn.Content is Border bd && bd.Child is TextBlock tb)
                tb.Text = _captureAction == kv.Key ? T("按键中…", "Press keys…", "키 입력…") : ShowCombo(combo);
        }
    }

    private void Shortcut_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string action) return;
        _captureAction = action;
        RefreshShortcutLabels();
    }

    private void ShortcutCapture_Key(object sender, KeyEventArgs e)
    {
        if (_captureAction == null) return;
        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;

        var parts = new List<string>();
        var m = Keyboard.Modifiers;
        if ((m & ModifierKeys.Control) != 0) parts.Add("Ctrl");
        if ((m & ModifierKeys.Alt) != 0) parts.Add("Alt");
        if ((m & ModifierKeys.Shift) != 0) parts.Add("Shift");
        parts.Add(key switch
        {
            Key.OemPlus => "=",
            Key.OemMinus => "-",
            Key.Enter or Key.Return => "Enter",
            Key.Escape => "Esc",
            _ => key.ToString(),
        });

        var action = _captureAction;
        _captureAction = null;
        if (key == Key.Escape) { RefreshShortcutLabels(); return; }

        var combo = string.Join("+", parts);
        // 同一组合键只保留一个动作
        foreach (var k in _settings.Shortcuts.Where(x => x.Value == combo && x.Key != action).Select(x => x.Key).ToList())
            _settings.Shortcuts[k] = "";
        _settings.Shortcuts[action] = combo;
        _settings.Save();
        RefreshShortcutLabels();
        SetStatus(T("快捷键已更新：" + combo, "Shortcut saved: " + combo, "단축키 저장: " + combo));
    }

    private void SetPage(int page)
    {
        _page = page;
        PageGeneral.Visibility = page == 0 ? Visibility.Visible : Visibility.Collapsed;
        PageAppearance.Visibility = page == 1 ? Visibility.Visible : Visibility.Collapsed;
        PageLanguage.Visibility = page == 2 ? Visibility.Visible : Visibility.Collapsed;
        PageFunction.Visibility = page == 3 ? Visibility.Visible : Visibility.Collapsed;
        PageAbout.Visibility = page == 4 ? Visibility.Visible : Visibility.Collapsed;
        PaintNav();
    }

    private void PaintNav()
    {
        var light = ThemeManager.IsLight;
        var acc = ThemeManager.Accent(light, _settings.ShutterStyle);
        var onBg = new SolidColorBrush(Color.FromArgb(0x33, acc.bg.R, acc.bg.G, acc.bg.B));
        var onFg = new SolidColorBrush(acc.accent);
        var offFg = new SolidColorBrush(light ? Color.FromRgb(0x4E, 0x4E, 0x5A) : Color.FromRgb(0xC6, 0xC6, 0xD2));
        var offIc = new SolidColorBrush(light ? Color.FromRgb(0x8A, 0x8A, 0x96) : Color.FromRgb(0x8E, 0x8E, 0x9C));

        foreach (var (bd, tx, ic, idx) in new[]
                 {
                     (NavGenBd, NavGenTx, NavGenIc, 0),
                     (NavAppBd, NavAppTx, NavAppIc, 1),
                     (NavLangBd, NavLangTx, NavLangIc, 2),
                     (NavFnBd, NavFnTx, NavFnIc, 3),
                     (NavAboutBd, NavAboutTx, NavAboutIc, 4),
                 })
        {
            bool on = idx == _page;
            bd.Background = on ? onBg : new SolidColorBrush(Colors.Transparent);
            tx.Foreground = on ? onFg : offFg;
            ic.Foreground = on ? onFg : offIc;
        }
    }

    // ===== 主题 / 质感 =====

    private void ApplyThemeNow()
    {
        bool light = _settings.ThemeMode == "light" ||
                     (_settings.ThemeMode == "system" && ThemeManager.SystemPrefersLight());
        ThemeManager.Apply(Shell, light);
        NavPane.Background = new SolidColorBrush(light ? Color.FromRgb(0xEE, 0xEE, 0xF3) : Color.FromRgb(0x08, 0x08, 0x0E));
        Shell.Background = new SolidColorBrush(light
            ? Color.FromArgb(0xF7, 0xF7, 0xF7, 0xFB)
            : Color.FromArgb(0xF2, 0x0C, 0x0C, 0x12));
        RefreshChips();
        PaintNav();
        BuildDevices();
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string mode) return;
        _settings.ThemeMode = mode;
        _settings.LightTheme = mode == "light" || (mode == "system" && ThemeManager.SystemPrefersLight());
        _settings.Save();
        ApplyThemeNow();
    }

    private void Style_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string style) return;
        _settings.ShutterStyle = style;
        _settings.Save();
        RefreshChips();
        PaintNav();
    }

    private void RefreshChips()
    {
        bool light = ThemeManager.IsLight;
        var acc = ThemeManager.Accent(light, _settings.ShutterStyle);

        var offBg = new SolidColorBrush(light ? Color.FromArgb(0x12, 0, 0, 0) : Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
        var offFg = new SolidColorBrush(light ? Color.FromRgb(0x50, 0x50, 0x5C) : Color.FromRgb(0xB8, 0xB8, 0xC6));

        void Paint(Border bd, TextBlock tx, bool on)
        {
            bd.Background = on ? new SolidColorBrush(acc.bg) : offBg;
            tx.Foreground = on ? new SolidColorBrush(acc.fg) : offFg;
        }

        Paint(ThemeDarkBd, ThemeDarkTx, _settings.ThemeMode == "dark");
        Paint(ThemeLightBd, ThemeLightTx, _settings.ThemeMode == "light");
        Paint(ThemeSysBd, ThemeSysTx, _settings.ThemeMode == "system");

        Paint(StyleJellyBd, StyleJellyTx, _settings.ShutterStyle == "jelly");
        Paint(StyleWhiteBd, StyleWhiteTx, _settings.ShutterStyle == "white");
        Paint(StyleDarkBd, StyleDarkTx, _settings.ShutterStyle == "dark");

        var cur = UiText.Code(UiText.Current);
        Paint(LangZhBd, LangZhTx, cur == "zh");
        Paint(LangEnBd, LangEnTx, cur == "en");
        Paint(LangKoBd, LangKoTx, cur == "ko");
        Paint(LangHantBd, LangHantTx, cur == "zh-Hant");
        Paint(LangRuBd, LangRuTx, cur == "ru");

        var btnBg = new SolidColorBrush(light ? Color.FromArgb(0x14, 0, 0, 0) : Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
        var btnBorder = new SolidColorBrush(light ? Color.FromArgb(0x22, 0, 0, 0) : Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF));
        var btnFg = new SolidColorBrush(light ? Color.FromRgb(0x33, 0x33, 0x3D) : Color.FromRgb(0xDC, 0xDC, 0xE6));

        foreach (var bd in new[] { BtnFolderBd, BtnRefreshBd, BtnSiteBd, BtnRepoBd, BtnLogBd, BtnDoneBd })
        {
            bd.Background = btnBg;
            bd.BorderBrush = btnBorder;
        }
        foreach (var tx in new[] { BtnFolderTx, BtnRefreshTx, BtnSiteTx, BtnRepoTx, BtnLogTx, BtnDoneTx })
            tx.Foreground = btnFg;

        BtnCheckBd.Background = new SolidColorBrush(acc.bg);
        BtnFolderApplyBd.Background = BtnCheckBd.Background;
    }
    // ===== 通用：目录 / 设备 =====

    private void FolderApply_Click(object sender, RoutedEventArgs e)
    {
        var input = FolderInput.Text.Trim();
        if (input.Length == 0) return;
        try
        {
            Directory.CreateDirectory(input);
            _settings.SaveFolder = input;
            _settings.Save();
            FolderInput.Text = input;
            SetStatus(T("保存目录已更新", "Save folder updated", "저장 폴더가 변경되었습니다"));
        }
        catch (Exception ex)
        {
            SetStatus(T("路径不可用：", "Path not usable: ", "경로를 사용할 수 없음: ") + ex.Message, true);
        }
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_settings.SaveFolder);
            Process.Start(new ProcessStartInfo("explorer.exe", "\"" + _settings.SaveFolder + "\"") { UseShellExecute = true });
        }
        catch (Exception ex) { SetStatus(ex.Message, true); }
    }

    private async void RefreshDev_Click(object sender, RoutedEventArgs e) => await ReloadDevicesAsync();

    private async Task ReloadDevicesAsync()
    {
        _devices = await CameraService.EnumerateAsync();
        BuildDevices();
    }

    private void BuildDevices()
    {
        if (DeviceList == null) return;
        DeviceList.Children.Clear();

        var light = ThemeManager.IsLight;
        var restBg = new SolidColorBrush(light ? Color.FromArgb(0x0E, 0, 0, 0) : Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF));
        var restFg = new SolidColorBrush(light ? Color.FromRgb(0x33, 0x33, 0x3D) : Color.FromRgb(0xC8, 0xC8, 0xD4));
        var subFg = new SolidColorBrush(light ? Color.FromRgb(0x77, 0x77, 0x84) : Color.FromRgb(0x77, 0x77, 0x88));
        var acc = ThemeManager.Accent(light, _settings.ShutterStyle);

        if (_devices.Count == 0)
        {
            DeviceList.Children.Add(new TextBlock
            {
                Text = T("没有检测到摄像头", "No camera detected", "카메라를 찾을 수 없습니다"),
                FontSize = 10.5,
                Foreground = subFg,
                Margin = new Thickness(2, 4, 0, 4),
            });
            return;
        }

        foreach (var d in _devices)
        {
            bool on = d.Id == _settings.LastDeviceId || (_settings.LastDeviceId.Length == 0 && d == _devices[0]);

            var tx = new TextBlock
            {
                Text = d.Name,
                FontSize = 11,
                Foreground = on ? new SolidColorBrush(acc.fg) : restFg,
            };
            var sub = new TextBlock
            {
                Text = T("USB 索引 ", "USB index ", "USB 인덱스 ") + d.Index +
                       (on ? "   ·   " + T("默认", "default", "기본") : ""),
                FontSize = 9.5,
                Foreground = on ? new SolidColorBrush(acc.fg) : subFg,
                Margin = new Thickness(0, 3, 0, 0),
            };
            var panel = new StackPanel();
            panel.Children.Add(tx);
            panel.Children.Add(sub);

            var row = new Border
            {
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 5),
                Background = on ? new SolidColorBrush(acc.bg) : restBg,
                Cursor = Cursors.Hand,
                Child = panel,
            };
            var dev = d;
            row.MouseLeftButtonUp += (_, _) =>
            {
                _settings.LastDeviceId = dev.Id;
                _settings.LastDeviceName = dev.Name;
                _settings.Save();
                BuildDevices();
                SetStatus(T("下次启动将连接：", "Will connect next launch: ", "다음 실행 시 연결: ") + dev.Name);
            };
            DeviceList.Children.Add(row);
        }
    }

    // ===== 语言 =====

    private void Lang_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button b || b.Tag is not string code) return;
        var lang = UiText.FromCode(code);
        UiText.Set(lang);
        _settings.Language = code;
        _settings.Save();
        ApplyLang();
        RefreshChips();
        ApplyCapabilities();
        LanguageChanged?.Invoke(lang);
    }
    // ===== 功能 =====

    private void Toggle_Changed(object sender, RoutedEventArgs e)
    {
        _settings.ShutterSound = SoundToggle.IsChecked == true;
        _settings.GridMode = GridToggle.IsChecked == true ? "THIRD" : "NONE";
        _settings.LevelOn = LevelToggle.IsChecked == true;
        _settings.HistogramOn = HistoToggle.IsChecked == true;
        _settings.Denoise = DenoiseToggle.IsChecked == true;
        _settings.MinimizeToTray = TrayToggle.IsChecked == true;
        _settings.ClickFocus = ClickFocusToggle.IsChecked == true;
        _settings.Save();
        (Owner as MainWindow)?.RefreshTrayState();
    }

    private void ApplyCapabilities()
    {
        if (CapText == null) return;

        if (_cam == null || _cam.Device == null)
        {
            CapText.Text = T("未连接摄像头（演示画面）", "No camera connected (demo mode)", "카메라가 연결되지 않았습니다");
            return;
        }

        var sb = new StringBuilder();
        var f = _cam.CurrentFormat;
        sb.AppendLine(T("设备：", "Device: ", "장치: ") + _cam.Device.Name);
        sb.AppendLine(T("接口：", "Backend: ", "백엔드: ") + _cam.BackendLabel);
        if (f != null)
            sb.AppendLine(T("当前：", "Current: ", "현재: ") + $"{f.Width}x{f.Height} · {f.Fps:0.##}fps · {f.FriendlySubtype}");
        sb.AppendLine(T("可选格式：", "Formats: ", "형식: ") + _cam.Formats.Count + T(" 种", " available", "개"));
        sb.AppendLine(T("硬件变焦：", "Hardware zoom: ", "하드웨어 줌: ") +
                      (_cam.ZoomSupported ? T("支持", "yes", "지원") : T("不支持（用软件变焦）", "no (software zoom)", "미지원(소프트 줌)")));
        sb.AppendLine(T("补光灯：", "Torch: ", "토치: ") +
                      (_cam.TorchSupported ? T("支持", "yes", "지원") : T("不支持", "no", "미지원")));

        var knobs = new List<string>();
        foreach (var key in new[] { "Exposure", "Iso", "WhiteBalance", "Focus", "Brightness", "Contrast" })
        {
            var k = _cam.GetKnob(key);
            if (k != null && k.Usable) knobs.Add(k.Key);
        }
        sb.AppendLine(T("可调参数：", "Adjustable: ", "조정 가능: ") +
                      (knobs.Count == 0 ? T("由驱动控制", "driver controlled", "드라이버 제어") : string.Join(" · ", knobs)));
        sb.AppendLine(T("实测帧率：", "Measured fps: ", "측정 FPS: ") + $"{_cam.MeasuredFps:0.#}");

        CapText.Text = sb.ToString().TrimEnd();
    }

    // ===== 关于 =====

    private string _newUrl = SiteUrl;
    private bool _checking;

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        if (_checking) return;
        _checking = true;
        BtnNew.Visibility = Visibility.Collapsed;
        UpdateProgress.Visibility = Visibility.Visible;
        UpdateProgress.Value = 0;
        CheckStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x9A, 0xA0, 0xC8));
        CheckStatus.Text = T("正在检查...", "Checking...", "확인 중...");

        try
        {
            SetProgress(8);
            await Task.Delay(120);
            SetProgress(26);

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("FrameCam-UpdateCheck/1.0");
            SetProgress(52);
            string html = await http.GetStringAsync(SiteUrl + "?v=" + Guid.NewGuid().ToString("N"));
            SetProgress(78);
            await Task.Delay(120);

            Version? best = null;
            foreach (Match m in Regex.Matches(html, @"1\.(\d{1,2})\.(\d{1,2})"))
            {
                var cand = new Version(1, int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value));
                if (best == null || cand > best) best = cand;
            }

            var cur = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
            SetProgress(100);
            if (best == null)
            {
                CheckStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0x8A, 0x8A));
                CheckStatus.Text = T("检查失败，稍后再试", "Check failed, try later", "확인 실패");
                return;
            }

            CheckStatus.Foreground = new SolidColorBrush(Color.FromRgb(0x8F, 0xE3, 0xB0));
            if (best > cur)
            {
                _newUrl = SiteUrl;
                BtnNew.Visibility = Visibility.Visible;
                BtnNewTx.Text = T("查看新版本", "View new version", "새 버전 보기") + $" v{best.Major}.{best.Minor}.{best.Build}";
                CheckStatus.Text = T("发现新版本 ", "New version ", "새 버전 ") + $"v{best.Major}.{best.Minor}.{best.Build}";
            }
            else
            {
                BtnNew.Visibility = Visibility.Collapsed;
                CheckStatus.Text = T("已是最新版本", "Up to date", "최신 버전입니다") + $"  ·  v{cur.Major}.{cur.Minor}.{cur.Build}";
            }
        }
        catch (Exception ex)
        {
            App.Log("update check failed: " + ex.Message);
            UpdateProgress.Visibility = Visibility.Collapsed;
            CheckStatus.Foreground = new SolidColorBrush(Color.FromRgb(0xE8, 0xA1, 0xA1));
            CheckStatus.Text = T("网络不可用，检查失败", "Network unavailable", "네트워크 오류");
        }
        finally
        {
            _checking = false;
        }
    }

    private void SetProgress(double value)
    {
        UpdateProgress.Visibility = Visibility.Visible;
        UpdateProgress.Value = value;
    }

    private void OpenNew_Click(object sender, RoutedEventArgs e) => Open(_newUrl);

    private void Site_Click(object sender, RoutedEventArgs e) => Open(SiteUrl);

    private void Repo_Click(object sender, RoutedEventArgs e) => Open(RepoUrl);

    private void Log_Click(object sender, RoutedEventArgs e)
    {
        string log = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FrameCam", "log.txt");
        if (!File.Exists(log)) { SetStatus(T("还没有日志文件", "No log file yet", "로그 파일이 없습니다")); return; }
        try { Process.Start(new ProcessStartInfo("notepad.exe", "\"" + log + "\"") { UseShellExecute = true }); }
        catch (Exception ex) { SetStatus(ex.Message, true); }
    }

    private void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { SetStatus(ex.Message, true); }
    }

    private void SetStatus(string text, bool error = false)
    {
        CheckStatus.Foreground = new SolidColorBrush(error
            ? Color.FromRgb(0xE8, 0xA1, 0xA1)
            : Color.FromRgb(0x9A, 0xA0, 0xC8));
        CheckStatus.Text = text;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Drag(object sender, MouseButtonEventArgs e)
    {
        try { DragMove(); } catch { }
    }
}
