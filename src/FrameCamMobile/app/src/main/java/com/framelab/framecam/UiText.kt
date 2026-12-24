package com.framelab.framecam

/**
 * 界面语言：中文 / English / 한국어。与桌面版 UiText 同一套键位，另加手机端专属文案。
 */
object UiText {

    var current: String = "zh"

    private val M = HashMap<String, Array<String>>()

    private fun t(key: String, zh: String, en: String, ko: String) {
        M[key] = arrayOf(zh, en, ko)
    }

    init {
        // 参数 / 主界面
        t("param.aperture", "光圈", "Aperture", "조리개")
        t("param.shutter", "快门", "Shutter", "셔터")
        t("param.iso", "感光度", "ISO", "ISO")
        t("param.ev", "曝光", "EV", "노출")
        t("param.wb", "白平衡", "White bal.", "화이트밸런스")
        t("param.temp", "色温", "Temp", "색온도")
        t("param.device", "切换", "Camera", "전환")
        t("param.auto", "自动", "Auto", "자동")

        t("mode.video", "录像", "Video", "영상")
        t("mode.photo", "拍摄", "Photo", "사진")
        t("mode.dual", "双摄", "Dual", "듀얼")
        t("ui.dual", "双摄", "Dual", "듀얼")
        t("ui.settings", "设置", "Settings", "설정")
        t("ui.filter", "滤镜", "Filter", "필터")
        t("ui.more", "更多", "More", "더보기")
        t("ui.menu", "菜单", "Menu", "메뉴")
        t("ui.strength", "强度", "Strength", "강도")
        t("ui.switchCam", "切换摄像头", "Switch camera", "카메라 전환")
        t("ui.gallery", "相册", "Gallery", "갤러리")
        t("ui.flash", "闪光灯", "Flash", "플래시")
        t("ui.timer", "定时", "Timer", "타이머")
        t("ui.grid", "网格", "Grid", "그리드")
        t("ui.mirror", "镜像", "Mirror", "미러")
        t("ui.zoom", "倍数", "Zoom", "줌")
        t("ui.off", "关", "Off", "끔")
        t("ui.on", "开", "On", "켬")
        t("ui.ready", "就绪", "Ready", "준비됨")
        t("ui.saved", "已保存", "Saved", "저장됨")
        t("ui.recording", "录制中", "Recording", "녹화 중")
        t("ui.dualRecording", "两路录制中", "Recording both", "두 채널 녹화 중")
        t("ui.shotFail", "拍照失败", "Capture failed", "촬영 실패")
        t("ui.oneCam", "只检测到一个摄像头，双摄不可用", "Only one camera found — dual unavailable", "카메라가 1대뿐 — 듀얼 사용 불가")
        t("ui.dualUnsupported", "当前设备不支持前后摄同时开启", "This device can't run both cameras at once", "이 기기는 두 카메라 동시 사용 불가")
        t("ui.processing", "处理中…", "Processing…", "처리 중…")
        t("ui.savedOne", "已保存 1 张", "Saved 1 photo", "1장 저장됨")
        t("ui.savedTwo", "已保存 2 张（分路）", "Saved 2 photos (split)", "2장 저장됨 (분리)")
        t("ui.clear", "清空", "Clear", "지우기")
        t("ui.close", "关闭", "Close", "닫기")
        t("ui.back", "返回", "Back", "뒤로")
        t("ui.menuDone", "完成", "Done", "완료")
        t("ui.insufficient", "存储空间不足", "Storage full", "저장 공간 부족")
        t("ui.tapFocus", "点击对焦", "Tap to focus", "탭하여 초점")
        t("ui.focusLocked", "已锁定焦点", "Focus locked", "초점 고정")

        // 双摄
        t("dual.combine", "合并", "Merge", "병합")
        t("dual.split", "分路", "Split", "분리")
        t("dual.combineTip", "左右拼成一张 / 一个视频", "Side-by-side into one file", "좌우 병합 한 파일")
        t("dual.splitTip", "两个摄像头各出一份", "One file per camera", "카메라별 한 파일")

        // 设置：页签
        t("set.title", "设置", "Settings", "설정")
        t("set.subtitle", "极帧相机 · 界面与更新", "Frame Cam · interface & updates", "Frame Cam · 인터페이스·업데이트")
        t("set.general", "通用", "General", "일반")
        t("set.appearance", "外观", "Appearance", "모양")
        t("set.language", "语言", "Language", "언어")
        t("set.function", "功能", "Functions", "기능")
        t("set.about", "关于", "About", "정보")
        t("set.version", "当前版本", "Current version", "현재 버전")
        t("set.check", "检查更新", "Check update", "업데이트 확인")
        t("set.checking", "正在检查…", "Checking…", "확인 중…")
        t("set.latest", "已是最新版本", "You are up to date", "최신 버전입니다")
        t("set.newer", "发现新版本", "New version", "새 버전")
        t("set.checkFail", "检查失败，可以点下面的官网", "Check failed — open the site below", "확인 실패 — 아래 사이트")
        t("set.site", "访问官网", "Open website", "웹사이트 열기")
        t("set.repo", "GitHub 项目", "GitHub repo", "GitHub 저장소")
        t("set.log", "实时日志", "Live log", "실시간 로그")
        t("set.logEmpty", "暂无日志", "No log yet", "로그 없음")
        t("set.logShare", "分享日志", "Share log", "로그 공유")
        t("set.saveFolder", "保存目录", "Save folder", "저장 폴더")
        t("set.fileName", "文件名规则", "File name", "파일 이름")
        t("set.defaultLens", "默认镜头", "Default lens", "기본 렌즈")
        t("set.volumeKey", "音量键快门", "Volume-key shutter", "볼륨 키 셔터")
        t("set.shutterSound", "快门声", "Shutter sound", "셔터 소리")
        t("set.keepOn", "屏幕常亮", "Keep screen on", "화면 켜둠")
        t("set.reset", "恢复默认设置", "Reset to defaults", "기본값으로 복원")
        t("set.resetTip", "会清掉主题、语言、滤镜等全部偏好", "Clears theme, language, filters and all preferences", "테마·언어·필터 등 모든 설정 삭제")
        t("set.theme", "主题", "Theme", "테마")
        t("set.dark", "深色", "Dark", "어둡게")
        t("set.light", "浅色", "Light", "밝게")
        t("set.system", "跟随系统", "Follow system", "시스템 따르기")
        t("set.shutterStyle", "快门质感", "Shutter style", "셔터 스타일")
        t("set.jelly", "果冻", "Jelly", "젤리")
        t("set.white", "白色经典", "White classic", "화이트 클래식")
        t("set.darkClassic", "深色经典", "Dark classic", "다크 클래식")
        t("set.format", "照片格式", "Photo format", "사진 형식")
        t("set.aspect", "画幅", "Aspect ratio", "화면 비율")
        t("set.gridMode", "网格线", "Grid", "그리드")
        t("set.gridNone", "关闭", "Off", "끔")
        t("set.gridThird", "三分", "Thirds", "삼분")
        t("set.gridNine", "九宫格", "9-grid", "9분할")
        t("set.level", "水平仪", "Level", "수평계")
        t("set.mirror", "拍照镜像", "Photo mirror", "사진 미러")
        t("set.mirrorVideo", "录像镜像", "Video mirror", "영상 미러")
        t("set.timer", "定时拍摄", "Timer", "타이머")
        t("set.burst", "连拍", "Burst", "연사")
        t("set.burstTip", "按下快门一秒内连拍 1–5 张", "1–5 frames in one second", "1초에 1–5장")
        t("set.videoSize", "视频分辨率", "Video size", "해상도")
        t("set.codec", "视频编码", "Codec", "코덱")
        t("set.bitrate", "码率", "Bitrate", "비트레이트")
        t("set.dualMode", "双摄出片", "Dual output", "듀얼 출력")
        t("set.capability", "设备能力", "Capabilities", "기기 성능")
        t("set.capCameras", "摄像头", "Cameras", "카메라")
        t("set.capDual", "双摄（前后同开）", "Dual (front + back)", "듀얼 (앞+뒤)")
        t("set.capFlash", "闪光灯", "Flash", "플래시")
        t("set.capZoom", "最大变焦", "Max zoom", "최대 줌")
        t("set.capVideo", "录像规格", "Video specs", "영상 사양")
        t("set.capSupported", "支持", "Supported", "지원")
        t("set.capUnsupported", "不支持", "Not supported", "미지원")
        t("set.aboutBody", "极帧社 FrameLab FY · 把手机摄像头当摄影器材用的专业相机。", "FrameLab FY · a phone camera that behaves like real photo gear.", "FrameLab FY · 스마트폰 카메라를 전문 장비처럼.")
        t("set.changelog", "更新日志", "Changelog", "변경 내역")
        t("set.openSource", "开源许可", "Open-source licenses", "오픈소스 라이선스")
        t("set.website", "官网", "Website", "웹사이트")
        t("set.resetDone", "已恢复默认", "Defaults restored", "기본값 복원됨")
        t("set.langTip", "切换后整个界面立刻生效", "Applies instantly across the app", "앱 전체에 즉시 적용")
    }

    fun s(key: String): String {
        val v = M[key] ?: return key
        return when (current) {
            "en" -> v[1]
            "ko" -> v[2]
            else -> v[0]
        }
    }

    fun code(lang: String) = lang
}
