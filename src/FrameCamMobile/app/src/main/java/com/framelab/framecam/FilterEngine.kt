package com.framelab.framecam

import android.graphics.Bitmap
import android.graphics.ColorMatrix

/**
 * 滤镜链 —— 与桌面版 FilterChain.cs 一一对应：
 * 每个预设压成「3×256 查找表 + 可选 3×3 通道矩阵」，
 * 成片走精确查表；实时预览从同一张表拟合近似 ColorMatrix。
 */
object FilterEngine {

    data class Preset(val id: String, val zh: String, val en: String)

    val presets: List<Preset> = listOf(
        Preset("None", "原片", "Neutral"),
        Preset("Mono", "黑白", "Mono"),
        Preset("MonoHard", "硬黑白", "Mono HC"),
        Preset("Film", "胶片", "Film"),
        Preset("Cool", "冷调", "Cool"),
        Preset("Warm", "暖调", "Warm"),
        Preset("TealOrange", "青橙", "Teal / Orange"),
        Preset("Sakura", "樱粉", "Sakura"),
        Preset("Fade", "褪色", "Fade"),
        Preset("Neon", "霓虹", "Neon"),
        Preset("Noir", "夜视", "Noir"),
        Preset("Infrared", "红外", "Infrared"),
        Preset("GoldenHour", "金时", "Golden Hour"),
        Preset("Dusk", "暮色", "Dusk"),
        Preset("Autumn", "秋日", "Autumn"),
        Preset("Bleach", "漂白", "Bleach"),
        Preset("Olive", "橄榄", "Olive"),
        Preset("Ice", "冰蓝", "Ice"),
        Preset("Steel", "钢灰", "Steel"),
        Preset("Pastel", "糖霜", "Pastel"),
        Preset("Candy", "糖果", "Candy"),
        Preset("Velvet", "丝绒", "Velvet"),
        Preset("Sepia", "褐调", "Sepia"),
        Preset("Pacific", "青碧", "Pacific"),
        Preset("Cyber", "赛博", "Cyber"),
        Preset("Mint", "薄荷", "Mint")
    )

    fun presetOf(id: String): Preset = presets.firstOrNull { it.id == id } ?: presets[0]

    fun displayName(id: String): String {
        val p = presetOf(id)
        return when (UiText.current) {
            "en", "ko" -> p.en
            else -> p.zh
        }
    }

    // ── 查找表 ──────────────────────────────────────────────────────────

    class Lut {
        var diagonal = true
        var m = DoubleArray(9)
        val r = IntArray(256)
        val g = IntArray(256)
        val b = IntArray(256)
        var strength = 1.0

        fun setMatrix(vararg v: Double) {
            diagonal = false
            m = when {
                v.size >= 9 -> v.copyOf(9)
                v.size == 3 -> doubleArrayOf(
                    v[0], v[1], v[2],
                    v[0], v[1], v[2],
                    v[0], v[1], v[2]
                )
                else -> doubleArrayOf(
                    1.0, 0.0, 0.0,
                    0.0, 1.0, 0.0,
                    0.0, 0.0, 1.0
                )
            }
        }
    }

    private var cache: Lut? = null
    private var cacheKey = ""

    fun buildLut(st: FilterState): Lut {
        val key = "${st.preset}|${st.strength}|${st.exposure}|${st.contrast}|${st.saturation}|${st.kelvin}|${st.gain}"
        cache?.let { if (key == cacheKey) return it }
        val lut = Lut()
        lut.strength = st.strength.coerceIn(0.0, 1.0)

        val gainV = Math.pow(2.0, st.exposure) * st.gain.coerceIn(1.0, 8.0)
        val contrast = 1 + st.contrast.coerceIn(-1.0, 1.0) * 0.9
        val sat = 1 + st.saturation.coerceIn(-1.0, 1.0) * 0.9
        val kelvin = st.kelvin.coerceIn(2500, 9000)
        val warm = (5600 - kelvin) / 3100.0

        for (i in 0..255) {
            var v = i.toDouble()
            v = 128 + (v - 128) * contrast
            v = 128 + (v - 128) * sat
            v *= gainV
            v = v.coerceIn(0.0, 255.0)

            val rgb = doubleArrayOf(
                v + warm * 26 * (v / 255.0),
                v,
                v - warm * 26 * (v / 255.0)
            )
            curve(st.preset, i / 255.0, rgb)

            lut.r[i] = clamp255(rgb[0])
            lut.g[i] = clamp255(rgb[1])
            lut.b[i] = clamp255(rgb[2])
        }

        when (st.preset) {
            "Mono" -> lut.setMatrix(0.2126, 0.7152, 0.0722)
            "MonoHard" -> {
                lut.setMatrix(0.2126, 0.7152, 0.0722)
                sCurve(lut.r, 2.2); sCurve(lut.g, 2.2); sCurve(lut.b, 2.2)
            }
            "Noir" -> {
                lut.setMatrix(0.10, 0.86, 0.04)
                shade(lut.r, 1.06, 0.0, 12.0); shade(lut.g, 1.12, 0.0, 18.0); shade(lut.b, 1.04, 0.0, 10.0)
            }
            "Bleach" -> {
                lut.setMatrix(
                    0.45 * 0.2126 + 0.55, 0.45 * 0.7152, 0.45 * 0.0722,
                    0.45 * 0.2126, 0.45 * 0.7152 + 0.55, 0.45 * 0.0722,
                    0.45 * 0.2126, 0.45 * 0.7152, 0.45 * 0.0722 + 0.55
                )
                sCurve(lut.r, 1.55); sCurve(lut.g, 1.55); sCurve(lut.b, 1.55)
            }
            "Steel" -> {
                lut.setMatrix(
                    0.70 * 0.2126 + 0.30, 0.70 * 0.7152, 0.70 * 0.0722,
                    0.70 * 0.2126, 0.70 * 0.7152 + 0.30, 0.70 * 0.0722,
                    0.70 * 0.2126, 0.70 * 0.7152, 0.70 * 0.0722 + 0.30
                )
                shade(lut.r, 0.96, 2.0, 6.0); shade(lut.g, 1.0, 4.0, 4.0); shade(lut.b, 1.06, 6.0, 2.0)
            }
            "Sepia" -> {
                lut.setMatrix(
                    0.393, 0.769, 0.189,
                    0.349, 0.686, 0.168,
                    0.272, 0.534, 0.131
                )
                shade(lut.r, 1.02, 6.0, 4.0); shade(lut.g, 1.0, 2.0, 6.0); shade(lut.b, 0.96, 0.0, 8.0)
            }
            "Infrared" -> lut.setMatrix(
                0.02, 0.10, 1.06,
                0.10, 0.88, 0.02,
                1.10, 0.02, 0.00
            )
        }
        cache = lut
        cacheKey = key
        return lut
    }

    /** 通道曲线：与桌面版 PresetCurve 的分段逻辑逐行对齐。 */
    private fun curve(p: String, t: Double, rgb: DoubleArray) {
        var r = rgb[0]; var g = rgb[1]; var b = rgb[2]
        fun lift(v: Double, amount: Double) = v + amount * (1 - v / 255.0)

        when (p) {
            "Film" -> {
                r += 22 * t + 10
                g += 8 - 12 * (1 - t)
                b += 28 * (1 - t) + 10
                r = lift(r, 20.0); g = lift(g, 16.0); b = lift(b, 22.0)
            }
            "Cool" -> {
                r -= 20 * (0.4 + 0.6 * t)
                g += 4 * t
                b += 30 * (0.5 + 0.5 * t)
            }
            "Warm" -> {
                r += 32 * (0.4 + 0.6 * t)
                g += 10 * t
                b -= 26 * (0.4 + 0.6 * t)
            }
            "TealOrange" -> {
                if (t < 0.5) {
                    val k = (0.5 - t) * 2
                    r -= 30 * k; g += 16 * k; b += 52 * k
                } else {
                    val k = (t - 0.5) * 2
                    r += 58 * k; g += 22 * k; b -= 34 * k
                }
            }
            "Sakura" -> {
                r += 26 * (0.35 + 0.65 * t)
                g -= 8 * (0.2 + 0.5 * t)
                b += 18 * (0.4 + 0.4 * t)
                r = lift(r, 10.0); b = lift(b, 14.0)
            }
            "Fade" -> {
                r = lift(r, 30.0); g = lift(g, 28.0); b = lift(b, 32.0)
                r = 128 + (r - 128) * 0.86
                g = 128 + (g - 128) * 0.84
                b = 128 + (b - 128) * 0.88
            }
            "Neon" -> {
                r = 128 + (r - 128) * 1.55 + 14
                g = 128 + (g - 128) * 1.3 - 10
                b = 128 + (b - 128) * 1.75 + 24
            }
            "GoldenHour" -> {
                r += 34 * t + 8
                g += 18 * t + 2
                b -= 16 * t + 4
                r = lift(r, 12.0); g = lift(g, 8.0)
            }
            "Dusk" -> {
                if (t < 0.5) {
                    val k = (0.5 - t) * 2
                    r -= 4 * k; g -= 12 * k; b += 30 * k
                } else {
                    val k = (t - 0.5) * 2
                    r += 40 * k; g += 12 * k; b -= 6 * k
                }
            }
            "Autumn" -> {
                r += 26 * (0.5 + 0.5 * t)
                g += 7 * t
                b -= 24 * (0.4 + 0.6 * t)
                r = lift(r, 8.0)
            }
            "Olive" -> {
                r += 14 * (0.5 + 0.5 * t)
                g += 12 * (0.4 + 0.6 * t)
                b -= 22 * (0.5 + 0.5 * t)
                g = lift(g, 8.0)
            }
            "Ice" -> {
                r -= 22 * (0.5 + 0.5 * t)
                g += 8 * t
                b += 34 * (0.4 + 0.6 * t)
                b = lift(b, 14.0); g = lift(g, 6.0)
            }
            "Pastel" -> {
                r = 128 + (r - 128) * 0.82 + 18
                g = 128 + (g - 128) * 0.82 + 12
                b = 128 + (b - 128) * 0.86 + 20
                r = lift(r, 18.0); b = lift(b, 16.0)
            }
            "Candy" -> {
                r = 128 + (r - 128) * 1.35 + 16
                g = 128 + (g - 128) * 1.12 + 6
                b = 128 + (b - 128) * 1.45 + 18
            }
            "Velvet" -> {
                r += 18 * t + 8
                g -= 14 * (0.4 + 0.6 * t)
                b += 28 * (0.5 + 0.5 * t)
                b = lift(b, 10.0)
            }
            "Pacific" -> {
                r -= 26 * (0.6 + 0.4 * t)
                g += 16 * (0.4 + 0.6 * t)
                b += 18 * (0.5 + 0.5 * t)
                g = lift(g, 10.0)
            }
            "Cyber" -> {
                if (t < 0.5) {
                    val k = (0.5 - t) * 2
                    r -= 8 * k; g += 2 * k; b += 42 * k
                } else {
                    val k = (t - 0.5) * 2
                    r += 46 * k; g += 6 * k; b += 26 * k
                }
            }
            "Mint" -> {
                r -= 16 * (0.4 + 0.6 * t)
                g += 24 * (0.5 + 0.5 * t)
                b += 10 * (0.4 + 0.6 * t)
                g = lift(g, 14.0); b = lift(b, 8.0)
            }
        }
        rgb[0] = r; rgb[1] = g; rgb[2] = b
    }

    private fun clamp255(v: Double): Int {
        val x = if (v < 0) 0.0 else if (v > 255) 255.0 else v
        return Math.round(x).toInt()
    }

    private fun sCurve(tbl: IntArray, k: Double) {
        for (i in 0..255) {
            var s = 0.5 + (i / 255.0 - 0.5) * k
            s = s.coerceIn(0.0, 1.0)
            s = s * s * (3 - 2 * s)
            tbl[i] = clamp255(s * 255)
        }
    }

    private fun shade(tbl: IntArray, mul: Double, offset: Double, gammaK: Double) {
        for (i in 0..255) {
            val v = Math.pow(i / 255.0, 1 + gammaK / 100.0) * 255 * mul + offset
            tbl[i] = clamp255(v)
        }
    }

    // ── 应用到 Bitmap ───────────────────────────────────────────────────

    fun apply(src: Bitmap, st: FilterState): Bitmap {
        if (!st.anyEffect) return src
        val w = src.width
        val h = src.height
        val lut = buildLut(st)
        val pixels = IntArray(w * h)
        src.getPixels(pixels, 0, w, 0, 0, w, h)

        val s = lut.strength
        val inv = 1.0 - s
        val rT = lut.r; val gT = lut.g; val bT = lut.b

        if (lut.diagonal) {
            for (i in pixels.indices) {
                val c = pixels[i]
                val a = c ushr 24
                val r = (c shr 16 and 0xFF)
                val g = (c shr 8 and 0xFF)
                val b = c and 0xFF
                val nr = if (s >= 1.0) rT[r] else (r * inv + rT[r] * s).toInt()
                val ng = if (s >= 1.0) gT[g] else (g * inv + gT[g] * s).toInt()
                val nb = if (s >= 1.0) bT[b] else (b * inv + bT[b] * s).toInt()
                pixels[i] = (a shl 24) or (nr shl 16) or (ng shl 8) or nb
            }
        } else {
            val m = lut.m
            for (i in pixels.indices) {
                val c = pixels[i]
                val a = c ushr 24
                val r0 = (c shr 16 and 0xFF)
                val g0 = (c shr 8 and 0xFF)
                val b0 = c and 0xFF
                var rr = (m[0] * r0 + m[1] * g0 + m[2] * b0).toInt()
                var gg = (m[3] * r0 + m[4] * g0 + m[5] * b0).toInt()
                var bb = (m[6] * r0 + m[7] * g0 + m[8] * b0).toInt()
                if (rr < 0) rr = 0 else if (rr > 255) rr = 255
                if (gg < 0) gg = 0 else if (gg > 255) gg = 255
                if (bb < 0) bb = 0 else if (bb > 255) bb = 255
                val fr = rT[rr]; val fg = gT[gg]; val fb = bT[bb]
                val nr = (r0 * inv + fr * s).toInt()
                val ng = (g0 * inv + fg * s).toInt()
                val nb = (b0 * inv + fb * s).toInt()
                pixels[i] = (a shl 24) or (nr shl 16) or (ng shl 8) or nb
            }
        }

        return Bitmap.createBitmap(pixels, w, h, Bitmap.Config.ARGB_8888)
    }

    /**
     * 预览近似矩阵：从 LUT 采样 黑/红/绿/蓝 四点，拟合成 3×4 线性矩阵。
     * ColorMatrix 的 RGB 系数按 0..1 归一，平移项按 0..255。
     */
    fun previewMatrix(st: FilterState): ColorMatrix {
        val lut = buildLut(st)

        fun one(r: Double, g: Double, b: Double): DoubleArray {
            if (lut.diagonal) {
                val ri = r.toInt().coerceIn(0, 255)
                val gi = g.toInt().coerceIn(0, 255)
                val bi = b.toInt().coerceIn(0, 255)
                return doubleArrayOf(lut.r[ri].toDouble(), lut.g[gi].toDouble(), lut.b[bi].toDouble())
            }
            val rr = (lut.m[0] * r + lut.m[1] * g + lut.m[2] * b).coerceIn(0.0, 255.0).toInt()
            val gg = (lut.m[3] * r + lut.m[4] * g + lut.m[5] * b).coerceIn(0.0, 255.0).toInt()
            val bb = (lut.m[6] * r + lut.m[7] * g + lut.m[8] * b).coerceIn(0.0, 255.0).toInt()
            return doubleArrayOf(lut.r[rr].toDouble(), lut.g[gg].toDouble(), lut.b[bb].toDouble())
        }

        val s = lut.strength
        val black = one(0.0, 0.0, 0.0)
        val cr = one(255.0, 0.0, 0.0)
        val cg = one(0.0, 255.0, 0.0)
        val cb = one(0.0, 0.0, 255.0)

        fun col(filtered: DoubleArray, channel: Int) =
            ((1 - s) * (if (channel == 0) 1.0 else 0.0) + s * (filtered[channel] - black[channel]) / 255.0).toFloat()

        val m = FloatArray(20)
        m[0] = col(cr, 0); m[1] = col(cg, 0); m[2] = col(cb, 0); m[3] = 0f; m[4] = (s * black[0]).toFloat()
        m[5] = col(cr, 1); m[6] = col(cg, 1); m[7] = col(cb, 1); m[8] = 0f; m[9] = (s * black[1]).toFloat()
        m[10] = col(cr, 2); m[11] = col(cg, 2); m[12] = col(cb, 2); m[13] = 0f; m[14] = (s * black[2]).toFloat()
        m[15] = 0f; m[16] = 0f; m[17] = 0f; m[18] = 1f; m[19] = 0f
        return ColorMatrix(m)
    }
}

/** 滤镜参数快照，等价桌面版 FilterSettings。 */
data class FilterState(
    val preset: String = "None",
    val strength: Double = 1.0,
    val exposure: Double = 0.0,
    val contrast: Double = 0.0,
    val saturation: Double = 0.0,
    val kelvin: Int = 5600,
    val gain: Double = 1.0
) {
    val anyEffect: Boolean
        get() = preset != "None" || exposure != 0.0 || contrast != 0.0 ||
                saturation != 0.0 || kelvin != 5600 || gain != 1.0

    companion object {
        fun from(s: AppSettings) = FilterState(
            s.filterPreset, s.filterStrength.toDouble(), s.filterExposure.toDouble(),
            s.filterContrast.toDouble(), s.filterSaturation.toDouble(), s.filterKelvin, s.filterGain.toDouble()
        )
    }
}
