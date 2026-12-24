package com.framelab.framecam

import android.app.Application

/** 进程级兜底：把未捕获异常写进私有目录，供下次安全启动页展示。 */
class FrameCamApp : Application() {
    override fun onCreate() {
        super.onCreate()
        try {
            Logs.init(this)
        } catch (_: Throwable) {
        }
    }
}
