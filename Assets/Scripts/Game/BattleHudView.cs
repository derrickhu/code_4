using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge
{
    /// <summary>
    /// 严格对标《无尽宝藏》视频竖屏黄金比例 + 暗黑羊皮纸/玄铁质感的高品质 Demo HUD：
    /// - 顶部：头像、血条、怒气条、战力、金币/魔尘、5 节点关卡进度条（右上留空避微信胶囊）
    /// - Boss 战：20 管分层彩色血条 + 40 秒倒计时
    /// - 中部：经验条 + 3 大技能槽（带 CD 与怒气发光环，可手点触发）+ 倍速/自动穿戴开关
    /// - 底部：12 格装备栏（左侧双格高武器槽 + 6 可视换装槽 + 5 饰品槽）+ 祝福熔炉升级条 + 挑战 Boss 按钮
    /// - 浮层：装备掉落对比卡（不遮挡主角，点击穿戴瞬间看见主角实时换装！）+ 折叠「试装检视」条
    /// </summary>
    public sealed class BattleHudView : MonoBehaviour
    {
        BattleSim _sim;
        BattleStageView _stage;

        // 顶部状态
        Image _heroHpFill, _heroHpDelayFill, _heroRageFill;
        Text _txtHeroLv, _txtPower, _txtGold, _txtDust, _txtStageName;
        Image[] _waveDots;
        Image _waveBossDot;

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
        Image[] _slotIcons = new Image[12];
        Text[] _slotLvs = new Text[12];
        float[] _slotPulseTimers = new float[12];

        // 底部熔炉 & 挑战 Boss
        Text _txtForgeBtn, _txtBossBtn, _txtForgeRates;
        Image _imgForgeBtn, _imgBossBtn;

        // 掉落装备对比弹窗
        GameObject _lootModal;
        Image _modalIconBg, _modalIcon;
        Text _modalName, _modalRarity, _modalPowerDelta, _modalStats;

        // 可折叠 Demo 试装检视栏（方便一键展示 T0~T5 换装 & 单部位混搭）
        GameObject _demoDrawer;
        bool _demoOpen;

        float _hpDelayRatio = 1f;
        int _displayedPower;
        EquipItem _lastModalItem;

        static readonly Color[] BossBarPalette =
        {
            ArtLib.Hex("E83D47"), ArtLib.Hex("FF8C24"), ArtLib.Hex("F2D024"),
            ArtLib.Hex("4AD968"), ArtLib.Hex("3DA5FF"), ArtLib.Hex("B85EFF"),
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
            RefreshAll(true);
        }

        void BuildTopHud(RectTransform root)
        {
            // 左上：头像 + 战力 + 血条/怒气条（y 从顶部往下避开刘海 95px）
            var topLeft = MakeRect("TopLeft", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -104f), new Vector2(396f, 136f));
            var card = AddImg(topLeft, ArtLib.RoundedBox, new Color(0.10f, 0.09f, 0.08f, 0.88f));
            card.type = Image.Type.Sliced;

            var avBg = MakeRect("AvatarBg", topLeft, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 2f), new Vector2(102f, 102f));
            AddImg(avBg, ArtLib.RoundedBox, ArtLib.Hex("D6A448")).type = Image.Type.Sliced;
            var av = MakeRect("Avatar", avBg, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
            AddImg(av, ArtLib.Load("Icons/hero_avatar") ?? ArtLib.WhiteRect, Color.white);

            var lvBadge = MakeRect("LvBadge", avBg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -8f), new Vector2(88f, 30f));
            AddImg(lvBadge, ArtLib.RoundedBox, ArtLib.Hex("2B241E")).type = Image.Type.Sliced;
            _txtHeroLv = AddText(lvBadge, "Lv.1", 21, ArtLib.Hex("FFE28A"), TextAnchor.MiddleCenter, true);

            // 名字 + 血条 + 怒气条 + 战力
            var nameRt = MakeRect("Name", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -8f), new Vector2(256f, 34f));
            AddText(nameRt, "暗影重剑士", 24, ArtLib.Hex("FFF4DF"), TextAnchor.MiddleLeft, true);

            var hpBg = MakeRect("HpBg", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -46f), new Vector2(252f, 22f));
            AddImg(hpBg, ArtLib.WhiteRect, new Color(0.18f, 0.06f, 0.06f, 1f));
            _heroHpDelayFill = MakeFillBar(hpBg, "HpDelay", ArtLib.Hex("FFE8A3"));
            _heroHpFill = MakeFillBar(hpBg, "HpFill", ArtLib.Hex("E83D47"));

            var rageBg = MakeRect("RageBg", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -73f), new Vector2(252f, 13f));
            AddImg(rageBg, ArtLib.WhiteRect, new Color(0.14f, 0.11f, 0.06f, 1f));
            _heroRageFill = MakeFillBar(rageBg, "RageFill", ArtLib.Hex("FFB92E"));

            var pwRt = MakeRect("Power", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(126f, -92f), new Vector2(256f, 36f));
            _txtPower = AddText(pwRt, "战力 0", 26, ArtLib.Hex("FFA038"), TextAnchor.MiddleLeft, true);

            // 顶部中右：魔尘 & 金币（与左上卡片留出舒适间距，且避让右上微信胶囊）
            var resBar = MakeRect("ResBar", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(96f, -104f), new Vector2(368f, 44f));
            var dustBox = MakeRect("DustBox", resBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(176f, 40f));
            AddImg(dustBox, ArtLib.RoundedBox, new Color(0.10f, 0.08f, 0.14f, 0.88f)).type = Image.Type.Sliced;
            _txtDust = AddText(dustBox, "魔尘 0", 22, ArtLib.Hex("D68CFF"), TextAnchor.MiddleCenter, true);

            var goldBox = MakeRect("GoldBox", resBar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(176f, 40f));
            AddImg(goldBox, ArtLib.RoundedBox, new Color(0.14f, 0.11f, 0.06f, 0.88f)).type = Image.Type.Sliced;
            _txtGold = AddText(goldBox, "金币 0", 22, ArtLib.Hex("FFD44A"), TextAnchor.MiddleCenter, true);

            // 关卡名 + 5 节点 Boss 进度条
            var stagePanel = MakeRect("StagePanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(88f, -158f), new Vector2(376f, 80f));
            var stTitle = MakeRect("StageTitle", stagePanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(380f, 34f));
            _txtStageName = AddText(stTitle, "[暗黑幽林] 第 1 关", 24, ArtLib.Hex("FFF3CE"), TextAnchor.MiddleCenter, true);

            var line = MakeRect("TrackLine", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(280f, 8f));
            AddImg(line, ArtLib.WhiteRect, new Color(0.15f, 0.12f, 0.10f, 0.92f));

            _waveDots = new Image[BattleSim.WavesPerStage];
            for (int i = 0; i < BattleSim.WavesPerStage; i++)
            {
                float x = -140f + i * 56f;
                var dot = MakeRect($"Dot_{i}", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 20f), new Vector2(22f, 22f));
                _waveDots[i] = AddImg(dot, ArtLib.CircleSoft, ArtLib.Hex("403932"));
            }
            var bDot = MakeRect("BossDot", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(142f, 20f), new Vector2(36f, 36f));
            _waveBossDot = AddImg(bDot, ArtLib.CircleRing, ArtLib.Hex("FF4757"));
            AddText(bDot, "王", 20, Color.white, TextAnchor.MiddleCenter, true);
        }

        void BuildBossBar(RectTransform root)
        {
            var panel = MakeRect("BossBarPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -256f), new Vector2(760f, 108f));
            _bossBarPanel = panel.gameObject;

            var nameRt = MakeRect("BossName", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(680f, 34f));
            _txtBossName = AddText(nameRt, "深渊树妖领主", 26, ArtLib.Hex("FFD46B"), TextAnchor.MiddleCenter, true);

            var frame = MakeRect("BarFrame", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(680f, 34f));
            AddImg(frame, ArtLib.RoundedBox, new Color(0.10f, 0.06f, 0.08f, 0.94f)).type = Image.Type.Sliced;

            var inner = MakeRect("BarInner", frame, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            inner.offsetMin = new Vector2(6f, 5f);
            inner.offsetMax = new Vector2(-6f, -5f);
            _bossHpBack = AddImg(inner, ArtLib.WhiteRect, BossBarPalette[0]);
            _bossHpFront = MakeFillBar(inner, "Front", BossBarPalette[1]);

            var barsRt = MakeRect("BarsCount", frame, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(120f, 30f));
            _txtBossBars = AddText(barsRt, "×20", 24, Color.white, TextAnchor.MiddleLeft, true);

            var timerRt = MakeRect("BossTimer", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(220f, 34f));
            _txtBossTimer = AddText(timerRt, "限时 40s", 24, ArtLib.Hex("FFE69C"), TextAnchor.MiddleCenter, true);

            _bossBarPanel.SetActive(false);
        }

        void BuildBottomPanel(RectTransform root)
        {
            // 下半屏主容器（约占 42% 高度：800px / 1920px，暗黑铁框+羊皮纸风格）
            var bottom = MakeRect("BottomPanel", root, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 800f));
            bottom.pivot = new Vector2(0.5f, 0f);
            AddImg(bottom, ArtLib.WhiteRect, ArtLib.Hex("2B241E"));

            // 顶部玄铁边框 + 经验条
            var topTrim = MakeRect("TopTrim", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 44f));
            topTrim.pivot = new Vector2(0.5f, 1f);
            AddImg(topTrim, ArtLib.WhiteRect, ArtLib.Hex("1B1714"));

            var expLvBox = MakeRect("ExpLv", topTrim, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(68f, 32f));
            AddImg(expLvBox, ArtLib.RoundedBox, ArtLib.Hex("4D7B36")).type = Image.Type.Sliced;
            _txtExpLv = AddText(expLvBox, "1", 22, Color.white, TextAnchor.MiddleCenter, true);

            var expBg = MakeRect("ExpBg", topTrim, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 22f));
            expBg.offsetMin = new Vector2(96f, -11f);
            expBg.offsetMax = new Vector2(-24f, 11f);
            AddImg(expBg, ArtLib.WhiteRect, ArtLib.Hex("100E0C"));
            _expFill = MakeFillBar(expBg, "ExpFill", ArtLib.Hex("6BD44E"));
            _txtExpVal = AddText(expBg, "0/80", 18, Color.white, TextAnchor.MiddleCenter, true);

            // 技能栏区域（y: -56 ~ -200）
            var skillRow = MakeRect("SkillRow", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -52f), new Vector2(0f, 142f));
            skillRow.pivot = new Vector2(0.5f, 1f);
            AddImg(skillRow, ArtLib.WhiteRect, ArtLib.Hex("382F26"));

            _skillCdOverlays = new Image[3];
            _skillGlowRings = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var sk = _sim.Skills[i];
                var slot = MakeRect($"Skill_{i}", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(34f + i * 168f, 10f), new Vector2(114f, 114f));
                var ring = AddImg(slot, ArtLib.RoundedBox, ArtLib.Hex("E5B95C"));
                ring.type = Image.Type.Sliced;
                _skillGlowRings[i] = ring;

                var maskRt = MakeRect("IconMask", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(98f, 98f));
                var mImg = AddImg(maskRt, ArtLib.RoundedBox, Color.white);
                mImg.type = Image.Type.Sliced;
                maskRt.gameObject.AddComponent<Mask>().showMaskGraphic = false;

                var iconRt = MakeRect("Icon", maskRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(112f, 112f));
                AddImg(iconRt, ArtLib.Load(sk.IconKey) ?? ArtLib.WhiteRect, Color.white);

                var cdRt = MakeRect("CdMask", maskRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                var cdImg = AddImg(cdRt, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0.68f));
                cdImg.type = Image.Type.Filled;
                cdImg.fillMethod = Image.FillMethod.Vertical;
                cdImg.fillOrigin = 0;
                cdImg.fillAmount = 0f;
                _skillCdOverlays[i] = cdImg;

                var nameRt = MakeRect("SkName", slot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -20f), new Vector2(140f, 28f));
                AddText(nameRt, sk.Name, 20, ArtLib.Hex("FFEEC2"), TextAnchor.MiddleCenter, true);

                var btn = slot.gameObject.AddComponent<Button>();
                btn.onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _sim.TryCastSkill((SkillId)idx, true); // Demo 允许点击直接释放看技能动画
                });
            }

            // 技能栏右侧：自动穿戴开关 + 倍速按钮
            var autoRt = MakeRect("AutoBtn", skillRow, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-216f, 0f), new Vector2(180f, 68f));
            _imgAutoBtn = AddImg(autoRt, ArtLib.RoundedBox, ArtLib.Hex("4A423A"));
            _imgAutoBtn.type = Image.Type.Sliced;
            _txtAutoBtn = AddText(autoRt, "自动穿戴:关", 23, Color.white, TextAnchor.MiddleCenter, true);
            autoRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _sim.AutoEquipBetter = !_sim.AutoEquipBetter;
                _sim.AutoSalvageWorse = _sim.AutoEquipBetter;
                RefreshAll(false);
            });

            var spdRt = MakeRect("SpeedBtn", skillRow, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(168f, 68f));
            AddImg(spdRt, ArtLib.RoundedBox, ArtLib.Hex("544028")).type = Image.Type.Sliced;
            _txtSpeedBtn = AddText(spdRt, "速度 ×1", 24, ArtLib.Hex("FFE078"), TextAnchor.MiddleCenter, true);
            spdRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _sim.SpeedScale = _sim.SpeedScale < 1.5f ? 2.0f : 1.0f;
                RefreshAll(false);
            });

            // 12 格装备面板（羊皮纸复古暗金风，对齐视频：左侧双格高大武器槽 + 右侧 2 行 5~6 格）
            var gearArea = MakeRect("GearArea", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -204f), new Vector2(0f, 356f));
            gearArea.pivot = new Vector2(0.5f, 1f);
            AddImg(gearArea, ArtLib.WhiteRect, ArtLib.Hex("DDD2BD"));

            // 左侧大武器槽（占 2 行高度：164 × 322）
            CreateEquipSlotBox(gearArea, EquipSlot.Weapon, new Vector2(22f, -18f), new Vector2(166f, 320f));

            // 上排 5 个主要可视护甲槽 + 翅膀宽槽（共 6 槽紧凑排布在右侧 860px 空间）
            EquipSlot[] row1 = { EquipSlot.Helmet, EquipSlot.Chest, EquipSlot.Shoulder, EquipSlot.Gloves, EquipSlot.Boots, EquipSlot.Wing };
            EquipSlot[] row2 = { EquipSlot.Belt, EquipSlot.Necklace, EquipSlot.Ring, EquipSlot.Earring, EquipSlot.Charm };

            float startX = 202f;
            float cellW = 136f;
            float gap = 8f;
            for (int i = 0; i < row1.Length; i++)
            {
                CreateEquipSlotBox(gearArea, row1[i], new Vector2(startX + i * (cellW + gap), -18f), new Vector2(cellW, 152f));
            }
            for (int i = 0; i < row2.Length; i++)
            {
                float w = i == 4 ? cellW * 2f + gap : cellW;
                CreateEquipSlotBox(gearArea, row2[i], new Vector2(startX + i * (cellW + gap), -186f), new Vector2(w, 152f));
            }

            // 底部核心操作条：祝福熔炉升级（带实时爆率预览）+ 挑战关底 Boss 大按钮
            var foot = MakeRect("Footer", bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 16f), new Vector2(0f, 212f));
            foot.pivot = new Vector2(0.5f, 0f);

            var rateStrip = MakeRect("RateStrip", foot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1036f, 44f));
            AddImg(rateStrip, ArtLib.RoundedBox, new Color(0.11f, 0.09f, 0.08f, 0.92f)).type = Image.Type.Sliced;
            _txtForgeRates = AddText(rateStrip, "熔炉掉率", 20, ArtLib.Hex("EDE0C8"), TextAnchor.MiddleCenter, false);

            var forgeBtn = MakeRect("ForgeBtn", foot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 24f), new Vector2(540f, 126f));
            _imgForgeBtn = AddImg(forgeBtn, ArtLib.RoundedBox, ArtLib.Hex("9B581E"));
            _imgForgeBtn.type = Image.Type.Sliced;
            _txtForgeBtn = AddText(forgeBtn, "升级祝福熔炉 Lv.1", 28, Color.white, TextAnchor.MiddleCenter, true);
            forgeBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_sim.TryUpgradeForge()) RefreshAll(false);
                else ProceduralSfx.I?.Play("click", 0.4f);
            });

            var bossBtn = MakeRect("BossBtn", foot, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-22f, 24f), new Vector2(468f, 126f));
            _imgBossBtn = AddImg(bossBtn, ArtLib.RoundedBox, ArtLib.Hex("B82634"));
            _imgBossBtn.type = Image.Type.Sliced;
            _txtBossBtn = AddText(bossBtn, "挑战关底 BOSS", 30, ArtLib.Hex("FFF2C4"), TextAnchor.MiddleCenter, true);
            bossBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.65f);
                _sim.TriggerBossFight();
                RefreshAll(false);
            });
        }

        void CreateEquipSlotBox(RectTransform parent, EquipSlot slot, Vector2 topLeftPos, Vector2 size)
        {
            int idx = (int)slot;
            var rt = MakeRect($"Slot_{slot}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), topLeftPos, size);
            _slotRts[idx] = rt;
            var bg = AddImg(rt, ArtLib.RoundedBox, ArtLib.Hex("9F9584"));
            bg.type = Image.Type.Sliced;
            _slotBgs[idx] = bg;

            var inner = MakeRect("Inner", rt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            inner.offsetMin = new Vector2(5f, 5f);
            inner.offsetMax = new Vector2(-5f, -5f);
            AddImg(inner, ArtLib.RoundedBox, new Color(0.18f, 0.16f, 0.14f, 0.72f)).type = Image.Type.Sliced;

            var iconRt = MakeRect("Icon", rt, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(size.x - 24f, size.y - 36f));
            var ic = AddImg(iconRt, null, Color.white);
            ic.preserveAspect = true;
            ic.enabled = false;
            _slotIcons[idx] = ic;

            var lvRt = MakeRect("Lv", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(size.x - 8f, 26f));
            _slotLvs[idx] = AddText(lvRt, SimBalance.SlotNames[idx], 18, ArtLib.Hex("F2E9D8"), TextAnchor.MiddleCenter, true);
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
            // 浮在装备栏上方偏右位置，不遮挡左侧正在砍怪换装的主角！
            var card = MakeRect("LootModal", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(150f, 830f), new Vector2(520f, 410f));
            card.pivot = new Vector2(0.5f, 0f);
            var bg = AddImg(card, ArtLib.RoundedBox, ArtLib.Hex("EAE0CE"));
            bg.type = Image.Type.Sliced;
            _lootModal = card.gameObject;

            var border = card.gameObject.AddComponent<Outline>();
            border.effectColor = ArtLib.Hex("3B2E22");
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
            AddImg(pwStrip, ArtLib.RoundedBox, ArtLib.Hex("D6CCB7")).type = Image.Type.Sliced;
            _modalPowerDelta = AddText(pwStrip, "战力 +0", 26, ArtLib.Hex("1F8F3D"), TextAnchor.MiddleCenter, true, false);

            _modalStats = AddText(MakeRect("Stats", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(460f, 96f)), "", 23, ArtLib.Hex("2F2720"), TextAnchor.UpperLeft, false, false);

            var salvBtn = MakeRect("SalvageBtn", card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 20f), new Vector2(224f, 74f));
            AddImg(salvBtn, ArtLib.RoundedBox, ArtLib.Hex("4DC486")).type = Image.Type.Sliced;
            AddText(salvBtn, "分 解", 28, ArtLib.Hex("102619"), TextAnchor.MiddleCenter, true, false);
            salvBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _sim.ConfirmSalvageActive();
                RefreshAll(false);
            });

            var eqBtn = MakeRect("EquipBtn", card, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 20f), new Vector2(224f, 74f));
            AddImg(eqBtn, ArtLib.RoundedBox, ArtLib.Hex("F5C438")).type = Image.Type.Sliced;
            AddText(eqBtn, "穿 戴", 28, ArtLib.Hex("2B1E08"), TextAnchor.MiddleCenter, true, false);
            eqBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _sim.ConfirmEquipActive();
                RefreshAll(false);
            });

            _lootModal.SetActive(false);
        }

        void BuildDemoInspector(RectTransform root)
        {
            // 右上角微信胶囊下方放一个小巧“试装检视”按钮，展开即可一键演示 T0~T5 换装与单件混搭
            var toggle = MakeRect("DemoToggle", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -184f), new Vector2(160f, 52f));
            AddImg(toggle, ArtLib.RoundedBox, new Color(0.14f, 0.12f, 0.20f, 0.88f)).type = Image.Type.Sliced;
            AddText(toggle, "试装检视 ▾", 22, ArtLib.Hex("FFE28A"), TextAnchor.MiddleCenter, true);
            toggle.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _demoOpen = !_demoOpen;
                _demoDrawer.SetActive(_demoOpen);
            });

            var drawer = MakeRect("DemoDrawer", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -244f), new Vector2(236f, 500f));
            AddImg(drawer, ArtLib.RoundedBox, new Color(0.10f, 0.09f, 0.14f, 0.92f)).type = Image.Type.Sliced;
            _demoDrawer = drawer.gameObject;

            string[] labels = { "T0 流浪白装", "T1 幽林绿装", "T2 圣殿蓝装", "T3 骸骨紫装", "T4 熔岩橙翼", "T5 虚空神话", "随机混搭1件", "空投神装光柱" };
            for (int i = 0; i < labels.Length; i++)
            {
                int idx = i;
                var b = MakeRect($"DBtn_{i}", drawer, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f - i * 59f), new Vector2(212f, 50f));
                Color c = idx < 6 ? ArtLib.Hex(SimBalance.RarityHex[idx]) : ArtLib.Hex("4AA3FF");
                c *= 0.72f;
                c.a = 0.95f;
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
            // 双层延迟血条与战力平滑滚动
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

            // 技能冷却与怒气就绪高亮脉冲
            for (int i = 0; i < 3; i++)
            {
                var sk = _sim.Skills[i];
                _skillCdOverlays[i].fillAmount = sk.Cooldown > 0f ? Mathf.Clamp01(sk.CooldownLeft / sk.Cooldown) : 0f;
                bool ready = sk.CooldownLeft <= 0f && _sim.HeroRage >= sk.RageCost;
                float pulse = ready ? (0.78f + 0.22f * Mathf.Sin(Time.time * 9f)) : 0.45f;
                _skillGlowRings[i].color = ready ? new Color(1f, 0.84f, 0.28f, pulse) : new Color(0.55f, 0.48f, 0.38f, 0.85f);
            }

            RefreshBossBar();

            // 装备弹窗状态变化时刷新
            if (_sim.ActiveModalLoot != _lastModalItem)
                RefreshLootModal();

            // 底部 12 格装备换装弹性缩放反馈（与主角身上光柱同步呼应）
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

            // 每帧轻量刷新关键数值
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

            // 20 管分层彩色血条（完美复刻视频爽感）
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
            _txtGold.text = $"金币 {_sim.Gold}";
            _txtDust.text = $"魔尘 {_sim.ArcaneDust}";
            _txtStageName.text = $"[暗黑幽林] 第 {_sim.StageIndex} 关";

            for (int i = 0; i < _waveDots.Length; i++)
                _waveDots[i].color = i < _sim.WaveInStage ? ArtLib.Hex("FFAA2B") : ArtLib.Hex("453E36");
            _waveBossDot.color = _sim.BossReady ? ArtLib.Hex("FF4757") : ArtLib.Hex("6D4245");

            _txtSpeedBtn.text = _sim.SpeedScale > 1.5f ? "速度 ×2" : "速度 ×1";
            _txtAutoBtn.text = _sim.AutoEquipBetter ? "自动穿戴:开" : "自动穿戴:关";
            _imgAutoBtn.color = _sim.AutoEquipBetter ? ArtLib.Hex("2F8A4E") : ArtLib.Hex("4A423A");

            // 刷新 12 格装备栏
            for (int i = 0; i < 12; i++)
            {
                var eq = _sim.Equipped[i];
                if (eq == null)
                {
                    _slotBgs[i].color = ArtLib.Hex("9B9180");
                    _slotIcons[i].enabled = false;
                    _slotLvs[i].text = SimBalance.SlotNames[i];
                    _slotLvs[i].color = ArtLib.Hex("CCC2B2");
                }
                else
                {
                    _slotBgs[i].color = ArtLib.Hex(SimBalance.RarityHex[(int)eq.Rarity]);
                    var sp = ArtLib.Load(eq.ArtKey);
                    _slotIcons[i].sprite = sp;
                    _slotIcons[i].enabled = sp != null;
                    _slotLvs[i].text = $"{eq.Level}级";
                    _slotLvs[i].color = Color.white;
                }
            }

            // 祝福熔炉状态与实时爆率条
            int cost = SimBalance.ForgeUpgradeCost(_sim.ForgeLevel);
            bool canUp = cost > 0 && _sim.ArcaneDust >= cost;
            _txtForgeBtn.text = cost > 0
                ? $"升级祝福熔炉 Lv.{_sim.ForgeLevel}  ({cost}魔尘)"
                : $"祝福熔炉已满级 Lv.{_sim.ForgeLevel}";
            _imgForgeBtn.color = canUp ? ArtLib.Hex("D67D1E") : ArtLib.Hex("5A4A3B");

            int r = Mathf.Clamp(_sim.ForgeLevel - 1, 0, SimBalance.ForgeDropTable.GetLength(0) - 1);
            _txtForgeRates.text =
                $"熔炉Lv.{_sim.ForgeLevel} 爆率: 蓝{SimBalance.ForgeDropTable[r, 2]:0}%  紫{SimBalance.ForgeDropTable[r, 3]:0}%  橙{SimBalance.ForgeDropTable[r, 4]:0}%  红{SimBalance.ForgeDropTable[r, 5]:0}%  太古{SimBalance.ForgeDropTable[r, 6]:0}%";

            _txtBossBtn.text = _sim.Phase == BattlePhase.BossFight
                ? "BOSS 激战中..."
                : (_sim.BossReady ? "★ 立即挑战 BOSS ★" : $"挑战关底 BOSS ({_sim.WaveInStage}/{BattleSim.WavesPerStage})");
            _imgBossBtn.color = _sim.BossReady ? ArtLib.Hex("DC2838") : ArtLib.Hex("7A2E34");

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
            _modalName.color = rc * 0.78f;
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
            // 始终创建独立子 Label，避免与父物体已挂的 Image（同为 Graphic）冲突返回 null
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
                ol.effectColor = new Color(0.06f, 0.04f, 0.03f, 0.88f);
                ol.effectDistance = new Vector2(1.6f, -1.6f);
            }
            return t;
        }
    }
}
