using System;
using System.Text;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0 纯 IAA 首版上线经济闭环、内容跑道与 30 天三画像仿真硬门禁：
    /// 1. 零死货币：秘境令源→耗闭环（免费次数归零后无缝接管入场与扫荡）；
    /// 2. 纯 IAA 变现零漏水：每日阶梯倍速（20分→全天→跨日重置）+ R18 2.5× + 每日观影里程碑 + 100% 真实终身荣誉；
    /// 3. 30 天内容跑道：36 阶境界 / 14 项七日冲刺 / 16 项演武成就 / 8 档闯关豪礼 + 零公式/文案漂移；
    /// 4. 每日活跃 8 任务 + 5 宝箱（20/40/60/80/100）跨系统粘合 + 阶段动态缩放经济 + 5×/8×/10× 魂晶高倍爆发；
    /// 5. 首领惜败「宗师护佑（10分 +25% 攻血）」第 11 位贡献器 + Top-2 变强诊断；
    /// 6. 30 天三画像仿真（D01/D07/D14/D21/D30）：验证零前期天花板、零 int32 溢出与健康资源库存。
    /// </summary>
    public sealed class LaunchReadinessEconomyTests
    {
        [Test]
        public void A1_DungeonTicket_FullSourceToSinkClosure()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 1001);
            session.UnlockAllFeaturesForInspect();

            // 先验证未首通不可扫荡，再模拟已首通第 1 层测秘境令扫荡闭环
            Assert.IsFalse(session.CanSweepDungeon(0, out _, out _), "未首通第 1 层时必须锁定扫荡");
            session.Profile.DungeonClearedTier[0] = 1;

            // 耗尽今日免费挑战次数
            session.Profile.DailyDungeonLeft[0] = 0;
            session.Profile.Currencies[(int)CurrencyType.DungeonTicket] = 0;
            Assert.IsFalse(session.CanEnterOrSweepDungeon(0, out bool useTicket0), "免费次数与秘境令均归零时不得入场或扫荡");
            Assert.IsFalse(useTicket0);
            Assert.IsFalse(session.TrySweepDungeon(0));
            Assert.IsFalse(session.TryEnterDungeon(0));

            // 发放 2 枚秘境令：扫荡消耗 1 枚 + 实机入场消耗 1 枚
            session.AddCurrency(CurrencyType.DungeonTicket, 2);
            Assert.IsTrue(session.CanEnterOrSweepDungeon(0, out bool useTicket1), "拥有秘境令时应接管免费归零后的入场与扫荡");
            Assert.IsTrue(useTicket1, "免费次数为 0 时必须标注将消耗秘境令");

            int dustBefore = session.GetCurrency(CurrencyType.ArcaneDust);
            Assert.IsTrue(session.TrySweepDungeon(0), "秘境令应允许扫荡副本");
            Assert.AreEqual(1, session.GetCurrency(CurrencyType.DungeonTicket), "扫荡应精准消耗 1 枚秘境令");
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dustBefore, "秘境令扫荡必须发放副本奖励");

            Assert.IsTrue(session.TryEnterDungeon(0), "秘境令应允许实机进入副本");
            Assert.AreEqual(0, session.GetCurrency(CurrencyType.DungeonTicket), "实机入场应精准消耗 1 枚秘境令");
            Assert.AreEqual(BattleMode.DungeonDustMine, session.Battle.Mode);

            session.Battle.ExitDungeonToCampaign();
            Assert.IsFalse(session.CanEnterOrSweepDungeon(0, out _), "秘境令耗尽后应重新锁定");
        }

        [Test]
        public void A2_PureIaaSpeed_DailyCap_And_DailyAdMilestones_And_RealHonorPerks()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 1002);
            session.UnlockAllFeaturesForInspect();

            // 1. 纯 IAA 每日倍速：1次=20分，过期回落，2次=今日全天，跨日重置；境界18解2.5x
            Assert.AreEqual(2.0f, session.MaxUnlockedBattleSpeed, 0.001f);
            session.Profile.RealmLevel = 18;
            Assert.AreEqual(2.5f, session.MaxUnlockedBattleSpeed, 0.001f);

            session.RecordAdWatched("auto_privilege");
            Assert.AreEqual(1, session.TodayAdWatches);
            Assert.AreEqual(1, session.DailySpeedAdWatches);
            Assert.IsTrue(session.TryToggleBattleSpeed2x(out _));
            Assert.AreEqual(2.5f, session.Battle.SpeedScale, 0.001f, "境界18开启极速后应直达 2.5x");

            // 2. 今日观影阶梯（1/3/6/9）：看 1 次立即解锁第 0 档且点亮 Shop 红点
            Assert.IsTrue(session.CanClaimDailyAdMilestone(0));
            Assert.IsTrue(session.HasAnyDailyAdMilestoneReward());
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            Assert.IsTrue(session.TryClaimDailyAdMilestone(0));
            Assert.Greater(session.GetCurrency(CurrencyType.SoulStone), soulBefore);
            Assert.IsFalse(session.CanClaimDailyAdMilestone(0), "同日不得重复领取同档观影礼");

            // 累计当日看到 9 次，全部 4 档可领
            for (int i = 0; i < 8; i++) session.RecordAdWatched("shop_free");
            Assert.AreEqual(9, session.TodayAdWatches);
            for (int m = 1; m < MetaConfig.DailyAdMilestones.Length; m++)
                Assert.IsTrue(session.TryClaimDailyAdMilestone(m), $"今日观影 9 次后应可领取第 {m} 档观影礼");

            // 3. 100% 真实终身荣誉特权兑现（3/8/15/30 次）
            // (a) 3 次：离线挂机上限 8h → 12h
            const long baseNow = 1760000000L;
            var pNoHonor = new SaveData { StageIndex = 5, TotalAdWatches = 0, LastSaveUtcSec = baseNow - 14 * 3600 };
            var pHonor3 = new SaveData { StageIndex = 5, TotalAdWatches = 3, LastSaveUtcSec = baseNow - 14 * 3600 };
            var off0 = OfflineRewardCalc.Calculate(pNoHonor, baseNow);
            var off3 = OfflineRewardCalc.Calculate(pHonor3, baseNow);
            Assert.AreEqual(8 * 3600, off0.ClampedSeconds, "无荣誉时离线封顶 8 小时");
            Assert.AreEqual(12 * 3600, off3.ClampedSeconds, "3 次观影荣誉必须真实解锁 12 小时离线封顶");

            // (b) 8 次 & 15 次：跨日重置后每日免费重铸 +1（3次）、免费刻印 +1（3次）
            session.Profile.TotalAdWatches = 15;
            clock.AdvanceSeconds(86400);
            session.Tick(0.05f);
            Assert.AreEqual(3, session.Profile.DailyFreeReforgeLeft, "8 次荣誉跨日后每日免费重铸必须为 3 次");
            Assert.AreEqual(3, session.Profile.DailyFreeEngravingLeft, "15 次荣誉跨日后每日免费刻印必须为 3 次");
            Assert.AreEqual(0, session.TodayAdWatches, "跨日后今日观影次数必须归零");
            Assert.IsFalse(session.IsDailyAdMilestoneClaimed(0), "跨日后观影里程碑领取态必须归零");

            // (c) 30 次：离线挂机与秘境产率永久 +20%
            var pHonor30 = new SaveData { StageIndex = 5, TotalAdWatches = 30, LastSaveUtcSec = baseNow - 12 * 3600 };
            var off30 = OfflineRewardCalc.Calculate(pHonor30, baseNow);
            Assert.Greater(off30.Gold, (int)(off3.Gold * 1.15f), "30 次荣誉必须真实提升离线收益 +20%");

            var sBase = new GameSession(null, new ManualSimClock(1760000000L), 1010);
            var sHon30 = new GameSession(null, new ManualSimClock(1760000000L), 1010);
            sBase.UnlockAllFeaturesForInspect();
            sHon30.UnlockAllFeaturesForInspect();
            sBase.Profile.DungeonClearedTier[0] = 1;
            sHon30.Profile.DungeonClearedTier[0] = 1;
            sHon30.Profile.TotalAdWatches = 30;
            int d0 = sBase.GetCurrency(CurrencyType.ArcaneDust);
            int d30 = sHon30.GetCurrency(CurrencyType.ArcaneDust);
            sBase.TrySweepDungeon(0);
            sHon30.TrySweepDungeon(0);
            int gain0 = sBase.GetCurrency(CurrencyType.ArcaneDust) - d0;
            int gain30 = sHon30.GetCurrency(CurrencyType.ArcaneDust) - d30;
            Assert.Greater(gain30, (int)(gain0 * 1.15f), "30 次荣誉必须真实提升秘境产出 +20%");
        }

        [Test]
        public void A3_A4_ContentRunwayLengths_And_ZeroFormulaTextDrift()
        {
            // 1. 30 天内容容量硬门禁
            Assert.AreEqual(36, MetaConfig.Realms.Length, "境界表必须扩容至 36 阶（0..35）支撑 30 天跑道");
            Assert.AreEqual(14, SkillAndTalentConfig.SevenDayTasks.Length, "七日冲刺必须扩容至 14 项");
            Assert.AreEqual(16, SkillAndTalentConfig.Achievements.Length, "演武成就必须扩容至 16 项");
            Assert.AreEqual(8, GameSession.MilestonePacks.Length, "闯关豪礼必须扩容至 8 档（Stage 1..30）");
            Assert.AreEqual(6, MetaConfig.AdPrivilegeTiers.Length);
            Assert.AreEqual(4, MetaConfig.DailyAdMilestones.Length);

            // 境界表严格单调且终局倍率安全防 int32 溢出
            for (int i = 1; i < MetaConfig.Realms.Length; i++)
            {
                Assert.GreaterOrEqual(MetaConfig.Realms[i].ReqStage, MetaConfig.Realms[i - 1].ReqStage);
                Assert.Greater(MetaConfig.Realms[i].ReqPower, MetaConfig.Realms[i - 1].ReqPower);
                Assert.Greater(MetaConfig.Realms[i].StatMultiplier, MetaConfig.Realms[i - 1].StatMultiplier);
            }
            Assert.Less(MetaConfig.Realms[35].StatMultiplier, 40f, "终局 35 境倍率须控制在安全区间，严防 int32 溢出");

            // 2. 零公式/文案漂移校验（已彻底移除假仙盟，校验灵脉共鸣与签到术语统一）
            StringAssert.Contains("魂晶", MetaConfig.SignInRewards[0].Label, "第 1 日签到必须统一使用现行术语【魂晶】");
            StringAssert.Contains("红晶", MetaConfig.SignInRewards[2].Label, "第 3 日签到必须统一使用现行术语【红晶】");

            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 1003);
            session.UnlockAllFeaturesForInspect();
            session.Profile.ResonatedCrystalPower[0] = 120;
            session.Profile.ResonatedCrystalPower[1] = 150;
            session.Profile.ResonatedCrystalPower[2] = 180;
            session.Profile.ResonatedCrystalPower[3] = 210;
            session.Profile.ResonatedCrystalPower[4] = 240;

            session.GetCavernResonanceSummary(out int atkU, out int hpU, out int defU, out float critPctU, out float skillPctU);
            CavernCrystalStatContributor.CalcCavernTotals(session.Profile, out int atkS, out int hpS, out int defS, out float critRateS, out float skillBonusS, out _);
            Assert.AreEqual(atkS, atkU, "灵脉攻击展示必须与真实战力贡献器 0 误差");
            Assert.AreEqual(hpS, hpU, "灵脉气血展示必须与真实战力贡献器 0 误差");
            Assert.AreEqual(defS, defU, "灵脉防御展示必须与真实战力贡献器 0 误差");
            Assert.AreEqual(critRateS * 100f, critPctU, 0.01f, "灵脉暴击展示必须与真实战力贡献器 0 误差");
            Assert.AreEqual(skillBonusS * 100f, skillPctU, 0.01f, "灵脉技伤展示必须与真实战力贡献器 0 误差");

            // 3. Bestiary 成就指标正常计数（Achievements[15] 为万妖图录）
            session.Profile.UnlockedBestiaryIds.Add(0);
            session.Profile.UnlockedBestiaryIds.Add(1);
            session.Profile.UnlockedBestiaryIds.Add(2);
            session.Profile.UnlockedBestiaryIds.Add(3);
            Assert.GreaterOrEqual(session.GetAchievementProgress(15), 4, "图鉴成就必须正确读取 UnlockedBestiaryIds 进度");
        }

        [Test]
        public void B1_DailyActivity_8Tasks_5Chests_And_MidnightReset()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 1004);
            session.UnlockAllFeaturesForInspect();
            session.Profile.DungeonClearedTier[0] = 1;
            session.AddCurrency(CurrencyType.Gold, 50000);
            session.AddCurrency(CurrencyType.SummonTicket, 3);

            // 依次触发 8 项跨系统每日活跃行为
            Assert.IsTrue(session.TryClaimDailySignIn());                       // Task 0: 签到 (15)
            session.Profile.AddExtInt("daily_act_kills", 30, false);           // Task 1: 斩杀30妖魔 (15)
            for (int i = 0; i < 3; i++) session.TryEnhanceSlot((EquipSlot)i);  // Task 2: 强化3次 (15)
            Assert.IsTrue(session.TrySweepDungeon(0));                         // Task 3: 秘境1次 (20)
            Assert.IsTrue(session.TryExploreCavern(false, out _, out _));      // Task 4: 灵脉1次 (15)
            Assert.IsTrue(session.TrySummonSpirit(false, out _));              // Task 5: 剑灵1次 (15)
            Assert.IsTrue(session.TryChallengeGuildBoss(out _, out _, out _)); // Task 6: 镇魔试炼 1 次 (20)
            Assert.IsTrue(session.TryClaimDailyFreeGift(0));                   // Task 7: 坊市/演武 (20)

            Assert.IsTrue(session.HasAnyDailyActivityReward());
            for (int i = 0; i < GameSession.DailyActivityTasks.Length; i++)
                Assert.IsTrue(session.TryClaimDailyActivityTask(i), $"每日活跃任务 {i} 达成后应可领取");

            Assert.GreaterOrEqual(session.GetDailyActivityPoints(), 100, "完成 8 项每日任务总活跃度应 >= 100");

            int ticketBefore = session.GetCurrency(CurrencyType.DungeonTicket);
            int summonBefore = session.GetCurrency(CurrencyType.SummonTicket);
            for (int c = 0; c < GameSession.DailyActivityChests.Length; c++)
                Assert.IsTrue(session.TryClaimDailyActivityChest(c), $"活跃宝箱 {c} 应全部可领取");

            Assert.Greater(session.GetCurrency(CurrencyType.DungeonTicket), ticketBefore, "60 活跃宝箱必须发放秘境令");
            Assert.GreaterOrEqual(session.GetCurrency(CurrencyType.SummonTicket), summonBefore + 5, "80+100 活跃宝箱必须发放 5 张唤灵符");
            Assert.IsFalse(session.HasAnyDailyActivityReward(), "全部领完后红点应熄灭");

            // 跨日自动清零
            clock.AdvanceSeconds(86400);
            session.Tick(0.05f);
            Assert.AreEqual(0, session.GetDailyActivityPoints(), "跨日后活跃度必须归零");
            Assert.IsFalse(session.IsDailyActivityTaskClaimed(0));
            Assert.IsFalse(session.IsDailyActivityChestClaimed(0));
        }

        [Test]
        public void B2_B3_StageScaledEconomy_HighTierSoulBurst_And_BossBlessingContributor()
        {
            // 1. 阶段动态缩放经济（Stage 15 必须显著高于 Stage 1）
            Assert.AreEqual(1.0f, MetaConfig.GetStageEconomyScale(1), 0.001f);
            Assert.Greater(MetaConfig.GetStageEconomyScale(15), 4.0f);

            var s1 = new GameSession(null, new ManualSimClock(1760000000L), 1005);
            var s15 = new GameSession(null, new ManualSimClock(1760000000L), 1005);
            s1.UnlockAllFeaturesForInspect();
            s15.UnlockAllFeaturesForInspect();
            s1.Profile.DungeonClearedTier[0] = 1;
            s15.Profile.DungeonClearedTier[0] = 1;
            s15.Battle.GmJumpToStage(15);
            s15.Profile.HighestStageCleared = 14;

            int d1 = s1.GetCurrency(CurrencyType.ArcaneDust);
            int d15 = s15.GetCurrency(CurrencyType.ArcaneDust);
            s1.TrySweepDungeon(0);
            s15.TrySweepDungeon(0);
            Assert.Greater(s15.GetCurrency(CurrencyType.ArcaneDust) - d15, (s1.GetCurrency(CurrencyType.ArcaneDust) - d1) * 3,
                "第 15 关秘境扫荡红晶产出必须随阶段动态缩放大幅高于第 1 关");
            Assert.Greater(s15.GetScaledDailyFreeGiftAmount(5), s1.GetScaledDailyFreeGiftAmount(5) * 3,
                "坊市每日红晶观影礼必须随阶段动态缩放，杜绝后期蚊子腿");
            Assert.Greater(s15.GetScaledShopOfferRewardAmt(3), s1.GetScaledShopOfferRewardAmt(3) * 3,
                "坊市兑换红晶档（DailyShopOffers[3]）必须随阶段动态缩放");

            // 2. 高阶世界之树解锁 5x/10x 魂晶多倍催化爆发（与 0/1/2/3/5/10 档位阶梯 100% 同步）
            s1.Profile.HighestStageCleared = 5;
            s1.Profile.ForgeLevel = 1;  Assert.AreEqual(3, s1.GetMaxSoulCrystalMultiplier());
            s1.Profile.ForgeLevel = 8;  Assert.AreEqual(5, s1.GetMaxSoulCrystalMultiplier());
            s1.Profile.ForgeLevel = 12; Assert.AreEqual(10, s1.GetMaxSoulCrystalMultiplier());
            s1.Profile.ForgeLevel = 16; Assert.AreEqual(10, s1.GetMaxSoulCrystalMultiplier());
            Assert.IsTrue(s1.TrySetSoulCatalystMultiplier(10, out _));
            Assert.AreEqual(10, s1.Battle.SoulDropMultiplier, "树 Lv.12+ 必须允许开启 10× 魂晶催化爆发");

            // 3. 首领惜败「宗师护佑（10分 +25% 攻血）」与变强诊断
            var clock = new ManualSimClock(1760000000L);
            var sb = new GameSession(null, clock, 1006);
            sb.UnlockAllFeaturesForInspect();
            int atkBefore = sb.Battle.Stats.Attack;
            int hpBefore = sb.Battle.Stats.MaxHp;
            int pwBefore = sb.Battle.Stats.TotalPower;

            sb.ActivateBossBlessingByAd();
            Assert.IsTrue(sb.HasActiveBossBlessing);
            Assert.AreEqual(600L, sb.GetBossBlessingLeftSec());
            Assert.GreaterOrEqual(sb.Battle.Stats.Attack, (int)(atkBefore * 1.24f), "宗师护佑必须真实提升 Attack +25%");
            Assert.GreaterOrEqual(sb.Battle.Stats.MaxHp, (int)(hpBefore * 1.24f), "宗师护佑必须真实提升 MaxHp +25%");
            Assert.Greater(sb.Battle.Stats.TotalPower, pwBefore);

            var recs = sb.GetStrengthenRecommendations(2);
            Assert.GreaterOrEqual(recs.Count, 1, "惜败诊断至少应给出 1 条可点击提战路径");
            Assert.LessOrEqual(recs.Count, 2);
            for (int i = 0; i < recs.Count; i++)
                Assert.GreaterOrEqual(recs[i].DrawerId, 1);

            // 10 分钟到期后自动回落
            clock.AdvanceSeconds(605);
            sb.Tick(0.05f);
            Assert.IsFalse(sb.HasActiveBossBlessing, "10 分钟后宗师护佑必须自动失效并重算属性");
            Assert.AreEqual(pwBefore, sb.Battle.Stats.TotalPower, "宗师护佑失效后战力应无损回落至基础态");
        }

        [Test]
        public void B4_ThirtyDay_ThreeArchetype_LaunchRunway_Audit()
        {
            var archetypes = new (string Name, int OnlineMinutesPerDay, int DailyAdBudget, bool UseSpeed)[]
            {
                ("Casual_ZeroAd",     15,  0, false),
                ("Standard_IAA_8Ads", 25,  8, true),
                ("Hardcore_IAA_14Ads",40, 14, true),
            };

            var sb = new StringBuilder();
            sb.AppendLine("=== 30-Day Three-Archetype Launch Readiness Runway [v1.0 RC 确定性仿真] ===");
            sb.AppendLine("Archetype          | Day | Stage | Tree | Realm |    Power | Soul |    Dust |     Gold | Ads | Act");

            int casD30Power = 0, stdD30Power = 0, hardD30Power = 0;
            int stdD7Realm = 0, stdD14Realm = 0, stdD30Realm = 0, hardD14Realm = 0, hardD30Realm = 0;
            int stdD30Ads = 0, stdD14Stage = 0, stdD30Stage = 0, hardD14Stage = 0, hardD30Stage = 0;

            foreach (var arch in archetypes)
            {
                var clock = new ManualSimClock(1760000000L);
                var session = new GameSession(null, clock, seed: 202604 + arch.DailyAdBudget * 13);
                int prevPower = 0;

                for (int day = 1; day <= 30; day++)
                {
                    int adsLeft = arch.DailyAdBudget;

                    // 1. 离线收益（次日起）
                    if (day > 1)
                    {
                        session.Profile.LastSaveUtcSec = clock.UtcNowSeconds;
                        session.Profile.StageIndex = session.Battle.StageIndex;
                        long offlineSec = (long)(24 * 3600 - arch.OnlineMinutesPerDay * 60);
                        clock.AdvanceSeconds(offlineSec);
                        session.Tick(0.05f);
                        var off = OfflineRewardCalc.Calculate(session.Profile, clock.UtcNowSeconds);
                        if (off.HasReward)
                        {
                            bool dbl = adsLeft > 0;
                            if (dbl) { adsLeft--; session.RecordAdWatched("offline_double"); }
                            int mult = dbl ? 2 : 1;
                            session.AddCurrency(CurrencyType.Gold, off.Gold * mult);
                            session.AddCurrency(CurrencyType.ArcaneDust, off.ArcaneDust * mult);
                            session.AddCurrency(CurrencyType.SoulStone, off.SoulStone * mult);
                        }
                    }

                    // 2. 每日全系统循环（含秘境令消化、观影倍速、坊市动态缩放礼）
                    RunLaunchDailyRoutine(session, ref adsLeft, arch.UseSpeed);

                    // 3. 在线挂机推图与养成（1:1 真实物理 dt=0.1s + 高阶树开启 5x/8x/10x 魂晶爆发消耗）
                    int totalSec = arch.OnlineMinutesPerDay * 60;
                    const float dt = 0.1f;
                    int steps = (int)(totalSec / dt);
                    for (int s = 0; s < steps; s++)
                    {
                        if (s % 10 == 0) clock.AdvanceSeconds(1);

                        // 处理掉落弹窗
                        int g = 0;
                        while (session.Battle.ActiveModalLoot != null && g++ < 8)
                        {
                            var it = session.Battle.ActiveModalLoot;
                            if (session.Battle.Equipped[(int)it.Slot] == null || session.Battle.PreviewEquipPowerDelta(it) > 0)
                                session.Battle.ConfirmEquipActive();
                            else
                                session.Battle.ConfirmSalvageActive();
                        }

                        while (session.CanClaimCurrentQuest()) session.ClaimCurrentQuest();

                        if (s % 50 == 0)
                        {
                            if (session.IsFeatureUnlocked(FeatureId.Furnace))
                            {
                                if (session.GetForgeCountdownLeftSec() > 0)
                                {
                                    if (session.GetCurrency(CurrencyType.SpeedupTicket) > 0)
                                        session.TrySpeedupForge(true, 1800);
                                    else if (adsLeft > 0)
                                    {
                                        adsLeft--;
                                        session.RecordAdWatched("worldtree_speedup");
                                        session.TrySpeedupForge(false, 1800);
                                    }
                                }
                                else session.TryUpgradeForge();
                            }

                            if (session.IsFeatureUnlocked(FeatureId.MartialHall))
                            {
                                session.OneKeyUpgradeActiveSpec();
                                for (int sl = 0; sl < 12; sl++) session.TryEnhanceSlot((EquipSlot)sl);
                                int freePts = session.GetFreeBlessingPoints();
                                if (freePts > 0)
                                {
                                    var d = new int[8];
                                    d[0] = freePts / 2;
                                    d[3] = freePts - d[0];
                                    session.TryApplyBlessingAllocation(d);
                                }
                            }

                            if (session.IsFeatureUnlocked(FeatureId.Realm))
                                session.TryRealmBreakthrough();

                            if (session.IsFeatureUnlocked(FeatureId.AutoBattle))
                            {
                                if (arch.UseSpeed && !session.HasSpeed2xPrivilege && adsLeft > 0)
                                {
                                    adsLeft--;
                                    session.RecordAdWatched("auto_privilege");
                                }
                                int maxMult = session.GetMaxSoulCrystalMultiplier();
                                int soulNow = session.GetCurrency(CurrencyType.SoulStone);
                                int chosenMult = soulNow > 450 ? maxMult
                                    : (soulNow > 180 ? Math.Min(3, maxMult) : 1);
                                session.ApplyAutoSettings(a =>
                                {
                                    a.AutoEquipBetter = true;
                                    a.AutoSalvageWorse = true;
                                    a.AutoClaimQuest = true;
                                    a.AutoChallengeBoss = true;
                                    a.AutoCraftFurnace = true;
                                    a.SpeedScale = (arch.UseSpeed && session.HasSpeed2xPrivilege) ? session.MaxUnlockedBattleSpeed : 1.0f;
                                    a.SoulCrystalMultiplier = chosenMult;
                                });
                            }

                            // 主线放技能自然消耗魂晶，库存偏低时用纯 IAA 每日免费补晶（3×100）回血续航！
                            if (session.GetCurrency(CurrencyType.SoulStone) < 120 && adsLeft > 0 && session.DailySoulAdSupplyLeft > 0)
                            {
                                adsLeft--;
                                session.TryClaimSoulAdSupply(out _);
                            }
                        }

                        if (!session.Battle.AutoChallengeBoss && session.CanChallengeCurrentStageBoss(out _))
                            session.TryChallengeCurrentStageBoss(out _);

                        session.Tick(dt);
                    }

                    // 4. 每日收尾：领每日活跃任务 + 5 宝箱 + 每日观影里程碑 + 成就/七日/闯关礼 + 剑灵培养
                    for (int i = 0; i < GameSession.DailyActivityTasks.Length; i++) session.TryClaimDailyActivityTask(i);
                    for (int c = 0; c < GameSession.DailyActivityChests.Length; c++) session.TryClaimDailyActivityChest(c);
                    for (int m = 0; m < MetaConfig.DailyAdMilestones.Length; m++) session.TryClaimDailyAdMilestone(m);
                    for (int a = 0; a < SkillAndTalentConfig.Achievements.Length; a++) session.TryClaimAchievement(a);
                    for (int sv = 0; sv < SkillAndTalentConfig.SevenDayTasks.Length; sv++) session.TryClaimSevenDay(sv);
                    for (int mp = 0; mp < GameSession.MilestonePacks.Length; mp++) session.TryClaimMilestonePack(mp);
                    for (int i = 0; i < session.Profile.OwnedSpiritIds.Count; i++)
                    {
                        int sid = session.Profile.OwnedSpiritIds[i];
                        session.TryStarUpSpirit(sid);
                        session.TryLevelUpSpirit(sid);
                    }

                    int pw = session.Battle.Stats.TotalPower;
                    Assert.Greater(pw, 0, $"{arch.Name} D{day} 战力不得溢出或归零");
                    Assert.Less(pw, int.MaxValue / 2, $"{arch.Name} D{day} 战力接近 int32 上限，需收窄倍率曲线");
                    Assert.GreaterOrEqual(pw, prevPower, $"{arch.Name} D{day} 战力不应倒退");
                    prevPower = pw;

                    if (day == 1 || day == 7 || day == 14 || day == 21 || day == 30)
                    {
                        sb.AppendLine($"[SIM_30D] {arch.Name,-18} | D{day:D2} | St.{session.Battle.StageIndex,2} | Lv.{session.Profile.ForgeLevel,2} | R{session.Profile.RealmLevel,2}/35 | {pw,8:N0} | {session.GetCurrency(CurrencyType.SoulStone),4} | {session.GetCurrency(CurrencyType.ArcaneDust),7} | {session.GetCurrency(CurrencyType.Gold),8} | {session.Profile.TotalAdWatches,3} | {session.GetDailyActivityPoints(),3}");
                    }

                    if (arch.Name == "Standard_IAA_8Ads")
                    {
                        if (day == 7) stdD7Realm = session.Profile.RealmLevel;
                        if (day == 14) { stdD14Realm = session.Profile.RealmLevel; stdD14Stage = session.Battle.StageIndex; }
                        if (day == 30) { stdD30Power = pw; stdD30Ads = session.Profile.TotalAdWatches; stdD30Stage = session.Battle.StageIndex; stdD30Realm = session.Profile.RealmLevel; }
                    }
                    else if (arch.Name == "Hardcore_IAA_14Ads")
                    {
                        if (day == 14) { hardD14Realm = session.Profile.RealmLevel; hardD14Stage = session.Battle.StageIndex; }
                        if (day == 30) { hardD30Power = pw; hardD30Stage = session.Battle.StageIndex; hardD30Realm = session.Profile.RealmLevel; }
                    }
                    else if (day == 30)
                    {
                        casD30Power = pw;
                    }
                }
            }

            Debug.Log(sb.ToString());

            // 制作人顶级 30 天内容跑道与防死墙硬门禁（严守 55/80/15 跑道红线 + 根治旧版 St.28 / R20 16 天停滞墙！）：
            Assert.LessOrEqual(stdD7Realm, 21, "标准 IAA 玩家 D7 境界须守住制作人 55~60% 跑道红线（≤R21/35）");
            Assert.LessOrEqual(stdD14Realm, 30, "标准 IAA 玩家 D14 境界须保留 D15~D30 空间（≤R30/35）");
            Assert.Less(hardD14Realm, 34, "肝帝 IAA 玩家 D14 境界仍须留有 D15~D30 冲刺空间");
            Assert.GreaterOrEqual(stdD30Realm, 26, "标准 IAA 玩家 D30 必须突破至 R26+，严禁死锁 R20");
            Assert.GreaterOrEqual(hardD30Realm, 28, "肝帝 IAA 玩家 D30 必须突破至 R28+，严禁死锁 R20");
            Assert.GreaterOrEqual(stdD30Power, casD30Power, "标准 IAA 玩家 D30 战力必须领先零广告玩家");
            Assert.GreaterOrEqual(hardD30Power, stdD30Power, "肝帝 IAA 玩家 D30 战力必须领先标准 IAA 玩家");
            Assert.GreaterOrEqual(stdD30Ads, 150, "标准 IAA 玩家 30 日自然观影量应 >= 150 次（日均 5+ 次支撑正 ROAS）");
            Assert.GreaterOrEqual(stdD30Stage, 34, "标准 IAA 玩家 D30 应稳健推进至第 34 关以上（30 关豪礼与 R26+ 100% 可达）");
            Assert.GreaterOrEqual(stdD30Stage, stdD14Stage + 4, "D14→D30 必须保持持续破关（净推进 ≥4 关），严禁出现 16 天死墙");
            Assert.GreaterOrEqual(hardD30Stage, hardD14Stage + 4, "肝帝 D14→D30 必须保持持续破关（净推进 ≥4 关），严禁出现 16 天死墙");
        }

        static void RunLaunchDailyRoutine(GameSession session, ref int adsLeft, bool useSpeed)
        {
            if (session.IsFeatureUnlocked(FeatureId.SectHall))
                session.TryClaimDailySignIn();

            if (useSpeed && adsLeft >= 2 && session.IsFeatureUnlocked(FeatureId.AutoBattle))
            {
                // 当日 2 次倍速观影拿到全天极速
                while (session.DailySpeedAdWatches < 2 && adsLeft > 0)
                {
                    adsLeft--;
                    session.RecordAdWatched("auto_privilege");
                }
            }

            if (session.IsFeatureUnlocked(FeatureId.Shop))
            {
                session.TryClaimDailyFreeGift(0);
                for (int g = 1; g < GameSession.DailyFreeGifts.Length && adsLeft > 0; g++)
                {
                    if (!session.IsDailyFreeGiftClaimed(g))
                    {
                        adsLeft--;
                        session.TryClaimDailyFreeGift(g);
                    }
                }
            }

            if (session.IsFeatureUnlocked(FeatureId.Dungeon))
            {
                // 首日自动手动首通第 1 层，解锁扫荡后清免费次数并顺手消化秘境令！
                for (int d = 0; d < 2; d++)
                {
                    if (session.GetDungeonClearedTier(d) <= 0 && session.Profile.DailyDungeonLeft[d] > 0 && session.TryEnterDungeon(d))
                    {
                        for (int st = 0; st < 900 && session.Battle.Mode != BattleMode.MainCampaign; st++)
                            session.Tick(0.05f);
                        session.Tick(0.05f);
                    }
                    while (session.Profile.DailyDungeonLeft[d] > 0 && session.TrySweepDungeon(d)) { }
                }
                while (session.GetCurrency(CurrencyType.DungeonTicket) > 0 && session.TrySweepDungeon(0)) { }

                session.TryExploreCavern(true, out _, out _);
                if (adsLeft > 0 && session.Profile.DailyCavernRefillLeft > 0)
                {
                    adsLeft--;
                    session.TryRefillCavernStamina(true);
                }
                for (int s = 0; s < 6; s++) session.TryPolishCrystal(s, true, out _, out _);
            }

            if (session.IsFeatureUnlocked(FeatureId.Arena))
            {
                while (session.Profile.DailyDungeonLeft[3] > 0)
                    session.TryChallengeArenaRival(0, out _, out _, out _);
                session.TryBuyArenaShopOffer(0);
            }

            if (session.IsFeatureUnlocked(FeatureId.Dungeon))
            {
                while (session.Profile.DailyGuildBossLeft > 0)
                    session.TryChallengeGuildBoss(out _, out _, out _);
            }

            if (session.IsFeatureUnlocked(FeatureId.MartialHall))
            {
                while (session.Profile.DailyFreeEngravingLeft > 0)
                    session.TryEngraveRunes(false, true, out _);
            }

            if (session.IsFeatureUnlocked(FeatureId.SpiritCabinet))
            {
                while (session.GetCurrency(CurrencyType.SummonTicket) >= 1)
                    session.TrySummonSpirit(false, out _);
                if (session.GetCurrency(CurrencyType.Jade) >= 1080)
                    session.TrySummonSpirit(true, out _);
            }
        }
    }
}
