package com.framelab.framecam

import android.content.Context
import android.content.res.Configuration
import androidx.core.content.ContextCompat

/** 与桌面版 Theme.cs 同源的两套配色；快门质感决定强调色。 */
data class Palette(
    val bg: Int,
    val stage: Int,
    val panel: Int,
    val panelAlt: Int,
    val chip: Int,
    val line: Int,
    val text: Int,
    val dim: Int,
    val accent: Int,
    val accentSoft: Int,
    val warn: Int,
    val isLight: Boolean
)

/** 强调色上的文字颜色：亮底用深字，暗底用白字。 */
fun onAccent(argb: Int): Int {
    val lum = (((argb shr 16) and 0xFF) * 0.299 + ((argb shr 8) and 0xFF) * 0.587 + (argb and 0xFF) * 0.114) / 255.0
    return if (lum > 0.62) 0xFF16171C.toInt() else 0xFFFFFFFF.toInt()
}

object ThemeManager {

    fun isLight(ctx: Context, s: AppSettings): Boolean = when (s.themeMode) {
        "light" -> true
        "dark" -> false
        else -> (ctx.resources.configuration.uiMode and Configuration.UI_MODE_NIGHT_MASK) ==
                Configuration.UI_MODE_NIGHT_YES
    }

    fun palette(ctx: Context, s: AppSettings): Palette {
        val light = isLight(ctx, s)
        val jellyAccent = ContextCompat.getColor(ctx, R.color.fc_jelly_1)

        return if (light) {
            Palette(
                bg = 0xFFFFFFFF.toInt(),
                stage = 0xFFE8EAF0.toInt(),
                panel = 0xFFFFFFFF.toInt(),
                panelAlt = 0xF2F4F5F9.toInt(),
                chip = 0xE6EAECF3.toInt(),
                line = 0x1A1B1B22,
                text = 0xFF16171C.toInt(),
                dim = 0xFF6A6C78.toInt(),
                accent = 0xFF16171C.toInt(),
                accentSoft = 0x1416171C,
                warn = 0xFFE03A4E.toInt(),
                isLight = true
            )
        } else {
            Palette(
                bg = 0xFF08080A.toInt(),
                stage = 0xFF000000.toInt(),
                panel = 0xDB141419.toInt(),
                panelAlt = 0xEB1C1C23.toInt(),
                chip = 0xE622222B.toInt(),
                line = 0x17FFFFFF,
                text = 0xFFF2F2F7.toInt(),
                dim = 0xFF8C8E9C.toInt(),
                accent = 0xFFFFFFFF.toInt(),
                accentSoft = 0x1FFFFFFF,
                warn = 0xFFFF4757.toInt(),
                isLight = false
            )
        }
    }
}
