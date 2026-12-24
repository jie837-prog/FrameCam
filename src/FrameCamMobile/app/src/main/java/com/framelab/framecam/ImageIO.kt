package com.framelab.framecam

import android.content.ContentValues
import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Matrix
import android.media.ExifInterface
import android.net.Uri
import android.os.Build
import android.os.Environment
import android.provider.MediaStore
import java.io.File
import java.io.FileOutputStream
import java.text.SimpleDateFormat
import java.util.Date
import java.util.Locale
import kotlin.math.max
import kotlin.math.min
import kotlin.math.roundToInt

/** 成片解码、裁切、镜像、拼图、落盘（MediaStore，无需存储权限）。 */
object ImageIO {

    // ── 读 ─────────────────────────────────────────────────────────────

    /** 按 EXIF 摆正后的 Bitmap。 */
    fun decodeUpright(path: String, maxSide: Int = 0): Bitmap? {
        val opts = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        BitmapFactory.decodeFile(path, opts)
        if (opts.outWidth <= 0) return null
        var sample = 1
        if (maxSide > 0) {
            val longSide = max(opts.outWidth, opts.outHeight)
            while (longSide / (sample * 2) >= maxSide) sample *= 2
        }
        val bmp = BitmapFactory.decodeFile(path, BitmapFactory.Options().apply { inSampleSize = sample })
            ?: return null
        return try {
            val exif = ExifInterface(path)
            val deg = when (exif.getAttributeInt(ExifInterface.TAG_ORIENTATION, 1)) {
                ExifInterface.ORIENTATION_ROTATE_90 -> 90f
                ExifInterface.ORIENTATION_ROTATE_180 -> 180f
                ExifInterface.ORIENTATION_ROTATE_270 -> 270f
                else -> 0f
            }
            if (deg != 0f) {
                val m = Matrix().apply { postRotate(deg) }
                Bitmap.createBitmap(bmp, 0, 0, bmp.width, bmp.height, m, true)
            } else bmp
        } catch (_: Throwable) {
            bmp
        }
    }

    // ── 变换 ───────────────────────────────────────────────────────────

    fun cropToAspect(src: Bitmap, ratio: Double): Bitmap {
        val w = src.width
        val h = src.height
        val cur = w.toDouble() / h
        if (kotlin.math.abs(cur - ratio) < 0.001) return src
        return if (cur > ratio) {
            val nw = (h * ratio).roundToInt().coerceAtLeast(2)
            val x = (w - nw) / 2
            Bitmap.createBitmap(src, x, 0, nw, h)
        } else {
            val nh = (w / ratio).roundToInt().coerceAtLeast(2)
            val y = (h - nh) / 2
            Bitmap.createBitmap(src, 0, y, w, nh)
        }
    }

    /** 软件变焦：中心裁掉 (1/factor) 后再拉回原尺寸。 */
    fun softwareZoom(src: Bitmap, factor: Float): Bitmap {
        if (factor <= 1.02f) return src
        val f = factor.coerceAtMost(20f)
        val nw = (src.width / f).roundToInt().coerceAtLeast(2)
        val nh = (src.height / f).roundToInt().coerceAtLeast(2)
        val x = (src.width - nw) / 2
        val y = (src.height - nh) / 2
        val crop = Bitmap.createBitmap(src, x, y, nw, nh)
        return Bitmap.createScaledBitmap(crop, src.width, src.height, true)
    }

    fun mirror(src: Bitmap): Bitmap {
        val m = Matrix().apply { postScale(-1f, 1f) }
        return Bitmap.createBitmap(src, 0, 0, src.width, src.height, m, true)
    }

    /** 左右拼一张：两路等比缩到同一高度，并排输出。 */
    fun stitchSideBySide(left: Bitmap, right: Bitmap): Bitmap {
        val h = min(left.height, right.height)
        val lw = (left.width.toDouble() * h / left.height).roundToInt().coerceAtLeast(2)
        val rw = (right.width.toDouble() * h / right.height).roundToInt().coerceAtLeast(2)
        val l = Bitmap.createScaledBitmap(left, lw, h, true)
        val r = Bitmap.createScaledBitmap(right, rw, h, true)
        val out = Bitmap.createBitmap(lw + rw, h, Bitmap.Config.ARGB_8888)
        val canvas = android.graphics.Canvas(out)
        canvas.drawBitmap(l, 0f, 0f, null)
        canvas.drawBitmap(r, lw.toFloat(), 0f, null)
        return out
    }

    fun stitchTopBottom(top: Bitmap, bottom: Bitmap): Bitmap {
        val w = min(top.width, bottom.width)
        val th = (top.height.toDouble() * w / top.width).roundToInt().coerceAtLeast(2)
        val bh = (bottom.height.toDouble() * w / bottom.width).roundToInt().coerceAtLeast(2)
        val t = Bitmap.createScaledBitmap(top, w, th, true)
        val bmp = Bitmap.createScaledBitmap(bottom, w, bh, true)
        val out = Bitmap.createBitmap(w, th + bh, Bitmap.Config.ARGB_8888)
        val canvas = android.graphics.Canvas(out)
        canvas.drawBitmap(t, 0f, 0f, null)
        canvas.drawBitmap(bmp, 0f, th.toFloat(), null)
        return out
    }

    // ── 落盘 ───────────────────────────────────────────────────────────

    private fun mimeOf(format: String) = when (format.uppercase(Locale.US)) {
        "PNG" -> "image/png"
        "WEBP" -> "image/webp"
        else -> "image/jpeg"
    }

    private fun compressFormat(format: String) = when (format.uppercase(Locale.US)) {
        "PNG" -> Bitmap.CompressFormat.PNG
        "WEBP" -> if (Build.VERSION.SDK_INT >= 30) Bitmap.CompressFormat.WEBP_LOSSLESS else Bitmap.CompressFormat.WEBP
        else -> Bitmap.CompressFormat.JPEG
    }

    fun buildName(s: AppSettings, suffix: String = ""): String {
        val now = Date()
        var name = s.fileNamePattern
            .replace("{yyyyMMdd}", SimpleDateFormat("yyyyMMdd", Locale.US).format(now))
            .replace("{hhmmss}", SimpleDateFormat("HHmmss", Locale.US).format(now))
            .replace("{ms}", SimpleDateFormat("SSS", Locale.US).format(now))
        if (name == s.fileNamePattern) name = "FRAMECAM_" + SimpleDateFormat("yyyyMMdd_HHmmss", Locale.US).format(now)
        return name + suffix
    }

    fun saveBitmap(ctx: Context, bmp: Bitmap, s: AppSettings, suffix: String = ""): Uri? {
        val format = s.stillFormat
        val name = buildName(s, suffix) + "." + format.lowercase(Locale.US)
        val mime = mimeOf(format)
        val resolver = ctx.contentResolver
        val folder = s.saveFolder.trim('/').ifEmpty { "Pictures/FrameCam" }

        return try {
            val values = ContentValues().apply {
                put(MediaStore.Images.Media.DISPLAY_NAME, name)
                put(MediaStore.Images.Media.MIME_TYPE, mime)
                put(MediaStore.Images.Media.DATE_ADDED, System.currentTimeMillis() / 1000)
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                    put(MediaStore.Images.Media.RELATIVE_PATH, folder)
                    put(MediaStore.Images.Media.IS_PENDING, 1)
                }
            }

            val collection = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q)
                MediaStore.Images.Media.getContentUri(MediaStore.VOLUME_EXTERNAL_PRIMARY)
            else
                MediaStore.Images.Media.EXTERNAL_CONTENT_URI

            if (Build.VERSION.SDK_INT < Build.VERSION_CODES.Q) {
                val dir = File(Environment.getExternalStorageDirectory(), folder)
                dir.mkdirs()
                val f = File(dir, name)
                FileOutputStream(f).use { bmp.compress(compressFormat(format), 95, it) }
                values.put(MediaStore.Images.Media.DATA, f.absolutePath)
            }

            val uri = resolver.insert(collection, values)
            if (uri != null && Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                resolver.openOutputStream(uri)?.use { bmp.compress(compressFormat(format), 95, it) }
                val done = ContentValues().apply { put(MediaStore.Images.Media.IS_PENDING, 0) }
                resolver.update(uri, done, null, null)
            }
            uri
        } catch (t: Throwable) {
            Logs.e("ImageIO.save: ${t.message ?: "save failed"}")
            null
        }
    }

    /** 相册最新一张缩略图。 */
    fun latestThumb(ctx: Context, sizePx: Int): Bitmap? {
        return try {
            val cursor = ctx.contentResolver.query(
                MediaStore.Images.Media.EXTERNAL_CONTENT_URI,
                arrayOf(MediaStore.Images.Media._ID),
                null, null,
                MediaStore.Images.Media.DATE_ADDED + " DESC"
            )
            cursor?.use {
                if (it.moveToFirst()) {
                    val id = it.getLong(0)
                    val uri = Uri.withAppendedPath(MediaStore.Images.Media.EXTERNAL_CONTENT_URI, id.toString())
                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                        ctx.contentResolver.loadThumbnail(uri, android.util.Size(sizePx, sizePx), null)
                    } else {
                        val opts = BitmapFactory.Options().apply { inSampleSize = 8 }
                        ctx.contentResolver.openInputStream(uri)?.use { ins ->
                            BitmapFactory.decodeStream(ins, null, opts)
                        }
                    }
                } else null
            }
        } catch (_: Throwable) {
            null
        }
    }
}
