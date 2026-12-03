using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge
{
    /// <summary>
    /// 【水墨 4 号 · 雾山五行东方武侠】商业级竖屏战斗 HUD：
    /// - 顶部：通透浮于水墨远山之上（粗墨金框少侠头像 + 血/怒条 + 战力；中右灵玉/铜钱 + 5 节点妖王进度条与炎魔牛王徽章；右上自然留空避微信胶囊）
    /// - Boss 战：玄墨金框 20 管分层彩血条 + 炎魔牛王徽章 + 限时倒计时
    /// - 中部：墨木经验条 + 宣纸驼棕 5 槽技能带（3 已解锁水墨圆章技能 + 2 锁定暗槽 + 自动穿戴/倍速钮）
    /// - 底部：明朗宣纸米白 12 格装备面板（左纵高重剑槽 + 11 格武侠护甲/饰品）+ 深焦墨木主栏（中央隆起蓝金八卦炼魂炉核心钮 + 右侧朱砂挑战炎魔印章钮）
    /// - 浮层：宣纸墨框装备掉落对比卡（不遮挡左侧战斗主角）+ 试装检视抽屉
    /// </summary>
    public sealed class BattleHudView : MonoBehaviour
    {
        BattleSim _sim;
        BattleStageView _stage;

        // 顶部状态
        Image _heroHpFill, _heroHpDelayFill, _heroRageFill;
        Text _txtHeroLv, _txtPower, _txtGold, _txtDust, _txtStageName;
        Image[] _waveDots;
        Image _waveBossRing;

        // Boss 20 管血条
        GameObject _bossBarPanel;
        Image _bossHpBack, _bossHpFront;
        Text _txtBossName, _txtBossBars, _txtBossTimer;

        // 经验 & 技能栏
        Image _expFill;
        Text _txtExpLv, _txtExpVal;
        Image[] _skillCdOverlays;
        Image[] _skillGlowRings;
        Text _txtSpeedBtn, _txtAutoBtn;
        Image _imgAutoBtn;

        // 12 格装备面板
        RectTransform[] _slotRts = new RectTransform[12];
        Image[] _slotBgs = new Image[12];
        Image[] _slotInners = new Image[12];
        Image[] _slotIcons = new Image[12];
        Text[] _slotLvs = new Text[12];
        float[] _slotPulseTimers = new float[12];

        // 底部八卦炼魂炉 & 挑战炎魔
        RectTransform _baguaOrbRt;
        Image _baguaGlowImg;
        Text _txtForgeLv, _txtForgeCost, _txtBossBtn, _txtForgeRatesL, _txtForgeRatesR;
        Image _imgBossBtn;

        // 掉落装备对比弹窗
        GameObject _lootModal;
        Image _modalIconBg, _modalIcon;
        Text _modalName, _modalRarity, _modalPowerDelta, _modalStats;

        // 可折叠 Demo 试装检视栏
        GameObject _demoDrawer;
        bool _demoOpen;

        float _hpDelayRatio = 1f;
        int _displayedPower;
        EquipItem _lastModalItem;

        static readonly Color[] BossBarPalette =
        {
            ArtLib.Hex("D93038"), ArtLib.Hex("F2831D"), ArtLib.Hex("EBC328"),
            ArtLib.Hex("45BA66"), ArtLib.Hex("3898E8"), ArtLib.Hex("9B58E8"),
        };

        static readonly string[] StageZoneNames =
        {
            "墨韵竹林", "银杏孤峰", "伏妖古刹", "赤焰妖窟"
        };

        public void Init(BattleSim sim, BattleStageView stage, RectTransform uiRoot)
        {
            _sim = sim;
            _stage = stage;
            _displayedPower = sim.Stats.TotalPower;

            BuildTopHud(uiRoot);
            BuildBossBar(uiRoot);
            BuildBottomPanel(uiRoot);
            BuildLootModal(uiRoot);
            BuildDemoInspector(uiRoot);
            _txtPower.text = $"战力 {_displayedPower}";
            RefreshAll(true);
        }

        void BuildTopHud(RectTransform root)
        {
            // 左上：通透水墨风头像框 + 侠名/血条/怒气/火焰战力（直接融入明朗水墨天空，无厚重黑盒）
            var topLeft = MakeRect("TopLeft", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -100f), new Vector2(414f, 138f));
            var inkWash = AddImg(topLeft, ArtLib.RoundedBox, new Color(0.16f, 0.14f, 0.12f, 0.56f));
            inkWash.type = Image.Type.Sliced;

            var avOuter = MakeRect("AvatarOuter", topLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 2f), new Vector2(108f, 108f));
            AddImg(avOuter, ArtLib.RoundedBox, ArtLib.Hex("231B15")).type = Image.Type.Sliced;
            var avGold = MakeRect("AvatarGold", avOuter, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));
            AddImg(avGold, ArtLib.RoundedBox, ArtLib.Hex("D6A44C")).type = Image.Type.Sliced;
            var av = MakeRect("Avatar", avGold, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
            AddImg(av, ArtLib.Load("Icons/hero_avatar") ?? ArtLib.WhiteRect, Color.white);

            var lvBadge = MakeRect("LvBadge", avOuter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(90f, 30f));
            AddImg(lvBadge, ArtLib.RoundedBox, ArtLib.Hex("261D16")).type = Image.Type.Sliced;
            _txtHeroLv = AddText(lvBadge, "Lv.1", 20, ArtLib.Hex("FFE49B"), TextAnchor.MiddleCenter, true);

            // 名字 + 双层血条 + 怒气条 + 战力
            var nameRt = MakeRect("Name", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(130f, -8f), new Vector2(268f, 34f));
            AddText(nameRt, "墨羽侠客", 25, ArtLib.Hex("FFF9EC"), TextAnchor.MiddleLeft, true);

            var hpFrame = MakeRect("HpFrame", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(130f, -46f), new Vector2(264f, 24f));
            AddImg(hpFrame, ArtLib.WhiteRect, ArtLib.Hex("1F1612"));
            var hpBg = MakeRect("HpBg", hpFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            hpBg.offsetMin = new Vector2(2f, 2f);
            hpBg.offsetMax = new Vector2(-2f, -2f);
            AddImg(hpBg, ArtLib.WhiteRect, ArtLib.Hex("381414"));
            _heroHpDelayFill = MakeFillBar(hpBg, "HpDelay", ArtLib.Hex("FFDF94"));
            _heroHpFill = MakeFillBar(hpBg, "HpFill", ArtLib.Hex("DC3238"));

            var rageFrame = MakeRect("RageFrame", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(130f, -74f), new Vector2(264f, 14f));
            AddImg(rageFrame, ArtLib.WhiteRect, ArtLib.Hex("1F1612"));
            var rageBg = MakeRect("RageBg", rageFrame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            rageBg.offsetMin = new Vector2(2f, 2f);
            rageBg.offsetMax = new Vector2(-2f, -2f);
            AddImg(rageBg, ArtLib.WhiteRect, ArtLib.Hex("2B2112"));
            _heroRageFill = MakeFillBar(rageBg, "RageFill", ArtLib.Hex("F5B324"));

            var pwRt = MakeRect("Power", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(130f, -94f), new Vector2(268f, 36f));
            _txtPower = AddText(pwRt, "战力 0", 26, ArtLib.Hex("FFB238"), TextAnchor.MiddleLeft, true);

            // 顶部中偏右：灵玉 & 铜钱（留足右上微信胶囊安全区）
            var resBar = MakeRect("ResBar", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(96f, -100f), new Vector2(368f, 44f));
            var dustBox = MakeRect("DustBox", resBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(176f, 40f));
            AddImg(dustBox, ArtLib.RoundedBox, new Color(0.16f, 0.13f, 0.18f, 0.72f)).type = Image.Type.Sliced;
            _txtDust = AddText(dustBox, "灵玉 0", 22, ArtLib.Hex("DFAAFF"), TextAnchor.MiddleCenter, true);

            var goldBox = MakeRect("GoldBox", resBar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(176f, 40f));
            AddImg(goldBox, ArtLib.RoundedBox, new Color(0.19f, 0.15f, 0.10f, 0.72f)).type = Image.Type.Sliced;
            _txtGold = AddText(goldBox, "铜钱 0", 22, ArtLib.Hex("FFE070"), TextAnchor.MiddleCenter, true);

            // 关卡名 + 5 节点妖王进度条（带清雅墨烟胶囊微底，在白宣纸云端也一眼清晰！）
            var stagePanel = MakeRect("StagePanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(92f, -152f), new Vector2(396f, 88f));
            var stBg = MakeRect("StageTitleBg", stagePanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(286f, 36f));
            AddImg(stBg, ArtLib.RoundedBox, new Color(0.15f, 0.12f, 0.09f, 0.62f)).type = Image.Type.Sliced;
            _txtStageName = AddText(stBg, "[墨韵竹林] 第 1 关", 23, ArtLib.Hex("FFF9E6"), TextAnchor.MiddleCenter, true);

            var line = MakeRect("TrackLine", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-12f, 22f), new Vector2(272f, 8f));
            AddImg(line, ArtLib.RoundedBox, ArtLib.Hex("261D16")).type = Image.Type.Sliced;

            _waveDots = new Image[BattleSim.WavesPerStage];
            for (int i = 0; i < BattleSim.WavesPerStage; i++)
            {
                float x = -146f + i * 56f;
                var rim = MakeRect($"DotRim_{i}", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 22f), new Vector2(24f, 24f));
                AddImg(rim, ArtLib.RoundedBox, ArtLib.Hex("1D1510")).type = Image.Type.Sliced;
                var dot = MakeRect($"Dot_{i}", rim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16f, 16f));
                _waveDots[i] = AddImg(dot, ArtLib.RoundedBox, ArtLib.Hex("6E6153"));
                _waveDots[i].type = Image.Type.Sliced;
            }

            var bDot = MakeRect("BossDot", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(138f, 22f), new Vector2(48f, 48f));
            _waveBossRing = AddImg(bDot, ArtLib.CircleRing, ArtLib.Hex("E54538"));
            var bIcon = MakeRect("BossDotIcon", bDot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 42f));
            var bSp = ArtLib.Load("Icons/boss_bull_icon");
            if (bSp != null)
            {
                var bi = AddImg(bIcon, bSp, Color.white);
                bi.preserveAspect = true;
            }
            else
            {
                AddText(bDot, "王", 20, Color.white, TextAnchor.MiddleCenter, true);
            }
        }

        void BuildBossBar(RectTransform root)
        {
            var panel = MakeRect("BossBarPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -252f), new Vector2(780f, 114f));
            _bossBarPanel = panel.gameObject;

            var nameRt = MakeRect("BossName", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(680f, 34f));
            _txtBossName = AddText(nameRt, "炎魔牛王", 27, ArtLib.Hex("FFE282"), TextAnchor.MiddleCenter, true);

            var frame = MakeRect("BarFrame", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(692f, 38f));
            AddImg(frame, ArtLib.RoundedBox, ArtLib.Hex("1D1512")).type = Image.Type.Sliced;

            var goldRim = MakeRect("GoldRim", frame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            goldRim.offsetMin = new Vector2(3f, 3f);
            goldRim.offsetMax = new Vector2(-3f, -3f);
            AddImg(goldRim, ArtLib.RoundedBox, ArtLib.Hex("C49342")).type = Image.Type.Sliced;

            var inner = MakeRect("BarInner", goldRim, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            inner.offsetMin = new Vector2(4f, 4f);
            inner.offsetMax = new Vector2(-4f, -4f);
            _bossHpBack = AddImg(inner, ArtLib.WhiteRect, BossBarPalette[0]);
            _bossHpFront = MakeFillBar(inner, "Front", BossBarPalette[1]);

            // 左端 ×20 徽章
            var barsBadge = MakeRect("BarsBadge", frame, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(-10f, 0f), new Vector2(82f, 46f));
            AddImg(barsBadge, ArtLib.RoundedBox, ArtLib.Hex("8C1F22")).type = Image.Type.Sliced;
            _txtBossBars = AddText(barsBadge, "×20", 23, ArtLib.Hex("FFF5D6"), TextAnchor.MiddleCenter, true);

            // 右端炎魔牛王红金徽章
            var bullBadge = MakeRect("BullBadge", frame, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(10f, 0f), new Vector2(64f, 64f));
            var bullSp = ArtLib.Load("Icons/boss_bull_icon");
            if (bullSp != null)
            {
                var bi = AddImg(bullBadge, bullSp, Color.white);
                bi.preserveAspect = true;
            }

            var timerRt = MakeRect("BossTimer", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(240f, 34f));
            _txtBossTimer = AddText(timerRt, "限时 40s", 24, ArtLib.Hex("FFF2BE"), TextAnchor.MiddleCenter, true);

            _bossBarPanel.SetActive(false);
        }

        void BuildBottomPanel(RectTransform root)
        {
            // 下半屏主容器（800px / 1920px，宣纸米白 + 暖棕技能带 + 深焦墨木主栏）
            var bottom = MakeRect("BottomPanel", root, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 800f));
            bottom.pivot = new Vector2(0.5f, 0f);
            AddImg(bottom, ArtLib.WhiteRect, ArtLib.Hex("231B15"));

            // 1. 顶部深墨经验分隔条（42px）
            var topTrim = MakeRect("TopTrim", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 42f));
            topTrim.pivot = new Vector2(0.5f, 1f);
            AddImg(topTrim, ArtLib.WhiteRect, ArtLib.Hex("221913"));

            var expLvBox = MakeRect("ExpLv", topTrim, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(68f, 30f));
            AddImg(expLvBox, ArtLib.RoundedBox, ArtLib.Hex("4D8538")).type = Image.Type.Sliced;
            _txtExpLv = AddText(expLvBox, "1", 22, Color.white, TextAnchor.MiddleCenter, true);

            var expBg = MakeRect("ExpBg", topTrim, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 20f));
            expBg.offsetMin = new Vector2(96f, -10f);
            expBg.offsetMax = new Vector2(-24f, 10f);
            AddImg(expBg, ArtLib.WhiteRect, ArtLib.Hex("120D0A"));
            _expFill = MakeFillBar(expBg, "ExpFill", ArtLib.Hex("68D44E"));
            _txtExpVal = AddText(expBg, "0/80", 17, Color.white, TextAnchor.MiddleCenter, true);

            // 2. 技能栏带：宣纸驼棕横带（142px），3 个国潮水墨圆章技能 + 2 锁定暗槽 + 自动/倍速钮
            var skillRow = MakeRect("SkillRow", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -44f), new Vector2(0f, 144f));
            skillRow.pivot = new Vector2(0.5f, 1f);
            AddImg(skillRow, ArtLib.WhiteRect, ArtLib.Hex("D4BA8C"));

            // 上下深墨细边线 + 贯穿圆槽的古铜连线
            var skTopLine = MakeRect("SkTopLine", skillRow, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 4f));
            skTopLine.pivot = new Vector2(0.5f, 1f);
            AddImg(skTopLine, ArtLib.WhiteRect, ArtLib.Hex("2C2118"));
            var skBotLine = MakeRect("SkBotLine", skillRow, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 4f));
            skBotLine.pivot = new Vector2(0.5f, 0f);
            AddImg(skBotLine, ArtLib.WhiteRect, ArtLib.Hex("2C2118"));

            var linkBar = MakeRect("LinkBar", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(72f, 10f), new Vector2(660f, 6f));
            AddImg(linkBar, ArtLib.WhiteRect, ArtLib.Hex("6B5035"));

            _skillCdOverlays = new Image[3];
            _skillGlowRings = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var sk = _sim.Skills[i];
                var slot = MakeRect($"Skill_{i}", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f + i * 150f, 10f), new Vector2(114f, 114f));
                var ring = AddImg(slot, ArtLib.CircleSoft, ArtLib.Hex("C99238"));
                _skillGlowRings[i] = ring;

                var inkRing = MakeRect("InkRing", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f));
                AddImg(inkRing, ArtLib.CircleSoft, ArtLib.Hex("211812"));

                var maskRt = MakeRect("IconMask", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
                AddImg(maskRt, ArtLib.CircleSoft, Color.white);
                maskRt.gameObject.AddComponent<Mask>().showMaskGraphic = false;

                var iconRt = MakeRect("Icon", maskRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(106f, 106f));
                AddImg(iconRt, ArtLib.Load(sk.IconKey) ?? ArtLib.WhiteRect, Color.white);

                var cdRt = MakeRect("CdMask", maskRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var cdImg = AddImg(cdRt, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0.68f));
                cdImg.type = Image.Type.Filled;
                cdImg.fillMethod = Image.FillMethod.Vertical;
                cdImg.fillOrigin = 0;
                cdImg.fillAmount = 0f;
                _skillCdOverlays[i] = cdImg;

                var nameTag = MakeRect("SkNameBg", slot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -15f), new Vector2(124f, 28f));
                AddImg(nameTag, ArtLib.RoundedBox, new Color(0.16f, 0.12f, 0.09f, 0.86f)).type = Image.Type.Sliced;
                AddText(nameTag, sk.Name, 19, ArtLib.Hex("FFF2CC"), TextAnchor.MiddleCenter, true);

                slot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _sim.TryCastSkill((SkillId)idx, true);
                });
            }

            // 2 个后续解锁圆槽（还原 1.mp4 五槽对称韵律感）
            for (int i = 3; i < 5; i++)
            {
                var lockSlot = MakeRect($"SkillLock_{i}", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f + i * 150f, 10f), new Vector2(96f, 96f));
                AddImg(lockSlot, ArtLib.CircleSoft, ArtLib.Hex("544333"));
                var innerLock = MakeRect("Inner", lockSlot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
                AddImg(innerLock, ArtLib.CircleSoft, ArtLib.Hex("8C765A"));
                AddText(innerLock, "锁", 24, ArtLib.Hex("4D3D2D"), TextAnchor.MiddleCenter, true, false);
            }

            // 技能带最右侧：自动穿戴 + 倍速双层精简按钮（绝不挤占圆槽）
            var autoRt = MakeRect("AutoBtn", skillRow, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -14f), new Vector2(210f, 52f));
            _imgAutoBtn = AddImg(autoRt, ArtLib.RoundedBox, ArtLib.Hex("4B3D30"));
            _imgAutoBtn.type = Image.Type.Sliced;
            _txtAutoBtn = AddText(autoRt, "自动穿戴:关", 22, ArtLib.Hex("FFF7E4"), TextAnchor.MiddleCenter, true);
            autoRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _sim.AutoEquipBetter = !_sim.AutoEquipBetter;
                _sim.AutoSalvageWorse = _sim.AutoEquipBetter;
                RefreshAll(false);
            });

            var spdRt = MakeRect("SpeedBtn", skillRow, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 14f), new Vector2(210f, 52f));
            AddImg(spdRt, ArtLib.RoundedBox, ArtLib.Hex("593D22")).type = Image.Type.Sliced;
            _txtSpeedBtn = AddText(spdRt, "速度 ×1", 23, ArtLib.Hex("FFE282"), TextAnchor.MiddleCenter, true);
            spdRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _sim.SpeedScale = _sim.SpeedScale < 1.5f ? 2.0f : 1.0f;
                RefreshAll(false);
            });

            // 3. 12 格装备面板（明朗宣纸米白底 F2ECDC + 粗墨细框，清透商业质感！）
            var gearArea = MakeRect("GearArea", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -190f), new Vector2(0f, 358f));
            gearArea.pivot = new Vector2(0.5f, 1f);
            AddImg(gearArea, ArtLib.WhiteRect, ArtLib.Hex("F2ECDC"));

            // 左侧大重剑槽（占 2 行高度：168 × 322）
            CreateEquipSlotBox(gearArea, EquipSlot.Weapon, new Vector2(22f, -18f), new Vector2(168f, 322f));

            EquipSlot[] row1 = { EquipSlot.Helmet, EquipSlot.Chest, EquipSlot.Shoulder, EquipSlot.Gloves, EquipSlot.Boots, EquipSlot.Wing };
            EquipSlot[] row2 = { EquipSlot.Belt, EquipSlot.Necklace, EquipSlot.Ring, EquipSlot.Earring, EquipSlot.Charm };

            float startX = 204f;
            float cellW = 136f;
            float gap = 8f;
            for (int i = 0; i < row1.Length; i++)
                CreateEquipSlotBox(gearArea, row1[i], new Vector2(startX + i * (cellW + gap), -18f), new Vector2(cellW, 154f));
            for (int i = 0; i < row2.Length; i++)
            {
                float w = i == 4 ? cellW * 2f + gap : cellW;
                CreateEquipSlotBox(gearArea, row2[i], new Vector2(startX + i * (cellW + gap), -186f), new Vector2(w, 154f));
            }

            // 4. 底部深墨古木主栏（252px）—— 融入中央隆起蓝金八卦炼魂炉核心大钮 + 左侧爆率卡片 + 右侧朱砂挑战炎魔印章！
            var foot = MakeRect("Footer", bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 252f));
            foot.pivot = new Vector2(0.5f, 0f);
            AddImg(foot, ArtLib.WhiteRect, ArtLib.Hex("231B15"));

            // 古木顶金边条
            var footTrim = MakeRect("FootTrim", foot, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 6f));
            footTrim.pivot = new Vector2(0.5f, 1f);
            AddImg(footTrim, ArtLib.WhiteRect, ArtLib.Hex("8A6A3E"));

            // 顶行炼魂炉爆率带：左右对称分列于八卦炼魂炉两侧，彻底零遮挡！
            var rateStripL = MakeRect("RateStripL", foot, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -14f), new Vector2(368f, 38f));
            AddImg(rateStripL, ArtLib.RoundedBox, new Color(0.10f, 0.08f, 0.06f, 0.85f)).type = Image.Type.Sliced;
            _txtForgeRatesL = AddText(rateStripL, "爆率: 蓝0% 紫0%", 19, ArtLib.Hex("E2D4B8"), TextAnchor.MiddleCenter, false);

            var rateStripR = MakeRect("RateStripR", foot, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -14f), new Vector2(368f, 38f));
            AddImg(rateStripR, ArtLib.RoundedBox, new Color(0.10f, 0.08f, 0.06f, 0.85f)).type = Image.Type.Sliced;
            _txtForgeRatesR = AddText(rateStripR, "橙0% 红0% 太古0%", 19, ArtLib.Hex("FFD896"), TextAnchor.MiddleCenter, false);

            // 左侧：武侠试装/境界切换快捷卡片（点开快速体验 T0~T5 换装）
            var leftCard = MakeRect("LeftCard", foot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 28f), new Vector2(368f, 136f));
            AddImg(leftCard, ArtLib.RoundedBox, ArtLib.Hex("382C22")).type = Image.Type.Sliced;
            var leftInner = MakeRect("LeftInner", leftCard, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            leftInner.offsetMin = new Vector2(4f, 4f);
            leftInner.offsetMax = new Vector2(-4f, -4f);
            AddImg(leftInner, ArtLib.RoundedBox, ArtLib.Hex("4D3C2C")).type = Image.Type.Sliced;
            AddText(MakeRect("LTitle", leftInner, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(340f, 42f)),
                "✦ 神兵阁 · 试装 ✦", 26, ArtLib.Hex("FFE296"), TextAnchor.MiddleCenter, true);
            AddText(MakeRect("LSub", leftInner, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(340f, 36f)),
                "点击预览 T0~T5 换装", 20, ArtLib.Hex("E8D7B8"), TextAnchor.MiddleCenter, false);
            leftCard.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _demoOpen = !_demoOpen;
                _demoDrawer.SetActive(_demoOpen);
            });

            // 右侧：朱砂赤金「挑战炎魔」大印章按钮
            var bossBtn = MakeRect("BossBtn", foot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 28f), new Vector2(368f, 136f));
            var bossOuter = AddImg(bossBtn, ArtLib.RoundedBox, ArtLib.Hex("D6A44C"));
            bossOuter.type = Image.Type.Sliced;
            var bossInner = MakeRect("BossInner", bossBtn, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            bossInner.offsetMin = new Vector2(5f, 5f);
            bossInner.offsetMax = new Vector2(-5f, -5f);
            _imgBossBtn = AddImg(bossInner, ArtLib.RoundedBox, ArtLib.Hex("B52828"));
            _imgBossBtn.type = Image.Type.Sliced;
            _txtBossBtn = AddText(bossInner, "挑战炎魔牛王", 28, ArtLib.Hex("FFF4CF"), TextAnchor.MiddleCenter, true);
            bossBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.65f);
                _sim.TriggerBossFight();
                RefreshAll(false);
            });

            // 中央核心视觉锚点：向上凸起的蓝金八卦炼魂炉核心大按钮（完全复刻原型图灵魂！）
            var baguaWrap = MakeRect("BaguaForgeBtn", foot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(174f, 174f));
            _baguaOrbRt = baguaWrap;

            var glowRt = MakeRect("BaguaGlow", baguaWrap, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(198f, 198f));
            _baguaGlowImg = AddImg(glowRt, ArtLib.CircleSoft, new Color(0.32f, 0.82f, 1f, 0.42f));

            var orbSp = ArtLib.Load("Icons/ui_bagua_orb");
            var orbImg = AddImg(baguaWrap, orbSp != null ? orbSp : ArtLib.CircleSoft, Color.white);
            orbImg.preserveAspect = true;

            // 八卦炉底端鎏金铭牌：显示炼魂炉等级与升级消耗
            var forgeTag = MakeRect("ForgeTag", foot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(246f, 50f));
            AddImg(forgeTag, ArtLib.RoundedBox, ArtLib.Hex("19120D")).type = Image.Type.Sliced;
            _txtForgeLv = AddText(MakeRect("FLv", forgeTag, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(240f, 26f)),
                "炼魂炉 Lv.1", 21, ArtLib.Hex("FFE285"), TextAnchor.MiddleCenter, true);
            _txtForgeCost = AddText(MakeRect("FCost", forgeTag, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(240f, 22f)),
                "升阶 50 灵玉", 17, ArtLib.Hex("D6BAFF"), TextAnchor.MiddleCenter, false);

            baguaWrap.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_sim.TryUpgradeForge()) RefreshAll(false);
                else ProceduralSfx.I?.Play("click", 0.4f);
            });
        }

        void CreateEquipSlotBox(RectTransform parent, EquipSlot slot, Vector2 topLeftPos, Vector2 size)
        {
            int idx = (int)slot;
            var rt = MakeRect($"Slot_{slot}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), topLeftPos, size);
            _slotRts[idx] = rt;

            // 粗墨外框（品阶染色）
            var bg = AddImg(rt, ArtLib.RoundedBox, ArtLib.Hex("5C4D3D"));
            bg.type = Image.Type.Sliced;
            _slotBgs[idx] = bg;

            // 宣纸内格底（清透柔和，随品阶透出一层淡雅宝石晕色！）
            var inner = MakeRect("Inner", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            inner.offsetMin = new Vector2(5f, 5f);
            inner.offsetMax = new Vector2(-5f, -5f);
            var inImg = AddImg(inner, ArtLib.RoundedBox, ArtLib.Hex("E3DAC6"));
            inImg.type = Image.Type.Sliced;
            _slotInners[idx] = inImg;

            bool isWeapon = slot == EquipSlot.Weapon;
            var iconRt = MakeRect("Icon", rt, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero,
                isWeapon ? new Vector2(size.x * 1.12f, size.y - 44f) : new Vector2(size.x - 22f, size.y - 38f));
            if (isWeapon)
                iconRt.localRotation = Quaternion.Euler(0f, 0f, -18f);
            var ic = AddImg(iconRt, null, Color.white);
            ic.preserveAspect = true;
            ic.enabled = false;
            _slotIcons[idx] = ic;

            var lvBg = MakeRect("LvBg", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 5f), new Vector2(size.x - 14f, 26f));
            AddImg(lvBg, ArtLib.RoundedBox, new Color(0.16f, 0.12f, 0.09f, 0.72f)).type = Image.Type.Sliced;
            _slotLvs[idx] = AddText(lvBg, SimBalance.SlotNames[idx], 18, ArtLib.Hex("FFF6E2"), TextAnchor.MiddleCenter, true);
        }

        /// <summary>返回底部装备槽的屏幕像素中心（Overlay Canvas 下 RectTransform.position 即屏幕像素）。</summary>
        public Vector3 GetSlotScreenPos(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx < 0 || idx >= _slotRts.Length || _slotRts[idx] == null) return Vector3.zero;
            return _slotRts[idx].TransformPoint(_slotRts[idx].rect.center);
        }

        /// <summary>底部对应装备槽爆闪弹跳，与主角换装光效上下呼应。</summary>
        public void TriggerSlotPulse(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx >= 0 && idx < _slotPulseTimers.Length)
                _slotPulseTimers[idx] = 0.34f;
        }

        void BuildLootModal(RectTransform root)
        {
            // 宣纸墨框国潮掉落对比弹窗（浮在装备栏上方偏右，绝不遮挡左侧主角换装演出！）
            var card = MakeRect("LootModal", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(150f, 830f), new Vector2(520f, 410f));
            card.pivot = new Vector2(0.5f, 0f);
            var bg = AddImg(card, ArtLib.RoundedBox, ArtLib.Hex("F5EFE0"));
            bg.type = Image.Type.Sliced;
            _lootModal = card.gameObject;

            var border = card.gameObject.AddComponent<Outline>();
            border.effectColor = ArtLib.Hex("241B14");
            border.effectDistance = new Vector2(4f, -4f);

            var icBg = MakeRect("IconBg", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(124f, 124f));
            _modalIconBg = AddImg(icBg, ArtLib.RoundedBox, ArtLib.Hex("4AA3FF"));
            _modalIconBg.type = Image.Type.Sliced;
            var icRt = MakeRect("Icon", icBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f));
            _modalIcon = AddImg(icRt, null, Color.white);
            _modalIcon.preserveAspect = true;

            _modalName = AddText(MakeRect("Name", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -22f), new Vector2(330f, 44f)), "", 30, ArtLib.Hex("2458A8"), TextAnchor.MiddleLeft, true, false);
            _modalRarity = AddText(MakeRect("Rarity", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -72f), new Vector2(330f, 34f)), "", 22, ArtLib.Hex("54493C"), TextAnchor.MiddleLeft, false, false);

            var pwStrip = MakeRect("PwStrip", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -158f), new Vector2(472f, 46f));
            AddImg(pwStrip, ArtLib.RoundedBox, ArtLib.Hex("E3D8C2")).type = Image.Type.Sliced;
            _modalPowerDelta = AddText(pwStrip, "战力 +0", 26, ArtLib.Hex("1F8F3D"), TextAnchor.MiddleCenter, true, false);

            _modalStats = AddText(MakeRect("Stats", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(460f, 96f)), "", 23, ArtLib.Hex("2F2720"), TextAnchor.UpperLeft, false, false);

            var salvBtn = MakeRect("SalvageBtn", card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 20f), new Vector2(224f, 74f));
            AddImg(salvBtn, ArtLib.RoundedBox, ArtLib.Hex("3E9E75")).type = Image.Type.Sliced;
            AddText(salvBtn, "分 解", 28, ArtLib.Hex("FFFDF5"), TextAnchor.MiddleCenter, true);
            salvBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _sim.ConfirmSalvageActive();
                RefreshAll(false);
            });

            var eqBtn = MakeRect("EquipBtn", card, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 20f), new Vector2(224f, 74f));
            AddImg(eqBtn, ArtLib.RoundedBox, ArtLib.Hex("D68A24")).type = Image.Type.Sliced;
            AddText(eqBtn, "穿 戴", 28, ArtLib.Hex("FFFDF5"), TextAnchor.MiddleCenter, true);
            eqBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _sim.ConfirmEquipActive();
                RefreshAll(false);
            });

            _lootModal.SetActive(false);
        }

        void BuildDemoInspector(RectTransform root)
        {
            // 抽屉默认关闭，通过底栏左侧「神兵阁 · 试装」一键展开，让右上角 100% 干净清爽！
            var drawer = MakeRect("DemoDrawer", root, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 210f), new Vector2(264f, 512f));
            drawer.pivot = new Vector2(0f, 0f);
            AddImg(drawer, ArtLib.RoundedBox, new Color(0.14f, 0.11f, 0.09f, 0.94f)).type = Image.Type.Sliced;
            _demoDrawer = drawer.gameObject;

            string[] labels =
            {
                "T0 青衫白装", "T1 游侠抹额", "T2 沧澜羽冠",
                "T3 玄竹黑斗笠", "T4 赤焰炎龙", "T5 太古紫金",
                "随机混搭 1 件", "空投神装光柱"
            };
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var b = MakeRect($"DBtn_{i}", drawer, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f - i * 60f), new Vector2(236f, 50f));
                Color c = idx < 6 ? ArtLib.Hex(SimBalance.RarityHex[idx]) : ArtLib.Hex("4AA3FF");
                c *= 0.72f;
                c.a = 0.96f;
                AddImg(b, ArtLib.RoundedBox, c).type = Image.Type.Sliced;
                AddText(b, labels[i], 21, Color.white, TextAnchor.MiddleCenter, true);
                b.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("equip", 0.7f);
                    if (idx < 6)
                    {
                        _sim.DebugEquipFullSet(idx);
                        _stage.Hero.SyncAllEquipment(_sim.Equipped, true);
                    }
                    else if (idx == 6)
                    {
                        _sim.DebugRandomizeOneVisualSlot();
                    }
                    else
                    {
                        _sim.DebugSpawnHighLoot();
                    }
                    RefreshAll(false);
                });
            }
            _demoDrawer.SetActive(false);
        }

        public void TickHud(float dt)
        {
            float hpRatio = _sim.Stats.MaxHp > 0 ? Mathf.Clamp01((float)_sim.HeroHp / _sim.Stats.MaxHp) : 0f;
            _hpDelayRatio = Mathf.MoveTowards(_hpDelayRatio, hpRatio, dt * (hpRatio < _hpDelayRatio ? 0.55f : 2.5f));
            _heroHpFill.fillAmount = hpRatio;
            _heroHpDelayFill.fillAmount = _hpDelayRatio;
            _heroRageFill.fillAmount = Mathf.Clamp01(_sim.HeroRage / 100f);

            if (_displayedPower != _sim.Stats.TotalPower)
            {
                int diff = _sim.Stats.TotalPower - _displayedPower;
                int step = Mathf.Abs(diff) < 12 ? diff : (int)(diff * Mathf.Clamp01(dt * 12f));
                if (step == 0) step = Math.Sign(diff);
                _displayedPower += step;
                _txtPower.text = $"战力 {_displayedPower}";
            }

            // 技能冷却与怒气就绪金环呼吸
            for (int i = 0; i < 3; i++)
            {
                var sk = _sim.Skills[i];
                _skillCdOverlays[i].fillAmount = sk.Cooldown > 0f ? Mathf.Clamp01(sk.CooldownLeft / sk.Cooldown) : 0f;
                bool ready = sk.CooldownLeft <= 0f && _sim.HeroRage >= sk.RageCost;
                float pulse = ready ? (0.82f + 0.18f * Mathf.Sin(Time.time * 9f)) : 0.60f;
                _skillGlowRings[i].color = ready ? new Color(1f, 0.85f, 0.28f, pulse) : ArtLib.Hex("7A603E");
            }

            // 中央八卦炼魂炉微呼吸（可升阶时高亮蓝金脉动！）
            int forgeCost = SimBalance.ForgeUpgradeCost(_sim.ForgeLevel);
            bool canUp = forgeCost > 0 && _sim.ArcaneDust >= forgeCost;
            if (_baguaOrbRt != null)
            {
                float bScale = canUp ? (1.0f + 0.045f * Mathf.Sin(Time.time * 6.5f)) : 1.0f;
                _baguaOrbRt.localScale = Vector3.one * bScale;
            }
            if (_baguaGlowImg != null)
            {
                _baguaGlowImg.color = canUp
                    ? new Color(0.32f, 0.88f, 1f, 0.45f + 0.30f * Mathf.Sin(Time.time * 6.5f))
                    : new Color(0.28f, 0.65f, 0.90f, 0.22f);
            }

            RefreshBossBar();

            if (_sim.ActiveModalLoot != _lastModalItem)
                RefreshLootModal();

            // 底部 12 格装备换装弹性缩放反馈
            for (int i = 0; i < 12; i++)
            {
                if (_slotPulseTimers[i] <= 0f) continue;
                _slotPulseTimers[i] = Mathf.Max(0f, _slotPulseTimers[i] - dt);
                float u = 1f - _slotPulseTimers[i] / 0.34f;
                float sc = 1f + Mathf.Sin(u * Mathf.PI) * 0.22f;
                if (_slotRts[i] != null)
                    _slotRts[i].localScale = Vector3.one * sc;
                if (_slotPulseTimers[i] <= 0f && _slotRts[i] != null)
                    _slotRts[i].localScale = Vector3.one;
            }

            RefreshAll(false);
        }

        void RefreshBossBar()
        {
            bool inBoss = _sim.Phase == BattlePhase.BossFight || _sim.Phase == BattlePhase.BossIntro;
            _bossBarPanel.SetActive(inBoss);
            if (!inBoss || _sim.Enemies.Count == 0) return;

            var boss = _sim.Enemies[0];
            _txtBossName.text = boss.Name;
            _txtBossTimer.text = $"限时 {Mathf.CeilToInt(_sim.BossTimerLeft)}s";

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
            _txtGold.text = $"铜钱 {_sim.Gold}";
            _txtDust.text = $"灵玉 {_sim.ArcaneDust}";

            string zone = StageZoneNames[(_sim.StageIndex - 1) % StageZoneNames.Length];
            _txtStageName.text = $"[{zone}] 第 {_sim.StageIndex} 关";

            for (int i = 0; i < _waveDots.Length; i++)
                _waveDots[i].color = i < _sim.WaveInStage ? ArtLib.Hex("F5A623") : ArtLib.Hex("594E43");
            _waveBossRing.color = _sim.BossReady ? ArtLib.Hex("FF3B30") : ArtLib.Hex("8A4A3E");

            _txtSpeedBtn.text = _sim.SpeedScale > 1.5f ? "速度 ×2" : "速度 ×1";
            _txtAutoBtn.text = _sim.AutoEquipBetter ? "自动穿戴:开" : "自动穿戴:关";
            _imgAutoBtn.color = _sim.AutoEquipBetter ? ArtLib.Hex("387D4B") : ArtLib.Hex("4B3D30");

            // 刷新 12 格宣纸装备栏
            Color paperBase = ArtLib.Hex("EAE1CE");
            for (int i = 0; i < 12; i++)
            {
                var eq = _sim.Equipped[i];
                if (eq == null)
                {
                    _slotBgs[i].color = ArtLib.Hex("7A6B58");
                    _slotInners[i].color = ArtLib.Hex("E5DCC8");
                    _slotIcons[i].enabled = false;
                    _slotLvs[i].text = SimBalance.SlotNames[i];
                    _slotLvs[i].color = ArtLib.Hex("E8DCC6");
                }
                else
                {
                    Color rc = ArtLib.Hex(SimBalance.RarityHex[(int)eq.Rarity]);
                    _slotBgs[i].color = Color.Lerp(ArtLib.Hex("2B2118"), rc, 0.82f);
                    // 宣纸底色透出柔和品阶辉光（白装洁净宣纸，蓝紫橙红清透明丽）
                    float tintAmt = eq.Rarity == Rarity.Common ? 0.08f : 0.34f;
                    _slotInners[i].color = Color.Lerp(paperBase, rc, tintAmt);
                    var sp = ArtLib.Load(eq.ArtKey);
                    _slotIcons[i].sprite = sp;
                    _slotIcons[i].enabled = sp != null;
                    _slotLvs[i].text = $"{eq.Level}级";
                    _slotLvs[i].color = Color.white;
                }
            }

            // 中央八卦炼魂炉信息与掉率条
            int cost = SimBalance.ForgeUpgradeCost(_sim.ForgeLevel);
            bool canUp = cost > 0 && _sim.ArcaneDust >= cost;
            _txtForgeLv.text = $"炼魂炉 Lv.{_sim.ForgeLevel}";
            _txtForgeCost.text = cost > 0
                ? (canUp ? $"★ 升阶 ({cost}灵玉)" : $"{cost} 灵玉升阶")
                : "★ 已臻圆满 ★";
            _txtForgeCost.color = canUp ? ArtLib.Hex("74F79C") : ArtLib.Hex("DEC8FF");

            int r = Mathf.Clamp(_sim.ForgeLevel - 1, 0, SimBalance.ForgeDropTable.GetLength(0) - 1);
            _txtForgeRatesL.text = $"掉率: 蓝{SimBalance.ForgeDropTable[r, 2]:0}%  紫{SimBalance.ForgeDropTable[r, 3]:0}%";
            _txtForgeRatesR.text = $"橙{SimBalance.ForgeDropTable[r, 4]:0}%  红{SimBalance.ForgeDropTable[r, 5]:0}%  太古{SimBalance.ForgeDropTable[r, 6]:0}%";

            _txtBossBtn.text = _sim.Phase == BattlePhase.BossFight
                ? "炎魔激战中..."
                : (_sim.BossReady ? "★ 挑战炎魔牛王 ★" : $"挑战妖王 ({_sim.WaveInStage}/{BattleSim.WavesPerStage})");
            _imgBossBtn.color = _sim.BossReady ? ArtLib.Hex("C92828") : ArtLib.Hex("8A2C2A");

            if (force) RefreshLootModal();
        }

        void RefreshLootModal()
        {
            _lastModalItem = _sim.ActiveModalLoot;
            if (_lastModalItem == null)
            {
                _lootModal.SetActive(false);
                return;
            }
            _lootModal.SetActive(true);
            var it = _lastModalItem;
            var cur = _sim.Equipped[(int)it.Slot];
            int delta = it.Power - (cur != null ? cur.Power : 0);

            Color rc = ArtLib.Hex(SimBalance.RarityHex[(int)it.Rarity]);
            _modalIconBg.color = rc;
            _modalIcon.sprite = ArtLib.Load(it.ArtKey);
            _modalName.text = it.Name;
            _modalName.color = rc * 0.72f;
            bool hasVisual = (int)it.Slot <= (int)EquipSlot.Wing;
            _modalRarity.text = hasVisual
                ? $"[{SimBalance.RarityNames[(int)it.Rarity]}] {SimBalance.SlotNames[(int)it.Slot]} · {it.Level}级  ✦实时换装"
                : $"[{SimBalance.RarityNames[(int)it.Rarity]}] {SimBalance.SlotNames[(int)it.Slot]} · {it.Level}级";

            _modalPowerDelta.text = delta >= 0 ? $"战力 +{delta} ▲" : $"战力 {delta} ▼";
            _modalPowerDelta.color = delta >= 0 ? ArtLib.Hex("1D8F3E") : ArtLib.Hex("C73636");

            string stats = $"攻击 +{it.Attack}    生命 +{it.MaxHp}    防御 +{it.Defense}\n";
            if (it.CritRate > 0.001f) stats += $"暴击率 +{(it.CritRate * 100f):0.0}%   ";
            if (it.Lifesteal > 0.001f) stats += $"吸血 +{(it.Lifesteal * 100f):0.0}%   ";
            if (it.AttackSpeed > 0.001f) stats += $"攻速 +{(it.AttackSpeed * 100f):0.0}%";
            _modalStats.text = stats;
        }

        // ==================== uGUI 构建小工具 ====================

        static RectTransform MakeRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(anchorMin.x == anchorMax.x ? anchorMin.x : 0.5f, anchorMin.y == anchorMax.y ? anchorMin.y : 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        static Image AddImg(RectTransform rt, Sprite sp, Color col)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.color = col;
            return img;
        }

        static Image MakeFillBar(RectTransform parent, string name, Color col)
        {
            var rt = MakeRect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var img = AddImg(rt, ArtLib.WhiteRect, col);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
            img.fillAmount = 1f;
            return img;
        }

        static Text AddText(RectTransform parent, string str, int size, Color col, TextAnchor align, bool heavy, bool withOutline = true)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var t = go.AddComponent<Text>();
            t.font = heavy ? ArtLib.FontHeavy : ArtLib.FontBold;
            t.fontSize = size;
            t.color = col;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = str;
            t.raycastTarget = false;
            if (withOutline)
            {
                var ol = go.AddComponent<Outline>();
                ol.effectColor = new Color(0.08f, 0.05f, 0.03f, 0.90f);
                ol.effectDistance = new Vector2(1.6f, -1.6f);
            }
            return t;
        }
    }
}
