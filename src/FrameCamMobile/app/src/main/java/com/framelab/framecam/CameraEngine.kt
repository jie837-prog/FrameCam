package com.framelab.framecam

import android.content.ContentValues
import android.content.Context
import android.provider.MediaStore
import android.util.Size
import androidx.camera.core.Camera
import androidx.camera.core.CameraSelector
import androidx.camera.core.ConcurrentCamera
import androidx.camera.core.FocusMeteringAction
import androidx.camera.core.ImageCapture
import androidx.camera.core.ImageCaptureException
import androidx.camera.core.Preview
import androidx.camera.core.UseCaseGroup
import androidx.camera.core.ZoomState
import androidx.camera.core.resolutionselector.ResolutionSelector
import androidx.camera.core.resolutionselector.ResolutionStrategy
import androidx.camera.lifecycle.ProcessCameraProvider
import androidx.camera.video.FallbackStrategy
import androidx.camera.video.MediaStoreOutputOptions
import androidx.camera.video.Quality
import androidx.camera.video.QualitySelector
import androidx.camera.video.Recorder
import androidx.camera.video.Recording
import androidx.camera.video.VideoCapture
import androidx.camera.video.VideoRecordEvent
import androidx.camera.view.PreviewView
import androidx.core.content.ContextCompat
import androidx.lifecycle.LifecycleOwner
import java.io.File
import java.util.concurrent.TimeUnit

/**
 * 相机内核：单摄 / 前后双摄（CameraX 并发相机），拍照、录像、变焦、闪光、对焦。
 * 双摄录像是否可用取决于设备；不可用时明确回退并上报。
 */
class CameraEngine(
    private val ctx: Context,
    private val owner: LifecycleOwner,
    private val previewA: PreviewView,
    private val previewB: PreviewView,
    private val settings: AppSettings,
    private val onStatus: (String) -> Unit
) {

    enum class Mode { PHOTO, VIDEO }

    private var provider: ProcessCameraProvider? = null
    private var singleCamera: Camera? = null
    private var dualCams: List<Camera> = emptyList()

    private var imageCapture: ImageCapture? = null
    private var imageCaptureB: ImageCapture? = null
    private var videoCapture: VideoCapture<Recorder>? = null
    private var videoCaptureB: VideoCapture<Recorder>? = null
    private var recording: Recording? = null
    private var recordingB: Recording? = null

    var dualActive = false
        private set
    var videoActive = false
        private set
    var lensFacing = CameraSelector.LENS_FACING_BACK
        private set

    var hardwareMaxZoom = 1f
        private set

    var dualSupported = false
        private set

    var dualVideoSupported = false
        private set

    val isRecording: Boolean get() = recording != null
    val videoReady: Boolean get() = videoCapture != null

    // ── 初始化 ─────────────────────────────────────────────────────────

    fun ensureProvider(onReady: (ProcessCameraProvider) -> Unit) {
        provider?.let { onReady(it); return }
        val future = ProcessCameraProvider.getInstance(ctx)
        future.addListener({
            try {
                val p = future.get()
                provider = p
                // 探测双摄能力
                val infos = p.availableConcurrentCameraInfos
                dualSupported = infos.any { list ->
                    list.any { it.lensFacing == CameraSelector.LENS_FACING_BACK } &&
                            list.any { it.lensFacing == CameraSelector.LENS_FACING_FRONT }
                }
                onReady(p)
            } catch (t: Throwable) {
                Logs.e("provider: ${t.message}")
                onStatus("相机初始化失败：${t.message}")
            }
        }, ContextCompat.getMainExecutor(ctx))
    }

    // ── 绑定 ───────────────────────────────────────────────────────────

    fun bind(mode: Mode, dual: Boolean, lens: String = "back") {
        ensureProvider { p ->
            try {
                p.unbindAll()
                releaseVideo()
                imageCapture = null
                imageCaptureB = null
                videoCapture = null
                videoCaptureB = null
                dualCams = emptyList()
                singleCamera = null
                dualActive = false
                videoActive = false
                lensFacing = if (lens == "front") CameraSelector.LENS_FACING_FRONT else CameraSelector.LENS_FACING_BACK

                if (dual) {
                    tryBindDual(p, mode)
                } else {
                    bindSingle(p, mode, lensFacing)
                }
            } catch (t: Throwable) {
                Logs.e("bind: ${t.message}")
                onStatus("绑定失败：${t.message}")
            }
        }
    }

    private fun selectorOf(facing: Int): CameraSelector =
        CameraSelector.Builder().requireLensFacing(facing).build()

    /** 拍照优先 12MP（4:3），设备不支持时取最接近的更高或更低档，避免回落到 640×480。 */
    private fun photoSelector(): ResolutionSelector =
        ResolutionSelector.Builder()
            .setResolutionStrategy(
                ResolutionStrategy(
                    Size(4000, 3000),
                    ResolutionStrategy.FALLBACK_RULE_CLOSEST_HIGHER_THEN_LOWER
                )
            )
            .build()

    /** 预览优先 1080p，减少取景模糊。 */
    private fun previewSelector(): ResolutionSelector =
        ResolutionSelector.Builder()
            .setResolutionStrategy(
                ResolutionStrategy(
                    Size(1920, 1080),
                    ResolutionStrategy.FALLBACK_RULE_CLOSEST_HIGHER_THEN_LOWER
                )
            )
            .build()

    private fun bindSingle(p: ProcessCameraProvider, mode: Mode, facing: Int) {
        val selector = selectorOf(facing)
        val preview = Preview.Builder().setResolutionSelector(previewSelector()).build().also { it.surfaceProvider = previewA.surfaceProvider }
        val group = UseCaseGroup.Builder().addUseCase(preview)

        if (mode == Mode.VIDEO) {
            val vc = buildVideoCapture()
            videoCapture = vc
            group.addUseCase(vc)
            videoActive = true
        } else {
            val cap = ImageCapture.Builder()
                .setCaptureMode(ImageCapture.CAPTURE_MODE_MAXIMIZE_QUALITY)
                .setJpegQuality(100)
                .setResolutionSelector(photoSelector())
                .setFlashMode(ImageCapture.FLASH_MODE_OFF)
                .build()
            imageCapture = cap
            group.addUseCase(cap)
        }

        val cam = p.bindToLifecycle(owner, selector, group.build())
        singleCamera = cam
        hardwareMaxZoom = cam.cameraInfo.zoomState.value?.maxZoomRatio ?: 1f
        onStatus("相机就绪 · ${if (facing == CameraSelector.LENS_FACING_FRONT) "前置" else "后置"}")
        Logs.i("bind single mode=$mode facing=$facing maxZoom=$hardwareMaxZoom")
    }

    private fun tryBindDual(p: ProcessCameraProvider, mode: Mode) {
        val pairInfos = p.availableConcurrentCameraInfos.firstOrNull { list ->
            list.any { it.lensFacing == CameraSelector.LENS_FACING_BACK } &&
                    list.any { it.lensFacing == CameraSelector.LENS_FACING_FRONT }
        }
        if (pairInfos == null) {
            dualSupported = false
            onStatus(UiText.s("ui.dualUnsupported"))
            bindSingle(p, mode, lensFacing)
            return
        }
        dualSupported = true

        val backInfo = pairInfos.first { it.lensFacing == CameraSelector.LENS_FACING_BACK }
        val frontInfo = pairInfos.first { it.lensFacing == CameraSelector.LENS_FACING_FRONT }

        // 双摄：左预览接后置、右预览接前置；录像并发支持因机而异，先试，失败自动降级为拍照双摄
        val pvA = Preview.Builder().setResolutionSelector(previewSelector()).build().also { it.surfaceProvider = previewA.surfaceProvider }
        val pvB = Preview.Builder().setResolutionSelector(previewSelector()).build().also { it.surfaceProvider = previewB.surfaceProvider }

        val configs: MutableList<ConcurrentCamera.SingleCameraConfig> = mutableListOf()

        val groupA = UseCaseGroup.Builder().addUseCase(pvA)
        val groupB = UseCaseGroup.Builder().addUseCase(pvB)

        if (mode == Mode.VIDEO) {
            val va = buildVideoCapture()
            val vb = buildVideoCapture()
            groupA.addUseCase(va)
            groupB.addUseCase(vb)
            videoCapture = va
            videoCaptureB = vb
        } else {
            val ca = ImageCapture.Builder()
                .setCaptureMode(ImageCapture.CAPTURE_MODE_MAXIMIZE_QUALITY)
                .setJpegQuality(100)
                .setResolutionSelector(photoSelector())
                .build()
            val cb = ImageCapture.Builder()
                .setCaptureMode(ImageCapture.CAPTURE_MODE_MAXIMIZE_QUALITY)
                .setJpegQuality(100)
                .setResolutionSelector(photoSelector())
                .build()
            groupA.addUseCase(ca)
            groupB.addUseCase(cb)
            imageCapture = ca
            imageCaptureB = cb
            videoCapture = null
            videoCaptureB = null
            videoActive = false
        }

        configs.add(ConcurrentCamera.SingleCameraConfig(backInfo.cameraSelector, groupA.build(), owner))
        configs.add(ConcurrentCamera.SingleCameraConfig(frontInfo.cameraSelector, groupB.build(), owner))

        try {
            val cc = p.bindToLifecycle(configs)
            dualCams = cc.cameras
            dualActive = true
            videoActive = mode == Mode.VIDEO
            if (mode == Mode.VIDEO) dualVideoSupported = true
            val z = dualCams.firstOrNull()?.cameraInfo?.zoomState?.value?.maxZoomRatio
            hardwareMaxZoom = if (z != null && z > 0) z else 1f
            onStatus(UiText.s("ui.dual") + " · " + (if (mode == Mode.VIDEO) UiText.s("mode.video") else UiText.s("mode.photo")))
            Logs.i("bind dual mode=$mode maxZoom=$hardwareMaxZoom")
        } catch (t: Throwable) {
            Logs.e("bind dual failed: ${t.message}")
            if (mode == Mode.VIDEO) {
                dualVideoSupported = false
                videoCapture = null
                videoCaptureB = null
                videoActive = false
                onStatus("本机不支持双摄同时录像，已切到双摄拍照")
                // 降级：双摄拍照
                tryBindDual(p, Mode.PHOTO)
            } else {
                dualActive = false
                onStatus(UiText.s("ui.dualUnsupported"))
                bindSingle(p, Mode.PHOTO, lensFacing)
            }
        }
    }

    private fun buildVideoCapture(): VideoCapture<Recorder> {
        val size = when (settings.videoSize) {
            "4K" -> Quality.UHD
            "720P" -> Quality.HD
            else -> Quality.FHD
        }
        val selector = QualitySelector.from(size, FallbackStrategy.lowerQualityOrHigherThan(size))
        val bitrate = settings.videoBitrateMbps.coerceIn(4, 100) * 1_000_000
        val recorder = Recorder.Builder()
            .setQualitySelector(selector)
            .setTargetVideoEncodingBitRate(bitrate)
            .build()
        return VideoCapture.withOutput(recorder)
    }

    // ── 控制 ───────────────────────────────────────────────────────────

    fun setZoom(ratio: Float) {
        val cams = if (dualActive) dualCams else listOfNotNull(singleCamera)
        cams.forEach { cam ->
            try {
                cam.cameraControl.setZoomRatio(ratio.coerceIn(1f, cam.cameraInfo.zoomState.value?.maxZoomRatio ?: 1f))
            } catch (t: Throwable) {
                Logs.w("setZoom: ${t.message}")
            }
        }
    }

    fun setTorch(on: Boolean) {
        val cams = if (dualActive) dualCams else listOfNotNull(singleCamera)
        cams.forEach {
            if (it.cameraInfo.hasFlashUnit()) it.cameraControl.enableTorch(on)
        }
    }

    fun hasFlash(): Boolean {
        val cams = if (dualActive) dualCams else listOfNotNull(singleCamera)
        return cams.any { it.cameraInfo.hasFlashUnit() }
    }

    fun focusAt(x: Float, y: Float) {
        val cams = if (dualActive) dualCams else listOfNotNull(singleCamera)
        cams.forEach { cam ->
            try {
                val p = previewA.meteringPointFactory.createPoint(x, y)
                cam.cameraControl.startFocusAndMetering(FocusMeteringAction.Builder(p, FocusMeteringAction.FLAG_AF).build())
            } catch (_: Throwable) {
            }
        }
    }

    fun zoomState(): ZoomState? =
        (if (dualActive) dualCams.firstOrNull() else singleCamera)?.cameraInfo?.zoomState?.value

    // ── 拍照 ───────────────────────────────────────────────────────────

    fun takePhotoSingle(cb: (File?) -> Unit) {
        val cap = imageCapture ?: run { cb(null); return }
        val file = File(ctx.cacheDir, "shot_${System.currentTimeMillis()}.jpg")
        val opts = ImageCapture.OutputFileOptions.Builder(file).build()
        cap.takePicture(opts, ContextCompat.getMainExecutor(ctx), object : ImageCapture.OnImageSavedCallback {
            override fun onImageSaved(out: ImageCapture.OutputFileResults) {
                cb(file)
            }

            override fun onError(e: ImageCaptureException) {
                Logs.e("takePicture: ${e.message}")
                cb(null)
            }
        })
    }

    fun takePhotoDual(cb: (File?, File?) -> Unit) {
        val a = imageCapture
        val b = imageCaptureB
        if (a == null || b == null) { cb(null, null); return }

        val f1 = File(ctx.cacheDir, "dualA_${System.currentTimeMillis()}.jpg")
        val f2 = File(ctx.cacheDir, "dualB_${System.currentTimeMillis()}.jpg")
        val done = intArrayOf(0)
        val results = arrayOfNulls<File>(2)

        fun finish() {
            done[0]++
            if (done[0] >= 2) cb(results[0], results[1])
        }

        val ex = ContextCompat.getMainExecutor(ctx)
        a.takePicture(ImageCapture.OutputFileOptions.Builder(f1).build(), ex, object : ImageCapture.OnImageSavedCallback {
            override fun onImageSaved(out: ImageCapture.OutputFileResults) { results[0] = f1; finish() }
            override fun onError(e: ImageCaptureException) { Logs.e("dualA: ${e.message}"); results[0] = null; finish() }
        })
        b.takePicture(ImageCapture.OutputFileOptions.Builder(f2).build(), ex, object : ImageCapture.OnImageSavedCallback {
            override fun onImageSaved(out: ImageCapture.OutputFileResults) { results[1] = f2; finish() }
            override fun onError(e: ImageCaptureException) { Logs.e("dualB: ${e.message}"); results[1] = null; finish() }
        })
    }

    // ── 录像 ───────────────────────────────────────────────────────────

    /** 开始录像；双摄分路时返回两个 Recording，失败回调 null。 */
    fun startVideo(s: AppSettings, onSaved: (android.net.Uri) -> Unit, onErr: (String) -> Unit): Boolean {
        val vc = videoCapture ?: run { onErr("录像不可用"); return false }
        val options = outputOptions(s, "")
        var pending = vc.output.prepareRecording(ctx, options)
        if (androidx.core.content.ContextCompat.checkSelfPermission(ctx, android.Manifest.permission.RECORD_AUDIO)
            == android.content.pm.PackageManager.PERMISSION_GRANTED
        ) pending = pending.withAudioEnabled()

        recording = pending.start(ContextCompat.getMainExecutor(ctx)) { event ->
            when (event) {
                is VideoRecordEvent.Start -> onStatus(UiText.s("ui.recording"))
                is VideoRecordEvent.Finalize -> {
                    recording = null
                    if (event.hasError()) {
                        onErr("录像失败(${event.error})")
                    } else {
                        onSaved(event.outputResults.outputUri)
                    }
                }
                else -> {}
            }
        }
        videoActive = true
        return true
    }

    /** 双摄分路录像：两路各出一份。 */
    fun startVideoDual(s: AppSettings, onEach: (android.net.Uri) -> Unit, onErr: (String) -> Unit): Boolean {
        val va = videoCapture ?: return false
        val vb = videoCaptureB ?: return false

        fun startOne(vc: VideoCapture<Recorder>, suffix: String, second: Boolean) {
            val options = outputOptions(s, suffix)
            var pending = vc.output.prepareRecording(ctx, options)
            // 两路都抢麦克风会失败，只让 A 路录声音（合并时也复用 A 路音轨）
            if (!second && androidx.core.content.ContextCompat.checkSelfPermission(ctx, android.Manifest.permission.RECORD_AUDIO)
                == android.content.pm.PackageManager.PERMISSION_GRANTED
            ) pending = pending.withAudioEnabled()
            val rec = pending.start(ContextCompat.getMainExecutor(ctx)) { event ->
                if (event is VideoRecordEvent.Finalize) {
                    if (second) recordingB = null else recording = null
                    if (event.hasError()) onErr("录像失败(${event.error})") else onEach(event.outputResults.outputUri)
                }
            }
            if (second) recordingB = rec else recording = rec
        }
        return try {
            startOne(va, "_A", false)
            startOne(vb, "_B", true)
            videoActive = true
            true
        } catch (t: Throwable) {
            Logs.e("startVideoDual: ${t.message}")
            stopVideo()
            onErr("双摄录像启动失败：${t.message}")
            false
        }
    }

    fun stopVideo() {
        // 只 stop()，让 CameraX 正常走 Finalize 把文件写完；不要立刻 close()
        try { recording?.stop() } catch (_: Throwable) {}
        try { recordingB?.stop() } catch (_: Throwable) {}
        recording = null
        recordingB = null
    }

    fun releaseVideo() {
        stopVideo()
    }

    private fun outputOptions(s: AppSettings, suffix: String): MediaStoreOutputOptions {
        val name = ImageIO.buildName(s, suffix) + ".mp4"
        val values = ContentValues().apply {
            put(MediaStore.Video.Media.DISPLAY_NAME, name)
            put(MediaStore.Video.Media.MIME_TYPE, "video/mp4")
            if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.Q) {
                put(MediaStore.Video.Media.RELATIVE_PATH, s.saveFolder)
            }
        }
        return MediaStoreOutputOptions.Builder(
            ctx.contentResolver,
            MediaStore.Video.Media.EXTERNAL_CONTENT_URI
        ).setContentValues(values).build()
    }
}
