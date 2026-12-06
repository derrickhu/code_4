using System;
using Gp.PublishSdk;
using ShadowForge.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 《刷宝大侠》业界顶尖统一启动 Loading 界面（严格对齐工作室 loading-screen-standard v2.0）：
    /// - 与微信小游戏封面共用同一张 1080×1920 合成底图（loading_cover.jpg：含官方 T/CADPA 蓝色 12+ 徽章、
    ///   书法清边 Logo、墨金雕塑进度槽、无缝底部暗场底板、菱纹饰线、48 字《健康游戏忠告》与著作权人声明）；
    /// - 舞台容器按 Mathf.Max(w/1080, h/1920) 与微信 scaleMode.noBorder 逐像素等比铺满对齐，零闪烁、零跳变；
    /// - 进度条填充与流光星芒直接复用团队套件 PNG（loading_bar_fill.png / loading_bar_head.png）配合 RectMask2D 零拉伸变形；
    /// - 微信端首帧接管后从 86% 平滑推进至 100%（0.38s）即淡出，绝不倒退回 5% 制造“两次加载”割裂感；
    /// - 底部安全区实时叠印统一包动态版本号 AppVersionInfo.Display，与微信封面/设置页/公众平台四端严格一致。
    /// </summary>
    public sealed class LoadingOverlayView : MonoBehaviour
    {
        // 单一合规元数据真相源（与 loading-cover.json 保持一致，供兜底与 Base Kit 严格审计引用）
        public const string CopyrightOwner = "深圳幸运呱科技有限公司";
        public const string AgeRatingLabel = ComplianceConstants.CadpaAge12;
        public const string HealthAdviceText = ComplianceConstants.HealthGameNotice;

        public static string CopyrightNoticeText => $"著作权人：{CopyrightOwner}   |   版本：{AppVersionInfo.Display}";

        // 720×1280 × 1.5 = 1080×1920 精确对齐坐标（与 loading-cover.json & game.js loadingPageConfig 逐像素一致！）
        public const float ArtW = 1080f;
        public const float ArtH = 1920f;
        public const float BarW = 600f;
        public const float BarH = 18f;
        public const float BarBottomPx = 369f;
        public const float TextBottomPx = 406f;
        public const float TextHeightPx = 36f;
        public const float VersionCenterBottomPx = 40f;

        CanvasGroup _group;
        RectTransform _root;
        RectTransform _stage;
        RectTransform _fillClip;
        RectTransform _headGlow;
        Text _statusTxt;
        Text _versionTxt;

        float _elapsed;
        float _startProgress;
        float _loadDuration;
        float _progress;
        float _fadeTimer;
        bool _fading;
        bool _done;
        bool _manualHold;

        const float WechatHandoffDuration = 0.38f;
        const float DesktopLoadDuration = 0.85f;
        const float FadeDuration = 0.26f;

        public bool IsDone => _done;

        public void Init(RectTransform phoneRoot)
        {
            _root = UiTokens.MakeStretch("LoadingOverlay", phoneRoot);
            _root.SetAsLastSibling();
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 1f;
            _group.blocksRaycasts = true;
            _group.interactable = true;

            // 底层深墨玄黑防露边底色（对齐 plate_bottom_obsidian 底部色）
            var backdrop = UiTokens.MakeStretch("Backdrop", _root);
            UiTokens.AddImage(backdrop, ArtLib.WhiteRect, new Color(0.063f, 0.039f, 0.027f, 1f), true, Image.Type.Simple);

            // 1080×1920 统一舞台容器（按 Mathf.Max(w/1080, h/1920) 与微信 scaleMode.noBorder 像素级对齐）
            _stage = UiTokens.MakeRect("CoverStage", _root,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ArtW, ArtH));
            _stage.pivot = new Vector2(0.5f, 0.5f);

            var coverSprite = UiTokens.UiSprite("loading_cover", null);
            var coverImg = _stage.gameObject.AddComponent<Image>();
            coverImg.raycastTarget = false;
            if (coverSprite != null && coverSprite != ArtLib.RoundedBox)
            {
                coverImg.sprite = coverSprite;
                coverImg.color = Color.white;
            }
            else
            {
                var fallback = UiTokens.UiSprite("ui_loading_kv", null);
                coverImg.sprite = fallback;
                coverImg.color = fallback != null ? Color.white : new Color(0.08f, 0.05f, 0.04f, 1f);
                BuildFallbackComplianceBlock();
            }

            BuildUnifiedProgressBar();
            BuildVersionWatermark();

            Canvas.ForceUpdateCanvases();
            FitStage();

            // 微信真机端原生封面已走完 0~100% 引擎下载编译，Unity 首帧接管直接从 86% 平滑过渡至 100%，杜绝二次从头加载感！
            bool isWx = CloudBackend.IsWechatRuntime;
            _startProgress = isWx ? 0.86f : 0.08f;
            _loadDuration = isWx ? WechatHandoffDuration : DesktopLoadDuration;
            _progress = _startProgress;
            SetProgressVisual(_progress, ResolvePhaseLabel(_progress));

            // 首帧完全落屏后再撤掉微信原生封面，实现 0 闪烁、0 跳变无缝衔接
            WxLoadingPage.Hide();
            PublishSdk.Analytics.TrackBootMilestone("loading_handoff");
        }

        void BuildUnifiedProgressBar()
        {
            // 精确落入底图墨金雕塑进度槽内窗（600×18 @ bottom=369，对应 720×1280 barW=400, barH=12, barBottom=246）
            var trackRt = UiTokens.MakeRect("ProgressWindow", _stage,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, BarBottomPx), new Vector2(BarW, BarH));
            trackRt.pivot = new Vector2(0.5f, 0f);

            // RectMask2D 裁切展开填充条，保持圆角与光泽零拉伸变形
            var clipGo = new GameObject("FillClip", typeof(RectTransform), typeof(RectMask2D));
            clipGo.transform.SetParent(trackRt, false);
            _fillClip = (RectTransform)clipGo.transform;
            _fillClip.anchorMin = _fillClip.anchorMax = new Vector2(0f, 0.5f);
            _fillClip.pivot = new Vector2(0f, 0.5f);
            _fillClip.anchoredPosition = Vector2.zero;
            _fillClip.sizeDelta = new Vector2(BarH, BarH);

            var fillRt = UiTokens.MakeRect("BarFillSprite", _fillClip,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(BarW, BarH));
            fillRt.pivot = new Vector2(0f, 0.5f);
            var fillSprite = UiTokens.UiSprite("loading_bar_fill", null);
            var fillImg = fillRt.gameObject.AddComponent<Image>();
            fillImg.raycastTarget = false;
            if (fillSprite != null && fillSprite != ArtLib.RoundedBox)
            {
                fillImg.sprite = fillSprite;
                fillImg.color = Color.white;
            }
            else
            {
                fillImg.color = ArtLib.Hex("E6B54A");
            }

            // 前端流光星芒（挂在 trackRt 下避免被 RectMask2D 裁切光晕）
            _headGlow = UiTokens.MakeRect("BarHeadGlow", trackRt,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(56f, 56f));
            _headGlow.pivot = new Vector2(0.5f, 0.5f);
            var headSprite = UiTokens.UiSprite("loading_bar_head", null);
            var headImg = _headGlow.gameObject.AddComponent<Image>();
            headImg.raycastTarget = false;
            if (headSprite != null && headSprite != ArtLib.RoundedBox)
            {
                headImg.sprite = headSprite;
                headImg.color = Color.white;
            }
            else
            {
                headImg.color = new Color(1f, 0.94f, 0.72f, 0.85f);
            }

            // 进度槽上方单行状态文案（与微信 game.js textConfig bottom=271×1.5=406 逐像素对齐）
            var statusRt = UiTokens.MakeRect("LoadStatus", _stage,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, TextBottomPx), new Vector2(BarW + 160f, TextHeightPx));
            statusRt.pivot = new Vector2(0.5f, 0f);
            _statusTxt = UiTokens.AddText(statusRt, "正在连接云端存档... 86%", 26, ArtLib.Hex("F5ECD6"),
                TextAnchor.MiddleCenter, true, false);
        }

        void BuildVersionWatermark()
        {
            // 底部安全区动态真实版本号（正式版 vX.Y.Z，体验/开发版附环境标），坐标与微信封面 y=1880 逐像素重合
            var verRt = UiTokens.MakeRect("VersionWatermark", _stage,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, VersionCenterBottomPx), new Vector2(560f, 30f));
            verRt.pivot = new Vector2(0.5f, 0.5f);
            _versionTxt = UiTokens.AddText(verRt, AppVersionInfo.Display, 20, new Color(0.925f, 0.878f, 0.765f, 0.80f),
                TextAnchor.MiddleCenter, true, false);
        }

        /// <summary>仅当统一合成底图 loading_cover.jpg 缺失时的防御性合规文字兜底，正常运行时 100% 由统一底图承载。</summary>
        void BuildFallbackComplianceBlock()
        {
            var rt = UiTokens.MakeRect("FallbackCompliance", _stage,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(760f, 220f));
            rt.pivot = new Vector2(0.5f, 0f);
            string txt = $"CADPA 适龄提示：{AgeRatingLabel}\n《健康游戏忠告》\n{HealthAdviceText}\n{CopyrightNoticeText}";
            UiTokens.AddText(rt, txt, 20, ArtLib.Hex("EDE5D4"), TextAnchor.MiddleCenter, true, false);
        }

        void FitStage()
        {
            if (_root == null || _stage == null) return;
            Vector2 sz = _root.rect.size;
            if (sz.x < 1f || sz.y < 1f) return;
            float k = Mathf.Max(sz.x / ArtW, sz.y / ArtH);
            _stage.localScale = new Vector3(k, k, 1f);
        }

        public void Tick(float dt)
        {
            FitStage();
            if (_headGlow != null)
            {
                float pulse = 0.86f + 0.16f * Mathf.Sin(Time.unscaledTime * 8.5f);
                _headGlow.localScale = new Vector3(pulse, pulse, 1f);
            }
            if (_done || _manualHold || _root == null) return;

            if (!_fading)
            {
                _elapsed += dt;
                float t = Mathf.Clamp01(_elapsed / Mathf.Max(0.05f, _loadDuration));
                float eased = 1f - Mathf.Pow(1f - t, 2.0f);
                _progress = Mathf.Lerp(_startProgress, 1f, eased);
                SetProgressVisual(_progress, ResolvePhaseLabel(_progress));

                if (t >= 1f)
                {
                    _fading = true;
                    _fadeTimer = 0f;
                    _group.blocksRaycasts = false;
                    _group.interactable = false;
                }
            }
            else
            {
                _fadeTimer += dt;
                float a = 1f - Mathf.Clamp01(_fadeTimer / FadeDuration);
                _group.alpha = a;
                if (_fadeTimer >= FadeDuration)
                {
                    _done = true;
                    _root.gameObject.SetActive(false);
                    WxLoadingPage.Hide();
                    PublishSdk.Analytics.TrackBootMilestone("hud_interactive");
                }
            }
        }

        static string ResolvePhaseLabel(float p)
        {
            if (p < 0.35f) return "正在初始化战斗与数值核心...";
            if (p < 0.72f) return "正在加载水墨江湖与神兵图集...";
            if (p < 0.96f) return "正在连接云端存档与配置...";
            return "踏入江湖";
        }

        void SetProgressVisual(float p, string phaseLabel)
        {
            float clamped = Mathf.Clamp01(p);
            float fillW = Mathf.Clamp(BarW * clamped, BarH, BarW);
            if (_fillClip != null)
                _fillClip.sizeDelta = new Vector2(fillW, BarH);
            if (_headGlow != null)
            {
                _headGlow.anchoredPosition = new Vector2(fillW, 0f);
                _headGlow.gameObject.SetActive(clamped > 0.02f && clamped < 0.995f);
            }
            if (_statusTxt != null)
            {
                int pct = Mathf.RoundToInt(clamped * 100f);
                _statusTxt.text = pct >= 100 ? phaseLabel : $"{phaseLabel}  {pct}%";
            }
            if (_versionTxt != null)
                _versionTxt.text = AppVersionInfo.Display;
        }

        public void SetProgressForInspect(float progress, string phaseLabel = null, string fixedTip = null)
        {
            _manualHold = true;
            _fading = false;
            _done = false;
            if (_root != null)
            {
                _root.gameObject.SetActive(true);
                _root.SetAsLastSibling();
            }
            if (_group != null)
            {
                _group.alpha = 1f;
                _group.blocksRaycasts = true;
                _group.interactable = true;
            }
            FitStage();
            string label = string.IsNullOrEmpty(phaseLabel) ? ResolvePhaseLabel(progress) : phaseLabel;
            SetProgressVisual(progress, label);
        }

        public void HideImmediate()
        {
            _manualHold = false;
            _done = true;
            if (_group != null)
            {
                _group.alpha = 0f;
                _group.blocksRaycasts = false;
                _group.interactable = false;
            }
            if (_root != null) _root.gameObject.SetActive(false);
            WxLoadingPage.Hide();
        }
    }
}
