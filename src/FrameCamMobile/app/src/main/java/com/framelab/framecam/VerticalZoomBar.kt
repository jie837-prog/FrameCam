package com.framelab.framecam

import android.content.Context
import android.graphics.Canvas
import android.graphics.Paint
import android.graphics.Path
import android.util.AttributeSet
import android.view.MotionEvent
import android.view.View
import kotlin.math.roundToInt

/** 竖向变焦滑杆：底部 1×，顶部 max×；支持整段拖动。 */
class VerticalZoomBar @JvmOverloads constructor(
    ctx: Context, attrs: AttributeSet? = null
) : View(ctx, attrs) {

    var minZoom = 1f
    var maxZoom = 10f
    var value = 1f
        set(v) {
            field = v.coerceIn(minZoom, maxZoom)
            invalidate()
        }

    var accent: Int = 0xFF6E8BFF.toInt()
        set(v) { field = v; invalidate() }

    var trackColor: Int = 0x33FFFFFF
        set(v) { field = v; invalidate() }

    var onChanged: ((Float) -> Unit)? = null

    private val paint = Paint(Paint.ANTI_ALIAS_FLAG)
    private val thumb = Paint(Paint.ANTI_ALIAS_FLAG).apply { style = Paint.Style.FILL }

    override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
        setMeasuredDimension(resolveSize(dp(44f).toInt(), widthMeasureSpec), resolveSize(dp(190f).toInt(), heightMeasureSpec))
    }

    override fun onDraw(canvas: Canvas) {
        val w = width.toFloat()
        val h = height.toFloat()
        val cx = w / 2
        val top = dp(14f)
        val bottom = h - dp(14f)
        val trackW = dp(5f)

        // 轨道
        paint.color = trackColor
        paint.style = Paint.Style.FILL
        val track = android.graphics.RectF(cx - trackW / 2, top, cx + trackW / 2, bottom)
        canvas.drawRoundRect(track, trackW, trackW, paint)

        // 已选段
        val frac = ((value - minZoom) / (maxZoom - minZoom)).coerceIn(0f, 1f)
        val y = bottom - (bottom - top) * frac
        paint.color = accent
        val active = android.graphics.RectF(cx - trackW / 2, y, cx + trackW / 2, bottom)
        canvas.drawRoundRect(active, trackW, trackW, paint)

        // 刻度
        paint.color = 0x55FFFFFF
        val ticks = maxZoom.roundToInt()
        for (i in 1..ticks) {
            val ty = bottom - (bottom - top) * (i.toFloat() / ticks)
            canvas.drawLine(cx - dp(10f), ty, cx - dp(6f), ty, paint)
        }

        // 拇指
        thumb.color = accent
        canvas.drawCircle(cx, y, dp(9f), thumb)
        thumb.color = 0xFFFFFFFF.toInt()
        canvas.drawCircle(cx, y, dp(3.2f), thumb)

        // 上端三角提示
        val p = Path()
        p.moveTo(cx - dp(4f), top - dp(8f))
        p.lineTo(cx + dp(4f), top - dp(8f))
        p.lineTo(cx, top - dp(2f))
        p.close()
        paint.color = trackColor
        paint.style = Paint.Style.FILL
        canvas.drawPath(p, paint)
    }

    override fun onTouchEvent(event: MotionEvent): Boolean {
        when (event.actionMasked) {
            MotionEvent.ACTION_DOWN, MotionEvent.ACTION_MOVE -> {
                parent?.requestDisallowInterceptTouchEvent(true)
                val top = dp(14f)
                val bottom = height - dp(14f)
                val frac = ((bottom - event.y) / (bottom - top)).coerceIn(0f, 1f)
                val v = minZoom + (maxZoom - minZoom) * frac
                value = v
                onChanged?.invoke(v)
            }
            MotionEvent.ACTION_UP, MotionEvent.ACTION_CANCEL -> {
                parent?.requestDisallowInterceptTouchEvent(false)
            }
        }
        return true
    }

    private fun dp(v: Float) = v * resources.displayMetrics.density
}
