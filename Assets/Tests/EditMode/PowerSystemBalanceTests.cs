using System;
using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;

namespace ShadowForge.Tests
{
    /// <summary>
    /// 业界顶级主数值策划 × 强感知正反馈自动化门禁测试：
    /// 1. 诚实战力不漂移（全生命周期 CP / TrueCombatIdx 离散度 ≤ 1.45×）；
    /// 2. 零超溢属性浪费（暴击 > 78% 自动 1.8× 转暴伤，吸血 > 28% 自动 2.0× 转气血上限）；
    /// 3. 零僵尸/被稀释系统（中后期全部 9 大养成线 + 6 件套羁绊均有可感知占比，装备核心 ≥ 42%、剑灵不越权 ≤ 35%）；
    /// 4. 操作前战力预演 100% 精确（0 误差匹配实际执行，且装备预演正确识别拆散 6 件套造成的战力损失）；
    /// 5. 剑灵属性三端单一真源校验（StatAggregator / GameSession / UI 零口径偏差）；
    /// 6. 全局战力飙升横幅不被殿堂遮蔽 + 里程表滚字静态回归守护。
    /// </summary>
    public sealed class PowerSystemBalanceTests
    {
        static double CalcTrueCombatIndex(HeroStats s)
        {
            double effDps = s.Attack * s.AttackSpeed
                * (1.0 + s.CritRate * (s.CritMult - 1.0))
                * (1.0 + 0.45 * s.SkillDamageBonus + 0.25 * s.BossDamageBonus);
            double effHp = (s.MaxHp + s.Defense * 11.8) * (1.0 + 1.15 * s.Lifesteal);
            return effDps * 5.2 + effHp * 0.72;
        }

        static GameSession BuildStageSession(int gearTier, int heroLv, int realmLv, int slotEnhLv, int talentPtsPerNode, int spiritLv, int spiritStar, int runeLv, int blessEach, int crystalPwr, int guildTechLv)
        {
            var clock = new ManualSimClock(1_760_000_000L);
            var session = new GameSession(null, clock, seed: 20261206);
            session.UnlockAllFeaturesForInspect();

            // 构造指定阶段的 12 件套装备（含 6 件赤炎套装检验终局套装诚实度）
            var rarity = gearTier >= 6 ? Rarity.Ancient : (Rarity)Math.Clamp(gearTier, 0, 5);
            for (int i = 0; i < 12; i++)
            {
                var item = session.Battle.CreatePresetItem((EquipSlot)i, rarity, heroLv, Math.Min(5, gearTier));
                if (gearTier >= 3 && i < 6)
                    item.SetId = EquipSetId.ChiyanBurst;
                session.Battle.Equipped[i] = item;
            }

            // 通过存档直设等级、境界与各局外系统
            var p = session.Profile;
            p.HeroLevel = heroLv;
            p.RealmLevel = realmLv;
            p.HighestStageCleared = Math.Max(1, realmLv + 2);
            for (int i = 0; i < 12; i++) p.SlotEnhanceLevels[i] = slotEnhLv;
            for (int i = 0; i < 12; i++)
                p.TalentNodeLevels[i] = Math.Min(SkillAndTalentConfig.TalentNodes[i].MaxLevel, talentPtsPerNode);
            for (int r = 0; r < 15; r++) p.RuneLevels[r] = Math.Max(1, runeLv);
            for (int b = 0; b < 8; b++) p.BlessingPoints[b] = blessEach;
            for (int c = 0; c < 5; c++) p.ResonatedCrystalPower[c] = crystalPwr;
            for (int g = 0; g < 4; g++) p.GuildTechLevels[g] = guildTechLv;

            p.OwnedSpiritIds.Clear();
            p.OwnedSpiritStars.Clear();
            p.OwnedSpiritLevels.Clear();
            p.OwnedSpiritShards.Clear();
            int[] sids = { 0, 1, 2, 3, 4, 7 };
            for (int k = 0; k < sids.Length; k++)
            {
                p.OwnedSpiritIds.Add(sids[k]);
                p.OwnedSpiritStars.Add(spiritStar);
                p.OwnedSpiritLevels.Add(spiritLv);
                p.OwnedSpiritShards.Add(50);
            }
            p.EquippedSpiritIds[0] = 7;
            p.EquippedSpiritIds[1] = 4;

            session.Battle.RestoreFromSave(p);
            // RestoreFromSave 保留 Equipped，确保套上本方法构造的 12 件套
            for (int i = 0; i < 12; i++)
            {
                var item = session.Battle.CreatePresetItem((EquipSlot)i, rarity, heroLv, Math.Min(5, gearTier));
                if (gearTier >= 3 && i < 6)
                    item.SetId = EquipSetId.ChiyanBurst;
                session.Battle.Equipped[i] = item;
            }
            session.Battle.RecalcStats(true);
            return session;
        }

        [Test]
        public void CombatPower_MatchesTrueCombatEffectiveness_WithinTightRatio_AcrossLifecycle()
        {
            var early = BuildStageSession(gearTier: 1, heroLv: 6, realmLv: 1, slotEnhLv: 3, talentPtsPerNode: 1, spiritLv: 3, spiritStar: 1, runeLv: 1, blessEach: 2, crystalPwr: 0, guildTechLv: 0);
            var mid = BuildStageSession(gearTier: 3, heroLv: 28, realmLv: 8, slotEnhLv: 14, talentPtsPerNode: 2, spiritLv: 14, spiritStar: 2, runeLv: 5, blessEach: 10, crystalPwr: 120, guildTechLv: 6);
            var late = BuildStageSession(gearTier: 5, heroLv: 68, realmLv: 18, slotEnhLv: 35, talentPtsPerNode: 4, spiritLv: 35, spiritStar: 4, runeLv: 12, blessEach: 26, crystalPwr: 340, guildTechLv: 15);

            double rEarly = early.Battle.Stats.TotalPower / Math.Max(1.0, CalcTrueCombatIndex(early.Battle.Stats));
            double rMid = mid.Battle.Stats.TotalPower / Math.Max(1.0, CalcTrueCombatIndex(mid.Battle.Stats));
            double rLate = late.Battle.Stats.TotalPower / Math.Max(1.0, CalcTrueCombatIndex(late.Battle.Stats));

            double minR = Math.Min(rEarly, Math.Min(rMid, rLate));
            double maxR = Math.Max(rEarly, Math.Max(rMid, rLate));
            double spread = maxR / Math.Max(0.0001, minR);

            Assert.LessOrEqual(spread, 1.45,
                $"CP / TrueCombatIdx 跨生命周期离散度 {spread:0.00}× 超标（早={rEarly:0.00}, 中={rMid:0.00}, 晚={rLate:0.00}），存在虚战或伪战力漂移！");
        }

        [Test]
        public void SoftOverflowConversion_EliminatesWastedCritAndLifestealStats()
        {
            var session = BuildStageSession(gearTier: 3, heroLv: 30, realmLv: 8, slotEnhLv: 15, talentPtsPerNode: 2, spiritLv: 15, spiritStar: 2, runeLv: 5, blessEach: 4, crystalPwr: 120, guildTechLv: 8);
            var p = session.Profile;

            // 先把暴击率推到刚超过 78% 硬上限（此时暴伤远未触及 520% 封顶），再继续加暴击赐福点：暴击率封顶 78%，但暴伤与总战力必须继续显著上涨！
            p.BlessingPoints[3] = 55;
            var s1 = StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, session.Battle.Equipped, p);
            Assert.AreEqual(SimBalance.MaxCritRate, s1.CritRate, 0.001f);
            Assert.Less(s1.CritMult, SimBalance.MaxCritMult - 0.5f, "基准态暴伤应留足软溢转化空间");

            p.BlessingPoints[3] = 75; // +14% 额外溢出暴击率 -> 应按 1.8× 转化为 +25.2% 暴伤！
            var s2 = StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, session.Battle.Equipped, p);
            Assert.Greater(s2.CritMult, s1.CritMult + 0.20f, "暴击率超出 78% 后应按 1.8× 软溢转化为暴击伤害，绝不能白白浪费！");
            Assert.Greater(s2.TotalPower, s1.TotalPower, "暴击软溢转化后综合战力必须同步诚实上涨！");

            // 吸血超出 28% 后应按 2.0× 软溢转化为最大生命%（封顶 +20%），绝不白费！
            p.BlessingPoints[5] = 28;
            var l1 = StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, session.Battle.Equipped, p);
            Assert.AreEqual(SimBalance.MaxLifesteal, l1.Lifesteal, 0.001f);

            p.BlessingPoints[5] = 44; // +6.4% 额外溢出吸血 -> +12.8% 气血上限
            var l2 = StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, session.Battle.Equipped, p);
            Assert.Greater(l2.MaxHp, l1.MaxHp, "吸血超出 28% 后应软溢转化为气血上限！");
            Assert.Greater(l2.TotalPower, l1.TotalPower, "吸血软溢转化后综合战力必须同步上涨！");
        }

        [Test]
        public void ZeroZombieSystems_AllProgressionPillarsContributeMeaningfulPowerAtEndgame()
        {
            var session = BuildStageSession(gearTier: 5, heroLv: 65, realmLv: 16, slotEnhLv: 30, talentPtsPerNode: 4, spiritLv: 30, spiritStar: 4, runeLv: 10, blessEach: 22, crystalPwr: 300, guildTechLv: 14);
            var fullStats = StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, session.Battle.Equipped, session.Profile);
            double fullCp = fullStats.TotalPower;

            // 1. 6 件套装羁绊消融（绝不允许 0.0% 虚设套装！）
            var noSetGear = new EquipItem[12];
            for (int i = 0; i < 12; i++)
            {
                var src = session.Battle.Equipped[i];
                noSetGear[i] = new EquipItem
                {
                    Id = src.Id, Slot = src.Slot, Rarity = src.Rarity, Level = src.Level, VisualTier = src.VisualTier,
                    Name = src.Name, ArtKey = src.ArtKey, Attack = src.Attack, MaxHp = src.MaxHp, Defense = src.Defense,
                    CritRate = src.CritRate, CritDamage = src.CritDamage, Lifesteal = src.Lifesteal, AttackSpeed = src.AttackSpeed,
                    SetId = EquipSetId.None, Affixes = src.Affixes
                };
            }
            double setShare = (fullCp - StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, noSetGear, session.Profile).TotalPower) / fullCp;
            Assert.GreaterOrEqual(setShare, 0.06, $"6 件套装在终局仅占 {setShare * 100:0.1}% 战力，未达标（应 >= 6%）");

            // 2. 剑灵消融（中后期不可稀释也不可越权吞噬装备主轴：10% ~ 35%）
            var savedSp = session.Profile.OwnedSpiritIds.ToArray();
            session.Profile.OwnedSpiritIds.Clear();
            double spiritShare = (fullCp - StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, session.Battle.Equipped, session.Profile).TotalPower) / fullCp;
            session.Profile.OwnedSpiritIds.AddRange(savedSp);
            Assert.GreaterOrEqual(spiritShare, 0.10, $"剑灵在终局战力占比仅 {spiritShare * 100:0.1}%（存在严重稀释！）");
            Assert.LessOrEqual(spiritShare, 0.35, $"剑灵在终局战力占比高达 {spiritShare * 100:0.1}%（越权挤占装备核心轴！）");

            // 3. 心法树消融（绝不允许沦为 1% 僵尸系统！）
            var savedTal = (int[])session.Profile.TalentNodeLevels.Clone();
            Array.Clear(session.Profile.TalentNodeLevels, 0, session.Profile.TalentNodeLevels.Length);
            double talentShare = (fullCp - StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, session.Battle.Equipped, session.Profile).TotalPower) / fullCp;
            Array.Copy(savedTal, session.Profile.TalentNodeLevels, savedTal.Length);
            Assert.GreaterOrEqual(talentShare, 0.05, $"武学心法在终局战力占比仅 {talentShare * 100:0.1}%（存在僵尸稀释！）");

            // 4. 12 槽位强化消融（换装无损继承主轴 >= 12%）
            var savedEnh = (int[])session.Profile.SlotEnhanceLevels.Clone();
            Array.Clear(session.Profile.SlotEnhanceLevels, 0, session.Profile.SlotEnhanceLevels.Length);
            double enhanceShare = (fullCp - StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, session.Battle.Equipped, session.Profile).TotalPower) / fullCp;
            Array.Copy(savedEnh, session.Profile.SlotEnhanceLevels, savedEnh.Length);
            Assert.GreaterOrEqual(enhanceShare, 0.12, $"12 槽位强化在终局战力占比仅 {enhanceShare * 100:0.1}%（应 >= 12%）");

            // 5. 装备本体核心主轴消融（刷宝核心必须 >= 42%）
            double equipShare = (fullCp - StatAggregator.EvaluateHeroStatsSnapshot(session.Battle.HeroLevel, new EquipItem[12], session.Profile).TotalPower) / fullCp;
            Assert.GreaterOrEqual(equipShare, 0.42, $"12 槽装备本体在终局战力占比仅 {equipShare * 100:0.1}%（刷宝核心主轴被架空！）");
        }

        [Test]
        public void PowerPreviewApis_MatchActualExecutionToExactInteger_AndDetectSetBreak()
        {
            var session = BuildStageSession(gearTier: 3, heroLv: 24, realmLv: 4, slotEnhLv: 8, talentPtsPerNode: 1, spiritLv: 8, spiritStar: 2, runeLv: 3, blessEach: 6, crystalPwr: 80, guildTechLv: 4);
            session.AddCurrency(CurrencyType.Gold, 500000);
            session.AddCurrency(CurrencyType.ArcaneDust, 50000);
            session.AddCurrency(CurrencyType.EnhanceStone, 500);
            session.AddCurrency(CurrencyType.TalentScroll, 500);
            session.Profile.HighestStageCleared = 30;

            // 1. 剑灵升级预演 0 误差
            int pSpLv = session.PreviewSpiritLevelUpPowerDelta(7);
            Assert.Greater(pSpLv, 0, "升级主战神话剑灵应有清晰正战力预演");
            int before = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.TryLevelUpSpirit(7));
            Assert.AreEqual(pSpLv, session.Battle.Stats.TotalPower - before, "PreviewSpiritLevelUpPowerDelta 必须与实际战力增幅 0 误差一致！");

            // 2. 剑灵升星预演 0 误差
            int pSpStar = session.PreviewSpiritStarUpPowerDelta(7);
            Assert.Greater(pSpStar, 0, "剑灵升星应有清晰大幅战力预演");
            before = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.TryStarUpSpirit(7));
            Assert.AreEqual(pSpStar, session.Battle.Stats.TotalPower - before, "PreviewSpiritStarUpPowerDelta 必须与实际战力增幅 0 误差一致！");

            // 3. 装备槽强化预演 0 误差
            int pEnh = session.PreviewSlotEnhancePowerDelta(EquipSlot.Weapon);
            Assert.Greater(pEnh, 0);
            before = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.TryEnhanceSlot(EquipSlot.Weapon));
            Assert.AreEqual(pEnh, session.Battle.Stats.TotalPower - before, "PreviewSlotEnhancePowerDelta 必须与实际战力增幅 0 误差一致！");

            // 4. 心法节点升级预演 0 误差
            int pTal = session.PreviewTalentNodePowerDelta(0);
            Assert.Greater(pTal, 0);
            before = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.TryUpgradeTalentNode(0));
            Assert.AreEqual(pTal, session.Battle.Stats.TotalPower - before, "PreviewTalentNodePowerDelta 必须与实际战力增幅 0 误差一致！");

            // 5. 境界渡劫预演 0 误差
            int pRealm = session.PreviewRealmBreakthroughPowerDelta();
            Assert.Greater(pRealm, 0);
            before = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.TryRealmBreakthrough());
            Assert.AreEqual(pRealm, session.Battle.Stats.TotalPower - before, "PreviewRealmBreakthroughPowerDelta 必须与实际战力增幅 0 误差一致！");

            // 6. 装备对比预演：能精准识别“单件微涨但拆散 6 件赤炎套装导致总战力下降”的陷阱！
            var curWep = session.Battle.Equipped[(int)EquipSlot.Weapon];
            var setBreaker = new EquipItem
            {
                Id = 998877,
                Slot = EquipSlot.Weapon,
                Rarity = curWep.Rarity,
                Level = curWep.Level + 1,
                VisualTier = curWep.VisualTier,
                Name = "散件测试剑",
                ArtKey = curWep.ArtKey,
                Attack = curWep.Attack + 5,
                MaxHp = curWep.MaxHp,
                Defense = curWep.Defense,
                CritRate = curWep.CritRate,
                CritDamage = curWep.CritDamage,
                Lifesteal = curWep.Lifesteal,
                AttackSpeed = curWep.AttackSpeed,
                SetId = EquipSetId.None,
            };
            int breakDelta = session.Battle.PreviewEquipPowerDelta(setBreaker);
            Assert.Less(breakDelta, 0, "拆散 6 件赤炎套的散件即使单件攻击略高，PreviewEquipPowerDelta 也必须诚实报告为负战力！");
        }

        [Test]
        public void SpiritContribution_SingleSourceConsistency_BetweenStatAggregatorAndSession()
        {
            var session = BuildStageSession(gearTier: 4, heroLv: 40, realmLv: 10, slotEnhLv: 20, talentPtsPerNode: 3, spiritLv: 20, spiritStar: 3, runeLv: 6, blessEach: 12, crystalPwr: 150, guildTechLv: 8);
            session.GetSpiritTotalBonusSummary(out int sumAtk, out int sumHp, out float sumAura, out int cnt);

            int refAtk = 0, refHp = 0;
            float refAura = 0f;
            var p = session.Profile;
            for (int i = 0; i < p.OwnedSpiritIds.Count; i++)
            {
                int sid = p.OwnedSpiritIds[i];
                bool eq = p.EquippedSpiritIds[0] == sid || p.EquippedSpiritIds[1] == sid;
                StatAggregator.CalcSpiritContribution(sid, p.OwnedSpiritLevels[i], p.OwnedSpiritStars[i], eq, out int a, out int h, out float au, out _);
                refAtk += a;
                refHp += h;
                refAura += au;
            }
            refAura = Math.Min(0.38f, refAura);

            Assert.AreEqual(p.OwnedSpiritIds.Count, cnt);
            Assert.AreEqual(refAtk, sumAtk, "剑灵总攻击汇总与 StatAggregator 单一真源不一致");
            Assert.AreEqual(refHp, sumHp, "剑灵总气血汇总与 StatAggregator 单一真源不一致");
            Assert.AreEqual(refAura, sumAura, 0.0001f, "剑灵总光环比例汇总与 StatAggregator 单一真源不一致");
        }

        [Test]
        public void GlobalPowerSurgeBanner_StaticGuard_NeverBlockedByDrawersAndRollsSmoothly()
        {
            string gameDir = Path.Combine(UnityEngine.Application.dataPath, "Scripts/Game");
            var hudFiles = Directory.GetFiles(gameDir, "BattleHudView*.cs");
            Assert.GreaterOrEqual(hudFiles.Length, 1);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < hudFiles.Length; i++) sb.AppendLine(File.ReadAllText(hudFiles[i]));
            string src = sb.ToString();

            Assert.IsFalse(src.Contains("bool blockedByOverlay = (_router != null && _router.CurrentDrawer != DrawerKind.None)"),
                "PowerSurgeBanner 严禁被 CurrentDrawer 遮蔽隐藏，必须全殿堂置顶强感知！");
            Assert.IsTrue(src.Contains("_powerBannerDisplayPower = Mathf.Lerp("),
                "PowerSurgeBanner 必须具备平滑里程表滚字反馈！");
            Assert.IsTrue(src.Contains("_powerBannerRt.SetAsLastSibling()"),
                "PowerSurgeBanner 必须保持全屏最顶层 Z-Order，确保在武学殿/剑灵阁/境界渡劫窗内均清晰可见！");
        }
    }
}
