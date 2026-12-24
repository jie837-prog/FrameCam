package com.framelab.framecam

import android.content.ContentValues
import android.content.Context
import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.Rect
import android.media.MediaCodec
import android.media.MediaCodecInfo
import android.media.MediaExtractor
import android.media.MediaFormat
import android.media.MediaMetadataRetriever
import android.media.MediaMuxer
import android.net.Uri
import android.os.Build
import android.provider.MediaStore
import java.io.File
import java.nio.ByteBuffer
import kotlin.math.max
import kotlin.math.roundToInt

/**
 * 双摄「合并录像」后期合成：把两路视频各取一半拼成左右画面，重新编码成一个 MP4，
 * 音频直接复用 A 路（不重编码）。纯离线处理，录制结束后运行。
 */
object DualVideoComposer {

    private const val FPS = 30

    data class Result(val uri: Uri?, val error: String?)

    fun compose(ctx: Context, uriA: Uri, uriB: Uri, s: AppSettings, onProgress: (Float, String) -> Unit): Result {
        var muxer: MediaMuxer? = null
        var encoder: MediaCodec? = null
        var retA: MediaMetadataRetriever? = null
        var retB: MediaMetadataRetriever? = null
        var extractor: MediaExtractor? = null
        val cache = File(ctx.cacheDir, "dual_${System.currentTimeMillis()}.mp4")
        try {
            retA = MediaMetadataRetriever().apply { setDataSource(ctx, uriA) }
            retB = MediaMetadataRetriever().apply { setDataSource(ctx, uriB) }
            val durA = retA.extractMetadata(MediaMetadataRetriever.METADATA_KEY_DURATION)?.toLongOrNull() ?: 0L
            val durB = retB.extractMetadata(MediaMetadataRetriever.METADATA_KEY_DURATION)?.toLongOrNull() ?: 0L
            val durationMs = minOf(durA, durB).coerceAtLeast(1)

            val rawWA = retA.extractMetadata(MediaMetadataRetriever.METADATA_KEY_VIDEO_WIDTH)?.toIntOrNull() ?: 1920
            val rawHA = retA.extractMetadata(MediaMetadataRetriever.METADATA_KEY_VIDEO_HEIGHT)?.toIntOrNull() ?: 1080
            val rotA = retA.extractMetadata(MediaMetadataRetriever.METADATA_KEY_VIDEO_ROTATION)?.toIntOrNull() ?: 0
            val rotB = retB.extractMetadata(MediaMetadataRetriever.METADATA_KEY_VIDEO_ROTATION)?.toIntOrNull() ?: 0
            val aspectA = if (rotA == 90 || rotA == 270) rawHA.toFloat() / rawWA else rawWA.toFloat() / rawHA

            // 编码器普遍偏好 16 对齐的宽高，避免某些机型拒绝 810×720 这类尺寸
            val outH = align16(minOf(720, max(rawHA, rawWA)))
            val paneW = align16((outH * aspectA).roundToInt())
            val outW = paneW * 2

            val bitrate = (s.videoBitrateMbps * 1_000_000).coerceIn(4_000_000, 60_000_000)
            val fmt = MediaFormat.createVideoFormat(MediaFormat.MIMETYPE_VIDEO_AVC, outW, outH).apply {
                setInteger(MediaFormat.KEY_COLOR_FORMAT, MediaCodecInfo.CodecCapabilities.COLOR_FormatYUV420SemiPlanar)
                setInteger(MediaFormat.KEY_BIT_RATE, bitrate)
                setInteger(MediaFormat.KEY_FRAME_RATE, FPS)
                setInteger(MediaFormat.KEY_I_FRAME_INTERVAL, 1)
            }
            encoder = MediaCodec.createEncoderByType(MediaFormat.MIMETYPE_VIDEO_AVC).apply {
                configure(fmt, null, null, MediaCodec.CONFIGURE_FLAG_ENCODE)
                start()
            }

            extractor = try {
                MediaExtractor().apply {
                    setDataSource(ctx, uriA, null)
                    val trackIndex = firstAudioTrack(this)
                    if (trackIndex >= 0) selectTrack(trackIndex)
                }
            } catch (t: Throwable) {
                null
            }
            val audioTrackIndex = extractor?.let { firstAudioTrack(it) } ?: -1

            muxer = MediaMuxer(cache.absolutePath, MediaMuxer.OutputFormat.MUXER_OUTPUT_MPEG_4)
            var videoTrack = -1
            var audioTrack = -1
            var muxStarted = false

            val frame = Bitmap.createBitmap(outW, outH, Bitmap.Config.ARGB_8888)
            val canvas = Canvas(frame)
            val paint = Paint(Paint.FILTER_BITMAP_FLAG or Paint.DITHER_FLAG)
            val pixels = IntArray(outW * outH)
            val nv12 = ByteArray(outW * outH * 3 / 2)
            val totalFrames = ((durationMs * FPS / 1000).toInt()).coerceAtLeast(1)
            var eos = false

            val info = MediaCodec.BufferInfo()
            fun drain(end: Boolean) {
                var guard = 0
                while (true) {
                    val idx = encoder!!.dequeueOutputBuffer(info, if (end) 5000 else 0)
                    if (idx == MediaCodec.INFO_TRY_AGAIN_LATER) return
                    if (idx == MediaCodec.INFO_OUTPUT_FORMAT_CHANGED) {
                        videoTrack = muxer!!.addTrack(encoder!!.outputFormat)
                        if (audioTrackIndex >= 0 && extractor != null) {
                            try {
                                audioTrack = muxer!!.addTrack(extractor.getTrackFormat(audioTrackIndex))
                            } catch (t: Throwable) {
                                audioTrack = -1
                            }
                        }
                        muxer!!.start()
                        muxStarted = true
                        continue
                    }
                    if (idx >= 0) {
                        val buf = encoder!!.getOutputBuffer(idx) ?: continue
                        if ((info.flags and MediaCodec.BUFFER_FLAG_CODEC_CONFIG) != 0) {
                            info.size = 0
                        }
                        if (info.size > 0 && muxStarted && videoTrack >= 0) {
                            buf.position(info.offset)
                            buf.limit(info.offset + info.size)
                            muxer!!.writeSampleData(videoTrack, buf, info)
                        }
                        encoder!!.releaseOutputBuffer(idx, false)
                        if ((info.flags and MediaCodec.BUFFER_FLAG_END_OF_STREAM) != 0) {
                            eos = true
                            return
                        }
                        guard = 0
                    } else {
                        if (++guard > 8) return
                    }
                }
            }

            for (i in 0 until totalFrames) {
                val tUs = i * 1_000_000L / FPS
                val fa = frameAt(retA, tUs, rotA)
                val fb = frameAt(retB, tUs, rotB)
                canvas.drawColor(Color.BLACK)
                drawPane(canvas, fa, rect(0, 0, paneW, outH), paint)
                drawPane(canvas, fb, rect(paneW, 0, outW, outH), paint)
                frame.getPixels(pixels, 0, outW, 0, 0, outW, outH)
                argbToNv12(pixels, outW, outH, nv12)

                val inIdx = encoder!!.dequeueInputBuffer(10_000)
                if (inIdx >= 0) {
                    val ib = encoder!!.getInputBuffer(inIdx)!!
                    ib.clear()
                    ib.put(nv12)
                    encoder!!.queueInputBuffer(inIdx, 0, nv12.size, tUs, 0)
                }
                drain(false)
                if (i % 6 == 0) onProgress(0.9f * i / totalFrames, "合成中 ${i * 100 / totalFrames}%")
            }
            val inIdx = encoder!!.dequeueInputBuffer(10_000)
            if (inIdx >= 0) encoder!!.queueInputBuffer(inIdx, 0, 0, totalFrames * 1_000_000L / FPS, MediaCodec.BUFFER_FLAG_END_OF_STREAM)
            var spin = 0
            while (!eos && spin < 3000) { drain(true); spin++ }

            // 音频：直接搬 A 路的 AAC 样本（失败不影响画面成片）
            if (muxStarted && audioTrack >= 0 && extractor != null) {
                try {
                    val ab = ByteBuffer.allocateDirect(256 * 1024)
                    val bufferInfo = MediaCodec.BufferInfo()
                    var wrote = 0
                    while (true) {
                        ab.clear()
                        val size = extractor.readSampleData(ab, 0)
                        if (size < 0) break
                        bufferInfo.set(0, size, extractor.sampleTime, if (extractor.sampleFlags and MediaExtractor.SAMPLE_FLAG_SYNC != 0) MediaCodec.BUFFER_FLAG_KEY_FRAME else 0)
                        muxer!!.writeSampleData(audioTrack, ab, bufferInfo)
                        wrote += size
                        extractor.advance()
                    }
                    Logs.i("dual compose audio bytes=$wrote")
                } catch (t: Throwable) {
                    Logs.w("dual compose audio skipped: ${t.message}")
                }
            }

            if (!muxStarted) return Result(null, "编码器未产出格式")
            muxer!!.stop()
            muxer!!.release()
            muxer = null
            onProgress(0.97f, "写入相册…")

            val values = ContentValues().apply {
                put(MediaStore.Video.Media.DISPLAY_NAME, ImageIO.buildName(s, "_DUAL") + ".mp4")
                put(MediaStore.Video.Media.MIME_TYPE, "video/mp4")
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                    put(MediaStore.Video.Media.RELATIVE_PATH, s.saveFolder)
                }
            }
            val dest = ctx.contentResolver.insert(MediaStore.Video.Media.EXTERNAL_CONTENT_URI, values)
                ?: return Result(null, "无法创建相册条目")
            ctx.contentResolver.openOutputStream(dest)?.use { out ->
                cache.inputStream().use { it.copyTo(out) }
            }
            onProgress(1f, "完成")
            return Result(dest, null)
        } catch (t: Throwable) {
            Logs.e("dual compose: ${t.message}")
            return Result(null, t.message ?: "合成失败")
        } finally {
            try { muxer?.release() } catch (_: Throwable) {}
            try { encoder?.stop(); encoder?.release() } catch (_: Throwable) {}
            try { retA?.release() } catch (_: Throwable) {}
            try { retB?.release() } catch (_: Throwable) {}
            try { extractor?.release() } catch (_: Throwable) {}
            if (cache.exists()) cache.delete()
        }
    }

    private fun rect(l: Int, t: Int, r: Int, b: Int) = Rect(l, t, r, b)

    private fun drawPane(canvas: Canvas, bmp: Bitmap?, dst: Rect, paint: Paint) {
        if (bmp == null) return
        val src = Rect(0, 0, bmp.width, bmp.height)
        val srcAspect = src.width().toFloat() / src.height()
        val dstAspect = dst.width().toFloat() / dst.height()
        val crop = if (srcAspect > dstAspect) {
            val w = (src.height() * dstAspect).toInt().coerceAtLeast(1)
            val l = (src.width() - w) / 2
            Rect(l, 0, l + w, src.height())
        } else {
            val h = (src.width() / dstAspect).toInt().coerceAtLeast(1)
            val t = (src.height() - h) / 2
            Rect(0, t, src.width(), t + h)
        }
        canvas.drawBitmap(bmp, crop, dst, paint)
    }

    private fun frameAt(ret: MediaMetadataRetriever, tUs: Long, rotation: Int): Bitmap? = try {
        val raw = ret.getFrameAtTime(tUs, MediaMetadataRetriever.OPTION_CLOSEST)
        if (raw == null || rotation == 0) raw else {
            val m = android.graphics.Matrix().apply { postRotate(rotation.toFloat()) }
            val rotated = Bitmap.createBitmap(raw, 0, 0, raw.width, raw.height, m, true)
            if (rotated !== raw) raw.recycle()
            rotated
        }
    } catch (t: Throwable) {
        null
    }

    private fun firstAudioTrack(ex: MediaExtractor): Int {
        for (i in 0 until ex.trackCount) {
            val mime = ex.getTrackFormat(i).getString(MediaFormat.KEY_MIME) ?: continue
            if (mime.startsWith("audio/")) return i
        }
        return -1
    }

    /** ARGB → NV12（Y 平面 + UV 交错），供 COLOR_FormatYUV420SemiPlanar 编码器。 */
    private fun argbToNv12(argb: IntArray, w: Int, h: Int, out: ByteArray) {
        var yIdx = 0
        for (y in 0 until h) {
            val row = y * w
            for (x in 0 until w) {
                val c = argb[row + x]
                val r = (c shr 16) and 0xFF
                val g = (c shr 8) and 0xFF
                val b = c and 0xFF
                out[yIdx++] = (((66 * r + 129 * g + 25 * b + 128) shr 8) + 16).toByte()
            }
        }
        var uvIdx = w * h
        var y = 0
        while (y < h) {
            var x = 0
            while (x < w) {
                var uSum = 0
                var vSum = 0
                var n = 0
                for (dy in 0..1) for (dx in 0..1) {
                    val yy = (y + dy).coerceAtMost(h - 1)
                    val xx = (x + dx).coerceAtMost(w - 1)
                    val c = argb[yy * w + xx]
                    val r = (c shr 16) and 0xFF
                    val g = (c shr 8) and 0xFF
                    val b = c and 0xFF
                    uSum += ((-38 * r - 74 * g + 112 * b + 128) shr 8) + 128
                    vSum += ((112 * r - 94 * g - 18 * b + 128) shr 8) + 128
                    n++
                }
                out[uvIdx++] = (uSum / n).coerceIn(0, 255).toByte()
                out[uvIdx++] = (vSum / n).coerceIn(0, 255).toByte()
                x += 2
            }
            y += 2
        }
    }

    private fun even(v: Int) = if (v % 2 == 0) v else v + 1

    private fun align16(v: Int): Int {
        val n = ((v + 8) / 16) * 16
        return n.coerceAtLeast(16)
    }
}
