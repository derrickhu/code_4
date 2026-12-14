#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define MOHUO_WX_VP
#endif
using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if MOHUO_WX_VP
using WeChatWASM;
#endif

namespace ShadowForge
{
    /// <summary>
    /// 工作室手机竖屏（9:16 / 1080×1920）统一视口与适配标准（对齐 code_3 线上实战架构）：
    /// 1. 宽屏/桌面/4K 编辑器（winAspect > 9/16）：主相机 rect 与 UI Phone 节点 1:1 居中锁定为 9:16 手机框（Pillarbox），
    ///    底层清屏相机填充深炭桌面边，无论编辑器设成 4K UHD / 16:9 / Free Aspect 都完整呈现人物、怪物与全部 UI，绝不遮挡拉伸。
    /// 2. 全面屏/超长手机（20:9 / 21:9）：铺满全屏、锁定水平世界宽度不裁切左右战场，UI 宽度锁 1080 并自动让出刘海/Home 条与微信胶囊。
    /// </summary>
    public static class PortraitViewport
    {
        public const float DesignW = 1080f;
        public const float DesignH = 1920f;
        public const float DesignAspect = DesignW / DesignH; // 0.5625

        public static Canvas Canvas { get; private set; }
        public static RectTransform PhoneRoot { get; private set; }
        public static RectTransform FloatLayer { get; private set; }
        public static Vector3 CamBasePos { get; private set; }
        /// <summary>全面屏顶部安全区（含刘海与微信右上胶囊底边，已换算为 1080 设计坐标 px；标准 9:16 下为 0）。</summary>
        public static float TopSafeDesignPx { get; private set; }
        /// <summary>全面屏底部安全区（iPhone Home Indicator 横条，已换算为 1080 设计坐标 px；标准 9:16 下为 0）。</summary>
        public static float BottomSafeDesignPx { get; private set; }
        public static event Action SafeAreaChanged;

        static float _simTopScreenPx;
        static float _simBottomScreenPx;
        static float _lastTopSafeDesign = -1f;
        static float _lastBottomSafeDesign = -1f;

        /// <summary>供自动化双分辨率胶囊体检或开发预览注入模拟的顶部胶囊底边与底部 Home 条物理像素。</summary>
        public static void SetSimulatedSafeInsets(float topScreenPx, float bottomScreenPx)
        {
            _simTopScreenPx = Mathf.Max(0f, topScreenPx);
            _simBottomScreenPx = Mathf.Max(0f, bottomScreenPx);
            ApplyFit(true);
        }

        static RectTransform _canvasRt;
        static CanvasScaler _scaler;
        static Camera _bgClearCam;
        static Camera _mainCam;
        static float _designWorldHalfWidth = 4.16f;
        static float _designCamY = 1.35f;
        static Vector2Int _lastCamScreen;
        static Vector2 _lastCanvasSize;
        static Rect _lastSafeArea;

        public static bool TallScreen =>
            Screen.height / Mathf.Max(1f, Screen.width) > (DesignH / DesignW) + 0.02f;

        /// <summary>计算 9:16 主相机视口：宽屏自动 Pillarbox 居中，竖屏/长屏全屏铺满。</summary>
        public static Rect CameraViewport()
        {
            float winAspect = Screen.width / Mathf.Max(1f, Screen.height);
            if (winAspect > DesignAspect + 0.002f)
            {
                float w = DesignAspect / winAspect;
                return new Rect((1f - w) * 0.5f, 0f, w, 1f);
            }
            return new Rect(0f, 0f, 1f, 1f);
        }

        /// <summary>初始化双相机（底层桌面黑边清屏相机 + 居中竖屏主战斗相机）与居中 Phone Canvas。</summary>
        public static Camera Init(Transform host, float worldHalfWidth, float camCenterY, Color bgColor)
        {
            _designWorldHalfWidth = worldHalfWidth;
            _designCamY = camCenterY;

            // 静音空场景默认相机
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Camera>())
                c.gameObject.SetActive(false);

            // 1. 底层全屏清屏相机（宽屏编辑器左右留深炭桌面边，防止花屏/残影）
            var clearGo = new GameObject("DesktopClearCamera");
            clearGo.transform.SetParent(host, false);
            _bgClearCam = clearGo.AddComponent<Camera>();
            _bgClearCam.clearFlags = CameraClearFlags.SolidColor;
            _bgClearCam.backgroundColor = new Color(0.06f, 0.07f, 0.08f, 1f);
            _bgClearCam.cullingMask = 0;
            _bgClearCam.depth = -100;

            // 2. 主战斗竖屏正交相机
            var camGo = new GameObject("MainCamera");
            camGo.transform.SetParent(host, false);
            camGo.tag = "MainCamera";
            _mainCam = camGo.AddComponent<Camera>();
            _mainCam.orthographic = true;
            _mainCam.clearFlags = CameraClearFlags.SolidColor;
            _mainCam.backgroundColor = bgColor;
            _mainCam.nearClipPlane = -50f;
            _mainCam.farClipPlane = 50f;
            _mainCam.depth = 10;
            camGo.AddComponent<AudioListener>();

            // 3. EventSystem
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                var esGo = new GameObject("EventSystem");
                esGo.transform.SetParent(host, false);
                esGo.AddComponent<EventSystem>();
                esGo.AddComponent<StandaloneInputModule>();
            }

            // 4. Overlay Canvas + 居中 1080×1920 Phone 容器（带 RectMask2D 裁切溢出）
            var cGo = new GameObject("UiCanvas");
            cGo.transform.SetParent(host, false);
            Canvas = cGo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Canvas.sortingOrder = 100;
            _scaler = cGo.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _scaler.referenceResolution = new Vector2(DesignW, DesignH);
            _scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            _scaler.matchWidthOrHeight = 0.5f;
            cGo.AddComponent<GraphicRaycaster>();
            _canvasRt = (RectTransform)cGo.transform;

            var phoneGo = new GameObject("Phone", typeof(RectTransform), typeof(RectMask2D));
            phoneGo.transform.SetParent(_canvasRt, false);
            PhoneRoot = (RectTransform)phoneGo.transform;
            PhoneRoot.anchorMin = PhoneRoot.anchorMax = new Vector2(0.5f, 0.5f);
            PhoneRoot.pivot = new Vector2(0.5f, 0.5f);
            PhoneRoot.sizeDelta = new Vector2(DesignW, DesignH);

            var flGo = new GameObject("FloatLayer", typeof(RectTransform));
            flGo.transform.SetParent(PhoneRoot, false);
            FloatLayer = (RectTransform)flGo.transform;
            FloatLayer.anchorMin = Vector2.zero;
            FloatLayer.anchorMax = Vector2.one;
            FloatLayer.offsetMin = FloatLayer.offsetMax = Vector2.zero;

            _lastCamScreen = Vector2Int.zero;
            _lastCanvasSize = Vector2.zero;
            _lastSafeArea = Rect.zero;
            ApplyFit(true);
            return _mainCam;
        }

        /// <summary>
        /// 同步相机视口与 Phone 容器。
        /// 关键：FitPhone 必须追踪 _canvasRt.rect.size 而不能只看 Screen.width/height，
        /// 否则 CanvasScaler 在 Awake 后的第一帧刷新 scaleFactor 时会被跳过，导致双重缩放！
        /// </summary>
        public static bool ApplyFit(bool force = false)
        {
            if (_mainCam == null || PhoneRoot == null || _canvasRt == null) return false;
            bool camChanged = FitCamera(force);
            FitPhone(force);
            return camChanged;
        }

        static bool FitCamera(bool force)
        {
            var cur = new Vector2Int(Screen.width, Screen.height);
            if (!force && cur == _lastCamScreen) return false;
            _lastCamScreen = cur;

            Rect vp = CameraViewport();
            _mainCam.rect = vp;
            float vw = Mathf.Max(1f, vp.width * Screen.width);
            float vh = Mathf.Max(1f, vp.height * Screen.height);
            float actualAspect = vw / vh;
            float designOrtho = _designWorldHalfWidth / DesignAspect;
            float ortho = _designWorldHalfWidth / Mathf.Max(0.25f, actualAspect);
            _mainCam.orthographicSize = ortho;
            // 超长全面屏时把多出来的视口高度略微往上方天空分配，让战斗草皮与底部操作区保持紧凑贴合
            float extraHalfH = Mathf.Max(0f, ortho - designOrtho);
            CamBasePos = new Vector3(0f, _designCamY + extraHalfH * 0.18f, -10f);
            _mainCam.transform.localPosition = CamBasePos;
            return true;
        }

        static void FitPhone(bool force)
        {
            bool tall = TallScreen;
            float match = tall ? 0f : 0.5f;
            if (!Mathf.Approximately(_scaler.matchWidthOrHeight, match))
            {
                _scaler.matchWidthOrHeight = match;
                typeof(CanvasScaler).GetMethod("Handle", BindingFlags.Instance | BindingFlags.NonPublic)
                    ?.Invoke(_scaler, null);
                Canvas.ForceUpdateCanvases();
                force = true;
            }

            Vector2 canvasSize = _canvasRt.rect.size;
            if (canvasSize.x < 1f || canvasSize.y < 1f) return;
            Rect sa = Screen.safeArea;
            if (!force && canvasSize == _lastCanvasSize && sa == _lastSafeArea) return;
            _lastCanvasSize = canvasSize;
            _lastSafeArea = sa;

            if (!tall)
            {
                // 宽屏 / 16:9 / 4K 编辑器 / 标准 9:16：Phone 严格锁 1080×1920 等比居中，与 MainCamera.rect 1:1 重合
                var mid = new Vector2(0.5f, 0.5f);
                PhoneRoot.anchorMin = PhoneRoot.anchorMax = mid;
                PhoneRoot.pivot = mid;
                PhoneRoot.sizeDelta = new Vector2(DesignW, DesignH);
                PhoneRoot.anchoredPosition = Vector2.zero;
                float scale = Mathf.Min(canvasSize.x / DesignW, canvasSize.y / DesignH);
                PhoneRoot.localScale = new Vector3(scale, scale, 1f);

                // 关键修复：标准 9:16 / iPad / 微信开发者工具窗口亦存在微信原生右上胶囊，必须同等避让 TopSafeDesignPx！
                ComputeSafeInsetsDesignPx(sa, DesignH, out float topDesign, out float botDesign);
                UpdateSafeInsets(topDesign, botDesign);
            }
            else
            {
                // 真机全面屏（19.5:9 / 20:9 / 21:9）：PhoneRoot 全出血通顶通底（0 黑边空带），
                // 仅通过 TopSafeDesignPx / BottomSafeDesignPx 下移交互 HUD 与上提底栏按钮，背景无缝漫延至刘海/胶囊/Home条背后！
                PhoneRoot.anchorMin = Vector2.zero;
                PhoneRoot.anchorMax = Vector2.one;
                PhoneRoot.pivot = new Vector2(0.5f, 0.5f);
                PhoneRoot.localScale = Vector3.one;
                PhoneRoot.anchoredPosition = Vector2.zero;
                PhoneRoot.offsetMin = Vector2.zero;
                PhoneRoot.offsetMax = Vector2.zero;

                ComputeSafeInsetsDesignPx(sa, canvasSize.y, out float topDesign, out float botDesign);
                UpdateSafeInsets(topDesign, botDesign);
            }
        }

        static void ComputeSafeInsetsDesignPx(Rect sa, float refDesignH, out float topDesign, out float botDesign)
        {
            float physH = Mathf.Max(1f, Screen.height);
            float topPhys = Mathf.Max(Screen.height - sa.yMax, _simTopScreenPx);
            float botPhys = Mathf.Max(sa.y, _simBottomScreenPx);
#if MOHUO_WX_VP
            try
            {
                var win = WX.GetWindowInfo();
                var menu = WX.GetMenuButtonBoundingClientRect();
                if (win != null && win.windowHeight > 1)
                {
                    float wxScale = physH / (float)win.windowHeight;
                    if (menu != null && menu.bottom > 0)
                        topPhys = Mathf.Max(topPhys, (float)(menu.bottom + 4.0) * wxScale);
                    if (win.safeArea != null && win.safeArea.bottom > 0)
                        botPhys = Mathf.Max(botPhys, Mathf.Max(0f, (float)(win.windowHeight - win.safeArea.bottom)) * wxScale);
                }
            }
            catch { }
#endif
            topDesign = Mathf.Clamp(topPhys * refDesignH / physH, 0f, refDesignH * 0.14f);
            botDesign = Mathf.Clamp(botPhys * refDesignH / physH, 0f, refDesignH * 0.08f);
        }

        static void UpdateSafeInsets(float topDesign, float botDesign)
        {
            TopSafeDesignPx = topDesign;
            BottomSafeDesignPx = botDesign;
            if (!Mathf.Approximately(_lastTopSafeDesign, topDesign) || !Mathf.Approximately(_lastBottomSafeDesign, botDesign))
            {
                _lastTopSafeDesign = topDesign;
                _lastBottomSafeDesign = botDesign;
                SafeAreaChanged?.Invoke();
            }
        }
    }
}
