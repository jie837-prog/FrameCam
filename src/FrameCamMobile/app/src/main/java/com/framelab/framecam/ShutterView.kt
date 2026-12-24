package com.framelab.framecam

import android.animation.ValueAnimator
import android.content.Context
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.RadialGradient
import android.graphics.RectF
import android.graphics.Shader
import android.util.AttributeSet
import android.view.MotionEvent
import android.view.View
import kotlin.math.min

/** 快门键：果冻紫 / 白色经典 / 深色经典；录像时内芯变红方块。 */
class ShutterView @JvmOverloads constructor(
    ctx: Context, attrs: AttributeSet? = null
) : View(ctx, attrs) {

    var style: String = "jelly"
        set(v) { field = v; invalidate() }

    var recording: Boolean = false
        set(v) { field = v; invalidate() }

    var lightTheme: Boolean = false
        set(v) { field = v; invalidate() }

    private var press = 0f
    private var anim: ValueAnimator? = null

    private val ringPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.STROKE }
    private val fillPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.FILL }
    private val innerPaint = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.FILL }

    var onShutter: (() -> Unit)? = null

    override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
        val size = min(MeasureSpec.getSize(widthMeasureSpec), MeasureSpec.getSize(heightMeasureSpec))
        setMeasuredDimension(size, size)
    }

    override fun onDraw(canvas: Canvas) {
        val w = width.toFloat()
        val h = height.toFloat()
        val cx = w / 2
        val cy = h / 2
        val r = min(w, h) / 2f - dp(3f)
        val scale = 1f - press * 0.06f

        canvas.save()
        canvas.scale(scale, scale, cx, cy)

        // 外环
        ringPaint.strokeWidth = dp(3f)
        ringPaint.color = when {
            recording -> 0xFFFF4757.toInt()
            style == "white" -> if (lightTheme) 0xFF16171C.toInt() else 0x99FFFFFF.toInt()
            style == "dark" -> 0x66FFFFFF
            else -> 0x99C9B6FF.toInt()
        }
        canvas.drawCircle(cx, cy, r, ringPaint)

        val innerR = r - dp(8f)
        fillPaint.shader = null
        when (style) {
            "white" -> {
                fillPaint.color = if (lightTheme) 0xFFFFFFFF.toInt() else 0xFFF7F7FA.toInt()
                canvas.drawCircle(cx, cy, innerR, fillPaint)
                innerPaint.color = if (lightTheme) 0xFF16171C.toInt() else 0xFF2A2A33.toInt()
                innerPaint.style = Paint.Style.STROKE
                innerPaint.strokeWidth = dp(1.5f)
                canvas.drawCircle(cx, cy, innerR * 0.62f, innerPaint)
                innerPaint.style = Paint.Style.FILL
            }
            "dark" -> {
                fillPaint.color = 0xFF16171C.toInt()
                canvas.drawCircle(cx, cy, innerR, fillPaint)
                innerPaint.color = 0xFFF2F2F7.toInt()
                canvas.drawCircle(cx, cy, innerR * 0.44f, innerPaint)
            }
            else -> {
                fillPaint.shader = RadialGradient(
                    cx, cy - innerR * 0.2f, innerR * 1.1f,
                    intArrayOf(0xFFE2D3FF.toInt(), 0xFFB08CFF.toInt(), 0xFF7C3AED.toInt()),
                    floatArrayOf(0f, 0.55f, 1f), Shader.TileMode.CLAMP
                )
                canvas.drawCircle(cx, cy, innerR, fillPaint)
                fillPaint.shader = null
                innerPaint.color = 0xFFFFFFFF.toInt()
                canvas.drawCircle(cx, cy, innerR * 0.42f, innerPaint)
            }
        }

        if (recording) {
            val sq = innerR * 0.42f
            val rect = RectF(cx - sq, cy - sq, cx + sq, cy + sq)
            innerPaint.color = 0xFFFF4757.toInt()
            canvas.drawRoundRect(rect, dp(4f), dp(4f), innerPaint)
        }
        canvas.restore()
    }

    override fun onTouchEvent(event: MotionEvent): Boolean {
        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN -> animatePress(1f)
            MotionEvent.ACTION_UP -> {
                animatePress(0f)
                if (isEnabled) onShutter?.invoke()
            }
            MotionEvent.ACTION_CANCEL -> animatePress(0f)
        }
        return true
    }

    private fun animatePress(to: Float) {
        anim?.cancel()
        anim = ValueAnimator.ofFloat(press, to).apply {
            duration = 140
            addUpdateListener { press = it.animatedValue as Float; invalidate() }
            start()
        }
    }

    private fun dp(v: Float) = v * resources.displayMetrics.density
}
