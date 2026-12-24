package com.framelab.framecam

import android.graphics.Bitmap
import android.graphics.Canvas
import android.graphics.Color
import android.graphics.LinearGradient
import android.graphics.Paint
import android.graphics.Shader
import android.graphics.drawable.GradientDrawable
import android.view.LayoutInflater
import android.view.ViewGroup
import androidx.recyclerview.widget.RecyclerView

/** 左侧 26 档滤镜栏：小色卡由真实 LUT 渲染，所见即所得。 */
class FilterRailAdapter(
    private val onPick: (String) -> Unit
) : RecyclerView.Adapter<FilterRailAdapter.VH>() {

    private val items = FilterEngine.presets
    private var selected = "None"
    private val thumbs = HashMap<String, Bitmap>()
    private var textColor = 0xFFC9CBD6.toInt()
    private var selectedColor = 0xFF6E8BFF.toInt()
    private var selectedBg = 0x296E8BFF
    private var baseBg = 0x24FFFFFF

    fun setSelected(id: String) {
        val old = indexOf(selected)
        selected = id
        val now = indexOf(id)
        if (old >= 0) notifyItemChanged(old)
        if (now >= 0) notifyItemChanged(now)
    }

    fun applyTheme(text: Int, sel: Int, selBg: Int, base: Int) {
        textColor = text; selectedColor = sel; selectedBg = selBg; baseBg = base
        notifyDataSetChanged()
    }

    private fun indexOf(id: String) = items.indexOfFirst { it.id == id }

    override fun onCreateViewHolder(parent: ViewGroup, viewType: Int): VH {
        val v = LayoutInflater.from(parent.context).inflate(R.layout.item_filter, parent, false)
        return VH(v)
    }

    override fun getItemCount() = items.size

    override fun onBindViewHolder(holder: VH, position: Int) {
        val p = items[position]
        holder.name.text = FilterEngine.displayName(p.id)
        holder.swatch.setImageBitmap(thumb(p.id))
        val isSel = p.id == selected
        holder.name.setTextColor(if (isSel) selectedColor else textColor)
        holder.root.background = GradientDrawable().apply {
            cornerRadius = 32f * holder.root.resources.displayMetrics.density
            setColor(if (isSel) selectedBg else baseBg)
            setStroke(1, if (isSel) selectedColor else 0x22FFFFFF)
        }
        holder.root.setOnClickListener { onPick(p.id) }
    }

    private fun thumb(id: String): Bitmap = thumbs.getOrPut(id) {
        val size = 64
        val bmp = Bitmap.createBitmap(size, size, Bitmap.Config.ARGB_8888)
        val c = Canvas(bmp)
        val paint = Paint()
        paint.shader = LinearGradient(
            0f, 0f, size.toFloat(), size.toFloat(),
            intArrayOf(0xFF2E2A46.toInt(), 0xFF7A6BA8.toInt(), 0xFFD8CBB4.toInt(), 0xFF6E97B8.toInt()),
            floatArrayOf(0f, 0.4f, 0.75f, 1f), Shader.TileMode.CLAMP
        )
        c.drawRect(0f, 0f, size.toFloat(), size.toFloat(), paint)
        // 叠一块暖色块，让色卡能反映分离调色的性格
        paint.shader = null
        paint.color = 0xFFE2A16F.toInt()
        c.drawCircle(size * 0.72f, size * 0.28f, size * 0.26f, paint)
        try {
            FilterEngine.apply(bmp, FilterState(preset = id))
        } catch (t: Throwable) {
            Logs.e("thumb $id: ${t.stackTraceToString()}")
            bmp
        }
    }

    class VH(v: android.view.View) : RecyclerView.ViewHolder(v) {
        val root: android.widget.LinearLayout = v.findViewById(R.id.itemRoot)
        val swatch: android.widget.ImageView = v.findViewById(R.id.swatch)
        val name: android.widget.TextView = v.findViewById(R.id.name)
    }
}
