using System;
using ShadowForge.Sim;
using ShadowForge.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge
{
    /// <summary>
    /// 商业上线级竖屏战斗 HUD（严格对标《无尽宝藏》1_20mb.mp4 UI 质感 × 东方水墨武侠灵魂）：
    /// - 顶部通透浮空布局（零灰糊透明盒）：鎏金方框少侠头像 + 粗墨血/怒条 + 双剑烈焰战力；中右刷墨灵玉/铜钱条 + 5 节点妖王进度与牛王徽章；右上留空避微信胶囊；
    /// - Boss 战：20 管分层炫彩血条 + 嵌左 ×N 徽章 + 右端炎魔牛王徽章与名牌 + 沙漏倒计时；
    /// - 动效横幅：独立防重叠「战力飙升」刷墨滚字横幅 + 龙冠双号角「战斗胜利」横幅 + 放射辉光「恭喜获得」轻弹窗；
    /// - 中部：雕刻石砖经验条（左方章等级 / 右倍速与流派快切）+ 暖革 5 槽古铜四尖技能带（5 枚全手绘圆章）+ 右端发光自动挂机旋转齿轮章；
    /// - 下部：做旧宣纸纹理 12 格装备面板（空槽凹底墨线剪影 / 已装水彩晕光框 + 净角等级字）+ 宣纸任务横带 + 右侧 3 枚金属纹章 + 雕刻古木石砖 6+1 底栏（6 枚全手绘图标 + 中央石金云纹八卦炼魂炉祭坛底座）；
    /// - 浮层：独立左右双页撕边羊皮纸装备对比卡（干净浮空图标 + 左右分栏绿升红降箭头 + 漫画切痕分解/穿戴大钮）。
    /// </summary>
    public sealed class BattleHudView : MonoBehaviour
    {
        GameSession _session;
        BattleSim _sim;
        BattleStageView _stage;
        PageRouter _router;
        MetaDrawerHost _drawerHost;

        // 顶部状态
        Image _heroHpFill, _heroHpDelayFill, _heroShieldFill, _heroRageFill;
        Text _txtHeroLv, _txtHeroTitle, _txtPower, _txtGold, _txtDust, _txtTopSoul, _txtStageName, _txtBossPct;
        GameObject _specStatusPill;
        Image _specStatusBg;
        Text _txtSpecStatus;
        // 远程活服限时活动微牌与弹窗
        GameObject _liveOpsPill;
        Text _txtLiveOpsPill;
        Image _liveOpsPillDot;
        // 授权 GM 调试快捷入口（仅 Gm.Allowed 时可见，正式玩家 100% 隐藏零泄漏）
        GameObject _gmQuickBtnGo;
        RectTransform _gmQuickBtnRt;
        GameObject _liveOpsModal;
        Text _txtLiveOpsTitle, _txtLiveOpsBody, _txtLiveOpsBtn;
        Button _btnLiveOpsClaim;
        Image _imgLiveOpsBtn;
        Image[] _waveDots;
        Image _waveBossRing;
        Image _bossPctBg;

        // Boss 分层血条（单条逐管丝滑扣血 + 独立底部金盾条，零叠色串色！）& 机制状态微章 & 秘境顶栏
        GameObject _bossBarPanel;
        GameObject _bossShieldTrackGo;
        Image _bossHpBack, _bossHpTrail, _bossHpFront, _bossShieldFill;
        Image _bossMechBg;
        Text _txtBossName, _txtBossBars, _txtBossTimer, _txtBossMech;
        int _bossVisualBossId = -1;
        float _bossVisualRatio = 1f;
        float _bossTrailRatio = 1f;
        GameObject _dungeonBarPanel;
        Text _txtDungeonInfo;

        // 商业级独立动效横幅（全界面置顶战力飙升滚字条 / 战斗胜利 / 恭喜获得）
        RectTransform _powerBannerRt;
        CanvasGroup _powerBannerCg;
        Text _txtBannerPower, _txtBannerDelta;
        float _powerBannerTimer;
        float _powerBannerBaseY = -302f;
        int _powerBannerBase;
        int _powerBannerAccDelta;
        int _powerBannerRollStart;
        int _powerBannerTargetPower;
        float _powerBannerDisplayPower;
        float _powerBannerRollElapsed;
        int _lastTrackedPower;

        RectTransform _victoryOverlayRt;
        CanvasGroup _victoryCg;
        RectTransform _victoryRaysRt;
        Text _txtVictorySub;
        Image _vicIcon0, _vicIcon1;
        Text _txtVicAmt0, _txtVicAmt1;
        float _victoryTimer;

        RectTransform _rewardToastRt;
        CanvasGroup _rewardToastCg;
        RectTransform _rewardRaysRt;
        Image _rewardIcon;
        Text _txtRewardAmt, _txtRewardName;
        float _rewardToastTimer;

        // 魂晶炼装 / 自动分解轻量反馈横条（不阻断战斗与点击，2.4s 平滑淡出，彻底交代弱装去向！）
        RectTransform _forgeFeedRt;
        CanvasGroup _forgeFeedCg;
        Text _txtForgeFeed;
        float _forgeFeedTimer;

        // 经验 & 技能带
        Image _expFill;
        Text _txtExpLv, _txtExpVal;
        Image[] _skillCdOverlays;
        Text[] _skillCdTexts;
        Image[] _skillGlowRings;
        Image[] _skillIcons;
        GameObject[] _skillLocks;
        Text[] _skillNames;
        RectTransform _autoWheelRt;
        RectTransform _autoOrbitRingARt;
        RectTransform _autoOrbitRingBRt;
        RectTransform _autoOrbitSparkRt;
        Image _autoOrbitRingA;
        Image _autoOrbitRingB;
        Image _autoOrbitSpark;
        Text _txtAutoWheel;
        Image _autoWheelGlow;
        Image _autoWheelDot;
        Text _txtSpeedBtn, _txtPresetBtn, _txtPauseBtn;
        Image _imgSpeedBg, _imgPresetBg, _imgPauseBg;
        GameObject _pauseOverlayBanner;

        // 12 格宣纸装备面板
        RectTransform[] _slotRts = new RectTransform[12];
        Image[] _slotEmptyBgs = new Image[12];
        Image[] _slotSils = new Image[12];
        Image[] _slotEquipBgs = new Image[12];
        Image[] _slotFrames = new Image[12];
        Image[] _slotIcons = new Image[12];
        Text[] _slotLvs = new Text[12];
        Text[] _slotEnhs = new Text[12];
        float[] _slotPulseTimers = new float[12];

        // 全面屏安全区（微信右上胶囊 + 底部 Home Indicator）动态锚定引用
        RectTransform _topLeftRt, _resBarRt, _stagePanelRt, _bossBarRt, _dungeonBarRt;
        RectTransform _bottomPanelRt, _bottomDockRt, _questStripRt, _lootModalContainerRt;
        GameObject _expBandGo, _skillRowGo, _gearAreaGo;
        RectTransform[] _navBtnRts = new RectTransform[6];

        // 底部单行任务宣纸带 + 右侧 3 徽章（演武场/头衔境界/世界之树）+ 6+1 底栏 + 中央魂晶大球 / 子页返回战斗双态
        RectTransform _soulOrbRt;
        RectTransform _returnBattleRt;
        RectTransform _soulOrbSpinRt;
        Image _soulGlowImg;
        Image _soulPillBg;
        Outline _soulCountOutline;
        Text _txtSoulCount;
        float _soulOrbPunchTimer;
        Image _questBarBg, _questFocusRim, _questRewardIcon, _questRedDot;
        Text _txtQuestTitle, _txtQuestProg, _txtQuestRewardAmt;
        Text _txtRealmBadge, _txtTreeLvBadge;
        Image _arenaBadgeDot, _realmBadgeDot, _treeBadgeDot, _treeBadgeGlow;
        Image[] _navTileBgs = new Image[6];
        Image[] _navGlows = new Image[6];
        Image[] _navIcons = new Image[6];
        Text[] _navLabels = new Text[6];
        Image[] _navDots = new Image[6];
        GameObject[] _navLocks = new GameObject[6];
        Image _soulNavDot;

        // FTUE 渐进解锁锁态与非阻塞引导动效（前 15 分钟顺滑心流）
        RectTransform _questBtnRt, _bossDotRt, _worldTreeBadgeRt, _martialNavRt;
        Image _arenaCrest, _realmCrest, _treeCrest, _autoWheelIcon;
        GameObject _arenaLock, _realmLock, _treeLock, _autoLock;
        RectTransform _ftueGuideRoot, _ftueRingRt, _ftueArrowRt, _ftuePillRt;
        Text _ftueGuideTxt;
        RectTransform _unlockBannerRt, _unlockRaysRt;
        CanvasGroup _unlockBannerCg;
        Image _unlockIcon;
        Text _txtUnlockTitle, _txtUnlockDesc, _txtUnlockBullet2;
        DrawerKind _unlockTargetDrawer = DrawerKind.None;
        float _unlockBannerTimer;
        int _lastSeenUnlockMask;
        readonly System.Collections.Generic.Queue<FeatureId> _pendingUnlockQueue = new System.Collections.Generic.Queue<FeatureId>();

        // 左右独立双页撕边羊皮纸装备对比弹窗（停靠下半屏装备区，100% 释放上方水墨战斗视野！）
        GameObject _lootModalRoot;
        Text _txtLootSource;
        RectTransform _oldCardRt, _newCardRt;
        Image _newCardRarityAura;
        Image _oldIconGlow, _oldIcon;
        Text _oldName, _oldRarity, _oldSlotLv, _oldStatNames, _oldStatVals;
        Image _newIconGlow, _newIcon;
        Text _newName, _newRarity, _newSlotLv, _newPowerDelta, _newStatNames, _newStatVals, _newAffixTxt;
        Image[] _statArrows = new Image[3];
        Image _autoSalvCheckImg;
        GameObject _modalSalvageGo;
        RectTransform _modalEquipRt;
        Image _modalSalvageBg, _modalEquipBg;
        Text _modalSalvageTxt, _modalEquipTxt;

        float _hpDelayRatio = 1f;
        int _displayedPower;
        EquipItem _lastModalItem;
        int _lastStageIndex = 1;

        static readonly Color[] BossBarPalette =
        {
            ArtLib.Hex("DF2F37"), ArtLib.Hex("F2831D"), ArtLib.Hex("EBC328"),
            ArtLib.Hex("45BA66"), ArtLib.Hex("3898E8"), ArtLib.Hex("9B58E8"),
        };

        public void OpenDrawerForInspect(DrawerKind kind)
        {
            _drawerHost?.HideSubModal();
            _router?.OpenDrawer(kind);
        }

        /// <summary>供自动化验收脚本直接展示战斗胜利横幅。</summary>
        public void ShowVictoryBannerForInspect(string subtitle, CurrencyType c0, int a0, CurrencyType c1, int a1)
            => TriggerVictoryBanner(subtitle, c0, a0, c1, a1);

        public void HideVictoryBanner()
        {
            _victoryTimer = 0f;
            if (_victoryOverlayRt != null) _victoryOverlayRt.gameObject.SetActive(false);
        }

        public void SyncStageIndexSilently()
        {
            if (_sim != null) _lastStageIndex = _sim.StageIndex;
            HideVictoryBanner();
        }

        public void OpenLiveOpsModalForInspect() => OpenLiveOpsModal();
        public void CloseLiveOpsModalForInspect() { if (_liveOpsModal != null) _liveOpsModal.SetActive(false); }

#if STUDIO_TEST_HARNESS
        internal RectTransform AuditMartialNavRt => _martialNavRt;
        internal RectTransform AuditFtueGuideRoot => _ftueGuideRoot;
        internal RectTransform AuditSoulOrbRt => _soulOrbRt;
        internal RectTransform AuditReturnBattleRt => _returnBattleRt;
        internal RectTransform AuditLootModalRt => _lootModalContainerRt;
        internal bool AuditForgeFeedActive => _forgeFeedRt != null && _forgeFeedRt.gameObject.activeSelf;
        internal MetaDrawerHost AuditDrawerHost => _drawerHost;
        internal PageRouter AuditRouter => _router;
        internal void AuditForcePowerBanner(int power, int delta) => TriggerPowerSurgeBanner(power, delta);
        internal void AuditHidePowerBanner()
        {
            _powerBannerTimer = 0f;
            _powerBannerAccDelta = 0;
            if (_powerBannerRt != null) _powerBannerRt.gameObject.SetActive(false);
        }
        internal void AuditClickSoulOrb() => OnClickSoulCrystalOrb();
#endif

        void BuildLiveOpsEventModal(RectTransform root)
        {
            var dim = UiTokens.MakeStretch("LiveOpsEventModal", root);
            UiTokens.AddImage(dim, ArtLib.WhiteRect, new Color(0.05f, 0.03f, 0.02f, 0.70f), true);
            _liveOpsModal = dim.gameObject;

            var card = UiTokens.MakeRect("Card", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 640f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var hdr = UiTokens.MakeRect("WoodHeader", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 82f));
            hdr.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtLiveOpsTitle = UiTokens.AddText(hdr, "限时江湖活动", 28, ArtLib.Hex("FFF4CF"), TextAnchor.MiddleCenter, true, true);

            UiTokens.MakeCloseSeal(card, new Vector2(1f, 1f), new Vector2(-44f, -46f), 64f, () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _liveOpsModal.SetActive(false);
            });

            var bodyTray = UiTokens.MakeRect("BodyTray", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(746f, 330f));
            UiTokens.AddImage(bodyTray, UiTokens.UiSprite("ui_parchment_card"), new Color(0.93f, 0.88f, 0.78f, 0.96f));
            _txtLiveOpsBody = UiTokens.AddText(UiTokens.MakeStretch("Txt", bodyTray, 28f, 18f, 28f, 18f),
                "", 22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
            _txtLiveOpsBody.lineSpacing = 1.4f;

            var btnRt = UiTokens.MakeRect("ClaimBtn", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(400f, 88f));
            _imgLiveOpsBtn = UiTokens.AddImage(btnRt, UiTokens.UiSprite("ui_btn_gold"), Color.white, true);
            _imgLiveOpsBtn.type = Image.Type.Sliced;
            _txtLiveOpsBtn = UiTokens.AddText(btnRt, "领 取 活 动 豪 礼", 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
            btnRt.gameObject.AddComponent<UiPressScale>();
            _btnLiveOpsClaim = btnRt.gameObject.AddComponent<Button>();
            _btnLiveOpsClaim.onClick.AddListener(() =>
            {
                if (_session != null && _session.TryClaimActiveLiveOpsGift(out _))
                {
                    ProceduralSfx.I?.Play("victory", 0.85f);
                    RefreshLiveOpsModal();
                    RefreshAll(true);
                }
            });

            _liveOpsModal.SetActive(false);
        }

        void OpenLiveOpsModal()
        {
            if (_liveOpsModal == null || _session == null || _session.ActiveLiveOpsEvent == null) return;
            RefreshLiveOpsModal();
            _liveOpsModal.transform.SetAsLastSibling();
            _liveOpsModal.SetActive(true);
        }

        void RefreshLiveOpsModal()
        {
            if (_session == null || _session.ActiveLiveOpsEvent == null) return;
            var ev = _session.ActiveLiveOpsEvent;
            long remSec = LiveOpsEvaluator.GetEventRemainingSec(ev, ShadowForge.Platform.LiveOpsClient.ServerNowUtcSec);
            long days = remSec / 86400;
            long hrs = (remSec % 86400) / 3600;

            _txtLiveOpsTitle.text = string.IsNullOrEmpty(ev.title) ? "限时江湖活动" : ev.title;
            string rewardLine = "";
            if (ev.rewards != null && ev.rewards.Length > 0)
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < ev.rewards.Length; i++)
                {
                    if (i > 0) sb.Append("   ·   ");
                    var rw = ev.rewards[i];
                    string cn = rw.itemId == "soul_stone" ? "魂晶" : rw.itemId == "jade" ? "灵玉" : rw.itemId == "talent_scroll" ? "心法残卷" : rw.itemId;
                    sb.Append($"{cn} ×{rw.qty}");
                }
                rewardLine = $"\n\n【活动见面礼】{sb}";
            }
            _txtLiveOpsBody.text =
                $"{ev.subtitle}\n\n" +
                $"魂晶产出 ×{_session.LiveOpsSoulGainMult:0.##}   |   离线聚灵 ×{_session.LiveOpsOfflineMult:0.##}\n" +
                $"活动剩余：{days} 天 {hrs} 小时" +
                rewardLine;

            bool canClaim = _session.CanClaimActiveLiveOpsGift();
            _btnLiveOpsClaim.interactable = canClaim;
            _imgLiveOpsBtn.sprite = UiTokens.UiSprite(canClaim ? "ui_btn_gold" : "ui_btn_jade");
            _txtLiveOpsBtn.text = canClaim ? "领 取 活 动 豪 礼" : "✓ 已领取本期限时豪礼";
            _txtLiveOpsBtn.color = canClaim ? UiTokens.TextDark : Color.white;
        }

        /// <summary>供自动化验收脚本直接展示恭喜获得弹窗。</summary>
        public void ShowRewardToastForInspect(CurrencyType c, int amount, string label)
            => TriggerRewardToast(c, amount, label);

        public void InspectDrawerTab(DrawerKind kind, int subTab, bool openSubOverlay = false)
            => _drawerHost?.SetInspectState(kind, subTab, openSubOverlay);

        public void ShowVersionGateNotice(Gp.PublishSdk.VersionGateResult gate)
            => _drawerHost?.ShowVersionGateNotice(gate);

        public void Init(GameSession session, BattleStageView stage, RectTransform uiRoot)
        {
            _session = session;
            Init(session.Battle, stage, uiRoot);
        }

        public void Init(BattleSim sim, BattleStageView stage, RectTransform uiRoot)
        {
            _sim = sim;
            _stage = stage;
            _router = new PageRouter();
            _displayedPower = sim.Stats.TotalPower;
            _lastTrackedPower = _displayedPower;
            _lastStageIndex = sim.StageIndex;

            BuildTopHud(uiRoot);
            BuildBossBar(uiRoot);
            BuildBottomPanel(uiRoot);

            if (_session != null)
            {
                var hostGo = new GameObject("MetaDrawerHost");
                hostGo.transform.SetParent(transform, false);
                _drawerHost = hostGo.AddComponent<MetaDrawerHost>();
                _drawerHost.Init(_session, _router, uiRoot, () => RefreshAll(true));
                _router.OnDrawerChanged += kind =>
                {
                    UpdateNavHighlight(kind);
                    RefreshLootModal();
                    RefreshGmQuickButton();
                };
            }

            ShadowForge.Platform.Gm.Changed += RefreshGmQuickButton;

            BuildLootModal(uiRoot);
            BuildLiveOpsEventModal(uiRoot);
            BuildAnimatedBanners(uiRoot);
            BuildFtueGuideOverlay(uiRoot);
            _lastSeenUnlockMask = _session != null ? _session.Profile.UnlockedFeatureMask : 0;

            _txtPower.text = _displayedPower.ToString();
            PortraitViewport.SafeAreaChanged += ApplySafeAreaLayout;
            ApplySafeAreaLayout();
            RefreshAll(true);
        }

        void OnDestroy()
        {
            ShadowForge.Platform.Gm.Changed -= RefreshGmQuickButton;
            PortraitViewport.SafeAreaChanged -= ApplySafeAreaLayout;
        }

        void RefreshGmQuickButton()
        {
            if (_gmQuickBtnGo == null) return;
            bool inDrawer = _router != null && _router.CurrentDrawer != DrawerKind.None;
            _gmQuickBtnGo.SetActive(ShadowForge.Platform.Gm.Allowed && !inDrawer);
        }

        void ApplySafeAreaLayout()
        {
            float topSafe = PortraitViewport.TopSafeDesignPx;
            float botSafe = PortraitViewport.BottomSafeDesignPx;
            // 标准 9:16 保持 -86f 原位；全面屏微信端自动沉至胶囊底缘下方 +12px，杜绝任何胶囊遮挡！
            float topBaseY = -Mathf.Max(86f, topSafe + 12f);

            if (_topLeftRt != null) _topLeftRt.anchoredPosition = new Vector2(18f, topBaseY);
            if (_resBarRt != null) _resBarRt.anchoredPosition = new Vector2(444f, topBaseY);
            if (_stagePanelRt != null) _stagePanelRt.anchoredPosition = new Vector2(444f, topBaseY - 82f);
            if (_gmQuickBtnRt != null) _gmQuickBtnRt.anchoredPosition = new Vector2(-16f, topBaseY - 88f);
            if (_bossBarRt != null) _bossBarRt.anchoredPosition = new Vector2(0f, topBaseY - 198f);
            if (_dungeonBarRt != null) _dungeonBarRt.anchoredPosition = new Vector2(0f, topBaseY - 198f);
            _powerBannerBaseY = topBaseY - 246f;
            if (_powerBannerRt != null) _powerBannerRt.anchoredPosition = new Vector2(0f, _powerBannerBaseY);

            const float baseBottomH = 872f;
            if (_bottomPanelRt != null) _bottomPanelRt.sizeDelta = new Vector2(0f, baseBottomH + botSafe);
            if (_bottomDockRt != null) _bottomDockRt.sizeDelta = new Vector2(0f, 172f + botSafe);
            if (_questStripRt != null) _questStripRt.anchoredPosition = new Vector2(0f, 172f + botSafe);
            // 装备对比弹窗停靠下半屏装备操作区（y=174..838，全面屏亦 <=895），彻底释放整块上半屏实时水墨战场！
            if (_lootModalContainerRt != null) _lootModalContainerRt.anchoredPosition = new Vector2(0f, 174f + botSafe);
            if (_forgeFeedRt != null) _forgeFeedRt.anchoredPosition = new Vector2(0f, 880f + botSafe);

            float[] navXs = { 74f, 214f, 354f, 726f, 866f, 1006f };
            for (int i = 0; i < _navBtnRts.Length; i++)
            {
                if (_navBtnRts[i] != null)
                    _navBtnRts[i].anchoredPosition = new Vector2(navXs[i], 82f + botSafe);
            }
            if (_soulOrbRt != null)
                _soulOrbRt.anchoredPosition = new Vector2(0f, 140f + botSafe);
            if (_returnBattleRt != null)
                _returnBattleRt.anchoredPosition = new Vector2(0f, 82f + botSafe);
        }

        // ==================== 1. 顶部通透浮空 HUD ====================

        void BuildTopHud(RectTransform root)
        {
            // 左上：放大头像与战力焦点字号，让手机屏幕一眼聚焦！
            var topLeft = UiTokens.MakeRect("TopLeft", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -86f), new Vector2(416f, 148f));
            topLeft.pivot = new Vector2(0f, 1f);
            _topLeftRt = topLeft;

            // 头像（118×118，叠放手绘鎏金方框；点击打开【侠客档案 · 设置与账号】弹窗）
            var avRoot = UiTokens.MakeRect("AvatarRoot", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(118f, 118f));
            avRoot.pivot = new Vector2(0f, 1f);
            var avInner = UiTokens.MakeStretch("AvMask", avRoot, 8f, 8f, 8f, 8f);
            UiTokens.AddImage(avInner, ArtLib.Load("Icons/hero_avatar") ?? ArtLib.WhiteRect, Color.white, false, Image.Type.Simple);
            UiTokens.AddImage(UiTokens.MakeStretch("AvFrame", avRoot), UiTokens.UiSprite("ui_avatar_frame"), Color.white, true, Image.Type.Simple);
            avRoot.gameObject.AddComponent<UiPressScale>();
            avRoot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenSettingsModal();
            });

            // 头像下缘称号铭牌（22px 清晰大字）
            var titlePlate = UiTokens.MakeRect("TitlePlate", avRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(126f, 38f));
            UiTokens.AddImage(titlePlate, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("594A3D"));
            _txtHeroTitle = UiTokens.AddText(titlePlate, "凡胎初阶", 22, ArtLib.Hex("FFF4D6"), TextAnchor.MiddleCenter, true, true);

            // 右侧信息柱（x = 122）
            var nameRibbon = UiTokens.MakeRect("NameRibbon", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -2f), new Vector2(294f, 40f));
            nameRibbon.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(nameRibbon, UiTokens.UiSprite("ui_res_ribbon"), Color.white);
            var nameTxtRt = UiTokens.MakeRect("NameTxt", nameRibbon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(186f, 38f));
            nameTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(nameTxtRt, "墨羽侠客", 26, ArtLib.Hex("FFF9EC"), TextAnchor.MiddleLeft, true, true);

            var lvRt = UiTokens.MakeRect("LvTxt", nameRibbon, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(88f, 36f));
            lvRt.pivot = new Vector2(1f, 0.5f);
            _txtHeroLv = UiTokens.AddText(lvRt, "Lv.1", 24, ArtLib.Hex("FFE27A"), TextAnchor.MiddleRight, true, true);

            // 粗墨血条（带白金延迟扣血条 + 冰蓝护盾叠层 + 顶部漫画高光）
            var hpFrame = UiTokens.MakeRect("HpFrame", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -44f), new Vector2(286f, 26f));
            hpFrame.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(hpFrame, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var hpInner = UiTokens.MakeStretch("HpIn", hpFrame, 4f, 4f, 4f, 4f);
            _heroHpDelayFill = MakeGlossFillBar(hpInner, "HpDelay", ArtLib.Hex("FFE8A0"));
            _heroHpFill = MakeGlossFillBar(hpInner, "HpFill", ArtLib.Hex("E5353B"));
            _heroShieldFill = MakeGlossFillBar(hpInner, "ShieldFill", new Color(0.36f, 0.88f, 1f, 0.82f));
            _heroShieldFill.fillAmount = 0f;

            // 粗墨怒气条
            var rageFrame = UiTokens.MakeRect("RageFrame", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -72f), new Vector2(286f, 16f));
            rageFrame.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(rageFrame, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var rageInner = UiTokens.MakeStretch("RageIn", rageFrame, 3f, 3f, 3f, 3f);
            _heroRageFill = MakeGlossFillBar(rageInner, "RageFill", ArtLib.Hex("F7B924"));

            // 战力行：朱红刷墨底 + 交叉烈焰双剑图标 + 38px 粗黑描边金橙大数字（顶部第一视觉焦点！）
            var pwRow = UiTokens.MakeRect("PowerRow", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -92f), new Vector2(292f, 54f));
            pwRow.pivot = new Vector2(0f, 1f);
            var pwStreak = UiTokens.MakeRect("Streak", pwRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(262f, 44f));
            pwStreak.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(pwStreak, UiTokens.UiSprite("ui_power_streak"), new Color(1f, 1f, 1f, 0.92f), false, Image.Type.Sliced);

            UiTokens.AddIcon(pwRow, "PwIcon", UiTokens.UiSprite("ic_power_swords"), new Vector2(0f, 0.5f), new Vector2(16f, 2f), new Vector2(54f, 54f));
            var pwTxtRt = UiTokens.MakeRect("PwTxt", pwRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(74f, 0f), new Vector2(218f, 48f));
            pwTxtRt.pivot = new Vector2(0f, 0.5f);
            _txtPower = UiTokens.AddText(pwTxtRt, "0", 38, ArtLib.Hex("FFCE48"), TextAnchor.MiddleLeft, true, true, true);

            // 左上战力下方紧凑流派蓄能微章（23px 清晰可读）
            var specPill = UiTokens.MakeRect("SpecGaugePill", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -152f), new Vector2(286f, 38f));
            specPill.pivot = new Vector2(0f, 1f);
            _specStatusBg = UiTokens.AddImage(specPill, UiTokens.UiSprite("ui_bar_frame"), new Color(0.28f, 0.14f, 0.08f, 0.92f));
            _txtSpecStatus = UiTokens.AddText(specPill, "狂刃 · 炽印 0/4", 23, ArtLib.Hex("FFE5A0"), TextAnchor.MiddleCenter, true, true);
            _specStatusPill = specPill.gameObject;
            _specStatusPill.SetActive(false);

            // 左上限时活服活动徽牌（高 56px 达标热区、23px 清晰大字！）
            var loPill = UiTokens.MakeRect("LiveOpsEventPill", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -196f), new Vector2(260f, 56f));
            loPill.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(loPill, UiTokens.UiSprite("ui_btn_crimson"), Color.white, true);
            _txtLiveOpsPill = UiTokens.AddText(loPill, "★ 双倍魂晶 ×2", 23, ArtLib.Hex("FFE99C"), TextAnchor.MiddleCenter, true, true);
            var loDotRt = UiTokens.MakeRect("Dot", loPill, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(20f, 20f));
            _liveOpsPillDot = UiTokens.AddImage(loDotRt, ArtLib.CircleSoft, ArtLib.Hex("FF3B30"), false, Image.Type.Simple);
            loPill.gameObject.AddComponent<UiPressScale>();
            loPill.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                OpenLiveOpsModal();
            });
            _liveOpsPill = loPill.gameObject;
            _liveOpsPill.SetActive(false);

            // 顶部中偏右统一三大局内核心资源胶囊组：红晶 | 铜钱 | 魂晶（点击一律弹简洁「用途 + 获取途径 + 一键前往」引导卡！）
            var resBar = UiTokens.MakeRect("ResBar", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(444f, -86f), new Vector2(620f, 62f));
            resBar.pivot = new Vector2(0f, 1f);
            _resBarRt = resBar;
            _txtDust = BuildCurrencyRibbon(resBar, "DustRes", new Vector2(0f, 0f), 200f, "ic_dust", ArtLib.Hex("FFE6EE"), () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenCurrencyGuideModal(CurrencyType.ArcaneDust);
            });
            _txtGold = BuildCurrencyRibbon(resBar, "GoldRes", new Vector2(210f, 0f), 200f, "ic_gold", ArtLib.Hex("FFF6D2"), () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenCurrencyGuideModal(CurrencyType.Gold);
            });
            _txtTopSoul = BuildCurrencyRibbon(resBar, "SoulRes", new Vector2(420f, 0f), 200f, "ic_soul", ArtLib.Hex("B8F4FF"), () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenCurrencyGuideModal(CurrencyType.SoulStone);
            });

            // 关卡名 + 5 节点妖王进度条（29px 大字 + 96px 炎魔牛王挑战圆章，留足 48px 安全间距零碰撞！）
            var stagePanel = UiTokens.MakeRect("StagePanel", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(444f, -168f), new Vector2(468f, 106f));
            stagePanel.pivot = new Vector2(0f, 1f);
            _stagePanelRt = stagePanel;

            var stNameRt = UiTokens.MakeRect("StageTitle", stagePanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-48f, -2f), new Vector2(356f, 42f));
            stNameRt.pivot = new Vector2(0.5f, 1f);
            _txtStageName = UiTokens.AddText(stNameRt, "[墨韵竹林] 第 1 关", 29, ArtLib.Hex("FFF5CC"), TextAnchor.MiddleCenter, true, true);

            // 5 节点紧凑暗墨横轨（24px 波次点）+ 右端 Tier 1.5 放大炎魔牛王挑战圆章（96×96！）
            var track = UiTokens.MakeRect("WaveTrack", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-48f, 30f), new Vector2(256f, 12f));
            UiTokens.AddImage(track, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("231913"));

            _waveDots = new Image[BattleSim.WavesPerStage];
            for (int i = 0; i < BattleSim.WavesPerStage; i++)
            {
                float x = -168f + i * 56f;
                var dot = UiTokens.MakeRect($"Dot_{i}", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 30f), new Vector2(24f, 24f));
                dot.pivot = new Vector2(0.5f, 0.5f);
                _waveDots[i] = UiTokens.AddImage(dot, UiTokens.UiSprite("ui_wave_dot", ArtLib.CircleSoft), ArtLib.Hex("6B5C4B"), false, Image.Type.Simple);
            }

            var bDot = UiTokens.MakeRect("BossDot", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(152f, 30f), new Vector2(96f, 96f));
            _bossDotRt = bDot;
            _waveBossRing = UiTokens.AddImage(bDot, ArtLib.CircleRing, ArtLib.Hex("F04238"), true, Image.Type.Simple);
            var bSp = ArtLib.Load("Icons/boss_bull_icon");
            if (bSp != null)
                UiTokens.AddIcon(bDot, "BossDotIcon", bSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 80f));
            else
                UiTokens.AddText(bDot, "王", 28, Color.white, TextAnchor.MiddleCenter, true, true);

            bDot.gameObject.AddComponent<UiPressScale>();
            bDot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _router?.ToggleDrawer(DrawerKind.BossPreview);
            });

            var pctRt = UiTokens.MakeRect("BossPct", bDot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -20f), new Vector2(148f, 38f));
            _bossPctBg = UiTokens.AddImage(pctRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.18f, 0.12f, 0.09f, 0.94f));
            _txtBossPct = UiTokens.AddText(pctRt, "0%", 23, ArtLib.Hex("FFE69C"), TextAnchor.MiddleCenter, true, true, false);

            // 右上授权 GM 快捷入口（放大至 110×56 达标热区、25px 大字，避开微信胶囊，仅 Gm.Allowed 时显现）
            var gmBtn = UiTokens.MakeRect("GmQuickPill", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -174f), new Vector2(110f, 56f));
            gmBtn.pivot = new Vector2(1f, 1f);
            _gmQuickBtnRt = gmBtn;
            UiTokens.AddImage(gmBtn, UiTokens.UiSprite("ui_btn_crimson"), Color.white, true);
            UiTokens.AddText(gmBtn, "GM", 25, ArtLib.Hex("FFE89E"), TextAnchor.MiddleCenter, true, true);
            gmBtn.gameObject.AddComponent<UiPressScale>();
            gmBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _drawerHost?.OpenGmWorkshopModal();
            });
            _gmQuickBtnGo = gmBtn.gameObject;
            _gmQuickBtnGo.SetActive(false);
        }

        Text BuildCurrencyRibbon(RectTransform parent, string name, Vector2 pos, float width, string iconKey, Color numCol, Action onClick = null)
        {
            // 实心温润胡桃鎏金资源胶囊：高 62px，42px 图标稳嵌框内，28px 粗体数字清晰易读
            var box = UiTokens.MakeRect(name, parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), pos, new Vector2(width, 62f));
            box.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(UiTokens.MakeStretch("Frame", box), UiTokens.UiSprite("ui_bar_frame"), new Color(0.32f, 0.23f, 0.16f, 0.96f), onClick != null);
            UiTokens.AddImage(UiTokens.MakeStretch("Inner", box, 4f, 4f, 4f, 4f), ArtLib.WhiteRect, new Color(0.15f, 0.11f, 0.08f, 0.92f));
            UiTokens.AddIcon(box, "Icon", UiTokens.UiSprite(iconKey), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(42f, 42f));
            var txtRt = UiTokens.MakeRect("Val", box, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 0f), new Vector2(-66f, 46f));
            if (onClick != null)
            {
                box.gameObject.AddComponent<UiPressScale>();
                box.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick());
            }
            return UiTokens.AddText(txtRt, "0", 28, numCol, TextAnchor.MiddleCenter, true, true, true);
        }

        // ==================== 2. Boss 20 管分层血条 & 秘境顶栏 ====================

        void BuildBossBar(RectTransform root)
        {
            // 修长精致分层彩血条（单管纯粹实色逐条顺滑退去 + 暖白伤害尾迹 + 底部独立纤细金盾条，彻底杜绝多色重叠！）
            var panel = UiTokens.MakeRect("BossBarPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -242f), new Vector2(780f, 128f));
            panel.pivot = new Vector2(0.5f, 1f);
            _bossBarRt = panel;
            _bossBarPanel = panel.gameObject;

            var frame = UiTokens.MakeRect("BarFrame", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-18f, -12f), new Vector2(624f, 34f));
            frame.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(frame, UiTokens.UiSprite("ui_bar_frame"), Color.white);

            var inner = UiTokens.MakeStretch("BarInner", frame, 5f, 5f, 5f, 5f);
            // 底层：深墨槽底（微透下一管暗色提示，绝不与当前主血条争抢或叠色）
            _bossHpBack = UiTokens.AddImage(inner, ArtLib.WhiteRect, ArtLib.Hex("1D1412"), false, Image.Type.Simple);
            // 中层：暖白金受击尾迹（严格限定在当前单管内顺滑收拢）
            var trailRt = UiTokens.MakeStretch("Trail", inner);
            _bossHpTrail = UiTokens.AddImage(trailRt, ArtLib.WhiteRect, ArtLib.Hex("FFF2B8"), false, Image.Type.Filled);
            _bossHpTrail.fillMethod = Image.FillMethod.Horizontal;
            _bossHpTrail.fillOrigin = 0;
            _bossHpTrail.fillAmount = 1f;
            // 顶层：100% 不透明当前血条实色主条 + 顶部纤细高光边
            var frontRt = UiTokens.MakeStretch("Front", inner);
            _bossHpFront = UiTokens.AddImage(frontRt, ArtLib.WhiteRect, BossBarPalette[0], false, Image.Type.Filled);
            _bossHpFront.fillMethod = Image.FillMethod.Horizontal;
            _bossHpFront.fillOrigin = 0;
            _bossHpFront.fillAmount = 1f;
            var glossRt = UiTokens.MakeRect("TopGloss", inner, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 5f));
            glossRt.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(glossRt, ArtLib.WhiteRect, new Color(1f, 1f, 1f, 0.24f), false, Image.Type.Simple);

            // 独立 Boss 护盾金条（完全位于血条框正下方，绝不叠盖在血条内部造成红黄紫叠色！）
            var shieldTrack = UiTokens.MakeRect("BossShieldTrack", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-18f, -49f), new Vector2(620f, 11f));
            shieldTrack.pivot = new Vector2(0.5f, 1f);
            _bossShieldTrackGo = shieldTrack.gameObject;
            UiTokens.AddImage(shieldTrack, ArtLib.WhiteRect, new Color(0.14f, 0.10f, 0.07f, 0.94f), false, Image.Type.Simple);
            var shIn = UiTokens.MakeStretch("ShieldIn", shieldTrack, 2f, 2f, 2f, 2f);
            _bossShieldFill = UiTokens.AddImage(shIn, ArtLib.WhiteRect, ArtLib.Hex("FFD84A"), false, Image.Type.Filled);
            _bossShieldFill.fillMethod = Image.FillMethod.Horizontal;
            _bossShieldFill.fillOrigin = 0;
            _bossShieldFill.fillAmount = 0f;
            _bossShieldTrackGo.SetActive(false);

            // 左端嵌入式 ×10 鎏金数字
            var barsRt = UiTokens.MakeRect("BarsTxt", frame, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(96f, 34f));
            barsRt.pivot = new Vector2(0f, 0.5f);
            _txtBossBars = UiTokens.AddText(barsRt, "×10", 24, ArtLib.Hex("FFE98C"), TextAnchor.MiddleLeft, true, true, true);

            // 右端骑跨牛王徽章 + 下方斜切黑底名牌
            var bullBadge = UiTokens.MakeRect("BullBadge", frame, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(12f, 4f), new Vector2(88f, 88f));
            var bullSp = ArtLib.Load("Icons/boss_bull_icon");
            if (bullSp != null)
                UiTokens.AddIcon(bullBadge, "Img", bullSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));

            var namePlaque = UiTokens.MakeRect("NamePlaque", bullBadge, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -16f), new Vector2(208f, 38f));
            UiTokens.AddImage(namePlaque, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.09f, 0.07f, 0.94f));
            _txtBossName = UiTokens.AddText(namePlaque, "炎魔牛王", 22, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            // 左下 Boss 实时机制与异常状态徽章（留足与上方护盾金条的 14px 呼吸净空！）
            var mechPill = UiTokens.MakeRect("BossMechPill", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-132f, 10f), new Vector2(386f, 44f));
            _bossMechBg = UiTokens.AddImage(mechPill, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.24f, 0.13f, 0.09f, 0.92f));
            _txtBossMech = UiTokens.AddText(mechPill, "炎魔护盾 · 狂刃克制", 22, ArtLib.Hex("FFE9B2"), TextAnchor.MiddleCenter, true, true);

            // 中右沙漏倒计时（ic_hourglass + 粗墨大号数字）
            var timerBox = UiTokens.MakeRect("BossTimerBox", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(106f, 8f), new Vector2(138f, 44f));
            UiTokens.AddIcon(timerBox, "Hourglass", UiTokens.UiSprite("ic_hourglass"), new Vector2(0.5f, 0.5f), new Vector2(-34f, 0f), new Vector2(36f, 36f));
            _txtBossTimer = UiTokens.AddText(
                UiTokens.MakeRect("Sec", timerBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20f, 0f), new Vector2(86f, 40f)),
                "40", 28, ArtLib.Hex("FFF9E6"), TextAnchor.MiddleLeft, true, true, true);

            _bossBarPanel.SetActive(false);

            // 妖窟秘境顶部横幅（古木横匾 + 漫画朱砂退出钮）
            var dPanel = UiTokens.MakeRect("DungeonBarPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -242f), new Vector2(860f, 76f));
            dPanel.pivot = new Vector2(0.5f, 1f);
            _dungeonBarRt = dPanel;
            UiTokens.AddImage(dPanel, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtDungeonInfo = UiTokens.AddText(
                UiTokens.MakeRect("DInfo", dPanel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(610f, 52f)),
                "妖窟秘境挑战中", 24, ArtLib.Hex("9CF2FF"), TextAnchor.MiddleLeft, true, true);
            _txtDungeonInfo.rectTransform.pivot = new Vector2(0f, 0.5f);

            UiTokens.MakeComicButton(dPanel, "ExitDungeon", new Vector2(1f, 0.5f), new Vector2(-108f, 0f), new Vector2(174f, 54f),
                "退出秘境", UiBtnStyle.Crimson, 22, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    _sim.ExitDungeonToCampaign();
                    RefreshAll(false);
                });
            _dungeonBarPanel = dPanel.gameObject;
            _dungeonBarPanel.SetActive(false);
        }

        // ==================== 3. 下半屏商业级操作区（石砖经验带 + 暖革技能带 + 宣纸12格 + 任务徽章带 + 6+1祭坛底栏） ====================

        void BuildBottomPanel(RectTransform root)
        {
            const float totalH = 872f;
            var bottom = UiTokens.MakeRect("BottomPanel", root, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, totalH));
            bottom.pivot = new Vector2(0.5f, 0f);
            _bottomPanelRt = bottom;
            UiTokens.AddImage(bottom, ArtLib.WhiteRect, UiTokens.InkDark);

            // ----- A. 顶部雕刻石砖经验分隔带（高 70px，清晰 26px 等级与 23px 工具芯片） -----
            var expBand = UiTokens.MakeRect("ExpBand", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 70f));
            expBand.pivot = new Vector2(0.5f, 1f);
            _expBandGo = expBand.gameObject;
            UiTokens.AddImage(expBand, ArtLib.WhiteRect, ArtLib.Hex("231B15"));

            // 雕刻青石砖底边饰条
            var topStone = UiTokens.MakeStoneTrim(expBand, "TopStoneTrim", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), 12f);
            topStone.rectTransform.pivot = new Vector2(0.5f, 0f);

            // 左侧方章等级牌（64×44，26px 粗体数字）
            var expLvBox = UiTokens.MakeRect("ExpLv", expBand, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -6f), new Vector2(64f, 44f));
            expLvBox.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(expLvBox, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("749C42"));
            _txtExpLv = UiTokens.AddText(expLvBox, "1", 26, ArtLib.Hex("FFFDE6"), TextAnchor.MiddleCenter, true, true, true);

            // 中段粗墨光泽绿色经验条（高 34px，23px 读数，右侧留给 暂停 + 倍速 + 流派快切）
            var expFrame = UiTokens.MakeRect("ExpFrame", expBand, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -11f), new Vector2(0f, 34f));
            expFrame.pivot = new Vector2(0.5f, 1f);
            expFrame.offsetMin = new Vector2(86f, expFrame.offsetMin.y);
            expFrame.offsetMax = new Vector2(-434f, expFrame.offsetMax.y);
            UiTokens.AddImage(expFrame, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var expIn = UiTokens.MakeStretch("ExpIn", expFrame, 3f, 3f, 3f, 3f);
            _expFill = MakeGlossFillBar(expIn, "ExpFill", ArtLib.Hex("6AD945"));
            _txtExpVal = UiTokens.AddText(expFrame, "0/105", 23, Color.white, TextAnchor.MiddleCenter, true, true, true);

            // 右端工具芯片：暂停/继续 + 倍速 ×1/×2 + 流派快切（56px 达标拇指热区 + 23px 大字，底缘齐平石砖饰条之上）
            var pauseRt = UiTokens.MakeRect("PauseChip", expBand, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-316f, -2f), new Vector2(106f, 56f));
            pauseRt.pivot = new Vector2(1f, 1f);
            _imgPauseBg = UiTokens.AddImage(pauseRt, UiTokens.UiSprite("ui_btn_stone"), Color.white, true);
            _txtPauseBtn = UiTokens.AddText(pauseRt, "暂 停", 23, Color.white, TextAnchor.MiddleCenter, true, true);
            pauseRt.gameObject.AddComponent<UiPressScale>();
            pauseRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_session == null) return;
                bool nowPaused = _session.ToggleBattlePaused();
                ProceduralSfx.I?.Play("click", 0.5f);
                TriggerForgeFeed(nowPaused ? "战斗已暂停，可从容调整技能与装备" : "战斗已继续！");
                RefreshAll(false);
            });

            var spdRt = UiTokens.MakeRect("SpeedChip", expBand, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-182f, -2f), new Vector2(126f, 56f));
            spdRt.pivot = new Vector2(1f, 1f);
            _imgSpeedBg = UiTokens.AddImage(spdRt, UiTokens.UiSprite("ui_btn_jade"), Color.white, true);
            _txtSpeedBtn = UiTokens.AddText(spdRt, "×1 速", 23, Color.white, TextAnchor.MiddleCenter, true, true);
            spdRt.gameObject.AddComponent<UiPressScale>();
            spdRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_session == null) return;
                if (_session.TryToggleBattleSpeed2x(out bool needsPriv))
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    RefreshAll(false);
                }
                else if (needsPriv)
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    RewardGate.RequestReward("auto_privilege", () =>
                    {
                        _session.RecordAdWatched("auto_privilege");
                        _session.ApplyAutoSettings(s => s.SpeedScale = 2.0f);
                        ProceduralSfx.I?.Play("levelup", 0.72f);
                        TriggerForgeFeed("已解锁 30 分钟 2.0× 战斗倍速！（累计观影 3 次永久解锁）");
                        RefreshAll(false);
                    });
                }
            });

            var preRt = UiTokens.MakeRect("PresetChip", expBand, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -2f), new Vector2(158f, 56f));
            preRt.pivot = new Vector2(1f, 1f);
            _imgPresetBg = UiTokens.AddImage(preRt, UiTokens.UiSprite("ui_btn_crimson"), Color.white, true);
            _txtPresetBtn = UiTokens.AddText(preRt, "狂刃流派", 23, ArtLib.Hex("FFF6D8"), TextAnchor.MiddleCenter, true, true);
            preRt.gameObject.AddComponent<UiPressScale>();
            preRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                if (_session != null)
                {
                    int next = (_session.Profile.ActiveSpecIndex + 1) % 3;
                    _session.SwitchActiveSpec(next);
                }
                RefreshAll(false);
            });

            // ----- B. 暖革质感 5 技能大圆章带（140×140 紧密排布消除空档） + 右端双环旋转光圈【自动战斗】章（126×126） -----
            var skillRow = UiTokens.MakeRect("SkillRow", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -70f), new Vector2(0f, 152f));
            skillRow.pivot = new Vector2(0.5f, 1f);
            _skillRowGo = skillRow.gameObject;
            UiTokens.AddImage(skillRow, UiTokens.UiSprite("ui_skill_belt_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Sliced);

            // 贯穿 5 枚古铜技能座的暗铜连链
            var chain = UiTokens.MakeRect("SkillChain", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(72f, 13f), new Vector2(686f, 10f));
            chain.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(chain, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("594430"));

            int skCount = _sim.Skills.Count;
            _skillCdOverlays = new Image[skCount];
            _skillCdTexts = new Text[skCount];
            _skillGlowRings = new Image[skCount];
            _skillIcons = new Image[skCount];
            _skillLocks = new GameObject[skCount];
            _skillNames = new Text[skCount];

            for (int i = 0; i < skCount; i++)
            {
                int idx = i;
                var sk = _sim.Skills[i];
                float cx = 86f + i * 166f;

                var slot = UiTokens.MakeRect($"Skill_{i}", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(cx, 0f), new Vector2(146f, 148f));
                slot.pivot = new Vector2(0.5f, 0.5f);

                // 怒气就绪动态鎏金外晕（聚焦在上半圆章中心 y=+13，底缘留给 23px 技能名零溢出！）
                var glowRt = UiTokens.MakeRect("Glow", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 13f), new Vector2(134f, 134f));
                _skillGlowRings[i] = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.82f, 0.25f, 0f), false, Image.Type.Simple);

                // 四向尖饰古铜圆章底座（122×122 稳居中上，与底名完全分离零碰撞）
                var sockRt = UiTokens.MakeRect("Socket", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 13f), new Vector2(122f, 122f));
                UiTokens.AddImage(sockRt, UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);

                // 内嵌圆形遮罩 + 5 枚全手绘国潮回纹技能圆章
                var maskRt = UiTokens.MakeRect("IconMask", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 13f), new Vector2(98f, 98f));
                UiTokens.AddImage(maskRt, ArtLib.CircleSoft, Color.white, false, Image.Type.Simple);
                maskRt.gameObject.AddComponent<Mask>().showMaskGraphic = false;

                var iconSp = ArtLib.Load(sk.IconKey);
                if (iconSp != null)
                {
                    var icRt = UiTokens.MakeRect("Icon", maskRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f));
                    var imgIc = UiTokens.AddImage(icRt, iconSp, Color.white, false, Image.Type.Simple);
                    imgIc.preserveAspect = true;
                    _skillIcons[i] = imgIc;
                }
                else
                {
                    var icRt = UiTokens.MakeStretch("IconFallback", maskRt);
                    _skillIcons[i] = UiTokens.AddImage(icRt, ArtLib.WhiteRect, ArtLib.Hex("3B2D22"));
                    UiTokens.AddText(icRt, sk.Name.Substring(0, 1), 34, ArtLib.Hex("FFE696"), TextAnchor.MiddleCenter, true, true);
                }

                // 冷却暗影遮罩 + 清晰冷却秒数读数（让每个技能的自动轮换节拍一目了然！）
                var cdRt = UiTokens.MakeStretch("CdMask", maskRt);
                var cdImg = UiTokens.AddImage(cdRt, ArtLib.WhiteRect, new Color(0.06f, 0.04f, 0.02f, 0.72f), false, Image.Type.Filled);
                cdImg.fillMethod = Image.FillMethod.Vertical;
                cdImg.fillOrigin = 0;
                cdImg.fillAmount = 0f;
                _skillCdOverlays[i] = cdImg;
                _skillCdTexts[i] = UiTokens.AddText(maskRt, "", 28, ArtLib.Hex("FFF6CC"), TextAnchor.MiddleCenter, true, true, true);
                _skillCdTexts[i].enabled = false;

                // 技能渐进解锁标（未解锁时显示 3级 / 5级 / 2关 / 3关，清晰呈现从零逐步成长梯次！）
                GameSession.GetSkillUnlockRequirement(sk.Id, out _, out _, out string skLockTag);
                _skillLocks[i] = BuildLockPill(slot, string.IsNullOrEmpty(skLockTag) ? "锁定" : skLockTag, new Vector2(0f, 13f));

                // 技能名稳落父框底边内（23px 粗墨描边，0px 溢出！）
                var nmRt = UiTokens.MakeRect("Name", slot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(146f, 30f));
                nmRt.pivot = new Vector2(0.5f, 0f);
                _skillNames[i] = UiTokens.AddText(nmRt, sk.Name, 23, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

                slot.gameObject.AddComponent<UiPressScale>();
                slot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (!_sim.Skills[idx].Unlocked)
                    {
                        ProceduralSfx.I?.Play("click", 0.45f);
                        GameSession.GetSkillUnlockRequirement((SkillId)idx, out int reqLv, out int reqSt, out _);
                        string cond = reqSt > 0 ? $"升至 {reqLv} 级或通关第 {reqSt} 关" : $"升至 {reqLv} 级";
                        TriggerForgeFeed($"{cond}解锁技能【{_sim.Skills[idx].Name}】");
                        return;
                    }
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _sim.TryCastSkill((SkillId)idx, true);
                });
            }

            // 技能带最右侧：136×148 自动战斗圆章 + 双轨持续旋转流光圈与彗星光点（任意 0~360° 旋转角均与上下标签/芯片 0 碰撞！）
            var autoSocket = UiTokens.MakeRect("AutoBattleWheel", skillRow, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, 0f), new Vector2(136f, 148f));
            autoSocket.pivot = new Vector2(0.5f, 0.5f);
            var autoCenterOffset = new Vector2(0f, 19f);
            var autoGlowRt = UiTokens.MakeRect("AutoGlow", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(124f, 124f));
            _autoWheelGlow = UiTokens.AddImage(autoGlowRt, ArtLib.CircleSoft, new Color(0.35f, 1f, 0.62f, 0.42f), false, Image.Type.Simple);

            // 底圈与图标底座（82×82），外围套 88×88 / 80×80 双轨旋转光环（45° 旋转外包圆仍严格 > AutoLbl 顶缘且远离上方芯片！）
            var autoBgRt = UiTokens.MakeRect("AutoBg", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(82f, 82f));
            UiTokens.AddImage(autoBgRt, UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);

            // 外轨主旋转光环（径向 360° 68% 弧段高速顺时针旋转！）
            _autoOrbitRingARt = UiTokens.MakeRect("AutoOrbitRingA", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(88f, 88f));
            _autoOrbitRingA = UiTokens.AddImage(_autoOrbitRingARt, ArtLib.CircleRing, ArtLib.Hex("5EFFA8"), false, Image.Type.Filled);
            _autoOrbitRingA.fillMethod = Image.FillMethod.Radial360;
            _autoOrbitRingA.fillOrigin = (int)Image.Origin360.Top;
            _autoOrbitRingA.fillClockwise = true;
            _autoOrbitRingA.fillAmount = 0.68f;

            // 内轨反向高亮弧（36% 亮金白弧逆时针交错流转！）
            _autoOrbitRingBRt = UiTokens.MakeRect("AutoOrbitRingB", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(80f, 80f));
            _autoOrbitRingB = UiTokens.AddImage(_autoOrbitRingBRt, ArtLib.CircleRing, new Color(1f, 0.96f, 0.72f, 0.92f), false, Image.Type.Filled);
            _autoOrbitRingB.fillMethod = Image.FillMethod.Radial360;
            _autoOrbitRingB.fillOrigin = (int)Image.Origin360.Bottom;
            _autoOrbitRingB.fillClockwise = false;
            _autoOrbitRingB.fillAmount = 0.36f;

            // 绕环追逐的高亮彗星光点（内嵌于 88px 环顶缘，360° 全程清晰且零碰撞！）
            _autoOrbitSparkRt = UiTokens.MakeRect("AutoOrbitSparkHolder", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(88f, 88f));
            var sparkDotRt = UiTokens.MakeRect("AutoOrbitSpark", _autoOrbitSparkRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -5f), new Vector2(14f, 14f));
            _autoOrbitSpark = UiTokens.AddImage(sparkDotRt, ArtLib.CircleSoft, Color.white, false, Image.Type.Simple);

            _autoWheelRt = UiTokens.MakeRect("GearIcon", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(54f, 54f));
            _autoWheelIcon = UiTokens.AddImage(_autoWheelRt, UiTokens.UiSprite("badge_auto"), Color.white, false, Image.Type.Simple);
            _autoWheelIcon.preserveAspect = true;
            _autoWheelDot = UiTokens.MakeRedDot(autoSocket, new Vector2(-6f, -6f), 22f);
            _autoLock = BuildLockPill(autoSocket, "2关", autoCenterOffset);
            var autoLblRt = UiTokens.MakeRect("AutoLbl", autoSocket, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(136f, 27f));
            autoLblRt.pivot = new Vector2(0.5f, 0f);
            _txtAutoWheel = UiTokens.AddText(autoLblRt, "自动中", 22, ArtLib.Hex("7CFFB2"), TextAnchor.MiddleCenter, true, true);
            autoSocket.gameObject.AddComponent<UiPressScale>();
            autoSocket.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _router?.ToggleDrawer(DrawerKind.AutoSettings);
            });

            // ----- C. 宣纸纹理 12 格全幅装备面板（高 360px，左右边距仅 14/6px 紧贴排布消除空档！） -----
            var gearArea = UiTokens.MakeRect("GearArea", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -222f), new Vector2(0f, 360f));
            gearArea.pivot = new Vector2(0.5f, 1f);
            _gearAreaGo = gearArea.gameObject;
            UiTokens.AddImage(gearArea, UiTokens.UiSprite("ui_parchment_gear_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Sliced);

            // 左侧大重剑纵槽（184 × 336）
            CreateEquipSlotBox(gearArea, EquipSlot.Weapon, new Vector2(14f, -12f), new Vector2(184f, 336f));

            EquipSlot[] row1 = { EquipSlot.Helmet, EquipSlot.Chest, EquipSlot.Shoulder, EquipSlot.Gloves, EquipSlot.Boots, EquipSlot.Wing };
            EquipSlot[] row2 = { EquipSlot.Belt, EquipSlot.Necklace, EquipSlot.Ring, EquipSlot.Earring, EquipSlot.Charm };

            float startX = 206f;
            float cellW = 138f;
            float gap = 8f;
            for (int i = 0; i < row1.Length; i++)
                CreateEquipSlotBox(gearArea, row1[i], new Vector2(startX + i * (cellW + gap), -12f), new Vector2(cellW, 164f));
            for (int i = 0; i < row2.Length; i++)
            {
                float w = i == 4 ? cellW * 2f + gap : cellW;
                CreateEquipSlotBox(gearArea, row2[i], new Vector2(startX + i * (cellW + gap), -184f), new Vector2(w, 164f));
            }

            // ----- D. 主线宣纸任务带（满宽紧排零空档：左 52px 战报 + 350×106 大号主线卡 | 中央魂晶核心 | 右侧 120×104 演武场/境界 + 142×110 世界之树！） -----
            var questStrip = UiTokens.MakeRect("QuestStrip", bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 172f), new Vector2(0f, 118f));
            questStrip.pivot = new Vector2(0.5f, 0f);
            _questStripRt = questStrip;
            UiTokens.AddImage(questStrip, UiTokens.UiSprite("ui_quest_strip_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Sliced);

            // 左侧 Tier 1：加宽加高主线任务羊皮卷行动卡（x=70..420、高 106px，27px 醒目任务标题！）
            var questRimRt = UiTokens.MakeRect("MainQuestFocusRim", questStrip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(67f, 1f), new Vector2(356f, 112f));
            questRimRt.pivot = new Vector2(0f, 0.5f);
            _questFocusRim = UiTokens.AddImage(questRimRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.58f, 0.44f, 0.24f, 0.72f));

            var questBtnRt = UiTokens.MakeRect("MainQuestBar", questStrip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(70f, 1f), new Vector2(350f, 106f));
            questBtnRt.pivot = new Vector2(0f, 0.5f);
            _questBtnRt = questBtnRt;
            _questBarBg = UiTokens.AddImage(questBtnRt, UiTokens.UiSprite("ui_quest_ribbon"), Color.white, true);

            // 任务左侧奖励图标小格
            var qIcBox = UiTokens.MakeRect("QRewardBox", questBtnRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(74f, 74f));
            qIcBox.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(qIcBox, UiTokens.UiSprite("ui_slot_empty"), Color.white);
            _questRewardIcon = UiTokens.AddIcon(qIcBox, "QIcon", UiTokens.UiSprite("ic_soul"), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(42f, 42f));
            _txtQuestRewardAmt = UiTokens.AddText(
                UiTokens.MakeRect("QAmt", qIcBox, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-4f, 1f), new Vector2(64f, 26f)),
                "4", 22, Color.white, TextAnchor.LowerRight, true, true, true);
            _txtQuestRewardAmt.rectTransform.pivot = new Vector2(1f, 0f);

            _txtQuestTitle = UiTokens.AddText(
                UiTokens.MakeRect("QTitle", questBtnRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(88f, -12f), new Vector2(-94f, 40f)),
                "主线任务加载中...", 24, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            _txtQuestTitle.rectTransform.pivot = new Vector2(0f, 1f);

            _txtQuestProg = UiTokens.AddText(
                UiTokens.MakeRect("QProg", questBtnRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(92f, 10f), new Vector2(-98f, 38f)),
                "(0/5)", 24, ArtLib.Hex("8B1B15"), TextAnchor.MiddleLeft, false, true);
            _txtQuestProg.rectTransform.pivot = new Vector2(0f, 0f);
            _questRedDot = UiTokens.MakeRedDot(questBtnRt, new Vector2(-4f, -4f), 26f);

            questBtnRt.gameObject.AddComponent<UiPressScale>();
            questBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_session != null && _session.CanClaimCurrentQuest())
                {
                    var q = _session.CurrentQuest;
                    if (_session.ClaimCurrentQuest())
                    {
                        ProceduralSfx.I?.Play("levelup", 0.78f);
                        if (q != null) TriggerRewardToast(q.RewardCurrency, q.RewardAmount, CurrencyShortName(q.RewardCurrency));
                        RefreshAll(true);
                    }
                }
                else
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    var q = _session?.CurrentQuest;
                    if (q == null) return;
                    if (q.GoalType == QuestGoalType.ClearStage)
                    {
                        if (_session.CanChallengeCurrentStageBoss(out string reason))
                            _router?.OpenDrawer(DrawerKind.BossPreview);
                        else
                            TriggerForgeFeed(reason);
                    }
                    else if (GameSession.GetQuestTargetRoute(q, out int reqFeat, out int drawerId, out _))
                    {
                        if (reqFeat < 0 || CheckFeatureUnlockedOrToast((FeatureId)reqFeat))
                        {
                            var kind = (DrawerKind)drawerId;
                            _drawerHost?.PrepareSmartTabForDrawer(kind);
                            _router?.OpenDrawer(kind);
                        }
                    }
                    else
                    {
                        TriggerForgeFeed($"当前主线：{q.Title}（自动战斗推进中）");
                    }
                }
            });

            // 最左侧紧凑战报气泡章（56×56 达标热区，x=8..64 留 3px 安全缝距主线框）
            var chatBtn = UiTokens.MakeRect("ChatBubbleBtn", questStrip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 1f), new Vector2(56f, 56f));
            chatBtn.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(chatBtn, UiTokens.UiSprite("ui_chat_btn"), Color.white, true, Image.Type.Simple).preserveAspect = true;
            chatBtn.gameObject.AddComponent<UiPressScale>();
            chatBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenChronicleLogModal();
            });

            // 右侧 3 枚放大成长纹章（填满右侧空间零空档：演武场/凡胎 120×104 图标 60px < 世界之树 142×110 图标 68px 暖金高亮！）
            BuildHeraldicBadge(questStrip, "ArenaBadge", 724f, 120f, 104f, 60f, false, "badge_arena", "演武场", "5关", out _, out _arenaCrest, out _arenaBadgeDot, out _, out _arenaLock, out _, () =>
            {
                if (!CheckFeatureUnlockedOrToast(FeatureId.Arena)) return;
                ProceduralSfx.I?.Play("click", 0.5f);
                _router?.ToggleDrawer(DrawerKind.Arena);
            });

            BuildHeraldicBadge(questStrip, "RealmBadge", 852f, 120f, 104f, 60f, false, "badge_realm", "头衔", "强化", out _txtRealmBadge, out _realmCrest, out _realmBadgeDot, out _, out _realmLock, out _, () =>
            {
                if (!CheckFeatureUnlockedOrToast(FeatureId.Realm)) return;
                ProceduralSfx.I?.Play("click", 0.5f);
                _router?.ToggleDrawer(DrawerKind.Realm);
            });

            BuildHeraldicBadge(questStrip, "WorldTreeBadge", 995f, 142f, 110f, 68f, true, "badge_worldtree", "树 Lv.1", "任务3", out _txtTreeLvBadge, out _treeCrest, out _treeBadgeDot, out _treeBadgeGlow, out _treeLock, out _worldTreeBadgeRt, () =>
            {
                if (!CheckFeatureUnlockedOrToast(FeatureId.Furnace)) return;
                ProceduralSfx.I?.Play("click", 0.55f);
                _router?.ToggleDrawer(DrawerKind.WorldTree);
            });
            if (_txtTreeLvBadge != null)
            {
                _txtTreeLvBadge.color = ArtLib.Hex("FFE97A");
                _txtTreeLvBadge.fontSize = 24;
            }

            // ----- E. 雕刻古木石砖 6+1 满宽底部主导航栏（高 172px：6 大殿堂卡 136×150 图标 88px 28px 大字 + 中央魂晶能量核心，彻底消除底栏空隙！） -----
            var dock = UiTokens.MakeRect("BottomDock", bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 172f));
            dock.pivot = new Vector2(0.5f, 0f);
            _bottomDockRt = dock;
            UiTokens.AddImage(dock, UiTokens.UiSprite("ui_dock_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Sliced);

            // 顶缘雕刻石砖分隔带
            var dockStone = UiTokens.MakeStoneTrim(dock, "DockStoneTrim", new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, 16f);
            dockStone.rectTransform.pivot = new Vector2(0.5f, 1f);

            // 6 枚大号满宽主殿堂导航卡（136×150，图标 88×88，28px 醒目大字！）
            string[] navNames = { "宗门", "剑灵", "武学", "秘境", "仙盟", "坊市" };
            string[] navIconKeys = { "nav_sect", "nav_spirit", "nav_martial", "nav_dungeon", "nav_guild", "nav_shop" };
            string[] navLockTags = { "4关", "树4级", "1关", "3关", "6关", "任务13" };
            FeatureId[] navFeatures = { FeatureId.SectHall, FeatureId.SpiritCabinet, FeatureId.MartialHall, FeatureId.Dungeon, FeatureId.Guild, FeatureId.Shop };
            DrawerKind[] navKinds = { DrawerKind.Sect, DrawerKind.Spirit, DrawerKind.Martial, DrawerKind.Dungeon, DrawerKind.Guild, DrawerKind.Shop };
            float[] navXs = { 74f, 214f, 354f, 726f, 866f, 1006f };

            for (int i = 0; i < 6; i++)
            {
                var kind = navKinds[i];
                var feat = navFeatures[i];
                var btnRt = UiTokens.MakeRect($"Nav_{navNames[i]}", dock, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(navXs[i], 82f), new Vector2(136f, 150f));
                btnRt.pivot = new Vector2(0.5f, 0.5f);
                _navBtnRts[i] = btnRt;
                if (i == 2) _martialNavRt = btnRt;
                UiTokens.AddImage(btnRt, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);

                // 古铜微浮雕独立按钮槽底：清晰界定大号可交互热区
                var tileRt = UiTokens.MakeStretch("TileBg", btnRt, 2f, 4f, 2f, 6f);
                _navTileBgs[i] = UiTokens.AddImage(tileRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.28f, 0.21f, 0.15f, 0.84f));

                var glowRt = UiTokens.MakeRect("ActiveGlow", btnRt, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(136f, 136f));
                _navGlows[i] = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.78f, 0.25f, 0f), false, Image.Type.Simple);

                _navIcons[i] = UiTokens.AddIcon(btnRt, "Icon", UiTokens.UiSprite(navIconKeys[i]), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(88f, 88f));
                _navLabels[i] = UiTokens.AddText(
                    UiTokens.MakeRect("Label", btnRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(130f, 36f)),
                    navNames[i], 28, ArtLib.Hex("FFF3D6"), TextAnchor.MiddleCenter, true, true);
                _navDots[i] = UiTokens.MakeRedDot(btnRt, new Vector2(-8f, -10f), 24f);
                _navLocks[i] = BuildLockPill(btnRt, navLockTags[i], new Vector2(0f, 18f));

                btnRt.gameObject.AddComponent<UiPressScale>();
                btnRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (!CheckFeatureUnlockedOrToast(feat)) return;
                    ProceduralSfx.I?.Play("click", 0.5f);
                    if (_router != null && _router.CurrentDrawer != kind)
                        _drawerHost?.PrepareSmartTabForDrawer(kind);
                    _router?.ToggleDrawer(kind);
                });
            }

            // 中央核心锚点：【魂晶】战斗爆装能量核心（236×236 与两侧大钮严密对齐零重叠，27px 清晰魂晶读数！）
            var altarRoot = UiTokens.MakeRect("SoulCrystalAltar", dock, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(236f, 236f));
            altarRoot.pivot = new Vector2(0.5f, 0.5f);
            _soulOrbRt = altarRoot;

            var glowOrb = UiTokens.MakeRect("SoulGlow", altarRoot, new Vector2(0.5f, 0.495f), new Vector2(0.5f, 0.495f), Vector2.zero, new Vector2(166f, 166f));
            _soulGlowImg = UiTokens.AddImage(glowOrb, ArtLib.CircleSoft, new Color(0.42f, 0.56f, 1f, 0.55f), false, Image.Type.Simple);

            var orbMask = UiTokens.MakeRect("SoulOrbMask", altarRoot, new Vector2(0.5f, 0.495f), new Vector2(0.5f, 0.495f), Vector2.zero, new Vector2(114f, 114f));
            UiTokens.AddImage(orbMask, ArtLib.CircleSoft, Color.white, false, Image.Type.Simple);
            orbMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            var orbSpin = UiTokens.MakeRect("SoulOrbSpin", orbMask, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f));
            _soulOrbSpinRt = orbSpin;
            UiTokens.AddIcon(orbSpin, "Orb", UiTokens.UiSprite("ui_soul_crystal_orb"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f));

            // 雕龙云纹石金底座框叠加在球外缘（中央镂空金环完美框住魂晶球！）
            UiTokens.AddImage(UiTokens.MakeStretch("Pedestal", altarRoot), UiTokens.UiSprite("ui_furnace_pedestal"), Color.white, true, Image.Type.Simple).preserveAspect = true;
            _soulNavDot = UiTokens.MakeRedDot(altarRoot, new Vector2(-28f, -24f), 26f);

            // 底座正下方魂晶能量铭牌（208×52、27px 大号读数，真机清晰聚焦！）
            var cntPill = UiTokens.MakeRect("SoulCountPill", altarRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -2f), new Vector2(208f, 52f));
            cntPill.pivot = new Vector2(0.5f, 0f);
            _soulPillBg = UiTokens.AddImage(cntPill, UiTokens.UiSprite("ui_bar_frame"), new Color(0.24f, 0.17f, 0.12f, 0.96f));
            UiTokens.AddIcon(cntPill, "PillSoulIc", UiTokens.UiSprite("ic_soul"), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(36f, 36f));
            var cntTxtRt = UiTokens.MakeRect("SoulCount", cntPill, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(18f, 0f), new Vector2(-52f, 40f));
            _txtSoulCount = UiTokens.AddText(
                cntTxtRt,
                "魂晶 8", 27, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true, false);
            _soulCountOutline = _txtSoulCount.GetComponent<Outline>();

            altarRoot.gameObject.AddComponent<Button>().onClick.AddListener(OnClickSoulCrystalOrb);

            // 子殿堂态中央返回按钮：【返回战斗】（186×150、27px 大字！）
            var retBtn = UiTokens.MakeRect("ReturnBattleDockBtn", dock, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(186f, 150f));
            retBtn.pivot = new Vector2(0.5f, 0.5f);
            _returnBattleRt = retBtn;
            UiTokens.AddImage(retBtn, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);
            var retGlow = UiTokens.MakeRect("RetGlow", retBtn, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(130f, 130f));
            UiTokens.AddImage(retGlow, ArtLib.CircleSoft, new Color(1f, 0.78f, 0.28f, 0.48f), false, Image.Type.Simple);
            var retSock = UiTokens.MakeRect("RetSocket", retBtn, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(104f, 104f));
            UiTokens.AddImage(retSock, UiTokens.UiSprite("ui_skill_socket"), Color.white, false, Image.Type.Simple);
            UiTokens.AddIcon(retSock, "Swd", UiTokens.UiSprite("ic_power_swords"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(68f, 68f));
            UiTokens.AddText(
                UiTokens.MakeRect("Label", retBtn, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(170f, 36f)),
                "返回战斗", 27, ArtLib.Hex("FFE67C"), TextAnchor.MiddleCenter, true, true);
            retBtn.gameObject.AddComponent<UiPressScale>();
            retBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.HideSubModal();
                _router?.CloseDrawer();
            });
            retBtn.gameObject.SetActive(false);
        }

        void OnClickSoulCrystalOrb()
        {
            if (_session == null) return;
            // 若当前处于任意子殿堂/弹窗，点击底栏中央仅关闭页面返回主战斗！
            if (_router != null && _router.CurrentDrawer != DrawerKind.None)
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.HideSubModal();
                _router.CloseDrawer();
                return;
            }
            // 对标《无尽宝藏》《英雄没有闪》核心体验法则：
            // 装备 100% 由战斗打怪实时掉落并呈交选择，底部中央【魂晶】大球为被动战斗爆装能量核，
            // 主界面点击魂晶无凭空出装、无分解弹窗、不打断当前战斗！
        }

        void BuildHeraldicBadge(RectTransform parent, string name, float x, float width, float height, float iconSize, bool highlightGoldRim,
            string iconKey, string label, string lockTag,
            out Text outLabel, out Image outCrest, out Image outDot, out Image outGlow, out GameObject outLock, out RectTransform outRt, Action onClick)
        {
            // 古铜立体浮雕按钮卡座（支持 Tier 2.5 世界之树 124×98 与 Tier 3 次级徽章 98×86 清晰尺寸分层！）
            var rt = UiTokens.MakeRect(name, parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 1f), new Vector2(width, height));
            rt.pivot = new Vector2(0.5f, 0.5f);
            outRt = rt;
            Color frameCol = highlightGoldRim ? new Color(0.56f, 0.40f, 0.18f, 0.96f) : new Color(0.25f, 0.18f, 0.13f, 0.90f);
            UiTokens.AddImage(rt, UiTokens.UiSprite("ui_bar_frame"), frameCol, true);
            UiTokens.AddImage(UiTokens.MakeStretch("InBg", rt, 4f, 4f, 4f, 4f), ArtLib.WhiteRect, new Color(0.15f, 0.11f, 0.08f, 0.78f));

            var glowRt = UiTokens.MakeRect("Glow", rt, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(width * 0.90f, width * 0.90f));
            outGlow = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.72f, 0.22f, 0f), false, Image.Type.Simple);

            outCrest = UiTokens.AddIcon(rt, "Crest", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(iconSize, iconSize));
            outLabel = UiTokens.AddText(
                UiTokens.MakeRect("Lbl", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(width - 4f, 30f)),
                label, 23, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);
            outDot = UiTokens.MakeRedDot(rt, new Vector2(-4f, -4f), 22f);
            // 解锁条件标稳居上半图标区，绝不压盖底部名称！
            outLock = BuildLockPill(rt, lockTag, new Vector2(0f, 14f));

            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
        }

        static GameObject BuildLockPill(RectTransform parent, string hintText, Vector2 offset)
        {
            var pill = UiTokens.MakeRect("LockPill", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), offset, new Vector2(100f, 36f));
            UiTokens.AddImage(pill, UiTokens.UiSprite("ui_bar_frame"), new Color(0.10f, 0.08f, 0.06f, 0.94f));
            UiTokens.AddText(pill, hintText, 22, ArtLib.Hex("E8D5B0"), TextAnchor.MiddleCenter, true, true);
            pill.gameObject.SetActive(false);
            return pill.gameObject;
        }

        bool CheckFeatureUnlockedOrToast(FeatureId id)
        {
            if (_session == null || _session.IsFeatureUnlocked(id)) return true;
            ProceduralSfx.I?.Play("click", 0.45f);
            GameSession.GetFeatureDetailInfo(id, out string nm, out string hint, out _, out string b1, out _, out _);
            TriggerForgeFeed($"【{nm}】{hint}解锁：{b1}");
            return false;
        }

        void BuildFtueGuideOverlay(RectTransform root)
        {
            // 1. 非阻塞流光引导层（全屏零拦截；采用外沿四边镂空鎏金聚焦框，包裹目标外缘永不压盖按钮文字！）
            _ftueGuideRoot = UiTokens.MakeStretch("FtueGuide", root);
            var cg = _ftueGuideRoot.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            _ftueRingRt = UiTokens.MakeRect("GuideFrame", _ftueGuideRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128f, 128f));
            Color goldEdge = ArtLib.Hex("FFE252");
            var edgeT = UiTokens.MakeRect("EdgeTop", _ftueRingRt, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 5f));
            edgeT.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(edgeT, ArtLib.WhiteRect, goldEdge, false);
            var edgeB = UiTokens.MakeRect("EdgeBot", _ftueRingRt, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 5f));
            edgeB.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(edgeB, ArtLib.WhiteRect, goldEdge, false);
            var edgeL = UiTokens.MakeRect("EdgeLeft", _ftueRingRt, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f));
            edgeL.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(edgeL, ArtLib.WhiteRect, goldEdge, false);
            var edgeR = UiTokens.MakeRect("EdgeRight", _ftueRingRt, new Vector2(1f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(5f, 0f));
            edgeR.pivot = new Vector2(1f, 0.5f);
            UiTokens.AddImage(edgeR, ArtLib.WhiteRect, goldEdge, false);

            _ftueArrowRt = UiTokens.MakeRect("Arrow", _ftueGuideRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 32f));
            UiTokens.AddText(_ftueArrowRt, "▼", 26, goldEdge, TextAnchor.MiddleCenter, true, true);
            _ftueArrowRt.gameObject.SetActive(false);

            _ftuePillRt = UiTokens.MakeRect("TipPill", _ftueGuideRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 856f), new Vector2(580f, 54f));
            _ftuePillRt.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(_ftuePillRt, UiTokens.UiSprite("ui_wood_header"), new Color(0.18f, 0.12f, 0.08f, 0.96f));
            _ftueGuideTxt = UiTokens.AddText(_ftuePillRt, "点击魂晶原地爆神装！", 22, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
            _ftueGuideRoot.gameObject.SetActive(false);

            // 2. 新功能解锁 · 能力展示卡（清晰交代“能干什么 + 有什么收益 + 一键前往体验”，7.5s 无操作自动收起不阻断挂机！）
            _unlockBannerRt = UiTokens.MakeRect("FeatureUnlockBanner", root, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(920f, 446f));
            _unlockBannerCg = _unlockBannerRt.gameObject.AddComponent<CanvasGroup>();
            _unlockBannerCg.blocksRaycasts = true;
            _unlockBannerCg.interactable = true;

            _unlockRaysRt = UiTokens.MakeRect("Rays", _unlockBannerRt, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(520f, 520f));
            UiTokens.AddImage(_unlockRaysRt, UiTokens.UiSprite("ui_rayburst"), new Color(1f, 0.86f, 0.36f, 0.46f), false, Image.Type.Simple);

            var card = UiTokens.MakeRect("Card", _unlockBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(852f, 386f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var hdr = UiTokens.MakeRect("UnlockHdr", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 74f));
            hdr.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtUnlockTitle = UiTokens.AddText(hdr, "★ 解锁新功能 · 世界之树 ★", 31, ArtLib.Hex("FFE98A"), TextAnchor.MiddleCenter, true, true);

            var icBox = UiTokens.MakeRect("IconBox", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -104f), new Vector2(118f, 118f));
            icBox.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(icBox, UiTokens.UiSprite("ui_slot_equipped"), ArtLib.Hex("F2C864"));
            _unlockIcon = UiTokens.AddIcon(icBox, "FeatIc", UiTokens.UiSprite("badge_worldtree"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));

            var b1Rt = UiTokens.MakeRect("Bullet1", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(174f, -96f), new Vector2(-204f, 72f));
            b1Rt.pivot = new Vector2(0f, 1f);
            _txtUnlockDesc = UiTokens.AddText(b1Rt, "· 升级世界之树，永久提升紫/橙/红/太古掉率", 23, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            _txtUnlockDesc.lineSpacing = 1.18f;

            var b2Rt = UiTokens.MakeRect("Bullet2", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(174f, -174f), new Vector2(-204f, 72f));
            b2Rt.pivot = new Vector2(0f, 1f);
            _txtUnlockBullet2 = UiTokens.AddText(b2Rt, "· 升阶冷却可用加速符或免费视频大幅缩短", 22, ArtLib.Hex("5B432C"), TextAnchor.MiddleLeft, false, false);
            _txtUnlockBullet2.lineSpacing = 1.18f;

            UiTokens.MakeComicButton(card, "DismissUnlockBtn", new Vector2(0.5f, 0f), new Vector2(-178f, 30f), new Vector2(280f, 76f),
                "稍 后 再 看", UiBtnStyle.Stone, 24, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    _unlockBannerTimer = 0f;
                    _unlockBannerRt.gameObject.SetActive(false);
                    RefreshLootModal();
                });

            UiTokens.MakeComicButton(card, "GoUnlockBtn", new Vector2(0.5f, 0f), new Vector2(178f, 30f), new Vector2(310f, 76f),
                "前 往 体 验", UiBtnStyle.Gold, 26, () =>
                {
                    ProceduralSfx.I?.Play("levelup", 0.65f);
                    var target = _unlockTargetDrawer;
                    _unlockBannerTimer = 0f;
                    _unlockBannerRt.gameObject.SetActive(false);
                    if (target != DrawerKind.None)
                    {
                        _drawerHost?.PrepareSmartTabForDrawer(target);
                        _router?.OpenDrawer(target);
                    }
                    else
                    {
                        RefreshLootModal();
                    }
                });
            _unlockBannerRt.gameObject.SetActive(false);
        }

        public void TriggerFeatureUnlockBanner(FeatureId id)
        {
            if (_unlockBannerRt == null) return;
            // 若玩家正在查看装备对比卡，绝不把装备弹窗凭空顶掉！先入队，等玩家点完穿戴/化红晶再顺滑弹出新功能展示！
            bool lootModalVisible = (_lootModalRoot != null && _lootModalRoot.activeSelf)
                || (_sim != null && _sim.ActiveModalLoot != null && (_router == null || _router.CurrentDrawer == DrawerKind.None));
            if (lootModalVisible || (_unlockBannerTimer > 0f && _unlockBannerRt.gameObject.activeSelf))
            {
                if (!_pendingUnlockQueue.Contains(id))
                    _pendingUnlockQueue.Enqueue(id);
                return;
            }
            ShowFeatureUnlockBannerNow(id);
        }

        void ShowFeatureUnlockBannerNow(FeatureId id)
        {
            if (_unlockBannerRt == null) return;
            GameSession.GetFeatureDetailInfo(id, out string nm, out _, out string iconKey, out string b1, out string b2, out int drawerId);
            _txtUnlockTitle.text = $"新功能解锁 · {nm}";
            _txtUnlockDesc.text = $"· {b1}";
            if (_txtUnlockBullet2 != null) _txtUnlockBullet2.text = $"· {b2}";
            if (_unlockIcon != null) _unlockIcon.sprite = UiTokens.UiSprite(iconKey);
            _unlockTargetDrawer = (DrawerKind)drawerId;
            // 充裕停留 18 秒且不被掉落装备抢断，确保玩家看清后再点击前往体验（亦可随时手动点按钮关闭）
            _unlockBannerTimer = 18.0f;
            _unlockBannerRt.gameObject.SetActive(true);
            _unlockBannerRt.SetAsLastSibling();
            _unlockBannerRt.localScale = Vector3.one * 1.10f;
            _unlockBannerCg.alpha = 1f;
            RefreshLootModal();
            ProceduralSfx.I?.Play("unlock", 0.88f);
        }

        void CreateEquipSlotBox(RectTransform parent, EquipSlot slot, Vector2 topLeftPos, Vector2 size)
        {
            int idx = (int)slot;
            // 采用居中枢轴，换装脉冲缩放向四周均匀展开且绝不越出手机右边界！
            var centerPos = new Vector2(topLeftPos.x + size.x * 0.5f, topLeftPos.y - size.y * 0.5f);
            var rt = UiTokens.MakeRect($"Slot_{slot}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), centerPos, size);
            rt.pivot = new Vector2(0.5f, 0.5f);
            _slotRts[idx] = rt;

            // 层 1：空槽凹印羊皮纸底 + 手绘单色装备剪影（可点击查看已穿装备详情与一键强化！）
            _slotEmptyBgs[idx] = UiTokens.AddImage(UiTokens.MakeStretch("EmptyBg", rt), UiTokens.UiSprite("ui_slot_empty"), Color.white, true);
            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_sim.Equipped[idx] != null)
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    _drawerHost?.OpenEquippedSlotInspect(slot);
                }
            });
            bool isWeapon = slot == EquipSlot.Weapon;
            bool isWide = slot == EquipSlot.Charm;
            var silSize = isWeapon ? new Vector2(size.x * 0.60f, size.y * 0.62f) : (isWide ? new Vector2(size.x * 0.66f, size.y * 0.56f) : new Vector2(size.x * 0.58f, size.y * 0.56f));
            _slotSils[idx] = UiTokens.AddIcon(rt, "Silhouette", UiTokens.UiSprite($"ui_sil_{idx}"), new Vector2(0.5f, 0.50f), Vector2.zero, silSize, new Color(1f, 1f, 1f, 0.92f));

            // 层 2：已穿戴时的水彩晕光品阶底 + 粗焦墨高光外框
            _slotEquipBgs[idx] = UiTokens.AddImage(UiTokens.MakeStretch("EquipBg", rt), UiTokens.UiSprite("ui_slot_equipped"), Color.white);
            _slotEquipBgs[idx].enabled = false;

            // 层 3：装备高清美术图标（严格避让顶部 +N 强化带 34px 与底部 N级 带 34px，零字图碰撞！）
            var iconRt = isWeapon
                ? UiTokens.MakeRect("Icon", rt, new Vector2(0.5f, 0.50f), new Vector2(0.5f, 0.50f), Vector2.zero, new Vector2(size.x * 0.84f, size.y - 84f))
                : UiTokens.MakeRect("Icon", rt, new Vector2(0.5f, 0.50f), new Vector2(0.5f, 0.50f), Vector2.zero, new Vector2(size.x - 26f, size.y - 72f));
            if (isWeapon)
                iconRt.localRotation = Quaternion.Euler(0f, 0f, -16f);
            var ic = UiTokens.AddImage(iconRt, null, Color.white, false, Image.Type.Simple);
            ic.preserveAspect = true;
            ic.enabled = false;
            _slotIcons[idx] = ic;

            // 层 4：永久锐利的焦墨描边外框（盖在图标边缘，绝不脏边）
            _slotFrames[idx] = UiTokens.AddImage(UiTokens.MakeStretch("InkFrame", rt), UiTokens.UiSprite("ui_slot_frame"), Color.white);
            _slotFrames[idx].enabled = false;

            // 层 5：净角描边等级字（放大至 24px 手机端一眼读清，零碰撞！）
            var lvRt = UiTokens.MakeRect("Lv", rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-7f, 4f), new Vector2(size.x - 12f, 28f));
            lvRt.pivot = new Vector2(1f, 0f);
            _slotLvs[idx] = UiTokens.AddText(lvRt, "", 24, Color.white, TextAnchor.LowerRight, true, true);

            // 右上强化徽标（放大至 24px 粗体鎏金！）
            var enhRt = UiTokens.MakeRect("Enh", rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-7f, -4f), new Vector2(size.x - 12f, 28f));
            enhRt.pivot = new Vector2(1f, 1f);
            _slotEnhs[idx] = UiTokens.AddText(enhRt, "", 24, ArtLib.Hex("FFE97D"), TextAnchor.UpperRight, true, true, true);
        }

        void UpdateNavHighlight(DrawerKind active)
        {
            DrawerKind[] navKinds = { DrawerKind.Sect, DrawerKind.Spirit, DrawerKind.Martial, DrawerKind.Dungeon, DrawerKind.Guild, DrawerKind.Shop };
            for (int i = 0; i < 6; i++)
            {
                bool on = navKinds[i] == active;
                if (_navGlows[i] != null)
                    _navGlows[i].color = on ? new Color(1f, 0.80f, 0.25f, 0.56f) : new Color(1f, 0.80f, 0.25f, 0f);
                if (_navIcons[i] != null)
                    _navIcons[i].rectTransform.localScale = Vector3.one * (on ? 1.12f : 1.0f);
                if (_navLabels[i] != null)
                    _navLabels[i].color = on ? ArtLib.Hex("FFE26A") : ArtLib.Hex("F5E8CE");
            }
            // 主战斗态显示完整雕龙【魂晶】大球；进入任意子殿堂时切换为完全内嵌于底栏的【战斗】返回钮（零裁切零误触）
            bool onMainBattle = active == DrawerKind.None;
            if (_soulOrbRt != null) _soulOrbRt.gameObject.SetActive(onMainBattle);
            if (_returnBattleRt != null) _returnBattleRt.gameObject.SetActive(!onMainBattle);
        }

        public Vector3 GetSlotScreenPos(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx < 0 || idx >= _slotRts.Length || _slotRts[idx] == null) return Vector3.zero;
            return _slotRts[idx].TransformPoint(_slotRts[idx].rect.center);
        }

        public void TriggerSlotPulse(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx >= 0 && idx < _slotPulseTimers.Length)
                _slotPulseTimers[idx] = 0.34f;
        }

        // ==================== 4. 独立左右双页撕边羊皮纸装备对比面板（停靠下半屏装备操作区，100% 不遮挡上方实时战斗！） ====================

        void BuildLootModal(RectTransform root)
        {
            // 精准停靠下半屏装备操作区（y=174..828，全面屏亦 <=893 < 900），顶部来源条 22px + 卡内属性大字聚焦！
            var container = UiTokens.MakeRect("LootModalRoot", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 174f), new Vector2(1054f, 654f));
            container.pivot = new Vector2(0.5f, 0f);
            _lootModalContainerRt = container;
            _lootModalRoot = container.gameObject;

            var lowerScrim = UiTokens.MakeRect("LowerFocusScrim", container, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1080f, 14f));
            UiTokens.AddImage(lowerScrim, ArtLib.WhiteRect, new Color(0.12f, 0.09f, 0.06f, 0.98f), true);
            var scrimTopGold = UiTokens.MakeRect("TopGoldLine", lowerScrim, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 4f));
            scrimTopGold.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(scrimTopGold, ArtLib.WhiteRect, ArtLib.Hex("C89B42"));

            // 顶部来源与循环指引横带
            var srcBar = UiTokens.MakeRect("LootSourceBar", container, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1030f, 34f));
            srcBar.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(srcBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.18f, 0.13f, 0.08f, 0.96f));
            _txtLootSource = UiTokens.AddText(srcBar, "★ 战斗斩妖爆装 · 强装穿戴，余装化红晶升世界之树", 22, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);

            // 左页：当前已穿戴装备独立羊皮纸卷（宽 496 × 高 540，大字号可读性拉满！）
            _oldCardRt = UiTokens.MakeRect("OldParchment", container, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -70f), new Vector2(496f, 540f));
            _oldCardRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", _oldCardRt), UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            _oldName = UiTokens.AddText(UiTokens.MakeRect("Name", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -24f), new Vector2(318f, 44f)),
                "", 30, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            _oldName.rectTransform.pivot = new Vector2(0f, 1f);

            _oldRarity = UiTokens.AddText(UiTokens.MakeRect("Rarity", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -70f), new Vector2(296f, 36f)),
                "", 24, UiTokens.TextSub, TextAnchor.MiddleLeft, false, true);
            _oldRarity.rectTransform.pivot = new Vector2(0f, 1f);

            _oldSlotLv = UiTokens.AddText(UiTokens.MakeRect("SlotLv", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -108f), new Vector2(296f, 62f)),
                "", 22, UiTokens.TextDark, TextAnchor.UpperLeft, false, false);
            _oldSlotLv.rectTransform.pivot = new Vector2(0f, 1f);

            var oldIcSlot = UiTokens.MakeRect("OldIc", _oldCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(124f, 124f));
            oldIcSlot.pivot = new Vector2(1f, 1f);
            _oldIconGlow = UiTokens.AddImage(UiTokens.MakeStretch("Glow", oldIcSlot), ArtLib.CircleSoft, new Color(0.5f, 0.5f, 0.5f, 0.34f), false, Image.Type.Simple);
            _oldIcon = UiTokens.AddIcon(oldIcSlot, "Icon", null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(106f, 106f));

            var oldBar = UiTokens.MakeRect("OldStrip", _oldCardRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(444f, 46f));
            oldBar.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(oldBar, UiTokens.UiSprite("ui_parchment_card"), new Color(0.86f, 0.80f, 0.68f, 0.94f));
            UiTokens.AddText(oldBar, "当前装备", 25, ArtLib.Hex("3D2F22"), TextAnchor.MiddleCenter, false, true);

            _oldStatNames = UiTokens.AddText(UiTokens.MakeRect("SN", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -238f), new Vector2(200f, 172f)),
                "", 27, ArtLib.Hex("4A3826"), TextAnchor.UpperLeft, false, false);
            _oldStatNames.rectTransform.pivot = new Vector2(0f, 1f);
            _oldStatNames.lineSpacing = 1.28f;

            _oldStatVals = UiTokens.AddText(UiTokens.MakeRect("SV", _oldCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -238f), new Vector2(220f, 172f)),
                "", 27, UiTokens.TextDark, TextAnchor.UpperRight, false, true);
            _oldStatVals.rectTransform.pivot = new Vector2(1f, 1f);
            _oldStatVals.lineSpacing = 1.28f;

            var oldFoot = UiTokens.MakeRect("InheritNote", _oldCardRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(444f, 48f));
            oldFoot.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(oldFoot, UiTokens.UiSprite("ui_parchment_card"), new Color(0.92f, 0.87f, 0.76f, 0.94f));
            UiTokens.AddText(oldFoot, "槽位强化等级 100% 无损继承", 22, ArtLib.Hex("4B3826"), TextAnchor.MiddleCenter, false, true);

            // 右页：新获神装独立羊皮纸卷（宽 532 × 高 608，30/32px 聚焦大字 + 88px 巨型拇指钮！）
            _newCardRt = UiTokens.MakeRect("NewParchment", container, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -40f), new Vector2(532f, 608f));
            _newCardRt.pivot = new Vector2(1f, 1f);
            var auraRt = UiTokens.MakeStretch("RarityAura", _newCardRt, -10f, -10f, -10f, -10f);
            _newCardRarityAura = UiTokens.AddImage(auraRt, ArtLib.RoundedBox, new Color(0.5f, 0.3f, 1f, 0.45f));
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", _newCardRt), UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            _newName = UiTokens.AddText(UiTokens.MakeRect("Name", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -24f), new Vector2(344f, 44f)),
                "", 30, ArtLib.Hex("1F5EA8"), TextAnchor.MiddleLeft, false, true);
            _newName.rectTransform.pivot = new Vector2(0f, 1f);

            _newRarity = UiTokens.AddText(UiTokens.MakeRect("Rarity", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -70f), new Vector2(316f, 36f)),
                "", 24, UiTokens.TextSub, TextAnchor.MiddleLeft, false, true);
            _newRarity.rectTransform.pivot = new Vector2(0f, 1f);

            _newSlotLv = UiTokens.AddText(UiTokens.MakeRect("SlotLv", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -106f), new Vector2(316f, 62f)),
                "", 22, UiTokens.TextDark, TextAnchor.UpperLeft, false, false);
            _newSlotLv.rectTransform.pivot = new Vector2(0f, 1f);

            var newIcSlot = UiTokens.MakeRect("NewIc", _newCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(128f, 128f));
            newIcSlot.pivot = new Vector2(1f, 1f);
            _newIconGlow = UiTokens.AddImage(UiTokens.MakeStretch("Glow", newIcSlot), ArtLib.CircleSoft, new Color(0.3f, 0.7f, 1f, 0.44f), false, Image.Type.Simple);
            _newIcon = UiTokens.AddIcon(newIcSlot, "Icon", null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 110f));

            // 战力增减横带（32px 粗体视觉锚点，一眼看出升/降！）
            var deltaStrip = UiTokens.MakeRect("DeltaStrip", _newCardRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -162f), new Vector2(478f, 46f));
            deltaStrip.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(deltaStrip, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.92f, 0.84f, 0.98f));
            _newPowerDelta = UiTokens.AddText(deltaStrip, "战力 +0", 32, ArtLib.Hex("12632A"), TextAnchor.MiddleCenter, false, true);

            // 左右两栏基础属性 + 独立升降箭头（27px 大号清晰数字，与下方 4 词条留足清晰呼吸间隙！）
            _newStatNames = UiTokens.AddText(UiTokens.MakeRect("SN", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -214f), new Vector2(180f, 112f)),
                "攻击\n防御\n生命", 27, ArtLib.Hex("4A3826"), TextAnchor.UpperLeft, false, false);
            _newStatNames.rectTransform.pivot = new Vector2(0f, 1f);
            _newStatNames.lineSpacing = 1.12f;

            _newStatVals = UiTokens.AddText(UiTokens.MakeRect("SV", _newCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-76f, -214f), new Vector2(216f, 112f)),
                "", 27, UiTokens.TextDark, TextAnchor.UpperRight, false, true);
            _newStatVals.rectTransform.pivot = new Vector2(1f, 1f);
            _newStatVals.lineSpacing = 1.12f;

            for (int i = 0; i < 3; i++)
            {
                var ar = UiTokens.AddIcon(_newCardRt, $"Arrow_{i}", UiTokens.UiSprite("ui_arrow_up"),
                    new Vector2(1f, 1f), new Vector2(-46f, -230f - i * 35f), new Vector2(30f, 30f));
                ar.enabled = false;
                _statArrows[i] = ar;
            }

            // 副词条 / 套装标签区（22px 统一字阶，104px 高度零截断且稳居勾选行上方！）
            _newAffixTxt = UiTokens.AddText(UiTokens.MakeRect("Affix", _newCardRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -338f), new Vector2(-64f, 102f)),
                "", 22, ArtLib.Hex("5B228A"), TextAnchor.UpperLeft, false, true);
            _newAffixTxt.rectTransform.pivot = new Vector2(0f, 1f);
            _newAffixTxt.lineSpacing = 1.12f;
            _newAffixTxt.verticalOverflow = VerticalWrapMode.Truncate;

            // 勾选框：弱装自动分解化红晶（高 56px 达标热区停在 y=106..162，上下各留 6px 呼吸间距）
            var chkRow = UiTokens.MakeRect("AutoSalvRow", _newCardRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 106f), new Vector2(488f, 56f));
            chkRow.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(chkRow, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);
            _autoSalvCheckImg = UiTokens.AddIcon(chkRow, "Box", UiTokens.UiSprite("ui_checkbox_off"), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(38f, 38f));
            var chkTxtRt = UiTokens.MakeRect("Txt", chkRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(60f, 0f), new Vector2(-66f, 44f));
            chkTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(chkTxtRt, "低战装备自动分解", 22, ArtLib.Hex("443629"), TextAnchor.MiddleLeft, false, true);
            chkRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _sim.AutoSalvageWorse = !_sim.AutoSalvageWorse;
                if (_session != null) _session.ApplyAutoSettings(a => a.AutoSalvageWorse = _sim.AutoSalvageWorse);
                RefreshLootModal();
            });

            // 底部双漫画切痕巨型拇指按钮（234×86，28/30px 大字！）
            var btnSalv = UiTokens.MakeComicButton(_newCardRt, "SalvageBtn", new Vector2(0.5f, 0f), new Vector2(-124f, 14f), new Vector2(234f, 86f),
                "化红晶", UiBtnStyle.Jade, 28, () =>
                {
                    _sim.ConfirmSalvageActive();
                    RefreshAll(false);
                });
            _modalSalvageGo = btnSalv.gameObject;
            _modalSalvageBg = btnSalv.GetComponent<Image>();
            _modalSalvageTxt = btnSalv.GetComponentInChildren<Text>();

            var btnEquip = UiTokens.MakeComicButton(_newCardRt, "EquipBtn", new Vector2(0.5f, 0f), new Vector2(124f, 14f), new Vector2(234f, 86f),
                "穿 戴", UiBtnStyle.Gold, 30, () =>
                {
                    _sim.ConfirmEquipActive();
                    RefreshAll(false);
                });
            _modalEquipRt = btnEquip.GetComponent<RectTransform>();
            _modalEquipBg = btnEquip.GetComponent<Image>();
            _modalEquipTxt = btnEquip.GetComponentInChildren<Text>();

            _lootModalRoot.SetActive(false);
        }

        // ==================== 5. 商业级三大动效横幅（战力飙升 / 战斗胜利 / 恭喜获得） ====================

        void BuildAnimatedBanners(RectTransform root)
        {
            // (1) 全界面置顶战力飙升滚字横幅（绝不堆叠乱飘字，殿堂内升级/强化/渡劫同样 0ms 强感知！）
            _powerBannerRt = UiTokens.MakeRect("PowerSurgeBanner", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -296f), new Vector2(740f, 84f));
            _powerBannerCg = _powerBannerRt.gameObject.AddComponent<CanvasGroup>();
            _powerBannerCg.blocksRaycasts = false;

            UiTokens.AddImage(UiTokens.MakeRect("Streak", _powerBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(704f, 68f)),
                UiTokens.UiSprite("ui_power_streak"), new Color(1f, 1f, 1f, 0.96f), false, Image.Type.Sliced);
            UiTokens.AddIcon(_powerBannerRt, "Swords", UiTokens.UiSprite("ic_power_swords"), new Vector2(0.5f, 0.5f), new Vector2(-286f, 2f), new Vector2(78f, 78f));

            _txtBannerPower = UiTokens.AddText(
                UiTokens.MakeRect("CurPw", _powerBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-104f, 0f), new Vector2(268f, 58f)),
                "45,451", 36, ArtLib.Hex("FFE24E"), TextAnchor.MiddleRight, true, true, true);

            _txtBannerDelta = UiTokens.AddText(
                UiTokens.MakeRect("DeltaPw", _powerBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(198f, 0f), new Vector2(316f, 54f)),
                "+1,419 (+3.1%)", 28, ArtLib.Hex("62FF7A"), TextAnchor.MiddleLeft, true, true, true);
            _powerBannerRt.gameObject.SetActive(false);

            // (2) 战斗胜利龙冠双号角横幅（100% 复刻 ref_00_01_44.png！）
            _victoryOverlayRt = UiTokens.MakeStretch("VictoryOverlay", root);
            _victoryCg = _victoryOverlayRt.gameObject.AddComponent<CanvasGroup>();
            var dimBg = UiTokens.AddImage(_victoryOverlayRt, ArtLib.WhiteRect, new Color(0.06f, 0.04f, 0.02f, 0.62f), true);
            _victoryOverlayRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _victoryTimer = 0f;
                _victoryOverlayRt.gameObject.SetActive(false);
            });

            var vicCenter = UiTokens.MakeRect("VicCenter", _victoryOverlayRt, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(960f, 540f));
            _victoryRaysRt = UiTokens.MakeRect("Rays", vicCenter, new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.66f), Vector2.zero, new Vector2(560f, 560f));
            UiTokens.AddImage(_victoryRaysRt, UiTokens.UiSprite("ui_rayburst"), new Color(1f, 0.88f, 0.42f, 0.82f), false, Image.Type.Simple);

            // 全宽丝带金边横幅带（左右无缝贯通全屏，零生硬切边！）
            var ribbonBand = UiTokens.MakeRect("RibbonBand", _victoryOverlayRt, new Vector2(0f, 0.51f), new Vector2(1f, 0.51f), Vector2.zero, new Vector2(0f, 268f));
            UiTokens.AddImage(ribbonBand, ArtLib.WhiteRect, new Color(0.14f, 0.10f, 0.05f, 0.74f));
            var rTop = UiTokens.MakeRect("RTop", ribbonBand, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 3f));
            UiTokens.AddImage(rTop, ArtLib.WhiteRect, new Color(0.95f, 0.78f, 0.32f, 0.65f));
            var rBot = UiTokens.MakeRect("RBot", ribbonBand, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f));
            UiTokens.AddImage(rBot, ArtLib.WhiteRect, new Color(0.95f, 0.78f, 0.32f, 0.65f));
            vicCenter.SetAsLastSibling();

            // 龙冠双号角装饰纹章
            UiTokens.AddIcon(vicCenter, "VictoryCrest", UiTokens.UiSprite("ui_victory_crest"), new Vector2(0.5f, 0.76f), Vector2.zero, new Vector2(680f, 300f));

            var vicTitle = UiTokens.AddText(
                UiTokens.MakeRect("VicTitle", vicCenter, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), Vector2.zero, new Vector2(520f, 92f)),
                "战斗胜利", 64, ArtLib.Hex("FFF4B8"), TextAnchor.MiddleCenter, true, true);
            vicTitle.font = ArtLib.FontBrush;

            _txtVictorySub = UiTokens.AddText(
                UiTokens.MakeRect("VicSub", vicCenter, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(620f, 36f)),
                "斩落关底妖王 · 踏入下一境", 22, ArtLib.Hex("FFE6A0"), TextAnchor.MiddleCenter, true, true);

            // 两枚品阶描边奖励卡
            BuildRewardCard(vicCenter, "VicCard0", new Vector2(-96f, -124f), ArtLib.Hex("E89A3E"), out _vicIcon0, out _txtVicAmt0);
            BuildRewardCard(vicCenter, "VicCard1", new Vector2(96f, -124f), ArtLib.Hex("E05A5A"), out _vicIcon1, out _txtVicAmt1);

            UiTokens.AddText(
                UiTokens.MakeRect("CloseHint", vicCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(360f, 36f)),
                "点击任意处关闭", 22, ArtLib.Hex("EADBC0"), TextAnchor.MiddleCenter, true, false);
            _victoryOverlayRt.gameObject.SetActive(false);

            // (3) 恭喜获得轻弹窗（100% 复刻 ref_00_00_13.png！）
            _rewardToastRt = UiTokens.MakeRect("RewardToast", root, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(960f, 340f));
            _rewardToastCg = _rewardToastRt.gameObject.AddComponent<CanvasGroup>();
            _rewardToastCg.blocksRaycasts = false;
            UiTokens.AddImage(UiTokens.MakeRect("ToastBand", _rewardToastRt, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(980f, 240f)),
                ArtLib.WhiteRect, new Color(0.14f, 0.10f, 0.05f, 0.78f));

            _rewardRaysRt = UiTokens.MakeRect("Rays", _rewardToastRt, new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.74f), Vector2.zero, new Vector2(360f, 360f));
            UiTokens.AddImage(_rewardRaysRt, UiTokens.UiSprite("ui_rayburst"), new Color(1f, 0.86f, 0.36f, 0.78f), false, Image.Type.Simple);

            var rwTitle = UiTokens.AddText(
                UiTokens.MakeRect("Title", _rewardToastRt, new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), Vector2.zero, new Vector2(420f, 68f)),
                "恭喜获得", 42, ArtLib.Hex("FFF0A8"), TextAnchor.MiddleCenter, true, true);
            rwTitle.font = ArtLib.FontBrush;

            BuildRewardCard(_rewardToastRt, "RwCard", new Vector2(0f, -24f), ArtLib.Hex("E89A3E"), out _rewardIcon, out _txtRewardAmt);
            _txtRewardName = UiTokens.AddText(
                UiTokens.MakeRect("Nm", _rewardToastRt, new Vector2(0.5f, 0.06f), new Vector2(0.5f, 0.06f), Vector2.zero, new Vector2(360f, 36f)),
                "灵火", 22, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleCenter, true, true);
            _rewardToastRt.gameObject.SetActive(false);

            // (4) 魂晶炼装 / 自动分解轻量反馈横条（悬停下区上缘，绝不阻挡操作与战斗视野）
            _forgeFeedRt = UiTokens.MakeRect("ForgeFeedStrip", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 862f), new Vector2(960f, 52f));
            _forgeFeedRt.pivot = new Vector2(0.5f, 0f);
            _forgeFeedCg = _forgeFeedRt.gameObject.AddComponent<CanvasGroup>();
            _forgeFeedCg.blocksRaycasts = false;
            UiTokens.AddImage(_forgeFeedRt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.09f, 0.06f, 0.94f));
            _txtForgeFeed = UiTokens.AddText(UiTokens.MakeStretch("Txt", _forgeFeedRt, 20f, 4f, 20f, 4f),
                "", 22, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
            _forgeFeedRt.gameObject.SetActive(false);

            // (5) 战斗暂停状态浮标（居中战场上方，轻盈醒目且点击即可恢复战斗）
            var pauseBanner = UiTokens.MakeRect("PauseOverlayBanner", root, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), Vector2.zero, new Vector2(490f, 76f));
            UiTokens.AddImage(pauseBanner, UiTokens.UiSprite("ui_wood_header"), new Color(0.95f, 0.88f, 0.74f, 0.96f), true);
            UiTokens.AddText(pauseBanner, "战斗已暂停 · 点击继续", 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
            pauseBanner.gameObject.AddComponent<UiPressScale>();
            pauseBanner.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_session == null) return;
                _session.SetBattlePaused(false);
                ProceduralSfx.I?.Play("click", 0.5f);
                RefreshAll(false);
            });
            _pauseOverlayBanner = pauseBanner.gameObject;
            _pauseOverlayBanner.SetActive(false);
        }

        void TriggerForgeFeed(string msg)
        {
            if (_forgeFeedRt == null || string.IsNullOrEmpty(msg)) return;
            _txtForgeFeed.text = msg;
            _forgeFeedTimer = 2.6f;
            _forgeFeedCg.alpha = 1f;
            _forgeFeedRt.gameObject.SetActive(true);
            _forgeFeedRt.SetAsLastSibling();
        }

        void BuildRewardCard(RectTransform parent, string name, Vector2 pos, Color rarityTint, out Image outIcon, out Text outAmt)
        {
            var card = UiTokens.MakeRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(138f, 138f));
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", card), UiTokens.UiSprite("ui_slot_equipped"), rarityTint);
            outIcon = UiTokens.AddIcon(card, "Icon", UiTokens.UiSprite("ic_soul"), new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(96f, 96f));
            UiTokens.AddImage(UiTokens.MakeStretch("Frame", card), UiTokens.UiSprite("ui_slot_frame"), Color.white);
            outAmt = UiTokens.AddText(
                UiTokens.MakeRect("Amt", card, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 6f), new Vector2(116f, 32f)),
                "50", 24, Color.white, TextAnchor.LowerRight, true, true, true);
            outAmt.rectTransform.pivot = new Vector2(1f, 0f);
        }

        public void TriggerPowerSurgeBanner(int newPower, int delta)
        {
            if (delta <= 0 || _powerBannerRt == null) return;
            if (_powerBannerTimer > 0f)
            {
                _powerBannerAccDelta += delta;
                _powerBannerRollStart = Mathf.RoundToInt(_powerBannerDisplayPower);
                _powerBannerTargetPower = newPower;
                _powerBannerRollElapsed = 0f;
                _powerBannerRt.localScale = Vector3.one * 1.16f;
            }
            else
            {
                _powerBannerBase = Mathf.Max(0, newPower - delta);
                _powerBannerDisplayPower = _powerBannerBase;
                _powerBannerRollStart = _powerBannerBase;
                _powerBannerTargetPower = newPower;
                _powerBannerAccDelta = delta;
                _powerBannerRollElapsed = 0f;
                _powerBannerRt.localScale = Vector3.one * 1.24f;
            }
            _powerBannerTimer = 2.05f;
            _powerBannerRt.gameObject.SetActive(true);
            _powerBannerRt.SetAsLastSibling();
            _powerBannerCg.alpha = 1f;

            float pctGain = _powerBannerBase > 0 ? (_powerBannerAccDelta * 100f / _powerBannerBase) : 0f;
            _txtBannerPower.text = Mathf.RoundToInt(_powerBannerDisplayPower).ToString("N0");
            _txtBannerDelta.text = pctGain >= 0.5f
                ? $"+{_powerBannerAccDelta:N0} (+{pctGain:0.#}%)"
                : $"+{_powerBannerAccDelta:N0}";
        }

        public void TriggerVictoryBanner(string subtitle, CurrencyType c0, int a0, CurrencyType c1, int a1)
        {
            if (_victoryOverlayRt == null) return;
            _txtVictorySub.text = subtitle;
            _vicIcon0.sprite = UiTokens.UiSprite(UiTokens.CurrencyIconKey(c0));
            _txtVicAmt0.text = a0.ToString();
            _vicIcon1.sprite = UiTokens.UiSprite(UiTokens.CurrencyIconKey(c1));
            _txtVicAmt1.text = a1.ToString();
            _victoryTimer = 2.6f;
            _victoryOverlayRt.gameObject.SetActive(true);
            _victoryCg.alpha = 1f;
            ProceduralSfx.I?.Play("victory", 0.90f);
        }

        public void TriggerRewardToast(CurrencyType c, int amount, string label)
        {
            if (_rewardToastRt == null) return;
            _rewardIcon.sprite = UiTokens.UiSprite(UiTokens.CurrencyIconKey(c));
            _txtRewardAmt.text = amount.ToString();
            _txtRewardName.text = label;
            _rewardToastTimer = 1.6f;
            _rewardToastRt.gameObject.SetActive(true);
            _rewardToastRt.localScale = Vector3.one * 1.15f;
            _rewardToastCg.alpha = 1f;
        }

        // ==================== 6. 每帧刷新与丝滑动画 ====================

        public void TickHud(float dt)
        {
            float hpRatio = _sim.Stats.MaxHp > 0 ? Mathf.Clamp01((float)_sim.HeroHp / _sim.Stats.MaxHp) : 0f;
            _hpDelayRatio = Mathf.MoveTowards(_hpDelayRatio, hpRatio, dt * (hpRatio < _hpDelayRatio ? 0.55f : 2.5f));
            _heroHpFill.fillAmount = hpRatio;
            _heroHpDelayFill.fillAmount = _hpDelayRatio;
            if (_heroShieldFill != null)
                _heroShieldFill.fillAmount = _sim.Stats.MaxHp > 0 ? Mathf.Clamp01((float)_sim.HeroShield / _sim.Stats.MaxHp) : 0f;
            _heroRageFill.fillAmount = Mathf.Clamp01(_sim.HeroRage / 100f);

            // 更新左上限时活服活动徽牌（非 Boss/秘境且非 0s 新手首屏时展示，零遮挡！）
            if (_liveOpsPill != null && _session != null)
            {
                var ev = _session.ActiveLiveOpsEvent;
                bool inSpecialBattle = _sim.Mode != BattleMode.MainCampaign || _sim.Phase == BattlePhase.BossFight || _sim.Phase == BattlePhase.BossIntro;
                bool unlockedUi = _session.IsFeatureUnlocked(FeatureId.Furnace);
                bool showEvent = ev != null && !inSpecialBattle && unlockedUi;
                _liveOpsPill.SetActive(showEvent);
                if (showEvent)
                {
                    string tag = string.IsNullOrEmpty(ev.badge) ? "限时活动" : ev.badge;
                    _txtLiveOpsPill.text = $"★ {tag} ×{_session.LiveOpsSoulGainMult:0.#}";
                    if (_liveOpsPillDot != null)
                        _liveOpsPillDot.gameObject.SetActive(_session.CanClaimActiveLiveOpsGift());
                }
            }

            // 更新左上流派实时触发链微章（新手前 2 任务隐藏保首屏极简）
            if (_specStatusPill != null)
            {
                bool showSpec = _session == null || _session.IsFeatureUnlocked(FeatureId.MartialHall) || _sim.Phase == BattlePhase.BossFight;
                _specStatusPill.SetActive(showSpec);
                if (showSpec)
                {
                    int si = _sim.ActiveSpecIndex;
                    if (si == 0)
                    {
                        _specStatusBg.color = new Color(0.42f, 0.16f, 0.08f, 0.90f);
                        _txtSpecStatus.text = $"狂刃 · 炽印 {_sim.BlazingMarkStacks}/4";
                        _txtSpecStatus.color = _sim.BlazingMarkStacks >= 3 ? ArtLib.Hex("FFD84A") : ArtLib.Hex("FFE7B8");
                    }
                    else if (si == 1)
                    {
                        int maxBurn = 0;
                        for (int k = 0; k < _sim.Enemies.Count; k++)
                            if (!_sim.Enemies[k].Dead && _sim.Enemies[k].BurnStacks > maxBurn) maxBurn = _sim.Enemies[k].BurnStacks;
                        _specStatusBg.color = new Color(0.08f, 0.28f, 0.34f, 0.90f);
                        _txtSpecStatus.text = maxBurn > 0 ? $"墨风 · 墨焰 ×{maxBurn}/8" : "墨风 · 墨焰蚀骨";
                        _txtSpecStatus.color = ArtLib.Hex("88F8FF");
                    }
                    else
                    {
                        int shPct = _sim.Stats.MaxHp > 0 ? Mathf.RoundToInt(100f * _sim.HeroShield / _sim.Stats.MaxHp) : 0;
                        _specStatusBg.color = new Color(0.32f, 0.25f, 0.09f, 0.90f);
                        _txtSpecStatus.text = shPct > 0 ? $"霸体 · 玄甲盾 {shPct}%" : "霸体 · 反震就绪";
                        _txtSpecStatus.color = ArtLib.Hex("FFE688");
                    }
                }
            }

            int curPower = _sim.Stats.TotalPower;
            if (curPower > _lastTrackedPower && _lastTrackedPower > 0)
                TriggerPowerSurgeBanner(curPower, curPower - _lastTrackedPower);
            _lastTrackedPower = curPower;

            if (_displayedPower != curPower)
            {
                int diff = curPower - _displayedPower;
                int step = Mathf.Abs(diff) < 12 ? diff : (int)(diff * Mathf.Clamp01(dt * 12f));
                if (step == 0) step = Math.Sign(diff);
                _displayedPower += step;
                _txtPower.text = _displayedPower.ToString();
            }

            // 关卡推进自动触发「战斗胜利」庆贺横幅（奖励口径与 SimBalance.GetStageClearRewards 100% 统一）
            if (_sim.StageIndex > _lastStageIndex)
            {
                int clearedSt = Math.Max(1, _sim.StageIndex - 1);
                _lastStageIndex = _sim.StageIndex;
                SimBalance.GetStageClearRewards(clearedSt, out int rwSoul, out int rwJade);
                TriggerVictoryBanner($"第 {clearedSt} 关妖王伏诛 · 迈入第 {_lastStageIndex} 关",
                    CurrencyType.SoulStone, rwSoul, CurrencyType.Jade, rwJade);
            }

            // 5 技能独立冷却、秒数读数、渐进解锁态与就绪金晕呼吸（绝无怒气饿死！）
            for (int i = 0; i < _skillCdOverlays.Length && i < _sim.Skills.Count; i++)
            {
                var sk = _sim.Skills[i];
                bool unlocked = sk.Unlocked;
                if (_skillLocks != null && i < _skillLocks.Length && _skillLocks[i] != null)
                    _skillLocks[i].SetActive(!unlocked);
                if (_skillIcons != null && i < _skillIcons.Length && _skillIcons[i] != null)
                    _skillIcons[i].color = unlocked ? Color.white : new Color(0.50f, 0.46f, 0.42f, 0.85f);
                _skillCdOverlays[i].fillAmount = unlocked && sk.Cooldown > 0f ? Mathf.Clamp01(sk.CooldownLeft / sk.Cooldown) : 0f;
                if (_skillCdTexts != null && i < _skillCdTexts.Length && _skillCdTexts[i] != null)
                {
                    bool onCd = unlocked && sk.CooldownLeft > 0.1f;
                    _skillCdTexts[i].enabled = onCd;
                    if (onCd) _skillCdTexts[i].text = Mathf.CeilToInt(sk.CooldownLeft).ToString();
                }
                bool ready = unlocked && sk.CooldownLeft <= 0f;
                float pulse = ready ? (0.48f + 0.34f * Mathf.Sin(Time.time * 8f + i)) : 0f;
                _skillGlowRings[i].color = new Color(1f, 0.84f, 0.24f, pulse);
            }

            // 右端【自动战斗】持续双轨旋转光圈 + 彗星光点 + 内轮转动（暂停时定格、手动技能时切青蓝清晰提示！）
            bool isPaused = _sim.IsPaused;
            bool autoSkillsOn = _sim.AutoCastSkills;
            bool combatRunning = !isPaused && _sim.Phase != BattlePhase.Defeated;
            int activeAutoCnt = _session != null ? _session.GetEnabledAutoModuleCount() : 1;
            bool fullHangup = autoSkillsOn && activeAutoCnt >= 2;
            float orbitSpd = fullHangup ? -215f : (autoSkillsOn ? -165f : -72f);
            float counterSpd = fullHangup ? 145f : (autoSkillsOn ? 112f : 48f);
            float autoPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f);
            if (combatRunning)
            {
                if (_autoOrbitRingARt != null) _autoOrbitRingARt.Rotate(0f, 0f, orbitSpd * dt);
                if (_autoOrbitSparkRt != null) _autoOrbitSparkRt.Rotate(0f, 0f, orbitSpd * dt);
                if (_autoOrbitRingBRt != null) _autoOrbitRingBRt.Rotate(0f, 0f, counterSpd * dt);
                if (_autoWheelRt != null) _autoWheelRt.Rotate(0f, 0f, (fullHangup ? -88f : -56f) * dt);
            }
            if (_autoOrbitRingA != null)
            {
                Color ringCol = isPaused ? ArtLib.Hex("FFB84D") : (!autoSkillsOn ? ArtLib.Hex("68D4FF") : (fullHangup ? ArtLib.Hex("FFD84A") : ArtLib.Hex("5EFFA8")));
                ringCol.a = combatRunning ? (0.80f + 0.20f * autoPulse) : 0.34f;
                _autoOrbitRingA.color = ringCol;
            }
            if (_autoOrbitRingB != null)
            {
                Color subCol = fullHangup ? new Color(1f, 0.96f, 0.72f, 0.92f) : new Color(0.84f, 1f, 0.90f, 0.86f);
                subCol.a = combatRunning ? (0.68f + 0.26f * autoPulse) : 0.18f;
                _autoOrbitRingB.color = subCol;
            }
            if (_autoOrbitSpark != null)
            {
                _autoOrbitSpark.enabled = combatRunning;
                _autoOrbitSpark.color = fullHangup ? ArtLib.Hex("FFF9C4") : Color.white;
            }
            if (_autoWheelGlow != null)
            {
                Color gCol = isPaused
                    ? new Color(1f, 0.68f, 0.22f, 0.24f)
                    : (fullHangup ? new Color(1f, 0.84f, 0.24f, 0.42f + 0.24f * autoPulse) : new Color(0.32f, 0.98f, 0.58f, 0.30f + 0.20f * autoPulse));
                if (!combatRunning && !isPaused) gCol.a = 0.08f;
                _autoWheelGlow.color = gCol;
            }
            if (_txtAutoWheel != null)
            {
                _txtAutoWheel.text = isPaused ? "已暂停" : (!autoSkillsOn ? "手动技" : (activeAutoCnt >= 4 ? "全自动" : "自动中"));
                _txtAutoWheel.color = isPaused ? ArtLib.Hex("FFC266") : (!autoSkillsOn ? ArtLib.Hex("8CE4FF") : (fullHangup ? ArtLib.Hex("FFE66D") : ArtLib.Hex("7CFFB2")));
            }
            if (_pauseOverlayBanner != null)
            {
                bool showPauseBanner = isPaused && (_router == null || _router.CurrentDrawer == DrawerKind.None);
                if (_pauseOverlayBanner.activeSelf != showPauseBanner)
                    _pauseOverlayBanner.SetActive(showPauseBanner);
            }

            // 中央【魂晶】漩涡球慢速旋转 + 呼吸脉动 + 点击召唤弹性震动反馈
            int soulCnt = _session != null ? _session.GetCurrency(CurrencyType.SoulStone) : 0;
            if (_soulOrbSpinRt != null)
                _soulOrbSpinRt.Rotate(0f, 0f, -34f * dt);
            if (_soulOrbRt != null)
            {
                float punch = 0f;
                if (_soulOrbPunchTimer > 0f)
                {
                    _soulOrbPunchTimer = Mathf.Max(0f, _soulOrbPunchTimer - dt);
                    punch = Mathf.Sin((_soulOrbPunchTimer / 0.26f) * Mathf.PI) * 0.16f;
                }
                float breath = soulCnt > 0 ? (0.025f * Mathf.Sin(Time.time * 4.5f)) : 0f;
                _soulOrbRt.localScale = Vector3.one * (1f + breath + punch);
            }
            if (_soulGlowImg != null)
            {
                _soulGlowImg.color = soulCnt > 0
                    ? new Color(0.45f, 0.58f, 1f, 0.46f + 0.26f * Mathf.Sin(Time.time * 4.5f))
                    : new Color(0.35f, 0.45f, 0.70f, 0.16f);
            }

            // 右下角【世界之树】可升级金光呼吸脉冲
            int treeCost = _session != null ? MetaConfig.GetForgeUpgradeCost(_sim.ForgeLevel) : SimBalance.ForgeUpgradeCost(_sim.ForgeLevel);
            bool canTreeUp = treeCost > 0 && _sim.ArcaneDust >= treeCost;
            if (_treeBadgeGlow != null)
            {
                _treeBadgeGlow.color = canTreeUp
                    ? new Color(1f, 0.84f, 0.26f, 0.48f + 0.34f * Mathf.Sin(Time.time * 6.5f))
                    : new Color(1f, 0.84f, 0.26f, 0f);
            }

            // 首领就绪（严格受主线任务 + 波次双重门控！）与主线可领轻呼吸脉动
            bool bossChallengeReady = _session != null ? _session.CanChallengeCurrentStageBoss(out _) : _sim.BossReady;
            if (_bossDotRt != null)
            {
                float bScale = bossChallengeReady ? (1.03f + 0.045f * Mathf.Sin(Time.time * 6.0f)) : 1f;
                _bossDotRt.localScale = Vector3.one * bScale;
            }
            if (_questBtnRt != null && _session != null)
            {
                bool qReady = _session.CanClaimCurrentQuest();
                float qScale = qReady ? (1.01f + 0.02f * Mathf.Sin(Time.time * 5.2f)) : 1f;
                _questBtnRt.localScale = Vector3.one * qScale;
            }

            TickBanners(dt);
            TickFtueGuide(dt);
            RefreshBossBar(dt);

            // 监听增量新功能解锁事件，触发庆祝仪式（批量全解不刷屏）
            if (_session != null && _session.Profile.UnlockedFeatureMask != _lastSeenUnlockMask)
            {
                int added = _session.Profile.UnlockedFeatureMask & ~_lastSeenUnlockMask;
                _lastSeenUnlockMask = _session.Profile.UnlockedFeatureMask;
                int bitCount = 0;
                int firstBit = -1;
                for (int b = 0; b <= (int)FeatureId.Arena; b++)
                {
                    if ((added & (1 << b)) != 0) { bitCount++; if (firstBit < 0) firstBit = b; }
                }
                if (bitCount > 0 && bitCount <= 2 && firstBit >= 0)
                    TriggerFeatureUnlockBanner((FeatureId)firstBit);
            }

            if (_sim.ActiveModalLoot != _lastModalItem)
                RefreshLootModal();

            for (int i = 0; i < 12; i++)
            {
                if (_slotPulseTimers[i] <= 0f) continue;
                _slotPulseTimers[i] = Mathf.Max(0f, _slotPulseTimers[i] - dt);
                float u = 1f - _slotPulseTimers[i] / 0.34f;
                float sc = 1f + Mathf.Sin(u * Mathf.PI) * 0.10f;
                if (_slotRts[i] != null)
                    _slotRts[i].localScale = _slotPulseTimers[i] <= 0f ? Vector3.one : Vector3.one * sc;
            }

            _drawerHost?.TickDrawer(dt);
            RefreshAll(false);
        }

        void TickBanners(float dt)
        {
            if (_powerBannerTimer > 0f && _powerBannerRt != null)
            {
                _powerBannerTimer -= dt;
                _powerBannerRollElapsed += dt;

                // 仅在全屏胜利结算或五幕抽卡演出期间避让；任意殿堂/弹窗内升级均 100% 置顶可见强感知！
                bool blockedByOverlay = (_victoryOverlayRt != null && _victoryOverlayRt.gameObject.activeSelf)
                    || (_drawerHost != null && _drawerHost.IsCeremonyActive);
                bool inDrawer = _router != null && _router.CurrentDrawer != DrawerKind.None;
                bool hasTopBar = !inDrawer && ((_bossBarPanel != null && _bossBarPanel.activeSelf)
                    || (_dungeonBarPanel != null && _dungeonBarPanel.activeSelf));

                float topBarY = -Mathf.Max(84f, PortraitViewport.TopSafeDesignPx + 12f);
                float targetY = inDrawer
                    ? (topBarY - 276f)
                    : (hasTopBar ? (_powerBannerBaseY - 94f) : _powerBannerBaseY);

                // 丝滑里程表滚字（EaseOutCubic 0.42s 滚到最新总战力）
                float rollT = Mathf.Clamp01(_powerBannerRollElapsed / 0.42f);
                float eased = 1f - (1f - rollT) * (1f - rollT) * (1f - rollT);
                _powerBannerDisplayPower = Mathf.Lerp(_powerBannerRollStart, _powerBannerTargetPower, eased);
                if (_txtBannerPower != null)
                    _txtBannerPower.text = Mathf.RoundToInt(_powerBannerDisplayPower).ToString("N0");

                _powerBannerRt.anchoredPosition = new Vector2(0f, targetY);
                _powerBannerRt.localScale = Vector3.Lerp(_powerBannerRt.localScale, Vector3.one, Mathf.Clamp01(dt * 14f));
                if (!blockedByOverlay)
                    _powerBannerRt.SetAsLastSibling();
                float fade = _powerBannerTimer < 0.38f ? Mathf.Clamp01(_powerBannerTimer / 0.38f) : 1f;
                _powerBannerCg.alpha = blockedByOverlay ? 0f : fade;
                if (_powerBannerTimer <= 0f)
                {
                    _powerBannerAccDelta = 0;
                    _powerBannerRt.gameObject.SetActive(false);
                }
            }

            if (_victoryTimer > 0f && _victoryOverlayRt != null)
            {
                _victoryTimer -= dt;
                if (_victoryRaysRt != null) _victoryRaysRt.Rotate(0f, 0f, 22f * dt);
                if (_victoryTimer < 0.4f)
                    _victoryCg.alpha = Mathf.Clamp01(_victoryTimer / 0.4f);
                if (_victoryTimer <= 0f)
                    _victoryOverlayRt.gameObject.SetActive(false);
            }

            if (_rewardToastTimer > 0f && _rewardToastRt != null)
            {
                _rewardToastTimer -= dt;
                if (_rewardRaysRt != null) _rewardRaysRt.Rotate(0f, 0f, 28f * dt);
                _rewardToastRt.localScale = Vector3.Lerp(_rewardToastRt.localScale, Vector3.one, Mathf.Clamp01(dt * 12f));
                if (_rewardToastTimer < 0.35f)
                    _rewardToastCg.alpha = Mathf.Clamp01(_rewardToastTimer / 0.35f);
                if (_rewardToastTimer <= 0f)
                    _rewardToastRt.gameObject.SetActive(false);
            }

            if (_unlockBannerTimer > 0f && _unlockBannerRt != null)
            {
                bool occluded = _router != null && _router.CurrentDrawer != DrawerKind.None;
                if (occluded)
                {
                    _unlockBannerTimer = 0f;
                    _unlockBannerRt.gameObject.SetActive(false);
                }
                else
                {
                    _unlockBannerTimer -= dt;
                    if (_unlockRaysRt != null) _unlockRaysRt.Rotate(0f, 0f, 24f * dt);
                    _unlockBannerRt.localScale = Vector3.Lerp(_unlockBannerRt.localScale, Vector3.one, Mathf.Clamp01(dt * 12f));
                    if (_unlockBannerTimer < 0.45f)
                        _unlockBannerCg.alpha = Mathf.Clamp01(_unlockBannerTimer / 0.45f);
                    if (_unlockBannerTimer <= 0f)
                    {
                        _unlockBannerRt.gameObject.SetActive(false);
                        RefreshLootModal();
                    }
                }
            }

            if (_unlockBannerTimer <= 0f && _pendingUnlockQueue.Count > 0
                && (_router == null || _router.CurrentDrawer == DrawerKind.None)
                && (_sim == null || _sim.ActiveModalLoot == null)
                && (_lootModalRoot == null || !_lootModalRoot.activeSelf))
            {
                ShowFeatureUnlockBannerNow(_pendingUnlockQueue.Dequeue());
            }

            if (_forgeFeedTimer > 0f && _forgeFeedRt != null)
            {
                _forgeFeedTimer -= dt;
                if (_forgeFeedTimer < 0.45f)
                    _forgeFeedCg.alpha = Mathf.Clamp01(_forgeFeedTimer / 0.45f);
                if (_forgeFeedTimer <= 0f)
                    _forgeFeedRt.gameObject.SetActive(false);
            }
        }

        void TickFtueGuide(float dt)
        {
            if (_ftueGuideRoot == null) return;
            bool baseAllow = _session != null
                && _session.Profile.CurrentQuestIndex < 8
                && _sim.ActiveModalLoot == null
                && (_victoryOverlayRt == null || !_victoryOverlayRt.gameObject.activeSelf)
                && (_unlockBannerRt == null || !_unlockBannerRt.gameObject.activeSelf);

            if (!baseAllow)
            {
                if (_ftueGuideRoot.gameObject.activeSelf) _ftueGuideRoot.gameObject.SetActive(false);
                return;
            }

            RectTransform target = null;
            string tip = "";
            bool inDrawer = _router != null && _router.CurrentDrawer != DrawerKind.None;

            if (inDrawer)
            {
                // 系统殿堂/弹窗内部延续引导（如武学殿->强化页签->高亮第一个可点强化按钮）
                if (_drawerHost == null || !_drawerHost.TryResolveInDrawerGuideTarget(_router.CurrentDrawer, out target, out tip))
                {
                    if (_ftueGuideRoot.gameObject.activeSelf) _ftueGuideRoot.gameObject.SetActive(false);
                    return;
                }
            }
            else
            {
                var q = _session.CurrentQuest;
                if (_session.CanClaimCurrentQuest())
                {
                    target = _questBtnRt;
                    tip = "点击领取主线豪礼！";
                }
                else if (q != null && q.GoalType == QuestGoalType.UpgradeForgeLevel && _session.IsFeatureUnlocked(FeatureId.Furnace))
                {
                    target = _worldTreeBadgeRt;
                    tip = "点击【世界之树】升级提爆率！";
                }
                else if (q != null && q.GoalType == QuestGoalType.ClearStage && _session.CanChallengeCurrentStageBoss(out _))
                {
                    target = _bossDotRt;
                    string bNm = EnemyCatalog.Get(EnemyCatalog.GetStageBossArchetype(_sim.StageIndex)).Name;
                    tip = $"点击挑战关底{bNm}！";
                }
                else if (q != null && q.GoalType == QuestGoalType.EnhanceAnySlot && _session.IsFeatureUnlocked(FeatureId.MartialHall))
                {
                    target = _martialNavRt;
                    tip = "前往【武学】强化装备槽！";
                }
            }

            if (target == null || !target.gameObject.activeInHierarchy)
            {
                if (_ftueGuideRoot.gameObject.activeSelf) _ftueGuideRoot.gameObject.SetActive(false);
                return;
            }

            if (!_ftueGuideRoot.gameObject.activeSelf) _ftueGuideRoot.gameObject.SetActive(true);
            _ftueGuideRoot.SetAsLastSibling();

            // 用真实视觉中心与完整外廓包裹目标按钮（宽按钮如主线任务/强化钮外缘留 10px 净空，永不压盖内部文字！）
            Vector3 worldCenter = target.TransformPoint(target.rect.center);
            Vector2 localCenter = _ftueGuideRoot.InverseTransformPoint(worldCenter);
            float pad = 10f + 4f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f));
            float frameW = Mathf.Clamp(target.rect.width + pad * 2f, 80f, 440f);
            float frameH = Mathf.Clamp(target.rect.height + pad * 2f, 64f, 220f);
            _ftueRingRt.sizeDelta = new Vector2(frameW, frameH);
            _ftueRingRt.anchoredPosition = localCenter;
            _ftueRingRt.localScale = Vector3.one;

            // 隐藏容易与邻近按钮/文字互撞的散落箭头，仅保留指环聚焦 + 停泊在 100% 净空安全带的醒目引导横牌！
            _ftueArrowRt.gameObject.SetActive(false);

            float botSafe = PortraitViewport.BottomSafeDesignPx;
            float pillY = inDrawer ? (268f + botSafe) : (856f + botSafe);
            _ftuePillRt.anchoredPosition = new Vector2(0f, pillY);
            if (_ftueGuideTxt.text != tip) _ftueGuideTxt.text = tip;
        }

        void RefreshBossBar(float dt)
        {
            bool inDungeon = _sim.Mode != BattleMode.MainCampaign;
            if (_dungeonBarPanel != null)
            {
                _dungeonBarPanel.SetActive(inDungeon);
                if (inDungeon && _txtDungeonInfo != null)
                {
                    string dName = _sim.Mode switch
                    {
                        BattleMode.DungeonDustMine => "灵尘矿脉",
                        BattleMode.DungeonBossBounty => "妖王悬赏",
                        BattleMode.DungeonEndlessTower => $"无尽剑塔·{_sim.DungeonFloor}层",
                        BattleMode.DungeonGuildBoss => "仙盟魔尊·九幽焚天",
                        _ => "侠客演武场"
                    };
                    _txtDungeonInfo.text = $"{dName}  |  余 {Mathf.CeilToInt(_sim.DungeonTimerLeft)}s  |  伤害 {_sim.DungeonDamageDealt}";
                }
            }

            bool inBoss = !inDungeon && (_sim.Phase == BattlePhase.BossFight || _sim.Phase == BattlePhase.BossIntro);
            ProceduralSfx.I?.SetBossIntensity(inBoss);
            _bossBarPanel.SetActive(inBoss);
            if (!inBoss || _sim.Enemies.Count == 0)
            {
                _bossVisualBossId = -1;
                if (_bossShieldTrackGo != null) _bossShieldTrackGo.SetActive(false);
                return;
            }

            var boss = _sim.Enemies[0];
            _txtBossName.text = boss.Name;
            _txtBossTimer.text = $"{Mathf.CeilToInt(_sim.BossTimerLeft)}";

            // 10 管清晰逐管退血（一条一条从右往左顺滑扣完再切换下一管色，配同管暖白尾迹 + 独立下方金盾条，零叠色串色！）
            const int totalBars = 10;
            float actualRatio = boss.MaxHp > 0 ? Mathf.Clamp01((float)boss.Hp / boss.MaxHp) : 0f;
            if (boss.Id != _bossVisualBossId || actualRatio > _bossVisualRatio + 0.001f)
            {
                _bossVisualBossId = boss.Id;
                _bossVisualRatio = actualRatio;
                _bossTrailRatio = actualRatio;
            }
            else
            {
                float drainSpd = actualRatio <= 0.001f ? 1.85f : 0.45f;
                _bossVisualRatio = Mathf.MoveTowards(_bossVisualRatio, actualRatio, dt * drainSpd);
                _bossTrailRatio = Mathf.MoveTowards(_bossTrailRatio, _bossVisualRatio, dt * 0.22f);
            }

            float scaled = _bossVisualRatio * totalBars;
            int fullBars = Mathf.FloorToInt(scaled);
            float curFill = scaled - fullBars;
            if (_bossVisualRatio > 0f && curFill <= 0.001f && fullBars > 0)
            {
                curFill = 1f;
                fullBars--;
            }

            int dispBars = _bossVisualRatio <= 0f ? 0 : fullBars + 1;
            _txtBossBars.text = $"×{dispBars}";
            Color activeCol = BossBarPalette[fullBars % BossBarPalette.Length];
            Color darkTrough = ArtLib.Hex("1D1412");
            _bossHpFront.color = activeCol;
            _bossHpFront.fillAmount = _bossVisualRatio <= 0f ? 0f : curFill;
            // 尾迹严格限制在当前单管内，绝不跨管串色
            if (_bossHpTrail != null)
            {
                float trailInCurBar = Mathf.Clamp(_bossTrailRatio * totalBars - fullBars, _bossHpFront.fillAmount, 1f);
                _bossHpTrail.fillAmount = _bossVisualRatio <= 0f ? 0f : trailInCurBar;
            }
            // 底槽：深墨暗槽微透下一管暗色（压暗 62%），视觉焦距 100% 锁定当前单条主血条
            _bossHpBack.color = fullBars > 0
                ? Color.Lerp(BossBarPalette[(fullBars - 1) % BossBarPalette.Length], darkTrough, 0.62f)
                : darkTrough;

            // 独立底部 Boss 护盾金条（仅护盾存在时显现，与上方血条彻底分离零叠色！）
            bool hasBossShield = boss.Shield > 0 && boss.ShieldMax > 0;
            if (_bossShieldTrackGo != null)
                _bossShieldTrackGo.SetActive(hasBossShield);
            if (_bossShieldFill != null)
                _bossShieldFill.fillAmount = hasBossShield ? Mathf.Clamp01((float)boss.Shield / boss.ShieldMax) : 0f;

            if (_txtBossMech != null && _bossMechBg != null)
            {
                string burnSuffix = boss.BurnStacks > 0 ? $" · 墨焰×{boss.BurnStacks}" : "";
                if (boss.ShieldBreakWeakTimer > 0f)
                {
                    _bossMechBg.color = new Color(0.12f, 0.44f, 0.22f, 0.94f);
                    _txtBossMech.color = ArtLib.Hex("C4FFD2");
                    _txtBossMech.text = $"★ 破盾虚弱 +55% ({boss.ShieldBreakWeakTimer:0.0}s){burnSuffix}";
                }
                else if (boss.Shield > 0 && boss.ShieldMax > 0)
                {
                    int spct = Mathf.CeilToInt(100f * boss.Shield / boss.ShieldMax);
                    _bossMechBg.color = new Color(0.58f, 0.22f, 0.08f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("FFE696");
                    _txtBossMech.text = $"炎魔护盾 {spct}% · 减伤50%{burnSuffix}";
                }
                else if (boss.IronArmorTimer > 0f)
                {
                    _bossMechBg.color = new Color(0.16f, 0.30f, 0.48f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("B8E6FF");
                    _txtBossMech.text = $"玄铁金身 {boss.IronArmorTimer:0.0}s · 直伤-64%{burnSuffix}";
                }
                else if (boss.FrenzyHitsLeft > 0)
                {
                    _bossMechBg.color = new Color(0.56f, 0.10f, 0.18f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("FFD0D6");
                    _txtBossMech.text = $"嗜血四连袭 · 余{boss.FrenzyHitsLeft}击!{burnSuffix}";
                }
                else if (boss.ThornsTimer > 0f)
                {
                    _bossMechBg.color = new Color(0.10f, 0.34f, 0.46f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("B8F4FF");
                    _txtBossMech.text = $"寒霜荆棘 {boss.ThornsTimer:0.0}s · 反伤压制{burnSuffix}";
                }
                else if (boss.Phase2Triggered)
                {
                    _bossMechBg.color = new Color(0.58f, 0.16f, 0.08f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("FFE288");
                    _txtBossMech.text = $"★ 焚天二阶段 · 攻速狂暴{burnSuffix}";
                }
                else
                {
                    BattleSim.GetBossArchetypeInfo(_sim.StageIndex, out _, out _, out string mTag, out _, out int cSpec);
                    _bossMechBg.color = new Color(0.18f, 0.13f, 0.10f, 0.90f);
                    _txtBossMech.color = ArtLib.Hex("FFE7B5");
                    _txtBossMech.text = $"{mTag} · 推荐{SkillAndTalentConfig.SpecNames[cSpec]}{burnSuffix}";
                }
            }
        }

        public void RefreshAll(bool force)
        {
            _txtHeroLv.text = $"Lv.{_sim.HeroLevel}";
            _txtExpLv.text = _sim.HeroLevel.ToString();
            _expFill.fillAmount = _sim.HeroExpNeed > 0 ? Mathf.Clamp01((float)_sim.HeroExp / _sim.HeroExpNeed) : 0f;
            _txtExpVal.text = $"{_sim.HeroExp}/{_sim.HeroExpNeed}";
            _txtGold.text = FormatHudNum(_sim.Gold);
            _txtDust.text = FormatHudNum(_sim.ArcaneDust);
            int topSoul = _session != null ? _session.GetCurrency(CurrencyType.SoulStone) : 0;
            if (_txtTopSoul != null) _txtTopSoul.text = FormatHudNum(topSoul);

            if (_session != null && _txtHeroTitle != null)
                _txtHeroTitle.text = _session.CurrentRealm.Name.Replace("·", "");

            _txtStageName.text = EnemyCatalog.FormatStageBadge(_sim.StageIndex);

            for (int i = 0; i < _waveDots.Length; i++)
                _waveDots[i].color = i < _sim.WaveInStage ? ArtLib.Hex("FFAA24") : ArtLib.Hex("594E43");
            bool canBossNow = _session != null ? _session.CanChallengeCurrentStageBoss(out _) : _sim.BossReady;
            _waveBossRing.color = canBossNow ? ArtLib.Hex("FF3B30") : ArtLib.Hex("965848");
            int pct = Mathf.Min(100, Mathf.RoundToInt((float)_sim.WaveInStage / BattleSim.WavesPerStage * 100f));
            if (_bossPctBg != null)
            {
                _bossPctBg.sprite = UiTokens.UiSprite(canBossNow ? "ui_btn_crimson" : "ui_bar_frame");
                _bossPctBg.color = canBossNow ? Color.white : new Color(0.18f, 0.12f, 0.09f, 0.94f);
            }
            if (_txtBossPct != null)
            {
                _txtBossPct.text = canBossNow ? "挑战妖王" : (_sim.BossReady ? "待完主线" : $"{pct}%");
                _txtBossPct.color = canBossNow ? ArtLib.Hex("FFE97A") : ArtLib.Hex("FFE69C");
            }

            if (_txtPauseBtn != null && _imgPauseBg != null)
            {
                bool paused = _sim.IsPaused;
                _txtPauseBtn.text = paused ? "继 续" : "暂 停";
                _imgPauseBg.sprite = UiTokens.UiSprite(paused ? "ui_btn_gold" : "ui_btn_stone");
                _txtPauseBtn.color = paused ? UiTokens.TextDark : Color.white;
                var pOut = _txtPauseBtn.GetComponent<Outline>();
                if (pOut != null) pOut.enabled = !paused;
            }

            bool has2xPriv = _session == null || _session.HasSpeed2xPrivilege;
            bool is2x = has2xPriv && _sim.SpeedScale > 1.5f;
            _txtSpeedBtn.text = is2x ? "×2 速" : (has2xPriv ? "×1 速" : "▶ ×2 速");
            _imgSpeedBg.sprite = UiTokens.UiSprite(is2x ? "ui_btn_gold" : "ui_btn_jade");
            _txtSpeedBtn.color = is2x ? UiTokens.TextDark : Color.white;
            var spdOut = _txtSpeedBtn.GetComponent<Outline>();
            if (spdOut != null) spdOut.enabled = !is2x;

            if (_txtPresetBtn != null && _session != null)
            {
                int si = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
                _txtPresetBtn.text = $"{SkillAndTalentConfig.SpecNames[si]}流派";
                if (_imgPresetBg != null)
                {
                    _imgPresetBg.sprite = UiTokens.UiSprite(si == 0 ? "ui_btn_crimson" : (si == 1 ? "ui_btn_jade" : "ui_btn_gold"));
                    _imgPresetBg.color = Color.white;
                }
                _txtPresetBtn.color = si == 2 ? UiTokens.TextDark : ArtLib.Hex("FFF6DC");
                var preOut = _txtPresetBtn.GetComponent<Outline>();
                if (preOut != null) preOut.enabled = si != 2;
            }

            // 刷新 12 格宣纸装备面板（空槽露剪影 / 已装显水彩品阶晕光 + 焦墨外框 + 净角等级字）
            for (int i = 0; i < 12; i++)
            {
                var eq = _sim.Equipped[i];
                if (eq == null)
                {
                    _slotEmptyBgs[i].enabled = true;
                    _slotSils[i].enabled = true;
                    _slotEquipBgs[i].enabled = false;
                    _slotFrames[i].enabled = false;
                    _slotIcons[i].enabled = false;
                    _slotLvs[i].text = "";
                    _slotEnhs[i].text = "";
                }
                else
                {
                    int rIdx = Mathf.Clamp((int)eq.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                    _slotEmptyBgs[i].enabled = false;
                    _slotSils[i].enabled = false;
                    _slotEquipBgs[i].enabled = true;
                    _slotEquipBgs[i].raycastTarget = true;
                    _slotEquipBgs[i].color = UiTokens.RaritySlotColors[rIdx];
                    _slotFrames[i].enabled = true;

                    var sp = ArtLib.Load(eq.ArtKey);
                    _slotIcons[i].sprite = sp;
                    _slotIcons[i].enabled = sp != null;
                    _slotLvs[i].text = $"{eq.Level}级";
                    int enh = _session != null ? _session.Profile.SlotEnhanceLevels[i] : 0;
                    _slotEnhs[i].text = enh > 0 ? $"+{enh}" : "";
                }
            }

            // 中央【魂晶】能量核心储量铭牌（纯被动战斗燃料指示器，绝不诱导点击抽装）& 右下角【世界之树】清晰标识「树 Lv.X」
            int soul = _session != null ? _session.GetCurrency(CurrencyType.SoulStone) : 0;
            if (_txtSoulCount != null)
            {
                _txtSoulCount.text = $"魂晶 {FormatHudNum(soul)}";
                _txtSoulCount.color = soul > 0 ? ArtLib.Hex("FFE99A") : ArtLib.Hex("D8CEB8");
            }
            if (_soulPillBg != null)
                _soulPillBg.color = soul > 0 ? new Color(0.28f, 0.20f, 0.13f, 0.96f) : new Color(0.18f, 0.14f, 0.11f, 0.92f);
            if (_soulCountOutline != null)
                _soulCountOutline.enabled = true;
            if (_txtTreeLvBadge != null) _txtTreeLvBadge.text = $"树 Lv.{_sim.ForgeLevel}";

            if (_session != null)
            {
                var q = _session.CurrentQuest;
                if (q != null)
                {
                    int prog = _session.GetCurrentQuestProgress();
                    bool ready = _session.CanClaimCurrentQuest();
                    _txtQuestTitle.text = q.Title;
                    if (ready)
                    {
                        _txtQuestProg.text = "★ 已达成 · 点击领奖";
                        _txtQuestProg.color = ArtLib.Hex("12682F");
                    }
                    else
                    {
                        string suffix = "";
                        if (q.GoalType == QuestGoalType.ClearStage && _session.CanChallengeCurrentStageBoss(out _))
                            suffix = " · 挑妖王";
                        else if (GameSession.GetQuestTargetRoute(q, out int reqF, out _, out _)
                            && (reqF < 0 || _session.IsFeatureUnlocked((FeatureId)reqF)))
                            suffix = " · 前往";
                        _txtQuestProg.text = $"({prog}/{q.TargetValue}){suffix}";
                        _txtQuestProg.color = ArtLib.Hex("A82B24");
                    }
                    _questRewardIcon.sprite = UiTokens.UiSprite(UiTokens.CurrencyIconKey(q.RewardCurrency));
                    _txtQuestRewardAmt.text = q.RewardAmount.ToString();
                    _questBarBg.sprite = UiTokens.UiSprite(ready ? "ui_quest_ribbon_ready" : "ui_quest_ribbon");
                    if (_questFocusRim != null)
                        _questFocusRim.color = ready ? ArtLib.Hex("FFD84A") : new Color(0.58f, 0.44f, 0.24f, 0.72f);
                    if (_questRedDot != null) _questRedDot.gameObject.SetActive(ready);
                }
                else
                {
                    _txtQuestTitle.text = "主线阶段圆满 · 冲击高阶妖王";
                    _txtQuestProg.text = "已全部完成";
                    _txtQuestProg.color = ArtLib.Hex("5B4B39");
                    _txtQuestRewardAmt.text = "✓";
                    _questBarBg.sprite = UiTokens.UiSprite("ui_quest_ribbon");
                    if (_questFocusRim != null) _questFocusRim.color = new Color(0.58f, 0.44f, 0.24f, 0.72f);
                    if (_questRedDot != null) _questRedDot.gameObject.SetActive(false);
                }

                if (_txtRealmBadge != null)
                {
                    string rn = _session.CurrentRealm.Name;
                    int dot = rn.IndexOf('·');
                    _txtRealmBadge.text = dot > 0 ? rn.Substring(0, dot) : rn;
                }

                var rd = _session.RedDots;
                bool uArena = _session.IsFeatureUnlocked(FeatureId.Arena);
                bool uRealm = _session.IsFeatureUnlocked(FeatureId.Realm);
                bool uTree = _session.IsFeatureUnlocked(FeatureId.Furnace);
                bool uAuto = _session.IsFeatureUnlocked(FeatureId.AutoBattle);
                Color lockTint = new Color(0.62f, 0.58f, 0.52f, 0.86f);

                if (_arenaCrest != null) _arenaCrest.color = uArena ? Color.white : lockTint;
                if (_realmCrest != null) _realmCrest.color = uRealm ? Color.white : lockTint;
                if (_treeCrest != null) _treeCrest.color = uTree ? Color.white : lockTint;
                if (_autoWheelIcon != null) _autoWheelIcon.color = Color.white;
                if (_arenaLock != null) _arenaLock.SetActive(!uArena);
                if (_realmLock != null) _realmLock.SetActive(!uRealm);
                if (_treeLock != null) _treeLock.SetActive(!uTree);
                if (_autoLock != null) _autoLock.SetActive(false);

                // 右侧 3 枚纹章采用单焦点红点克制（优先级：世界之树 > 境界渡劫 > 演武场），杜绝三红点齐亮分散视线！
                bool treeReady = uTree && rd.WorldTree;
                bool realmReady = uRealm && rd.Realm;
                bool arenaReady = uArena && rd.Arena;
                if (_treeBadgeDot != null) _treeBadgeDot.gameObject.SetActive(treeReady);
                if (_realmBadgeDot != null) _realmBadgeDot.gameObject.SetActive(!treeReady && realmReady);
                if (_arenaBadgeDot != null) _arenaBadgeDot.gameObject.SetActive(!treeReady && !realmReady && arenaReady);

                if (_soulNavDot != null) _soulNavDot.gameObject.SetActive(false);
                if (_autoWheelDot != null) _autoWheelDot.gameObject.SetActive(rd.AutoBattle);

                DrawerKind[] navKinds = { DrawerKind.Sect, DrawerKind.Spirit, DrawerKind.Martial, DrawerKind.Dungeon, DrawerKind.Guild, DrawerKind.Shop };
                FeatureId[] navFeats = { FeatureId.SectHall, FeatureId.SpiritCabinet, FeatureId.MartialHall, FeatureId.Dungeon, FeatureId.Guild, FeatureId.Shop };
                bool[] navFlags = { rd.SectHall, rd.SpiritCabinet, rd.MartialHall, rd.Dungeon, rd.Guild, rd.Shop };
                bool anyDrawerOpen = _router != null && _router.CurrentDrawer != DrawerKind.None;

                // 底部 6 导航采用 Top-2 焦点红点配额（优先突出战力提升核心：武学 > 剑灵 > 秘境 > 坊市 > 宗门 > 仙盟），彻底消灭满屏红点噪声！
                int[] priorityOrder = { 2, 1, 3, 5, 0, 4 };
                bool[] showDot = new bool[6];
                int dotBudget = anyDrawerOpen ? 0 : 2;
                for (int p = 0; p < priorityOrder.Length && dotBudget > 0; p++)
                {
                    int idx = priorityOrder[p];
                    if (_session.IsFeatureUnlocked(navFeats[idx]) && navFlags[idx])
                    {
                        showDot[idx] = true;
                        dotBudget--;
                    }
                }

                for (int i = 0; i < 6; i++)
                {
                    bool unlocked = _session.IsFeatureUnlocked(navFeats[i]);
                    if (_navLocks[i] != null) _navLocks[i].SetActive(!unlocked);
                    if (_navIcons[i] != null) _navIcons[i].color = unlocked ? Color.white : lockTint;
                    if (_navTileBgs[i] != null)
                        _navTileBgs[i].color = unlocked ? new Color(0.30f, 0.22f, 0.15f, 0.84f) : new Color(0.18f, 0.14f, 0.10f, 0.56f);
                    if (_navDots[i] != null) _navDots[i].gameObject.SetActive(showDot[i]);
                }
            }

            RefreshGmQuickButton();
            if (force) RefreshLootModal();
        }

        static string FormatHudNum(int n)
        {
            if (n >= 100000) return $"{n / 10000f:0.0}万";
            return n.ToString();
        }

        static string CurrencyShortName(CurrencyType c)
        {
            switch (c)
            {
                case CurrencyType.Gold: return "铜钱";
                case CurrencyType.ArcaneDust: return "红晶";
                case CurrencyType.SoulStone: return "魂晶";
                case CurrencyType.Jade: return "灵玉";
                case CurrencyType.TalentScroll: return "心法残卷";
                case CurrencyType.EnhanceStone: return "强化石";
                case CurrencyType.SpeedupTicket: return "加速符";
                default: return "秘境令";
            }
        }

        static string FormatAffixLine(EquipItem it)
        {
            if (it == null) return "";
            string s = "";
            if (it.CritRate > 0.001f) s += $"暴击+{(it.CritRate * 100f):0.#}%  ";
            if (it.Lifesteal > 0.001f) s += $"吸血+{(it.Lifesteal * 100f):0.#}%  ";
            if (it.AttackSpeed > 0.001f) s += $"攻速+{(it.AttackSpeed * 100f):0.#}%  ";
            if (it.Affixes != null && it.Affixes.Count > 0)
            {
                for (int i = 0; i < it.Affixes.Count && i < 2; i++)
                {
                    var af = it.Affixes[i];
                    string an = af.Type switch
                    {
                        AffixType.CritRate => "暴击",
                        AffixType.CritDamage => "暴伤",
                        AffixType.Lifesteal => "吸血",
                        AffixType.AttackSpeed => "攻速",
                        AffixType.SkillDamage => "技伤",
                        _ => "妖王伤"
                    };
                    s += $"{an}+{(af.Value * 100f):0.#}% ";
                }
            }
            if (it.SetId != EquipSetId.None)
            {
                string setName = it.SetId == EquipSetId.CanglanWind ? "沧澜风套" : (it.SetId == EquipSetId.ChiyanBurst ? "赤焰爆套" : "玄甲反套");
                s += $"\n套装：[{setName}]";
            }
            return s.Trim();
        }

        void SetLowerDeckVisible(bool visible)
        {
            if (_expBandGo != null) _expBandGo.SetActive(visible);
            if (_skillRowGo != null) _skillRowGo.SetActive(visible);
            if (_gearAreaGo != null) _gearAreaGo.SetActive(visible);
            if (_questStripRt != null) _questStripRt.gameObject.SetActive(visible);
        }

        void RefreshLootModal()
        {
            _lastModalItem = _sim.ActiveModalLoot;
            bool blockedByDrawer = _router != null && _router.CurrentDrawer != DrawerKind.None;
            bool blockedByUnlock = _unlockBannerRt != null && _unlockBannerRt.gameObject.activeSelf;
            if (_lastModalItem == null || blockedByDrawer || blockedByUnlock)
            {
                _lootModalRoot.SetActive(false);
                SetLowerDeckVisible(true);
                if (_soulOrbRt != null && !blockedByDrawer) _soulOrbRt.gameObject.SetActive(true);
                if (PortraitViewport.FloatLayer != null) PortraitViewport.FloatLayer.gameObject.SetActive(true);
                return;
            }
            _lootModalRoot.SetActive(true);
            // 对比面板优雅替代下半屏装备操作区：隐藏下层槽位与技能带杜绝穿透与杂影，保留底栏与上方 100% 实时水墨战场！
            SetLowerDeckVisible(false);
            if (_soulOrbRt != null) _soulOrbRt.gameObject.SetActive(false);
            if (PortraitViewport.FloatLayer != null) PortraitViewport.FloatLayer.gameObject.SetActive(true);
            var it = _lastModalItem;
            var cur = _sim.Equipped[(int)it.Slot];
            int delta = _sim.PreviewEquipPowerDelta(it);

            bool hasOld = cur != null;
            bool isUpgrade = !hasOld || delta > 0;
            if (_txtLootSource != null)
            {
                string origin = _sim.ActiveModalLootFromSoulCrystal
                    ? $"魂晶爆装 · 树 Lv.{_sim.ForgeLevel}"
                    : (_sim.ActiveModalLootFromBoss ? "妖王战利品" : "斩妖掉落");
                if (!hasOld)
                    _txtLootSource.text = $"{origin} · 新部位装备";
                else if (isUpgrade)
                    _txtLootSource.text = $"{origin} · 战力飙升";
                else
                    _txtLootSource.text = $"{origin} · 稀有词条装备";
            }
            _oldCardRt.gameObject.SetActive(hasOld);
            if (!hasOld)
            {
                _newCardRt.anchorMin = _newCardRt.anchorMax = new Vector2(0.5f, 1f);
                _newCardRt.pivot = new Vector2(0.5f, 1f);
                _newCardRt.anchoredPosition = new Vector2(0f, -40f);
            }
            else
            {
                _newCardRt.anchorMin = _newCardRt.anchorMax = new Vector2(1f, 1f);
                _newCardRt.pivot = new Vector2(1f, 1f);
                _newCardRt.anchoredPosition = new Vector2(-8f, -40f);

                int orIdx = Mathf.Clamp((int)cur.Rarity, 0, UiTokens.RarityTextOnPaper.Length - 1);
                _oldName.text = cur.Name;
                _oldName.color = UiTokens.RarityTextOnPaper[orIdx];
                _oldRarity.text = $"[{SimBalance.RarityNames[orIdx]}]";
                _oldRarity.color = UiTokens.RarityTextOnPaper[orIdx];
                _oldSlotLv.text = $"{SimBalance.SlotNames[(int)cur.Slot]}\n{cur.Level} 装备等级";
                _oldIconGlow.color = new Color(UiTokens.RaritySlotColors[orIdx].r, UiTokens.RaritySlotColors[orIdx].g, UiTokens.RaritySlotColors[orIdx].b, 0.36f);
                var oldSp = ArtLib.Load(cur.ArtKey);
                _oldIcon.sprite = oldSp;
                _oldIcon.enabled = oldSp != null;
                _oldStatNames.text = "攻击\n防御\n生命";
                _oldStatVals.text = $"{cur.Attack}\n{cur.Defense}\n{cur.MaxHp}";
            }

            // 右页新装备
            int nrIdx = Mathf.Clamp((int)it.Rarity, 0, UiTokens.RarityTextOnPaper.Length - 1);
            if (_newCardRarityAura != null)
            {
                var rc = UiTokens.RaritySlotColors[nrIdx];
                _newCardRarityAura.color = nrIdx >= 2 ? new Color(rc.r, rc.g, rc.b, 0.58f) : new Color(0f, 0f, 0f, 0f);
            }
            _newName.text = it.Name;
            _newName.color = UiTokens.RarityTextOnPaper[nrIdx];
            _newRarity.text = $"[{SimBalance.RarityNames[nrIdx]}]";
            _newRarity.color = UiTokens.RarityTextOnPaper[nrIdx];
            bool hasVisual = (int)it.Slot <= (int)EquipSlot.Wing;
            _newSlotLv.text = $"{SimBalance.SlotNames[(int)it.Slot]}{(hasVisual ? " · 实时换装" : "")}\n{it.Level} 装备等级";
            _newIconGlow.color = new Color(UiTokens.RaritySlotColors[nrIdx].r, UiTokens.RaritySlotColors[nrIdx].g, UiTokens.RaritySlotColors[nrIdx].b, 0.45f);
            var sp = ArtLib.Load(it.ArtKey);
            _newIcon.sprite = sp;
            _newIcon.enabled = sp != null;

            _newPowerDelta.text = delta >= 0 ? $"战力 +{delta:N0}" : $"战力 {delta:N0}";
            _newPowerDelta.color = delta >= 0 ? ArtLib.Hex("0E5A24") : ArtLib.Hex("8A1212");
            _newStatVals.text = $"{it.Attack}\n{it.Defense}\n{it.MaxHp}";

            // 对比箭头（绿升 / 红降）
            int[] diffs =
            {
                it.Attack - (cur?.Attack ?? 0),
                it.Defense - (cur?.Defense ?? 0),
                it.MaxHp - (cur?.MaxHp ?? 0)
            };
            for (int i = 0; i < 3; i++)
            {
                if (!hasOld || diffs[i] == 0)
                {
                    _statArrows[i].enabled = false;
                }
                else
                {
                    _statArrows[i].enabled = true;
                    _statArrows[i].sprite = UiTokens.UiSprite(diffs[i] > 0 ? "ui_arrow_up" : "ui_arrow_down");
                }
            }

            _newAffixTxt.text = FormatAffixLine(it);
            int dustPreview = SimBalance.SalvageDustByRarity[(int)it.Rarity] + Math.Min(45, it.Level / 2);
            if (_modalSalvageGo != null) _modalSalvageGo.SetActive(hasOld);
            if (_modalEquipRt != null)
            {
                _modalEquipRt.anchoredPosition = hasOld ? new Vector2(120f, 18f) : new Vector2(0f, 18f);
                _modalEquipRt.sizeDelta = hasOld ? new Vector2(228f, 86f) : new Vector2(380f, 86f);
            }
            if (_modalSalvageTxt != null) _modalSalvageTxt.text = $"化红晶 +{dustPreview}";
            if (_modalEquipTxt != null) _modalEquipTxt.text = hasOld ? "替 换" : "穿戴新装备";
            // 主次视觉聚焦：空槽/提升装高亮鎏金「穿戴/替换」，稀有弱装高亮翡翠「化红晶」，一眼零思考防误点！
            if (_modalEquipBg != null) _modalEquipBg.sprite = UiTokens.UiSprite(isUpgrade ? "ui_btn_gold" : "ui_btn_stone");
            if (_modalEquipTxt != null) _modalEquipTxt.color = isUpgrade ? UiTokens.TextDark : ArtLib.Hex("FFF4DC");
            if (_modalSalvageBg != null) _modalSalvageBg.sprite = UiTokens.UiSprite(isUpgrade ? "ui_btn_stone" : "ui_btn_jade");
            if (_modalSalvageTxt != null) _modalSalvageTxt.color = Color.white;
            if (_autoSalvCheckImg != null)
                _autoSalvCheckImg.sprite = UiTokens.UiSprite(_sim.AutoSalvageWorse ? "ui_checkbox_on" : "ui_checkbox_off");
        }

        static Image MakeGlossFillBar(RectTransform parent, string name, Color col)
        {
            var rt = UiTokens.MakeStretch(name, parent);
            var img = UiTokens.AddImage(rt, UiTokens.UiSprite("ui_bar_fill", ArtLib.WhiteRect), col, false, Image.Type.Filled);
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
            img.fillAmount = 1f;
            return img;
        }
    }
}
