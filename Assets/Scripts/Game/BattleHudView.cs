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
        Image _heroHpFill, _heroHpDelayFill, _heroRageFill;
        Text _txtHeroLv, _txtHeroTitle, _txtPower, _txtGold, _txtDust, _txtStageName, _txtBossPct;
        Image[] _waveDots;
        Image _waveBossRing;

        // Boss 20 管血条 & 秘境顶栏
        GameObject _bossBarPanel;
        Image _bossHpBack, _bossHpFront;
        Text _txtBossName, _txtBossBars, _txtBossTimer;
        GameObject _dungeonBarPanel;
        Text _txtDungeonInfo;

        // 商业级独立动效横幅（战力飙升 / 战斗胜利 / 恭喜获得）
        RectTransform _powerBannerRt;
        CanvasGroup _powerBannerCg;
        Text _txtBannerPower, _txtBannerDelta;
        float _powerBannerTimer;
        int _powerBannerBase;
        int _powerBannerAccDelta;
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

        // 经验 & 技能带
        Image _expFill;
        Text _txtExpLv, _txtExpVal;
        Image[] _skillCdOverlays;
        Image[] _skillGlowRings;
        Text[] _skillNames;
        RectTransform _autoWheelRt;
        Image _autoWheelGlow;
        Image _autoWheelDot;
        Text _txtSpeedBtn, _txtPresetBtn;
        Image _imgSpeedBg;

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

        // 底部单行任务宣纸带 + 右侧 3 徽章（演武场/头衔境界/世界之树）+ 6+1 底栏 + 中央魂晶直召大球
        RectTransform _soulOrbRt;
        RectTransform _soulOrbSpinRt;
        Image _soulGlowImg;
        Text _txtSoulCount;
        float _soulOrbPunchTimer;
        Image _questBarBg, _questRewardIcon, _questRedDot;
        Text _txtQuestTitle, _txtQuestProg, _txtQuestRewardAmt;
        Text _txtRealmBadge, _txtTreeLvBadge;
        Image _arenaBadgeDot, _realmBadgeDot, _treeBadgeDot, _treeBadgeGlow;
        Image[] _navGlows = new Image[6];
        Image[] _navIcons = new Image[6];
        Text[] _navLabels = new Text[6];
        Image[] _navDots = new Image[6];
        Image _soulNavDot;

        // 左右独立双页撕边羊皮纸装备对比弹窗
        GameObject _lootModalRoot;
        RectTransform _oldCardRt, _newCardRt;
        Image _newCardRarityAura;
        Image _oldIconGlow, _oldIcon;
        Text _oldName, _oldRarity, _oldSlotLv, _oldStatNames, _oldStatVals;
        Image _newIconGlow, _newIcon;
        Text _newName, _newRarity, _newSlotLv, _newPowerDelta, _newStatNames, _newStatVals, _newAffixTxt;
        Image[] _statArrows = new Image[3];
        Image _autoSalvCheckImg;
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

        static readonly string[] StageZoneNames =
        {
            "墨韵竹林", "银杏孤峰", "伏妖古刹", "赤焰妖窟"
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

        /// <summary>供自动化验收脚本直接展示恭喜获得弹窗。</summary>
        public void ShowRewardToastForInspect(CurrencyType c, int amount, string label)
            => TriggerRewardToast(c, amount, label);

        public void InspectDrawerTab(DrawerKind kind, int subTab, bool openSubOverlay = false)
            => _drawerHost?.SetInspectState(kind, subTab, openSubOverlay);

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
                };
            }

            BuildLootModal(uiRoot);
            BuildAnimatedBanners(uiRoot);

            _txtPower.text = _displayedPower.ToString();
            RefreshAll(true);
        }

        // ==================== 1. 顶部通透浮空 HUD ====================

        void BuildTopHud(RectTransform root)
        {
            // 左上：完全取消大块半透明灰盒！头像方框 + 右侧粗墨血/怒条 + 双剑刷墨战力直接融入青岚远山
            var topLeft = UiTokens.MakeRect("TopLeft", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -86f), new Vector2(404f, 134f));
            topLeft.pivot = new Vector2(0f, 1f);

            // 头像（110×110，叠放手绘鎏金方框；点击打开【侠客档案 · 设置与账号】弹窗）
            var avRoot = UiTokens.MakeRect("AvatarRoot", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(110f, 110f));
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

            // 头像下缘称号铭牌（对标 1_20mb.mp4「冒险家」）
            var titlePlate = UiTokens.MakeRect("TitlePlate", avRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -12f), new Vector2(114f, 32f));
            UiTokens.AddImage(titlePlate, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("594A3D"));
            _txtHeroTitle = UiTokens.AddText(titlePlate, "凡胎初阶", 18, ArtLib.Hex("FFF4D6"), TextAnchor.MiddleCenter, true, true);

            // 右侧信息柱（x = 118）
            var nameRibbon = UiTokens.MakeRect("NameRibbon", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -2f), new Vector2(276f, 34f));
            nameRibbon.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(nameRibbon, UiTokens.UiSprite("ui_res_ribbon"), Color.white);
            var nameTxtRt = UiTokens.MakeRect("NameTxt", nameRibbon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(180f, 32f));
            nameTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(nameTxtRt, "墨羽侠客", 22, ArtLib.Hex("FFF9EC"), TextAnchor.MiddleLeft, true, true);

            var lvRt = UiTokens.MakeRect("LvTxt", nameRibbon, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(76f, 30f));
            lvRt.pivot = new Vector2(1f, 0.5f);
            _txtHeroLv = UiTokens.AddText(lvRt, "Lv.1", 19, ArtLib.Hex("FFE27A"), TextAnchor.MiddleRight, true, true);

            // 粗墨血条（带白金延迟扣血条 + 顶部漫画高光）
            var hpFrame = UiTokens.MakeRect("HpFrame", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -38f), new Vector2(266f, 24f));
            hpFrame.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(hpFrame, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var hpInner = UiTokens.MakeStretch("HpIn", hpFrame, 4f, 4f, 4f, 4f);
            _heroHpDelayFill = MakeGlossFillBar(hpInner, "HpDelay", ArtLib.Hex("FFE8A0"));
            _heroHpFill = MakeGlossFillBar(hpInner, "HpFill", ArtLib.Hex("E5353B"));

            // 粗墨怒气条
            var rageFrame = UiTokens.MakeRect("RageFrame", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -64f), new Vector2(266f, 14f));
            rageFrame.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(rageFrame, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var rageInner = UiTokens.MakeStretch("RageIn", rageFrame, 3f, 3f, 3f, 3f);
            _heroRageFill = MakeGlossFillBar(rageInner, "RageFill", ArtLib.Hex("F7B924"));

            // 战力行：朱红刷墨底 + 交叉烈焰双剑图标 + 粗黑描边金橙数字（100% 复刻 1_20mb.mp4！）
            var pwRow = UiTokens.MakeRect("PowerRow", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(116f, -84f), new Vector2(268f, 44f));
            pwRow.pivot = new Vector2(0f, 1f);
            var pwStreak = UiTokens.MakeRect("Streak", pwRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(228f, 34f));
            pwStreak.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(pwStreak, UiTokens.UiSprite("ui_power_streak"), new Color(1f, 1f, 1f, 0.88f), false, Image.Type.Simple);

            UiTokens.AddIcon(pwRow, "PwIcon", UiTokens.UiSprite("ic_power_swords"), new Vector2(0f, 0.5f), new Vector2(24f, 2f), new Vector2(46f, 46f));
            var pwTxtRt = UiTokens.MakeRect("PwTxt", pwRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(54f, 0f), new Vector2(210f, 40f));
            pwTxtRt.pivot = new Vector2(0f, 0.5f);
            _txtPower = UiTokens.AddText(pwTxtRt, "0", 29, ArtLib.Hex("FFCE48"), TextAnchor.MiddleLeft, true, true, true);

            // 顶部中偏右：红晶（升级世界之树）& 铜钱（刷墨黑带 + 越界大图标 + 金色加号快捷入口，留足右上微信胶囊安全区！）
            var resBar = UiTokens.MakeRect("ResBar", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(432f, -86f), new Vector2(440f, 46f));
            resBar.pivot = new Vector2(0f, 1f);
            _txtDust = BuildCurrencyRibbon(resBar, "DustRes", new Vector2(0f, 0f), 208f, "ic_dust", ArtLib.Hex("FFE6EE"), () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _router?.OpenDrawer(DrawerKind.WorldTree);
            });
            _txtGold = BuildCurrencyRibbon(resBar, "GoldRes", new Vector2(226f, 0f), 208f, "ic_gold", ArtLib.Hex("FFF6D2"), () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _router?.OpenDrawer(DrawerKind.Shop);
            });

            // 关卡名 + 5 节点妖王进度条（通透浮空，右端炎魔牛王可点开【关卡首领挑战弹窗】！）
            var stagePanel = UiTokens.MakeRect("StagePanel", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(434f, -142f), new Vector2(432f, 92f));
            stagePanel.pivot = new Vector2(0f, 1f);

            var stNameRt = UiTokens.MakeRect("StageTitle", stagePanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-10f, -2f), new Vector2(360f, 34f));
            stNameRt.pivot = new Vector2(0.5f, 1f);
            _txtStageName = UiTokens.AddText(stNameRt, "[墨韵竹林] 第 1 关", 23, ArtLib.Hex("FFF5CC"), TextAnchor.MiddleCenter, true, true);

            // 5 节点暗墨横轨 + 金橙进度点 + 右端炎魔牛王圆章（点击弹出首领挑战详情弹窗！）
            var track = UiTokens.MakeRect("WaveTrack", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-34f, 28f), new Vector2(262f, 10f));
            UiTokens.AddImage(track, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("231913"));

            _waveDots = new Image[BattleSim.WavesPerStage];
            for (int i = 0; i < BattleSim.WavesPerStage; i++)
            {
                float x = -156f + i * 56f;
                var dot = UiTokens.MakeRect($"Dot_{i}", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 28f), new Vector2(26f, 26f));
                dot.pivot = new Vector2(0.5f, 0.5f);
                _waveDots[i] = UiTokens.AddImage(dot, UiTokens.UiSprite("ui_wave_dot", ArtLib.CircleSoft), ArtLib.Hex("6B5C4B"), false, Image.Type.Simple);
            }

            var bDot = UiTokens.MakeRect("BossDot", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(138f, 30f), new Vector2(68f, 68f));
            _waveBossRing = UiTokens.AddImage(bDot, ArtLib.CircleRing, ArtLib.Hex("F04238"), true, Image.Type.Simple);
            var bSp = ArtLib.Load("Icons/boss_bull_icon");
            if (bSp != null)
                UiTokens.AddIcon(bDot, "BossDotIcon", bSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58f, 58f));
            else
                UiTokens.AddText(bDot, "王", 22, Color.white, TextAnchor.MiddleCenter, true, true);

            bDot.gameObject.AddComponent<UiPressScale>();
            bDot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _router?.ToggleDrawer(DrawerKind.BossPreview);
            });

            var pctRt = UiTokens.MakeRect("BossPct", bDot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(96f, 24f));
            _txtBossPct = UiTokens.AddText(pctRt, "0%", 18, ArtLib.Hex("FFE69C"), TextAnchor.MiddleCenter, true, true, true);
        }

        Text BuildCurrencyRibbon(RectTransform parent, string name, Vector2 pos, float width, string iconKey, Color numCol, Action onClick = null)
        {
            var box = UiTokens.MakeRect(name, parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), pos, new Vector2(width, 42f));
            box.pivot = new Vector2(0f, 0.5f);
            var rib = UiTokens.MakeRect("Rib", box, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(14f, 0f), new Vector2(-14f, 38f));
            UiTokens.AddImage(rib, UiTokens.UiSprite("ui_res_ribbon"), Color.white, onClick != null);
            UiTokens.AddIcon(box, "Icon", UiTokens.UiSprite(iconKey), new Vector2(0f, 0.5f), new Vector2(22f, 2f), new Vector2(48f, 48f));
            UiTokens.AddIcon(box, "Plus", UiTokens.UiSprite("ui_plus_badge"), new Vector2(0f, 0f), new Vector2(40f, 6f), new Vector2(26f, 26f));
            var txtRt = UiTokens.MakeRect("Val", box, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(24f, 0f), new Vector2(-58f, 36f));
            if (onClick != null)
            {
                box.gameObject.AddComponent<UiPressScale>();
                box.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick());
            }
            return UiTokens.AddText(txtRt, "0", 23, numCol, TextAnchor.MiddleCenter, true, true, true);
        }

        // ==================== 2. Boss 20 管分层血条 & 秘境顶栏 ====================

        void BuildBossBar(RectTransform root)
        {
            // 对标 ref_00_03_00.png：修长精致单行 20 管彩血条 + 嵌左 ×20 + 嵌右牛王徽章与斜黑名牌 + 中下沙漏倒计时
            var panel = UiTokens.MakeRect("BossBarPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -242f), new Vector2(780f, 118f));
            panel.pivot = new Vector2(0.5f, 1f);
            _bossBarPanel = panel.gameObject;

            var frame = UiTokens.MakeRect("BarFrame", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-18f, -14f), new Vector2(624f, 36f));
            frame.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(frame, UiTokens.UiSprite("ui_bar_frame"), Color.white);

            var inner = UiTokens.MakeStretch("BarInner", frame, 5f, 5f, 5f, 5f);
            _bossHpBack = UiTokens.AddImage(inner, UiTokens.UiSprite("ui_bar_fill", ArtLib.WhiteRect), BossBarPalette[0], false, Image.Type.Simple);
            _bossHpFront = MakeGlossFillBar(inner, "Front", BossBarPalette[1]);

            // 左端嵌入式 ×20 鎏金数字
            var barsRt = UiTokens.MakeRect("BarsTxt", frame, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(96f, 34f));
            barsRt.pivot = new Vector2(0f, 0.5f);
            _txtBossBars = UiTokens.AddText(barsRt, "×20", 23, ArtLib.Hex("FFE98C"), TextAnchor.MiddleLeft, true, true, true);

            // 右端骑跨牛王徽章 + 下方斜切黑底名牌
            var bullBadge = UiTokens.MakeRect("BullBadge", frame, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(12f, 4f), new Vector2(88f, 88f));
            var bullSp = ArtLib.Load("Icons/boss_bull_icon");
            if (bullSp != null)
                UiTokens.AddIcon(bullBadge, "Img", bullSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));

            var namePlaque = UiTokens.MakeRect("NamePlaque", bullBadge, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(176f, 32f));
            UiTokens.AddImage(namePlaque, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.09f, 0.07f, 0.94f));
            _txtBossName = UiTokens.AddText(namePlaque, "炎魔牛王", 20, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            // 中下沙漏倒计时（ic_hourglass + 粗墨大号数字）
            var timerBox = UiTokens.MakeRect("BossTimerBox", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-12f, 12f), new Vector2(160f, 44f));
            UiTokens.AddIcon(timerBox, "Hourglass", UiTokens.UiSprite("ic_hourglass"), new Vector2(0.5f, 0.5f), new Vector2(-36f, 0f), new Vector2(36f, 36f));
            _txtBossTimer = UiTokens.AddText(
                UiTokens.MakeRect("Sec", timerBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(22f, 0f), new Vector2(90f, 40f)),
                "40", 30, ArtLib.Hex("FFF9E6"), TextAnchor.MiddleLeft, true, true, true);

            _bossBarPanel.SetActive(false);

            // 妖窟秘境顶部横幅（古木横匾 + 漫画朱砂退出钮）
            var dPanel = UiTokens.MakeRect("DungeonBarPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -242f), new Vector2(860f, 76f));
            dPanel.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(dPanel, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtDungeonInfo = UiTokens.AddText(
                UiTokens.MakeRect("DInfo", dPanel, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(610f, 52f)),
                "妖窟秘境挑战中", 23, ArtLib.Hex("9CF2FF"), TextAnchor.MiddleLeft, true, true);
            _txtDungeonInfo.rectTransform.pivot = new Vector2(0f, 0.5f);

            UiTokens.MakeComicButton(dPanel, "ExitDungeon", new Vector2(1f, 0.5f), new Vector2(-108f, 0f), new Vector2(174f, 54f),
                "退出秘境", UiBtnStyle.Crimson, 21, () =>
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
            const float totalH = 826f;
            var bottom = UiTokens.MakeRect("BottomPanel", root, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, totalH));
            bottom.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(bottom, ArtLib.WhiteRect, UiTokens.InkDark);

            // ----- A. 顶部雕刻石砖经验分隔带（高 54px） -----
            var expBand = UiTokens.MakeRect("ExpBand", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 54f));
            expBand.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(expBand, ArtLib.WhiteRect, ArtLib.Hex("231B15"));

            // 雕刻青石砖底边饰条（贯穿全宽，完美还原 ref_00_03_00.png 的石砖架构感！）
            var topStone = UiTokens.MakeStoneTrim(expBand, "TopStoneTrim", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), 18f);
            topStone.rectTransform.pivot = new Vector2(0.5f, 0f);

            // 左侧方章等级牌
            var expLvBox = UiTokens.MakeRect("ExpLv", expBand, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -2f), new Vector2(54f, 34f));
            expLvBox.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(expLvBox, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("749C42"));
            _txtExpLv = UiTokens.AddText(expLvBox, "1", 21, ArtLib.Hex("FFFDE6"), TextAnchor.MiddleCenter, true, true, true);

            // 中段粗墨光泽绿色经验条
            var expFrame = UiTokens.MakeRect("ExpFrame", expBand, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(0f, 26f));
            expFrame.pivot = new Vector2(0.5f, 1f);
            expFrame.offsetMin = new Vector2(76f, expFrame.offsetMin.y);
            expFrame.offsetMax = new Vector2(-264f, expFrame.offsetMax.y);
            UiTokens.AddImage(expFrame, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var expIn = UiTokens.MakeStretch("ExpIn", expFrame, 3f, 3f, 3f, 3f);
            _expFill = MakeGlossFillBar(expIn, "ExpFill", ArtLib.Hex("6AD945"));
            _txtExpVal = UiTokens.AddText(expFrame, "0/80", 18, Color.white, TextAnchor.MiddleCenter, true, true, true);

            // 右端双精致小钮：倍速 ×1/×2 + 流派快切（不挤占技能槽空间！）
            var spdRt = UiTokens.MakeRect("SpeedChip", expBand, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-150f, -2f), new Vector2(102f, 34f));
            spdRt.pivot = new Vector2(1f, 1f);
            _imgSpeedBg = UiTokens.AddImage(spdRt, UiTokens.UiSprite("ui_btn_stone"), Color.white, true);
            _txtSpeedBtn = UiTokens.AddText(spdRt, "×1 速", 18, ArtLib.Hex("FFE696"), TextAnchor.MiddleCenter, true, true);
            spdRt.gameObject.AddComponent<UiPressScale>();
            spdRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _sim.SpeedScale = _sim.SpeedScale < 1.5f ? 2.0f : 1.0f;
                if (_session != null) _session.ApplyAutoSettings(a => a.SpeedScale = _sim.SpeedScale);
                RefreshAll(false);
            });

            var preRt = UiTokens.MakeRect("PresetChip", expBand, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -2f), new Vector2(128f, 34f));
            preRt.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(preRt, UiTokens.UiSprite("ui_btn_stone"), ArtLib.Hex("E8D5B2"), true);
            _txtPresetBtn = UiTokens.AddText(preRt, "狂刃流派", 18, ArtLib.Hex("FFF6D8"), TextAnchor.MiddleCenter, true, true);
            preRt.gameObject.AddComponent<UiPressScale>();
            preRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                if (_session != null)
                {
                    int next = (_session.Profile.ActivePresetIndex + 1) % 3;
                    _session.SwitchBuildPreset(next);
                }
                RefreshAll(false);
            });

            // ----- B. 暖革质感 5 技能圆章带 + 右端发光自动挂机旋转章（高 140px） -----
            var skillRow = UiTokens.MakeRect("SkillRow", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -54f), new Vector2(0f, 140f));
            skillRow.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(skillRow, UiTokens.UiSprite("ui_skill_belt_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Simple);

            // 贯穿 5 枚古铜技能座的暗铜连链
            var chain = UiTokens.MakeRect("SkillChain", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(78f, 8f), new Vector2(688f, 10f));
            chain.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(chain, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("594430"));

            int skCount = _sim.Skills.Count;
            _skillCdOverlays = new Image[skCount];
            _skillGlowRings = new Image[skCount];
            _skillNames = new Text[skCount];

            for (int i = 0; i < skCount; i++)
            {
                int idx = i;
                var sk = _sim.Skills[i];
                float cx = 94f + i * 162f;

                var slot = UiTokens.MakeRect($"Skill_{i}", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(cx, 8f), new Vector2(124f, 124f));
                slot.pivot = new Vector2(0.5f, 0.5f);

                // 怒气就绪动态鎏金外晕（在古铜座背后泛出暖金辉光）
                var glowRt = UiTokens.MakeRect("Glow", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(138f, 138f));
                _skillGlowRings[i] = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.82f, 0.25f, 0f), false, Image.Type.Simple);

                // 四向尖饰古铜圆章底座（100% 复刻 ref_00_03_00.png）
                UiTokens.AddImage(UiTokens.MakeStretch("Socket", slot), UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);

                // 内嵌圆形遮罩 + 5 枚全手绘国潮回纹技能圆章
                var maskRt = UiTokens.MakeRect("IconMask", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
                UiTokens.AddImage(maskRt, ArtLib.CircleSoft, Color.white, false, Image.Type.Simple);
                maskRt.gameObject.AddComponent<Mask>().showMaskGraphic = false;

                var iconSp = ArtLib.Load(sk.IconKey);
                if (iconSp != null)
                {
                    var icRt = UiTokens.MakeRect("Icon", maskRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f));
                    UiTokens.AddImage(icRt, iconSp, Color.white, false, Image.Type.Simple).preserveAspect = true;
                }
                else
                {
                    var icRt = UiTokens.MakeStretch("IconFallback", maskRt);
                    UiTokens.AddImage(icRt, ArtLib.WhiteRect, ArtLib.Hex("3B2D22"));
                    UiTokens.AddText(icRt, sk.Name.Substring(0, 1), 36, ArtLib.Hex("FFE696"), TextAnchor.MiddleCenter, true, true);
                }

                // 冷却暗影遮罩
                var cdRt = UiTokens.MakeStretch("CdMask", maskRt);
                var cdImg = UiTokens.AddImage(cdRt, ArtLib.WhiteRect, new Color(0.06f, 0.04f, 0.02f, 0.72f), false, Image.Type.Filled);
                cdImg.fillMethod = Image.FillMethod.Vertical;
                cdImg.fillOrigin = 0;
                cdImg.fillAmount = 0f;
                _skillCdOverlays[i] = cdImg;

                // 技能名直接粗墨描边浮于圆章底缘（通透无黑胶囊块！）
                var nmRt = UiTokens.MakeRect("Name", slot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(138f, 26f));
                _skillNames[i] = UiTokens.AddText(nmRt, sk.Name, 18, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

                slot.gameObject.AddComponent<UiPressScale>();
                slot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _sim.TryCastSkill((SkillId)idx, true);
                });
            }

            // 技能带最右侧：发光古铜旋转自动战斗大圆章（100% 复刻 ref_00_00_43.png / ref_00_03_00.png 右端圆钮！）
            var autoSocket = UiTokens.MakeRect("AutoBattleWheel", skillRow, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-92f, 6f), new Vector2(114f, 114f));
            autoSocket.pivot = new Vector2(0.5f, 0.5f);
            var autoGlowRt = UiTokens.MakeRect("AutoGlow", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(134f, 134f));
            _autoWheelGlow = UiTokens.AddImage(autoGlowRt, ArtLib.CircleSoft, new Color(1f, 0.84f, 0.25f, 0.28f), false, Image.Type.Simple);
            UiTokens.AddImage(UiTokens.MakeStretch("AutoBg", autoSocket), UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);
            _autoWheelRt = UiTokens.MakeRect("GearIcon", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f));
            UiTokens.AddImage(_autoWheelRt, UiTokens.UiSprite("badge_auto"), Color.white, false, Image.Type.Simple).preserveAspect = true;
            _autoWheelDot = UiTokens.MakeRedDot(autoSocket, new Vector2(-6f, -6f), 26f);
            UiTokens.AddText(UiTokens.MakeRect("AutoLbl", autoSocket, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(118f, 24f)),
                "自动战斗", 18, ArtLib.Hex("FFE999"), TextAnchor.MiddleCenter, true, true);
            autoSocket.gameObject.AddComponent<UiPressScale>();
            autoSocket.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _router?.ToggleDrawer(DrawerKind.AutoSettings);
            });

            // ----- C. 宣纸纹理 12 格装备面板（高 364px） -----
            var gearArea = UiTokens.MakeRect("GearArea", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -194f), new Vector2(0f, 364f));
            gearArea.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(gearArea, UiTokens.UiSprite("ui_parchment_gear_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Simple);

            // 左侧大重剑纵槽（174 × 328）
            CreateEquipSlotBox(gearArea, EquipSlot.Weapon, new Vector2(24f, -18f), new Vector2(174f, 328f));

            EquipSlot[] row1 = { EquipSlot.Helmet, EquipSlot.Chest, EquipSlot.Shoulder, EquipSlot.Gloves, EquipSlot.Boots, EquipSlot.Wing };
            EquipSlot[] row2 = { EquipSlot.Belt, EquipSlot.Necklace, EquipSlot.Ring, EquipSlot.Earring, EquipSlot.Charm };

            float startX = 212f;
            float cellW = 132f;
            float gap = 10f;
            for (int i = 0; i < row1.Length; i++)
                CreateEquipSlotBox(gearArea, row1[i], new Vector2(startX + i * (cellW + gap), -18f), new Vector2(cellW, 158f));
            for (int i = 0; i < row2.Length; i++)
            {
                float w = i == 4 ? cellW * 2f + gap : cellW;
                CreateEquipSlotBox(gearArea, row2[i], new Vector2(startX + i * (cellW + gap), -188f), new Vector2(w, 158f));
            }

            // ----- D. 主线宣纸任务带 + 右侧 3 枚金属纹章（高 110px） -----
            var questStrip = UiTokens.MakeRect("QuestStrip", bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 158f), new Vector2(0f, 110f));
            questStrip.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(questStrip, UiTokens.UiSprite("ui_quest_strip_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Simple);

            // 左侧：单行主线任务羊皮卷带（干净收止在中央石金炼魂炉祭坛左侧，绝不互压！）
            var questBtnRt = UiTokens.MakeRect("MainQuestBar", questStrip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 2f), new Vector2(416f, 84f));
            questBtnRt.pivot = new Vector2(0f, 0.5f);
            _questBarBg = UiTokens.AddImage(questBtnRt, UiTokens.UiSprite("ui_quest_ribbon"), Color.white, true);

            // 任务左侧奖励图标小格
            var qIcBox = UiTokens.MakeRect("QRewardBox", questBtnRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(64f, 64f));
            qIcBox.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(qIcBox, UiTokens.UiSprite("ui_slot_empty"), Color.white);
            _questRewardIcon = UiTokens.AddIcon(qIcBox, "QIcon", UiTokens.UiSprite("ic_soul"), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(50f, 50f));
            _txtQuestRewardAmt = UiTokens.AddText(
                UiTokens.MakeRect("QAmt", qIcBox, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-4f, 2f), new Vector2(58f, 24f)),
                "5", 18, Color.white, TextAnchor.LowerRight, true, true, true);
            _txtQuestRewardAmt.rectTransform.pivot = new Vector2(1f, 0f);

            _txtQuestTitle = UiTokens.AddText(
                UiTokens.MakeRect("QTitle", questBtnRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(88f, -10f), new Vector2(-104f, 32f)),
                "主线任务加载中...", 21, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            _txtQuestTitle.rectTransform.pivot = new Vector2(0f, 1f);

            _txtQuestProg = UiTokens.AddText(
                UiTokens.MakeRect("QProg", questBtnRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(88f, 10f), new Vector2(-104f, 28f)),
                "(0/3)", 19, ArtLib.Hex("A82B24"), TextAnchor.MiddleLeft, false, true);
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
                    if (q != null && (q.GoalType == QuestGoalType.CraftFromFurnace || q.GoalType == QuestGoalType.UpgradeForgeLevel))
                        _router?.OpenDrawer(DrawerKind.Furnace);
                    else if (q != null && q.GoalType == QuestGoalType.EnhanceAnySlot)
                        _router?.OpenDrawer(DrawerKind.Martial);
                    else if (q != null && q.GoalType == QuestGoalType.RealmBreakthrough)
                        _router?.OpenDrawer(DrawerKind.Realm);
                }
            });

            // 左下角轻巧江湖传音气泡小章（100% 复刻《无尽宝藏》装备区下方左侧聊天小图标！）
            var chatBtn = UiTokens.MakeRect("ChatBubbleBtn", questStrip, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(44f, 8f), new Vector2(54f, 54f));
            UiTokens.AddImage(chatBtn, UiTokens.UiSprite("ui_chat_btn"), Color.white, true, Image.Type.Simple).preserveAspect = true;
            chatBtn.gameObject.AddComponent<UiPressScale>();
            chatBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenChronicleLogModal();
            });

            // 右侧 3 枚金属纹章（100% 对齐《无尽宝藏》：演武场(竞技场) · 头衔(境界) · 世界之树(显示等级数字)！零重复！）
            BuildHeraldicBadge(questStrip, "ArenaBadge", 714f, "badge_arena", "演武场", out _, out _arenaBadgeDot, out _, () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _router?.ToggleDrawer(DrawerKind.Arena);
            });

            BuildHeraldicBadge(questStrip, "RealmBadge", 846f, "badge_realm", "头衔", out _txtRealmBadge, out _realmBadgeDot, out _, () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _router?.ToggleDrawer(DrawerKind.Realm);
            });

            BuildHeraldicBadge(questStrip, "WorldTreeBadge", 982f, "badge_worldtree", "1", out _txtTreeLvBadge, out _treeBadgeDot, out _treeBadgeGlow, () =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _router?.ToggleDrawer(DrawerKind.WorldTree);
            });
            if (_txtTreeLvBadge != null)
            {
                var treeLblBg = UiTokens.MakeRect("LvPillBg", _txtTreeLvBadge.transform.parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(56f, 28f));
                UiTokens.AddImage(treeLblBg, UiTokens.UiSprite("ui_bar_frame"), new Color(0.14f, 0.10f, 0.07f, 0.96f));
                treeLblBg.SetSiblingIndex(_txtTreeLvBadge.transform.GetSiblingIndex());
                _txtTreeLvBadge.font = ArtLib.FontNumber;
                _txtTreeLvBadge.fontSize = 22;
                _txtTreeLvBadge.color = ArtLib.Hex("FFE97A");
            }

            // ----- E. 雕刻古木石砖 6+1 底部导航栏 + 中央石金龙云【魂晶】直召大球（高 158px） -----
            var dock = UiTokens.MakeRect("BottomDock", bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 158f));
            dock.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(dock, UiTokens.UiSprite("ui_dock_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Simple);

            // 顶缘雕刻石砖分隔带
            var dockStone = UiTokens.MakeStoneTrim(dock, "DockStoneTrim", new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, 18f);
            dockStone.rectTransform.pivot = new Vector2(0.5f, 1f);

            // 6 枚完全独立底栏入口（严格对齐《无尽宝藏》：主城/宗门 | 伙伴/剑灵 | 天赋/武学 | [魂晶] | 副本/秘境 | 公会/仙盟 | 商店/坊市！）
            string[] navNames = { "宗门", "剑灵", "武学", "秘境", "仙盟", "坊市" };
            string[] navIconKeys = { "nav_sect", "nav_spirit", "nav_martial", "nav_dungeon", "nav_guild", "nav_shop" };
            DrawerKind[] navKinds = { DrawerKind.Sect, DrawerKind.Spirit, DrawerKind.Martial, DrawerKind.Dungeon, DrawerKind.Guild, DrawerKind.Shop };
            float[] navXs = { 76f, 212f, 348f, 732f, 868f, 1004f };

            for (int i = 0; i < 6; i++)
            {
                var kind = navKinds[i];
                var btnRt = UiTokens.MakeRect($"Nav_{navNames[i]}", dock, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(navXs[i], 70f), new Vector2(128f, 134f));
                btnRt.pivot = new Vector2(0.5f, 0.5f);
                UiTokens.AddImage(btnRt, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);

                var glowRt = UiTokens.MakeRect("ActiveGlow", btnRt, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(126f, 126f));
                _navGlows[i] = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.78f, 0.25f, 0f), false, Image.Type.Simple);

                _navIcons[i] = UiTokens.AddIcon(btnRt, "Icon", UiTokens.UiSprite(navIconKeys[i]), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(92f, 92f));
                _navLabels[i] = UiTokens.AddText(
                    UiTokens.MakeRect("Label", btnRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(124f, 30f)),
                    navNames[i], 22, ArtLib.Hex("F5E8CE"), TextAnchor.MiddleCenter, true, true);
                _navDots[i] = UiTokens.MakeRedDot(btnRt, new Vector2(-12f, -12f), 26f);

                btnRt.gameObject.AddComponent<UiPressScale>();
                btnRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    _router?.ToggleDrawer(kind);
                });
            }

            // 中央核心锚点：【魂晶】直召大球（100% 还原用户红框标出的《无尽宝藏》蓝紫漩涡魂晶祭坛！点击即刻消耗魂晶原地爆装！）
            var altarRoot = UiTokens.MakeRect("SoulCrystalAltar", dock, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 114f), new Vector2(252f, 244f));
            altarRoot.pivot = new Vector2(0.5f, 0.5f);
            _soulOrbRt = altarRoot;

            // 先放镂空中央的发光旋转紫蓝漩涡魂晶球（嵌在石金双龙底座圆环正中！）
            var glowOrb = UiTokens.MakeRect("SoulGlow", altarRoot, new Vector2(0.5f, 0.53f), new Vector2(0.5f, 0.53f), Vector2.zero, new Vector2(182f, 182f));
            _soulGlowImg = UiTokens.AddImage(glowOrb, ArtLib.CircleSoft, new Color(0.42f, 0.56f, 1f, 0.55f), false, Image.Type.Simple);

            var orbSpin = UiTokens.MakeRect("SoulOrbSpin", altarRoot, new Vector2(0.5f, 0.53f), new Vector2(0.5f, 0.53f), Vector2.zero, new Vector2(138f, 138f));
            _soulOrbSpinRt = orbSpin;
            UiTokens.AddIcon(orbSpin, "Orb", UiTokens.UiSprite("ui_soul_crystal_orb"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(138f, 138f));

            // 雕龙云纹石金底座框叠加在球外缘（中央已精准打穿镂空！）
            UiTokens.AddImage(UiTokens.MakeStretch("Pedestal", altarRoot), UiTokens.UiSprite("ui_furnace_pedestal"), Color.white, true, Image.Type.Simple).preserveAspect = true;
            _soulNavDot = UiTokens.MakeRedDot(altarRoot, new Vector2(-30f, -26f), 26f);

            // 底座正下方醒目刻字：魂晶剩余数量（对标用户红框内的「303」！）
            _txtSoulCount = UiTokens.AddText(
                UiTokens.MakeRect("SoulCount", altarRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(160f, 34f)),
                "30", 27, ArtLib.Hex("A6F4FF"), TextAnchor.MiddleCenter, true, true, true);

            altarRoot.gameObject.AddComponent<UiPressScale>();
            altarRoot.gameObject.AddComponent<Button>().onClick.AddListener(OnClickSoulCrystalOrb);
        }

        void OnClickSoulCrystalOrb()
        {
            if (_session == null) return;
            if (_router != null && _router.CurrentDrawer != DrawerKind.None)
                _router.CloseDrawer();

            if (_session.SummonFromSoulCrystal(out var crafted, out int used))
            {
                _soulOrbPunchTimer = 0.26f;
                ProceduralSfx.I?.Play("loot", 0.85f);
                _stage?.TriggerSoulCrystalBurst(crafted);
                RefreshAll(true);
            }
            else
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                TriggerRewardToast(CurrencyType.SoulStone, 0, "魂晶不足 · 刷怪/仙盟可得");
            }
        }

        void BuildHeraldicBadge(RectTransform parent, string name, float x, string iconKey, string label,
            out Text outLabel, out Image outDot, out Image outGlow, Action onClick)
        {
            var rt = UiTokens.MakeRect(name, parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 2f), new Vector2(116f, 98f));
            rt.pivot = new Vector2(0.5f, 0.5f);
            UiTokens.AddImage(rt, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);

            var glowRt = UiTokens.MakeRect("Glow", rt, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(112f, 112f));
            outGlow = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.35f, 0.2f, 0f), false, Image.Type.Simple);

            UiTokens.AddIcon(rt, "Crest", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(82f, 82f));
            outLabel = UiTokens.AddText(
                UiTokens.MakeRect("Lbl", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(118f, 26f)),
                label, 19, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);
            outDot = UiTokens.MakeRedDot(rt, new Vector2(-10f, -4f), 24f);

            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
        }

        void CreateEquipSlotBox(RectTransform parent, EquipSlot slot, Vector2 topLeftPos, Vector2 size)
        {
            int idx = (int)slot;
            var rt = UiTokens.MakeRect($"Slot_{slot}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), topLeftPos, size);
            rt.pivot = new Vector2(0f, 1f);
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
            var silSize = isWeapon ? new Vector2(size.x * 0.62f, size.y * 0.66f) : (isWide ? new Vector2(size.x * 0.72f, size.y * 0.64f) : new Vector2(size.x * 0.64f, size.y * 0.64f));
            _slotSils[idx] = UiTokens.AddIcon(rt, "Silhouette", UiTokens.UiSprite($"ui_sil_{idx}"), new Vector2(0.5f, 0.52f), Vector2.zero, silSize, new Color(1f, 1f, 1f, 0.92f));

            // 层 2：已穿戴时的水彩晕光品阶底 + 粗焦墨高光外框
            _slotEquipBgs[idx] = UiTokens.AddImage(UiTokens.MakeStretch("EquipBg", rt), UiTokens.UiSprite("ui_slot_equipped"), Color.white);
            _slotEquipBgs[idx].enabled = false;

            // 层 3：装备高清美术图标
            var iconRt = UiTokens.MakeRect("Icon", rt, new Vector2(0.5f, 0.53f), new Vector2(0.5f, 0.53f), Vector2.zero,
                isWeapon ? new Vector2(size.x * 1.06f, size.y - 26f) : new Vector2(size.x - 16f, size.y - 22f));
            if (isWeapon)
                iconRt.localRotation = Quaternion.Euler(0f, 0f, -18f);
            var ic = UiTokens.AddImage(iconRt, null, Color.white, false, Image.Type.Simple);
            ic.preserveAspect = true;
            ic.enabled = false;
            _slotIcons[idx] = ic;

            // 层 4：永久锐利的焦墨描边外框（盖在图标边缘，绝不脏边）
            _slotFrames[idx] = UiTokens.AddImage(UiTokens.MakeStretch("InkFrame", rt), UiTokens.UiSprite("ui_slot_frame"), Color.white);
            _slotFrames[idx].enabled = false;

            // 层 5：净角描边等级字（仿 ref_00_03_00.png 右下角「3级」，彻底告别挡图黑胶囊条！）
            var lvRt = UiTokens.MakeRect("Lv", rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 6f), new Vector2(size.x - 12f, 26f));
            lvRt.pivot = new Vector2(1f, 0f);
            _slotLvs[idx] = UiTokens.AddText(lvRt, "", 19, Color.white, TextAnchor.LowerRight, true, true);

            // 右上强化徽标（+3）
            var enhRt = UiTokens.MakeRect("Enh", rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -6f), new Vector2(72f, 24f));
            enhRt.pivot = new Vector2(1f, 1f);
            _slotEnhs[idx] = UiTokens.AddText(enhRt, "", 18, ArtLib.Hex("FFE97D"), TextAnchor.UpperRight, true, true, true);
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

        // ==================== 4. 独立左右双页撕边羊皮纸装备对比弹窗（100% 对标 ref_00_01_02.png！） ====================

        void BuildLootModal(RectTransform root)
        {
            var container = UiTokens.MakeRect("LootModalRoot", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 846f), new Vector2(1012f, 520f));
            container.pivot = new Vector2(0.5f, 0f);
            _lootModalRoot = container.gameObject;

            // 左页：当前已穿戴装备独立羊皮纸卷
            _oldCardRt = UiTokens.MakeRect("OldParchment", container, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f, -12f), new Vector2(474f, 386f));
            _oldCardRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", _oldCardRt), UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            _oldName = UiTokens.AddText(UiTokens.MakeRect("Name", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -26f), new Vector2(300f, 38f)),
                "", 25, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            _oldName.rectTransform.pivot = new Vector2(0f, 1f);

            _oldRarity = UiTokens.AddText(UiTokens.MakeRect("Rarity", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -66f), new Vector2(280f, 30f)),
                "", 20, UiTokens.TextSub, TextAnchor.MiddleLeft, false, true);
            _oldRarity.rectTransform.pivot = new Vector2(0f, 1f);

            _oldSlotLv = UiTokens.AddText(UiTokens.MakeRect("SlotLv", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -98f), new Vector2(280f, 54f)),
                "", 19, UiTokens.TextDark, TextAnchor.UpperLeft, false, false);
            _oldSlotLv.rectTransform.pivot = new Vector2(0f, 1f);

            // 干净浮空物品图标（无刺眼霓虹方底！仅有柔和宣纸水彩柔光！）
            var oldIcSlot = UiTokens.MakeRect("OldIc", _oldCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(114f, 114f));
            oldIcSlot.pivot = new Vector2(1f, 1f);
            _oldIconGlow = UiTokens.AddImage(UiTokens.MakeStretch("Glow", oldIcSlot), ArtLib.CircleSoft, new Color(0.5f, 0.5f, 0.5f, 0.32f), false, Image.Type.Simple);
            _oldIcon = UiTokens.AddIcon(oldIcSlot, "Icon", null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));

            var oldBar = UiTokens.MakeRect("OldStrip", _oldCardRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(422f, 36f));
            oldBar.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(oldBar, UiTokens.UiSprite("ui_parchment_card"), new Color(0.86f, 0.80f, 0.68f, 0.92f));
            UiTokens.AddText(oldBar, "当前装备", 20, ArtLib.Hex("5B4B39"), TextAnchor.MiddleCenter, false, true);

            _oldStatNames = UiTokens.AddText(UiTokens.MakeRect("SN", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -216f), new Vector2(200f, 140f)),
                "", 21, ArtLib.Hex("5A4A3A"), TextAnchor.UpperLeft, false, false);
            _oldStatNames.rectTransform.pivot = new Vector2(0f, 1f);
            _oldStatNames.lineSpacing = 1.28f;

            _oldStatVals = UiTokens.AddText(UiTokens.MakeRect("SV", _oldCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-38f, -216f), new Vector2(200f, 140f)),
                "", 21, UiTokens.TextDark, TextAnchor.UpperRight, false, true);
            _oldStatVals.rectTransform.pivot = new Vector2(1f, 1f);
            _oldStatVals.lineSpacing = 1.28f;

            // 右页：新获神装独立羊皮纸卷（带品阶荧光外晕 + 战力差横条 + 绿升红降箭头 + 自动分解勾选 + 漫画切痕双大钮！）
            _newCardRt = UiTokens.MakeRect("NewParchment", container, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -6f), new Vector2(504f, 506f));
            _newCardRt.pivot = new Vector2(1f, 1f);
            var auraRt = UiTokens.MakeStretch("RarityAura", _newCardRt, -10f, -10f, -10f, -10f);
            _newCardRarityAura = UiTokens.AddImage(auraRt, ArtLib.RoundedBox, new Color(0.5f, 0.3f, 1f, 0.45f));
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", _newCardRt), UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            _newName = UiTokens.AddText(UiTokens.MakeRect("Name", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -26f), new Vector2(320f, 38f)),
                "", 26, ArtLib.Hex("1F5EA8"), TextAnchor.MiddleLeft, false, true);
            _newName.rectTransform.pivot = new Vector2(0f, 1f);

            _newRarity = UiTokens.AddText(UiTokens.MakeRect("Rarity", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -66f), new Vector2(300f, 30f)),
                "", 20, UiTokens.TextSub, TextAnchor.MiddleLeft, false, true);
            _newRarity.rectTransform.pivot = new Vector2(0f, 1f);

            _newSlotLv = UiTokens.AddText(UiTokens.MakeRect("SlotLv", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -98f), new Vector2(300f, 54f)),
                "", 19, UiTokens.TextDark, TextAnchor.UpperLeft, false, false);
            _newSlotLv.rectTransform.pivot = new Vector2(0f, 1f);

            var newIcSlot = UiTokens.MakeRect("NewIc", _newCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -26f), new Vector2(118f, 118f));
            newIcSlot.pivot = new Vector2(1f, 1f);
            _newIconGlow = UiTokens.AddImage(UiTokens.MakeStretch("Glow", newIcSlot), ArtLib.CircleSoft, new Color(0.3f, 0.7f, 1f, 0.42f), false, Image.Type.Simple);
            _newIcon = UiTokens.AddIcon(newIcSlot, "Icon", null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));

            // 战力增减横带
            var deltaStrip = UiTokens.MakeRect("DeltaStrip", _newCardRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(448f, 40f));
            deltaStrip.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(deltaStrip, UiTokens.UiSprite("ui_parchment_card"), new Color(0.86f, 0.79f, 0.66f, 0.94f));
            _newPowerDelta = UiTokens.AddText(deltaStrip, "战力 +0", 23, ArtLib.Hex("1D8E3E"), TextAnchor.MiddleCenter, false, true);

            // 左右两栏基础属性 + 独立升降小箭头图标
            _newStatNames = UiTokens.AddText(UiTokens.MakeRect("SN", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -216f), new Vector2(180f, 112f)),
                "攻击\n防御\n生命", 21, ArtLib.Hex("5A4A3A"), TextAnchor.UpperLeft, false, false);
            _newStatNames.rectTransform.pivot = new Vector2(0f, 1f);
            _newStatNames.lineSpacing = 1.28f;

            _newStatVals = UiTokens.AddText(UiTokens.MakeRect("SV", _newCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-72f, -216f), new Vector2(190f, 112f)),
                "", 21, UiTokens.TextDark, TextAnchor.UpperRight, false, true);
            _newStatVals.rectTransform.pivot = new Vector2(1f, 1f);
            _newStatVals.lineSpacing = 1.28f;

            for (int i = 0; i < 3; i++)
            {
                var ar = UiTokens.AddIcon(_newCardRt, $"Arrow_{i}", UiTokens.UiSprite("ui_arrow_up"),
                    new Vector2(1f, 1f), new Vector2(-46f, -228f - i * 33f), new Vector2(26f, 26f));
                ar.enabled = false;
                _statArrows[i] = ar;
            }

            // 副词条 / 套装标签区
            _newAffixTxt = UiTokens.AddText(UiTokens.MakeRect("Affix", _newCardRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -314f), new Vector2(-72f, 44f)),
                "", 18, ArtLib.Hex("6D3EA8"), TextAnchor.UpperLeft, false, true);
            _newAffixTxt.rectTransform.pivot = new Vector2(0f, 1f);

            // 勾选框：替换后自动分解原装备（仿 ref_00_01_02.png，干净位于按钮上方零遮挡！）
            var chkRow = UiTokens.MakeRect("AutoSalvRow", _newCardRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(436f, 40f));
            chkRow.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(chkRow, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);
            _autoSalvCheckImg = UiTokens.AddIcon(chkRow, "Box", UiTokens.UiSprite("ui_checkbox_off"), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(32f, 32f));
            var chkTxtRt = UiTokens.MakeRect("Txt", chkRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(60f, 0f), new Vector2(-68f, 36f));
            chkTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(chkTxtRt, "替换后自动分解低战装备", 20, ArtLib.Hex("443629"), TextAnchor.MiddleLeft, false, true);
            chkRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _sim.AutoSalvageWorse = !_sim.AutoSalvageWorse;
                if (_session != null) _session.ApplyAutoSettings(a => a.AutoSalvageWorse = _sim.AutoSalvageWorse);
                RefreshLootModal();
            });

            // 底部双漫画切痕大按钮（左翡翠「分解」 + 右亮金「穿戴/替换」，pivot.y=0 贴底 22px！）
            var btnSalv = UiTokens.MakeComicButton(_newCardRt, "SalvageBtn", new Vector2(0.5f, 0f), new Vector2(-114f, 22f), new Vector2(214f, 76f),
                "分解", UiBtnStyle.Jade, 24, () =>
                {
                    _sim.ConfirmSalvageActive();
                    RefreshAll(false);
                });
            _modalSalvageTxt = btnSalv.GetComponentInChildren<Text>();

            var btnEquip = UiTokens.MakeComicButton(_newCardRt, "EquipBtn", new Vector2(0.5f, 0f), new Vector2(114f, 22f), new Vector2(214f, 76f),
                "穿戴", UiBtnStyle.Gold, 25, () =>
                {
                    _sim.ConfirmEquipActive();
                    RefreshAll(false);
                });
            _modalEquipTxt = btnEquip.GetComponentInChildren<Text>();

            _lootModalRoot.SetActive(false);
        }

        // ==================== 5. 商业级三大动效横幅（战力飙升 / 战斗胜利 / 恭喜获得） ====================

        void BuildAnimatedBanners(RectTransform root)
        {
            // (1) 战力飙升合并横幅（绝不堆叠乱飘字！100% 复刻 ref_00_00_33.png「47796 + 1419」）
            _powerBannerRt = UiTokens.MakeRect("PowerSurgeBanner", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -296f), new Vector2(560f, 82f));
            _powerBannerCg = _powerBannerRt.gameObject.AddComponent<CanvasGroup>();
            _powerBannerCg.blocksRaycasts = false;

            UiTokens.AddImage(UiTokens.MakeRect("Streak", _powerBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20f, 0f), new Vector2(468f, 66f)),
                UiTokens.UiSprite("ui_power_streak"), new Color(1f, 1f, 1f, 0.94f), false, Image.Type.Simple);
            UiTokens.AddIcon(_powerBannerRt, "Swords", UiTokens.UiSprite("ic_power_swords"), new Vector2(0.5f, 0.5f), new Vector2(-176f, 2f), new Vector2(78f, 78f));

            _txtBannerPower = UiTokens.AddText(
                UiTokens.MakeRect("CurPw", _powerBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-42f, 0f), new Vector2(190f, 58f)),
                "45451", 40, ArtLib.Hex("FFE24E"), TextAnchor.MiddleRight, true, true, true);
            _txtBannerDelta = UiTokens.AddText(
                UiTokens.MakeRect("DeltaPw", _powerBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(146f, 0f), new Vector2(190f, 54f)),
                "+1419", 36, ArtLib.Hex("62FF7A"), TextAnchor.MiddleLeft, true, true, true);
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
                "战斗胜利", 66, ArtLib.Hex("FFF4B8"), TextAnchor.MiddleCenter, true, true);
            vicTitle.font = ArtLib.FontBrush;

            _txtVictorySub = UiTokens.AddText(
                UiTokens.MakeRect("VicSub", vicCenter, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(620f, 36f)),
                "斩落关底妖王 · 踏入下一境", 22, ArtLib.Hex("FFE6A0"), TextAnchor.MiddleCenter, true, true);

            // 两枚品阶描边奖励卡
            BuildRewardCard(vicCenter, "VicCard0", new Vector2(-96f, -124f), ArtLib.Hex("E89A3E"), out _vicIcon0, out _txtVicAmt0);
            BuildRewardCard(vicCenter, "VicCard1", new Vector2(96f, -124f), ArtLib.Hex("E05A5A"), out _vicIcon1, out _txtVicAmt1);

            UiTokens.AddText(
                UiTokens.MakeRect("CloseHint", vicCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(360f, 32f)),
                "点击任意处关闭", 20, ArtLib.Hex("EADBC0"), TextAnchor.MiddleCenter, true, false);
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
                "恭喜获得", 46, ArtLib.Hex("FFF0A8"), TextAnchor.MiddleCenter, true, true);
            rwTitle.font = ArtLib.FontBrush;

            BuildRewardCard(_rewardToastRt, "RwCard", new Vector2(0f, -24f), ArtLib.Hex("E89A3E"), out _rewardIcon, out _txtRewardAmt);
            _txtRewardName = UiTokens.AddText(
                UiTokens.MakeRect("Nm", _rewardToastRt, new Vector2(0.5f, 0.06f), new Vector2(0.5f, 0.06f), Vector2.zero, new Vector2(320f, 32f)),
                "灵火", 21, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleCenter, true, true);
            _rewardToastRt.gameObject.SetActive(false);
        }

        void BuildRewardCard(RectTransform parent, string name, Vector2 pos, Color rarityTint, out Image outIcon, out Text outAmt)
        {
            var card = UiTokens.MakeRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(138f, 138f));
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", card), UiTokens.UiSprite("ui_slot_equipped"), rarityTint);
            outIcon = UiTokens.AddIcon(card, "Icon", UiTokens.UiSprite("ic_soul"), new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(96f, 96f));
            UiTokens.AddImage(UiTokens.MakeStretch("Frame", card), UiTokens.UiSprite("ui_slot_frame"), Color.white);
            outAmt = UiTokens.AddText(
                UiTokens.MakeRect("Amt", card, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 6f), new Vector2(116f, 32f)),
                "50", 25, Color.white, TextAnchor.LowerRight, true, true, true);
            outAmt.rectTransform.pivot = new Vector2(1f, 0f);
        }

        public void TriggerPowerSurgeBanner(int newPower, int delta)
        {
            if (delta <= 0 || _powerBannerRt == null) return;
            if (_powerBannerTimer > 0f)
            {
                _powerBannerAccDelta += delta;
            }
            else
            {
                _powerBannerBase = Mathf.Max(0, newPower - delta);
                _powerBannerAccDelta = delta;
            }
            _powerBannerTimer = 1.65f;
            _powerBannerRt.gameObject.SetActive(true);
            _powerBannerRt.localScale = Vector3.one * 1.24f;
            _powerBannerCg.alpha = 1f;
            _txtBannerPower.text = _powerBannerBase.ToString();
            _txtBannerDelta.text = $"+{_powerBannerAccDelta}";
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
            _heroRageFill.fillAmount = Mathf.Clamp01(_sim.HeroRage / 100f);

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

            // 关卡推进自动触发「战斗胜利」庆贺横幅
            if (_sim.StageIndex > _lastStageIndex)
            {
                _lastStageIndex = _sim.StageIndex;
                TriggerVictoryBanner($"第 {_lastStageIndex - 1} 关妖王伏诛 · 迈入第 {_lastStageIndex} 关",
                    CurrencyType.SoulStone, 4, CurrencyType.Jade, 30);
            }

            // 5 技能冷却与怒气就绪金晕呼吸
            for (int i = 0; i < _skillCdOverlays.Length && i < _sim.Skills.Count; i++)
            {
                var sk = _sim.Skills[i];
                _skillCdOverlays[i].fillAmount = sk.Cooldown > 0f ? Mathf.Clamp01(sk.CooldownLeft / sk.Cooldown) : 0f;
                bool ready = sk.CooldownLeft <= 0f && _sim.HeroRage >= sk.RageCost;
                float pulse = ready ? (0.48f + 0.34f * Mathf.Sin(Time.time * 8f + i)) : 0f;
                _skillGlowRings[i].color = new Color(1f, 0.84f, 0.24f, pulse);
            }

            // 右端自动挂机旋转齿轮动效
            bool autoActive = _sim.AutoEquipBetter || _sim.AutoChallengeBoss || (_session != null && _session.Profile.AutoSettings.AutoCraftFurnace);
            if (_autoWheelRt != null && autoActive)
                _autoWheelRt.Rotate(0f, 0f, -48f * dt);
            if (_autoWheelGlow != null)
                _autoWheelGlow.color = autoActive
                    ? new Color(1f, 0.85f, 0.25f, 0.45f + 0.28f * Mathf.Sin(Time.time * 5.5f))
                    : new Color(1f, 0.85f, 0.25f, 0.10f);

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

            TickBanners(dt);
            RefreshBossBar();

            if (_sim.ActiveModalLoot != _lastModalItem)
                RefreshLootModal();

            for (int i = 0; i < 12; i++)
            {
                if (_slotPulseTimers[i] <= 0f) continue;
                _slotPulseTimers[i] = Mathf.Max(0f, _slotPulseTimers[i] - dt);
                float u = 1f - _slotPulseTimers[i] / 0.34f;
                float sc = 1f + Mathf.Sin(u * Mathf.PI) * 0.18f;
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
                bool blockedByOverlay = (_router != null && _router.CurrentDrawer != DrawerKind.None)
                    || (_victoryOverlayRt != null && _victoryOverlayRt.gameObject.activeSelf);
                bool hasTopBar = (_bossBarPanel != null && _bossBarPanel.activeSelf)
                    || (_dungeonBarPanel != null && _dungeonBarPanel.activeSelf);
                _powerBannerRt.anchoredPosition = new Vector2(0f, hasTopBar ? -390f : -296f);
                _powerBannerRt.localScale = Vector3.Lerp(_powerBannerRt.localScale, Vector3.one, Mathf.Clamp01(dt * 14f));
                float fade = _powerBannerTimer < 0.35f ? Mathf.Clamp01(_powerBannerTimer / 0.35f) : 1f;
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
        }

        void RefreshBossBar()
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
                        _ => "侠客演武场"
                    };
                    _txtDungeonInfo.text = $"{dName}  |  余 {Mathf.CeilToInt(_sim.DungeonTimerLeft)}s  |  伤害 {_sim.DungeonDamageDealt}";
                }
            }

            bool inBoss = !inDungeon && (_sim.Phase == BattlePhase.BossFight || _sim.Phase == BattlePhase.BossIntro);
            _bossBarPanel.SetActive(inBoss);
            if (!inBoss || _sim.Enemies.Count == 0) return;

            var boss = _sim.Enemies[0];
            _txtBossName.text = boss.Name;
            _txtBossTimer.text = $"{Mathf.CeilToInt(_sim.BossTimerLeft)}";

            const int totalBars = 20;
            float ratio = boss.MaxHp > 0 ? Mathf.Clamp01((float)boss.Hp / boss.MaxHp) : 0f;
            float scaled = ratio * totalBars;
            int fullBars = Mathf.FloorToInt(scaled);
            float curFill = scaled - fullBars;
            if (ratio > 0f && curFill <= 0.001f && fullBars > 0)
            {
                curFill = 1f;
                fullBars--;
            }

            int dispBars = ratio <= 0f ? 0 : fullBars + 1;
            _txtBossBars.text = $"×{dispBars}";
            _bossHpFront.color = BossBarPalette[fullBars % BossBarPalette.Length];
            _bossHpFront.fillAmount = ratio <= 0f ? 0f : curFill;
            _bossHpBack.color = fullBars > 0
                ? BossBarPalette[(fullBars - 1) % BossBarPalette.Length]
                : new Color(0.16f, 0.06f, 0.08f, 1f);
        }

        public void RefreshAll(bool force)
        {
            _txtHeroLv.text = $"Lv.{_sim.HeroLevel}";
            _txtExpLv.text = _sim.HeroLevel.ToString();
            _expFill.fillAmount = _sim.HeroExpNeed > 0 ? Mathf.Clamp01((float)_sim.HeroExp / _sim.HeroExpNeed) : 0f;
            _txtExpVal.text = $"{_sim.HeroExp}/{_sim.HeroExpNeed}";
            _txtGold.text = _sim.Gold.ToString();
            _txtDust.text = _sim.ArcaneDust.ToString();

            if (_session != null && _txtHeroTitle != null)
                _txtHeroTitle.text = _session.CurrentRealm.Name.Replace("·", "");

            string zone = StageZoneNames[(_sim.StageIndex - 1) % StageZoneNames.Length];
            _txtStageName.text = $"[{zone}] 第 {_sim.StageIndex} 关";

            for (int i = 0; i < _waveDots.Length; i++)
                _waveDots[i].color = i < _sim.WaveInStage ? ArtLib.Hex("FFAA24") : ArtLib.Hex("594E43");
            _waveBossRing.color = _sim.BossReady ? ArtLib.Hex("FF3B30") : ArtLib.Hex("965848");
            int pct = Mathf.Min(100, Mathf.RoundToInt((float)_sim.WaveInStage / BattleSim.WavesPerStage * 100f));
            if (_txtBossPct != null) _txtBossPct.text = _sim.BossReady ? "可挑战!" : $"{pct}%";

            bool is2x = _sim.SpeedScale > 1.5f;
            _txtSpeedBtn.text = is2x ? "×2 速" : "×1 速";
            _imgSpeedBg.sprite = UiTokens.UiSprite(is2x ? "ui_btn_gold" : "ui_btn_stone");
            _txtSpeedBtn.color = is2x ? UiTokens.TextDark : ArtLib.Hex("FFE696");

            if (_txtPresetBtn != null && _session != null)
            {
                int si = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
                _txtPresetBtn.text = $"{SkillAndTalentConfig.SpecNames[si]}流派";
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

            // 中央【魂晶】大球数量 & 右下角【世界之树】当前等级数字
            int soul = _session != null ? _session.GetCurrency(CurrencyType.SoulStone) : 0;
            if (_txtSoulCount != null) _txtSoulCount.text = soul.ToString();
            if (_txtTreeLvBadge != null) _txtTreeLvBadge.text = _sim.ForgeLevel.ToString();

            if (_session != null)
            {
                var q = _session.CurrentQuest;
                if (q != null)
                {
                    int prog = _session.GetCurrentQuestProgress();
                    bool ready = _session.CanClaimCurrentQuest();
                    _txtQuestTitle.text = q.Title;
                    _txtQuestProg.text = ready ? "★ 已达成 · 点击领奖" : $"({prog}/{q.TargetValue})";
                    _txtQuestProg.color = ready ? ArtLib.Hex("197A3C") : ArtLib.Hex("A82B24");
                    _questRewardIcon.sprite = UiTokens.UiSprite(UiTokens.CurrencyIconKey(q.RewardCurrency));
                    _txtQuestRewardAmt.text = q.RewardAmount.ToString();
                    _questBarBg.sprite = UiTokens.UiSprite(ready ? "ui_quest_ribbon_ready" : "ui_quest_ribbon");
                    if (_questRedDot != null) _questRedDot.gameObject.SetActive(ready);
                }
                else
                {
                    _txtQuestTitle.text = "主线阶段圆满 · 冲击高阶妖王";
                    _txtQuestProg.text = "已全部完成";
                    _txtQuestProg.color = ArtLib.Hex("5B4B39");
                    _txtQuestRewardAmt.text = "✓";
                    _questBarBg.sprite = UiTokens.UiSprite("ui_quest_ribbon");
                    if (_questRedDot != null) _questRedDot.gameObject.SetActive(false);
                }

                if (_txtRealmBadge != null)
                {
                    string rn = _session.CurrentRealm.Name;
                    int dot = rn.IndexOf('·');
                    _txtRealmBadge.text = dot > 0 ? rn.Substring(0, dot) : rn;
                }

                var rd = _session.RedDots;
                if (_arenaBadgeDot != null) _arenaBadgeDot.gameObject.SetActive(rd.Arena);
                if (_realmBadgeDot != null) _realmBadgeDot.gameObject.SetActive(rd.Realm);
                if (_treeBadgeDot != null) _treeBadgeDot.gameObject.SetActive(rd.WorldTree);
                if (_soulNavDot != null) _soulNavDot.gameObject.SetActive(soul >= 10);
                if (_autoWheelDot != null) _autoWheelDot.gameObject.SetActive(!_sim.AutoEquipBetter && _sim.ForgeLevel >= 2);
                bool[] navFlags = { rd.SectHall, rd.SpiritCabinet, rd.MartialHall, rd.Dungeon, rd.Guild, rd.Shop };
                for (int i = 0; i < 6; i++)
                {
                    if (_navDots[i] != null) _navDots[i].gameObject.SetActive(navFlags[i]);
                }
            }

            if (force) RefreshLootModal();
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

        void RefreshLootModal()
        {
            _lastModalItem = _sim.ActiveModalLoot;
            bool blockedByDrawer = _router != null && _router.CurrentDrawer != DrawerKind.None;
            if (_lastModalItem == null || blockedByDrawer)
            {
                _lootModalRoot.SetActive(false);
                return;
            }
            _lootModalRoot.SetActive(true);
            var it = _lastModalItem;
            var cur = _sim.Equipped[(int)it.Slot];
            int delta = it.Power - (cur != null ? cur.Power : 0);

            bool hasOld = cur != null;
            _oldCardRt.gameObject.SetActive(hasOld);
            if (!hasOld)
            {
                // 单卡居中显示（对标 ref_00_00_16.png 首次拾取单张羊皮纸！）
                _newCardRt.anchorMin = _newCardRt.anchorMax = new Vector2(0.5f, 1f);
                _newCardRt.pivot = new Vector2(0.5f, 1f);
                _newCardRt.anchoredPosition = new Vector2(0f, -6f);
            }
            else
            {
                // 左右双页独立羊皮纸对比（对标 ref_00_01_02.png！）
                _newCardRt.anchorMin = _newCardRt.anchorMax = new Vector2(1f, 1f);
                _newCardRt.pivot = new Vector2(1f, 1f);
                _newCardRt.anchoredPosition = new Vector2(-8f, -6f);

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

            _newPowerDelta.text = delta >= 0 ? $"战力  +{delta}" : $"战力  {delta}";
            _newPowerDelta.color = delta >= 0 ? ArtLib.Hex("1D8E3E") : ArtLib.Hex("C72E2E");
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
            int dustPreview = SimBalance.SalvageDustByRarity[(int)it.Rarity] + it.Level * 3;
            if (_modalSalvageTxt != null) _modalSalvageTxt.text = $"分解 (+{dustPreview})";
            if (_modalEquipTxt != null) _modalEquipTxt.text = hasOld ? "替 换" : "穿 戴";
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
