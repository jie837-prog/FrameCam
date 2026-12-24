package com.framelab.framecam

import android.content.Intent
import android.content.res.ColorStateList
import android.graphics.Color
import android.graphics.drawable.GradientDrawable
import android.hardware.camera2.CameraCharacteristics
import android.hardware.camera2.CameraManager
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.text.InputType
import android.view.Gravity
import android.view.View
import android.view.ViewGroup
import android.widget.EditText
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import android.widget.Toast
import androidx.appcompat.app.AlertDialog
import androidx.appcompat.app.AppCompatActivity
import androidx.appcompat.widget.SwitchCompat
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import com.framelab.framecam.databinding.ActivitySettingsBinding
import java.net.HttpURLConnection
import java.net.URL
import kotlin.concurrent.thread
import kotlin.math.roundToInt

class SettingsActivity : AppCompatActivity() {

    private lateinit var b: ActivitySettingsBinding
    private lateinit var s: AppSettings
    private lateinit var p: Palette
    private var page = 0

    private val tabs = listOf("set.general", "set.appearance", "set.language", "set.function", "set.about")

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        b = ActivitySettingsBinding.inflate(layoutInflater)
        setContentView(b.root)
        s = AppSettings.get(this)
        UiText.current = s.language
        p = ThemeManager.palette(this, s)

        WindowCompat.setDecorFitsSystemWindows(window, true)
        if (Build.VERSION.SDK_INT >= 30) {
            window.setDecorFitsSystemWindows(false)
            WindowInsetsControllerCompat(window, b.root).apply {
                hide(WindowInsetsCompat.Type.systemBars())
                systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
            }
        }

        b.setTitle.text = UiText.s("set.title")
        b.setSub.text = UiText.s("set.subtitle")
        b.btnDone.text = UiText.s("ui.menuDone")
        b.btnDone.setOnClickListener { finish() }
        b.footerText.text = "极帧社 FrameLab FY · TXJ"

        buildNav()
        showPage(0)
        applyTheme()
    }

    // ── 主题 ───────────────────────────────────────────────────────────

    private fun applyTheme() {
        p = ThemeManager.palette(this, s)
        b.root.setBackgroundColor(p.bg)
        window.setBackgroundDrawable(android.graphics.drawable.ColorDrawable(p.bg))
        window.statusBarColor = p.bg
        window.navigationBarColor = p.bg
        WindowInsetsControllerCompat(window, b.root).isAppearanceLightStatusBars = p.isLight
        WindowInsetsControllerCompat(window, b.root).isAppearanceLightNavigationBars = p.isLight
        b.setTitle.setTextColor(p.text)
        b.setSub.setTextColor(p.dim)
        b.footerText.setTextColor(p.dim)
        b.btnDone.setTextColor(p.text)
        b.btnDone.background = round(p.chip, 12f, p.line)
        buildNav()
        showPage(page)
    }

    private fun buildNav() {
        b.navRow.removeAllViews()
        tabs.forEachIndexed { i, key ->
            val tv = TextView(this)
            tv.text = UiText.s(key)
            tv.textSize = 11.5f
            tv.gravity = Gravity.CENTER
            tv.setPadding(dp(10f), dp(8f), dp(10f), dp(8f))
            val on = i == page
            tv.background = round(if (on) p.accent else p.chip, 19f, if (on) p.accent else p.line)
            tv.setTextColor(if (on) onAccent(p.accent) else p.text)
            val lp = LinearLayout.LayoutParams(-1, dp(38f))
            if (i > 0) lp.topMargin = dp(7f)
            b.navRow.addView(tv, lp)
            tv.setOnClickListener { if (page != i) { page = i; buildNav(); showPage(i) } }
        }
    }

    private fun showPage(index: Int) {
        b.pageHost.removeAllViews()
        when (index) {
            0 -> pageGeneral()
            1 -> pageAppearance()
            2 -> pageLanguage()
            3 -> pageFunction()
            else -> pageAbout()
        }
    }

    // ── 通用 ───────────────────────────────────────────────────────────

    private fun pageGeneral() {
        header(UiText.s("set.general"), "默认摄像头与交互")


        val c2 = card(UiText.s("set.defaultLens"))
        c2.addView(hint("下次启动优先连接这一台"))
        val devHost = LinearLayout(this).apply { orientation = LinearLayout.VERTICAL }
        c2.addView(devHost, matchWidth(top = 10f))
        c2.addView(button("重新扫描", false) { scanDevices(devHost) }, LinearLayout.LayoutParams(-2, -2).also { it.topMargin = dp(10f) })
        scanDevices(devHost)

        val c3 = card("其他")
        c3.addView(switchRow(UiText.s("set.volumeKey"), s.volumeKeyShutter) { s.volumeKeyShutter = it })
        c3.addView(switchRow(UiText.s("set.keepOn"), s.keepScreenOn) { s.keepScreenOn = it })
        c3.addView(switchRow(UiText.s("set.mirror"), s.mirror) { s.mirror = it })

        val c4 = card(UiText.s("set.reset"))
        c4.addView(hint(UiText.s("set.resetTip")))
        c4.addView(button(UiText.s("set.reset"), false) {
            s.resetAll()
            UiText.current = s.language
            applyTheme()
            toast(UiText.s("set.resetDone"))
        }, LinearLayout.LayoutParams(-2, -2).also { it.topMargin = dp(10f) })
    }

    private fun scanDevices(host: LinearLayout) {
        host.removeAllViews()
        val cm = getSystemService(CameraManager::class.java)
        val ids = try { cm.cameraIdList } catch (t: Throwable) { emptyArray<String>() }
        if (ids.isEmpty()) {
            host.addView(hint("未检测到摄像头"))
            return
        }
        val dualPair = concurrentDual(cm, ids)
        ids.forEach { id ->
            val ch = try { cm.getCameraCharacteristics(id) } catch (t: Throwable) { null }
            val facing = when (ch?.get(CameraCharacteristics.LENS_FACING)) {
                CameraCharacteristics.LENS_FACING_FRONT -> "前置"
                CameraCharacteristics.LENS_FACING_BACK -> "后置"
                else -> "外接"
            }
            val flash = ch?.get(CameraCharacteristics.FLASH_INFO_AVAILABLE) == true
            val maxZoom = (ch?.get(CameraCharacteristics.SCALER_AVAILABLE_MAX_DIGITAL_ZOOM) ?: 1f)
            val fps = ch?.get(CameraCharacteristics.CONTROL_AE_AVAILABLE_TARGET_FPS_RANGES)
                ?.maxOfOrNull { it.upper } ?: 0
            val jpeg = ch?.get(CameraCharacteristics.SCALER_STREAM_CONFIGURATION_MAP)
                ?.getOutputSizes(android.graphics.ImageFormat.JPEG)
                ?.maxByOrNull { it.width * it.height }
            val label = "ID $id · $facing · ${jpeg?.width ?: "?"}×${jpeg?.height ?: "?"} · ${fps}fps · ${String.format("%.1f", maxZoom)}×"
            val tv = TextView(this).apply {
                text = label
                textSize = 11f
                setTextColor(if (s.lastDeviceId == id) p.accent else p.text)
                setPadding(dp(12f), dp(9f), dp(12f), dp(9f))
                background = round(if (s.lastDeviceId == id) p.accentSoft else p.chip, 10f, p.line)
            }
            tv.setOnClickListener {
                s.lastDeviceId = id
                s.lastDeviceName = label
                s.defaultLens = if (facing == "前置") "front" else "back"
                scanDevices(host)
                toast("默认摄像头：$label")
            }
            host.addView(tv, matchWidth(top = 6f))
        }
        val dual = TextView(this).apply {
            text = "并发双摄：" + if (dualPair.isNullOrEmpty()) "未声明支持" else dualPair.joinToString(", ")
            textSize = 10.5f
            setTextColor(p.dim)
            setPadding(0, dp(8f), 0, 0)
        }
        host.addView(dual)
    }

    private fun concurrentDual(cm: CameraManager, ids: Array<String>): List<String>? {
        if (Build.VERSION.SDK_INT < 30) return null
        val sets = try { cm.concurrentCameraIds } catch (t: Throwable) { null } ?: return null
        for (set in sets) {
            val back = set.firstOrNull { id ->
                cm.getCameraCharacteristics(id).get(CameraCharacteristics.LENS_FACING) == CameraCharacteristics.LENS_FACING_BACK
            }
            val front = set.firstOrNull { id ->
                cm.getCameraCharacteristics(id).get(CameraCharacteristics.LENS_FACING) == CameraCharacteristics.LENS_FACING_FRONT
            }
            if (back != null && front != null) return listOf(back, front)
        }
        return null
    }

    // ── 外观 ───────────────────────────────────────────────────────────

    private fun pageAppearance() {
        header(UiText.s("set.appearance"), "主题与快门质感")

        val c1 = card(UiText.s("set.theme"))
        c1.addView(segmented(
            listOf("dark" to UiText.s("set.dark"), "light" to UiText.s("set.light"), "system" to UiText.s("set.system")),
            s.themeMode
        ) { v ->
            s.themeMode = v
            applyTheme()
        })
        c1.addView(hint("浅色模式会把整页变白，文字与图标自动反相"))

        val c2 = card(UiText.s("set.shutterStyle"))
        c2.addView(segmented(
            listOf(
                "jelly" to "● " + UiText.s("set.jelly"),
                "white" to "● " + UiText.s("set.white"),
                "dark" to "● " + UiText.s("set.darkClassic")
            ),
            s.shutterStyle
        ) { v ->
            s.shutterStyle = v
            applyTheme()
        })
        val sample = ShutterView(this).apply {
            style = s.shutterStyle
            lightTheme = p.isLight
            layoutParams = LinearLayout.LayoutParams(dp(84f), dp(84f)).also { it.topMargin = dp(14f) }
        }
        c2.addView(sample)
        c2.addView(hint("只改选中态与快门的配色，不影响画面本身；白色经典在黑底上是白字，在浅色下自动变黑"))
    }

    // ── 语言 ───────────────────────────────────────────────────────────

    private fun pageLanguage() {
        header(UiText.s("set.language"), "界面语言")
        val c = card(UiText.s("set.langTip"))
        c.addView(segmented(
            listOf("zh" to "中文", "en" to "English", "ko" to "한국어"),
            s.language
        ) { v ->
            s.language = v
            UiText.current = v
            buildNav()
            showPage(2)
        })
        c.addView(hint("中文 / English / 한국어 — 切换后整个界面立刻生效"))
    }

    // ── 功能 ───────────────────────────────────────────────────────────

    private fun pageFunction() {
        header(UiText.s("set.function"), "取景辅助与设备能力")

        val c1 = card("取景与操作")
        c1.addView(switchRow(UiText.s("set.shutterSound"), s.shutterSound) { s.shutterSound = it })
        c1.addView(switchRow(UiText.s("set.level"), s.levelOn) { s.levelOn = it })
        c1.addView(switchRow(UiText.s("ui.mirror"), s.mirror) { s.mirror = it })
        c1.addView(switchRow(UiText.s("set.volumeKey"), s.volumeKeyShutter) { s.volumeKeyShutter = it })
        c1.addView(switchRow(UiText.s("set.keepOn"), s.keepScreenOn) { s.keepScreenOn = it })
        c1.addView(stepper(UiText.s("set.burst"), s.burst, 1, 5) { s.burst = it })
        c1.addView(stepper("拍照变焦上限", s.photoZoomMax, 1, 20) { s.photoZoomMax = it })
        c1.addView(stepper("录像变焦上限", s.videoZoomMax, 1, 10) { s.videoZoomMax = it })

        val c2 = card("画幅与格式")
        c2.addView(hScroll(segmented(
            listOf("1:1", "3:2", "2:3", "4:3", "3:4", "9:16", "16:9", "9:21", "21:9").map { it to it },
            s.aspectRatio
        ) { s.aspectRatio = it }), matchWidth(top = 10f))
        c2.addView(hScroll(segmented(listOf("JPG" to "JPG", "PNG" to "PNG", "WEBP" to "WEBP"), s.stillFormat) {
            s.stillFormat = it
        }), matchWidth(top = 10f))
        c2.addView(hint("视频编码：H.264 / AVC（CameraX 硬件编码器，双摄合并也复用 H.264）"))
        c2.addView(hScroll(segmented(
            listOf("720P" to "720P", "1080P" to "1080P", "4K" to "4K"),
            s.videoSize
        ) { s.videoSize = it }), matchWidth(top = 10f))
        c2.addView(hScroll(segmented(
            listOf("12" to "12 Mbps", "24" to "24 Mbps", "48" to "48 Mbps"),
            s.videoBitrateMbps.toString()
        ) { s.videoBitrateMbps = it.toInt() }), matchWidth(top = 10f))

        val c3 = card("双摄画面")
        c3.addView(segmented(
            listOf("frontMain" to "前置主画面", "backMain" to "后置主画面"),
            if (s.dualMainFront) "frontMain" else "backMain"
        ) { s.dualMainFront = it == "frontMain" })
        c3.addView(hint("前后摄像头同时取景；主画面全屏，另一路在左下角小窗。点小窗或「主前 / 主后」可来回切换。"))

        val c4 = card(UiText.s("set.capability"))
        val cap = capabilityText()
        c4.addView(TextView(this).apply {
            text = cap
            textSize = 10.5f
            setTextColor(p.text)
            setLineSpacing(dp(4f).toFloat(), 1f)
        }, matchWidth(top = 8f))
    }

    private fun capabilityText(): String {
        val cm = getSystemService(CameraManager::class.java)
        val ids = try { cm.cameraIdList } catch (t: Throwable) { emptyArray<String>() }
        val sb = StringBuilder()
        sb.append(UiText.s("set.capCameras")).append("：").append(ids.size).append(" 台\n")
        ids.forEach { id ->
            val ch = try { cm.getCameraCharacteristics(id) } catch (t: Throwable) { null }
            val facing = when (ch?.get(CameraCharacteristics.LENS_FACING)) {
                CameraCharacteristics.LENS_FACING_FRONT -> "前置"
                CameraCharacteristics.LENS_FACING_BACK -> "后置"
                else -> "外接"
            }
            val flash = ch?.get(CameraCharacteristics.FLASH_INFO_AVAILABLE) == true
            val zoom = (ch?.get(CameraCharacteristics.SCALER_AVAILABLE_MAX_DIGITAL_ZOOM) ?: 1f)
            val fps = ch?.get(CameraCharacteristics.CONTROL_AE_AVAILABLE_TARGET_FPS_RANGES)?.maxOfOrNull { it.upper } ?: 0
            sb.append("· ID ").append(id).append(" ").append(facing)
                .append(" · ").append(if (flash) "闪光灯" + UiText.s("set.capSupported") else "闪光灯" + UiText.s("set.capUnsupported"))
                .append(" · ").append(String.format("%.1f", zoom)).append("×")
                .append(" · ").append(fps).append("fps\n")
        }
        val pair = concurrentDual(cm, ids)
        sb.append(UiText.s("set.capDual")).append("：")
            .append(if (pair.isNullOrEmpty()) UiText.s("set.capUnsupported") else UiText.s("set.capSupported") + " (" + pair.joinToString(" + ") + ")")
            .append("\n")
        sb.append(UiText.s("set.capVideo")).append("：").append(s.videoSize)
            .append(" / ").append(s.videoCodec).append(" / ").append(s.videoBitrateMbps).append(" Mbps\n")
        sb.append("设备：").append(Build.MANUFACTURER).append(" ").append(Build.MODEL)
            .append(" · API ").append(Build.VERSION.SDK_INT)
        return sb.toString()
    }

    // ── 关于 ───────────────────────────────────────────────────────────

    private fun pageAbout() {
        header(UiText.s("set.about"), "版本、更新与链接")

        val c1 = card(UiText.s("set.version"))
        val verRow = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL; gravity = Gravity.CENTER_VERTICAL }
        verRow.addView(badge("v" + versionName(), p.accentSoft, p.accent))
        verRow.addView(badge("arm64-v8a", 0x1422C55E, 0xFF7FE0A8.toInt()), LinearLayout.LayoutParams(-2, -2).also { it.marginStart = dp(6f) })
        c1.addView(verRow, matchWidth(top = 4f))
        c1.addView(hint("Android · 原生 CameraX · 版本号 " + versionName() + " (" + versionCode() + ")"))

        val status = TextView(this).apply { textSize = 10.5f; setTextColor(p.dim); setPadding(0, dp(8f), 0, 0) }
        c1.addView(status)

        val row = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        row.addView(button(UiText.s("set.check"), true) { checkUpdate(status) })
        row.addView(button(UiText.s("set.site"), false) { openUrl("https://4m2x6h2yhmrpr.doubao.link/app/app_17ec9jcbwrg") }, LinearLayout.LayoutParams(-2, -2).also { it.marginStart = dp(8f) })
        c1.addView(row, matchWidth(top = 12f))

        val row2 = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        row2.addView(button(UiText.s("set.repo"), false) { openUrl("https://github.com/jie837-prog") })
        row2.addView(button(UiText.s("set.log"), false) { showLog() }, LinearLayout.LayoutParams(-2, -2).also { it.marginStart = dp(8f) })
        c1.addView(row2, matchWidth(top = 8f))

        val c2 = card(UiText.s("set.changelog"))
        c2.addView(TextView(this).apply {
            text = changelog()
            textSize = 10.5f
            setTextColor(p.text)
            setLineSpacing(dp(4f).toFloat(), 1f)
        }, matchWidth(top = 8f))

        val c3 = card(UiText.s("set.aboutBody"))
        c3.addView(button(UiText.s("set.openSource"), false) { showLicenses() }, LinearLayout.LayoutParams(-2, -2))
    }

    private fun openUrl(url: String) {
        try {
            startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url)))
        } catch (t: Throwable) {
            toast("没有可用的浏览器")
        }
    }

    private fun checkUpdate(status: TextView) {
        status.text = UiText.s("set.checking")
        thread {
            var found: String? = null
            try {
                val conn = (URL("https://4m2x6h2yhmrpr.doubao.link/app/app_17ec9jcbwrg").openConnection() as HttpURLConnection).apply {
                    connectTimeout = 8000
                    readTimeout = 8000
                    requestMethod = "GET"
                }
                val body = conn.inputStream.bufferedReader().use { it.readText() }
                found = Regex("v(1\\.[0-9]+(?:\\.[0-9]+)?)").findAll(body).map { it.groupValues[1] }.maxByOrNull { v ->
                    v.split(".").let { it[0].toInt() * 10000 + it[1].toInt() * 100 + (it.getOrNull(2)?.toInt() ?: 0) }
                }
                conn.disconnect()
            } catch (_: Throwable) {
            }
            runOnUiThread {
                val cur = versionName()
                status.text = when {
                    found == null -> UiText.s("set.checkFail") + " · 当前 v" + cur
                    found == cur -> UiText.s("set.latest") + " · v" + cur
                    else -> UiText.s("set.newer") + "：v" + found + " · 当前 v" + cur
                }
            }
        }
    }

    private fun showLog() {
        val dump = Logs.dump().ifEmpty { UiText.s("set.logEmpty") }
        val tv = TextView(this).apply {
            text = dump
            textSize = 9f
            typeface = android.graphics.Typeface.MONOSPACE
            setTextColor(p.text)
            setPadding(dp(14f), dp(12f), dp(14f), dp(12f))
            setTextIsSelectable(true)
        }
        val sv = ScrollView(this).apply { addView(tv) }
        AlertDialog.Builder(this)
            .setTitle(UiText.s("set.log") + " · " + (Logs.path() ?: ""))
            .setView(sv)
            .setPositiveButton(UiText.s("ui.close"), null)
            .setNeutralButton(UiText.s("set.logShare")) { _, _ ->
                val send = Intent(Intent.ACTION_SEND).apply {
                    type = "text/plain"
                    putExtra(Intent.EXTRA_TEXT, dump)
                }
                startActivity(Intent.createChooser(send, UiText.s("set.logShare")))
            }
            .show()
    }

    private fun showLicenses() {
        val text = "Frame Cam for Android 使用以下开源组件：\n\n" +
                "· AndroidX Core / AppCompat / ConstraintLayout / RecyclerView — Apache-2.0\n" +
                "· AndroidX CameraX (core, camera2, lifecycle, view, video) — Apache-2.0\n" +
                "· Kotlin & kotlinx.coroutines — Apache-2.0\n" +
                "· Google Material Components — Apache-2.0\n\n" +
                "滤镜 LUT、界面与交互为极帧社 FrameLab FY 自制，© 2026 TXJ。"
        AlertDialog.Builder(this)
            .setTitle(UiText.s("set.openSource"))
            .setMessage(text)
            .setPositiveButton(UiText.s("ui.close"), null)
            .show()
    }

    private fun changelog(): String {
        return when (UiText.current) {
            "en" -> "v1.0.7 · long filter capsules on the left, left-hand settings rail, shutter on the right, dual-cam main view + bottom-left PiP, 12MP hardware capture and hardware zoom, pure white UI without purple\n" +
                    "v1.0.6 · landscape three-column layout, white-theme edge fix, photo filename crash fix\n" +
                    "v1.0.0 · Android first release\n" +
                    "· Full parity with desktop Frame Cam: 26 filters, four-parameter grading, 9 aspect ratios, JPG/PNG/WEBP\n" +
                    "· Dual camera: front + back captured together — merged side-by-side or split into two files\n" +
                    "· Real software zoom up to 20x for photos and 10x for video\n" +
                    "· Settings mirror the desktop app: General / Appearance / Language / Functions / About\n" +
                    "· Light theme fills the whole screen; classic-white, classic-dark and jelly shutter finishes\n" +
                    "· Photo mirror, level, grid, burst, timer, volume-key shutter, live log and update check\n\n" +
                    "Desktop history\n" +
                    "v1.3.1 · dropdown aspect/format, 10x/20x zoom, shortcut settings, dark-mode white edge fix\n" +
                    "v1.3.0 · dual-cam collage, real preview zoom, five-page settings, light theme, three shutter finishes\n" +
                    "v1.2.0 · 26 filters, dual preview, three languages\n" +
                    "v1.1.0 · camera stream fix, self-contained EXE"
            "ko" -> "v1.0.7 · 왼쪽 긴 필터 캡슐, 왼쪽 설정 내비게이션, 오른쪽 셔터, 듀얼 메인 화면 + 왼쪽 하단 PIP, 12MP 하드웨어 촬영·하드웨어 줌, 보라색 없는 순백 UI\n" +
                    "v1.0.6 · 가로 3단 레이아웃, 라이트 테마 가장자리 수정, 파일명 크래시 수정\n" +
                    "v1.0.0 · Android 첫 출시\n" +
                    "· 데스크톱 Frame Cam과 동일: 필터 26종, 4개 파라미터 보정, 9가지 화면비, JPG/PNG/WEBP\n" +
                    "· 듀얼 카메라: 앞+뒤 동시 촬영 — 좌우 병합 또는 두 파일로 분리\n" +
                    "· 사진 20배·영상 10배 실제 소프트웨어 줌\n" +
                    "· 설정 5페이지: 일반 / 모양 / 언어 / 기능 / 정보\n" +
                    "· 라이트 테마 전체 적용, 화이트·다크·젤리 셔터 스타일\n" +
                    "· 사진 미러, 수평계, 그리드, 연사, 타이머, 볼륨 셔터, 실시간 로그, 업데이트 확인\n\n" +
                    "데스크톱 기록\n" +
                    "v1.3.1 · 화면비·형식 드롭다운, 10배/20배 줌, 단축키, 다크 모드 흰 테두리 수정\n" +
                    "v1.3.0 · 듀얼 콜라주, 실제 프리뷰 줌, 5페이지 설정, 라이트 테마, 셔터 3종\n" +
                    "v1.2.0 · 필터 26종, 듀얼 프리뷰, 3개 언어\n" +
                    "v1.1.0 · 카메라 스트림 수정, 단일 EXE"
            else -> "v1.0.7 · 左侧长胶囊滤镜、设置左侧胶囊导航、快门移到右侧；双摄改为主画面 + 左下小窗（可主前/主后切换）；拍照改用 12MP 硬件分辨率与硬件变焦；浅色纯白、去紫色\n" +
                    "v1.0.6 · 横版三栏、浅色整屏白、拍照文件名崩溃修复\n" +
                    "v1.0.0 · Android 首个版本\n" +
                    "· 与桌面版功能对标：26 档滤镜、四参数调色、9 种画幅、JPG/PNG/WEBP\n" +
                    "· 双摄：前后摄像头同时拍摄，可左右合并成一张/一个视频，也可分路各出一份\n" +
                    "· 画面放大：拍照最高 20 倍、录像最高 10 倍，优先调用摄像头硬件变焦\n" +
                    "· 设置页 1:1 复刻桌面：通用 / 外观 / 语言 / 功能 / 关于\n" +
                    "· 浅色模式整屏做全；果冻紫、白色经典、深色经典三套快门质感\n" +
                    "· 拍照镜像、水平仪、网格、连拍、定时、音量键快门、实时日志、检查更新\n\n" +
                    "桌面版历程\n" +
                    "v1.3.1 · 画幅/格式下拉选择、10/20 倍变焦、快捷键设置、深色模式白边修复\n" +
                    "v1.3.0 · 双摄拼图、预览真变焦、五页设置、浅色主题、三套快门质感\n" +
                    "v1.2.0 · 26 档滤镜、双摄预览、三语言设置\n" +
                    "v1.1.0 · 摄像头出画面、自包含 EXE 上线"
        }
    }

    // ── 组件工厂 ────────────────────────────────────────────────────────

    private fun header(title: String, sub: String) {
        b.pageHost.addView(TextView(this).apply {
            text = title
            textSize = 17f
            setTypeface(typeface, android.graphics.Typeface.BOLD)
            setTextColor(p.text)
        })
        b.pageHost.addView(TextView(this).apply {
            text = sub
            textSize = 10.5f
            setTextColor(p.dim)
            setPadding(0, dp(5f), 0, 0)
        })
    }

    private fun card(title: String): LinearLayout {
        val inner = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(16f), dp(14f), dp(16f), dp(14f))
            background = round(p.panel, 16f, p.line)
        }
        inner.addView(TextView(this).apply {
            text = title
            textSize = 11f
            setTextColor(p.dim)
        })
        val lp = LinearLayout.LayoutParams(-1, -2).also { it.topMargin = dp(12f) }
        b.pageHost.addView(inner, lp)
        return inner
    }

    private fun hint(text: String): TextView = TextView(this).apply {
        this.text = text
        textSize = 10f
        setTextColor(p.dim)
        setPadding(0, dp(8f), 0, 0)
        setLineSpacing(dp(3f).toFloat(), 1f)
    }

    private fun segmented(options: List<Pair<String, String>>, selected: String, onPick: (String) -> Unit): LinearLayout {
        val host = LinearLayout(this).apply { orientation = LinearLayout.HORIZONTAL }
        options.forEachIndexed { i, (id, label) ->
            val tv = TextView(this).apply {
                text = label
                textSize = 11.5f
                gravity = Gravity.CENTER
                setPadding(dp(14f), dp(8f), dp(14f), dp(8f))
                val on = id == selected
                background = round(if (on) p.accent else p.chip, 12f, if (on) p.accent else p.line)
                setTextColor(if (on) onAccent(p.accent) else p.text)
            }
            tv.setOnClickListener { onPick(id) }
            val lp = LinearLayout.LayoutParams(-2, -2)
            if (i > 0) lp.marginStart = dp(6f)
            host.addView(tv, lp)
        }
        host.tag = selected
        return host
    }

    private fun hScroll(child: View): android.widget.HorizontalScrollView =
        android.widget.HorizontalScrollView(this).apply {
            isHorizontalScrollBarEnabled = false
            addView(child, ViewGroup.LayoutParams(-2, -2))
        }

    private fun switchRow(label: String, checked: Boolean, onChange: (Boolean) -> Unit): View {
        val row = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, dp(7f), 0, dp(7f))
        }
        row.addView(TextView(this).apply {
            text = label
            textSize = 11.5f
            setTextColor(p.text)
        }, LinearLayout.LayoutParams(0, -2, 1f))
        val sw = SwitchCompat(this).apply {
            isChecked = checked
            thumbTintList = ColorStateList.valueOf(p.accent)
            trackTintList = ColorStateList.valueOf(p.accentSoft)
            setOnCheckedChangeListener { _, v -> onChange(v) }
        }
        row.addView(sw)
        return row
    }

    private fun stepper(label: String, value: Int, min: Int, max: Int, onChange: (Int) -> Unit): View {
        var v = value
        val row = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            gravity = Gravity.CENTER_VERTICAL
            setPadding(0, dp(6f), 0, dp(6f))
        }
        row.addView(TextView(this).apply {
            text = label
            textSize = 11.5f
            setTextColor(p.text)
        }, LinearLayout.LayoutParams(0, -2, 1f))
        val num = TextView(this).apply {
            text = v.toString()
            textSize = 11.5f
            setTextColor(p.text)
            gravity = Gravity.CENTER
            width = dp(38f)
        }
        val minus = button("−", false) {
            v = (v - 1).coerceAtLeast(min); num.text = v.toString(); onChange(v)
        }
        val plus = button("+", false) {
            v = (v + 1).coerceAtMost(max); num.text = v.toString(); onChange(v)
        }
        minus.layoutParams = LinearLayout.LayoutParams(dp(38f), dp(32f))
        plus.layoutParams = LinearLayout.LayoutParams(dp(38f), dp(32f)).also { it.marginStart = dp(4f) }
        row.addView(minus)
        row.addView(num)
        row.addView(plus)
        return row
    }

    private fun button(text: String, primary: Boolean, onClick: () -> Unit): TextView {
        val tv = TextView(this).apply {
            this.text = text
            textSize = 11.5f
            gravity = Gravity.CENTER
            setPadding(dp(16f), dp(8f), dp(16f), dp(8f))
            background = round(if (primary) p.accent else p.chip, 11f, if (primary) p.accent else p.line)
            setTextColor(if (primary) onAccent(p.accent) else p.text)
        }
        tv.setOnClickListener { onClick() }
        return tv
    }

    private fun badge(text: String, bg: Int, fg: Int): TextView = TextView(this).apply {
        this.text = text
        textSize = 10.5f
        setPadding(dp(9f), dp(4f), dp(9f), dp(4f))
        background = round(bg, 8f, 0)
        setTextColor(fg)
        typeface = android.graphics.Typeface.DEFAULT_BOLD
    }

    private fun matchWidth(top: Float = 0f): LinearLayout.LayoutParams =
        LinearLayout.LayoutParams(-1, -2).also { it.topMargin = dp(top) }

    private fun round(color: Int, radiusDp: Float, strokeColor: Int): GradientDrawable =
        GradientDrawable().apply {
            cornerRadius = dp(radiusDp).toFloat()
            setColor(color)
            if (strokeColor != 0) setStroke(1, strokeColor)
        }

    private fun dp(v: Float): Int = (v * resources.displayMetrics.density).roundToInt()

    private fun toast(t: String) = Toast.makeText(this, t, Toast.LENGTH_SHORT).show()

    private fun versionName(): String = try {
        packageManager.getPackageInfo(packageName, 0).versionName ?: "1.0.0"
    } catch (t: Throwable) { "1.0.0" }

    private fun versionCode(): Long = try {
        val info = packageManager.getPackageInfo(packageName, 0)
        if (Build.VERSION.SDK_INT >= 28) info.longVersionCode else info.versionCode.toLong()
    } catch (t: Throwable) { 1L }
}
