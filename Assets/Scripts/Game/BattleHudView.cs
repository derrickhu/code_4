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
    public sealed partial class BattleHudView : MonoBehaviour
    {
        GameSession _session;
        BattleSim _sim;
        BattleStageView _stage;
        PageRouter _router;
        MetaDrawerHost _drawerHost;

        // 顶部状态（纯净赤红血条 + 独立下置 8px 金盾轨，零叠色遮盖红血条！）
        Image _heroHpFill, _heroHpDelayFill, _heroShieldFill, _heroRageFill;
        GameObject _heroShieldTrackGo;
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
        // 首领惜败破壁指津弹窗（宗师护佑 10 分钟 +25% 攻血 RV 触发 + Top-2 动态变强诊断一键直达）
        GameObject _bossRescueModal;
        RectTransform _bossRescueBody;
        Text _txtBossRescueSub;
        BattlePhase _prevHudBattlePhase = BattlePhase.Running;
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
        Text _txtDungeonTimer;
        Text _txtDungeonProgLabel;
        Image _dungeonProgFill;
        GameObject _dungeonMilestoneRoot;
        Image[] _dungeonMilestoneDots = new Image[4];
        Text[] _dungeonMilestoneLbls = new Text[4];

        // 秘境入场开场横幅 & 秘境战后结算大弹窗（杜绝闪屏无感秒退！）
        RectTransform _dungeonIntroBannerRt;
        CanvasGroup _dungeonIntroCg;
        Text _txtDungeonIntroTitle, _txtDungeonIntroSub;
        GameObject _dungeonResultDim;
        RectTransform _dungeonResultCard;
        RectTransform _dungeonResultBody;
        Text _txtDungeonResultTitle;
        bool _dungeonResultShownForCurrentRun;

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
        int[] _renderedSkillBookIds;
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
        RectTransform[] _slotSheenRts = new RectTransform[12];
        Image[] _slotSheenImgs = new Image[12];
        Image[] _slotIcons = new Image[12];
        Text[] _slotLvs = new Text[12];
        Text[] _slotEnhs = new Text[12];
        float[] _slotPulseTimers = new float[12];
        Image _slotForgeBtnDot;
        Text _txtSlotForgeResonance;
        GameObject _slotForgeLock;
        RectTransform _slotForgeBtnRt;

        // 实机试招顶部浮条（武学殿点「试招」立刻退隐抽屉放全屏特效，支持一键「再放一次」或「返回武学殿」）
        GameObject _trialBannerGo;
        Text _txtTrialBanner;
        float _trialBannerTimer;
        int _trialBookId = -1;
        int _trialRuneIdx;
        int _trialReturnTab;

        // 全面屏安全区（微信右上胶囊 + 底部 Home Indicator）动态锚定引用
        RectTransform _topLeftRt, _resBarRt, _stagePanelRt, _bossBarRt, _dungeonBarRt;
        RectTransform _bottomPanelRt, _bottomDockRt, _questStripRt, _lootModalContainerRt;
        GameObject _expBandGo, _skillRowGo, _gearAreaGo;
        RectTransform[] _navBtnRts = new RectTransform[6];

        // 底部单行任务宣纸带 + 右侧 2 徽章（头衔境界/世界之树）+ 6+1 底栏（演武已入底栏第5格！）+ 中央魂晶大球 / 子页返回战斗双态
        RectTransform _soulOrbRt;
        RectTransform _returnBattleRt;
        RectTransform _soulOrbSpinRt;
        Image _soulGlowImg;
        Image _soulOrbBurstRing;
        Image _soulPillBg;
        Outline _soulCountOutline;
        Text _txtSoulCount;
        float _soulOrbPunchTimer;
        float _soulOrbBurstTimer;
        float _hudRefreshAccum;
        readonly string[] _cachedSlotArtKeys = new string[12];
        readonly int[] _cachedSlotLvs = new int[12];
        readonly int[] _cachedSlotEnhs = new int[12];
        readonly int[] _cachedSlotRars = new int[12];
        int _cachedHeroLv = -1;
        int _cachedExp = -1;
        int _cachedExpNeed = -1;
        int _cachedGold = int.MinValue;
        int _cachedDust = int.MinValue;
        int _cachedTopSoul = int.MinValue;
        // 微创新 #2A：【墨火剑意 · 一指斩天】悬空蓄能必杀大招章
        RectTransform _swordIntentRt;
        Image _swordIntentGlow;
        Image _swordIntentFill;
        Image _swordIntentIcon;
        Image _swordIntentPillBg;
        Text _txtSwordIntent;
        // 微创新 #1：【墨火奇遇】主屏悬空奇遇事件徽章（仅主线非首领态出现，零遮挡）
        RectTransform _encounterRt;
        Image _encounterGlow;
        Image _encounterIcon;
        Text _txtEncounterLbl;
        Image _questBarBg, _questFocusRim, _questRewardIcon, _questRedDot;
        Text _txtQuestTitle, _txtQuestProg, _txtQuestRewardAmt;
        Text _txtRealmBadge, _txtTreeLvBadge;
        Image _realmBadgeDot, _treeBadgeDot, _treeBadgeGlow;
        Image[] _navTileBgs = new Image[6];
        Image[] _navGlows = new Image[6];
        Image[] _navIcons = new Image[6];
        Text[] _navLabels = new Text[6];
        Image[] _navDots = new Image[6];
        GameObject[] _navLocks = new GameObject[6];
        Image _soulNavDot;

        // FTUE 渐进解锁锁态与非阻塞引导动效（前 15 分钟顺滑心流）
        RectTransform _questBtnRt, _bossDotRt, _worldTreeBadgeRt, _realmBadgeRt, _martialNavRt;
        Image _realmCrest, _treeCrest, _autoWheelIcon;
        GameObject _realmLock, _treeLock, _autoLock;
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
        GameObject _salvagePreviewPillGo;
        Text _txtSalvagePreview;
        RectTransform _modalEquipRt;
        RectTransform _autoSalvRowRt;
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
        internal RectTransform AuditSlotForgeBtnRt => _slotForgeBtnRt;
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

            var card = UiTokens.MakeRect("Card", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(940f, 680f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var hdr = UiTokens.MakeRect("WoodHeader", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 90f));
            hdr.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtLiveOpsTitle = UiTokens.AddText(hdr, "限时江湖活动", 38, ArtLib.Hex("FFF4CF"), TextAnchor.MiddleCenter, true, true);

            UiTokens.MakeCloseSeal(card, new Vector2(1f, 1f), new Vector2(-46f, -50f), 68f, () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _liveOpsModal.SetActive(false);
            });

            var bodyTray = UiTokens.MakeRect("BodyTray", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(856f, 356f));
            UiTokens.AddImage(bodyTray, UiTokens.UiSprite("ui_parchment_card"), new Color(0.93f, 0.88f, 0.78f, 0.96f));
            _txtLiveOpsBody = UiTokens.AddText(UiTokens.MakeStretch("Txt", bodyTray, 28f, 18f, 28f, 18f),
                "", 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
            _txtLiveOpsBody.lineSpacing = 1.38f;

            var btnRt = UiTokens.MakeRect("ClaimBtn", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(440f, 96f));
            _imgLiveOpsBtn = UiTokens.AddImage(btnRt, UiTokens.UiSprite("ui_btn_gold"), Color.white, true);
            _imgLiveOpsBtn.type = Image.Type.Sliced;
            _txtLiveOpsBtn = UiTokens.AddText(btnRt, "领 取 豪 礼", 36, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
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
            _txtLiveOpsBtn.text = canClaim ? "领 取 豪 礼" : "✓ 已领取";
            _txtLiveOpsBtn.color = canClaim ? UiTokens.TextDark : Color.white;
        }

        /// <summary>供自动化验收脚本直接展示恭喜获得弹窗。</summary>
        public void ShowRewardToastForInspect(CurrencyType c, int amount, string label)
            => TriggerRewardToast(c, amount, label);

        public void InspectDrawerTab(DrawerKind kind, int subTab, bool openSubOverlay = false)
            => _drawerHost?.SetInspectState(kind, subTab, openSubOverlay);

        /// <summary>实机试招：立刻收起武学殿，0 消耗 0 冷却当场在活战场挥出选定神技全套特效，并展示顶部返殿浮条。</summary>
        public void StartLiveSkillTrial(int skillBookId, int runeIdx, int returnTab)
        {
            if (_sim == null) return;
            int bookId = Math.Clamp(skillBookId, 0, SkillAndTalentConfig.TotalHeroSkills - 1);
            int rune = Math.Clamp(runeIdx, 0, 2);
            _trialBookId = bookId;
            _trialRuneIdx = rune;
            _trialReturnTab = Math.Clamp(returnTab, 0, 2);
            _trialBannerTimer = 11.0f;

            _drawerHost?.HideSubModal();
            _router?.CloseDrawer();
            if (_sim.IsPaused) _sim.IsPaused = false;

            int lv = (_session != null && _session.IsHeroSkillOwned(bookId)) ? _session.GetHeroSkillLevel(bookId) : 5;
            int star = (_session != null && _session.IsHeroSkillOwned(bookId)) ? _session.GetHeroSkillStar(bookId) : 3;
            _sim.TryCastPreviewSkill(bookId, rune, lv, star);

            if (_trialBannerGo != null)
            {
                var def = SkillAndTalentConfig.GetHeroSkill(bookId);
                var rDef = SkillAndTalentConfig.GetHeroSkillRune(bookId, rune);
                if (_txtTrialBanner != null)
                    _txtTrialBanner.text = $"试招【{def.Name}】· {rDef.VisualTag}";
                _trialBannerGo.SetActive(true);
                _trialBannerGo.transform.SetAsLastSibling();
            }
            ShadowForge.Platform.Haptics.Light();
            RefreshAll(true);
        }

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
            _sim.HoldDungeonResultForUi = true;
            _stage = stage;
            _router = new PageRouter();
            _displayedPower = sim.Stats.TotalPower;
            _lastTrackedPower = _displayedPower;
            _lastStageIndex = sim.StageIndex;
            _prevHudBattlePhase = sim.Phase;

            BuildTopHud(uiRoot);
            BuildBossBar(uiRoot);
            BuildBottomPanel(uiRoot);
            BuildSwordIntentWidget(uiRoot);
            BuildEncounterWidget(uiRoot);
            BuildLiveSkillTrialBanner(uiRoot);

            if (_session != null)
            {
                var hostGo = new GameObject("MetaDrawerHost");
                hostGo.transform.SetParent(transform, false);
                _drawerHost = hostGo.AddComponent<MetaDrawerHost>();
                _drawerHost.Init(_session, _router, uiRoot, () => RefreshAll(true));
                _drawerHost.OnRequestLiveSkillTrial = StartLiveSkillTrial;
                _router.OnDrawerChanged += kind =>
                {
                    if (kind != DrawerKind.None && _trialBannerGo != null && _trialBannerGo.activeSelf)
                    {
                        _trialBannerGo.SetActive(false);
                        _trialBannerTimer = 0f;
                    }
                    UpdateNavHighlight(kind);
                    RefreshLootModal();
                    RefreshGmQuickButton();
                };
            }

            ShadowForge.Platform.Gm.Changed += RefreshGmQuickButton;
            if (_stage != null)
                _stage.OnSoulCatalystTriggered += HandleSoulCatalystPulse;

            BuildLootModal(uiRoot);
            BuildLiveOpsEventModal(uiRoot);
            BuildBossRescueModal(uiRoot);
            BuildDungeonOverlays(uiRoot);
            BuildAnimatedBanners(uiRoot);
            BuildFtueGuideOverlay(uiRoot);
            _lastSeenUnlockMask = _session != null ? _session.Profile.UnlockedFeatureMask : 0;

            _txtPower.text = UiTokens.FormatPowerNum(_displayedPower);
            PortraitViewport.SafeAreaChanged += ApplySafeAreaLayout;
            ApplySafeAreaLayout();
            RefreshAll(true);
        }

        void OnDestroy()
        {
            ShadowForge.Platform.Gm.Changed -= RefreshGmQuickButton;
            if (_stage != null)
                _stage.OnSoulCatalystTriggered -= HandleSoulCatalystPulse;
            PortraitViewport.SafeAreaChanged -= ApplySafeAreaLayout;
        }

        void HandleSoulCatalystPulse(int soulUsed, int extraDust)
        {
            _soulOrbPunchTimer = 0.34f;
            _soulOrbBurstTimer = 0.28f;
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
            if (_dungeonBarRt != null) _dungeonBarRt.anchoredPosition = new Vector2(0f, topBaseY - 196f);
            _powerBannerBaseY = topBaseY - 246f;
            if (_powerBannerRt != null) _powerBannerRt.anchoredPosition = new Vector2(0f, _powerBannerBaseY);

            const float baseBottomH = 872f;
            if (_bottomPanelRt != null) _bottomPanelRt.sizeDelta = new Vector2(0f, baseBottomH + botSafe);
            if (_bottomDockRt != null) _bottomDockRt.sizeDelta = new Vector2(0f, 172f + botSafe);
            if (_questStripRt != null) _questStripRt.anchoredPosition = new Vector2(0f, 172f + botSafe);
            // 装备对比弹窗停靠下半屏装备操作区（y=170..832，全面屏亦 <=897 < 900），彻底释放整块上半屏实时水墨战场！
            if (_lootModalContainerRt != null) _lootModalContainerRt.anchoredPosition = new Vector2(0f, 170f + botSafe);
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
            if (_swordIntentRt != null)
                _swordIntentRt.anchoredPosition = new Vector2(-18f, baseBottomH + botSafe + 340f);
            if (_encounterRt != null)
                _encounterRt.anchoredPosition = new Vector2(-18f, baseBottomH + botSafe + 522f);
        }

    }
}
