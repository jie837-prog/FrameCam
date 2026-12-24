package com.framelab.framecam

import android.animation.ValueAnimator
import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.Paint
import android.graphics.RectF
import android.util.AttributeSet
import android.view.View
import kotlin.math.abs
import kotlin.math.min

/** 取景区叠加层：画幅遮罩 + 网格 + 对焦圈 + 水平仪。 */
class OverlayView @JvmOverloads constructor(
    ctx: Context, attrs: AttributeSet? = null
) : View(ctx, attrs) {

    var gridMode: String = "THIRD"
        set(v) { field = v; invalidate() }

    var aspectRatio: String = "16:9"
        set(v) { field = v; invalidate() }

    var showLevel: Boolean = true
        set(v) { field = v; invalidate() }

    var mirrorPreview: Boolean = false
        set(v) { field = v; invalidate() }

    private var rollDeg = 0f
    fun setRoll(deg: Float) {
        rollDeg = deg
        if (showLevel) invalidate()
    }

    private val dimPaint = Paint().apply { color = 0x66000000; style = Paint.Style.FILL }
    private val linePaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = 0x33FFFFFF; strokeWidth = 1.2f
    }
    private val borderPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = 0x40FFFFFF; strokeWidth = 2f
    }
    private val focusPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply {
        color = 0xFFFFD166.toInt(); strokeWidth = 3f; style = Paint.Style.STROKE
    }
    private val levelPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { strokeWidth = 2f }

    private var focusX = -1f
    private var focusY = -1f
    private var focusAnim = 0f

    private var anim: ValueAnimator? = null

    fun focusAt(x: Float, y: Float) {
        focusX = x; focusY = y
        anim?.cancel()
        anim = ValueAnimator.ofFloat(0f, 1f).apply {
            duration = 700
            addUpdateListener {
                focusAnim = it.animatedValue as Float
                invalidate()
            }
        }.also { it.start() }
    }

    fun clearFocusPoint() {
        focusX = -1f; focusY = -1f
        invalidate()
    }

    override fun onDraw(canvas: Canvas) {
        super.onDraw(canvas)
        val w = width.toFloat()
        val h = height.toFloat()
        if (w <= 0 || h <= 0) return

        val ratio = AppSettings.aspectOf(aspectRatio)
        val frame = frameRect(w, h, ratio)

        // 画幅外的暗遮罩
        if (frame.width() < w - 1 || frame.height() < h - 1) {
            canvas.drawRect(0f, 0f, w, frame.top, dimPaint)
            canvas.drawRect(0f, frame.bottom, w, h, dimPaint)
            canvas.drawRect(0f, frame.top, frame.left, frame.bottom, dimPaint)
            canvas.drawRect(frame.right, frame.top, w, frame.bottom, dimPaint)
        }
        canvas.drawRect(frame, borderPaint)

        // 网格
        if (gridMode != "NONE") {
            val n = if (gridMode == "NINE") 3 else 2
            for (i in 1..n) {
                val x = frame.left + frame.width() * i / (n + 1)
                canvas.drawLine(x, frame.top, x, frame.bottom, linePaint)
                val y = frame.top + frame.height() * i / (n + 1)
                canvas.drawLine(frame.left, y, frame.right, y, linePaint)
            }
        }

        // 中心小十字，帮助找平
        canvas.drawLine(frame.centerX() - 18, frame.centerY(), frame.centerX() + 18, frame.centerY(), linePaint)
        canvas.drawLine(frame.centerX(), frame.centerY() - 18, frame.centerX(), frame.centerY() + 18, linePaint)

        // 对焦圈：按下出现，随后收缩淡出
        if (focusX >= 0 && focusAnim > 0f) {
            val scale = 1f + 0.45f * (1f - focusAnim)
            val r = min(w, h) * 0.11f * scale
            focusPaint.alpha = (255 * (1f - focusAnim * 0.85f)).toInt().coerceIn(0, 255)
            canvas.drawCircle(focusX, focusY, r, focusPaint)
            focusPaint.alpha = 90
            canvas.drawCircle(focusX, focusY, r * 0.42f, focusPaint)
        }

        // 水平仪
        if (showLevel) {
            val cx = w / 2
            val cy = frame.centerY()
            val half = min(w, h) * 0.16f
            val ok = abs(rollDeg) < 0.7f
            levelPaint.color = if (ok) 0xFF9BE15D.toInt() else 0x66FFFFFF
            canvas.save()
            canvas.rotate(-rollDeg, cx, cy)
            canvas.drawLine(cx - half, cy, cx - half * 0.35f, cy, levelPaint)
            canvas.drawLine(cx + half * 0.35f, cy, cx + half, cy, levelPaint)
            canvas.restore()
            levelPaint.color = if (ok) 0xFF9BE15D.toInt() else 0x66FFFFFF
            canvas.drawLine(cx - 6, cy, cx + 6, cy, levelPaint)
        }
    }

    private fun frameRect(w: Float, h: Float, ratio: Double): RectF {
        val viewRatio = w / h
        return if (viewRatio > ratio) {
            val fw = (h * ratio).toFloat()
            RectF((w - fw) / 2, 0f, (w + fw) / 2, h)
        } else {
            val fh = (w / ratio).toFloat()
            RectF(0f, (h - fh) / 2, w, (h + fh) / 2)
        }
    }
}
