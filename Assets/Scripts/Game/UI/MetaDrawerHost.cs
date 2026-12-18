using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 商业顶级全系统局外 UI 宿主（严格对标视频 1 & 2 顶级商业标准 × 东方水墨武侠灵魂 × 全 IAA 无版号合规）：
    /// - 全高沉浸殿堂壳（停靠在底部 158px 6+1 导航栏之上）：武学殿 / 剑灵阁 / 妖窟灵脉 / 宗门庭院 / 江湖坊市；
    /// - 居中撕边羊皮纸弹窗壳：八卦炼魂炉 / 自动战斗设置 / 境界渡劫；
    /// - 二级叠加弹窗壳（SubModal）：技能符文详情 / 总属性面板 / 流派预设 / 十连刻印爆发 / 宗门建筑详情；
    /// - 拆分为 5 个清晰 partial 文件（Core / Martial / Spirit / DungeonCavern / SectShop），高内聚易维护。
    /// </summary>
    public sealed partial class MetaDrawerHost : MonoBehaviour
    {
        GameSession _session;
        PageRouter _router;
        Action _onChanged;

        // 1. 居中撕边羊皮纸弹窗（八卦炼魂炉 / 自动设置 / 境界渡劫）
        GameObject _modalDimRoot;
        RectTransform _modalCard;
        Text _txtModalTitle;
        RectTransform _modalBody;

        // 2. 全高沉浸殿堂壳（武学殿 / 剑灵阁 / 妖窟灵脉 / 宗门庭院 / 江湖坊市）
        RectTransform _fullPanel;
        Image _imgFullBg;
        RectTransform _fullTopBar;
        Text _txtFullTitle;
        Image _imgFullResIcon;
        Text _txtFullRes;
        RectTransform _fullBody;
        RectTransform _fullSubTabs;

        // 3. 二级叠加羊皮纸弹窗（技能符文详情 / 刻印十连结果 / 宗门建筑功能 / 总属性 / 流派预设）
        GameObject _subModalDim;
        RectTransform _subModalCard;
        Text _txtSubModalTitle;
        RectTransform _subModalBody;

        // 4. 离线聚灵阵弹窗 & 首次入场自然迎新体验卡
        GameObject _offlineModal;
        Text _txtOfflineBody;
        GameObject _welcomeDim;
        Text _txtWelcomeTitle;
        Text _txtWelcomeBody;
        Text _txtWelcomeTip;
        GuideTopic _activeWelcomeTopic;
        GameObject _modalHelpBtn;
        bool _suppressWelcomeOnTick;

        float _refreshTimer;
        DrawerKind _prevDrawerKind = DrawerKind.None;
        // 世界之树原地无闪烁倒计时句柄（避免 0.75s 毁按钮丢点击或视觉闪烁）
        Text _wtTimeTxt;
        Image _wtDustFill;
        Text _wtDustTxt;
        int _wtRenderedLv = -1;
        bool _wtRenderedInCd;

        // 各系统子页签与交互状态
        int _martialTab = 0;         // 0神技装配(4列纯净图标网格+底部效果/获取详情卡) 1流派心法(含经脉/属性/方案) 2藏经阁(15招秘籍参悟)
        int _selectedSkillSlotIdx = 0; // 神技装配页当前选中待替换的战斗槽位 (0..4)
        int _selectedHeroSkillId = 0;  // 神技装配页当前选中查看效果与获取途径的神技 (0..14)
        bool _pendingMartialBlessingModal = false; // 主线引导分配赐福点时进武学殿直弹经脉赐福窗
        int _viewingSpecIndex = -1;  // 心法页当前预览查看的流派 (0狂刃/1墨风/2霸体，与真正启用的 ActiveSpecIndex 彻底分离！)
        int _selectedTalentLocalIdx = 0; // 当前选中查看详情的心法节点 (0..11)
        string _martialFeedbackMsg = ""; // 武学殿全页签零静默交互反馈横幅
        int _lastEngravingLevelsGained;
        int _lastEngravingPowerDelta;
        List<SkillTomeDrop> _lastSkillTomeDrops;
        public Action<int, int, int> OnRequestLiveSkillTrial; // (skillBookId, runeIdx, returnMartialTab) 触发实机试招！
        int _spiritTab = 0;          // 0上阵 1培养 2招募 3图鉴
        int _selectedSpiritId = 0;
        int _dungeonTab = 0;         // 0秘境副本 1灵脉探矿 2灵晶打磨 3灵阵共鸣
        int _selectedCrystalSlot = 0;
        int _shopTab = 0;            // 0每日福利 1每日特惠 2铜钱灵玉坊 3侠客特权
        int _arenaTab = 0;           // 0演武排行 1荣誉宝阁
        int _pendingSectLandmarkModal = -1; // 主线/每日活跃直达宗门签到等子殿弹窗（打开宗门后 1 步直弹！）
        string _signInNotice = "";
        bool _realmRenderedCanBreak;
        string _spiritNotice = "";
        string _dungeonFeedbackMsg = "";
        string _cavernNotice = "";
        string _arenaNotice = "";
        readonly int[] _pendingBless = new int[8];
        List<EngravingDrop> _lastEngravingDrops;
        List<int> _lastSpiritPulls;
        SpiritGachaCeremonyView _gachaCeremony;
        int _featuredMythicIdx = 7; // 7=太古剑魂, 6=幽冥玄凤
        Material _altarFeaturedMat;

        public bool IsCeremonyActive => _gachaCeremony != null && _gachaCeremony.IsShowing;
        public bool IsSubModalOpen => _subModalDim != null && _subModalDim.activeSelf;

        public void Init(GameSession session, PageRouter router, RectTransform uiRoot, Action onChanged)
        {
            _session = session;
            _router = router;
            _onChanged = onChanged;

            BuildFullShell(uiRoot);
            BuildModalShell(uiRoot);
            BuildSubModalShell(uiRoot);
            BuildOfflineModal(uiRoot);
            BuildFirstEntryWelcomeOverlay(uiRoot);
            PrewarmDrawerAssets();
            _gachaCeremony = SpiritGachaCeremonyView.Create(
                uiRoot,
                _session,
                tenPull => ExecuteSpiritSummonWithCeremony(tenPull),
                bestId =>
                {
                    if (bestId >= 0) _selectedSpiritId = bestId;
                    _onChanged?.Invoke();
                    if (_router != null && _router.CurrentDrawer == DrawerKind.Spirit)
                        RebuildContent(DrawerKind.Spirit);
                });

            _router.OnDrawerChanged += HandleDrawerChanged;
            ShadowForge.Platform.Gm.Changed += HandleGmChanged;

            PortraitViewport.SafeAreaChanged += ApplySafeAreaLayout;
            ApplySafeAreaLayout();
            if (_session.PendingOfflineReward != null && _session.PendingOfflineReward.HasReward)
                ShowOfflineModal();
        }

        void OnDestroy()
        {
            DisposeSettingsNativeOverlay();
            if (_altarFeaturedMat != null) { Destroy(_altarFeaturedMat); _altarFeaturedMat = null; }
            ShadowForge.Platform.Gm.Changed -= HandleGmChanged;
            PortraitViewport.SafeAreaChanged -= ApplySafeAreaLayout;
            if (_router != null) _router.OnDrawerChanged -= HandleDrawerChanged;
        }

        /// <summary>启动加载期一次性预热武学/弹窗高频贴图与动态字库图集，彻底消灭首次打开武学殿 66ms 同步解码/字图重建卡顿！</summary>
        static void PrewarmDrawerAssets()
        {
            for (int i = 0; i < 16; i++) UiTokens.UiSprite($"talent_ic_{i}");
            UiTokens.UiSprite("ui_talent_hex_on");
            UiTokens.UiSprite("ui_talent_hex_off");
            UiTokens.UiSprite("ui_round_stats_btn");
            UiTokens.UiSprite("ui_round_preset_btn");
            UiTokens.UiSprite("ui_parchment_panel");
            UiTokens.UiSprite("ui_parchment_card");
            UiTokens.UiSprite("ui_btn_gold");
            UiTokens.UiSprite("ui_btn_jade");
            UiTokens.UiSprite("ui_btn_crimson");
            UiTokens.UiSprite("ui_btn_stone");
            UiTokens.UiSprite("ui_skill_socket");
            for (int c = 1; c <= 5; c++) UiTokens.UiSprite($"ic_crystal_{c}");

            var sb = new System.Text.StringBuilder(256);
            sb.Append("武学殿流派心法技能符文经脉赐福槽位强化总属性方案生效中预览核心高阶终极秘传一重根基二重淬炼三重觉醒四重宗师主修另两系永久常驻");
            for (int i = 0; i < SkillAndTalentConfig.SpecNames.Length; i++)
            {
                sb.Append(SkillAndTalentConfig.SpecNames[i]);
                sb.Append(SkillAndTalentConfig.SpecMechanicTitles[i]);
                sb.Append(SkillAndTalentConfig.SpecMechanicDescs[i]);
                sb.Append(SkillAndTalentConfig.SpecCounterTags[i]);
            }
            for (int i = 0; i < SkillAndTalentConfig.TalentNodes.Length; i++)
                sb.Append(SkillAndTalentConfig.TalentNodes[i].Name);
            string warmChars = sb.ToString();
            float sf = Mathf.Max(0.35f, Screen.width / 1080f);
            int[] designSizes = { 24, 26, 28, 30, 32, 36, 40 };
            for (int i = 0; i < designSizes.Length; i++)
            {
                int scaledPx = Mathf.Clamp(Mathf.RoundToInt(designSizes[i] * sf), 10, 64);
                ArtLib.FontHeavy?.RequestCharactersInTexture(warmChars, scaledPx);
                ArtLib.FontBold?.RequestCharactersInTexture(warmChars, scaledPx);
                ArtLib.FontHeavy?.RequestCharactersInTexture(warmChars, designSizes[i]);
                ArtLib.FontBold?.RequestCharactersInTexture(warmChars, designSizes[i]);
            }
        }

        void ApplySafeAreaLayout()
        {
            float topSafe = PortraitViewport.TopSafeDesignPx;
            float botSafe = PortraitViewport.BottomSafeDesignPx;
            float topBarY = -Mathf.Max(84f, topSafe + 12f);
            if (_fullPanel != null)
                _fullPanel.offsetMin = new Vector2(0f, 172f + botSafe);
            if (_fullTopBar != null)
                _fullTopBar.anchoredPosition = new Vector2(0f, topBarY);
            if (_fullBody != null)
                _fullBody.offsetMax = new Vector2(-18f, -(Mathf.Abs(topBarY) + 70f));
        }

        // ==================== 自动化截图检视专用钩子 ====================

#if STUDIO_TEST_HARNESS
        internal int AuditMartialTab => _martialTab;
        internal RectTransform AuditFullBody => _fullBody;
        internal RectTransform AuditFullSubTabs => _fullSubTabs;
        internal GameObject AuditSubModalDim => _subModalDim;
        internal void AuditOpenTotalStatsModal() => OpenTotalStatsModal();
        internal void AuditOpenBuildPresetModal() => OpenBuildPresetModal();
        internal void AuditOpenRuneEngravingModal() => OpenRuneEngravingModal();
        internal void AuditOpenEngravingResultModal(List<EngravingDrop> drops, int lvGain, int pwDelta)
        {
            _lastEngravingDrops = drops;
            _lastEngravingLevelsGained = lvGain;
            _lastEngravingPowerDelta = pwDelta;
            OpenEngravingResultModal(drops, lvGain, pwDelta);
        }
        internal void AuditPreviewSpec(int specIdx)
        {
            _viewingSpecIndex = Mathf.Clamp(specIdx, 0, 2);
            _selectedTalentLocalIdx = 0;
            _martialFeedbackMsg = "";
            RebuildContent(DrawerKind.Martial);
        }
        internal void AuditStageBlessingPreview(int statIdx, int pts)
        {
            if (statIdx >= 0 && statIdx < 8) _pendingBless[statIdx] = Math.Max(0, pts);
            OpenMeridianBlessingModal();
        }
        internal void AuditOpenEquippedSlotInspect(EquipSlot slot) => OpenEquippedSlotInspect(slot);
        internal void AuditOpenChronicleModal() => OpenChronicleLogModal();
        internal void AuditOpenCurrencyGuideModal(CurrencyType cur) => OpenCurrencyGuideModal(cur);
        internal void AuditOpenGachaResultSummary(List<GameSession.SpiritPullRecord> pulls) => _gachaCeremony?.AuditShowResultSummary(pulls);
        internal void AuditOpenGachaSpotlight(int spiritId, bool isNew) => _gachaCeremony?.AuditShowSpotlight(spiritId, isNew);
        internal void AuditCloseGachaCeremony() => _gachaCeremony?.Hide();
        internal void AuditSelectSpirit(int spiritId) => _selectedSpiritId = Mathf.Clamp(spiritId, 0, SkillAndTalentConfig.Spirits.Length - 1);
        internal void AuditOpenInkEncounterModal() => OpenInkEncounterModal();
        internal void AuditSetShopPrivilegeSubTab(int sub) { _shopPrivilegeSubTab = Mathf.Clamp(sub, 0, 1); RebuildContent(DrawerKind.Shop); }
        internal void AuditSetLeaderboardSubTab(int sub) { _leaderboardSubTab = Mathf.Clamp(sub, 0, 2); RebuildContent(DrawerKind.Arena); }
#endif

        public void SetInspectState(DrawerKind kind, int subTab, bool openSubOverlay = false)
        {
            if (kind == DrawerKind.Martial)
            {
                _martialTab = Mathf.Clamp(subTab, 0, 2);
                _viewingSpecIndex = _session != null ? Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2) : 0;
                _martialFeedbackMsg = "";
                ClearPendingBless();
            }
            else if (kind == DrawerKind.Spirit) _spiritTab = subTab;
            else if (kind == DrawerKind.Dungeon) _dungeonTab = subTab;
            else if (kind == DrawerKind.Shop) _shopTab = subTab;
            else if (kind == DrawerKind.Arena) _arenaTab = subTab;

            HideSubModal();
            _gachaCeremony?.Hide();
            if (_welcomeDim != null) _welcomeDim.SetActive(false);
            _suppressWelcomeOnTick = true;
            bool alreadyOpen = _router.CurrentDrawer == kind;
            _router.OpenDrawer(kind);
            if (alreadyOpen)
                RebuildContent(kind);
            _suppressWelcomeOnTick = false;

            if (openSubOverlay)
            {
                if (kind == DrawerKind.Martial && subTab == 0)
                    OpenHeroSkillDetailModal(0);
                else if (kind == DrawerKind.Martial && subTab == 1)
                    OpenMeridianBlessingModal();
                else if (kind == DrawerKind.Martial && subTab == 2)
                    OpenRuneEngravingModal();
                else if (kind == DrawerKind.Sect)
                    OpenSectLandmarkModal(subTab);
                else if (kind == DrawerKind.None && subTab == 1)
                    OpenEquippedSlotInspect(EquipSlot.Weapon);
                else if (kind == DrawerKind.None && subTab == 2)
                    OpenChronicleLogModal();
                else if (kind == DrawerKind.None && subTab == 3)
                    OpenSettingsModal();
            }
        }

        // ==================== 壳体构建 ====================

        void BuildFullShell(RectTransform uiRoot)
        {
            // 全高停靠在底部 172px 6+1 导航栏正上方，确保主导航永驻可切换！
            _fullPanel = UiTokens.MakeStretch("FullSystemPanel", uiRoot, 0f, 172f, 0f, 0f);
            _imgFullBg = UiTokens.AddImage(_fullPanel, UiTokens.UiSprite("ui_talent_bg"), Color.white, true, Image.Type.Simple);

            // 顶部安全区标题与资源栏（下移避开状态栏与右上微信胶囊）
            _fullTopBar = UiTokens.MakeRect("FullTopBar", _fullPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -84f), new Vector2(0f, 66f));
            _fullTopBar.pivot = new Vector2(0.5f, 1f);

            var titleBg = UiTokens.MakeRect("TitleRibbon", _fullTopBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(364f, 64f));
            titleBg.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(titleBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.09f, 0.06f, 0.92f));
            _txtFullTitle = UiTokens.AddText(
                UiTokens.MakeRect("T", titleBg, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(16f, 0f), new Vector2(-24f, 54f)),
                "系统殿堂", 32, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleLeft, true, true);
            _txtFullTitle.rectTransform.pivot = new Vector2(0f, 0.5f);

            var resBg = UiTokens.MakeRect("ResRibbon", _fullTopBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(382f, 0f), new Vector2(512f, 58f));
            resBg.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(resBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.09f, 0.06f, 0.86f));
            _imgFullResIcon = UiTokens.AddIcon(resBg, "Ic", UiTokens.UiSprite("ic_jade"), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(36f, 36f));
            _txtFullRes = UiTokens.AddText(
                UiTokens.MakeRect("Val", resBg, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(54f, 0f), new Vector2(-62f, 44f)),
                "", 26, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleLeft, true, true);
            _txtFullRes.rectTransform.pivot = new Vector2(0f, 0.5f);

            // 按需探索「?」详情钮（默认清爽零干扰，玩家想深入看规则与数值时随时点开！）
            var fullHelpRt = UiTokens.MakeRect("FullHelpBtn", _fullTopBar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-120f, 0f), new Vector2(60f, 60f));
            UiTokens.AddImage(fullHelpRt, UiTokens.UiSprite("ui_btn_stone"), new Color(0.95f, 0.90f, 0.80f, 0.95f), true);
            UiTokens.AddText(fullHelpRt, "?", 32, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
            fullHelpRt.gameObject.AddComponent<UiPressScale>();
            fullHelpRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                OpenCurrentGuideDetailModal();
            });

            UiTokens.MakeCloseSeal(_fullTopBar, new Vector2(1f, 0.5f), new Vector2(-46f, 0f), 64f, () =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                HideSubModal();
                _router.CloseDrawer();
            });

            _fullBody = UiTokens.MakeStretch("FullBody", _fullPanel, 18f, 102f, 18f, 152f);

            // 底部六角切角子页签栏（加高至 84px，27px 大号粗体，拇指舒适直触！）
            _fullSubTabs = UiTokens.MakeRect("FullSubTabs", _fullPanel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(0f, 84f));
            _fullSubTabs.pivot = new Vector2(0.5f, 0f);

            _fullPanel.gameObject.SetActive(false);
        }

        void BuildModalShell(RectTransform uiRoot)
        {
            var dim = UiTokens.MakeStretch("CenterModalDim", uiRoot);
            UiTokens.AddImage(dim, ArtLib.WhiteRect, new Color(0.05f, 0.03f, 0.02f, 0.64f), true);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.4f);
                _router.CloseDrawer();
            });
            _modalDimRoot = dim.gameObject;

            _modalCard = UiTokens.MakeRect("ParchmentModal", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 42f), new Vector2(956f, 1120f));
            UiTokens.AddImage(_modalCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var header = UiTokens.MakeRect("WoodHeader", _modalCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 90f));
            header.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(header, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtModalTitle = UiTokens.AddText(header, "世界之树", 42, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            var modalHelpRt = UiTokens.MakeRect("ModalHelpBtn", _modalCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-112f, -22f), new Vector2(58f, 58f));
            UiTokens.AddImage(modalHelpRt, UiTokens.UiSprite("ui_btn_stone"), new Color(0.95f, 0.90f, 0.80f, 0.95f), true);
            UiTokens.AddText(modalHelpRt, "?", 32, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
            modalHelpRt.gameObject.AddComponent<UiPressScale>();
            modalHelpRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                OpenCurrentGuideDetailModal();
            });
            _modalHelpBtn = modalHelpRt.gameObject;

            UiTokens.MakeCloseSeal(_modalCard, new Vector2(1f, 1f), new Vector2(-20f, -20f), 78f, () =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                _router.CloseDrawer();
            });

            _modalBody = UiTokens.MakeStretch("ModalBody", _modalCard, 30f, 26f, 30f, 106f);
            _modalDimRoot.SetActive(false);
        }

        void BuildSubModalShell(RectTransform uiRoot)
        {
            var dim = UiTokens.MakeStretch("SubModalDim", uiRoot);
            UiTokens.AddImage(dim, ArtLib.WhiteRect, new Color(0.04f, 0.02f, 0.02f, 0.72f), true);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.4f);
                HideSubModal();
            });
            _subModalDim = dim.gameObject;

            _subModalCard = UiTokens.MakeRect("SubParchmentCard", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(944f, 1100f));
            UiTokens.AddImage(_subModalCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var header = UiTokens.MakeRect("WoodHeader", _subModalCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 88f));
            header.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(header, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtSubModalTitle = UiTokens.AddText(header, "详情", 38, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            UiTokens.MakeCloseSeal(_subModalCard, new Vector2(1f, 1f), new Vector2(-20f, -20f), 76f, () =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                HideSubModal();
            });

            _subModalBody = UiTokens.MakeStretch("SubBody", _subModalCard, 28f, 24f, 28f, 104f);
            _subModalDim.SetActive(false);
        }

        void ShowSubModal(string title, float width, float height, Action<RectTransform> buildBody)
        {
            SetSettingsNativeOverlayVisible(false);
            _subModalCard.sizeDelta = new Vector2(width, height);
            _txtSubModalTitle.text = title;
            ClearChildren(_subModalBody);
            buildBody?.Invoke(_subModalBody);
            _subModalDim.SetActive(true);
            _subModalDim.transform.SetAsLastSibling();
        }

        public void HideSubModal()
        {
            SetSettingsNativeOverlayVisible(false);
            if (_subModalDim != null) _subModalDim.SetActive(false);
        }

        void BuildOfflineModal(RectTransform uiRoot)
        {
            var dim = UiTokens.MakeStretch("OfflineModal", uiRoot);
            UiTokens.AddImage(dim, ArtLib.WhiteRect, new Color(0.05f, 0.03f, 0.02f, 0.68f), true);
            _offlineModal = dim.gameObject;

            var card = UiTokens.MakeRect("Card", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940f, 610f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var header = UiTokens.MakeRect("WoodHeader", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 90f));
            header.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(header, UiTokens.UiSprite("ui_wood_header"), Color.white);
            UiTokens.AddText(header, "宗门聚灵阵 · 离线收益", 38, ArtLib.Hex("FFF4CF"), TextAnchor.MiddleCenter, true, true);

            _txtOfflineBody = UiTokens.AddText(
                UiTokens.MakeRect("Body", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(840f, 260f)),
                "", 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
            _txtOfflineBody.lineSpacing = 1.35f;

            UiTokens.MakeComicButton(card, "Claim1x", new Vector2(0.5f, 0f), new Vector2(-198f, 64f), new Vector2(360f, 94f),
                "普通领取", UiBtnStyle.Jade, 34, () =>
                {
                    ProceduralSfx.I?.Play("loot", 0.7f);
                    _session.ClaimOfflineReward(false);
                    HideOfflineModal();
                });

            UiTokens.MakeComicButton(card, "Claim2x", new Vector2(0.5f, 0f), new Vector2(198f, 64f), new Vector2(376f, 94f),
                "▶ 双倍领取", UiBtnStyle.Gold, 36, () =>
                {
                    RewardGate.RequestReward("offline_double", () =>
                    {
                        _session.RecordAdWatched("offline_double");
                        _session.ClaimOfflineReward(true);
                        ProceduralSfx.I?.Play("levelup", 0.8f);
                        HideOfflineModal();
                    });
                });

            _offlineModal.SetActive(false);
        }

        void BuildFirstEntryWelcomeOverlay(RectTransform uiRoot)
        {
            var dim = UiTokens.MakeStretch("FirstEntryWelcomeDim", uiRoot);
            UiTokens.AddImage(dim, ArtLib.WhiteRect, new Color(0.05f, 0.03f, 0.02f, 0.56f), true);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(DismissFirstEntryWelcome);
            _welcomeDim = dim.gameObject;

            var card = UiTokens.MakeRect("WelcomeCard", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(936f, 540f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var hdr = UiTokens.MakeRect("Hdr", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 88f));
            hdr.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtWelcomeTitle = UiTokens.AddText(hdr, "首次初识 · 玩法说明", 38, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            UiTokens.AddIcon(card, "MasterAv", ArtLib.Load("Icons/hero_avatar") ?? ArtLib.CircleSoft,
                new Vector2(0f, 1f), new Vector2(36f, -116f), new Vector2(128f, 128f));

            var bodyRt = UiTokens.MakeRect("Pitch", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(184f, -112f), new Vector2(-216f, 152f));
            bodyRt.pivot = new Vector2(0f, 1f);
            _txtWelcomeBody = UiTokens.AddText(bodyRt, "", 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            _txtWelcomeBody.lineSpacing = 1.26f;

            var tipBox = UiTokens.MakeRect("TipBox", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 142f), new Vector2(856f, 82f));
            UiTokens.AddImage(tipBox, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FAF0D7"));
            _txtWelcomeTip = UiTokens.AddText(UiTokens.MakeStretch("T", tipBox, 20f, 6f, 20f, 6f),
                "", 26, ArtLib.Hex("145C2B"), TextAnchor.MiddleCenter, false, true);

            UiTokens.MakeComicButton(card, "WelcomeOkBtn", new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(400f, 92f),
                "立 即 体 验", UiBtnStyle.Gold, 36, DismissFirstEntryWelcome);

            _welcomeDim.SetActive(false);
        }

        void DismissFirstEntryWelcome()
        {
            if (_welcomeDim != null) _welcomeDim.SetActive(false);
            _session?.MarkGuideSeen(_activeWelcomeTopic);
            ProceduralSfx.I?.Play("click", 0.5f);
        }

        bool TryResolveGuideTopic(DrawerKind kind, out GuideTopic topic)
        {
            switch (kind)
            {
                case DrawerKind.WorldTree: topic = GuideTopic.WorldTree; return true;
                case DrawerKind.AutoSettings: topic = GuideTopic.AutoSettings; return true;
                case DrawerKind.Realm: topic = GuideTopic.Realm; return true;
                case DrawerKind.Martial:
                    topic = _martialTab switch
                    {
                        0 => GuideTopic.MartialRunes,
                        1 => GuideTopic.MartialTalent,
                        _ => GuideTopic.MartialEngraving
                    };
                    return true;
                case DrawerKind.SlotEnhance:
                    topic = GuideTopic.MartialEnhance;
                    return true;
                case DrawerKind.Spirit: topic = GuideTopic.Spirit; return true;
                case DrawerKind.Dungeon: topic = _dungeonTab == 0 ? GuideTopic.Dungeon : GuideTopic.Cavern; return true;
                case DrawerKind.Sect: topic = GuideTopic.Sect; return true;
                case DrawerKind.Shop: topic = GuideTopic.Shop; return true;
                case DrawerKind.Arena: topic = GuideTopic.Arena; return true;
                default: topic = GuideTopic.WorldTree; return false;
            }
        }

        void MaybeShowFirstEntryWelcome(DrawerKind kind)
        {
            if (_suppressWelcomeOnTick) return;
            // 摒弃进入每个界面就弹全屏黑罩说教的保姆模式：以图形化 UI 与按需「?」简明江湖要点替代！
            if (_session != null && TryResolveGuideTopic(kind, out var topic))
                _session.MarkGuideSeen(topic);
        }

        void OpenCurrentGuideDetailModal()
        {
            if (_router == null || !TryResolveGuideTopic(_router.CurrentDrawer, out var topic)) return;
            GameSession.GetGuideOnboardingInfo(topic, out string headline, out string pitch, out string actionTip, out string detail);
            ShowSubModal($"{headline} · 要诀", 900f, 620f, body =>
            {
                var card = UiTokens.MakeRect("DetailCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(828f, 356f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddText(UiTokens.MakeStretch("T", card, 28f, 20f, 28f, 20f),
                    $"{pitch}\n\n{detail}",
                    28, UiTokens.TextDark, TextAnchor.UpperLeft, false, true).lineSpacing = 1.32f;

                UiTokens.MakeComicButton(body, "CloseDetailBtn", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(340f, 90f),
                    "知 道 了", UiBtnStyle.Gold, 36, HideSubModal);
            });
        }

        /// <summary>点击顶部红晶 / 铜钱 / 魂晶资源胶囊弹出的图形化「用途 + 获取途径 + 一键前往」引导卡。</summary>
        public void OpenCurrencyGuideModal(CurrencyType cur)
        {
            if (_session == null) return;
            string name, iconKey, useTag;
            (string title, string sub, string icon, FeatureId? reqFeat, DrawerKind targetDrawer, int subTab)[] sources;
            if (cur == CurrencyType.ArcaneDust)
            {
                name = "红晶"; iconKey = "ic_dust"; useTag = "升阶世界之树 · 装备词缀洗炼";
                sources = new (string, string, string, FeatureId?, DrawerKind, int)[]
                {
                    ("分解多余装备", "战中自动或对比页化红晶", "badge_worldtree", null, DrawerKind.None, 0),
                    ("红晶矿洞", "妖窟秘境打矿/扫荡海量产红晶", "nav_dungeon", FeatureId.Dungeon, DrawerKind.Dungeon, 0),
                    ("宗门聚灵阵", "离线闭关按时产出红晶", "nav_sect", FeatureId.SectHall, DrawerKind.Sect, 0),
                };
            }
            else if (cur == CurrencyType.Gold)
            {
                name = "铜钱"; iconKey = "ic_gold"; useTag = "装备槽强化 · 坊市购材 · 剑灵升级";
                sources = new (string, string, string, FeatureId?, DrawerKind, int)[]
                {
                    ("斩妖挂机", "击败妖魔与首领持续掉落", "ic_power_swords", null, DrawerKind.None, 0),
                    ("红晶矿洞", "妖窟秘境打矿/扫荡海量产铜钱", "nav_dungeon", FeatureId.Dungeon, DrawerKind.Dungeon, 0),
                    ("宗门聚灵阵", "离线收益按当前关卡累计", "nav_sect", FeatureId.SectHall, DrawerKind.Sect, 0),
                };
            }
            else
            {
                name = "魂晶"; iconKey = "ic_soul"; useTag = "主线放技能消耗 · 掉落与经验翻倍（首领/秘境免费）";
                sources = new (string, string, string, FeatureId?, DrawerKind, int)[]
                {
                    ("免费补充魂晶", "看视频每次领+100（日限3次）", "ic_soul", null, DrawerKind.SoulAltar, 0),
                    ("击败关底妖王", "首领战放技免费 · 通关必得+50晶", "badge_boss", null, DrawerKind.BossPreview, 0),
                    ("江湖坊市换晶", "铜钱坊每日可换魂晶袋 ×30", "nav_shop", FeatureId.Shop, DrawerKind.Shop, 2),
                };
            }

            int owned = _session.GetCurrency(cur);
            string ownedDisplay = owned >= 10_000
                ? $"{UiTokens.FormatCompactNum(owned)} <size=26><color=#6D5B47>({owned:N0})</color></size>"
                : $"{owned:N0}";
            ShowSubModal($"{name} · 获取途径", 944f, 830f, body =>
            {
                // 顶部紧凑资源身份卡（大图标 + 名称持有量 + 一句话用途，零冗余说教）
                var head = UiTokens.MakeRect("CurHead", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(864f, 152f));
                UiTokens.AddImage(head, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF6DC"));
                var icBox = UiTokens.MakeRect("IcBox", head, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(108f, 108f));
                icBox.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[cur == CurrencyType.SoulStone ? 2 : (cur == CurrencyType.Gold ? 4 : 5)]);
                UiTokens.AddIcon(icBox, "Art", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                var infoRt = UiTokens.MakeRect("Info", head, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(150f, 0f), new Vector2(-172f, 122f));
                infoRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(infoRt, $"{name}   <color=#9E4808>{ownedDisplay}</color>\n<size=26><color=#5B4938>{useTag}</color></size>",
                    32, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.24f;

                // 3 条可直达的获取途径行
                for (int i = 0; i < sources.Length; i++)
                {
                    var src = sources[i];
                    bool unlocked = !src.reqFeat.HasValue || _session.IsFeatureUnlocked(src.reqFeat.Value);
                    string lockHint = "";
                    if (src.reqFeat.HasValue && !unlocked)
                        GameSession.GetFeatureDisplayInfo(src.reqFeat.Value, out _, out lockHint, out _);

                    var row = UiTokens.MakeRect($"Src_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f - i * 158f), new Vector2(864f, 144f));
                    UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                    UiTokens.AddIcon(row, "Ic", UiTokens.UiSprite(src.icon), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(82f, 82f));

                    var tRt = UiTokens.MakeRect("Txt", row, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(122f, 0f), new Vector2(-372f, 114f));
                    tRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(tRt, $"{src.title}\n<size=26><color=#624F3B>{src.sub}</color></size>",
                        29, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.20f;

                    string btnText = !unlocked ? lockHint : (src.targetDrawer == DrawerKind.None ? "去斩妖" : "前 往");
                    UiTokens.MakeComicButton(row, "GoBtn", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(214f, 82f),
                        btnText, unlocked ? (src.targetDrawer == DrawerKind.None ? UiBtnStyle.Jade : UiBtnStyle.Gold) : UiBtnStyle.Stone, unlocked ? 32 : 26, () =>
                        {
                            if (!unlocked) return;
                            ProceduralSfx.I?.Play("click", 0.55f);
                            HideSubModal();
                            if (src.targetDrawer == DrawerKind.None)
                            {
                                _router?.CloseDrawer();
                            }
                            else
                            {
                                if (src.targetDrawer == DrawerKind.Dungeon) _dungeonTab = src.subTab;
                                else if (src.targetDrawer == DrawerKind.Shop) _shopTab = src.subTab;
                                _router?.OpenDrawer(src.targetDrawer);
                            }
                        }, unlocked);
                }
            });
        }

        public void ShowOfflineModal()
        {
            var r = _session.PendingOfflineReward;
            if (r == null || !r.HasReward) return;
            long mins = r.ClampedSeconds / 60;
            _txtOfflineBody.text =
                $"侠客闭关离线 {mins / 60} 小时 {mins % 60} 分钟\n\n" +
                $"铜钱 +{UiTokens.FormatCompactNum(r.Gold)}    红晶 +{UiTokens.FormatCompactNum(r.ArcaneDust)}\n" +
                $"魂晶 +{UiTokens.FormatCompactNum(r.SoulStone)}    历练经验 +{UiTokens.FormatCompactNum(r.HeroExp)}";
            _router.HasBlockingModal = true;
            _offlineModal.SetActive(true);
        }

        void HideOfflineModal()
        {
            _offlineModal.SetActive(false);
            _router.HasBlockingModal = false;
            _onChanged?.Invoke();
        }

        public void TickDrawer(float dt)
        {
            if (_router.CurrentDrawer == DrawerKind.None) return;
            if (_subModalDim != null && _subModalDim.activeSelf) return; // 二级弹窗打开时不打断交互
            // 赐福待加点时不自动清空预览
            if (_router.CurrentDrawer == DrawerKind.Martial && _martialTab == 2 && SumPendingBless() > 0) return;

            // 世界之树原地丝滑跳秒刷新：仅更新倒计时与红晶进度条，绝不每 0.75s 销毁重建按钮导致丢点击或闪烁！
            if (_router.CurrentDrawer == DrawerKind.WorldTree || _router.CurrentDrawer == DrawerKind.Furnace)
            {
                _refreshTimer += dt;
                if (_refreshTimer >= 0.25f)
                {
                    _refreshTimer = 0f;
                    int curLv = _session.Profile.ForgeLevel;
                    long cd = _session.GetForgeCountdownLeftSec();
                    bool inCd = cd > 0;
                    if (curLv != _wtRenderedLv || inCd != _wtRenderedInCd)
                    {
                        _suppressWelcomeOnTick = true;
                        RebuildContent(DrawerKind.WorldTree);
                        _suppressWelcomeOnTick = false;
                    }
                    else
                    {
                        UpdateWorldTreeLiveMetrics(curLv, cd);
                    }
                }
                return;
            }

            // 全部全屏殿堂采用「原地更新顶栏数值」策略，严禁每 0.75s 销毁重建按钮导致宗门/坊市/武学/秘境/演武吞掉玩家点击！
            if (_router.CurrentDrawer == DrawerKind.Spirit
                || _router.CurrentDrawer == DrawerKind.Dungeon
                || _router.CurrentDrawer == DrawerKind.Sect
                || _router.CurrentDrawer == DrawerKind.Shop
                || _router.CurrentDrawer == DrawerKind.Martial
                || _router.CurrentDrawer == DrawerKind.Arena)
            {
                _refreshTimer += dt;
                if (_refreshTimer >= 0.45f)
                {
                    _refreshTimer = 0f;
                    UpdateFullDrawerLiveHeader(_router.CurrentDrawer);
                }
                return;
            }

            // 境界弹窗仅在“能否渡劫”状态变化时重绘，平时静默不销毁按钮；其余静态中心弹窗（自动战斗/首领预览/补充魂晶）绝不轮询重建！
            if (_router.CurrentDrawer == DrawerKind.Realm)
            {
                _refreshTimer += dt;
                if (_refreshTimer >= 0.55f)
                {
                    _refreshTimer = 0f;
                    bool canBreak = _session.CanRealmBreakthrough();
                    if (canBreak != _realmRenderedCanBreak)
                    {
                        _realmRenderedCanBreak = canBreak;
                        _suppressWelcomeOnTick = true;
                        RebuildContent(DrawerKind.Realm);
                        _suppressWelcomeOnTick = false;
                    }
                }
            }
        }

        void UpdateFullDrawerLiveHeader(DrawerKind kind)
        {
            if (_session == null || _txtFullRes == null) return;
            switch (kind)
            {
                case DrawerKind.Spirit:
                    UpdateSpiritLiveHeader();
                    break;
                case DrawerKind.Dungeon:
                    UpdateDungeonLiveHeader();
                    break;
                case DrawerKind.Sect:
                {
                    int codex = _session.Profile.UnlockedCodexKeys.Count;
                    float codexPct = Mathf.Min(50f, codex * 1.5f);
                    int bestiary = _session.UnlockedBestiaryCount;
                    float bestiaryPct = _session.GetBestiaryBonusPct() * 100f;
                    _txtFullRes.text = $"神兵 {codex}件(+{codexPct:0.#}%) · 妖魔 {bestiary}/18(+{bestiaryPct:0.#}%)";
                    break;
                }
                case DrawerKind.Shop:
                {
                    int jade = _session.GetCurrency(CurrencyType.Jade);
                    int gold = _session.GetCurrency(CurrencyType.Gold);
                    _txtFullRes.text = $"灵玉 {UiTokens.FormatCompactNum(jade)}  |  铜钱 {UiTokens.FormatCompactNum(gold)}  |  观影 {_session.Profile.TotalAdWatches}次";
                    break;
                }
                case DrawerKind.Martial:
                {
                    int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
                    int jade = _session.GetCurrency(CurrencyType.Jade);
                    _txtFullRes.text = _martialTab == 2
                        ? $"残卷 {UiTokens.FormatCompactNum(scrolls)}  |  灵玉 {UiTokens.FormatCompactNum(jade)}  |  免费参悟 {_session.Profile.DailyFreeEngravingLeft}"
                        : $"已习得 {_session.GetOwnedHeroSkillCount()}/{SkillAndTalentConfig.TotalHeroSkills} 招  |  残卷 {UiTokens.FormatCompactNum(scrolls)}  |  赐福点 {_session.GetFreeBlessingPoints()}";
                    break;
                }
                case DrawerKind.SlotEnhance:
                {
                    int gold = _session.GetCurrency(CurrencyType.Gold);
                    int stones = _session.GetCurrency(CurrencyType.EnhanceStone);
                    _txtFullRes.text = $"铜钱 {UiTokens.FormatCompactNum(gold)}  |  强化精铁 {UiTokens.FormatCompactNum(stones)}  |  100% 换装继承";
                    break;
                }
                case DrawerKind.Wings:
                {
                    GameSession.CalcTotalWingAndCosmeticBonuses(_session.Profile, out float wa, out float wh, out _, out _, out _, out _);
                    int ownedCnt = _session.GetOwnedWingCount() + (_session.IsLimitedCosmeticOwned(0) ? 1 : 0);
                    _txtFullRes.text = $"已收 {ownedCnt}/4  |  全局攻 +{wa * 100f:0}%  血 +{wh * 100f:0}%";
                    break;
                }
                case DrawerKind.Arena:
                {
                    var p = _session.Profile;
                    _txtFullRes.text = $"排名 第{p.ArenaRank}名  |  荣誉 {p.ArenaHonor}  |  挑战次数 {p.DailyDungeonLeft[3]}";
                    break;
                }
            }
        }

        static bool IsCenterModal(DrawerKind kind) =>
            kind == DrawerKind.Furnace || kind == DrawerKind.WorldTree || kind == DrawerKind.AutoSettings
            || kind == DrawerKind.Realm || kind == DrawerKind.BossPreview || kind == DrawerKind.SoulAltar;

        void HandleDrawerChanged(DrawerKind kind)
        {
            if (_prevDrawerKind == DrawerKind.Martial && kind != DrawerKind.Martial)
                _session?.MarkMartialVisited();
            if (kind == DrawerKind.AutoSettings)
                _session?.MarkAutoSettingsVisited();
            _prevDrawerKind = kind;

            HideSubModal();
            _gachaCeremony?.Hide();
            if (_welcomeDim != null) _welcomeDim.SetActive(false);
            _modalDimRoot.SetActive(false);
            _fullPanel.gameObject.SetActive(false);

            if (kind == DrawerKind.None) return;

            if (kind == DrawerKind.Guild)
                kind = DrawerKind.Dungeon; // 兼容老入口：原假仙盟已移除，魔尊试炼并入妖窟秘境

            if (IsCenterModal(kind))
            {
                _modalDimRoot.SetActive(true);
                if (_modalHelpBtn != null) _modalHelpBtn.SetActive(kind != DrawerKind.BossPreview && kind != DrawerKind.SoulAltar);
            }
            else
                _fullPanel.gameObject.SetActive(true);

            RebuildContent(kind);
            MaybeShowFirstEntryWelcome(kind);

            if (kind == DrawerKind.Sect && _pendingSectLandmarkModal >= 0)
            {
                int modalIdx = _pendingSectLandmarkModal;
                _pendingSectLandmarkModal = -1;
                OpenSectLandmarkModal(modalIdx);
            }
            else
            {
                _pendingSectLandmarkModal = -1;
            }
            if (kind == DrawerKind.Martial && _pendingMartialBlessingModal)
            {
                _pendingMartialBlessingModal = false;
                OpenMeridianBlessingModal();
            }
            else
            {
                _pendingMartialBlessingModal = false;
            }
        }

        static void ClearChildren(RectTransform rt)
        {
            for (int i = rt.childCount - 1; i >= 0; i--)
            {
                var go = rt.GetChild(i).gameObject;
                go.SetActive(false);
                Destroy(go);
            }
        }

        void SetFullHeader(string title, string resIconKey, string resText, string bgSpriteKey, bool showSubTabs = true)
        {
            _txtFullTitle.text = title;
            _imgFullResIcon.sprite = UiTokens.UiSprite(resIconKey);
            _txtFullRes.text = resText;
            var bg = UiTokens.UiSprite(bgSpriteKey);
            if (bg != null) _imgFullBg.sprite = bg;
            _imgFullBg.color = Color.white;
            _fullSubTabs.gameObject.SetActive(showSubTabs);
            _fullBody.offsetMin = new Vector2(18f, showSubTabs ? 102f : 18f);
            ApplySafeAreaLayout();
        }

        void BuildBottomHexTabs(string[] labels, int activeIdx, Action<int> onPick, bool[] redDots = null)
        {
            ClearChildren(_fullSubTabs);
            int n = labels.Length;
            float gap = n >= 5 ? 10f : 16f;
            float totalW = 1024f;
            float w = (totalW - gap * (n - 1)) / n;
            float startX = -totalW * 0.5f + w * 0.5f;

            for (int i = 0; i < n; i++)
            {
                int idx = i;
                bool on = idx == activeIdx;
                var rt = UiTokens.MakeRect($"HexTab_{i}", _fullSubTabs, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(startX + i * (w + gap), 0f), new Vector2(w, 82f));
                UiTokens.AddImage(rt, UiTokens.UiSprite(on ? "ui_tab_hex_on" : "ui_tab_hex_off"), Color.white, true);
                UiTokens.AddText(rt, labels[i], n >= 5 ? 28 : 30, on ? UiTokens.TextDark : ArtLib.Hex("F2E9D8"), TextAnchor.MiddleCenter, !on, true);
                if (redDots != null && i < redDots.Length && redDots[i] && !on)
                    UiTokens.MakeRedDot(rt, new Vector2(-10f, -8f), 22f, startActive: true);
                rt.gameObject.AddComponent<UiPressScale>();
                rt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    onPick(idx);
                    if (_router != null) MaybeShowFirstEntryWelcome(_router.CurrentDrawer);
                });
            }
        }

        /// <summary>打开多页签系统前按主线任务唯一路由/红点智能直达最相关子页签，杜绝「进了殿堂却找不到任务入口」的引导断层。</summary>
        public void PrepareSmartTabForDrawer(DrawerKind kind)
        {
            if (_session == null) return;

            var q = _session.CurrentQuest;
            int questSubTab = -1;
            if (q != null && !_session.CanClaimCurrentQuest()
                && GameSession.GetQuestTargetRoute(q, out _, out int qDrawerId, out int qSubTab)
                && qDrawerId == (int)kind && qSubTab >= 0)
            {
                questSubTab = qSubTab;
            }

            if (kind == DrawerKind.Spirit)
            {
                _session.GrantStarterSpiritGiftIfEligible(true);
                if (_session.Profile.EquippedSpiritIds[0] >= 0)
                    _selectedSpiritId = _session.Profile.EquippedSpiritIds[0];
                else if (_session.Profile.OwnedSpiritIds.Count > 0)
                    _selectedSpiritId = _session.Profile.OwnedSpiritIds[0];
                _spiritTab = questSubTab >= 0 ? questSubTab : 0;
                return;
            }
            if (kind == DrawerKind.Martial)
            {
                _viewingSpecIndex = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
                _martialFeedbackMsg = "";
                _pendingMartialBlessingModal = q != null && !_session.CanClaimCurrentQuest() && q.GoalType == QuestGoalType.AllocateBlessing;
                if (questSubTab >= 0)
                {
                    _martialTab = Mathf.Clamp(questSubTab, 0, 2);
                    return;
                }
                // 默认进入 Tab 0【神技装配】；若当前无红点而藏经阁/心法有红点时优先引导
                _selectedHeroSkillId = _session.GetEquippedSkillBookId(_selectedSkillSlotIdx);
                bool[] dots = ComputeMartial3TabRedDots();
                if (_martialTab < 0 || _martialTab >= dots.Length)
                    _martialTab = 0;
                if (!dots[_martialTab])
                {
                    int[] prio = { 0, 2, 1 };
                    for (int k = 0; k < prio.Length; k++)
                    {
                        if (dots[prio[k]]) { _martialTab = prio[k]; break; }
                    }
                }
                return;
            }
            if (kind == DrawerKind.Dungeon && questSubTab >= 0) { _dungeonTab = questSubTab; return; }
            if (kind == DrawerKind.Shop && questSubTab >= 0) { _shopTab = questSubTab; return; }
            if (kind == DrawerKind.Arena && questSubTab >= 0) { _arenaTab = questSubTab; return; }
            if (kind == DrawerKind.Sect && questSubTab >= 0) { _pendingSectLandmarkModal = questSubTab; return; }
        }

        /// <summary>按精准子页签预置殿堂状态（用于主线任务/首领惜败诊断/每日活跃任务一键直达，含宗门聚灵宝殿直弹！）。</summary>
        public void PrepareExactTabForDrawer(DrawerKind kind, int subTab)
        {
            PrepareSmartTabForDrawer(kind);
            if (subTab < 0) return;
            if (kind == DrawerKind.Martial) _martialTab = Mathf.Clamp(subTab, 0, 2);
            else if (kind == DrawerKind.Spirit) _spiritTab = subTab;
            else if (kind == DrawerKind.Dungeon) _dungeonTab = subTab;
            else if (kind == DrawerKind.Shop) _shopTab = subTab;
            else if (kind == DrawerKind.Arena) _arenaTab = subTab;
            else if (kind == DrawerKind.Sect) _pendingSectLandmarkModal = subTab;
        }

        /// <summary>在弹窗/系统殿堂内部延续 FTUE 引导目标（保证多步引导不断线）。</summary>
        public bool TryResolveInDrawerGuideTarget(DrawerKind drawer, out RectTransform target, out string tip)
        {
            target = null;
            tip = "";
            if (_session == null || _session.CanClaimCurrentQuest()) return false;
            if (_subModalDim != null && _subModalDim.activeSelf) return false;
            var q = _session.CurrentQuest;
            if (q == null) return false;

            if (drawer == DrawerKind.SlotEnhance && q.GoalType == QuestGoalType.EnhanceAnySlot)
            {
                if (_fullBody != null)
                {
                    // 单焦点引导：优先框选顶部焦点大钮【一键强化】，其次精确指向最低阶推荐槽位！
                    var oneKeyTr = _fullBody.Find("EnhTopBar/OneKeyEnhance") as RectTransform;
                    var oneKeyBtn = oneKeyTr != null ? oneKeyTr.GetComponent<Button>() : null;
                    if (oneKeyBtn != null && oneKeyBtn.interactable && oneKeyBtn.gameObject.activeInHierarchy)
                    {
                        target = oneKeyTr;
                        tip = "点击【一键强化】均衡升级，换装100%继承！";
                        return true;
                    }
                    int recSlot = _session.GetRecommendedEnhanceSlot();
                    if (recSlot >= 0)
                    {
                        var recCard = _fullBody.Find($"EnhCard_{recSlot}");
                        var btnTr = recCard != null ? recCard.Find("EnhBtn") as RectTransform : null;
                        var btn = btnTr != null ? btnTr.GetComponent<Button>() : null;
                        if (btn != null && btn.interactable && btn.gameObject.activeInHierarchy)
                        {
                            target = btnTr;
                            tip = "点击【强化】提升推荐槽，换装100%继承！";
                            return true;
                        }
                    }
                    for (int i = 0; i < 12; i++)
                    {
                        var card = _fullBody.Find($"EnhCard_{i}");
                        var btnTr = card != null ? card.Find("EnhBtn") as RectTransform : null;
                        var btn = btnTr != null ? btnTr.GetComponent<Button>() : null;
                        if (btn != null && btn.interactable && btn.gameObject.activeInHierarchy)
                        {
                            target = btnTr;
                            tip = "点击【强化】提升装备槽，换装100%继承！";
                            return true;
                        }
                    }
                }
            }
            else if (drawer == DrawerKind.WorldTree && q.GoalType == QuestGoalType.UpgradeForgeLevel && _modalBody != null)
            {
                var btnTr = _modalBody.Find("UpgradeBtn") as RectTransform;
                var btn = btnTr != null ? btnTr.GetComponent<Button>() : null;
                if (btn != null && btn.interactable && btn.gameObject.activeInHierarchy)
                {
                    target = btnTr;
                    tip = "点击升级世界之树，永久提升高阶神装爆率！";
                    return true;
                }
            }
            else if (drawer == DrawerKind.BossPreview && q.GoalType == QuestGoalType.ClearStage && _modalBody != null)
            {
                var btnTr = _modalBody.Find("FightBossBtn") as RectTransform;
                var btn = btnTr != null ? btnTr.GetComponent<Button>() : null;
                if (btn != null && btn.interactable && btn.gameObject.activeInHierarchy)
                {
                    target = btnTr;
                    tip = "点击立即迎战关底首领！";
                    return true;
                }
            }
            else if (drawer == DrawerKind.Realm && q.GoalType == QuestGoalType.RealmBreakthrough && _modalBody != null)
            {
                if (TryFindActiveButton(_modalBody, "PromoteBtn", out target))
                {
                    tip = "点击【立即渡劫】突破境界，全属性倍率跃升！";
                    return true;
                }
            }
            else if (drawer == DrawerKind.Martial && _fullBody != null)
            {
                if (q.GoalType == QuestGoalType.StudyTalent
                    && (TryFindActiveButton(_fullBody, "OneKeyUpgrade", out target) || TryFindActiveButton(_fullBody, "UpgradeSelNodeBtn", out target)))
                {
                    tip = "点击【升级心法】点亮流派被动，立涨战力！";
                    return true;
                }
                if (q.GoalType == QuestGoalType.UpgradeRuneTotal && TryFindActiveButton(_fullBody, "TomeDraw1", out target))
                {
                    tip = "点击【免费参悟】抽取神技秘籍！";
                    return true;
                }
                if (q.GoalType == QuestGoalType.UseHeroSkill && TryFindActiveButton(_fullBody, "SelUpgradeBtn", out target))
                {
                    tip = "点击【升级】强化出战神技威能！";
                    return true;
                }
            }
            else if (drawer == DrawerKind.Shop && q.GoalType == QuestGoalType.ClaimShopGift && _fullBody != null)
            {
                if (TryFindActiveButton(_fullBody, "Claim", out target))
                {
                    tip = "点击【免费领】收下每日江湖俸禄！";
                    return true;
                }
            }
            else if (drawer == DrawerKind.Dungeon && _fullBody != null)
            {
                if (q.GoalType == QuestGoalType.ClearDungeon && TryFindActiveButton(_fullBody, "EnterBtn", out target))
                {
                    tip = "点击【挑战】进入实景秘境爆海量红晶！";
                    return true;
                }
                if (q.GoalType == QuestGoalType.ExploreCavern
                    && (TryFindActiveButton(_fullBody, "OneKeyHarvestAll", out target) || TryFindActiveButton(_fullBody, "Explore1", out target)))
                {
                    tip = "点击【一键掘磨共鸣】寻晶立涨战力！";
                    return true;
                }
            }
            else if (drawer == DrawerKind.Spirit && _fullBody != null)
            {
                if (q.GoalType == QuestGoalType.SummonSpirit && TryFindActiveButton(_fullBody, "Pull1", out target))
                {
                    tip = "点击【单抽唤灵】结契新剑灵助战！";
                    return true;
                }
                if (q.GoalType == QuestGoalType.UpgradeSpirit
                    && (TryFindActiveButton(_fullBody, "QuickLvBtn", out target) || TryFindActiveButton(_fullBody, "LvUpBtn", out target)))
                {
                    tip = "点击【升级】强化剑灵出战属性！";
                    return true;
                }
            }
            return false;
        }

        static bool TryFindActiveButton(Transform root, string btnName, out RectTransform target)
        {
            target = null;
            if (root == null) return false;
            var btns = root.GetComponentsInChildren<Button>(false);
            for (int i = 0; i < btns.Length; i++)
            {
                var b = btns[i];
                if (b == null || !b.interactable || !b.gameObject.activeInHierarchy) continue;
                if (b.name == btnName)
                {
                    target = b.transform as RectTransform;
                    return target != null;
                }
            }
            return false;
        }

        void RebuildContent(DrawerKind kind)
        {
            if (IsCenterModal(kind))
            {
                ClearChildren(_modalBody);
                if (kind == DrawerKind.Furnace || kind == DrawerKind.WorldTree) BuildWorldTreeModal();
                else if (kind == DrawerKind.AutoSettings) BuildAutoSettingsModal();
                else if (kind == DrawerKind.BossPreview) BuildBossPreviewModal();
                else if (kind == DrawerKind.SoulAltar) BuildSoulAltarModal();
                else
                {
                    _realmRenderedCanBreak = _session.CanRealmBreakthrough();
                    BuildRealmModal();
                }
                return;
            }

            ClearChildren(_fullBody);
            ClearChildren(_fullSubTabs);
            switch (kind)
            {
                case DrawerKind.Martial: BuildMartialTemple(); break;
                case DrawerKind.SlotEnhance: BuildSlotEnhanceHall(); break;
                case DrawerKind.Wings: BuildWingsAndCosmeticsHall(); break;
                case DrawerKind.Spirit: BuildSpiritHall(); break;
                case DrawerKind.Dungeon: BuildDungeonAndCavernHall(); break;
                case DrawerKind.Sect: BuildSectCourtyardMap(); break;
                case DrawerKind.Arena: BuildArenaHall(); break;
                case DrawerKind.Shop: BuildShopkeeperMarket(); break;
                default: BuildDungeonAndCavernHall(); break;
            }
        }

        // ==================== 1. 世界之树弹窗（直观图形化爆率对比 + 原地丝滑倒计时，零 AI 说教废话！） ====================

        static string FormatForgeDur(long sec)
        {
            if (sec <= 0) return "瞬时升阶";
            if (sec >= 3600) return $"{sec / 3600}时{(sec % 3600) / 60}分";
            if (sec >= 60) return $"{sec / 60}分{sec % 60:00}秒";
            return $"{sec}秒";
        }

        void UpdateWorldTreeLiveMetrics(int lv, long cd)
        {
            int dust = _session.GetCurrency(CurrencyType.ArcaneDust);
            int speedups = _session.GetCurrency(CurrencyType.SpeedupTicket);
            int cost = MetaConfig.GetForgeUpgradeCost(lv);
            int nextDurSec = MetaConfig.GetForgeUpgradeDurationSec(lv);
            if (_wtTimeTxt != null)
            {
                _wtTimeTxt.text = cd > 0
                    ? $"升阶倒计时 {FormatForgeDur(cd)}  ·  加速符 ×{speedups}"
                    : (nextDurSec > 0
                        ? $"升阶耗时 {FormatForgeDur(nextDurSec)}  ·  加速符 ×{speedups}"
                        : $"瞬时升阶  ·  加速符 ×{speedups}");
            }
            if (_wtDustFill != null)
                _wtDustFill.fillAmount = cost > 0 ? Mathf.Clamp01((float)dust / cost) : 1f;
            if (_wtDustTxt != null)
                _wtDustTxt.text = cost > 0 ? $"{UiTokens.FormatCompactNum(dust)} / {UiTokens.FormatCompactNum(cost)}" : "已满级";
        }

        void BuildWorldTreeModal()
        {
            int lv = _session.Profile.ForgeLevel;
            int nextLv = Mathf.Min(lv + 1, MetaConfig.MaxForgeLevel);
            int dust = _session.GetCurrency(CurrencyType.ArcaneDust);
            int speedups = _session.GetCurrency(CurrencyType.SpeedupTicket);
            int cost = MetaConfig.GetForgeUpgradeCost(lv);
            long cd = _session.GetForgeCountdownLeftSec();
            _wtRenderedLv = lv;
            _wtRenderedInCd = cd > 0;

            _modalCard.sizeDelta = new Vector2(956f, 1120f);
            _txtModalTitle.text = $"世界之树 · Lv.{lv}";

            // 顶部极简双保底徽章（26px 清晰大字，图形化一眼即懂！）
            var pityRow = UiTokens.MakeRect("PityRow", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(876f, 52f));
            var pL = UiTokens.MakeRect("EpicPity", pityRow, new Vector2(0f, 0.5f), new Vector2(0.49f, 0.5f), Vector2.zero, new Vector2(0f, 48f));
            UiTokens.AddImage(pL, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.24f, 0.14f, 0.30f, 0.92f));
            UiTokens.AddText(pL, $"史诗保底  {_session.Battle.ForgeEpicPity} / 10", 26, ArtLib.Hex("E9C4FF"), TextAnchor.MiddleCenter, true, true);
            var pR = UiTokens.MakeRect("LegPity", pityRow, new Vector2(0.51f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 48f));
            UiTokens.AddImage(pR, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.32f, 0.17f, 0.08f, 0.92f));
            UiTokens.AddText(pR, $"传说保底  {_session.Battle.ForgeLegPity} / 28", 26, ArtLib.Hex("FFD896"), TextAnchor.MiddleCenter, true, true);

            var hdrRow = UiTokens.MakeRect("LvHdr", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(876f, 56f));
            var hdrL = UiTokens.MakeRect("L", hdrRow, new Vector2(0f, 0.5f), new Vector2(0.47f, 0.5f), Vector2.zero, new Vector2(0f, 52f));
            UiTokens.AddImage(hdrL, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("C8B696"));
            UiTokens.AddText(hdrL, $"当前 Lv.{lv}", 30, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            UiTokens.AddText(UiTokens.MakeRect("Arr", hdrRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 52f)),
                "→", 36, ArtLib.Hex("8A4A10"), TextAnchor.MiddleCenter, false, true);

            var hdrR = UiTokens.MakeRect("R", hdrRow, new Vector2(0.53f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 52f));
            UiTokens.AddImage(hdrR, UiTokens.UiSprite("ui_wood_header"), ArtLib.Hex("8C7055"));
            UiTokens.AddText(hdrR, lv >= MetaConfig.MaxForgeLevel ? "已满级" : $"下阶 Lv.{nextLv}", 30, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            int maxRow = SimBalance.ForgeDropTable.GetLength(0) - 1;
            int rowCur = Mathf.Clamp(lv - 1, 0, maxRow);
            int rowNext = Mathf.Clamp(lv, 0, maxRow);
            for (int r = 0; r < 7; r++)
            {
                float curP = SimBalance.ForgeDropTable[rowCur, r];
                float nxtP = SimBalance.ForgeDropTable[rowNext, r];
                float y = -132f - r * 70f;

                var bar = UiTokens.MakeRect($"RateRow_{r}", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(876f, 62f));
                Color c = UiTokens.RarityBarColors[r];
                UiTokens.AddImage(bar, UiTokens.UiSprite("ui_bar_frame"), Color.white);
                var fillRt = UiTokens.MakeStretch("ColorFill", bar, 4f, 4f, 4f, 4f);
                UiTokens.AddImage(fillRt, UiTokens.UiSprite("ui_bar_fill", ArtLib.WhiteRect), c, false, Image.Type.Sliced);

                var rightTint = UiTokens.MakeRect("RTint", fillRt, new Vector2(0.54f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
                UiTokens.AddImage(rightTint, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0.18f));

                var lblName = UiTokens.MakeRect("Nm", bar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(138f, 48f));
                lblName.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(lblName, SimBalance.RarityNames[r], 28, ArtLib.Hex("FFFDF2"), TextAnchor.MiddleLeft, true, true);

                UiTokens.AddText(UiTokens.MakeRect("Cur", bar, new Vector2(0.35f, 0.5f), new Vector2(0.35f, 0.5f), Vector2.zero, new Vector2(184f, 48f)),
                    $"{curP:0.#}%", 30, Color.white, TextAnchor.MiddleCenter, true, true, true);

                UiTokens.AddText(UiTokens.MakeRect("Arr", bar, new Vector2(0.55f, 0.5f), new Vector2(0.55f, 0.5f), Vector2.zero, new Vector2(48f, 48f)),
                    nxtP > curP ? "▲" : "→", 26, nxtP > curP ? ArtLib.Hex("FFE97A") : new Color(1f, 1f, 1f, 0.72f), TextAnchor.MiddleCenter, true, true);

                UiTokens.AddText(UiTokens.MakeRect("Nxt", bar, new Vector2(0.79f, 0.5f), new Vector2(0.79f, 0.5f), Vector2.zero, new Vector2(184f, 48f)),
                    $"{nxtP:0.#}%", 30, nxtP > curP ? ArtLib.Hex("FFF399") : Color.white, TextAnchor.MiddleCenter, true, true, true);
            }

            _wtTimeTxt = UiTokens.AddText(
                UiTokens.MakeRect("TimeTxt", _modalBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 224f), new Vector2(856f, 46f)),
                "", 28, ArtLib.Hex("B85E0B"), TextAnchor.MiddleCenter, false, true);

            var progTrack = UiTokens.MakeRect("DustProg", _modalBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(18f, 152f), new Vector2(736f, 54f));
            UiTokens.AddImage(progTrack, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var progIn = UiTokens.MakeStretch("In", progTrack, 4f, 4f, 4f, 4f);
            UiTokens.AddImage(progIn, ArtLib.WhiteRect, ArtLib.Hex("594E43"));
            _wtDustFill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", progIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("F2A824"), false, Image.Type.Filled);
            _wtDustFill.fillMethod = Image.FillMethod.Horizontal;
            UiTokens.AddIcon(progTrack, "DustIc", UiTokens.UiSprite("ic_dust"), new Vector2(0f, 0.5f), new Vector2(-18f, 2f), new Vector2(68f, 68f));
            _wtDustTxt = UiTokens.AddText(progTrack, "", 28, Color.white, TextAnchor.MiddleCenter, true, true, false);
            UpdateWorldTreeLiveMetrics(lv, cd);

            int nextDurSec = MetaConfig.GetForgeUpgradeDurationSec(lv);
            if (cd > 0)
            {
                UiTokens.MakeComicButton(_modalBody, "AdSpeedBtn", new Vector2(0.5f, 0f), new Vector2(-220f, 22f), new Vector2(422f, 102f),
                    "▶ 减30分", UiBtnStyle.Jade, 36, () =>
                    {
                        RewardGate.RequestReward("worldtree_speedup", () =>
                        {
                            _session.RecordAdWatched("worldtree_speedup");
                            _session.TrySpeedupForge(false, MetaConfig.AdSpeedupReduceSec);
                            GameApp.I?.SaveNow();
                            ProceduralSfx.I?.Play("levelup", 0.8f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.WorldTree);
                        });
                    });

                int jadeCost = MetaConfig.GetForgeJadeSpeedupCost(cd);
                bool canJadeFinish = _session.GetCurrency(CurrencyType.Jade) >= jadeCost;
                bool useTicketMode = speedups > 0;
                UiTokens.MakeComicButton(_modalBody, "TicketSpeedBtn", new Vector2(0.5f, 0f), new Vector2(220f, 22f), new Vector2(422f, 102f),
                    useTicketMode ? $"加速符 ×{speedups}" : $"灵玉加速 ({jadeCost})",
                    (useTicketMode || canJadeFinish) ? UiBtnStyle.Gold : UiBtnStyle.Stone, 34, () =>
                    {
                        bool ok = useTicketMode
                            ? _session.TrySpeedupForge(true, MetaConfig.SpeedupTicketReduceSec)
                            : _session.TrySpeedupForgeWithJade();
                        if (ok)
                        {
                            GameApp.I?.SaveNow();
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.WorldTree);
                        }
                    }, useTicketMode || canJadeFinish);
            }
            else
            {
                bool canUp = cost > 0 && dust >= cost;
                UiTokens.MakeComicButton(_modalBody, "UpgradeBtn", new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(520f, 104f),
                    cost > 0 ? (nextDurSec > 0 ? "开 始 升 阶" : "立 即 提 升") : "已 满 级",
                    canUp ? UiBtnStyle.Gold : UiBtnStyle.Stone, 40, () =>
                    {
                        if (_session.TryUpgradeForge())
                        {
                            // 启动倒计时立刻原子落盘，彻底消除 3 秒延迟窗口与云端合并回滚风险！
                            GameApp.I?.SaveNow();
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.WorldTree);
                        }
                    }, canUp);
            }
        }

        // ==================== 2. 自动战斗 · 渐进减负中心（对标《无尽宝藏》《英雄没有闪》，内外倍速 100% 单一真源！） ====================

        void BuildAutoSettingsModal()
        {
            var a = _session.Profile.AutoSettings;
            int mult = _session.GetActiveSoulCatalystMultiplier();
            int unlockedMods = _session.GetUnlockedAutoModuleCount();
            bool isPaused = _session.IsBattlePaused;
            _modalCard.sizeDelta = new Vector2(956f, 1296f);
            _txtModalTitle.text = $"自动战斗 · {unlockedMods}/5";

            // 顶部收益倍数醒目双标（1:1 复刻《无尽宝藏》自动战斗顶栏：掉落倍数 + 经验倍数一目了然！）
            var rateBar = UiTokens.MakeRect("RateSummaryStrip", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(876f, 48f));
            UiTokens.AddImage(rateBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.16f, 0.11f, 0.08f, 0.94f));
            UiTokens.AddText(rateBar,
                $"掉落倍数：<color=#FFE26A>{mult}倍</color>      |      经验倍数：<color=#7CFFB2>{mult}倍</color>",
                28, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true, false);

            // 0. 顶部核心战斗总控条：技能自动释放（主线耗魂晶，用完照常免费普攻！）+ 战斗暂停/继续
            var ctrlCard = UiTokens.MakeRect("SkillPauseCtrl", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(876f, 94f));
            UiTokens.AddImage(ctrlCard, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FAF0D7"));

            var skLbl = UiTokens.MakeRect("SkAutoLbl", ctrlCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(340f, 76f));
            skLbl.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(skLbl, $"自动放技能\n<size=26><color=#5B4938>主线耗晶 · 0晶照常普攻</color></size>",
                28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            UiTokens.MakeToggleSwitch(ctrlCard, "SkillAutoSwitch", new Vector2(0f, 0.5f), new Vector2(430f, 0f), a.AutoCastSkills, () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _session.ApplyAutoSettings(s => s.AutoCastSkills = !s.AutoCastSkills);
                _onChanged?.Invoke();
                RebuildContent(DrawerKind.AutoSettings);
            });

            UiTokens.MakeComicButton(ctrlCard, "PauseBattleModalBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(252f, 74f),
                isPaused ? "继续战斗" : "暂停战斗", isPaused ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    _session.ToggleBattlePaused();
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.AutoSettings);
                });

            // 1. 魂晶消耗倍数（1:1 对齐《无尽宝藏》：1/2/3/5/10 倍，同时决定掉落倍数与经验倍数！）
            int maxMult = _session.GetMaxSoulCrystalMultiplier();
            mult = _session.GetActiveSoulCatalystMultiplier();
            var multCard = UiTokens.MakeRect("SoulMultCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -164f), new Vector2(876f, 108f));
            UiTokens.AddImage(multCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddIcon(multCard, "SoulIc", UiTokens.UiSprite("ic_soul"), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(64f, 64f));
            string multDesc = $"放技能耗 {mult} 晶 · 掉落与经验翻 {mult} 倍";
            UiTokens.AddText(
                UiTokens.MakeRect("MInfo", multCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(480f, 90f)),
                $"魂晶消耗倍数\n<size=26><color=#6D5B47>{multDesc}</color></size>",
                28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).rectTransform.pivot = new Vector2(0f, 0.5f);

            int[] tiers = SimBalance.SoulCatalystTiers;
            UiTokens.MakeComicButton(multCard, "MMinus", new Vector2(1f, 0.5f), new Vector2(-238f, 0f), new Vector2(76f, 68f),
                "−", UiBtnStyle.Stone, 34, () =>
                {
                    if (mult > 1)
                    {
                        int prev = 1;
                        for (int ti = 0; ti < tiers.Length; ti++) if (tiers[ti] < mult) prev = tiers[ti];
                        _session.TrySetSoulCatalystMultiplier(prev, out _);
                        ProceduralSfx.I?.Play("click", 0.45f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.AutoSettings);
                    }
                }, mult > 1);

            UiTokens.AddText(UiTokens.MakeRect("MVal", multCard, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-146f, 0f), new Vector2(104f, 52f)),
                $"{mult}倍", 30, ArtLib.Hex("15488A"), TextAnchor.MiddleCenter, false, true, false);

            UiTokens.MakeComicButton(multCard, "MPlus", new Vector2(1f, 0.5f), new Vector2(-50f, 0f), new Vector2(76f, 68f),
                "+", mult < maxMult ? UiBtnStyle.Gold : UiBtnStyle.Stone, 34, () =>
                {
                    if (mult < maxMult)
                    {
                        int next = maxMult;
                        for (int ti = 0; ti < tiers.Length; ti++) if (tiers[ti] > mult && tiers[ti] <= maxMult) { next = tiers[ti]; break; }
                        _session.TrySetSoulCatalystMultiplier(next, out _);
                        ProceduralSfx.I?.Play("click", 0.5f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.AutoSettings);
                    }
                }, mult < maxMult);

            // 2. 战斗速度倍率卡（与主界面 SpeedChip 共享同一 TryToggleBattleSpeed2x 真源，100% 实时一致！）
            var topCard = UiTokens.MakeRect("RateCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -282f), new Vector2(876f, 108f));
            UiTokens.AddImage(topCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddIcon(topCard, "AutoIc", UiTokens.UiSprite("badge_auto"), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(64f, 64f));
            bool hasPriv = _session.HasSpeed2xPrivilege;
            float maxSpd = _session.MaxUnlockedBattleSpeed;
            bool is2x = hasPriv && a.SpeedScale >= 1.5f;
            long leftSec = _session.GetSpeed2xPrivilegeLeftSec();
            string spdSub = leftSec < 0
                ? $"今日全天畅玩 {maxSpd:0.#}×"
                : (leftSec > 0
                    ? $"余 {Mathf.Max(1, Mathf.CeilToInt(leftSec / 60f))} 分 · 今日 {_session.DailySpeedAdWatches}/2"
                    : "观影享20分 · 2次全天");
            UiTokens.AddText(
                UiTokens.MakeRect("Info", topCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(490f, 90f)),
                $"战斗倍速：{(is2x ? $"{maxSpd:0.#}×" : "1.0×")}\n<size=26><color=#6D5B47>{spdSub}</color></size>", 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true)
                .rectTransform.pivot = new Vector2(0f, 0.5f);

            UiTokens.MakeComicButton(topCard, "Toggle2x", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(246f, 74f),
                hasPriv ? (is2x ? "切回 1×" : $"开启 {maxSpd:0.#}×") : $"▶ 解锁{maxSpd:0.#}×",
                is2x ? UiBtnStyle.Jade : UiBtnStyle.Gold, 28, () =>
                {
                    if (_session.TryToggleBattleSpeed2x(out bool needsPriv))
                    {
                        ProceduralSfx.I?.Play("click", 0.5f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.AutoSettings);
                    }
                    else if (needsPriv)
                    {
                        RewardGate.RequestReward("auto_privilege", () =>
                        {
                            _session.RecordAdWatched("auto_privilege");
                            _session.ApplyAutoSettings(s => s.SpeedScale = _session.MaxUnlockedBattleSpeed);
                            ProceduralSfx.I?.Play("levelup", 0.72f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.AutoSettings);
                        });
                    }
                });

            AddSectionHeader(_modalBody, -398f, "自动选项");
            AddProgressiveAutoRow(-442f, AutoModuleId.AutoSalvageWorse, "低战装备自动分解", a.AutoSalvageWorse, () => _session.ApplyAutoSettings(s => s.AutoSalvageWorse = !s.AutoSalvageWorse));
            AddProgressiveAutoRow(-520f, AutoModuleId.AutoClaimQuest, "主线任务自动领奖", a.AutoClaimQuest, () => _session.ApplyAutoSettings(s => s.AutoClaimQuest = !s.AutoClaimQuest));
            AddProgressiveAutoRow(-598f, AutoModuleId.AutoSoulBoost, "自动多倍魂晶放技", a.AutoCraftFurnace, () => _session.ApplyAutoSettings(s => s.AutoCraftFurnace = !s.AutoCraftFurnace));
            AddProgressiveAutoRow(-676f, AutoModuleId.AutoEquipBetter, "高战装备自动穿戴", a.AutoEquipBetter, () => _session.ApplyAutoSettings(s => s.AutoEquipBetter = !s.AutoEquipBetter));
            AddProgressiveAutoRow(-754f, AutoModuleId.AutoChallengeBoss, "满波自动挑战妖王", a.AutoChallengeBoss, () => _session.ApplyAutoSettings(s => s.AutoChallengeBoss = !s.AutoChallengeBoss));

            AddSectionHeader(_modalBody, -838f, "装备筛选保护");
            int keepR = Mathf.Clamp(a.MinKeepRarity, 2, 5);
            var keepRow = UiTokens.MakeRect("KeepRarityRow", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -882f), new Vector2(876f, 78f));
            UiTokens.AddImage(keepRow, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.85f));
            var kLbl = UiTokens.MakeRect("Lbl", keepRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(560f, 52f));
            kLbl.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(kLbl, $"分解保护：{SimBalance.RarityNames[keepR]}及以上保留", 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            UiTokens.MakeComicButton(keepRow, "CycleKeep", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(228f, 64f),
                $"切换({SimBalance.RarityNames[keepR]})", UiBtnStyle.Jade, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    int next = keepR >= 5 ? 2 : keepR + 1;
                    _session.ApplyAutoSettings(s => s.MinKeepRarity = next);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.AutoSettings);
                });

            bool allUnlockedEnabled = _session.GetEnabledAutoModuleCount() >= unlockedMods;
            UiTokens.MakeComicButton(_modalBody, "AllAutoBtn", new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(500f, 98f),
                allUnlockedEnabled ? "保 存 设 置" : "全 部 开 启", UiBtnStyle.Gold, 38, () =>
                {
                    ProceduralSfx.I?.Play("levelup", 0.65f);
                    if (!allUnlockedEnabled)
                        _session.EnableAllUnlockedAutoModules();
                    else
                        _session.MarkAutoSettingsVisited();
                    _onChanged?.Invoke();
                    _router.CloseDrawer();
                });
        }

        void AddProgressiveAutoRow(float y, AutoModuleId modId, string label, bool isOn, Action onToggle)
        {
            bool unlocked = _session.IsAutoModuleUnlocked(modId, out string unlockHint);
            var row = UiTokens.MakeRect("TRow_" + modId, _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(876f, 72f));
            UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), unlocked ? new Color(0.96f, 0.93f, 0.86f, 0.88f) : new Color(0.84f, 0.80f, 0.72f, 0.72f));
            var tRt = UiTokens.MakeRect("Lbl", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(unlocked ? 620f : 540f, 52f));
            tRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(tRt, label, 28, unlocked ? UiTokens.TextDark : ArtLib.Hex("6B5D4D"), TextAnchor.MiddleLeft, false, true);

            if (unlocked)
            {
                UiTokens.MakeToggleSwitch(row, "Switch", new Vector2(1f, 0.5f), new Vector2(-32f, 0f), isOn, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    onToggle();
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.AutoSettings);
                });
            }
            else
            {
                var lk = UiTokens.MakeRect("LockTag", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-148f, 0f), new Vector2(268f, 54f));
                UiTokens.AddImage(lk, UiTokens.UiSprite("ui_bar_frame"), new Color(0.24f, 0.18f, 0.13f, 0.92f));
                UiTokens.AddText(lk, unlockHint, 26, ArtLib.Hex("FFE7A8"), TextAnchor.MiddleCenter, true, true);
            }
        }

        void AddSectionHeader(RectTransform parent, float y, string title)
        {
            var row = UiTokens.MakeRect("SecHdr_" + title, parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(856f, 40f));
            var lLine = UiTokens.MakeRect("LL", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(236f, 3f));
            lLine.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(lLine, ArtLib.WhiteRect, new Color(0.45f, 0.36f, 0.25f, 0.45f));
            var rLine = UiTokens.MakeRect("RL", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(236f, 3f));
            rLine.pivot = new Vector2(1f, 0.5f);
            UiTokens.AddImage(rLine, ArtLib.WhiteRect, new Color(0.45f, 0.36f, 0.25f, 0.45f));
            UiTokens.AddText(row, title, 30, ArtLib.Hex("3B2C1E"), TextAnchor.MiddleCenter, false, true);
        }

        void AddModalToggleRow(float y, string label, bool isOn, Action onToggle)
        {
            var row = UiTokens.MakeRect("TRow", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(856f, 72f));
            UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.85f));
            var tRt = UiTokens.MakeRect("Lbl", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(620f, 52f));
            tRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(tRt, label, 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            UiTokens.MakeToggleSwitch(row, "Switch", new Vector2(1f, 0.5f), new Vector2(-78f, 0f), isOn, () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                onToggle();
                _onChanged?.Invoke();
                RebuildContent(DrawerKind.AutoSettings);
            });
        }

        // ==================== 3. 境界渡劫弹窗（图形化双境对比 + 条件勾选，一眼即懂零废话！） ====================

        void BuildRealmModal()
        {
            var cur = _session.CurrentRealm;
            var nxt = _session.NextRealm;
            _modalCard.sizeDelta = new Vector2(956f, 780f);
            _txtModalTitle.text = $"境界渡劫 · {cur.Name}";

            // 上半区：左右对称境界跃升对比卡
            var compRow = UiTokens.MakeRect("RealmComp", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(876f, 220f));
            var curBox = UiTokens.MakeRect("CurRealm", compRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(396f, 212f));
            curBox.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(curBox, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddIcon(curBox, "Cr", UiTokens.UiSprite("badge_realm"), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(88f, 88f));
            UiTokens.AddText(UiTokens.MakeRect("T", curBox, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(366f, 92f)),
                $"{cur.Name}\n<size=26><color=#5B4938>全属性 ×{cur.StatMultiplier:0.00}</color></size>", 30, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            UiTokens.AddText(UiTokens.MakeRect("Arr", compRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 64f)),
                "→", 44, ArtLib.Hex("A8580C"), TextAnchor.MiddleCenter, false, true);

            var nxtBox = UiTokens.MakeRect("NxtRealm", compRow, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(396f, 212f));
            nxtBox.pivot = new Vector2(1f, 0.5f);
            UiTokens.AddImage(nxtBox, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF3CE"));
            UiTokens.AddIcon(nxtBox, "Cr", UiTokens.UiSprite("badge_realm"), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(88f, 88f));
            UiTokens.AddText(UiTokens.MakeRect("T", nxtBox, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(366f, 92f)),
                nxt == null
                    ? "已臻圆满\n<size=26><color=#1D8238>大圆满剑仙</color></size>"
                    : $"{nxt.Name}\n<size=26><color=#1D8238>全属性 ×{nxt.StatMultiplier:0.00}</color></size>",
                30, ArtLib.Hex("7C3604"), TextAnchor.MiddleCenter, false, true);

            // 中段：渡劫条件与破境赠礼（双行视觉胶囊）
            var reqCard = UiTokens.MakeRect("ReqCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -248f), new Vector2(876f, 216f));
            UiTokens.AddImage(reqCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            if (nxt != null)
            {
                bool stOk = _session.Profile.HighestStageCleared >= nxt.ReqStage;
                bool pwOk = _session.Battle.Stats.TotalPower >= nxt.ReqPower;
                int realmPwDelta = _session.PreviewRealmBreakthroughPowerDelta();
                string c1 = stOk ? $"<color=#1D8238>✓ 通关第 {nxt.ReqStage} 关（已达标）</color>" : $"<color=#8E2A14>○ 通关第 {nxt.ReqStage} 关（当前 {_session.Profile.HighestStageCleared}）</color>";
                string c2 = pwOk ? $"<color=#1D8238>✓ 战力达到 {nxt.ReqPower:N0}（已达标）</color>" : $"<color=#8E2A14>○ 战力达到 {nxt.ReqPower:N0}（当前 {_session.Battle.Stats.TotalPower:N0}）</color>";
                string pwGainStr = realmPwDelta > 0 ? $"预计战力 +{realmPwDelta:N0} · " : "";
                string gift = $"★ {pwGainStr}+5 经脉赐福点" + (string.IsNullOrEmpty(nxt.UnlockHint) ? "" : $" · {nxt.UnlockHint}");
                UiTokens.AddText(UiTokens.MakeStretch("T", reqCard, 28f, 16f, 28f, 16f),
                    $"{c1}\n{c2}\n<color=#7A4208>{gift}</color>", 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.32f;
            }
            else
            {
                UiTokens.AddText(reqCard, "已证剑仙大道，修为圆满", 30, ArtLib.Hex("7A4208"), TextAnchor.MiddleCenter, false, true);
            }

            bool can = _session.CanRealmBreakthrough();
            UiTokens.MakeComicButton(_modalBody, "PromoteBtn", new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(520f, 100f),
                nxt == null ? "已证大道" : (can ? "渡 劫 晋 升" : "条件未达标"),
                can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 38, () =>
                {
                    if (_session.TryRealmBreakthrough())
                    {
                        GameApp.I?.SaveNow();
                        ProceduralSfx.I?.Play("levelup", 0.9f);
                        ProceduralSfx.I?.PlayVoice("vo_realm_up", 0.90f, 4.0f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Realm);
                    }
                }, can);
        }
    }
}
