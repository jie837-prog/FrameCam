package com.framelab.framecam

import android.Manifest
import android.content.Intent
import android.content.pm.PackageManager
import android.graphics.Color
import android.graphics.RenderEffect
import android.graphics.Shader
import android.graphics.ColorMatrixColorFilter
import android.graphics.drawable.GradientDrawable
import android.hardware.Sensor
import android.hardware.SensorEvent
import android.hardware.SensorEventListener
import android.hardware.SensorManager
import android.media.MediaActionSound
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import android.provider.Settings
import android.view.HapticFeedbackConstants
import android.view.KeyEvent
import android.view.View
import android.view.WindowManager
import android.widget.FrameLayout
import android.widget.ImageView
import android.widget.LinearLayout
import android.widget.SeekBar
import androidx.appcompat.app.AlertDialog
import android.content.res.ColorStateList
import android.view.Gravity
import android.widget.PopupMenu
import android.widget.TextView
import android.widget.Toast
import androidx.activity.result.ActivityResultLauncher
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.camera.view.PreviewView
import androidx.core.content.ContextCompat
import androidx.core.view.WindowCompat
import androidx.core.view.WindowInsetsCompat
import androidx.core.view.WindowInsetsControllerCompat
import androidx.lifecycle.lifecycleScope
import androidx.recyclerview.widget.LinearLayoutManager
import com.framelab.framecam.databinding.ActivityMainBinding
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.File
import kotlin.math.min
import kotlin.math.roundToInt

class MainActivity : AppCompatActivity(), SensorEventListener {

    private lateinit var b: ActivityMainBinding
    private lateinit var s: AppSettings
    private lateinit var engine: CameraEngine
    private lateinit var rail: FilterRailAdapter

    private var kind = CameraEngine.Mode.PHOTO
    private var dual = false
    private var dualMainFront = false
    private var zoom = 1f
    private var torchOn = false
    private var busy = false
    private var recording = false
    private var recordStart = 0L
    private var lastPhoto: Uri? = null

    private val dualFiles = mutableListOf<Uri>()
    private var awaitingDualMerge = false
    private var composing = false
    private var cameraStarted = false
    private var permDialogShowing = false
    private var dialog: AlertDialog? = null

    private val main = Handler(Looper.getMainLooper())
    private var sound: MediaActionSound? = null
    private var sensorMgr: SensorManager? = null

    private lateinit var perms: ActivityResultLauncher<Array<String>>

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        Logs.init(this)
        try {
            initUi()
        } catch (t: Throwable) {
            Logs.e("startup failed: " + t.stackTraceToString())
            showFatal(t)
        }
    }

    private fun initUi() {
        b = ActivityMainBinding.inflate(layoutInflater)
        setContentView(b.root)

        // 在 onCreate 内注册：部分 OEM/鸿蒙在属性初始化阶段注册会闪退（运动无界同款处理）
        perms = registerForActivityResult(ActivityResultContracts.RequestMultiplePermissions()) { res ->
            if (res[Manifest.permission.CAMERA] == true) startCameraSafely()
            else {
                setStatus("相机权限未授予")
                showPermissionIntro(true)
            }
        }

        s = AppSettings.get(this)
        UiText.current = s.language
        dualMainFront = s.dualMainFront

        WindowCompat.setDecorFitsSystemWindows(window, false)
        if (Build.VERSION.SDK_INT >= 28) {
            window.attributes = window.attributes.apply {
                layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES
            }
        }
        WindowInsetsControllerCompat(window, b.root).apply {
            hide(WindowInsetsCompat.Type.systemBars())
            systemBarsBehavior = WindowInsetsControllerCompat.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        }
        if (s.keepScreenOn) b.root.keepScreenOn = true

        engine = CameraEngine(this, this, b.previewA, b.previewB, s) { msg -> runOnUiThread { setStatus(msg) } }
        b.previewA.implementationMode = PreviewView.ImplementationMode.COMPATIBLE
        b.previewB.implementationMode = PreviewView.ImplementationMode.COMPATIBLE

        sound = try { MediaActionSound().apply { load(MediaActionSound.SHUTTER_CLICK) } } catch (t: Throwable) {
            Logs.w("shutter sound unavailable: ${t.message}")
            null
        }
        sensorMgr = getSystemService(SensorManager::class.java)
        sensorMgr?.getDefaultSensor(Sensor.TYPE_ACCELEROMETER)?.let {
            sensorMgr?.registerListener(this, it, SensorManager.SENSOR_DELAY_UI)
        }

        setupUi()
        applyTheme()
        rail = FilterRailAdapter(::pickFilter)
        b.filterRail.layoutManager = LinearLayoutManager(this)
        b.filterRail.adapter = rail
        rail.setSelected(s.filterPreset)
        applyPreviewFilter()

        b.root.post {
            if (hasCameraPermission()) startCameraSafely() else showPermissionIntro()
        }

        Logs.lastCrash()?.let { crash ->
            b.root.post { showCrashDialog(crash) }
        }
    }

    private fun showFatal(t: Throwable) {
        val log = t.stackTraceToString()
        val tv = TextView(this).apply {
            text = log
            textSize = 11f
            setTextIsSelectable(true)
            setPadding(dp(16f), dp(16f), dp(16f), dp(16f))
            setTextColor(0xFF16171C.toInt())
        }
        val scroll = android.widget.ScrollView(this).apply {
            setBackgroundColor(0xFFF3F4F8.toInt())
            addView(tv)
        }
        setContentView(scroll)
        try {
            val cm = getSystemService(android.content.ClipboardManager::class.java)
            cm?.setPrimaryClip(android.content.ClipData.newPlainText("FrameCam crash", log))
        } catch (_: Throwable) {
        }
    }

    private fun showCrashDialog(log: String) {
        val tv = TextView(this).apply {
            text = log
            textSize = 10.5f
            setPadding(dp(12f), dp(6f), dp(12f), dp(6f))
            setTextIsSelectable(true)
        }
        val scroll = android.widget.ScrollView(this).apply { addView(tv) }
        AlertDialog.Builder(this)
            .setTitle("上次启动崩溃日志")
            .setMessage("把这段日志复制发给我，就能定位闪退。")
            .setView(scroll)
            .setPositiveButton("复制日志") { _, _ ->
                val cm = getSystemService(android.content.ClipboardManager::class.java)
                cm?.setPrimaryClip(android.content.ClipData.newPlainText("FrameCam crash", log))
                toast("已复制")
            }
            .setNegativeButton(UiText.s("ui.close"), null)
            .setOnDismissListener { Logs.clearCrash() }
            .show()
    }

    private fun hasCameraPermission(): Boolean =
        ContextCompat.checkSelfPermission(this, Manifest.permission.CAMERA) == PackageManager.PERMISSION_GRANTED

    private fun showPermissionIntro(denied: Boolean = false) {
        if (permDialogShowing || isFinishing) return
        permDialogShowing = true
        val msg = if (denied) {
            "相机权限被拒绝或系统弹窗被兼容层拦截。\n\n请点「打开应用设置」，在卓易通/系统设置里允许 Frame Cam 使用相机和麦克风，然后返回本应用；也可以点「重新申请」再试一次。"
        } else {
            "Frame Cam 需要相机权限才能取景。\n\n如果系统权限弹窗一闪就退出，请点「打开应用设置」，在卓易通/系统设置里手动允许相机和麦克风，再返回本应用。"
        }
        AlertDialog.Builder(this)
            .setTitle("相机权限")
            .setMessage(msg)
            .setPositiveButton("重新申请") { _, _ -> requestPerms() }
            .setNeutralButton("打开应用设置") { _, _ -> openAppSettings() }
            .setNegativeButton("关闭") { _, _ -> }
            .setOnDismissListener { permDialogShowing = false }
            .show()
    }

    private fun openAppSettings() {
        try {
            startActivity(Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS, Uri.parse("package:$packageName"))
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        } catch (t: Throwable) {
            Logs.e("open settings: ${t.message}")
            setStatus("无法打开应用设置：" + t.message)
        }
    }

    private fun requestPerms() {
        val need = mutableListOf(Manifest.permission.CAMERA)
        if (Build.VERSION.SDK_INT < 29) need.add(Manifest.permission.WRITE_EXTERNAL_STORAGE)
        val missing = need.filter { ContextCompat.checkSelfPermission(this, it) != PackageManager.PERMISSION_GRANTED }
        if (missing.isEmpty()) {
            startCameraSafely()
            return
        }
        try {
            perms.launch(missing.toTypedArray())
        } catch (t: Throwable) {
            Logs.e("permission launch: ${t.stackTraceToString()}")
            setStatus("系统权限弹窗不可用，请到设置里手动授权")
            showPermissionIntro(true)
        }
    }

    private fun startCameraSafely() {
        if (cameraStarted) return
        try {
            startCamera()
            cameraStarted = true
        } catch (t: Throwable) {
            Logs.e("startCamera: ${t.stackTraceToString()}")
            setStatus("相机启动失败：" + t.message)
            showCameraError(t)
        }
    }

    private fun showCameraError(t: Throwable) {
        if (isFinishing) return
        AlertDialog.Builder(this)
            .setTitle("相机没有启动")
            .setMessage("兼容层可能没有把相机权限或摄像头转发给应用。\n\n" + (t.message ?: t.javaClass.simpleName) + "\n\n可以到应用设置里手动授权后再返回重试。")
            .setPositiveButton("打开应用设置") { _, _ -> openAppSettings() }
            .setNegativeButton("关闭") { _, _ -> }
            .show()
    }

    private fun startCamera() {
        engine.bind(kind, dual, s.defaultLens)
        b.overlay.aspectRatio = s.aspectRatio
        b.overlay.gridMode = s.gridMode
        b.overlay.showLevel = s.levelOn
    }

    // ── UI ─────────────────────────────────────────────────────────────

    private fun updateParamPills() {
        b.paramBurst.text = s.burst.toString() + " 张\n快门"
        b.paramKelvin.text = s.filterKelvin.toString() + "K\n色温"
        b.paramEv.text = String.format(java.util.Locale.US, "%+.1f\n曝光", s.filterExposure)
        b.paramLens.text = (if (s.defaultLens == "front") "前置" else "后置") + "\n切换"
        b.paramAuto.text = "AUTO\n自动"
    }

    private fun setupUi() {
        b.chipAspect.text = s.aspectRatio
        b.chipFormat.text = s.stillFormat
        b.modeVideo.text = UiText.s("mode.video")
        b.modePhoto.text = UiText.s("mode.photo")
        b.modeDual.text = UiText.s("mode.dual")
        b.dualFrontMain.text = "主前"
        b.dualBackMain.text = "主后"
        b.chipTimer.text = "⏱ " + if (s.timerSec == 0) UiText.s("ui.off") else "${s.timerSec}s"
        b.chipMore.text = UiText.s("ui.settings")
        updateParamPills()
        b.zoomBar.minZoom = 1f
        b.zoomBar.value = 1f

        b.modeVideo.setOnClickListener { setKind(CameraEngine.Mode.VIDEO) }
        b.modePhoto.setOnClickListener { setKind(CameraEngine.Mode.PHOTO) }
        b.modeDual.setOnClickListener { toggleDual() }

        b.shutter.onShutter = { onShutter() }

        // 点左下角小窗即可把该路换成主画面
        b.previewA.setOnClickListener {
            if (dual && b.previewA.width < b.previewHost.width * 0.6f) setDualMain(false)
        }
        b.previewB.setOnClickListener {
            if (dual && b.previewB.width < b.previewHost.width * 0.6f) setDualMain(true)
        }

        b.btnSettings.setOnClickListener {
            startActivity(Intent(this, SettingsActivity::class.java))
            overridePendingTransition(0, 0)
        }

        b.btnFlash.setOnClickListener {
            if (!engine.hasFlash()) { toast("本机无闪光灯"); return@setOnClickListener }
            torchOn = !torchOn
            engine.setTorch(torchOn)
            b.btnFlash.alpha = if (torchOn) 1f else 0.7f
            b.btnFlash.imageTintList = ColorStateList.valueOf(if (torchOn) 0xFFFFD166.toInt() else ThemeManager.palette(this, s).text)
        }

        b.btnGrid.setOnClickListener {
            s.gridMode = when (s.gridMode) {
                "THIRD" -> "NINE"
                "NINE" -> "NONE"
                else -> "THIRD"
            }
            b.overlay.gridMode = s.gridMode
            toast("网格：" + when (s.gridMode) { "NINE" -> UiText.s("set.gridNine"); "NONE" -> UiText.s("set.gridNone"); else -> UiText.s("set.gridThird") })
        }

        b.btnMirror.setOnClickListener {
            s.mirror = !s.mirror
            b.btnMirror.alpha = if (s.mirror) 1f else 0.7f
            applyPreviewFilter()
            toast(UiText.s("ui.mirror") + " " + if (s.mirror) UiText.s("ui.on") else UiText.s("ui.off"))
        }

        b.paramLens.setOnClickListener {
            if (recording) { toast(UiText.s("ui.recording")); return@setOnClickListener }
            if (dual) { toast("双摄已同时使用前后镜头"); return@setOnClickListener }
            val next = if (engine.lensFacing == androidx.camera.core.CameraSelector.LENS_FACING_BACK) "front" else "back"
            s.defaultLens = next
            engine.bind(kind, false, next)
            updateParamPills()
        }
        b.paramBurst.setOnClickListener {
            s.burst = if (s.burst >= 5) 1 else s.burst + 1
            updateParamPills()
            toast("连拍：" + s.burst + " 张/秒")
        }
        b.paramKelvin.setOnClickListener { showTuneDialog() }
        b.paramEv.setOnClickListener { showTuneDialog() }
        b.paramAuto.setOnClickListener {
            s.filterExposure = 0f
            s.filterContrast = 0f
            s.filterSaturation = 0f
            s.filterKelvin = 5600
            s.filterGain = 1f
            s.filterStrength = 1f
            applyPreviewFilter()
            updateParamPills()
            toast("已恢复自动")
        }

        b.chipTimer.setOnClickListener { cycleTimer() }

        b.chipMore.setOnClickListener { showMoreMenu(it) }
        b.btnTune.setOnClickListener { showTuneDialog() }

        b.chipAspect.setOnClickListener { showAspectMenu(it) }
        b.chipFormat.setOnClickListener { showFormatMenu(it) }

        b.dualFrontMain.setOnClickListener { setDualMain(true) }
        b.dualBackMain.setOnClickListener { setDualMain(false) }

        b.zoomBar.onChanged = { v ->
            setZoom(v)
        }

        b.galleryThumb.setOnClickListener { openGallery() }
        refreshGallery()
        paintModeChips()
        paintDualChips()
    }

    private fun setStatus(msg: String) {
        b.status.text = msg
        b.status.alpha = 1f
        Logs.d(msg)
    }

    private fun toast(t: String) = Toast.makeText(this, t, Toast.LENGTH_SHORT).show()

    private fun setKind(k: CameraEngine.Mode) {
        if (recording) { toast(UiText.s("ui.recording")); return }
        if (kind == k) return
        kind = k
        b.shutter.recording = false
        paintModeChips()
        engine.bind(k, dual, s.defaultLens)
        b.overlay.aspectRatio = s.aspectRatio
        syncZoomCap()
    }

    /** 相机绑定是异步的，稍后再把滑杆上限收拢到镜头真实硬件上限。 */
    private fun syncZoomCap() {
        b.root.postDelayed({
            val userMax = if (kind == CameraEngine.Mode.VIDEO) s.videoZoomMax.toFloat() else s.photoZoomMax.toFloat()
            val cap = min(userMax, engine.hardwareMaxZoom.coerceAtLeast(1f))
            if (cap > 1f) {
                b.zoomBar.maxZoom = cap
                if (zoom > cap) setZoom(cap)
            }
        }, 700)
    }

    private fun toggleDual() {
        if (recording) { toast(UiText.s("ui.recording")); return }
        dual = !dual
        b.dualBar.visibility = if (dual) View.VISIBLE else View.GONE
        b.previewB.visibility = if (dual) View.VISIBLE else View.GONE
        b.overlay.visibility = View.VISIBLE
        paintModeChips()
        paintDualChips()
        engine.bind(kind, dual, s.defaultLens)
        if (dual && !engine.dualSupported) setStatus(UiText.s("ui.dualUnsupported"))
        else if (dual) setStatus(UiText.s("ui.dual"))
    }

    private fun paintModeChips() {
        val p = ThemeManager.palette(this, s)
        fun paint(tv: TextView, on: Boolean) {
            tv.background = GradientDrawable().apply {
                cornerRadius = 17f * resources.displayMetrics.density
                setColor(if (on) p.accent else p.chip)
                setStroke(1, if (on) p.accent else p.line)
            }
            tv.setTextColor(if (on) onAccent(p.accent) else p.text)
        }
        paint(b.modeVideo, kind == CameraEngine.Mode.VIDEO)
        paint(b.modePhoto, kind == CameraEngine.Mode.PHOTO)
        paint(b.modeDual, dual)
        b.dualBar.visibility = if (dual) View.VISIBLE else View.GONE
        b.previewB.visibility = if (dual) View.VISIBLE else View.GONE
        applyPreviewLayout()
    }

    /** 单摄整屏；双摄为主画面 + 左下角小窗，可切换前置/后置谁做主画面。 */
    private fun applyPreviewLayout() {
        if (dual) {
            val w = resources.displayMetrics.widthPixels.coerceAtLeast(1)
            val h = resources.displayMetrics.heightPixels.coerceAtLeast(1)
            val subW = (w * 0.28f).toInt().coerceAtLeast(dp(132f))
            val subH = (subW * 3 / 4).coerceAtLeast(dp(86f))
            val sub = FrameLayout.LayoutParams(subW, subH).apply {
                gravity = Gravity.BOTTOM or Gravity.START
                leftMargin = dp(96f)
                bottomMargin = dp(100f)
            }
            val full = FrameLayout.LayoutParams(-1, -1)
            if (dualMainFront) {
                b.previewB.layoutParams = full
                b.previewA.layoutParams = sub
                b.previewB.z = 0f
                b.previewA.z = 1f
            } else {
                b.previewA.layoutParams = full
                b.previewB.layoutParams = sub
                b.previewA.z = 0f
                b.previewB.z = 1f
            }
            b.overlay.z = 2f
        } else {
            b.previewA.layoutParams = FrameLayout.LayoutParams(-1, -1)
            b.previewA.z = 0f
            b.previewB.layoutParams = FrameLayout.LayoutParams(-1, -1)
            b.previewB.z = 0f
            b.overlay.z = 2f
        }
    }

    private fun setDualMain(front: Boolean) {
        if (!dual) return
        dualMainFront = front
        s.dualMainFront = front
        applyPreviewLayout()
        paintDualChips()
    }

    private fun paintDualChips() {
        val p = ThemeManager.palette(this, s)
        fun paint(tv: TextView, on: Boolean) {
            tv.background = GradientDrawable().apply {
                cornerRadius = 17f * resources.displayMetrics.density
                setColor(if (on) p.accent else p.chip)
                setStroke(1, if (on) p.accent else p.line)
            }
            tv.setTextColor(if (on) onAccent(p.accent) else p.text)
        }
        paint(b.dualFrontMain, dualMainFront)
        paint(b.dualBackMain, !dualMainFront)
        (b.status.layoutParams as? FrameLayout.LayoutParams)?.let {
            it.bottomMargin = dp(if (dual) 112f else 14f)
            b.status.layoutParams = it
        }
    }

    private fun applyTheme() {
        val p = ThemeManager.palette(this, s)
        val pageBg = if (p.isLight) p.bg else Color.BLACK
        b.root.setBackgroundColor(pageBg)
        window.setBackgroundDrawable(android.graphics.drawable.ColorDrawable(pageBg))
        window.statusBarColor = pageBg
        window.navigationBarColor = pageBg
        WindowInsetsControllerCompat(window, b.root).isAppearanceLightStatusBars = p.isLight
        WindowInsetsControllerCompat(window, b.root).isAppearanceLightNavigationBars = p.isLight
        b.status.setTextColor(if (p.isLight) p.text else 0xFFEDEDF5.toInt())
        b.status.background = GradientDrawable().apply {
            cornerRadius = 14f * resources.displayMetrics.density
            setColor(if (p.isLight) 0xFFFFFFFF.toInt() else 0xCC000000.toInt())
        }
        b.chipZoom.setTextColor(p.text)
        b.zoomLabel.setTextColor(p.text)
        if (::rail.isInitialized) {
            rail.applyTheme(
                if (p.isLight) 0xFF4A4C58.toInt() else 0xFFC9CBD6.toInt(),
                p.accent,
                p.accentSoft,
                if (p.isLight) 0x14000000 else 0x26FFFFFF
            )
        }
        applyChipTheme(b.chipAspect, p)
        applyChipTheme(b.chipFormat, p)
        applyChipTheme(b.chipZoom, p)
        applyChipTheme(b.chipTimer, p)
        applyChipTheme(b.chipMore, p)
        applyChipTheme(b.btnTune, p)
        b.shutter.lightTheme = p.isLight
        b.shutter.style = if (p.isLight) "white" else s.shutterStyle
        b.zoomBar.accent = p.accent
        b.zoomBar.trackColor = if (p.isLight) 0x3317171C else 0x33FFFFFF
        b.filterPanel.setBackgroundColor(if (p.isLight) 0xFFFFFFFF.toInt() else 0xF2050506.toInt())
        b.filterTitle.setTextColor(if (p.isLight) 0xFF6A6C78.toInt() else 0xFF7E8090.toInt())
        b.topScrim.visibility = if (p.isLight) View.GONE else View.VISIBLE
        b.bottomScrim.visibility = if (p.isLight) View.GONE else View.VISIBLE
        b.rightColumn.background = GradientDrawable().apply {
            cornerRadius = 22f * resources.displayMetrics.density
            setColor(if (p.isLight) 0xFFFFFFFF.toInt() else 0xCC0C0C12.toInt())
            setStroke(1, p.line)
        }
        applyChipTheme(b.paramBurst, p)
        applyChipTheme(b.paramKelvin, p)
        applyChipTheme(b.paramEv, p)
        applyChipTheme(b.paramLens, p)
        applyChipTheme(b.paramAuto, p)
        val iconTint = ColorStateList.valueOf(p.text)
        b.btnGrid.imageTintList = iconTint
        b.btnMirror.imageTintList = iconTint
        b.btnSettings.imageTintList = iconTint
        b.btnFlash.imageTintList = ColorStateList.valueOf(if (torchOn) 0xFFFFD166.toInt() else p.text)
        updateParamPills()
        paintModeChips()
        paintDualChips()
    }

    private fun applyChipTheme(tv: TextView, p: Palette) {
        tv.background = GradientDrawable().apply {
            cornerRadius = 17f * resources.displayMetrics.density
            setColor(p.chip)
            setStroke(1, p.line)
        }
        tv.setTextColor(p.text)
    }

    private fun applyPreviewFilter() {
        if (Build.VERSION.SDK_INT >= 31) {
            try {
                val st = FilterState.from(s)
                val matrix = ColorMatrixColorFilter(FilterEngine.previewMatrix(st))
                val effect = RenderEffect.createColorFilterEffect(matrix)
                b.previewA.setRenderEffect(if (st.anyEffect) effect else null)
                b.previewB.setRenderEffect(if (st.anyEffect) effect else null)
            } catch (t: Throwable) {
                Logs.w("render effect skipped: ${t.message}")
            }
        }
        setZoom(zoom)
    }
    // ── 变焦 ───────────────────────────────────────────────────────────

    private fun setZoom(v: Float) {
        val userMax = if (kind == CameraEngine.Mode.VIDEO) s.videoZoomMax.toFloat() else s.photoZoomMax.toFloat()
        val hwMax = engine.hardwareMaxZoom.coerceAtLeast(1f)
        val cap = min(userMax, hwMax)
        val z = v.coerceIn(1f, cap)
        zoom = z
        engine.setZoom(z)
        // 预览只做镜像，不再用 scaleX/scaleY 软件拉伸
        b.previewA.scaleX = if (s.mirror) -1f else 1f
        b.previewA.scaleY = 1f
        b.previewB.scaleX = if (s.mirror) -1f else 1f
        b.previewB.scaleY = 1f
        b.zoomLabel.text = String.format("%.1f×", z)
        b.chipZoom.text = String.format("%.1f×", z)
        b.chipZoom.alpha = if (z > 1.01f) 1f else 0.8f
        if (v > cap + 0.05f) setStatus("硬件变焦上限 " + String.format("%.1f", cap) + "×")
    }

    // ── 快门 ───────────────────────────────────────────────────────────

    private fun onShutter() {
        if (busy) return
        if (kind == CameraEngine.Mode.VIDEO && !engine.videoReady) {
            kind = CameraEngine.Mode.PHOTO
            paintModeChips()
            engine.bind(kind, dual, s.defaultLens)
            setStatus("本机不支持当前录像组合，已切到拍照")
            capturePhoto()
            return
        }
        if (dual && kind == CameraEngine.Mode.VIDEO) {
            if (recording) stopRecording() else startDualRecording()
            return
        }
        if (kind == CameraEngine.Mode.VIDEO) {
            if (recording) stopRecording() else startRecording()
            return
        }
        if (recording) return
        val timer = s.timerSec
        if (timer > 0) countdown(timer) { capturePhoto() } else capturePhoto()
    }

    private fun countdown(from: Int, done: () -> Unit) {
        var left = from
        busy = true
        val runnable = object : Runnable {
            override fun run() {
                if (left > 0) {
                    setStatus("$left")
                    b.shutter.alpha = 0.85f
                    left--
                    main.postDelayed(this, 1000)
                } else {
                    b.shutter.alpha = 1f
                    busy = false
                    done()
                }
            }
        }
        main.post(runnable)
    }

    private fun capturePhoto() {
        if (busy) return
        busy = true
        if (s.shutterSound) sound?.play(MediaActionSound.SHUTTER_CLICK)
        b.root.performHapticFeedback(HapticFeedbackConstants.VIRTUAL_KEY)
        if (dual) captureDualPhoto() else captureSinglePhoto()
    }

    private fun captureSinglePhoto() {
        val count = s.burst.coerceIn(1, 5)
        var done = 0
        val results = mutableListOf<Uri>()

        fun oneShot(idx: Int) {
            engine.takePhotoSingle { file ->
                if (file == null) {
                    finishShot(results)
                    return@takePhotoSingle
                }
                lifecycleScope.launch {
                    val uri = processFile(file, if (count > 1) "_$idx" else "")
                    if (uri != null) results.add(uri)
                    done++
                    if (done >= count) finishShot(results) else oneShot(done + 1)
                }
            }
        }
        oneShot(1)
    }

    private fun captureDualPhoto() {
        engine.takePhotoDual { a, c ->
            if (a == null || c == null) {
                setStatus(UiText.s("ui.shotFail"))
                busy = false
                return@takePhotoDual
            }
            lifecycleScope.launch {
                val left = processBitmap(a)
                val right = processBitmap(c)
                withContext(Dispatchers.Default) {
                    if (left != null && right != null) {
                        val u1 = ImageIO.saveBitmap(this@MainActivity, left, s, "_A")
                        val u2 = ImageIO.saveBitmap(this@MainActivity, right, s, "_B")
                        withContext(Dispatchers.Main) {
                            afterSave(u2 ?: u1, UiText.s("ui.savedTwo"))
                        }
                    } else {
                        withContext(Dispatchers.Main) {
                            setStatus(UiText.s("ui.shotFail"))
                            busy = false
                        }
                    }
                }
            }
        }
    }

    private fun finishShot(results: List<Uri>) {
        if (results.isEmpty()) {
            setStatus(UiText.s("ui.shotFail"))
        } else {
            lastPhoto = results.last()
            setStatus(UiText.s("ui.saved") + " ${results.size}")
            refreshGallery()
        }
        busy = false
    }

    private fun afterSave(uri: Uri?, msg: String) {
        if (uri == null) {
            setStatus(UiText.s("ui.shotFail"))
        } else {
            lastPhoto = uri
            setStatus(if (msg.isEmpty()) UiText.s("ui.saved") else msg)
            refreshGallery()
        }
        busy = false
    }

    /** 解码 → 软件变焦 → 裁画幅 → 滤镜 → 镜像 → 落盘。 */
    private suspend fun processFile(file: File, suffix: String): Uri? {
        return withContext(Dispatchers.Default) {
            val decoded = ImageIO.decodeUpright(file.absolutePath)
            if (decoded == null) {
                file.delete()
                return@withContext null
            }
            val bmp = transform(decoded)
            val uri = ImageIO.saveBitmap(this@MainActivity, bmp, s, suffix)
            file.delete()
            uri
        }
    }

    private suspend fun processBitmap(file: File): android.graphics.Bitmap? {
        return withContext(Dispatchers.Default) {
            val decoded = ImageIO.decodeUpright(file.absolutePath) ?: return@withContext null
            transform(decoded)
        }
    }

    private fun transform(src: android.graphics.Bitmap): android.graphics.Bitmap {
        val hwMax = engine.hardwareMaxZoom.coerceAtLeast(1f)
        var bmp = ImageIO.cropToAspect(src, AppSettings.aspectOf(s.aspectRatio))
        bmp = FilterEngine.apply(bmp, FilterState.from(s))
        if (s.mirror) bmp = ImageIO.mirror(bmp)
        return bmp
    }

    // ── 录像 ───────────────────────────────────────────────────────────

    private fun startRecording() {
        val ok = engine.startVideo(s, onSaved = { uri ->
            runOnUiThread {
                recording = false
                b.shutter.recording = false
                b.recChip.visibility = View.GONE
                lastPhoto = uri
                setStatus(UiText.s("ui.saved"))
                refreshGallery()
            }
        }, onErr = { msg ->
            runOnUiThread {
                recording = false
                b.shutter.recording = false
                b.recChip.visibility = View.GONE
                setStatus(msg)
            }
        })
        if (ok) beginRecordUi()
    }

    private fun startDualRecording() {
        dualFiles.clear()
        awaitingDualMerge = false
        val ok = engine.startVideoDual(s, onEach = { uri ->
            runOnUiThread {
                lastPhoto = uri
                refreshGallery()
            }
        }, onErr = { msg -> runOnUiThread { setStatus(msg) } })
        if (ok) beginRecordUi()
        else setStatus("双摄录像不可用")
    }

    /** 两路视频都落盘且已停止录制时，后台合成一个左右拼图视频。 */
    private fun maybeMergeDual() {
        if (!awaitingDualMerge || recording || composing || dualFiles.size < 2) return
        awaitingDualMerge = false
        composing = true
        val uriA = dualFiles[0]
        val uriB = dualFiles[1]
        setStatus("正在合成双摄录像…")
        Thread {
            val res = DualVideoComposer.compose(this, uriA, uriB, s) { _, msg ->
                runOnUiThread { b.status.text = msg }
            }
            runOnUiThread {
                composing = false
                if (res.uri != null) {
                    lastPhoto = res.uri
                    try {
                        contentResolver.delete(uriA, null, null)
                        contentResolver.delete(uriB, null, null)
                    } catch (_: Throwable) {
                    }
                    setStatus("双摄录像已合成（左右拼图）")
                    toast("双摄录像已合成")
                    refreshGallery()
                } else {
                    setStatus("合成失败：${res.error ?: "未知错误"}，两路原片已保留")
                }
                dualFiles.clear()
            }
        }.start()
    }

    private fun beginRecordUi() {
        recording = true
        recordStart = System.currentTimeMillis()
        b.shutter.recording = true
        b.recChip.visibility = View.VISIBLE
        b.recChip.text = "● 00:00"
        main.post(recordTick)
    }

    private val recordTick = object : Runnable {
        override fun run() {
            if (!recording) return
            val sec = ((System.currentTimeMillis() - recordStart) / 1000).toInt()
            b.recChip.text = String.format("● %02d:%02d", sec / 60, sec % 60)
            main.postDelayed(this, 500)
        }
    }

    private fun stopRecording() {
        engine.stopVideo()
        recording = false
        b.shutter.recording = false
        b.recChip.visibility = View.GONE
        if (awaitingDualMerge) {
            setStatus("正在停止并合成…")
            maybeMergeDual()
        } else {
            setStatus(UiText.s("ui.saved"))
        }
    }

    // ── 调色 ───────────────────────────────────────────────────────────

    private fun showTuneDialog() {
        val pal = ThemeManager.palette(this, s)
        val host = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setPadding(dp(16f), dp(8f), dp(16f), dp(4f))
        }
        fun row(label: String, value: Float, minV: Float, maxV: Float, step: Float, fmt: (Float) -> String, onChange: (Float) -> Unit) {
            val box = LinearLayout(this).apply {
                orientation = LinearLayout.VERTICAL
                setPadding(0, dp(8f), 0, dp(2f))
            }
            val title = TextView(this).apply {
                text = label + "  " + fmt(value)
                textSize = 11.5f
                setTextColor(pal.text)
            }
            val bar = SeekBar(this).apply {
                max = ((maxV - minV) / step).toInt().coerceAtLeast(1)
                progress = ((value - minV) / step).toInt().coerceIn(0, max)
                progressTintList = ColorStateList.valueOf(pal.accent)
                thumbTintList = ColorStateList.valueOf(pal.accent)
            }
            bar.setOnSeekBarChangeListener(object : SeekBar.OnSeekBarChangeListener {
                override fun onProgressChanged(seekBar: SeekBar?, progress: Int, fromUser: Boolean) {
                    val v = minV + progress * step
                    title.text = label + "  " + fmt(v)
                    onChange(v)
                }
                override fun onStartTrackingTouch(seekBar: SeekBar?) {}
                override fun onStopTrackingTouch(seekBar: SeekBar?) {}
            })
            box.addView(title)
            box.addView(bar, LinearLayout.LayoutParams(-1, dp(34f)))
            host.addView(box)
        }

        row("滤镜强度", s.filterStrength, 0f, 1f, 0.01f, { String.format("%.0f%%", it * 100) }) {
            s.filterStrength = it; applyPreviewFilter()
        }
        row("曝光补偿", s.filterExposure, -3f, 3f, 0.05f, { String.format("%+.2f EV", it) }) {
            s.filterExposure = it; applyPreviewFilter()
        }
        row("对比度", s.filterContrast, -1f, 1f, 0.02f, { String.format("%+.0f", it * 100) }) {
            s.filterContrast = it; applyPreviewFilter()
        }
        row("饱和度", s.filterSaturation, -1f, 1f, 0.02f, { String.format("%+.0f", it * 100) }) {
            s.filterSaturation = it; applyPreviewFilter()
        }
        row("色温", s.filterKelvin.toFloat(), 2500f, 9000f, 100f, { it.toInt().toString() + "K" }) {
            s.filterKelvin = it.toInt(); applyPreviewFilter()
        }
        row("增益", s.filterGain, 1f, 8f, 0.05f, { String.format("%.2f", it) }) {
            s.filterGain = it; applyPreviewFilter()
        }

        val reset = TextView(this).apply {
            text = "恢复默认调色"
            textSize = 11.5f
            gravity = Gravity.CENTER
            setPadding(dp(14f), dp(9f), dp(14f), dp(9f))
            background = GradientDrawable().apply {
                cornerRadius = dp(11f).toFloat()
                setColor(pal.chip)
                setStroke(1, pal.line)
            }
            setTextColor(pal.text)
        }
        reset.setOnClickListener {
            s.filterStrength = 1f
            s.filterExposure = 0f
            s.filterContrast = 0f
            s.filterSaturation = 0f
            s.filterKelvin = 5600
            s.filterGain = 1f
            applyPreviewFilter()
            dismissDialog()
        }
        host.addView(reset, LinearLayout.LayoutParams(-1, -2).also { it.topMargin = dp(12f) })

        dialog = AlertDialog.Builder(this)
            .setTitle("调色")
            .setView(android.widget.ScrollView(this).apply { addView(host) })
            .setPositiveButton(UiText.s("ui.close"), null)
            .setOnDismissListener { updateParamPills() }
            .show()
    }

    private fun dismissDialog() {
        try { dialog?.dismiss() } catch (_: Throwable) {}
        dialog = null
    }

    private fun dp(v: Float): Int = (v * resources.displayMetrics.density).roundToInt()

    // ── 菜单 ───────────────────────────────────────────────────────────

    private val aspects = listOf("1:1", "3:2", "2:3", "4:3", "3:4", "9:16", "16:9", "9:21", "21:9")

    private fun showAspectMenu(anchor: View) {
        val pop = PopupMenu(this, anchor)
        aspects.forEachIndexed { i, a ->
            pop.menu.add(0, i, i, if (a == "16:9") "$a（默认）" else a)
        }
        pop.setOnMenuItemClickListener { item ->
            s.aspectRatio = aspects[item.itemId]
            b.chipAspect.text = s.aspectRatio
            b.overlay.aspectRatio = s.aspectRatio
            true
        }
        pop.show()
    }

    private fun showFormatMenu(anchor: View) {
        val formats = listOf("JPG", "PNG", "WEBP")
        val pop = PopupMenu(this, anchor)
        formats.forEachIndexed { i, f -> pop.menu.add(0, i, i, f) }
        pop.setOnMenuItemClickListener { item ->
            s.stillFormat = formats[item.itemId]
            b.chipFormat.text = s.stillFormat
            true
        }
        pop.show()
    }

    private fun showMoreMenu(anchor: View) {
        val pop = PopupMenu(this, anchor)
        val items = mutableListOf(
            UiText.s("set.title"),
            UiText.s("ui.mirror") + " " + if (s.mirror) "✓" else "",
            UiText.s("set.gridMode"),
            UiText.s("ui.switchCam")
        )
        items.forEachIndexed { i, t -> pop.menu.add(0, i, i, t) }
        pop.setOnMenuItemClickListener { item ->
            when (item.itemId) {
                0 -> startActivity(Intent(this, SettingsActivity::class.java))
                1 -> { s.mirror = !s.mirror; applyPreviewFilter() }
                2 -> { b.btnGrid.performClick() }
                3 -> { b.paramLens.performClick() }
            }
            true
        }
        pop.show()
    }

    private fun cycleTimer() {
        s.timerSec = when (s.timerSec) { 0 -> 3; 3 -> 5; 5 -> 10; else -> 0 }
        b.chipTimer.text = "⏱ " + if (s.timerSec == 0) UiText.s("ui.off") else "${s.timerSec}s"
        toast(UiText.s("ui.timer") + " " + if (s.timerSec == 0) UiText.s("ui.off") else "${s.timerSec}s")
    }

    private fun pickFilter(id: String) {
        s.filterPreset = id
        rail.setSelected(id)
        applyPreviewFilter()
        setStatus(FilterEngine.displayName(id))
    }

    private fun refreshGallery() {
        val thumb = ImageIO.latestThumb(this, 96)
        if (thumb != null) b.galleryThumb.setImageBitmap(thumb)
    }

    private fun openGallery() {
        val uri = lastPhoto
        try {
            if (uri != null) {
                val mime = contentResolver.getType(uri) ?: "image/*"
                startActivity(Intent(Intent.ACTION_VIEW).apply {
                    setDataAndType(uri, mime)
                    addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
                })
            } else {
                startActivity(Intent(Intent.ACTION_VIEW).apply {
                    setDataAndType(android.provider.MediaStore.Images.Media.EXTERNAL_CONTENT_URI, "image/*")
                })
            }
        } catch (t: Throwable) {
            toast("没有可用的相册应用，或缺少媒体权限")
        }
    }

    // ── 传感器 / 生命周期 ──────────────────────────────────────────────

    override fun onSensorChanged(event: SensorEvent) {
        if (event.sensor.type != Sensor.TYPE_ACCELEROMETER) return
        val roll = Math.toDegrees(kotlin.math.atan2(event.values[0].toDouble(), event.values[1].toDouble()))
        b.overlay.setRoll(roll.toFloat())
    }

    override fun onAccuracyChanged(sensor: Sensor?, accuracy: Int) {}

    override fun onResume() {
        super.onResume()
        val oldLang = UiText.current
        UiText.current = s.language
        dualMainFront = s.dualMainFront
        if (oldLang != UiText.current) {
            b.modeVideo.text = UiText.s("mode.video")
            b.modePhoto.text = UiText.s("mode.photo")
            b.modeDual.text = UiText.s("mode.dual")
            b.dualFrontMain.text = "主前"
            b.dualBackMain.text = "主后"
        }
        applyTheme()
        b.overlay.aspectRatio = s.aspectRatio
        b.overlay.gridMode = s.gridMode
        b.chipAspect.text = s.aspectRatio
        b.chipFormat.text = s.stillFormat
        rail.setSelected(s.filterPreset)
        applyPreviewFilter()
        b.zoomBar.maxZoom = if (kind == CameraEngine.Mode.VIDEO) s.videoZoomMax.toFloat() else s.photoZoomMax.toFloat()
        if (engine.dualSupported && dual) engine.bind(kind, dual, s.defaultLens)
        if (!cameraStarted && hasCameraPermission()) b.root.post { startCameraSafely() }
        syncZoomCap()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) {
            WindowInsetsControllerCompat(window, b.root).hide(WindowInsetsCompat.Type.systemBars())
        }
    }

    override fun onPause() {
        super.onPause()
        awaitingDualMerge = false
        if (recording) stopRecording()
        engine.releaseVideo()
    }

    override fun onDestroy() {
        super.onDestroy()
        sensorMgr?.unregisterListener(this)
        engine.releaseVideo()
    }

    override fun onKeyDown(keyCode: Int, event: KeyEvent): Boolean {
        if (s.volumeKeyShutter && (keyCode == KeyEvent.KEYCODE_VOLUME_UP || keyCode == KeyEvent.KEYCODE_VOLUME_DOWN)) {
            onShutter()
            return true
        }
        return super.onKeyDown(keyCode, event)
    }
}
