# Frame Cam

### 手机有专业相机，电脑为什么没有？
### Your phone has a pro camera. Why doesn't your PC?

**Frame Cam（帧相机）** 是极帧社 FrameLab FY 为 Windows 做的一款桌面专业相机。它把手机相机里那套熟悉的交互——实时滤镜、顶部参数、变焦、快门、双摄——搬到了电脑上，同时保留 USB 摄像头、外接镜头和本地文件工作流。

**Frame Cam** is a desktop camera for Windows by FrameLab FY. It brings the familiar language of a phone camera — live filters, top-level controls, zoom, shutter, dual-camera preview — to a PC, while keeping USB cameras, external lenses and a local file workflow.

[简体中文](#简体中文) · [English](#english) · [完整说明书](#documentation) · [隐私说明](PRIVACY.md)

> **截图隐私说明**：本仓库所有界面截图中的取景画面，都是虚构的演示湖景，不是真实拍摄画面，也不包含任何人物、住址、房间或摄像头实拍内容。  
> **Screenshot privacy**：Every camera preview shown in this repository is a fictional demo mountain lake, not real footage. No people, rooms, addresses or real camera frames are included.

---

## 下载 / Download

| Windows 桌面版 | Android |
| --- | --- |
| [**Download Frame Cam 1.4.0 for Windows x64**](https://github.com/jie837-prog/FrameCam/releases/latest)（EXE 桌面安装包） | 本仓库不提供 APK。**No APK is distributed here.** |

- 系统要求：Windows 10 / 11，64 位；安装包为 self-contained，无需单独安装 .NET。
- Requirements: Windows 10 / 11, 64-bit; self-contained build, no separate .NET install.
- 官方网站 / Official website：<https://4m2x6h2yhmrpr.doubao.link/app/app_17ec9jcbwrg>
- 版本 / Version：**1.4.0**（2026-12-24）

<p align="center">
  <img src="main-zh.png" alt="Frame Cam 中文主界面，取景区为虚构的演示风景" width="49%">
  <img src="main-en.png" alt="Frame Cam English UI with a fictional demo landscape" width="49%">
</p>

<p align="center"><em>左：简体中文界面 · 右：English UI。两张截图的取景画面均为虚构的演示风景，不是实拍。</em></p>

---

## 简体中文

### 为什么做电脑版

手机早就有“专业相机”模式：滤镜、色温、曝光、变焦、快门、双摄，一个界面就能拍。电脑上的摄像头却常常只剩一个“能拍到”的按钮：没有实时滤镜，没有像样的参数面板，双摄要装两套软件，拍完还得自己去文件夹里翻。

Frame Cam 想补上这块空白：**电脑也应该有一台像相机一样工作的摄像头应用。** 它不是把手机界面截图放大，而是按桌面鼠标和键盘的操作习惯重新组织：左侧滤镜、中心取景、右侧模式与快门、顶部参数一点即开，设置与帮助随时可调用。

### 1.4.0 主要能力

- **五种界面语言**：简体中文、English、한국어、繁體中文、Русский。
- **26 个实时滤镜**：原片、黑白、硬黑白、胶片、冷调、暖调、青橙、樱粉、褪色、霓虹、夜视、红外、金时、暮色、秋日等；强度默认 **80**。
- **拍摄最高 40×，录像最高 20×**：优先调用摄像头硬件变焦；硬件不支持时自动退回数码裁切，并在界面中说明。
- **三种模式**：拍摄、录像、双摄。双摄可两路同时预览、同时录制；照片可拼成一张，录像可合并成一个文件或两路分别出片。
- **顶部参数条**：画幅、格式、连拍张数、色温、曝光、设备、自动模式。点一下展开，再点一下收起；曝光改为可拖动进度条。
- **点击画面对焦**：鼠标点取景区任意位置，摄像头支持区域对焦时直接下发；不支持时保留软件行为并给出状态提示。
- **双摄缺失保护**：只识别到一台摄像头时，双摄仍可点击，但进入黑色提示页：“暂未识别到第2个USB口，请正确插入第2个USB即可使用。”不会闪退。
- **设置页左侧胶囊导航**：通用、外观、语言、功能、关于；窗口和面板做轻度圆角与沉浸光感，不做过度圆润。
- **关闭后驻留托盘**：关闭主窗口后继续在后台运行；托盘右键可拍照、打开设置、退出。
- **检查更新**：设置 → 关于 → 检查更新，显示进度条；发现新版本后出现“查看新版本”入口。
- **帮助问号**：标题栏“设置”旁新增帮助按钮，点开是 10 张功能说明卡，从连接摄像头到出片全部覆盖。

### 适合谁

- 需要给电脑接 USB 摄像头、外接镜头、采集卡做直播或录课的人。
- 想用桌面大屏取景、精准调色温和曝光，而不是在手机小屏上盲猜的人。
- 需要双摄同时预览、同时留档，但不想开两套软件的人。
- 想要一个“打开就能拍”的本地工具，不希望素材先上传云端的人。

### 快速开始

1. 下载 Release 中的 Windows 压缩包，解压到 `D:\FrameLab\apps\FrameCam` 或任意非系统目录。
2. 双击 `FrameCam.exe`。首次启动会自动扫描系统摄像头。
3. 若没有画面，点顶部“USB 2.0 Camera / 切换”打开设备面板，选择正确摄像头。
4. 左侧选滤镜，右侧选“拍摄 / 录像 / 双摄”，按右下大快门。
5. 文件默认保存到“设置 → 通用 → 保存目录”，可在设置里改到自己的素材盘。

### 界面地图

| 区域 | 内容 | 操作 |
| --- | --- | --- |
| 顶部左侧 | 画幅、格式、连拍 | 点击展开下拉，再点收起 |
| 顶部中间 | 色温、曝光 | 色温展开后可选；曝光为可拖动进度条 |
| 顶部右侧 | 设备切换、自动模式 | 打开黑色圆角设备面板，选择摄像头 |
| 左侧 | 滤镜列表、强度 | 滚轮滑动；强度默认 80 |
| 中央 | 实时取景、三分线、水平仪 | 点击画面对焦 |
| 右侧 | 变焦、录像、拍摄、双摄 | 拍摄 40× / 录像 20× |
| 右下 | 大快门 | 单击拍照；录像模式下开始/停止 |
| 底部 | 分辨率、帧率、格式、状态 | 只读状态区 |

### 拍摄、录像、双摄

- **拍摄**：单击右下快门。连拍张数在顶部“1 张 / 快门”里选 1–5 张。
- **录像**：右侧点“录像”，快门变成录制/停止；状态区显示时长与帧率。
- **双摄**：需要两台系统可识别的摄像头。第二台未插入时进入黑色提示页，不会崩溃；插好后再次点击即可。
- **双摄输出**：照片默认拼成一张；录像可在“合并”与“分别”之间选择。

### 文件与参数

- 静态图支持 **JPG / PNG / WEBP**，当前格式显示在顶部第二个胶囊。
- 录像编码为 **H.264**，码率与质量在设置中调整。
- 拍摄文件默认保存到 `Pictures\FrameCam`，可在“设置 → 通用”修改。
- 文件名遵循 `FRAMECAM_{yyyyMMdd}_{hhmmss}` 模式；可在设置中查看当前规则。
- 滤镜强度、曝光、色温、对比度、饱和度等参数只影响当前画面，不修改原始摄像头驱动。

### 设置与帮助

设置页使用左侧胶囊导航：

- **通用**：保存目录、默认摄像头、重新扫描。
- **外观**：深色 / 浅色 / 跟随系统；果冻紫、白色经典、深色经典三种快门质感。
- **语言**：简体中文、English、한국어、繁體中文、Русский，切换后立即生效。
- **功能**：快门声音、九宫格辅助线、水平仪、直方图、拍摄降噪、关闭后驻留托盘、点击画面对焦。
- **关于**：当前版本、检查更新、打开官网、打开 GitHub、实时日志。

标题栏“设置”旁边的 **?** 是完整帮助页，共 10 张卡片，按“连接摄像头 → 拍摄与录像 → 双摄 → 变焦 → 顶部参数 → 滤镜 → 托盘 → 更新 → 快捷键 → 故障排查”组织。

### 检查更新

“设置 → 关于 → 检查更新”会真实请求版本信息，界面显示进度条。发现新版本后，检查按钮旁出现“查看新版本”；点击后打开发布页，不会在后台偷偷下载安装。

### 托盘与后台

默认开启“关闭后驻留托盘”。关闭主窗口后进程仍在后台，托盘图标右键菜单提供：

- 拍照
- 打开设置
- 退出

这样可以在不重新打开主窗口的情况下快速拍一张，也可以随时回到设置页。需要彻底退出时使用托盘“退出”。

### 快捷键

| 动作 | 默认快捷键 |
| --- | --- |
| 拍照 | `Ctrl+Enter` |
| 拍照模式 | `Ctrl+1` |
| 录像模式 | `Ctrl+2` |
| 双摄模式 | `Ctrl+3` |
| 上一个滤镜 | `Ctrl+Up` |
| 下一个滤镜 | `Ctrl+Down` |
| 放大 | `Ctrl+=` |
| 缩小 | `Ctrl+-` |
| 镜像 | `Ctrl+M` |

快捷键可在“设置 → 通用 → 快捷键”中重新绑定；若与系统或其他软件冲突，以设置页保存的组合为准。

### 技术边界（请先读）

Frame Cam 是**直接驱动摄像头的桌面取景与记录工具**，不是计算摄影软件。

- 实际清晰度取决于摄像头、镜头、对焦、光线、USB 带宽和驱动上报的格式；软件不会把 720p 摄像头凭空变成 4K。
- 40× / 20× 是界面允许的上限。硬件变焦优先；硬件不支持时是数码裁切，倍率越高越软，这是物理限制。
- 点击对焦需要摄像头支持区域对焦；不支持时不会伪造“对焦成功”。
- 双摄需要两台独立摄像头；同一台摄像头的多个输出不能当作两台用。
- 当前版本不做降噪、超分、换天或人物美颜；拍到什么，就记录什么。
- 部分 USB 2.0 摄像头只上报少量格式，界面“设备能力”会如实显示“可选格式 0 种 / 硬件变焦 不支持”，这是设备能力，不是软件故障。

### 故障排查

| 现象 | 处理 |
| --- | --- |
| 打开后没有画面 | 顶部“设备切换”里重新选摄像头；确认没有被其他软件占用 |
| 双摄黑屏提示 | 正常保护页；插好第二台 USB 摄像头后再次点击双摄 |
| 画面很糊 | 先检查镜头是否对焦、USB 是否插在高速口、当前格式是否过低 |
| 无法 40× | 摄像头不支持硬件变焦时只能数码裁切；高倍率会变软 |
| 关闭后找不到软件 | 默认驻留托盘，右键托盘图标选择“退出”或“打开设置” |
| 设置打不开 | 托盘右键“设置”仍可调用；也可删除 `%LOCALAPPDATA%\FrameCam\settings.json` 后重启恢复默认 |
| 更新检查失败 | 检查网络；更新检查只请求版本信息，不影响拍摄 |

完整中文说明书见 [FrameCam-Manual-zh-CN.md](FrameCam-Manual-zh-CN.md)。

---

## English

### Why a desktop version?

Phones have had a “pro camera” mode for years: filters, white balance, exposure, zoom, shutter and dual cameras in one screen. On a PC, the webcam often gets one job — prove that you are online. There is no live filter stack, no proper parameter panel, dual cameras need two apps, and the files end up somewhere you have to hunt for.

Frame Cam fills that gap: **a PC deserves a camera app that behaves like a camera.** It is not a phone UI stretched onto a monitor. It is arranged for mouse and keyboard: filters on the left, a large preview in the centre, modes and shutter on the right, parameter chips that open and close with one click, and settings and help always within reach.

### What’s in 1.4.0

- **Five UI languages**: Simplified Chinese, English, Korean, Traditional Chinese, Russian.
- **26 live filters**: Neutral, Mono, Mono HC, Film, Cool, Warm, Teal/Orange, Sakura, Fade, Neon, Noir, Infrared, Golden Hour, Dusk, Autumn and more. Filter strength defaults to **80**.
- **Photo zoom up to 40×, video up to 20×**: hardware zoom is tried first; when the camera cannot do it, Frame Cam falls back to a digital crop and says so.
- **Three modes**: Photo, Video, Dual. Dual previews and records two cameras at once; stills can be combined into one image, videos can be merged or written as two files.
- **Top parameter bar**: aspect ratio, format, burst count, colour temperature, exposure, device and auto mode. Click once to open, click again to close. Exposure is a draggable slider.
- **Click-to-focus**: click anywhere in the preview. Region AF is sent to the camera when supported; otherwise the app keeps a software behaviour and reports the state instead of pretending.
- **Dual-camera guard**: with only one camera, Dual is still clickable and opens a black notice — “Second USB camera not detected. Plug it in correctly to use Dual.” No crash.
- **Capsule navigation in Settings**: General, Appearance, Language, Features, About. Windows and panels use restrained rounding and an immersive glow, not bubble-shaped UI.
- **Close to tray**: closing the main window keeps Frame Cam running. The tray menu offers Photo, Settings and Exit.
- **Check for updates**: Settings → About → Check update shows a progress bar; when a new version exists, a “View new version” entry appears.
- **Help button**: a question mark next to Settings opens ten feature cards, from connecting a camera to exporting a file.

### Who it is for

- People using a USB camera, external lens or capture card for livestreaming, recording or teaching.
- People who want a large desktop preview and precise white balance/exposure instead of guessing on a phone.
- People who need two cameras previewed and archived at the same time without opening two apps.
- People who want a local, open-and-shoot tool and do not want footage uploaded to a cloud first.

### Quick start

1. Download the Windows archive from Releases and unpack it to `D:\FrameLab\apps\FrameCam` or any non-system folder.
2. Run `FrameCam.exe`. The first launch scans the cameras Windows exposes.
3. If the preview is empty, click the “USB 2.0 Camera / Camera” chip at the top and pick the right device.
4. Choose a filter on the left, choose Photo / Video / Dual on the right, then press the large shutter.
5. Files go to Settings → General → Save folder. Change it to your footage drive if needed.

### Screen map

| Area | Contents | Interaction |
| --- | --- | --- |
| Top left | Aspect ratio, format, burst | Click to open, click again to close |
| Top middle | White balance, exposure | White balance list; exposure slider |
| Top right | Device switch, auto mode | Opens the black rounded device panel |
| Left | Filter list and strength | Scroll; strength defaults to 80 |
| Centre | Live preview, grid, level | Click to focus |
| Right | Zoom, Video, Photo, Dual | Photo 40× / Video 20× |
| Bottom right | Large shutter | Tap to shoot; start/stop in Video |
| Bottom | Resolution, fps, format, status | Read-only status area |

### Photo, video and dual

- **Photo**: tap the shutter. Burst count is selected from the top “1 frame / Shutter” chip, 1–5 frames.
- **Video**: select Video on the right; the shutter becomes record/stop. Duration and fps are shown in the status area.
- **Dual**: requires two cameras that Windows can enumerate independently. If the second camera is missing, Frame Cam shows a black notice instead of crashing; plug it in and try again.
- **Dual output**: stills are combined into one image; video can be merged into one file or written as two separate files.

### Files and parameters

- Stills support **JPG / PNG / WEBP**; the current format is the second chip at the top.
- Video is encoded as **H.264**; bitrate and quality are configurable in Settings.
- By default files go to `Pictures\FrameCam`; change it in Settings → General.
- File names follow `FRAMECAM_{yyyyMMdd}_{hhmmss}`; the current rule is shown in Settings.
- Filter strength, exposure, white balance, contrast and saturation affect the live pipeline, not the camera driver.

### Settings and help

Settings uses a capsule navigation rail:

- **General**: save folder, default camera, rescan.
- **Appearance**: dark / light / follow system; Jelly Purple, White Classic and Deep Classic shutter styles.
- **Language**: Simplified Chinese, English, Korean, Traditional Chinese, Russian; applied immediately.
- **Features**: shutter sound, rule-of-thirds grid, level, histogram, capture denoise, keep in tray, click-to-focus.
- **About**: version, check update, website, GitHub, live log.

The **?** next to Settings opens the full help page: ten cards covering camera connection, photo/video, dual, zoom, top parameters, filters, tray, updates, shortcuts and troubleshooting.

### Check for updates

Settings → About → Check update makes a real version request and shows a progress bar. When a new version exists, “View new version” appears next to the button. It opens the release page; it does not silently download or install anything.

### Tray and background

“Keep running in tray” is on by default. Closing the main window leaves the process running. The tray context menu offers:

- Photo
- Settings
- Exit

That means you can take a quick shot without reopening the full window, or return to Settings at any time. Use Exit when you want the process to stop.

### Shortcuts

| Action | Default |
| --- | --- |
| Photo | `Ctrl+Enter` |
| Photo mode | `Ctrl+1` |
| Video mode | `Ctrl+2` |
| Dual mode | `Ctrl+3` |
| Previous filter | `Ctrl+Up` |
| Next filter | `Ctrl+Down` |
| Zoom in | `Ctrl+=` |
| Zoom out | `Ctrl+-` |
| Mirror | `Ctrl+M` |

Shortcuts can be rebound in Settings → General → Shortcuts. If a combination conflicts with Windows or another app, the value saved in Settings is what Frame Cam uses.

### Technical boundaries

Frame Cam is a **direct desktop viewfinder and recorder** for cameras. It is not computational photography.

- Real sharpness depends on the camera, lens, focus, light, USB bandwidth and the formats reported by the driver. The app does not turn a 720p camera into 4K by inventing detail.
- 40× / 20× are UI ceilings. Hardware zoom is used first; without it, the app digitally crops and the image softens at high magnification. That is physics, not a bug.
- Click-to-focus requires region AF support. When the camera does not support it, the app does not fake a successful lock.
- Dual requires two independent cameras. Multiple streams from one camera do not count as two.
- This version does not ship denoise, upscaling, sky replacement or face beautification. It records what the camera gives it.
- Some USB 2.0 cameras report very few formats. The Features page will honestly show “0 formats / hardware zoom unsupported”; that is the device capability, not an app failure.

### Troubleshooting

| Symptom | Fix |
| --- | --- |
| No preview | Use the top device chip to reselect the camera; make sure no other app holds it |
| Dual shows a black notice | That is the guard page; connect the second USB camera and click Dual again |
| Image is soft | Check lens focus, use a high-speed USB port, and confirm the current format |
| 40× is not available | Without hardware zoom the app can only crop digitally; high zoom will soften |
| Cannot find the app after closing | It stays in the tray by default; right-click the tray icon and choose Exit or Settings |
| Settings will not open | The tray menu can still open Settings; or remove `%LOCALAPPDATA%\FrameCam\settings.json` and restart |
| Update check fails | Check the network; the check only requests version metadata and never blocks capture |

Full English manual: [FrameCam-Manual-en.md](FrameCam-Manual-en.md).

---

## Source code / 源码

- **Windows desktop (WPF, C#)**：<https://github.com/jie837-prog/FrameCam/tree/main/src/FrameCam>
- **Android (Kotlin)**：<https://github.com/jie837-prog/FrameCam/tree/main/src/FrameCamMobile>
- 本仓库公开 1.4.0 桌面版源码与配套 Android 工程源码；不发布 APK。
- This repository publishes the 1.4.0 desktop source and the matching Android project source. No APK binary is published.

## Documentation

- [简体中文完整说明书 / Full manual (Chinese)](FrameCam-Manual-zh-CN.md)
- [English full manual](FrameCam-Manual-en.md)
- [隐私与截图说明 / Privacy and screenshot policy](PRIVACY.md)
- [版本记录 / Release notes](RELEASE-NOTES-1.4.0.md)

## Screenshots

| Main UI (Chinese) | Main UI (English) |
| --- | --- |
| ![Chinese main UI](main-zh.png) | ![English main UI](main-en.png) |

| Settings · Appearance | Settings · Language |
| --- | --- |
| ![Appearance settings](settings-appearance-en.png) | ![Language settings](settings-language-en.png) |

| Settings · About | 中文设置 · 关于 |
| --- | --- |
| ![About settings](settings-about-en.png) | ![中文关于页](settings-about-zh.png) |

All preview imagery is synthetic. No real camera footage, people or personal rooms are shown.

## Privacy

- Screenshots in this repository use a fictional demo landscape in the preview area. The original capture screenshots are not published.
- Frame Cam processes capture locally and writes files to the folder you choose.
- The update checker only requests version information; it does not upload footage, camera frames or file names.
- No analytics, no account system, no cloud gallery in this release.
- See [PRIVACY.md](PRIVACY.md) for the full statement.

## Build and distribution

This repository distributes the **Windows desktop build only**. The Android APK is not part of this repository and is not linked from Releases. The Windows package contains `FrameCam.exe` plus its self-contained runtime files; extract the whole folder, not just the EXE, or the app will not start.

## Credits

Designed and developed by **唐熙杰 / TXJ**, **极帧社 FrameLab FY**.  
Camera pipeline, WPF interface, five-language UI and release packaging by FrameLab FY.

防伪标识 / Anti-counterfeit mark: `TXJ-D11M12Y50-VORTEX-FRAMELABFY-DLZS-PYI`

© 2026 极帧社 FrameLab FY. All rights reserved.
