# Frame Cam 1.4.0 — Release Notes

**Release date:** 2026-12-24  
**Platform:** Windows 10 / 11, 64-bit  
**Package:** `FrameCam-1.4.0-win64.zip`  
**Size:** 42,558,888 bytes (40.6 MiB)

---

## 中文

### 本版重点

Frame Cam 1.4.0 是一次“把它做得更像一台真正的桌面相机”的升级。

- 拍照变焦最高 **40×**，录像最高 **20×**；优先使用摄像头硬件变焦，硬件不支持时再退回数码裁切。
- 新增 **繁體中文** 与 **Русский**；连同简体中文、English、한국어，共五种界面语言。
- 标题栏“设置”旁新增 **?** 帮助按钮，点开是 10 张功能说明卡。
- 顶部参数条改为**点一下展开，再点一下收起**；曝光由点击步进改为**可拖动进度条**。
- 关闭主窗口后**继续驻留托盘**；托盘右键提供拍照、设置、退出。
- 点击取景区任意位置即可尝试对焦；摄像头支持区域 AF 时直接下发。
- 只识别到一台摄像头时，双摄仍可点击，进入黑色提示页，不再闪退。
- 滤镜强度默认 **80**；窗口、参数面板、设备面板和双摄提示页做轻度圆角并加入沉浸光感。
- 检查更新显示进度条；发现新版本后出现“查看新版本”入口。

### 修复与稳定性

- 修复俄语、繁体中文下部分滤镜名、设备状态和空画面提示仍显示中文的问题。
- 26 个滤镜补齐五种语言名称；切换语言后滤镜列表即时刷新。
- 双摄缺失改为可恢复的提示页，不会把主界面留在不可返回的状态。
- 关闭主窗口不再直接结束进程，托盘状态与设置页入口保持一致。

### 分发说明

- 本仓库只分发 **Windows 桌面版**，不包含 Android APK。
- 压缩包内是 `FrameCam.exe` 加运行文件；请整目录解压，不要只取 EXE。
- 取景清晰度取决于摄像头、镜头、对焦、光线、USB 带宽与驱动上报格式，本版不做 AI 超分或 AI 降噪。

---

## English

### Highlights

Frame Cam 1.4.0 is the release that makes the app behave more like a real desktop camera.

- Photo zoom up to **40×**, video up to **20×**; hardware zoom is tried first, with a digital crop fallback.
- Added **Traditional Chinese** and **Russian**, bringing the UI to five languages alongside Simplified Chinese, English and Korean.
- A **?** help button next to Settings opens ten feature cards.
- Top parameter chips now **toggle open/close**; exposure is a **draggable slider** instead of click-to-step.
- Closing the main window keeps Frame Cam **in the tray**; the tray menu offers Photo, Settings and Exit.
- Click anywhere in the preview to attempt focus; region AF is sent when the camera supports it.
- With only one camera, Dual stays clickable and opens a black notice instead of crashing.
- Filter strength defaults to **80**; window, parameter panels, device panel and Dual notice use restrained rounding and an immersive glow.
- Check update shows a progress bar; when a new version exists, “View new version” appears.

### Fixes and stability

- Fixed Russian and Traditional Chinese screens where some filter names, device status and empty-preview notices still appeared in Chinese.
- All 26 filters now have five-language names; switching language refreshes the filter list immediately.
- A missing second camera now produces a recoverable notice page rather than leaving the UI in a dead state.
- Closing the main window no longer terminates the process; tray state and the Settings entry stay consistent.

### Distribution

- This repository distributes the **Windows desktop build only**. No Android APK is included.
- The archive contains `FrameCam.exe` plus runtime files. Extract the whole folder; do not take the EXE alone.
- Preview sharpness depends on the camera, lens, focus, light, USB bandwidth and driver-reported formats. This release does not add AI upscaling or AI denoise.

---

## Assets

| File | Description |
| --- | --- |
| `FrameCam-1.4.0-win64.zip` | Windows x64 self-contained desktop package |
| `main-zh.png` | Chinese main UI, AI-generated demo landscape |
| `main-en.png` | English main UI, AI-generated demo landscape |
| `FrameCam-Manual-zh-CN.md` | Chinese manual |
| `FrameCam-Manual-en.md` | English manual |

All preview imagery in the published screenshots is synthetic. See [PRIVACY.md](PRIVACY.md).

© 2026 FrameLab FY. All rights reserved.
