using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
            foreach (var c in Object.FindObjectsOfType<Camera>())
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
            if (Object.FindObjectOfType<EventSystem>() == null)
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
            }
            else
            {
                // 真机超长屏：宽度锁 1080，高度拉伸铺满安全区，自动避让刘海与底部横条
                float l = Mathf.Clamp(sa.x * canvasSize.x / Mathf.Max(1f, Screen.width), 0f, canvasSize.x * 0.15f);
                float b = Mathf.Clamp(sa.y * canvasSize.y / Mathf.Max(1f, Screen.height), 0f, canvasSize.y * 0.10f);
                float r = Mathf.Clamp((Screen.width - sa.xMax) * canvasSize.x / Mathf.Max(1f, Screen.width), 0f, canvasSize.x * 0.15f);
                float t = Mathf.Clamp((Screen.height - sa.yMax) * canvasSize.y / Mathf.Max(1f, Screen.height), 0f, canvasSize.y * 0.12f);

                PhoneRoot.anchorMin = Vector2.zero;
                PhoneRoot.anchorMax = Vector2.one;
                PhoneRoot.pivot = new Vector2(0.5f, 0.5f);
                PhoneRoot.localScale = Vector3.one;
                PhoneRoot.anchoredPosition = Vector2.zero;
                PhoneRoot.offsetMin = new Vector2(l, b);
                PhoneRoot.offsetMax = new Vector2(-r, -t);
            }
        }
    }
}
