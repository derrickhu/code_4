using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 关卡首领预览、演武场与神兵锻造弹窗（100% 纯 IAA 无版号合规 · 东方水墨商业顶级质感）：
    /// 1. 关卡首领挑战预览弹窗（BossPreview — 专属首领妖域 + 推荐战力 + 克制流派切换 + 奖励预览 + 战利品里程碑）；
    /// 2. 演武场（Arena — 底栏第 5 格双页签殿堂：演武段位排行挑敌 / 荣誉宝阁）；
    /// 3. 主界面 12 槽位已穿装备详情、词缀洗炼与快捷强化弹窗 + 左下江湖传音战报弹窗。
    /// （注：原纯单机假仙盟已彻底移除，30s 九幽焚天魔尊伤害试炼已并入【妖窟秘境 · 镇魔试炼】。）
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        // ==================== 1. 关卡首领挑战预览弹窗（对标 frame_023.jpg） ====================

        void BuildBossPreviewModal()
        {
            int st = Math.Max(1, _session.Battle.StageIndex);
            _session.GetStageBossPreview(
                out string bossName, out int recPower, out int rewSoul, out int rewJade,
                out var mech, out string mechTag, out string mechDesc, out int counterSpec);
            string bossArtKey = _session.GetStageBossArtKey();
            string roleLabel = _session.GetStageBossRoleLabel();
            int myPower = _session.Battle.Stats.TotalPower;
            int activeSpec = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
            bool isCounterActive = activeSpec == counterSpec;
            string counterName = SkillAndTalentConfig.SpecNames[counterSpec];

            _modalCard.sizeDelta = new Vector2(956f, 1338f);
            _txtModalTitle.text = EnemyCatalog.FormatStageBadge(st);

            // 1. 专属首领妖域 Boss 展示舞台（840×426 与 1280×720 实景妖域底图比例 1.125x 零拉伸 + 6 大独立章节首领立绘 + 锯齿节奏标签！）
            EnemyCatalog.ResolveStageChapter(st, out int chIdx, out _, out _, out _);
            EnemyCatalog.GetBossArenaInfo(chIdx, out string arenaName, out string arenaBgKey);
            string stageRole = SimBalance.GetStageRoleLabel(st);

            var stageFrame = UiTokens.MakeRect("BossStage", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(840f, 426f));
            UiTokens.AddImage(stageFrame, UiTokens.UiSprite("ui_slot_frame"), Color.white);
            var stageBg = UiTokens.MakeStretch("Bg", stageFrame, 6f, 6f, 6f, 6f);
            var arenaSp = ArtLib.Load(arenaBgKey) ?? UiTokens.UiSprite("ui_boss_preview_bg");
            UiTokens.AddImage(stageBg, arenaSp, Color.white, false, Image.Type.Simple);

            // 首领名牌 + 专属妖域与节奏定位标签（26px 大字清晰可读）
            var nameTag = UiTokens.MakeRect("BossName", stageFrame, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(720f, 52f));
            UiTokens.AddImage(nameTag, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.05f, 0.06f, 0.90f));
            UiTokens.AddText(nameTag, $"{bossName} · {arenaName} ({stageRole})", 26, ArtLib.Hex("FFE6B0"), TextAnchor.MiddleCenter, true, true);

            // 按 6 大 Boss 机制专属色光烘托氛围（立绘本身保持 100% 原始独立水墨色彩，绝不假染色！）
            Color auraCol = mech switch
            {
                BossMechanicKind.IronArmor => new Color(0.32f, 0.72f, 1.0f, 0.36f),
                BossMechanicKind.FrenzyAssault => new Color(0.98f, 0.16f, 0.32f, 0.38f),
                BossMechanicKind.VenomSummon => new Color(0.24f, 0.88f, 0.42f, 0.38f),
                BossMechanicKind.FrostThorns => new Color(0.35f, 0.88f, 1.0f, 0.38f),
                BossMechanicKind.InfernoPhase => new Color(1.00f, 0.36f, 0.10f, 0.42f),
                _ => new Color(0.95f, 0.28f, 0.14f, 0.36f)
            };

            var glow = UiTokens.MakeRect("Glow", stageFrame, new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.46f), Vector2.zero, new Vector2(290f, 290f));
            UiTokens.AddImage(glow, ArtLib.CircleSoft, auraCol, false, Image.Type.Simple);

            var bossSp = ArtLib.Load(bossArtKey) ?? ArtLib.Load("Enemies/boss_treant");
            UiTokens.AddIcon(stageFrame, "BossArt", bossSp ?? ArtLib.CircleSoft, new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(256f, 256f), Color.white);

            // 底部推荐战力（配手绘双剑图标 + 高可读鎏金/翠绿数值！）
            var pwrBar = UiTokens.MakeRect("RecPwr", stageFrame, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(640f, 52f));
            UiTokens.AddImage(pwrBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.05f, 0.05f, 0.88f));
            UiTokens.AddIcon(pwrBar, "SwdIc", UiTokens.UiSprite("ic_power_swords"), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(40f, 40f));
            bool ready = myPower >= recPower;
            UiTokens.AddText(UiTokens.MakeStretch("PwrTxt", pwrBar, 58f, 0f, 14f, 0f), $"推荐战力：{recPower:N0}   (我方 {myPower:N0})", 26,
                ready ? ArtLib.Hex("8AFFA6") : ArtLib.Hex("FFC25A"), TextAnchor.MiddleCenter, true, true, false);

            // 1.5 首领机制情报卡 + 推荐克制流派一键切换（策略破关核心！）
            var mechTray = UiTokens.MakeRect("BossMechCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -442f), new Vector2(880f, 162f));
            UiTokens.AddImage(mechTray, UiTokens.UiSprite("ui_parchment_card"), new Color(0.93f, 0.88f, 0.78f, 0.98f));

            var mechHdrRt = UiTokens.MakeRect("MechHdr", mechTray, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -10f), new Vector2(582f, 40f));
            mechHdrRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(mechHdrRt, $"【{mechTag}】  <color=#1D7A36>推荐：{counterName}流派</color>",
                26, ArtLib.Hex("9E2218"), TextAnchor.MiddleLeft, false, true);

            var mechDescRt = UiTokens.MakeRect("MechDesc", mechTray, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 10f), new Vector2(582f, 100f));
            mechDescRt.pivot = new Vector2(0f, 0f);
            UiTokens.AddText(mechDescRt, mechDesc, 26, UiTokens.TextDark, TextAnchor.UpperLeft, false, false);

            if (isCounterActive)
            {
                var okBadge = UiTokens.MakeRect("CounterOk", mechTray, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(246f, 82f));
                okBadge.pivot = new Vector2(1f, 0.5f);
                UiTokens.AddImage(okBadge, UiTokens.UiSprite("ui_btn_jade"), Color.white);
                UiTokens.AddText(okBadge, $"✓ {counterName}", 28, Color.white, TextAnchor.MiddleCenter, true, true);
            }
            else
            {
                UiTokens.MakeComicButton(mechTray, "SwitchCounterBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(246f, 82f),
                    $"切【{counterName}】", UiBtnStyle.Gold, 28, () =>
                    {
                        _session.SwitchActiveSpec(counterSpec);
                        ProceduralSfx.I?.Play("upgrade", 0.72f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.BossPreview);
                    });
            }

            // 2. 关卡奖励区域
            AddSectionHeader(_modalBody, -614f, "关卡首通奖励");
            var rewTray = UiTokens.MakeRect("RewTray", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -660f), new Vector2(880f, 148f));
            UiTokens.AddImage(rewTray, UiTokens.UiSprite("ui_parchment_card"), new Color(0.90f, 0.85f, 0.74f, 0.94f));

            AddPreviewRewardBox(rewTray, -106f, "ic_soul", $"魂晶 ×{rewSoul}", 4);
            AddPreviewRewardBox(rewTray, 106f, "ic_jade", $"灵玉 ×{rewJade}", 5);

            // 3. 居中醒目金钮「挑 战 首 领」（严格受主线前置任务 + 5 波妖群双重门控，未达标清晰禁用并提示缺失条件！）
            bool canFight = _session.CanChallengeCurrentStageBoss(out string blockReason);
            string btnLabel = canFight ? "挑 战 首 领" : blockReason;
            UiTokens.MakeComicButton(_modalBody, "FightBossBtn", new Vector2(0.5f, 1f), new Vector2(0f, -822f),
                new Vector2(canFight ? 480f : 720f, 100f),
                btnLabel, canFight ? UiBtnStyle.Gold : UiBtnStyle.Stone, canFight ? 38 : 26, () =>
                {
                    if (!_session.TryChallengeCurrentStageBoss(out _)) return;
                    ProceduralSfx.I?.Play("slash", 0.85f);
                    _router.CloseDrawer();
                    _onChanged?.Invoke();
                }, canFight);

            // 4. 下方子卡：通关提高每日掉落战利品上限（4 里程碑格，精准对标 frame_023.jpg 底部！）
            var subTray = UiTokens.MakeRect("MilestoneTray", _modalBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(880f, 224f));
            UiTokens.AddImage(subTray, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.92f, 0.84f, 0.98f));
            UiTokens.AddText(UiTokens.MakeRect("Hdr", subTray, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(840f, 40f)),
                "通关解锁更高战利品上限", 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            int[] mileStages = { 2, 3, 5, 8 };
            string[] mileIcons = { "ic_soul", "ic_scroll", "ic_crystal_3", "ic_jade" };
            int highest = Math.Max(_session.Profile.HighestStageCleared, st - 1);
            for (int m = 0; m < 4; m++)
            {
                bool unlocked = highest >= mileStages[m];
                float x = -306f + m * 204f;
                var box = UiTokens.MakeRect($"Mile_{m}", subTray, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -2f), new Vector2(102f, 102f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite("ui_slot_equipped"),
                    unlocked ? UiTokens.RaritySlotColors[m + 2] : new Color(0.45f, 0.42f, 0.38f, 0.90f));
                UiTokens.AddIcon(box, "Ic", UiTokens.UiSprite(mileIcons[m]), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f),
                    unlocked ? Color.white : new Color(0.55f, 0.55f, 0.58f, 0.82f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                UiTokens.AddText(UiTokens.MakeRect("Lbl", subTray, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 8f), new Vector2(202f, 40f)),
                    unlocked ? $"第{mileStages[m]}关 已解" : $"通关第{mileStages[m]}关",
                    26, unlocked ? ArtLib.Hex("145C2B") : ArtLib.Hex("7A2408"), TextAnchor.MiddleCenter, false, true);
            }
        }

        static void AddPreviewRewardBox(RectTransform parent, float x, string iconKey, string label, int rarityIdx)
        {
            var box = UiTokens.MakeRect("Rew_" + iconKey, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 14f), new Vector2(96f, 96f));
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rarityIdx]);
            UiTokens.AddIcon(box, "Ic", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f));
            UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);

            UiTokens.AddText(UiTokens.MakeRect("Txt", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 4f), new Vector2(208f, 38f)),
                label, 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
        }

        // ==================== 2. 演武场（竞技场 Arena）段位排行与荣誉商店 ====================

        void BuildArenaHall()
        {
            var p = _session.Profile;
            string tier = _session.GetArenaTierName();
            string[] tabs = { "演武排行", "全服天榜", "荣誉宝阁" };

            // 打开演武场时无阻塞异步同步云端真实玩家镜像与全服天榜（30 秒内节流复用）
            GameApp.I?.RefreshCloudArenaRivalsAsync(() =>
            {
                if (_router != null && _router.CurrentDrawer == DrawerKind.Arena && _arenaTab == 0)
                    RebuildContent(DrawerKind.Arena);
            });

            SetFullHeader($"演武场 · {tier}", "badge_arena",
                $"排名 第{p.ArenaRank}名  |  荣誉 {p.ArenaHonor}  |  挑战次数 {p.DailyDungeonLeft[3]}", "ui_talent_bg", true);

            bool[] arenaDots = { false, _session.CanClaimWeekendCupReward, false };
            BuildBottomHexTabs(tabs, _arenaTab, idx =>
            {
                _arenaTab = idx;
                _arenaNotice = "";
                RebuildContent(DrawerKind.Arena);
            }, arenaDots);

            // 顶部个人段位与排名战牌
            var topCard = UiTokens.MakeRect("ArenaTop", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(986f, 192f));
            UiTokens.AddImage(topCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);
            UiTokens.AddIcon(topCard, "Crest", UiTokens.UiSprite("badge_arena"), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(130f, 130f));

            var tInfo = UiTokens.MakeRect("Info", topCard, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(180f, 0f), new Vector2(-196f, 160f));
            tInfo.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(tInfo,
                $"段位：【{tier}】 · 第 {p.ArenaRank} 名\n积分 {p.ArenaScore} · 战力 {_session.Battle.Stats.TotalPower:N0}\n荣誉 {p.ArenaHonor} · 今日切磋 {p.DailyDungeonLeft[3]} 次",
                27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.20f;

            if (_arenaTab == 0) BuildArenaRivalsTab();
            else if (_arenaTab == 1) BuildGlobalLeaderboardTab();
            else BuildArenaShopTab();
        }

        void BuildArenaRivalsTab()
        {
            var rivals = _session.GetArenaRivals();
            int myPwr = _session.Battle.Stats.TotalPower;
            int left = _session.Profile.DailyDungeonLeft[3];
            bool inDungeonNow = _session.Battle.Mode != BattleMode.MainCampaign && _session.Battle.Phase != BattlePhase.DungeonResult;

            int realCnt = 0;
            for (int k = 0; k < rivals.Length; k++) if (rivals[k].IsRealPlayer) realCnt++;

            string topBanner = !string.IsNullOrEmpty(_arenaNotice)
                ? $"★ {_arenaNotice}"
                : (realCnt > 0
                    ? $"★ 真 1v1 擂台实机对战 · 云端真人镜像 {realCnt} 位，余位由【宗师幻影】补齐"
                    : "★ 真 1v1 擂台实机对战 · 当前由【宗师幻影】守擂试炼，全服真人同步中");

            var nBar = UiTokens.MakeRect("ANotice", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(986f, 68f));
            UiTokens.AddImage(nBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.06f, 0.92f));
            UiTokens.AddText(nBar, topBanner, 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            int[] rivalRarities = { 2, 4, 5 };
            float startY = -296f;
            var swordsmanSp = ArtLib.Load("Enemies/dg_mirror_swordsman") ?? UiTokens.UiSprite("badge_arena");

            for (int i = 0; i < rivals.Length; i++)
            {
                int idx = i;
                var r = rivals[i];
                bool stronger = myPwr >= r.Power;

                var card = UiTokens.MakeRect($"Rival_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, startY - i * 224f), new Vector2(986f, 208f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

                var av = UiTokens.MakeRect("Av", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(124f, 124f));
                av.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", av), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[r.IsRealPlayer ? 4 : rivalRarities[i]]);
                UiTokens.AddIcon(av, "Art", swordsmanSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", av), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                string pwrHex = stronger ? "#1D8238" : "#C44A18";
                string srcBadge = r.IsRealPlayer ? "<color=#145C2B>【真人镜像】</color>" : "<color=#6B4E32>【宗师幻影】</color>";
                var infoRt = UiTokens.MakeRect("Inf", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(166f, 0f), new Vector2(-426f, 178f));
                infoRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(infoRt,
                    $"{srcBadge}{r.Name} · 第{r.Rank}名\n{r.Title} · 战力 <color={pwrHex}>{UiTokens.FormatCompactNum(r.Power)}</color>\n胜奖：荣誉+{r.RewardHonor} · 魂晶+5 · 灵玉+25",
                    26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.18f;

                string btnTxt = inDungeonNow ? "返回战斗" : (left > 0 ? "实机切磋" : "次数已尽");
                UiBtnStyle btnStyle = (inDungeonNow || left > 0) ? (stronger ? UiBtnStyle.Gold : UiBtnStyle.Crimson) : UiBtnStyle.Stone;
                UiTokens.MakeComicButton(card, "ChallengeBtn", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(232f, 92f),
                    btnTxt, btnStyle, 30, () =>
                    {
                        if (inDungeonNow)
                        {
                            ProceduralSfx.I?.Play("click", 0.55f);
                            _router.CloseDrawer();
                            return;
                        }
                        if (_session.TryEnterArenaRivalBattle(idx, out string failReason))
                        {
                            _arenaNotice = "";
                            ProceduralSfx.I?.Play("slash", 0.85f);
                            _router.CloseDrawer();
                            _onChanged?.Invoke();
                        }
                        else
                        {
                            _arenaNotice = string.IsNullOrEmpty(failReason) ? "当前暂不可开战" : failReason;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Arena);
                        }
                    }, inDungeonNow || left > 0);
            }
        }

        void BuildArenaShopTab()
        {
            var p = _session.Profile;
            string shopMsg = !string.IsNullOrEmpty(_arenaNotice)
                ? $"★ {_arenaNotice}"
                : $"★ 实机切磋演武得荣誉，每日限量兑换高价值珍材（当前荣誉：{p.ArenaHonor:N0}）";
            var nBar = UiTokens.MakeRect("AShopNotice", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(986f, 64f));
            UiTokens.AddImage(nBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.06f, 0.92f));
            UiTokens.AddText(nBar, shopMsg, 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            for (int i = 0; i < GameSession.ArenaShopOffers.Length; i++)
            {
                int idx = i;
                var of = GameSession.ArenaShopOffers[i];
                int bought = p.DailyArenaShopBought[i];
                bool soldOut = bought >= of.Limit;
                bool can = !soldOut && p.ArenaHonor >= of.HonorCost;

                int col = i % 2;
                int row = i / 2;
                var card = UiTokens.MakeRect($"AShop_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(col == 0 ? -248f : 248f, -290f - row * 340f), new Vector2(476f, 322f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(114f, 114f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[i + 2]);
                UiTokens.AddIcon(icBox, "Art", UiTokens.UiSprite(UiTokens.CurrencyIconKey(of.Cur)), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -148f), new Vector2(440f, 74f)),
                    $"{of.Name}\n<size=26><color=#6D5B47>限购 {bought}/{of.Limit}</color></size>", 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                UiTokens.MakeComicButton(card, "Buy", new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(354f, 84f),
                    soldOut ? "已兑罄" : $"{of.HonorCost} 荣誉", can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 32, () =>
                    {
                        if (soldOut)
                        {
                            _arenaNotice = $"【{of.Name}】今日已兑罄，明日零点刷新限购！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Arena);
                            return;
                        }
                        if (!can)
                        {
                            int diff = of.HonorCost - p.ArenaHonor;
                            _arenaNotice = $"演武荣誉不足（差 {diff} 荣誉）· 切【演武排行】实机切磋立赚！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Arena);
                            return;
                        }
                        if (_session.TryBuyArenaShopOffer(idx))
                        {
                            _arenaNotice = $"已兑换【{of.Name}】！";
                            ProceduralSfx.I?.Play("loot", 0.80f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Arena);
                        }
                    }, true);
            }
        }

        // ==================== 4. 主界面 12 槽已穿装备详情 · 词缀洗炼 & 快捷强化弹窗 ====================

        int _reforgeLockMask = 0;
        EquipSlot _lastInspectedSlot = EquipSlot.Weapon;
        string _reforgeNotice = "";

        public void OpenEquippedSlotInspect(EquipSlot slot)
        {
            int idx = (int)slot;
            var it = _session.Battle.Equipped[idx];
            if (it == null) return;
            if (_lastInspectedSlot != slot)
            {
                _lastInspectedSlot = slot;
                _reforgeLockMask = 0;
                _reforgeNotice = "";
            }

            int rIdx = Mathf.Clamp((int)it.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
            int enhLv = _session.Profile.SlotEnhanceLevels[idx];
            int gCost = MetaConfig.GetSlotEnhanceGoldCost(enhLv);
            int sCost = MetaConfig.GetSlotEnhanceStoneCost(enhLv);
            bool canEnh = _session.GetCurrency(CurrencyType.Gold) >= gCost && _session.GetCurrency(CurrencyType.EnhanceStone) >= sCost;

            _session.GetActiveSetCounts(out int canglan, out int chiyan, out int xuanjia);
            string setLine = "";
            if (it.SetId == EquipSetId.CanglanWind)
                setLine = $"沧澜疾风({canglan}/6)：2件速+12% · 4件攻+16% · 6件技+35%";
            else if (it.SetId == EquipSetId.ChiyanBurst)
                setLine = $"赤炎破军({chiyan}/6)：2件暴+7% · 4件暴伤+40% · 6件王+40%";
            else if (it.SetId == EquipSetId.XuanjiaGuard)
                setLine = $"玄甲镇岳({xuanjia}/6)：2件血+18% · 4件吸+6% · 6件防血双增";

            ShowSubModal($"神兵锻造 · {SimBalance.SlotNames[idx]}", 956f, 1080f, body =>
            {
                // 顶部装备基础名片
                var card = UiTokens.MakeRect("EqInfo", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(880f, 264f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -20f), new Vector2(142f, 142f));
                icBox.pivot = new Vector2(0f, 1f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rIdx]);
                var sp = ArtLib.Load(it.ArtKey);
                if (sp != null) UiTokens.AddIcon(icBox, "Art", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(114f, 114f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                bool isVisualSlot = GameSession.IsVisualTransmogSlot(slot);
                int transmogTier = isVisualSlot ? _session.GetTransmogTier(slot) : -1;
                bool hasRightBtn = isVisualSlot || it.Rarity >= Rarity.Epic;

                var hdrRt = UiTokens.MakeRect("Hdr", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(184f, -16f), new Vector2(hasRightBtn ? -388f : -202f, 158f));
                hdrRt.pivot = new Vector2(0f, 1f);
                string rarityName = SimBalance.RarityNames[rIdx];
                string tierBadge = WingAndCosmeticConfig.GetEquipTierBadge(it.Rarity);
                string tierFull = (tierBadge == rarityName || tierBadge.StartsWith(rarityName))
                    ? $"[{tierBadge}]"
                    : $"[{tierBadge} · {rarityName}]";
                var hdrTxt = UiTokens.AddText(hdrRt,
                    $"{it.Name}  +{enhLv}\n{tierFull} Lv.{it.Level} · 战力 {it.Power:N0}\n攻 +{it.Attack}  防 +{it.Defense}  血 +{it.MaxHp}",
                    27, UiTokens.RarityTextOnPaper[rIdx], TextAnchor.MiddleLeft, false, true);
                hdrTxt.lineSpacing = 1.20f;

                if (isVisualSlot)
                {
                    UiTokens.MakeComicButton(card, "TransmogBtn", new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(178f, 68f),
                        transmogTier >= 0 ? "幻化中" : "外观幻化", transmogTier >= 0 ? UiBtnStyle.Gold : UiBtnStyle.Jade, 26, () =>
                        {
                            ProceduralSfx.I?.Play("click", 0.52f);
                            OpenTransmogWardrobe(slot);
                        });
                }
                if (it.Rarity >= Rarity.Epic)
                {
                    bool hasShare = _session.DailyGearShareLeft > 0;
                    UiTokens.MakeComicButton(card, "ShareGearBtn", new Vector2(1f, 1f), new Vector2(-18f, isVisualSlot ? -94f : -54f), new Vector2(178f, 68f),
                        hasShare ? "炫耀+20晶" : "炫耀分享", hasShare ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                        {
                            string shareTitle = $"我在《刷宝大侠》爆出 [{SimBalance.RarityNames[rIdx]}] {it.Name}（战力 {it.Power:N0}）！快来比一比！";
                            ShadowForge.Platform.CloudBackend.TriggerShareCard(shareTitle, "from=gear_share", () =>
                            {
                                if (_session.TryClaimGearShareReward(it.Name, out _, out _, out string sMsg))
                                {
                                    _reforgeNotice = sMsg;
                                    ProceduralSfx.I?.Play("levelup", 0.80f);
                                    _onChanged?.Invoke();
                                }
                                else
                                {
                                    _reforgeNotice = sMsg;
                                    ProceduralSfx.I?.Play("click", 0.45f);
                                }
                                OpenEquippedSlotInspect(slot);
                            });
                        });
                }

                var setBanner = UiTokens.MakeRect("SetLine", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(842f, 66f));
                UiTokens.AddImage(setBanner, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.92f, 0.84f, 0.98f));
                string bannerDesc;
                if (it.AncientPerkId > 0)
                {
                    var pk = WingAndCosmeticConfig.GetAncientPerk(it.AncientPerkId);
                    bannerDesc = $"★ 太古秘技【{pk.Name}】{pk.ShortDesc}" + (string.IsNullOrEmpty(setLine) ? "" : $"  ·  {setLine}");
                }
                else
                {
                    bannerDesc = string.IsNullOrEmpty(setLine) ? "史诗紫装及以上自带 2/4/6 件宗师套装羁绊" : $"★ {setLine}";
                }
                UiTokens.AddText(UiTokens.MakeStretch("T", setBanner, 14f, 4f, 14f, 4f),
                    bannerDesc,
                    26, (it.AncientPerkId > 0 || !string.IsNullOrEmpty(setLine)) ? ArtLib.Hex("3B1106") : UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                // 中段：词缀洗炼工作台（对标《无尽宝藏》词缀洗炼 + 流派推荐锁高亮！）
                int activeSpec = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
                var rfPanel = UiTokens.MakeRect("ReforgePanel", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -286f), new Vector2(880f, 540f));
                UiTokens.AddImage(rfPanel, UiTokens.UiSprite("ui_parchment_card"), new Color(0.95f, 0.91f, 0.82f, 0.95f));
                UiTokens.AddText(UiTokens.MakeRect("RfHdr", rfPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(842f, 44f)),
                    $"{GameSession.GetSpecReforgeTip(activeSpec)} · 免费 {_session.Profile.DailyFreeReforgeLeft}/2",
                    26, ArtLib.Hex("4B331E"), TextAnchor.MiddleCenter, false, true);

                int affixCnt = it.Affixes != null ? it.Affixes.Count : 0;
                if (affixCnt == 0)
                {
                    string hint = it.Rarity >= Rarity.Uncommon
                        ? "当前精良装备可消耗红晶直接洗炼出 1 条极品词缀！"
                        : "普通白装无法洗炼，请穿戴精良及以上装备开启洗炼。";
                    UiTokens.AddText(UiTokens.MakeRect("EmptyAf", rfPanel, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(780f, 140f)),
                        hint, 28, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                }
                else
                {
                    for (int k = 0; k < affixCnt && k < 4; k++)
                    {
                        int afIdx = k;
                        var af = it.Affixes[k];
                        bool locked = (_reforgeLockMask & (1 << afIdx)) != 0;
                        bool recommended = GameSession.IsAffixRecommendedForSpec(activeSpec, af.Type);
                        string afName = af.Type switch
                        {
                            AffixType.CritRate => "暴击几率",
                            AffixType.CritDamage => "暴击伤害",
                            AffixType.Lifesteal => "攻击吸血",
                            AffixType.AttackSpeed => "攻击速度",
                            AffixType.SkillDamage => "技能增伤",
                            _ => "首领增伤"
                        };

                        var row = UiTokens.MakeRect($"AfRow_{k}", rfPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f - k * 76f), new Vector2(836f, 70f));
                        UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), locked ? ArtLib.Hex("F7E5B8") : (recommended ? ArtLib.Hex("EEF8EE") : Color.white));
                        var afTxtRt = UiTokens.MakeRect("Txt", row, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(20f, 0f), new Vector2(-216f, 52f));
                        afTxtRt.pivot = new Vector2(0f, 0.5f);
                        int grade = WingAndCosmeticConfig.EvaluateAffixGrade(it.Rarity, af);
                        string gLbl = WingAndCosmeticConfig.GetAffixGradeLabel(grade);
                        string gHex = WingAndCosmeticConfig.GetAffixGradeHex(grade);
                        string recTag = recommended ? " <color=#147A38>[推荐]</color>" : "";
                        UiTokens.AddText(afTxtRt, $"<color=#{gHex}>[{gLbl}]</color> {afName} +{(af.Value * 100f):0.#}%{recTag}", 27,
                            locked ? ArtLib.Hex("A84214") : ArtLib.Hex("5A2D91"), TextAnchor.MiddleLeft, false, true);

                        UiTokens.MakeComicButton(row, "LockBtn", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(174f, 60f),
                            locked ? "已锁定" : (recommended ? "推荐锁" : "锁词条"),
                            locked ? UiBtnStyle.Gold : (recommended ? UiBtnStyle.Jade : UiBtnStyle.Stone), 26, () =>
                            {
                                ProceduralSfx.I?.Play("click", 0.45f);
                                _reforgeLockMask ^= (1 << afIdx);
                                OpenEquippedSlotInspect(slot);
                            });
                    }
                }

                if (!string.IsNullOrEmpty(_reforgeNotice))
                {
                    UiTokens.AddText(UiTokens.MakeRect("RfMsg", rfPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 114f), new Vector2(836f, 42f)),
                        $"★ {_reforgeNotice}", 26, ArtLib.Hex("1D8238"), TextAnchor.MiddleCenter, false, true);
                }

                bool canReforgeRarity = it.Rarity >= Rarity.Uncommon;
                int dustCost = _session.GetReforgeDustCost(it, _reforgeLockMask);
                int jadeLock = _session.GetReforgeJadeLockCost(_reforgeLockMask);
                bool canDust = canReforgeRarity && _session.GetCurrency(CurrencyType.ArcaneDust) >= dustCost && _session.GetCurrency(CurrencyType.Jade) >= jadeLock;
                string dustLbl = jadeLock > 0 ? $"洗炼({dustCost}晶+{jadeLock}玉)" : $"红晶洗炼 ({dustCost})";

                UiTokens.MakeComicButton(rfPanel, "DustReforgeBtn", new Vector2(0.5f, 0f), new Vector2(-208f, 16f), new Vector2(396f, 88f),
                    dustLbl, canDust ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                    {
                        if (_session.TryReforgeEquipAffixes(slot, _reforgeLockMask, false, out string msg))
                        {
                            _reforgeNotice = msg;
                            ProceduralSfx.I?.PlayCombo("upgrade", 0.80f);
                            ShadowForge.Platform.Haptics.Light();
                            _onChanged?.Invoke();
                            OpenEquippedSlotInspect(slot);
                        }
                        else
                        {
                            _reforgeNotice = msg;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenEquippedSlotInspect(slot);
                        }
                    }, true);

                int freeLeft = _session.Profile.DailyFreeReforgeLeft;
                int adLockLeft = _session.DailyAdLockedReforgeLeft;
                string freeLbl = freeLeft > 0
                    ? $"免费洗炼 ({freeLeft})"
                    : (adLockLeft > 0 ? $"▶ 免玉锁洗 ({adLockLeft}/3)" : "▶ 观影洗炼");
                UiTokens.MakeComicButton(rfPanel, "FreeReforgeBtn", new Vector2(0.5f, 0f), new Vector2(208f, 16f), new Vector2(396f, 88f),
                    freeLbl, canReforgeRarity ? UiBtnStyle.Jade : UiBtnStyle.Stone, 28, () =>
                    {
                        if (!canReforgeRarity)
                        {
                            _reforgeNotice = "普通白装无法洗炼，请穿戴精良及以上装备！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenEquippedSlotInspect(slot);
                            return;
                        }
                        if (freeLeft > 0)
                        {
                            _session.TryReforgeEquipAffixes(slot, _reforgeLockMask, true, out string msg);
                            _reforgeNotice = msg;
                            ProceduralSfx.I?.PlayCombo("upgrade", 0.80f);
                            ShadowForge.Platform.Haptics.Light();
                            _onChanged?.Invoke();
                            OpenEquippedSlotInspect(slot);
                        }
                        else if (adLockLeft > 0)
                        {
                            RewardGate.RequestReward("equip_lock_reforge", () =>
                            {
                                _session.TryAdLockedReforgeEquipAffixes(slot, _reforgeLockMask, out string msg);
                                _reforgeNotice = msg;
                                ProceduralSfx.I?.Play("upgrade", 0.85f);
                                _onChanged?.Invoke();
                                OpenEquippedSlotInspect(slot);
                            });
                        }
                        else
                        {
                            RewardGate.RequestReward("equip_reforge", () =>
                            {
                                _session.TryReforgeEquipAffixes(slot, _reforgeLockMask, true, out string msg);
                                _reforgeNotice = msg;
                                ProceduralSfx.I?.Play("upgrade", 0.82f);
                                _onChanged?.Invoke();
                                OpenEquippedSlotInspect(slot);
                            });
                        }
                    }, true);

                // 底部快捷槽位强化 + 全身强化跳转（零静默按钮：资源不足点击明确提示缺口！）
                string costStr = sCost > 0 ? $"{gCost}铜+{sCost}铁" : $"{gCost}铜";
                UiTokens.MakeComicButton(body, "QuickEnh", new Vector2(0.5f, 0f), new Vector2(-216f, 16f), new Vector2(414f, 92f),
                    $"强化槽位 ({costStr})", canEnh ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                    {
                        if (!canEnh)
                        {
                            int curG = _session.GetCurrency(CurrencyType.Gold);
                            int curS = _session.GetCurrency(CurrencyType.EnhanceStone);
                            _reforgeNotice = curG < gCost
                                ? $"铜钱不足（差 {gCost - curG:N0} · 去红晶矿洞/主线立赚）"
                                : $"精铁不足（差 {sCost - curS:N0} · 去妖王悬赏/坊市获取）";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenEquippedSlotInspect(slot);
                            return;
                        }
                        if (_session.TryEnhanceSlot(slot))
                        {
                            _reforgeNotice = $"【{SimBalance.SlotNames[idx]}】槽位强化至 +{enhLv + 1}！";
                            ProceduralSfx.I?.PlayCombo("upgrade", 0.78f);
                            ShadowForge.Platform.Haptics.Light();
                            _onChanged?.Invoke();
                            OpenEquippedSlotInspect(slot);
                        }
                    }, true);

                UiTokens.MakeComicButton(body, "AllEnh", new Vector2(0.5f, 0f), new Vector2(216f, 16f), new Vector2(414f, 92f),
                    "全身强化", UiBtnStyle.Crimson, 34, () =>
                    {
                        HideSubModal();
                        _router.OpenDrawer(DrawerKind.SlotEnhance);
                    });
            });
        }

        // ==================== 5. 江湖传音 · 战报秘录弹窗 ====================

        public void OpenChronicleLogModal()
        {
            ShowSubModal("江湖传音 · 战报秘录", 940f, 860f, body =>
            {
                var logs = _session.RecentLogs;
                if (logs == null || logs.Count == 0)
                {
                    UiTokens.AddText(body, "江湖风平浪静，暂未有新的传音战报。", 28, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                    return;
                }

                int maxShow = Math.Min(8, logs.Count);
                for (int i = 0; i < maxShow; i++)
                {
                    // PushLog 使用 Insert(0, msg) 头部插入，logs[0] 即最新战报，正序遍历保证最新置顶高亮！
                    string line = logs[i];
                    var row = UiTokens.MakeRect($"Log_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f - i * 86f), new Vector2(864f, 76f));
                    UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), i == 0 ? ArtLib.Hex("FFF2CC") : Color.white);
                    UiTokens.AddText(UiTokens.MakeStretch("T", row, 22f, 6f, 22f, 6f), $"★ {line}", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                }
            });
        }
    }
}
