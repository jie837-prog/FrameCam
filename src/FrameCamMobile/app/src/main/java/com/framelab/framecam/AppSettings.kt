package com.framelab.framecam

import android.content.Context
import android.content.SharedPreferences

/**
 * 本地配置。字段与桌面版 AppSettings 对齐，另外补充手机端专属项。
 */
class AppSettings private constructor(ctx: Context) {

    private val sp: SharedPreferences = ctx.getSharedPreferences("framecam", Context.MODE_PRIVATE)

    // ── 通用 ────────────────────────────────────────────────────────────
    var themeMode: String          // dark / light / system
        get() = sp.getString("themeMode", "dark")!!
        set(v) = sp.edit().putString("themeMode", v).apply()

    var lightTheme: Boolean        // 解析后的最终值，仅运行时用
        get() = sp.getBoolean("lightTheme", false)
        set(v) = sp.edit().putBoolean("lightTheme", v).apply()

    var language: String           // zh / en / ko
        get() = sp.getString("language", "zh")!!
        set(v) = sp.edit().putString("language", v).apply()

    var shutterStyle: String       // jelly / white / dark
        get() = sp.getString("shutterStyle", "jelly")!!
        set(v) = sp.edit().putString("shutterStyle", v).apply()

    var saveFolder: String         // MediaStore 子目录，形如 Pictures/FrameCam
        get() = sp.getString("saveFolder", "Pictures/FrameCam")!!
        set(v) = sp.edit().putString("saveFolder", v.trim().trim('/').ifEmpty { "Pictures/FrameCam" }).apply()

    var fileNamePattern: String
        get() = sp.getString("fileNamePattern", "FRAMECAM_{yyyyMMdd}_{HHmmss}")!!
        set(v) = sp.edit().putString("fileNamePattern", v).apply()

    var defaultLens: String        // back / front
        get() = sp.getString("defaultLens", "back")!!
        set(v) = sp.edit().putString("defaultLens", v).apply()

    var volumeKeyShutter: Boolean
        get() = sp.getBoolean("volumeKeyShutter", true)
        set(v) = sp.edit().putBoolean("volumeKeyShutter", v).apply()

    var shutterSound: Boolean
        get() = sp.getBoolean("shutterSound", true)
        set(v) = sp.edit().putBoolean("shutterSound", v).apply()

    var keepScreenOn: Boolean
        get() = sp.getBoolean("keepScreenOn", true)
        set(v) = sp.edit().putBoolean("keepScreenOn", v).apply()

    // ── 拍摄 ────────────────────────────────────────────────────────────
    var stillFormat: String        // JPG / PNG / WEBP
        get() = sp.getString("stillFormat", "JPG")!!
        set(v) = sp.edit().putString("stillFormat", v).apply()

    var aspectRatio: String        // 1:1 3:2 2:3 4:3 3:4 9:16 16:9 9:21 21:9
        get() = sp.getString("aspectRatio", "16:9")!!
        set(v) = sp.edit().putString("aspectRatio", v).apply()

    var gridMode: String           // NONE / THIRD / NINE
        get() = sp.getString("gridMode", "THIRD")!!
        set(v) = sp.edit().putString("gridMode", v).apply()

    var levelOn: Boolean
        get() = sp.getBoolean("levelOn", true)
        set(v) = sp.edit().putBoolean("levelOn", v).apply()

    var mirror: Boolean
        get() = sp.getBoolean("mirror", false)
        set(v) = sp.edit().putBoolean("mirror", v).apply()

    var mirrorVideo: Boolean
        get() = sp.getBoolean("mirrorVideo", true)
        set(v) = sp.edit().putBoolean("mirrorVideo", v).apply()

    var timerSec: Int              // 0 / 3 / 5 / 10
        get() = sp.getInt("timerSec", 0)
        set(v) = sp.edit().putInt("timerSec", v).apply()

    var burst: Int                 // 1..5 每秒连拍张数
        get() = sp.getInt("burst", 1)
        set(v) = sp.edit().putInt("burst", v.coerceIn(1, 5)).apply()

    var photoZoomMax: Int          // 20 倍软件变焦
        get() = sp.getInt("photoZoomMax", 20)
        set(v) = sp.edit().putInt("photoZoomMax", v).apply()

    var videoZoomMax: Int          // 10 倍
        get() = sp.getInt("videoZoomMax", 10)
        set(v) = sp.edit().putInt("videoZoomMax", v).apply()

    var faceDetect: Boolean
        get() = sp.getBoolean("faceDetect", true)
        set(v) = sp.edit().putBoolean("faceDetect", v).apply()

    // ── 录像 ────────────────────────────────────────────────────────────
    var videoSize: String          // 1080P / 720P / 4K
        get() = sp.getString("videoSize", "1080P")!!
        set(v) = sp.edit().putString("videoSize", v).apply()

    var videoCodec: String         // H264 / H265
        get() = sp.getString("videoCodec", "H264")!!
        set(v) = sp.edit().putString("videoCodec", v).apply()

    var videoBitrateMbps: Int
        get() = sp.getInt("videoBitrateMbps", 24)
        set(v) = sp.edit().putInt("videoBitrateMbps", v.coerceIn(6, 80)).apply()

    var dualMainFront: Boolean     // true 前置主画面 / false 后置主画面
        get() = sp.getBoolean("dualMainFront", false)
        set(v) = sp.edit().putBoolean("dualMainFront", v).apply()

    // ── 滤镜 ────────────────────────────────────────────────────────────
    var filterPreset: String
        get() = sp.getString("filterPreset", "None")!!
        set(v) = sp.edit().putString("filterPreset", v).apply()

    var filterStrength: Float
        get() = sp.getFloat("filterStrength", 1f)
        set(v) = sp.edit().putFloat("filterStrength", v.coerceIn(0f, 1f)).apply()

    var filterExposure: Float
        get() = sp.getFloat("filterExposure", 0f)
        set(v) = sp.edit().putFloat("filterExposure", v.coerceIn(-3f, 3f)).apply()

    var filterContrast: Float
        get() = sp.getFloat("filterContrast", 0f)
        set(v) = sp.edit().putFloat("filterContrast", v.coerceIn(-1f, 1f)).apply()

    var filterSaturation: Float
        get() = sp.getFloat("filterSaturation", 0f)
        set(v) = sp.edit().putFloat("filterSaturation", v.coerceIn(-1f, 1f)).apply()

    var filterKelvin: Int
        get() = sp.getInt("filterKelvin", 5600)
        set(v) = sp.edit().putInt("filterKelvin", v.coerceIn(2500, 9000)).apply()

    var filterGain: Float
        get() = sp.getFloat("filterGain", 1f)
        set(v) = sp.edit().putFloat("filterGain", v.coerceIn(1f, 8f)).apply()

    // ── 设备 ────────────────────────────────────────────────────────────
    var lastDeviceId: String
        get() = sp.getString("lastDeviceId", "")!!
        set(v) = sp.edit().putString("lastDeviceId", v).apply()

    var lastDeviceName: String
        get() = sp.getString("lastDeviceName", "")!!
        set(v) = sp.edit().putString("lastDeviceName", v).apply()

    fun resetAll() = sp.edit().clear().apply()

    companion object {
        @Volatile private var inst: AppSettings? = null

        fun get(ctx: Context): AppSettings =
            inst ?: synchronized(this) {
                inst ?: AppSettings(ctx.applicationContext).also { inst = it }
            }

        /** "16:9" → 1.777…，解析失败回落 16:9。 */
        fun aspectOf(ratio: String): Double {
            val parts = ratio.split(':')
            if (parts.size == 2) {
                val w = parts[0].toDoubleOrNull()
                val h = parts[1].toDoubleOrNull()
                if (w != null && h != null && h > 0) return w / h
            }
            return 16.0 / 9.0
        }
    }
}
