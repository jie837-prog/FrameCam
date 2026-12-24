package com.framelab.framecam

import android.content.Context
import android.util.Log
import java.io.File
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale

/** 轻量日志：内存环形缓冲 + 落盘，供设置页“实时日志”查看与分享。 */
object Logs {

    private const val TAG = "FrameCam"
    private const val MAX = 600
    private val lines = ArrayDeque<String>()

    @Volatile private var file: File? = null

    private var crashFile: File? = null

    fun init(ctx: Context) {
        if (crashFile != null) return
        file = File(ctx.filesDir, "framecam.log").also {
            if (it.length() > 512 * 1024) it.delete()
        }
        crashFile = File(ctx.filesDir, "crash_last.txt")
        val previous = Thread.getDefaultUncaughtExceptionHandler()
        Thread.setDefaultUncaughtExceptionHandler { t, e ->
            try {
                val sw = java.io.StringWriter()
                e.printStackTrace(java.io.PrintWriter(sw))
                crashFile?.writeText(
                    "time=" + SimpleDateFormat("yyyy-MM-dd HH:mm:ss", Locale.US).format(Date()) +
                        "\nthread=" + t.name + "\n" + sw.toString()
                )
            } catch (_: Throwable) {
            }
            if (previous != null) previous.uncaughtException(t, e) else throw e
        }
    }

    fun lastCrash(): String? {
        val f = crashFile ?: return null
        return try {
            if (f.exists() && f.length() > 0) f.readText() else null
        } catch (_: Throwable) {
            null
        }
    }

    fun clearCrash() {
        try { crashFile?.delete() } catch (_: Throwable) {}
    }

    private fun stamp(): String = SimpleDateFormat("MM-dd HH:mm:ss.SSS", Locale.US).format(Date())

    private fun push(level: String, msg: String) {
        val line = "${stamp()} $level $msg"
        synchronized(lines) {
            lines.addLast(line)
            while (lines.size > MAX) lines.removeFirst()
        }
        try {
            file?.appendText(line + "\n")
        } catch (_: Throwable) {
        }
    }

    fun d(msg: String) { push("D", msg); Log.d(TAG, msg) }
    fun i(msg: String) { push("I", msg); Log.i(TAG, msg) }
    fun w(msg: String) { push("W", msg); Log.w(TAG, msg) }
    fun e(msg: String) { push("E", msg); Log.e(TAG, msg) }

    fun dump(): String = synchronized(lines) { lines.joinToString("\n") }

    fun path(): String? = file?.absolutePath
}
