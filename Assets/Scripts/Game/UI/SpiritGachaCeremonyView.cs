using System;
using System.Collections;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 持续运转的召唤灵台/结算法阵、星尘灵粒与鎏金扫光驱动器（零 GC）。
    /// </summary>
    public sealed class SpiritGachaFxTicker : MonoBehaviour
    {
        public RectTransform OuterMandala;
        public RectTransform InnerMandala;
        public RectTransform AuraPulse;
        public RectTransform FeaturedFloat;
        public Vector2 FeaturedBasePos;
        public float OuterSpinSpeed = 16f;
        public float InnerSpinSpeed = -26f;

        public readonly List<(RectTransform rt, float vy, float swayAmp, float phase, float minY, float maxY)> Motes =
            new List<(RectTransform, float, float, float, float, float)>();
        public readonly List<(RectTransform rt, float speed, float halfSpan)> Sheens =
            new List<(RectTransform, float, float)>();

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;
            if (OuterMandala != null) OuterMandala.Rotate(0f, 0f, OuterSpinSpeed * dt);
            if (InnerMandala != null) InnerMandala.Rotate(0f, 0f, InnerSpinSpeed * dt);
            if (AuraPulse != null)
            {
                float s = 1f + Mathf.Sin(now * 2.5f) * 0.06f;
                AuraPulse.localScale = new Vector3(s, s, 1f);
            }
            if (FeaturedFloat != null)
            {
                float bob = Mathf.Sin(now * 2.3f) * 14f;
                float sway = Mathf.Cos(now * 1.15f) * 7f;
                FeaturedFloat.anchoredPosition = FeaturedBasePos + new Vector2(sway, bob);
            }
            for (int i = 0; i < Motes.Count; i++)
            {
                var m = Motes[i];
                if (m.rt == null) continue;
                var pos = m.rt.anchoredPosition;
                pos.y += m.vy * dt;
                pos.x += Mathf.Sin(now * 1.7f + m.phase) * m.swayAmp * dt;
                if (pos.y > m.maxY)
                {
                    pos.y = m.minY;
                    pos.x = ((i * 193) % 880) - 440f;
                }
                m.rt.anchoredPosition = pos;
            }
            for (int i = 0; i < Sheens.Count; i++)
            {
                var sh = Sheens[i];
                if (sh.rt == null) continue;
                float cycle = Mathf.Repeat(now * sh.speed + i * 0.37f, 2.3f);
                float x = cycle < 1f ? Mathf.Lerp(-sh.halfSpan, sh.halfSpan, cycle) : -sh.halfSpan * 2.4f;
                sh.rt.anchoredPosition = new Vector2(x, 0f);
            }
        }
    }

    /// <summary>
    /// 长按连续升级辅助器（用于剑灵培养页零卡顿连升，支持点按即升 + 长按 0.32s 后每 0.10s 自动连升）。
    /// </summary>
    public sealed class UiHoldRepeatButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        Action _onStep;
        Func<bool> _canContinue;
        Action _onBlocked;
        bool _holding;
        float _holdElapsed;
        float _nextTick;

        public void Bind(Action onStep, Func<bool> canContinue, Action onBlocked = null)
        {
            _onStep = onStep;
            _canContinue = canContinue;
            _onBlocked = onBlocked;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_canContinue != null && !_canContinue())
            {
                _onBlocked?.Invoke();
                return;
            }
            _holding = true;
            _holdElapsed = 0f;
            _nextTick = 0.32f;
            _onStep?.Invoke();
        }

        public void OnPointerUp(PointerEventData eventData) => _holding = false;
        public void OnPointerExit(PointerEventData eventData) => _holding = false;
        void OnDisable() => _holding = false;

        void Update()
        {
            if (!_holding) return;
            _holdElapsed += Time.unscaledDeltaTime;
            if (_holdElapsed >= _nextTick)
            {
                if (_canContinue != null && !_canContinue())
                {
                    _holding = false;
                    return;
                }
                _nextTick = _holdElapsed + 0.10f;
                _onStep?.Invoke();
            }
        }
    }

    /// <summary>
    /// 业界顶尖国风武侠五幕式剑灵召唤仪式全屏演出层（完全对标《原神》《阴阳师》《灵宠消消塔》五幕黄金标准）：
    /// - Act I  灵台聚灵（0.00–0.65s）：双层光学八卦剑阵加速反旋 + 18 枚向心聚灵星粒 + 玉磬渐强共鸣；
    /// - Act II 剑印裂变与逆袭变金/红（0.65–1.38s）：裂纹脉冲预告；传说/神话自动触发「紫光假低阶 → 65ms 顿帧 → 天雷震屏破印转金/赤金」；
    /// - Act III 九霄光柱与剑星陨落（1.38–1.95s）：冲天光柱 + 放射星爆；单抽/十连分别由 1/10 道品阶色流光彗星划弧飞入封印灵符阵位；
    /// - Act IV 3D 翻牌与绝世全屏特写：流畅 3D scaleX 翻牌（支持手动提前点翻与右上角常驻跳过），新获传说/神话触发全屏双环法阵巨幅 2.5D 立绘封神特写；
    /// - Act V  品阶画框庆典结算：单抽与十连 100% 统一使用 4 阶浮雕鎏金卡框 + 2.5D 立绘 + 传说/神话斜向鎏金扫光 + 点击任意卡重温特写 + 底部再抽/确定操作坞。
    /// </summary>
    public sealed class SpiritGachaCeremonyView : MonoBehaviour
    {
        RectTransform _root;
        RectTransform _stageLayer;
        RectTransform _spotlightLayer;
        GameObject _skipBtnGo;

        GameSession _session;
        Action<bool> _onPullAgain;
        Action<int> _onClosed;

        Coroutine _co;
        bool _skipRequested;
        bool _spotlightTapDone;
        int _ceremonySeed;
        List<GameSession.SpiritPullRecord> _activePulls;
        string _summaryNotice = "";
        readonly List<Material> _ownedMats = new List<Material>(16);

        public bool IsShowing => _root != null && _root.gameObject.activeSelf;

        public static SpiritGachaCeremonyView Create(RectTransform uiRoot, GameSession session, Action<bool> onPullAgain, Action<int> onClosed)
        {
            var go = new GameObject("SpiritGachaCeremonyRoot");
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(uiRoot, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            go.SetActive(false);

            var view = go.AddComponent<SpiritGachaCeremonyView>();
            view._root = rt;
            view._session = session;
            view._onPullAgain = onPullAgain;
            view._onClosed = onClosed;
            return view;
        }

        void OnDestroy() => ReleaseOwnedMaterials();

        void ReleaseOwnedMaterials()
        {
            for (int i = 0; i < _ownedMats.Count; i++)
            {
                if (_ownedMats[i] != null) Destroy(_ownedMats[i]);
            }
            _ownedMats.Clear();
        }

        public static string TierFrameKey(Rarity r)
        {
            if (r >= Rarity.Mythic) return "gacha_frame_mythic";
            if (r >= Rarity.Legendary) return "gacha_frame_legendary";
            if (r >= Rarity.Epic) return "gacha_frame_epic";
            return "gacha_frame_rare";
        }

        public static Color TierGlowColor(Rarity r)
        {
            if (r >= Rarity.Mythic) return ArtLib.Hex("FF5C42");
            if (r >= Rarity.Legendary) return ArtLib.Hex("FFBE3B");
            if (r >= Rarity.Epic) return ArtLib.Hex("BE72FF");
            return ArtLib.Hex("46D6FF");
        }

        public static Color TierHighlightColor(Rarity r)
        {
            if (r >= Rarity.Mythic) return ArtLib.Hex("FFE692");
            if (r >= Rarity.Legendary) return ArtLib.Hex("FFF2A6");
            if (r >= Rarity.Epic) return ArtLib.Hex("F0CCFF");
            return ArtLib.Hex("BDF4FF");
        }

        public static string TierHeadline(Rarity r)
        {
            if (r >= Rarity.Mythic) return "◆  神话降临 · 绝世剑灵  ◆";
            if (r >= Rarity.Legendary) return "◆  传说结缘 · 无双剑灵  ◆";
            if (r >= Rarity.Epic) return "◆  史诗现世 · 灵犀结契  ◆";
            return "◆  仙缘初结 · 稀有剑灵  ◆";
        }

        public void Hide()
        {
            StopAllCoroutines();
            _co = null;
            _activePulls = null;
            _summaryNotice = "";
            ReleaseOwnedMaterials();
            if (_root != null)
            {
                ClearChildren(_root);
                _root.gameObject.SetActive(false);
            }
        }

        public void PlayCeremony(List<GameSession.SpiritPullRecord> pulls, bool skipToSummary = false)
        {
            if (pulls == null || pulls.Count == 0 || _root == null) return;
            StopAllCoroutines();
            _co = null;
            ReleaseOwnedMaterials();
            _activePulls = pulls;
            _summaryNotice = "";
            _skipRequested = skipToSummary;
            _spotlightTapDone = false;
            _ceremonySeed++;

            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            ClearChildren(_root);
            BuildCeremonyScaffold(pulls.Count > 1);
            if (skipToSummary)
            {
                FinishToSummary(pulls);
                return;
            }
            _co = StartCoroutine(RunFiveActRoutine(pulls));
        }

        /// <summary>立即零延迟跳过任意幕（含 Act IV 绝世特写与翻牌中），直达 Act V 品阶画框结算页！</summary>
        public void SkipImmediately()
        {
            if (_root == null || !_root.gameObject.activeSelf) return;
            _skipRequested = true;
            _spotlightTapDone = true;
            StopAllCoroutines();
            _co = null;
            if (_activePulls != null && _activePulls.Count > 0)
                FinishToSummary(_activePulls);
        }

#if STUDIO_TEST_HARNESS
        /// <summary>自动化 TDD 审美审计钩子：零延迟直出 Act V 十连/单抽品阶画框庆典结算页。</summary>
        public void AuditShowResultSummary(List<GameSession.SpiritPullRecord> pulls)
        {
            if (pulls == null || pulls.Count == 0 || _root == null) return;
            if (_co != null) { StopCoroutine(_co); _co = null; }
            ReleaseOwnedMaterials();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            ClearChildren(_root);
            BuildCeremonyScaffold(pulls.Count > 1);
            if (_skipBtnGo != null) _skipBtnGo.SetActive(false);
            BuildSummaryView(pulls);
        }

        /// <summary>自动化 TDD 审美审计钩子：零延迟直出绝世神话全屏特写画卷。</summary>
        public void AuditShowSpotlight(int spiritId, bool isNew)
        {
            if (_root == null) return;
            if (_co != null) { StopCoroutine(_co); _co = null; }
            ReleaseOwnedMaterials();
            _root.gameObject.SetActive(true);
            _root.SetAsLastSibling();
            ClearChildren(_root);
            BuildCeremonyScaffold(false);
            if (_skipBtnGo != null) _skipBtnGo.SetActive(false);
            BuildSpotlightContent(new GameSession.SpiritPullRecord(spiritId, isNew, isNew ? 0 : 10), interactiveClose: false);
        }
#endif

        void BuildCeremonyScaffold(bool isTen)
        {
            // 全屏遮罩 + 九霄剑台水墨深邃背景（保持暗场高反差衬托金红光效与 2.5D 立绘！）
            var bgImg = UiTokens.AddImage(UiTokens.MakeStretch("CeremonyBg", _root), UiTokens.UiSprite("gacha_altar_bg") ?? ArtLib.WhiteRect,
                new Color(0.76f, 0.78f, 0.86f, 1f), true, Image.Type.Simple);
            bgImg.preserveAspect = false;

            var veil = UiTokens.AddImage(UiTokens.MakeStretch("DarkVeil", _root), ArtLib.WhiteRect, new Color(0.03f, 0.04f, 0.08f, 0.56f), true);
            veil.raycastTarget = true;

            _stageLayer = UiTokens.MakeStretch("StageLayer", _root);
            _spotlightLayer = UiTokens.MakeStretch("SpotlightLayer", _root);
            _spotlightLayer.gameObject.SetActive(false);

            // 右上角常驻「跳过」胶囊（强制低于微信系统胶囊安全区 >= 148px 且始终置顶，0ms 即点即跳！）
            float topSafe = PortraitViewport.TopSafeDesignPx;
            var skipRt = UiTokens.MakeRect("SkipBtn", _root, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-24f, -(Mathf.Max(148f, topSafe + 24f))), new Vector2(204f, 72f));
            skipRt.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(skipRt, UiTokens.UiSprite("ui_btn_stone") ?? UiTokens.UiSprite("ui_res_ribbon") ?? ArtLib.RoundedBox,
                new Color(0.96f, 0.92f, 0.86f, 0.96f), true);
            UiTokens.AddText(skipRt, "跳 过  »", 30, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
            skipRt.gameObject.AddComponent<UiPressScale>();
            skipRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.50f);
                SkipImmediately();
            });
            _skipBtnGo = skipRt.gameObject;
            _skipBtnGo.transform.SetAsLastSibling();
        }

        IEnumerator RunFiveActRoutine(List<GameSession.SpiritPullRecord> pulls)
        {
            Rarity maxRarity = Rarity.Rare;
            int bestSpiritId = pulls[0].SpiritId;
            for (int i = 0; i < pulls.Count; i++)
            {
                var r = SkillAndTalentConfig.Spirits[pulls[i].SpiritId].Rarity;
                if (r > maxRarity) { maxRarity = r; bestSpiritId = pulls[i].SpiritId; }
            }

            Color trueCol = TierGlowColor(maxRarity);
            Color hiCol = TierHighlightColor(maxRarity);
            bool doFakeOut = maxRarity >= Rarity.Legendary;
            Color act2InitialCol = doFakeOut ? TierGlowColor(Rarity.Epic) : trueCol;

            // ================= Act I: 灵台聚灵 (0.00 - 0.65s) =================
            ClearChildren(_stageLayer);
            var rigRt = UiTokens.MakeStretch("ActRig", _stageLayer);

            var glowRt = UiTokens.MakeRect("CenterGlow", rigRt, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(560f, 560f));
            var glowImg = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(act2InitialCol.r, act2InitialCol.g, act2InitialCol.b, 0.18f), false, Image.Type.Simple);
            glowImg.material = ArtLib.OpticalGlowMat;

            var mandalaSpr = UiTokens.UiSprite("fx_gacha_mandala") ?? ArtLib.CircleRing;
            var outerRt = UiTokens.MakeRect("MandalaOuter", rigRt, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(620f, 620f));
            var outerImg = UiTokens.AddImage(outerRt, mandalaSpr, new Color(1f, 0.90f, 0.64f, 0.85f), false, Image.Type.Simple);
            outerImg.material = ArtLib.OpticalGlowMat;

            var innerRt = UiTokens.MakeRect("MandalaInner", rigRt, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(430f, 430f));
            var innerImg = UiTokens.AddImage(innerRt, mandalaSpr, new Color(act2InitialCol.r, act2InitialCol.g, act2InitialCol.b, 0.72f), false, Image.Type.Simple);
            innerImg.material = ArtLib.OpticalGlowMat;

            // 18 枚向心聚灵星粒
            const int sparkN = 18;
            var spRts = new RectTransform[sparkN];
            var spImgs = new Image[sparkN];
            var spAngs = new float[sparkN];
            var spRadii = new float[sparkN];
            for (int i = 0; i < sparkN; i++)
            {
                spAngs[i] = i * (360f / sparkN) * Mathf.Deg2Rad + (i % 3) * 0.17f;
                spRadii[i] = 380f + (i % 4) * 58f;
                var srt = UiTokens.MakeRect($"ChargeSpark_{i}", rigRt, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(28f, 28f));
                var simg = UiTokens.AddImage(srt, ArtLib.CircleSoft, i % 2 == 0 ? hiCol : act2InitialCol, false, Image.Type.Simple);
                simg.material = ArtLib.OpticalGlowMat;
                spRts[i] = srt;
                spImgs[i] = simg;
            }

            ProceduralSfx.I?.Play("gacha_charge", 0.78f, 0.02f, 0.05f);

            float t = 0f;
            const float act1Dur = 0.65f;
            while (t < act1Dur && !_skipRequested)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                float u = Mathf.Clamp01(t / act1Dur);
                float ease = u * u;
                float spin = Mathf.Lerp(45f, 290f, ease);
                outerRt.Rotate(0f, 0f, spin * dt);
                innerRt.Rotate(0f, 0f, -spin * 1.35f * dt);
                rigRt.localScale = Vector3.one * Mathf.Lerp(0.86f, 1.08f, u);
                glowRt.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.32f, ease);
                var gc = act2InitialCol;
                gc.a = Mathf.Lerp(0.18f, 0.78f, u);
                glowImg.color = gc;

                for (int i = 0; i < sparkN; i++)
                {
                    float rad = Mathf.Lerp(spRadii[i], 18f, ease);
                    float ang = spAngs[i] + u * 2.6f;
                    spRts[i].anchoredPosition = new Vector2(Mathf.Cos(ang) * rad, Mathf.Sin(ang) * rad);
                    spRts[i].localScale = Vector3.one * Mathf.Lerp(1.25f, 0.32f, u);
                }
                yield return null;
            }

            if (_skipRequested) { FinishToSummary(pulls); yield break; }

            // ================= Act II: 剑印裂变 & 传说/神话逆袭转金 (0.65 - 1.38s) =================
            var crackRt = UiTokens.MakeRect("SealCrack", rigRt, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(540f, 540f));
            var crackImg = UiTokens.AddImage(crackRt, UiTokens.UiSprite("fx_gacha_crack") ?? ArtLib.CircleRing,
                new Color(act2InitialCol.r, act2InitialCol.g, act2InitialCol.b, 0f), false, Image.Type.Simple);
            crackImg.material = ArtLib.OpticalGlowMat;

            var flashOverlay = UiTokens.AddImage(UiTokens.MakeStretch("ScreenFlash", _stageLayer), ArtLib.WhiteRect, new Color(1f, 0.96f, 0.85f, 0f));

            ProceduralSfx.I?.Play("gacha_crack", 0.76f, 0.03f, 0.05f);

            float act2PhaseA = doFakeOut ? 0.34f : 0.48f;
            t = 0f;
            while (t < act2PhaseA && !_skipRequested)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                float u = Mathf.Clamp01(t / act2PhaseA);
                outerRt.Rotate(0f, 0f, 320f * dt);
                innerRt.Rotate(0f, 0f, -420f * dt);
                float pulse = 0.65f + 0.35f * Mathf.Sin(u * Mathf.PI * 3f);
                crackRt.localScale = Vector3.one * Mathf.Lerp(0.75f, 1.16f, u);
                crackImg.color = new Color(act2InitialCol.r, act2InitialCol.g, act2InitialCol.b, pulse);
                yield return null;
            }

            if (_skipRequested) { FinishToSummary(pulls); yield break; }

            if (doFakeOut)
            {
                // 65ms 顿帧冻结：制造「紫光将定 → 骤然静止 → 天雷破印逆袭转金/赤金」的巅峰多巴胺反转！
                yield return new WaitForSecondsRealtime(0.065f);
                if (_skipRequested) { FinishToSummary(pulls); yield break; }

                ProceduralSfx.I?.Play("gacha_fakeout", 0.92f, 0.01f, 0.04f);

                // 逆袭提示金铭闪现
                var revTxtRt = UiTokens.MakeRect("FakeoutBanner", _stageLayer, new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.74f), Vector2.zero, new Vector2(760f, 68f));
                var revTxt = UiTokens.AddText(revTxtRt, maxRarity >= Rarity.Mythic ? "★ 鸿蒙逆转 · 神话破印 ★" : "★ 紫极生金 · 传说降临 ★",
                    36, hiCol, TextAnchor.MiddleCenter, true, true);

                t = 0f;
                const float revDur = 0.42f;
                while (t < revDur && !_skipRequested)
                {
                    float dt = Time.unscaledDeltaTime;
                    t += dt;
                    float u = Mathf.Clamp01(t / revDur);
                    float shake = (1f - u) * 16f;
                    rigRt.anchoredPosition = new Vector2(Mathf.Sin(u * 46f) * shake, Mathf.Cos(u * 38f) * shake * 0.7f);
                    outerRt.Rotate(0f, 0f, 520f * dt);
                    innerRt.Rotate(0f, 0f, -660f * dt);
                    outerImg.color = Color.Lerp(Color.white, trueCol, u * 0.6f);
                    innerImg.color = hiCol;
                    glowImg.color = new Color(trueCol.r, trueCol.g, trueCol.b, 0.95f);
                    crackImg.color = new Color(hiCol.r, hiCol.g, hiCol.b, 1f);
                    crackRt.localScale = Vector3.one * Mathf.Lerp(1.05f, 1.48f, u);
                    flashOverlay.color = new Color(hiCol.r, hiCol.g, hiCol.b, u < 0.28f ? (u / 0.28f) * 0.68f : (1f - (u - 0.28f) / 0.72f) * 0.68f);
                    revTxt.transform.localScale = Vector3.one * Mathf.Lerp(0.82f, 1.12f, Mathf.Sin(Mathf.Min(1f, u * 2.2f) * Mathf.PI * 0.5f));
                    yield return null;
                }
                rigRt.anchoredPosition = Vector2.zero;
            }

            if (_skipRequested) { FinishToSummary(pulls); yield break; }

            // ================= Act III: 九霄光柱 & 剑星陨落 (1.38 - 1.95s) =================
            var pillarRt = UiTokens.MakeRect("SkyPillar", _stageLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220f, 2200f));
            var pillarImg = UiTokens.AddImage(pillarRt, ArtLib.WhiteRect, new Color(hiCol.r, hiCol.g, hiCol.b, 0.92f));
            pillarImg.material = ArtLib.OpticalGlowMat;

            var burstRt = UiTokens.MakeRect("DivineBurst", _stageLayer, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(960f, 960f));
            var burstImg = UiTokens.AddImage(burstRt, UiTokens.UiSprite("fx_gacha_burst") ?? ArtLib.CircleSoft, new Color(hiCol.r, hiCol.g, hiCol.b, 0.96f), false, Image.Type.Simple);
            burstImg.material = ArtLib.OpticalGlowMat;

            ProceduralSfx.I?.Play(maxRarity >= Rarity.Legendary ? "gacha_reveal_mythic" : "gacha_reveal_epic", 0.85f, 0.02f, 0.05f);

            // 预计算最终牌阵位置（单抽居中巨幅 372×496；十连 2×5 阵列 188×256）
            int count = pulls.Count;
            var targetPositions = ComputeCardPositions(count);
            var cardSize = count == 1 ? new Vector2(372f, 496f) : new Vector2(188f, 256f);

            var meteorSpr = UiTokens.UiSprite("fx_gacha_meteor") ?? ArtLib.CircleSoft;
            var meteorRts = new RectTransform[count];
            var meteorCtrls = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                var r = SkillAndTalentConfig.Spirits[pulls[i].SpiritId].Rarity;
                Color mc = TierGlowColor(r);
                var mrt = UiTokens.MakeRect($"Meteor_{i}", _stageLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(190f, 92f));
                var mimg = UiTokens.AddImage(mrt, meteorSpr, mc, false, Image.Type.Simple);
                mimg.material = ArtLib.OpticalGlowMat;
                meteorRts[i] = mrt;
                float arcSide = (i % 2 == 0 ? 1f : -1f) * (160f + (i % 3) * 75f);
                meteorCtrls[i] = targetPositions[i] * 0.5f + new Vector2(arcSide, 220f);
            }

            t = 0f;
            const float act3Dur = 0.52f;
            while (t < act3Dur && !_skipRequested)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                float u = Mathf.Clamp01(t / act3Dur);
                float ease = 1f - (1f - u) * (1f - u);

                pillarRt.localScale = new Vector3(Mathf.Lerp(1.65f, 0.05f, ease), 1f, 1f);
                pillarImg.color = new Color(hiCol.r, hiCol.g, hiCol.b, (1f - u) * 0.85f);
                burstRt.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.55f, ease);
                burstRt.Rotate(0f, 0f, 120f * dt);
                burstImg.color = new Color(hiCol.r, hiCol.g, hiCol.b, (1f - u) * 0.92f);
                flashOverlay.color = new Color(1f, 0.97f, 0.90f, u < 0.25f ? (1f - u / 0.25f) * 0.65f : 0f);
                rigRt.localScale = Vector3.one * Mathf.Lerp(1.08f, 0.62f, ease);

                for (int i = 0; i < count; i++)
                {
                    float mu = Mathf.Clamp01((u - i * 0.025f) / 0.72f);
                    float inv = 1f - mu;
                    Vector2 prev = meteorRts[i].anchoredPosition;
                    Vector2 pos = inv * inv * Vector2.zero + 2f * inv * mu * meteorCtrls[i] + mu * mu * targetPositions[i];
                    meteorRts[i].anchoredPosition = pos;
                    Vector2 dir = pos - prev;
                    if (dir.sqrMagnitude > 0.01f)
                        meteorRts[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
                    meteorRts[i].localScale = Vector3.one * Mathf.Lerp(1.1f, 0.45f, mu);
                }
                yield return null;
            }

            if (_skipRequested) { FinishToSummary(pulls); yield break; }

            // ================= Act IV: 3D 翻牌 & 绝世神灵全屏特写 =================
            ClearChildren(_stageLayer);
            BuildCeremonyAmbientHeader(pulls, isRevealing: true);

            var cardSlots = new RectTransform[count];
            var flipped = new bool[count];
            var manualFlipQueue = new bool[count];

            var cardBackSpr = UiTokens.UiSprite("gacha_card_back") ?? UiTokens.UiSprite("ui_slot_equipped");
            for (int i = 0; i < count; i++)
            {
                int idx = i;
                var slot = UiTokens.MakeRect($"CardSlot_{i}", _stageLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), targetPositions[i], cardSize);
                var backImg = UiTokens.AddImage(UiTokens.MakeStretch("Back", slot), cardBackSpr, Color.white, true, Image.Type.Simple);
                backImg.preserveAspect = false;

                // 品阶边缘微光预告（高品封印卡背隐隐透出金/赤金气息）
                var r = SkillAndTalentConfig.Spirits[pulls[i].SpiritId].Rarity;
                if (r >= Rarity.Epic)
                {
                    var rim = UiTokens.MakeStretch("BackGlow", slot, -10f, -10f, -10f, -10f);
                    rim.SetAsFirstSibling();
                    var rimImg = UiTokens.AddImage(rim, ArtLib.CircleSoft, new Color(TierGlowColor(r).r, TierGlowColor(r).g, TierGlowColor(r).b, 0.58f), false, Image.Type.Simple);
                    rimImg.material = ArtLib.OpticalGlowSoftMat;
                }

                slot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (!flipped[idx]) manualFlipQueue[idx] = true;
                });
                cardSlots[i] = slot;
            }

            int spotlightsShown = 0;
            for (int i = 0; i < count; i++)
            {
                if (_skipRequested) break;
                if (!flipped[i])
                {
                    flipped[i] = true;
                    yield return StartCoroutine(FlipSingleCard3D(cardSlots[i], pulls[i], count == 1));
                    var rec = pulls[i];
                    var rarity = SkillAndTalentConfig.Spirits[rec.SpiritId].Rarity;
                    // 新获传说/神话 或 神话降临 → 全屏双环法阵绝世特写（单次十连最多 2 幕保心流不拖沓！）
                    bool showSpot = (rarity >= Rarity.Mythic || (rarity >= Rarity.Legendary && rec.IsNew)) && spotlightsShown < 2;
                    if (showSpot && !_skipRequested)
                    {
                        spotlightsShown++;
                        yield return StartCoroutine(PlaySpotlightOverlay(rec));
                    }
                    else
                    {
                        float pause = count == 1 ? 0.16f : 0.085f;
                        float pt = 0f;
                        while (pt < pause && !_skipRequested)
                        {
                            pt += Time.unscaledDeltaTime;
                            // 若玩家提前点翻了后面的牌，也立即响应
                            for (int j = i + 1; j < count; j++)
                            {
                                if (manualFlipQueue[j] && !flipped[j])
                                {
                                    flipped[j] = true;
                                    StartCoroutine(FlipSingleCard3D(cardSlots[j], pulls[j], false));
                                }
                            }
                            yield return null;
                        }
                    }
                }
            }

            // ================= Act V: 统一品阶画框庆典结算 =================
            FinishToSummary(pulls);
            _co = null;
        }

        IEnumerator FlipSingleCard3D(RectTransform slot, GameSession.SpiritPullRecord rec, bool isSingleLarge)
        {
            if (slot == null) yield break;
            ProceduralSfx.I?.Play("gacha_flip", 0.62f, 0.06f, 0.03f);

            // 前半程翻转 scaleX: 1 -> 0
            float t = 0f;
            const float halfDur = 0.10f;
            while (t < halfDur && !_skipRequested)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / halfDur);
                slot.localScale = new Vector3(Mathf.Lerp(1f, 0.02f, u * u), 1f, 1f);
                yield return null;
            }

            // 中点换面为奢华品阶画框 + 2.5D 立绘
            ClearChildren(slot);
            PopulateTieredSpiritCard(slot, rec, isSingleLarge, null);

            var def = SkillAndTalentConfig.Spirits[rec.SpiritId];
            if (def.Rarity >= Rarity.Legendary)
                ProceduralSfx.I?.Play("gacha_reveal_epic", 0.72f, 0.04f, 0.04f);

            // 后半程翻转 + 弹性回弹 scaleX: 0 -> 1.08 -> 1.0
            t = 0f;
            const float secondDur = 0.15f;
            while (t < secondDur && !_skipRequested)
            {
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t / secondDur);
                float sx = u < 0.70f
                    ? Mathf.Lerp(0.02f, 1.08f, Mathf.Sin((u / 0.70f) * Mathf.PI * 0.5f))
                    : Mathf.Lerp(1.08f, 1.0f, (u - 0.70f) / 0.30f);
                float sy = u < 0.70f ? Mathf.Lerp(0.95f, 1.05f, u / 0.70f) : Mathf.Lerp(1.05f, 1.0f, (u - 0.70f) / 0.30f);
                slot.localScale = new Vector3(sx, sy, 1f);
                yield return null;
            }
            slot.localScale = Vector3.one;
        }

        IEnumerator PlaySpotlightOverlay(GameSession.SpiritPullRecord rec)
        {
            _spotlightTapDone = false;
            BuildSpotlightContent(rec, interactiveClose: true);
            var def = SkillAndTalentConfig.Spirits[rec.SpiritId];
            ProceduralSfx.I?.Play(def.Rarity >= Rarity.Mythic ? "gacha_reveal_mythic" : "gacha_reveal_epic", 0.90f, 0.01f, 0.05f);

            // 至少展示 0.45s 防误触连点跳过绝世大特写
            float minWait = 0.45f;
            float elapsed = 0f;
            while (elapsed < minWait && !_skipRequested)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
            _spotlightTapDone = false;
            while (!_spotlightTapDone && !_skipRequested)
                yield return null;

            if (_spotlightLayer != null)
            {
                ClearChildren(_spotlightLayer);
                _spotlightLayer.gameObject.SetActive(false);
            }
        }

        void BuildSpotlightContent(GameSession.SpiritPullRecord rec, bool interactiveClose)
        {
            if (_spotlightLayer == null) return;
            ClearChildren(_spotlightLayer);
            _spotlightLayer.gameObject.SetActive(true);
            _spotlightLayer.SetAsLastSibling();
            // 严禁绝世特写层盖住右上角常驻「跳 过 »」按钮！
            if (interactiveClose && _skipBtnGo != null && _skipBtnGo.activeSelf)
                _skipBtnGo.transform.SetAsLastSibling();

            var def = SkillAndTalentConfig.Spirits[rec.SpiritId];
            var spec = SpiritMotionSpec.Get(rec.SpiritId);
            Color glowCol = TierGlowColor(def.Rarity);
            Color hiCol = TierHighlightColor(def.Rarity);
            int rIdx = Mathf.Clamp((int)def.Rarity, 0, SimBalance.RarityNames.Length - 1);

            float topSafe = PortraitViewport.TopSafeDesignPx;
            float botSafe = PortraitViewport.BottomSafeDesignPx;

            // 全屏星幕暗场
            var dim = UiTokens.AddImage(UiTokens.MakeStretch("SpotDim", _spotlightLayer), ArtLib.WhiteRect, new Color(0.03f, 0.04f, 0.09f, 0.94f), true);

            // 双层反向旋转八卦天阵 + 放射星芒
            var ticker = _spotlightLayer.gameObject.GetComponent<SpiritGachaFxTicker>() ?? _spotlightLayer.gameObject.AddComponent<SpiritGachaFxTicker>();
            ticker.Motes.Clear();
            ticker.Sheens.Clear();

            var auraRt = UiTokens.MakeRect("SpotAura", _spotlightLayer, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(780f, 780f));
            var auraImg = UiTokens.AddImage(auraRt, ArtLib.CircleSoft, new Color(glowCol.r, glowCol.g, glowCol.b, 0.44f), false, Image.Type.Simple);
            auraImg.material = ArtLib.OpticalGlowMat;
            ticker.AuraPulse = auraRt;

            var mandalaSpr = UiTokens.UiSprite("fx_gacha_mandala") ?? ArtLib.CircleRing;
            var outerRt = UiTokens.MakeRect("SpotMandalaOuter", _spotlightLayer, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(760f, 760f));
            var outerImg = UiTokens.AddImage(outerRt, mandalaSpr, new Color(hiCol.r, hiCol.g, hiCol.b, 0.65f), false, Image.Type.Simple);
            outerImg.material = ArtLib.OpticalGlowMat;
            ticker.OuterMandala = outerRt;
            ticker.OuterSpinSpeed = 14f;

            var innerRt = UiTokens.MakeRect("SpotMandalaInner", _spotlightLayer, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(540f, 540f));
            var innerImg = UiTokens.AddImage(innerRt, UiTokens.UiSprite("fx_gacha_burst") ?? mandalaSpr, new Color(glowCol.r, glowCol.g, glowCol.b, 0.50f), false, Image.Type.Simple);
            innerImg.material = ArtLib.OpticalGlowMat;
            ticker.InnerMandala = innerRt;
            ticker.InnerSpinSpeed = -22f;

            // 顶部绝世品阶横幅
            var headRt = UiTokens.MakeRect("SpotHeadline", _spotlightLayer, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -(topSafe + 150f)), new Vector2(920f, 68f));
            UiTokens.AddText(headRt, TierHeadline(def.Rarity), 42, hiCol, TextAnchor.MiddleCenter, true, true);

            // 中央巨幅 440×440 2.5D 雕刻立绘（赋能 Spirit25D 立体边缘光与扫光材质 + 活体悬浮！）
            var heroRt = UiTokens.MakeRect("SpotSpiritArt", _spotlightLayer, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(440f, 440f));
            var heroImg = UiTokens.AddImage(heroRt, UiTokens.UiSprite($"spirit_{rec.SpiritId}"), Color.white, false, Image.Type.Simple);
            heroImg.preserveAspect = true;
            var mat = ArtLib.CreateSpirit25DMaterial(glowCol, hiCol, 0.52f, 0.34f, 0.0042f);
            _ownedMats.Add(mat);
            heroImg.material = mat;
            ticker.FeaturedFloat = heroRt;
            ticker.FeaturedBasePos = Vector2.zero;

            // 铭牌 + 新契约/碎片徽章 + 绝技信息卡（留足木纹金框内呼吸边距！）
            var plaqueRt = UiTokens.MakeRect("SpotNamePlaque", _spotlightLayer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, botSafe + 324f), new Vector2(820f, 146f));
            UiTokens.AddImage(plaqueRt, UiTokens.UiSprite("ui_plaque_wood") ?? ArtLib.RoundedBox, Color.white);
            string tag = rec.IsNew ? "【新契约】" : $"【碎片 +{rec.GainShards}】";
            UiTokens.AddText(UiTokens.MakeRect("Nm", plaqueRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(740f, 52f)),
                $"{def.Name}  <color=#FFE680>{tag}</color>", 38, Color.white, TextAnchor.MiddleCenter, true, true);
            string roleTag = def.Role == SpiritRole.Burst ? "爆发输出" : (def.Role == SpiritRole.Heal ? "灵疗续航" : "玄盾护体");
            UiTokens.AddText(UiTokens.MakeRect("Sub", plaqueRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(740f, 44f)),
                $"{SimBalance.RarityNames[rIdx]} · {roleTag} · 攻+{def.BaseAtk} · 血+{def.BaseHp}", 28, hiCol, TextAnchor.MiddleCenter, true, true);

            var skillRt = UiTokens.MakeRect("SpotSkillBox", _spotlightLayer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, botSafe + 200f), new Vector2(840f, 104f));
            UiTokens.AddImage(skillRt, UiTokens.UiSprite("ui_res_ribbon") ?? ArtLib.RoundedBox, new Color(0.10f, 0.09f, 0.14f, 0.90f));
            UiTokens.AddText(skillRt, $"绝技 · <color=#{def.ColorHex}>{def.SkillName}</color>：{def.SkillDesc}",
                28, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleCenter, true, true);

            var hintRt = UiTokens.MakeRect("SpotTapHint", _spotlightLayer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, botSafe + 102f), new Vector2(580f, 52f));
            UiTokens.AddText(hintRt, "—  轻触任意处继续  —", 28, ArtLib.Hex("E6DFC8"), TextAnchor.MiddleCenter, true, true);

            if (interactiveClose)
            {
                var btn = dim.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    _spotlightTapDone = true;
                    ProceduralSfx.I?.Play("click", 0.45f);
                });
            }
        }

        void FinishToSummary(List<GameSession.SpiritPullRecord> pulls)
        {
            if (_skipBtnGo != null) _skipBtnGo.SetActive(false);
            if (_spotlightLayer != null)
            {
                ClearChildren(_spotlightLayer);
                _spotlightLayer.gameObject.SetActive(false);
            }
            BuildSummaryView(pulls);
        }

        void BuildSummaryView(List<GameSession.SpiritPullRecord> pulls)
        {
            ClearChildren(_stageLayer);
            var ticker = BuildCeremonyAmbientHeader(pulls, isRevealing: false);

            int count = pulls.Count;
            var positions = ComputeCardPositions(count);
            var cardSize = count == 1 ? new Vector2(372f, 496f) : new Vector2(188f, 256f);

            int bestSpiritId = pulls[0].SpiritId;
            for (int i = 0; i < count; i++)
            {
                var rec = pulls[i];
                if (SkillAndTalentConfig.Spirits[rec.SpiritId].Rarity > SkillAndTalentConfig.Spirits[bestSpiritId].Rarity)
                    bestSpiritId = rec.SpiritId;

                var slot = UiTokens.MakeRect($"ResCard_{i}", _stageLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), positions[i], cardSize);
                PopulateTieredSpiritCard(slot, rec, count == 1, ticker);
                slot.gameObject.AddComponent<UiPressScale>();
                slot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.50f);
                    OpenCardInspectSpotlight(rec);
                });
            }

            // 底部点击重温提示 + 双操作按钮坞（再抽一次/十连 + 收下离开）
            float botSafe = PortraitViewport.BottomSafeDesignPx;
            UiTokens.AddText(UiTokens.MakeRect("InspectHint", _stageLayer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, botSafe + 206f), new Vector2(860f, 44f)),
                string.IsNullOrEmpty(_summaryNotice) ? "轻触任意灵卡可赏析 2.5D 剑灵详情" : $"★ {_summaryNotice}",
                26, string.IsNullOrEmpty(_summaryNotice) ? ArtLib.Hex("D6CCB8") : ArtLib.Hex("FFE680"), TextAnchor.MiddleCenter, true, true);

            bool isTen = count > 1;
            int tickets = _session != null ? _session.GetCurrency(CurrencyType.SummonTicket) : 0;
            int jade = _session != null ? _session.GetCurrency(CurrencyType.Jade) : 0;
            int needTk = isTen ? 10 : 1;
            int needJade = isTen ? 1080 : 120;
            bool canAgain = tickets >= needTk || jade >= needJade;
            string againLabel = isTen
                ? (tickets >= 10 ? "再来十连 (10符)" : "再来十连 (1080玉)")
                : (tickets >= 1 ? "再抽一次 (1符)" : "再抽一次 (120玉)");

            UiTokens.MakeComicButton(_stageLayer, "PullAgainBtn", new Vector2(0.5f, 0f),
                new Vector2(-238f, botSafe + 74f), new Vector2(440f, 104f),
                againLabel, canAgain ? UiBtnStyle.Gold : UiBtnStyle.Stone, 32, () =>
                {
                    if (!canAgain)
                    {
                        _summaryNotice = $"唤灵符({tickets}/{needTk})与灵玉({jade}/{needJade})不足 · 推关/每日福利可免费领！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        BuildSummaryView(pulls);
                        return;
                    }
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _onPullAgain?.Invoke(isTen);
                }, true);

            UiTokens.MakeComicButton(_stageLayer, "CloseSummaryBtn", new Vector2(0.5f, 0f),
                new Vector2(238f, botSafe + 74f), new Vector2(440f, 104f),
                "收 下 离 开", UiBtnStyle.Jade, 36, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.50f);
                    Hide();
                    _onClosed?.Invoke(bestSpiritId);
                });
        }

        void OpenCardInspectSpotlight(GameSession.SpiritPullRecord rec)
        {
            BuildSpotlightContent(rec, interactiveClose: false);
            var dim = _spotlightLayer.Find("SpotDim");
            if (dim != null)
            {
                var btn = dim.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    ClearChildren(_spotlightLayer);
                    _spotlightLayer.gameObject.SetActive(false);
                });
            }
        }

        SpiritGachaFxTicker BuildCeremonyAmbientHeader(List<GameSession.SpiritPullRecord> pulls, bool isRevealing)
        {
            var ticker = _stageLayer.gameObject.GetComponent<SpiritGachaFxTicker>() ?? _stageLayer.gameObject.AddComponent<SpiritGachaFxTicker>();
            ticker.Motes.Clear();
            ticker.Sheens.Clear();

            Rarity bestR = Rarity.Rare;
            int newCnt = 0;
            int shardTotal = 0;
            for (int i = 0; i < pulls.Count; i++)
            {
                var r = SkillAndTalentConfig.Spirits[pulls[i].SpiritId].Rarity;
                if (r > bestR) bestR = r;
                if (pulls[i].IsNew) newCnt++;
                shardTotal += pulls[i].GainShards;
            }
            Color glowCol = TierGlowColor(bestR);
            Color hiCol = TierHighlightColor(bestR);

            // 背景慢旋大法阵
            var bgMandala = UiTokens.MakeRect("SummaryMandala", _stageLayer, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(820f, 820f));
            var bmImg = UiTokens.AddImage(bgMandala, UiTokens.UiSprite("fx_gacha_mandala") ?? ArtLib.CircleRing,
                new Color(glowCol.r, glowCol.g, glowCol.b, 0.24f), false, Image.Type.Simple);
            bmImg.material = ArtLib.OpticalGlowSoftMat;
            ticker.OuterMandala = bgMandala;
            ticker.OuterSpinSpeed = 9f;

            // 顶部华美标题与收获统计胶囊（严格避让右上角「跳过」钮与微信胶囊安全区）
            float topSafe = PortraitViewport.TopSafeDesignPx;
            float headTop = isRevealing ? Mathf.Max(228f, topSafe + 106f) : Mathf.Max(166f, topSafe + 96f);
            string title = isRevealing
                ? "◆  九霄剑阵 · 灵符揭晓  ◆"
                : (pulls.Count > 1 ? "◆  灵台唤灵 · 十连祥瑞  ◆" : "◆  灵台唤灵 · 仙缘降临  ◆");
            UiTokens.AddText(UiTokens.MakeRect("CeremonyTitle", _stageLayer, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -headTop), new Vector2(920f, 64f)),
                title, 42, hiCol, TextAnchor.MiddleCenter, true, true);

            if (!isRevealing)
            {
                var pillRt = UiTokens.MakeRect("HarvestPill", _stageLayer, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -(headTop + 72f)), new Vector2(760f, 56f));
                UiTokens.AddImage(pillRt, UiTokens.UiSprite("ui_res_ribbon") ?? ArtLib.RoundedBox, new Color(0.09f, 0.10f, 0.16f, 0.88f));
                string sumText = newCnt > 0 && shardTotal > 0
                    ? $"新结契 {newCnt} 位剑灵  ·  转化碎片 +{shardTotal}"
                    : (newCnt > 0 ? $"恭喜新结契 {newCnt} 位 2.5D 剑灵！" : $"灵蕴汇聚 · 共获剑灵碎片 +{shardTotal}");
                UiTokens.AddText(pillRt, sumText, 28, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
            }

            return ticker;
        }

        void PopulateTieredSpiritCard(RectTransform slot, GameSession.SpiritPullRecord rec, bool isSingleLarge, SpiritGachaFxTicker ticker)
        {
            var def = SkillAndTalentConfig.Spirits[rec.SpiritId];
            Color glowCol = TierGlowColor(def.Rarity);
            Color hiCol = TierHighlightColor(def.Rarity);
            int rIdx = Mathf.Clamp((int)def.Rarity, 0, SimBalance.RarityNames.Length - 1);

            // 高品卡片外环气韵光晕
            if (def.Rarity >= Rarity.Epic)
            {
                float pad = isSingleLarge ? -26f : -14f;
                var outerGlow = UiTokens.MakeStretch("OuterGlow", slot, pad, pad, pad, pad);
                var ogImg = UiTokens.AddImage(outerGlow, ArtLib.CircleSoft,
                    new Color(glowCol.r, glowCol.g, glowCol.b, def.Rarity >= Rarity.Legendary ? 0.62f : 0.40f), false, Image.Type.Simple);
                ogImg.material = ArtLib.OpticalGlowSoftMat;
            }

            // 4 阶浮雕鎏金品阶画框底板（蓝/紫/金/赤金全套独立原画，单抽与十连 100% 一致！）
            var frameSpr = UiTokens.UiSprite(TierFrameKey(def.Rarity)) ?? UiTokens.UiSprite("ui_slot_equipped");
            var frameImg = UiTokens.AddImage(UiTokens.MakeStretch("FramePlate", slot), frameSpr, Color.white, true, Image.Type.Simple);
            frameImg.preserveAspect = false;

            // 卡内居中 2.5D 剑灵立绘
            float artSz = isSingleLarge ? 286f : 142f;
            float artY = isSingleLarge ? 30f : 18f;
            var artRt = UiTokens.MakeRect("SpiritArt", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, artY), new Vector2(artSz, artSz));
            var artImg = UiTokens.AddImage(artRt, UiTokens.UiSprite($"spirit_{rec.SpiritId}"), Color.white, false, Image.Type.Simple);
            artImg.preserveAspect = true;
            if (isSingleLarge || def.Rarity >= Rarity.Legendary)
            {
                var mat = ArtLib.CreateSpirit25DMaterial(glowCol, hiCol, 0.44f, 0.28f, 0.0038f);
                _ownedMats.Add(mat);
                artImg.material = mat;
            }

            // 传说/神话柔边斜向鎏金闪卡扫光（严格 RectMask2D 裁切在卡框内，丝滑无硬边溢出！）
            if (ticker != null && def.Rarity >= Rarity.Legendary)
            {
                var clipRt = UiTokens.MakeStretch("SheenClip", slot, 12f, 12f, 12f, 12f);
                clipRt.gameObject.AddComponent<RectMask2D>();
                var shRt = UiTokens.MakeRect("FoilSheen", clipRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                    new Vector2(isSingleLarge ? 118f : 62f, isSingleLarge ? 560f : 310f));
                shRt.localRotation = Quaternion.Euler(0f, 0f, -24f);
                var shImg = UiTokens.AddImage(shRt, ArtLib.CircleSoft, new Color(hiCol.r, hiCol.g, hiCol.b, 0.32f), false, Image.Type.Simple);
                shImg.material = ArtLib.OpticalGlowMat;
                ticker.Sheens.Add((shRt, def.Rarity >= Rarity.Mythic ? 1.15f : 0.85f, isSingleLarge ? 250f : 140f));
            }

            // 左上角 NEW / +10碎片 醒目胶囊
            var badgeW = isSingleLarge ? 132f : 96f;
            var badgeH = isSingleLarge ? 46f : 36f;
            var badgeRt = UiTokens.MakeRect("TagBadge", slot, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(isSingleLarge ? 22f : 12f, isSingleLarge ? -22f : -12f), new Vector2(badgeW, badgeH));
            badgeRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(badgeRt, ArtLib.RoundedBox, rec.IsNew ? ArtLib.Hex("E84828") : new Color(0.12f, 0.14f, 0.20f, 0.88f));
            UiTokens.AddText(badgeRt, rec.IsNew ? "NEW" : $"+{rec.GainShards}碎", isSingleLarge ? 28 : 26,
                rec.IsNew ? ArtLib.Hex("FFF6C8") : ArtLib.Hex("B8EEFF"), TextAnchor.MiddleCenter, true, true);

            // 底部深墨铭牌（品阶 + 名称；单抽大卡另带绝技简述）
            float footH = isSingleLarge ? 118f : 70f;
            var footRt = UiTokens.MakeRect("CardFoot", slot, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, isSingleLarge ? 18f : 10f), new Vector2(isSingleLarge ? -32f : -16f, footH));
            footRt.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(footRt, ArtLib.RoundedBox, new Color(0.05f, 0.06f, 0.10f, 0.84f));

            if (isSingleLarge)
            {
                UiTokens.AddText(UiTokens.MakeRect("CName", footRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(332f, 48f)),
                    $"{SimBalance.RarityNames[rIdx]} · {def.Name}", 34, hiCol, TextAnchor.MiddleCenter, true, true);
                UiTokens.AddText(UiTokens.MakeRect("CSkill", footRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(332f, 42f)),
                    $"{def.SkillName} · {def.SkillDesc}", 26, ArtLib.Hex("F2EAD8"), TextAnchor.MiddleCenter, true, true);
            }
            else
            {
                UiTokens.AddText(UiTokens.MakeRect("CTier", footRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(168f, 32f)),
                    SimBalance.RarityNames[rIdx], 26, hiCol, TextAnchor.MiddleCenter, true, true);
                UiTokens.AddText(UiTokens.MakeRect("CName", footRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(168f, 34f)),
                    def.Name, 26, Color.white, TextAnchor.MiddleCenter, true, true);
            }
        }

        static Vector2[] ComputeCardPositions(int count)
        {
            var res = new Vector2[count];
            if (count == 1)
            {
                res[0] = new Vector2(0f, 22f);
                return res;
            }
            // 2×5 居中疏朗阵位（每卡 188×256，水平步距 200px 占宽 988px，垂直步距 284px，零挤边零遮底栏！）
            for (int i = 0; i < count; i++)
            {
                int col = i % 5;
                int row = i / 5;
                float x = -400f + col * 200f;
                float y = 164f - row * 288f;
                res[i] = new Vector2(x, y);
            }
            return res;
        }

        static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }
    }
}
