# Frame Cam 1.4.0 — Complete Manual (English)

**Frame Cam**  
FrameLab FY · TXJ  
Version 1.4.0 (2026-12-24)  
Platform: Windows 10 / 11, 64-bit

---

## Contents

1. What Frame Cam is
2. Requirements and installation
3. First launch and camera connection
4. Main window layout
5. Top parameter bar
6. Filters and strength
7. Modes, zoom and shutter
8. Photo capture
9. Video recording
10. Dual camera
11. Click-to-focus
12. Files and naming
13. Settings
14. Help
15. Tray and background running
16. Check for updates
17. Shortcuts
18. Troubleshooting
19. Technical boundaries
20. Privacy
21. Release notes
22. About FrameLab FY

---

## 1. What Frame Cam is

Phones have had a pro camera mode for years: live filters, white balance, exposure, zoom, shutter and dual cameras on one screen. On a PC, the webcam often gets one job — prove that you are online. Parameters live in a driver utility, filters need another app, dual cameras need two programs, and the files end up in a folder you have to hunt for.

Frame Cam is a **desktop camera for Windows**. It brings the familiar language of a phone camera to the PC, but reorganises it for mouse and keyboard: filters on the left, a large preview in the centre, modes and shutter on the right, and parameter chips that open with one click. The goal is not to stretch a phone UI across a monitor. The goal is to make a PC camera behave like a camera.

Frame Cam is local. Preview, filters, photo, video and file writing all happen on the machine. There is no cloud gallery, no account requirement, and no upload of camera frames.

---

## 2. Requirements and installation

### 2.1 Requirements

- Windows 10 or Windows 11, 64-bit.
- A built-in webcam, USB camera, USB capture device or UVC camera that Windows can enumerate.
- At least 200 MB of free disk space for the app and cache.
- A writable folder for photos and video.

### 2.2 Installation

1. Download the Windows archive from GitHub Releases or the official website.
2. Extract it to a non-system folder, for example `D:\FrameLab\apps\FrameCam`.
3. Run `FrameCam.exe`.
4. The first launch scans the cameras Windows exposes and creates a local settings file.

The release is a self-contained desktop package: `FrameCam.exe` plus runtime files. **Do not move the EXE out on its own** or it will not start. Extract the whole folder.

### 2.3 Uninstall

Frame Cam installs no service and no startup task. Exit the tray process, then delete the program folder. To remove personal settings as well, delete:

`%LOCALAPPDATA%\FrameCam\settings.json`

By default, captures live in `Pictures\FrameCam`. Back them up or delete them separately.

---

## 3. First launch and camera connection

### 3.1 Automatic scan

At startup, Frame Cam enumerates the cameras Windows can see. With one camera it goes straight to the preview. With several, it prefers the device that last connected successfully.

### 3.2 If the preview is empty

Check in this order:

1. Does the device chip show `USB 2.0 Camera` or a specific camera name?
2. Click the chip to open the black rounded device panel and confirm at least one device is listed.
3. If the list is empty, check the USB connection, whether another app holds the camera, and the driver.
4. If the camera was just plugged in, use “Rescan” in the device panel.

### 3.3 Device panel

The device panel uses a black rounded surface and lists:

- device name
- USB index
- whether it is the current main camera

Click a device to switch. The preview rebuilds briefly during the switch; that is normal.

---

## 4. Main window layout

The main window has six areas:

| Area | Contents | Notes |
| --- | --- | --- |
| Top left | Aspect ratio, format, burst | Three chips; click to open |
| Top middle | White balance, exposure | List for WB; slider for exposure |
| Top right | Device, auto mode | Device panel and auto parameters |
| Left | Filter names and strength | Scrollable; strength defaults to 80 |
| Centre | Live preview, grid, level | Click to focus |
| Right | Zoom, Video, Photo, Dual | Mode and zoom controls |
| Bottom right | Large shutter | Photo or start/stop video |
| Bottom | Resolution, fps, format, status | Read-only status area |

The UI uses restrained rounding and an immersive glow: window edges, parameter panels, the device panel and the Dual notice have soft corners without turning into bubble-shaped UI. The target is “a polished desktop tool”, not “a phone theme”.

---

## 5. Top parameter bar

Every chip follows one rule: **click once to open, click again to close.** You do not need to click empty space, and you do not need to hunt for a close button.

### 5.1 Aspect ratio

Click the `16:9` chip to choose the output aspect ratio. The crop and final photo shape follow the selection. The preview is re-laid out after the change.

### 5.2 Format

Click the `JPG` chip to choose the still format:

- JPG: small files, broad compatibility.
- PNG: lossless, good for post-processing.
- WEBP: a balance between size and quality.

### 5.3 Burst

Click `1 frame / Shutter` to choose how many frames one shutter press captures, from 1 to 5. Burst writes several files in sequence; names advance by time.

### 5.4 White balance

Click the `5600K` chip to open the white balance list. The selection applies live. White balance corrects a cool or warm cast; it does not rewrite camera driver values.

### 5.5 Exposure

Exposure is a **draggable slider**, not a click-to-step control. Drag left or right to change brightness. It affects the live render only.

### 5.6 Device

Click the device chip to open the black device panel. Pick a camera to make it the main camera, or start Dual from the same panel.

### 5.7 Auto mode

The auto entry hands current parameters back to the automatic strategy. Different cameras support different capabilities; the UI reports the actual state rather than pretending an auto lock succeeded.

---

## 6. Filters and strength

### 6.1 Filter list

The left side is a vertical capsule list; use the mouse wheel to scroll. Version 1.4.0 includes 26 filters:

Neutral, Mono, Mono HC, Film, Cool, Warm, Teal / Orange, Sakura, Fade, Neon, Noir, Infrared, Golden Hour, Dusk, Autumn, Bleach, Olive, Ice, Steel, Pastel, Candy, Velvet, Sepia, Pacific, Cyber, Mint.

A filter changes colour and contrast relationships. It does not replace the sky, swap a face or generate new content.

### 6.2 Strength

Filter strength defaults to **80**. Drag the “Strength” slider on the left from 0 to 100. At 0 the image is close to neutral; at 100 the filter is at its strongest.

### 6.3 Filter names and language

Filter names follow the UI language. Simplified Chinese, English, Korean, Traditional Chinese and Russian all have localised names. Switching language refreshes the list immediately; no restart is needed.

---

## 7. Modes, zoom and shutter

The right column contains, from top to bottom:

- zoom slider
- Video
- Photo
- Dual
- the large shutter at the bottom right

### 7.1 Zoom

- Photo: up to **40×**.
- Video: up to **20×**.
- Hardware zoom is tried first.
- If the camera cannot zoom in hardware, Frame Cam falls back to a digital crop and reports it.
- Softness at high magnification is a physical limit, not deliberate compression.

### 7.2 Modes

- **Photo**: still mode; one click on the shutter captures a photo.
- **Video**: one click starts recording, another stops.
- **Dual**: two cameras previewed and recorded at the same time.

Switching modes changes the right-hand button state and the status line. It does not reset filters or exposure.

### 7.3 Large shutter

The large shutter at the bottom right is the main capture control. A single mouse click is enough; no long press. In Video mode the same button becomes record/stop.

---

## 8. Photo capture

1. Confirm the preview, device, aspect ratio and format.
2. Choose the burst count at the top (1–5).
3. Choose a filter and strength.
4. Click the large shutter.
5. The status area confirms the save; the file goes to Settings → General → Save folder.

The photo applies the current filter, exposure, white balance and aspect crop. It does not change camera driver values, and the preview thumbnail is not saved as the final image.

---

## 9. Video recording

1. Select Video on the right.
2. Check the resolution, frame rate and codec in the status area.
3. Click the shutter to start.
4. Click it again to stop.
5. The status area shows duration; the file is written to the save folder.

Video is encoded as H.264; bitrate and quality are set in Settings. You can adjust filters and exposure while recording, but a heavily loaded machine may drop frames.

---

## 10. Dual camera

### 10.1 Requirement

Dual needs two cameras that Windows can enumerate independently. Multiple streams from one camera do not count as two cameras.

### 10.2 Normal flow

1. Connect the second USB camera.
2. Confirm both cameras appear in the top device panel.
3. Select Dual on the right.
4. Both previews appear.
5. Stills can be combined into one image; video can be merged or written as two files.

### 10.3 With only one camera

Dual remains clickable. It opens a black notice:

> Second USB camera not detected. Plug it in correctly to use Dual.

This is a guard page, not a crash. Connect the second camera and click Dual again. The notice has a back entry to single-camera mode.

### 10.4 Dual output

- **Photo**: two frames combined into one image.
- **Video · Merge**: left and right combined into one file.
- **Video · Separate**: one file per camera.

---

## 11. Click-to-focus

Click anywhere in the central preview. Frame Cam tries to convert that point into camera region-AF coordinates.

- If the camera supports region AF, the focus command is sent.
- If it does not, the app keeps a software behaviour and reports the state; it does not fake a successful lock.
- Availability also depends on the driver, lens and current resolution.

Click-to-focus is on by default. Turn it off in Settings → Features → Click-to-focus.

---

## 12. Files and naming

### 12.1 Default folder

`C:\Users\<user>\Pictures\FrameCam`

Change it in Settings → General → Save folder, for example `D:\FrameLab\Footage\FrameCam`. Click Apply after the change.

### 12.2 File names

Default rule:

`FRAMECAM_{yyyyMMdd}_{hhmmss}`

Example:

`FRAMECAM_20261224_142635.jpg`

A burst within the same second gets a sequence suffix so files do not overwrite each other.

### 12.3 Video files

Video uses the current codec and quality settings. Dual merge and separate outputs include a marker in the file name.

---

## 13. Settings

Settings uses a capsule navigation rail with five pages.

### 13.1 General

- Save folder
- Apply
- Open folder
- Default camera
- Rescan
- Shortcuts

### 13.2 Appearance

- Theme: Dark / Light / Follow system
- Shutter style: Jelly Purple / White Classic / Deep Classic

Appearance affects the UI and shutter only, not the preview image.

### 13.3 Language

Five languages side by side:

- 中文
- English
- 한국어
- 繁體中文
- Русский

Applied immediately. The navigation rail, top parameters, filter names, device status and empty-preview notice all follow the language.

### 13.4 Features

- Shutter sound
- Rule-of-thirds grid
- Level
- Histogram
- Capture denoise
- Keep running in tray
- Click-to-focus

The “Current device capability” block below shows the device name, interface, number of supported formats, hardware zoom and fill-light support. It reports what the camera actually offers, not an artificial app limit.

### 13.5 About

- Current version
- Check update
- Website
- GitHub
- Live log
- Changelog

---

## 14. Help

A **?** button sits to the right of Settings in the title bar. It opens the full help page with ten cards:

1. Connecting a camera
2. Photo and video
3. Dual: two cameras at once
4. Zoom: 40× photo / 20× video
5. Top parameters: click to open, click to close
6. Filters and strength
7. Tray and background
8. Check for updates
9. Shortcuts
10. Troubleshooting

The help page scrolls and has a close button. It can be opened at any time without leaving the capture flow.

---

## 15. Tray and background running

“Settings → Features → Keep running in tray” is on by default.

- Close the main window: the process keeps running and the icon stays in the notification area.
- Left-click the tray icon: bring the main window back.
- Right-click: Photo, Settings, Exit.
- To stop completely: tray → Exit.

This lets you take a quick shot without reopening the main window, and open Settings whenever needed. If you “lose” the app after closing it, check the tray before assuming a crash.

---

## 16. Check for updates

Path: Settings → About → Check update.

1. Click “Check update”.
2. A progress bar shows the version request in progress.
3. If already current, the app reports the current version.
4. If a new version exists, “View new version” appears next to the button.
5. Click it to open the release page.

The check only requests version metadata. It does not upload captures and does not install anything silently.

---

## 17. Shortcuts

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

Rebind in Settings → General → Shortcuts: click the entry, then press the new combination. If the combination is already used, Frame Cam clears the conflicting assignment so one key does one action.

---

## 18. Troubleshooting

### 18.1 Black or empty preview

- Does the top device chip show a specific camera?
- Is another app holding the camera (WeChat, DingTalk, a browser, a streaming tool)?
- Try another USB port and check the cable.
- Open the device panel and click Rescan.
- Check Settings → Features → Current device capability to see whether Windows reports any formats.

### 18.2 Dual opens a black notice

That is the guard page, meaning the second camera is not detected. Check:

- the second camera is connected;
- it is a separate camera, not another stream from the same device;
- two devices appear in the device panel;
- click Dual again after connecting.

### 18.3 The image is soft

- Check manual focus on the lens or camera.
- Avoid a low-speed USB hub.
- Confirm the current format is not the lowest resolution.
- High digital zoom will soften; that is physics.
- Low light increases noise and smearing.

### 18.4 Cannot reach 40×

40× is the UI ceiling, not a guarantee. Without hardware zoom Frame Cam crops digitally; the higher the magnification, the softer the image.

### 18.5 Cannot find the app after closing

It lives in the tray by default. Open the notification area, right-click the icon and choose Settings or Exit. If the icon is collapsed, expand the hidden-icons area.

### 18.6 Settings will not open

The tray menu can still open Settings. If that fails, exit the process, back up and delete:

`%LOCALAPPDATA%\FrameCam\settings.json`

Restart to restore defaults. The log is at:

`%LOCALAPPDATA%\FrameCam\log.txt`

### 18.7 Update check fails

- Check whether the release page is reachable.
- The check only requests metadata; failure does not block capture.
- Open the release page manually to download a new version.

---

## 19. Technical boundaries

Frame Cam is a direct desktop viewfinder and recorder for cameras. It is not computational photography.

- Sharpness depends on the camera, lens, focus, light, USB bandwidth and the formats reported by the driver.
- The app does not turn a 720p camera into 4K with AI, and it does not invent detail.
- 40× / 20× are UI ceilings; hardware zoom is tried first, otherwise it is a digital crop.
- Click-to-focus needs region AF support; the app does not fake a lock.
- Dual needs two independent cameras.
- This version does not ship AI denoise, AI upscaling, AI sky replacement or face beautification.
- Some USB 2.0 cameras report very few formats. The Features page may honestly show “0 formats / hardware zoom unsupported”. That is the device, not the app.

---

## 20. Privacy

- Every screenshot published in this repository uses an AI-generated fictional mountain lake in the preview area. No real footage is shown.
- The screenshots contain no people, rooms, addresses, file names or account details.
- Frame Cam processes captures locally and writes files to the folder you choose.
- The update checker only requests version metadata; it does not upload frames, file names or capture content.
- This release has no account system, no cloud gallery and no analytics.
- If you publish your own screenshots, check the frame for private content first.

---

## 21. Release notes

### 1.4.0 · 2026-12-24

- Photo zoom up to 40×, video up to 20×, hardware zoom first.
- Added Traditional Chinese and Russian UI languages.
- Added a help question mark in Settings; ten feature cards.
- Top parameters now toggle open/close; exposure is a draggable slider.
- Closing the window keeps Frame Cam in the tray; the tray menu offers Photo, Settings and Exit.
- Click the preview to focus; region AF is sent when the camera supports it.
- Dual shows a black notice instead of crashing when the second camera is missing.
- Default filter strength 80, softer corners and an immersive glow.

### 1.3.1 · 2026-12-23

- Aspect ratio and format chips open a dropdown list instead of cycling.
- Video zoom up to 10×, photo zoom up to 20×.

### 1.3.0 · 2026-12-23

- Dual preview, dual still combination and dual video.
- Filter system and strength control.
- Tray residency and shortcuts.

---

## 22. About FrameLab FY

FrameLab FY is an independent development and visual studio founded by Tang Xijie (TXJ), working on desktop tools, cross-platform apps, Linux customisation and content creation.

- GitHub: <https://github.com/jie837-prog>
- Official website: <https://4m2x6h2yhmrpr.doubao.link/app/app_17ec9jcbwrg>
- Project repository: <https://github.com/jie837-prog/FrameCam>

© 2026 FrameLab FY. All rights reserved.
