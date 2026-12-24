package com.framelab.framecam

import android.app.Activity
import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import android.content.Intent
import android.graphics.Color
import android.os.Bundle
import android.text.TextUtils
import android.view.View
import android.view.ViewGroup
import android.widget.Button
import android.widget.LinearLayout
import android.widget.ScrollView
import android.widget.TextView
import java.io.File

/**
 * 纯系统 Activity 的安全启动页：不使用 AppCompat、不加载 XML、不碰相机。
 * 没有崩溃记录时自动进入 MainActivity；有记录时先展示日志，避免再次直接闪退。
 */
class SafeActivity : Activity() {

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        val crash = readCrash()
        if (crash == null) {
            startActivity(Intent(this, MainActivity::class.java))
            finish()
            return
        }
        setContentView(buildUi(crash))
    }

    private fun readCrash(): String? {
        return try {
            val f = File(filesDir, "crash_last.txt")
            if (f.exists() && f.length() > 0) f.readText() else null
        } catch (_: Throwable) {
            null
        }
    }

    private fun buildUi(crash: String): View {
        val root = LinearLayout(this).apply {
            orientation = LinearLayout.VERTICAL
            setBackgroundColor(Color.WHITE)
            setPadding(dp(18), dp(28), dp(18), dp(18))
        }

        root.addView(TextView(this).apply {
            text = "Frame Cam 安全启动"
            setTextColor(Color.rgb(20, 20, 20))
            textSize = 22f
            setTypeface(typeface, android.graphics.Typeface.BOLD)
        })

        root.addView(TextView(this).apply {
            text = "上次启动崩溃了。下面是系统抓到的日志；可以先复制发给开发者，或清除日志后继续进入相机。"
            setTextColor(Color.rgb(70, 70, 70))
            textSize = 14f
            setPadding(0, dp(10), 0, dp(12))
        })

        val scroll = ScrollView(this)
        val logView = TextView(this).apply {
            text = crash
            setTextColor(Color.rgb(30, 30, 30))
            textSize = 11f
            typeface = android.graphics.Typeface.MONOSPACE
            setTextIsSelectable(true)
            setPadding(dp(12), dp(12), dp(12), dp(12))
            setBackgroundColor(Color.rgb(245, 245, 247))
        }
        scroll.addView(logView)
        root.addView(scroll, LinearLayout.LayoutParams(
            ViewGroup.LayoutParams.MATCH_PARENT, 0, 1f
        ))

        val row = LinearLayout(this).apply {
            orientation = LinearLayout.HORIZONTAL
            setPadding(0, dp(12), 0, 0)
        }

        row.addView(Button(this).apply {
            text = "复制日志"
            setOnClickListener {
                val cm = getSystemService(Context.CLIPBOARD_SERVICE) as ClipboardManager
                cm.setPrimaryClip(ClipData.newPlainText("Frame Cam crash", crash))
                android.widget.Toast.makeText(this@SafeActivity, "日志已复制", android.widget.Toast.LENGTH_SHORT).show()
            }
        }, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f))

        row.addView(Button(this).apply {
            text = "清除并进入"
            setOnClickListener {
                try { File(filesDir, "crash_last.txt").delete() } catch (_: Throwable) {}
                startActivity(Intent(this@SafeActivity, MainActivity::class.java))
                finish()
            }
        }, LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f))

        root.addView(row)

        root.addView(TextView(this).apply {
            text = "如果点“清除并进入”后仍然闪退，下次打开还会回到这个页面，并显示新的日志。"
            setTextColor(Color.rgb(120, 120, 120))
            textSize = 12f
            setPadding(0, dp(10), 0, 0)
        })

        return root
    }

    private fun dp(v: Int): Int = (v * resources.displayMetrics.density).toInt()
}
