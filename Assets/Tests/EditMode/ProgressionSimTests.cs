using System;
using System.Text;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// 品类顶级工业化数值验证门禁（确定性 15 分钟 FTUE 心流 + 14 日三画像长线经济仿真）：
    /// 直接驱动真实 GameSession + BattleSim，杜绝“拍脑袋改表”，用机器证据验证：
    /// 1. 首 15 分钟零软锁、渐进解锁节奏顺滑、第 1 关 Boss 击杀落在心跳窗口；
    /// 2. D1 / D3 / D7 / D14 零氪轻度 vs 标准 IAA vs 肝帝 IAA 三画像单调成长、无经济死锁或通胀崩坏。
    /// </summary>
    public sealed class ProgressionSimTests
    {
        struct ArchetypeConfig
        {
            public string Name;
            public int ActiveMinutesPerDay;
            public int DailyAdBudget; // 0 = 纯零广告, 6 = 标准 IAA, 10 = 重度 IAA
            public bool UseSpeed2xWhenUnlocked;
        }

        struct DaySnapshot
        {
            public int Day;
            public int Stage;
            public int ForgeLv;
            public int RealmLv;
            public int Power;
            public int HeroLv;
            public int SoulStock;
            public int DustStock;
            public int GoldStock;
            public int AdsWatched;
            public int UnlockedFeatures;
        }

        [Test]
        public void Ftue_First15Minutes_ZeroSoftLock_And_HealthyBossTtk()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 20261205);
            var sb = new StringBuilder();
            sb.AppendLine("[SIM_FTUE_15M] Min | Stage | TreeLv | Power | QuestIdx | Soul | Dust | UnlockedMask | Boss1TTK");

            float boss1StartSec = -1f;
            float boss1TtkSec = -1f;
            int boss1Attempts = 0;

            const float dt = 0.1f;
            for (int step = 1; step <= 900 * 10; step++) // 15 minutes = 900s, 1:1 real BattleSim time!
            {
                float sec = step * dt;
                if (step % 10 == 0) clock.AdvanceSeconds(1);

                // 模拟真实玩家：看到弹窗立刻优中选优穿戴/分解
                ResolvePendingLoot(session);

                // 模拟真实玩家：主线达成即领奖
                while (session.CanClaimCurrentQuest())
                    session.ClaimCurrentQuest();

                // 模拟真实玩家：每 2 秒检查一次局外成长（装备 100% 来自战斗击杀爆落，绝不凭空点魂晶抽装！）
                if (step % 20 == 0)
                {
                    if (session.IsFeatureUnlocked(FeatureId.Furnace))
                        session.TryUpgradeForge();

                    if (session.IsFeatureUnlocked(FeatureId.MartialHall))
                    {
                        session.OneKeyUpgradeActiveSpec();
                        for (int s = 0; s < 12; s++)
                            session.TryEnhanceSlot((EquipSlot)s);
                        AllocateAllBlessings(session);
                    }

                    if (session.IsFeatureUnlocked(FeatureId.Realm))
                        session.TryRealmBreakthrough();

                    if (session.IsFeatureUnlocked(FeatureId.AutoBattle) && !session.Profile.AutoSettings.AutoEquipBetter)
                    {
                        session.ApplyAutoSettings(a =>
                        {
                            a.AutoEquipBetter = true;
                            a.AutoSalvageWorse = true;
                            a.AutoClaimQuest = true;
                            a.AutoCraftFurnace = true;
                        });
                    }
                }

                // 严格遵守主线前置任务 + 5 波妖群双重门控挑战首领！
                if (session.CanChallengeCurrentStageBoss(out _))
                {
                    if (session.Battle.StageIndex == 1)
                    {
                        boss1StartSec = sec;
                        boss1Attempts++;
                    }
                    session.TryChallengeCurrentStageBoss(out _);
                }

                session.Tick(dt);

                if (boss1StartSec >= 0f && boss1TtkSec < 0f && session.Profile.HighestStageCleared >= 1)
                {
                    boss1TtkSec = sec - boss1StartSec;
                }

                if (step == 60 * 10 || step == 180 * 10 || step == 300 * 10 || step == 600 * 10 || step == 900 * 10)
                {
                    sb.AppendLine($"[SIM_FTUE_15M] {(int)(sec / 60):D2}m | St.{session.Battle.StageIndex} | Lv.{session.Profile.ForgeLevel} | {session.Battle.Stats.TotalPower,6} | Q{session.Profile.CurrentQuestIndex:D2} | S={session.GetCurrency(CurrencyType.SoulStone),3} | D={session.GetCurrency(CurrencyType.ArcaneDust),4} | Mask={CountBits(session.Profile.UnlockedFeatureMask)}/10 | B1={(boss1TtkSec > 0 ? boss1TtkSec.ToString("0.0") + "s" : "-")}");
                }
            }

            Debug.Log(sb.ToString());

            // 核心商业 FTUE 门禁断言（前期不扎堆解锁，前 15 分钟聚焦核心循环：打怪手动换装→世界之树→武学强化→境界渡劫→推进过关）
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.Furnace), "前 15 分钟必须解锁世界之树");
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.MartialHall), "前 15 分钟必须解锁武学殿（无 Quest 8 软锁）");
            Assert.IsTrue(session.IsFeatureUnlocked(FeatureId.Realm), "前 15 分钟必须解锁境界头衔");
            Assert.GreaterOrEqual(session.Profile.HighestStageCleared, 1, "前 15 分钟零广告自然推进必须通关第 1 关");
            Assert.GreaterOrEqual(session.Profile.ForgeLevel, 2, "前 15 分钟世界之树至少升至 2 级");
            Assert.Greater(boss1TtkSec, 3.0f, $"第 1 关 Boss 击杀耗时 {boss1TtkSec:0.1}s 过快失去压迫感");
            Assert.LessOrEqual(boss1TtkSec, 55.0f, $"第 1 关 Boss 击杀耗时 {boss1TtkSec:0.1}s 过慢导致首关劝退");
            Assert.LessOrEqual(boss1Attempts, 3, $"第 1 关 Boss 尝试次数 {boss1Attempts} 过多");
        }

        [Test]
        public void FourteenDay_ThreeArchetype_EconomyAndRetentionCurve_Audit()
        {
            var archetypes = new[]
            {
                new ArchetypeConfig { Name = "Casual_ZeroAd",     ActiveMinutesPerDay = 20, DailyAdBudget = 0,  UseSpeed2xWhenUnlocked = false },
                new ArchetypeConfig { Name = "Standard_IAA_6Ads", ActiveMinutesPerDay = 30, DailyAdBudget = 6,  UseSpeed2xWhenUnlocked = true  },
                new ArchetypeConfig { Name = "Hardcore_IAA_10Ads",ActiveMinutesPerDay = 50, DailyAdBudget = 10, UseSpeed2xWhenUnlocked = true  },
            };

            var sb = new StringBuilder();
            sb.AppendLine("[SIM_14D] Archetype | Day | Stage | TreeLv | Realm | Power | HeroLv | Soul | Dust | Gold | Ads | Unlocks");

            DaySnapshot casualD14 = default, stdD14 = default, hardD14 = default;

            foreach (var arch in archetypes)
            {
                var clock = new ManualSimClock(1760000000L);
                var session = new GameSession(null, clock, 20261205);
                int prevPower = 0;

                for (int day = 1; day <= 14; day++)
                {
                    if (day > 1)
                    {
                        // 推进到次日并结算离线聚灵阵（模拟真实玩家隔夜回流）
                        long offlineSec = (24 * 60 - arch.ActiveMinutesPerDay) * 60L;
                        var saved = session.ExportSave();
                        clock.AdvanceSeconds(offlineSec);
                        session = new GameSession(saved, clock, 20261205 + day * 37);
                    }

                    int adsLeft = arch.DailyAdBudget;

                    // 1. 领取离线收益（IAA 玩家优先看激励双倍！）
                    if (session.PendingOfflineReward != null && session.PendingOfflineReward.HasReward)
                    {
                        bool dbl = adsLeft > 0;
                        if (dbl) { adsLeft--; session.RecordAdWatched("offline_double"); }
                        session.ClaimOfflineReward(dbl);
                    }

                    // 2. 每日局外日常例行操作（签到 / 坊市免费礼 / 副本扫荡 / 灵脉探矿打磨 / 仙盟 / 演武场 / 剑灵召唤）
                    RunDailyRoutine(session, ref adsLeft, arch.UseSpeed2xWhenUnlocked);

                    // 3. 当日活跃挂机与推关（按真实活跃分钟数、1:1 BattleSim dt=0.1s 推进战斗）
                    int totalSec = arch.ActiveMinutesPerDay * 60;
                    const float dt = 0.1f;
                    int steps = (int)(totalSec / dt);
                    for (int s = 0; s < steps; s++)
                    {
                        if (s % 10 == 0) clock.AdvanceSeconds(1);

                        ResolvePendingLoot(session);
                        while (session.CanClaimCurrentQuest()) session.ClaimCurrentQuest();

                        if (s % 40 == 0)
                        {
                            // 世界之树升级与加速（装备 100% 由战斗击杀消耗魂晶多倍爆落产出！）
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
                                else
                                {
                                    session.TryUpgradeForge();
                                }
                            }

                            if (session.IsFeatureUnlocked(FeatureId.MartialHall))
                            {
                                session.OneKeyUpgradeActiveSpec();
                                for (int sl = 0; sl < 12; sl++) session.TryEnhanceSlot((EquipSlot)sl);
                                AllocateAllBlessings(session);
                            }

                            if (session.IsFeatureUnlocked(FeatureId.Realm))
                                session.TryRealmBreakthrough();

                            if (session.IsFeatureUnlocked(FeatureId.AutoBattle))
                            {
                                if (arch.UseSpeed2xWhenUnlocked && !session.HasSpeed2xPrivilege && adsLeft > 0)
                                {
                                    adsLeft--;
                                    session.RecordAdWatched("auto_privilege");
                                }
                                session.ApplyAutoSettings(a =>
                                {
                                    a.AutoEquipBetter = true;
                                    a.AutoSalvageWorse = true;
                                    a.AutoClaimQuest = true;
                                    a.AutoChallengeBoss = true;
                                    a.AutoCraftFurnace = true;
                                    a.SpeedScale = (arch.UseSpeed2xWhenUnlocked && session.HasSpeed2xPrivilege) ? 2.0f : 1.0f;
                                    a.SoulCrystalMultiplier = session.Profile.ForgeLevel >= 5 ? 2 : 1;
                                });
                            }
                        }

                        // 若尚未解锁/开启自动挑 Boss，严格按主线 + 5 波门控手动挑战 Boss
                        if (!session.Battle.AutoChallengeBoss && session.CanChallengeCurrentStageBoss(out _))
                        {
                            session.TryChallengeCurrentStageBoss(out _);
                        }

                        session.Tick(dt);
                    }

                    // 4. 每日收尾：领成就/七日/里程碑 + 升级剑灵
                    ClaimAllMilestonesAndCultivate(session);

                    var snap = new DaySnapshot
                    {
                        Day = day,
                        Stage = session.Battle.StageIndex,
                        ForgeLv = session.Profile.ForgeLevel,
                        RealmLv = session.Profile.RealmLevel,
                        Power = session.Battle.Stats.TotalPower,
                        HeroLv = session.Battle.HeroLevel,
                        SoulStock = session.GetCurrency(CurrencyType.SoulStone),
                        DustStock = session.GetCurrency(CurrencyType.ArcaneDust),
                        GoldStock = session.GetCurrency(CurrencyType.Gold),
                        AdsWatched = session.Profile.TotalAdWatches,
                        UnlockedFeatures = CountBits(session.Profile.UnlockedFeatureMask)
                    };

                    if (day == 1 || day == 3 || day == 7 || day == 14)
                    {
                        sb.AppendLine($"[SIM_14D] {arch.Name,-18} | D{snap.Day:D2} | St.{snap.Stage,2} | Lv.{snap.ForgeLv,2} | R{snap.RealmLv,2} | {snap.Power,8:N0} | HLv.{snap.HeroLv,2} | S={snap.SoulStock,4} | D={snap.DustStock,6} | G={snap.GoldStock,7} | Ad={snap.AdsWatched,3} | U={snap.UnlockedFeatures}/10");
                    }

                    // 每日单调性与无溢出不变量校验
                    Assert.GreaterOrEqual(snap.Power, prevPower, $"{arch.Name} D{day} 战力不应倒退");
                    Assert.GreaterOrEqual(snap.SoulStock, 0);
                    Assert.GreaterOrEqual(snap.DustStock, 0);
                    Assert.GreaterOrEqual(snap.GoldStock, 0);
                    prevPower = snap.Power;

                    if (day == 14)
                    {
                        if (arch.Name == "Casual_ZeroAd") casualD14 = snap;
                        else if (arch.Name == "Standard_IAA_6Ads") stdD14 = snap;
                        else hardD14 = snap;
                    }
                }
            }

            Debug.Log(sb.ToString());

            // 跨画像长线商业健康度门禁：
            // 1. 零广告轻度玩家 14 日也能稳定推进（不死锁、世界之树与关卡持续成长）
            Assert.GreaterOrEqual(casualD14.Stage, 3, "零广告轻度玩家 D14 至少应推至第 3 关以上");
            Assert.GreaterOrEqual(casualD14.ForgeLv, 5, "零广告轻度玩家 D14 世界之树至少 Lv.5");
            // 2. 标准 IAA 玩家成长领先于零广告玩家（体现激励视频正向价值但不毁生态）
            Assert.GreaterOrEqual(stdD14.Power, casualD14.Power, "标准 IAA 玩家 D14 战力应高于零广告轻度玩家");
            Assert.GreaterOrEqual(stdD14.AdsWatched, 35, "标准 IAA 玩家 14 日应自然消耗足够激励视频点位");
            // 3. 肝帝 IAA 玩家领先标准玩家，且世界之树在 20 级天花板内仍有长线空间
            Assert.GreaterOrEqual(hardD14.Power, stdD14.Power, "肝帝 IAA 玩家 D14 战力应高于标准玩家");
            Assert.LessOrEqual(hardD14.ForgeLv, MetaConfig.MaxForgeLevel);
        }

        [Test]
        public void BdSpec_Vs_BossMechanic_CounterplayMatrix_Audit()
        {
            // 水下表四硬门禁：同装同资源下实测 3 大武学流派 × 3 类 Boss 机制的真实对局 TTK、存活率与机制触发次数
            var sb = new StringBuilder();
            sb.AppendLine("=== 3x3 BD Spec vs Boss Mechanic Counterplay Matrix [确定性仿真] ===");
            sb.AppendLine("BossType           | Spec   | Win | TTK(s) | HpLeft% | Procs | ShieldBrk");

            // 选取贴近真实中阶挑战压力的 3 场 Boss 对位（同装 T2 确保三场均有完整 8~20s 机制博弈窗口）
            var arenas = new (int Stage, int GearTier, string Label)[]
            {
                (4, 2, "MoltenShield(St4)"),
                (5, 2, "IronArmor(St5)"),
                (6, 2, "FrenzyAsslt(St6)"),
            };

            float[,] ttk = new float[3, 3];
            bool[,] win = new bool[3, 3];
            float[,] hpPct = new float[3, 3];
            int[,] procs = new int[3, 3];
            int[,] breaks = new int[3, 3];

            for (int b = 0; b < 3; b++)
            {
                for (int s = 0; s < 3; s++)
                {
                    var clock = new ManualSimClock(1_760_000_000L);
                    var session = new GameSession(null, clock, seed: 9001 + b * 17);
                    session.UnlockAllFeaturesForInspect();
                    session.Battle.DebugEquipFullSet(arenas[b].GearTier);
                    session.SwitchActiveSpec(s);
                    session.AddCurrency(CurrencyType.TalentScroll, 35);
                    session.OneKeyUpgradeActiveSpec();
                    session.Battle.RecalcStats(true);

                    session.Battle.DebugStartBossStageForInspect(arenas[b].Stage, s, initialSpecialCd: 0.45f, overrideMech: (BossMechanicKind)b);
                    float elapsed = 0f;
                    const float dt = 0.05f;
                    bool won = false;
                    while (elapsed < 40f)
                    {
                        session.Tick(dt);
                        elapsed += dt;
                        if (session.Battle.Phase == BattlePhase.StageClear || session.Battle.StageIndex > arenas[b].Stage)
                        {
                            won = true;
                            break;
                        }
                        if (session.Battle.Phase == BattlePhase.Defeated)
                        {
                            won = false;
                            break;
                        }
                    }

                    ttk[b, s] = elapsed;
                    win[b, s] = won;
                    hpPct[b, s] = session.Battle.Stats.MaxHp > 0 ? 100f * session.Battle.HeroHp / session.Battle.Stats.MaxHp : 0f;
                    procs[b, s] = session.Battle.LastSpecProcCount;
                    breaks[b, s] = session.Battle.LastBossShieldBreaks;

                    sb.AppendLine($"{arenas[b].Label,-18} | {SkillAndTalentConfig.SpecNames[s],-4} | {(won ? "YES" : " NO")} | {elapsed,6:F1} | {hpPct[b, s],6:F1}% | {procs[b, s],5} | {breaks[b, s],9}");
                }
            }

            Debug.Log(sb.ToString());

            // 核心门禁断言：
            // 1. 三大流派在对位 Boss 战中 100% 胜出且均真实触发流派核心机制（零死代码）
            for (int i = 0; i < 3; i++)
            {
                Assert.IsTrue(win[i, i], $"对位克制流派 {SkillAndTalentConfig.SpecNames[i]} 必须击败对应机制 Boss {arenas[i].Label}");
                Assert.Greater(procs[i, i], 0, $"流派 {SkillAndTalentConfig.SpecNames[i]} 必须真实触发核心机制事件");
            }
            // 2. 炎魔护盾 Boss：狂刃必须真实破盾且击杀最快
            Assert.GreaterOrEqual(breaks[0, 0], 1, "狂刃流派打炎魔护盾 Boss 至少应触发 1 次破盾虚弱");
            Assert.Less(ttk[0, 0], ttk[0, 1], "狂刃打炎魔护盾应快于墨风");
            Assert.Less(ttk[0, 0], ttk[0, 2], "狂刃打炎魔护盾应快于霸体");
            // 3. 玄铁金身 Boss：墨风依靠墨焰真伤穿透必须击杀最快
            Assert.Less(ttk[1, 1], ttk[1, 0], "墨风打玄铁金身应快于狂刃");
            Assert.Less(ttk[1, 1], ttk[1, 2], "墨风打玄铁金身应快于霸体");
            // 4. 嗜血四连袭 Boss：霸体依靠高频玄甲反震必须击杀最快且触发充分
            Assert.GreaterOrEqual(procs[2, 2], 4, "霸体打嗜血狂袭 Boss 应频繁触发玄甲反震");
            Assert.Less(ttk[2, 2], ttk[2, 0], "霸体打嗜血四连袭应快于狂刃");
            Assert.Less(ttk[2, 2], ttk[2, 1], "霸体打嗜血四连袭应快于墨风");
        }

        [Test]
        public void Pacing_First3Minutes_AntiSpamLootModals_And_DirectSoulCrystalSummon()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 20261205);

            // 1. 新手默认开启低战白/绿/蓝自动分解，绝不向玩家脸上连弹垃圾分解窗
            Assert.IsTrue(session.Profile.AutoSettings.AutoSalvageWorse, "默认应开启低战自动分解，杜绝垃圾装备弹窗刷屏");
            Assert.IsTrue(session.Battle.AutoSalvageWorse);

            // 2. 模拟新手前 3 分钟真实挂机战斗（180s @ 1x 速），验证被动掉落弹窗频次温和克制
            int trashModals = 0;
            const float dt = 0.1f;
            for (int step = 1; step <= 1800; step++)
            {
                if (step % 10 == 0) clock.AdvanceSeconds(1);
                session.Tick(dt);
                if (session.Battle.ActiveModalLoot != null)
                {
                    var item = session.Battle.ActiveModalLoot;
                    var cur = session.Battle.Equipped[(int)item.Slot];
                    bool isBetter = cur == null || item.Power > cur.Power;
                    if (!isBetter && (int)item.Rarity < session.Battle.MinKeepRarity)
                        trashModals++;
                    if (isBetter) session.Battle.ConfirmEquipActive();
                    else session.Battle.ConfirmSalvageActive();
                }
            }

            Assert.AreEqual(0, trashModals, "前 3 分钟内绝不应弹出任何低于保护品阶的低战力垃圾装备分解窗");
            Assert.GreaterOrEqual(session.Battle.TotalModalPopups, 1, "前 3 分钟应至少有 1 次有意义的换装体验");
            Assert.LessOrEqual(session.Battle.TotalModalPopups, 12,
                $"前 3 分钟被动装备弹窗 {session.Battle.TotalModalPopups} 次过多（上限 ≤ 4次/分），会打断观看战斗心流");

            // 3. 验证手动点魂晶（bypassAutoSalvage=true, AutoEquip=false）透明展示所召装备，绝不偷偷分解未见装备！
            session.AddCurrency(CurrencyType.SoulStone, 12);
            bool prevAutoEq = session.Battle.AutoEquipBetter;
            session.Battle.AutoEquipBetter = false;
            Assert.IsTrue(session.SummonFromSoulCrystal(out var manualCrafted, out int manualUsed, out _, out _, directResolveNoModal: false, bypassAutoSalvage: true));
            Assert.IsNotNull(manualCrafted);
            Assert.AreEqual(1, manualUsed);
            Assert.IsNotNull(session.Battle.ActiveModalLoot, "手动点魂晶应透明展示所召神装于下半屏对比卡，绝不暗中分解让玩家困惑！");
            session.Battle.ConfirmSalvageActive();
            session.Battle.AutoEquipBetter = prevAutoEq;

            // 4. 验证开启自动连续召唤（directResolveNoModal=true）完全零弹窗，高战直穿/低战化尘！
            int popupsBefore = session.Battle.TotalModalPopups;
            int dustBefore = session.GetCurrency(CurrencyType.ArcaneDust);
            int powerBefore = session.Battle.Stats.TotalPower;
            for (int k = 0; k < 10; k++)
            {
                Assert.IsTrue(session.SummonFromSoulCrystal(out var crafted, out int used, out _, out _, directResolveNoModal: true));
                Assert.IsNotNull(crafted);
                Assert.AreEqual(1, used);
                Assert.IsNull(session.Battle.ActiveModalLoot, "自动挂机连召模式绝不应弹出阻塞弹窗！");
            }
            Assert.AreEqual(popupsBefore, session.Battle.TotalModalPopups, "10 次自动连召后弹窗计数必须保持 0 新增");
            Assert.GreaterOrEqual(session.Battle.Stats.TotalPower, powerBefore, "魂晶召唤直穿应单调提升战力");
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dustBefore, "低战余装应静默分解产出红晶");
        }

        [Test]
        public void Pacing_ThreePhaseDeceleration_SmartSoulForge_And_EscalatingDifficulty()
        {
            // 1. 验证三阶段装备决策参数严格递减（前期快 → 中期明显放慢 → 后期更慢重策略）
            SimBalance.GetLootPacingParams(1, 2, out float cdEarly, out float chEarly, out _, out _, out float gapEarly, out float thEarly);
            SimBalance.GetLootPacingParams(6, 12, out float cdMid, out float chMid, out _, out _, out float gapMid, out float thMid);
            SimBalance.GetLootPacingParams(15, 12, out float cdLate, out float chLate, out _, out _, out float gapLate, out float thLate);

            Assert.Less(cdEarly, cdMid, "中期被动掉装冷却必须显著长于前期开荒填槽期");
            Assert.Less(cdMid, cdLate, "后期被动掉装冷却必须进一步长于中期");
            Assert.Greater(chEarly, chMid);
            Assert.Greater(chMid, chLate);
            Assert.Less(gapEarly, gapMid);
            Assert.Less(gapMid, gapLate);
            Assert.Less(thEarly, thMid, "中期被动弹窗微涨过滤阈值应高于前期");
            Assert.Less(thMid, thLate, "后期被动弹窗微涨过滤阈值应进一步收紧");

            // 2. 验证 2x 战斗倍速下，中后期 3 分钟（180 真实秒）挂机不会被装备弹窗狂轰滥炸！
            int SimulateReal3MinPassiveModals(int stage, int gearTier)
            {
                var clk = new ManualSimClock(1760000000L);
                var s = new GameSession(null, clk, 5500 + stage);
                s.UnlockAllFeaturesForInspect();
                s.Battle.DebugEquipFullSet(gearTier);
                s.Battle.GmJumpToStage(stage);
                s.Battle.SpeedScale = 2.0f;
                s.Battle.AutoEquipBetter = false;
                s.Battle.AutoSalvageWorse = true;
                int startModals = s.Battle.TotalModalPopups;
                for (int step = 1; step <= 1800; step++) // 180s real time @ 2x combat speed
                {
                    if (step % 10 == 0) clk.AdvanceSeconds(1);
                    s.Tick(0.1f);
                    if (s.Battle.ActiveModalLoot != null)
                        s.Battle.ConfirmSalvageActive();
                }
                return s.Battle.TotalModalPopups - startModals;
            }

            int midModals3m = SimulateReal3MinPassiveModals(6, 3);
            int lateModals3m = SimulateReal3MinPassiveModals(15, 5);
            Assert.LessOrEqual(midModals3m, 6, $"中期 2x 速 3 分钟被动装备弹窗 {midModals3m} 次偏多（上限 ≤6 次）");
            Assert.LessOrEqual(lateModals3m, 4, $"后期 2x 速 3 分钟被动装备弹窗 {lateModals3m} 次偏多（上限 ≤4 次）");
            Assert.LessOrEqual(lateModals3m, midModals3m + 1, "后期被动决策密度不应高于中期");

            // 3. 验证魂晶炼装智能闭环：穿满强装时点【炼装】随到低战白绿蓝装，自动转红晶不弹莫名“分解窗”；空槽或强装则带来源标记弹对比卡！
            var clock = new ManualSimClock(1760000000L);
            var sess = new GameSession(null, clock, 7777);
            sess.Battle.AutoEquipBetter = false;
            sess.Battle.AutoSalvageWorse = true;
            sess.AddCurrency(CurrencyType.SoulStone, 20);

            // 穿满 T5 太古后，树 Lv.1 炼出白/绿/蓝必然弱于现装 -> 应自动分解得红晶且零分解弹窗！
            sess.Battle.DebugEquipFullSet(5);
            int dustBefore = sess.GetCurrency(CurrencyType.ArcaneDust);
            Assert.IsTrue(sess.SummonFromSoulCrystal(out var weakCrafted, out _, out bool weakEq, out int dustGained, directResolveNoModal: false, bypassAutoSalvage: false));
            Assert.IsNotNull(weakCrafted);
            Assert.IsFalse(weakEq);
            Assert.IsNull(sess.Battle.ActiveModalLoot, "穿满强装且开自动分解时，魂晶炼出弱装应自动转红晶并用轻量横条提示，绝不强弹困惑的分解窗！");
            Assert.Greater(dustGained, 0, "弱装自动分解必须稳定产出红晶供世界之树升阶");
            Assert.Greater(sess.GetCurrency(CurrencyType.ArcaneDust), dustBefore);

            // 清空 1 个槽位后再点【炼装】直到命中空槽或高战 -> 弹出对比卡且精确标记 ActiveModalLootFromSoulCrystal = true！
            var emptySess = new GameSession(null, new ManualSimClock(1760000000L), 8888);
            emptySess.Battle.AutoEquipBetter = false;
            emptySess.Battle.AutoSalvageWorse = true;
            emptySess.AddCurrency(CurrencyType.SoulStone, 10);
            bool sawSoulModal = false;
            for (int k = 0; k < 10 && !sawSoulModal; k++)
            {
                emptySess.SummonFromSoulCrystal(out _, out _, out _, out _, directResolveNoModal: false, bypassAutoSalvage: false);
                if (emptySess.Battle.ActiveModalLoot != null)
                {
                    Assert.IsTrue(emptySess.Battle.ActiveModalLootFromSoulCrystal, "魂晶炼装弹出的对比卡必须标记来自魂晶以便顶部清晰说明");
                    sawSoulModal = true;
                    emptySess.Battle.ConfirmEquipActive();
                }
            }
            Assert.IsTrue(sawSoulModal, "开荒空槽阶段点击魂晶炼装应顺利弹出装备穿戴对比卡");
        }

        [Test]
        public void CoreFlow_BossQuestGate_ProgressiveSkills_And_BattleDropCatalyst()
        {
            var clock = new ManualSimClock(1760000000L);
            var sess = new GameSession(null, clock, 20261205);

            // 1. 开局 Lv.1 渐进技能解锁：仅第 1 招【破空焰斩】已解锁，其余 4 招逐步随等级/关卡解锁，杜绝开局 5 大招秒清屏！
            Assert.IsTrue(sess.Battle.Skills[(int)SkillId.HeavySlash].Unlocked, "开局 Lv.1 应已解锁破空焰斩");
            Assert.IsFalse(sess.Battle.Skills[(int)SkillId.Whirlwind].Unlocked, "开局 Lv.1 墨火旋风尚未解锁");
            Assert.IsFalse(sess.Battle.Skills[(int)SkillId.EarthCleave].Unlocked, "开局 Lv.1 崩山裂地尚未解锁");
            Assert.IsFalse(sess.Battle.Skills[(int)SkillId.IronShield].Unlocked, "开局 Lv.1 金钟血怒尚未解锁");
            Assert.IsFalse(sess.Battle.Skills[(int)SkillId.SwordRain].Unlocked, "开局 Lv.1 万剑归宗尚未解锁");

            // 升至 Lv.3 解锁墨火旋风；升至 Lv.5 解锁崩山裂地；通关第 2 关解锁金钟血怒；通关第 3 关解锁万剑归宗
            sess.Battle.GrantBonusExp(500);
            sess.SyncBattleSkillsAndSpirits();
            Assert.GreaterOrEqual(sess.Battle.HeroLevel, 3);
            Assert.IsTrue(sess.Battle.Skills[(int)SkillId.Whirlwind].Unlocked, "Lv.3 应解锁墨火旋风");
            Assert.IsFalse(sess.Battle.Skills[(int)SkillId.SwordRain].Unlocked, "Lv.3 不应提前解锁万剑归宗");

            // 2. 主线任务与波次双重首领挑战门控：前置主线未完成（CurrentQuestIndex < 6）即使清满 5 波也严禁挑战首领！
            Assert.IsFalse(sess.CanChallengeCurrentStageBoss(out string earlyReason), "开局任务未完成不应允许挑战首领");
            Assert.IsTrue(earlyReason.Contains("主线"), $"未完成主线时应给出清晰原因，实际: {earlyReason}");
            Assert.IsFalse(sess.TryChallengeCurrentStageBoss(out _), "TryChallengeCurrentStageBoss 必须拦截越级挑战");

            // 推进主线至 Quest 7（索引 6：击败第 1 关炎魔牛王），但波次仍未满 5 波 -> 仍应被波次门控拦截！
            sess.Profile.CurrentQuestIndex = 6;
            Assert.IsFalse(sess.CanChallengeCurrentStageBoss(out string waveReason), "波次未满 5 波不应允许挑战首领");
            Assert.IsTrue(waveReason.Contains("波"), $"波次未满时应提示剩余波数，实际: {waveReason}");

            // 清满 5 波且主线已达第 7 步 -> 允许正常挑战首领！
            for (int w = 0; w < BattleSim.WavesPerStage; w++)
            {
                for (int t = 0; t < 50 && sess.Battle.Phase != BattlePhase.Fighting; t++)
                    sess.Tick(0.1f);
                sess.Battle.GmInstantClearCurrentWave();
                for (int t = 0; t < 25; t++)
                    sess.Tick(0.1f);
            }
            Assert.IsTrue(sess.Battle.WaveInStage >= BattleSim.WavesPerStage, "清完 5 波后波次计数应达标");
            Assert.IsTrue(sess.CanChallengeCurrentStageBoss(out _), "主线与波次双达标后应开放首领挑战");
            Assert.IsTrue(sess.TryChallengeCurrentStageBoss(out _), "双达标后应成功进入首领战");
            Assert.AreEqual(BattlePhase.BossIntro, sess.Battle.Phase);

            // 3. 验证累计口径主线任务不会因玩家提前穿装/分解而被重置卡死
            var qSess = new GameSession(null, new ManualSimClock(1760000000L), 4040);
            qSess.Battle.EquipDirect(qSess.Battle.CreatePresetItem(EquipSlot.Chest, Rarity.Uncommon, 2, 1));
            qSess.Tick(0.1f);
            qSess.Profile.CurrentQuestIndex = 1; // 跳到 Quest 2（穿戴 1 件新装备）
            Assert.IsTrue(qSess.CanClaimCurrentQuest(), "提前穿戴的新装备在切至 Quest 2 后必须立即计入累计进度，绝不软锁！");
        }

        [Test]
        public void PowerPyramid_HybridEnhanceAndAllAxesZeroDilution_Audit()
        {
            // 验证五维战力架构：中阶 6 关 T3 紫装下，混合强化(+10)必须贡献 >= 14% 总战力（告别纯固定值后期稀释至 2%！）
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 3030);
            session.UnlockAllFeaturesForInspect();
            session.Battle.DebugEquipFullSet(3); // 全套 T3 紫装
            int pGearOnly = session.Battle.Stats.TotalPower;

            // 全身 12 槽强化至 +10
            for (int i = 0; i < 12; i++)
                session.Profile.SlotEnhanceLevels[i] = 10;
            session.Battle.RecalcStats(true);
            int pWithEnhance = session.Battle.Stats.TotalPower;
            float enhanceGainRatio = (float)(pWithEnhance - pGearOnly) / pWithEnhance;

            // 验证境界 +12%/阶与推荐战力单调一致
            Assert.GreaterOrEqual(enhanceGainRatio, 0.14f,
                $"T3 装备下全身+10强化战力占比仅 {enhanceGainRatio * 100f:0.1}%（应 ≥14%），槽位混合增幅未生效");
            Assert.Less(SimBalance.GetBossRecommendedPower(1), SimBalance.GetBossRecommendedPower(5));
            Assert.Less(SimBalance.GetBossRecommendedPower(5), SimBalance.GetBossRecommendedPower(15));
            // 验证小怪与妖王在 7 关后保持平行指数，不再出现 11 倍断崖脱节
            float ratioSt7 = SimBalance.StageBossScale(7) / SimBalance.StageMobScale(7);
            float ratioSt17 = SimBalance.StageBossScale(17) / SimBalance.StageMobScale(17);
            Assert.That(ratioSt17, Is.EqualTo(ratioSt7).Within(0.01f),
                "7关后妖王与小怪必须平行同斜率缩放，彻底消除后期脱节断崖");
        }

        [Test]
        public void RedDotConsistency_MartialOuterTabAndInnerActionableParity()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 4040);
            session.UnlockFeature(FeatureId.MartialHall, false);

            // 清空全部武学资源：红点树与 5 个子页签必须全部熄灭
            session.Profile.DailyFreeEngravingLeft = 0;
            session.Profile.Currencies[(int)CurrencyType.TalentScroll] = 0;
            session.Profile.Currencies[(int)CurrencyType.EnhanceStone] = 0;
            session.Battle.AddCurrencies(-session.Battle.Gold, 0);
            session.Profile.Currencies[(int)CurrencyType.Gold] = 0;
            AllocateAllBlessings(session);
            session.Tick(0.05f);

            bool[] tabs0 = session.GetMartialTabRedDots();
            Assert.IsFalse(session.RedDots.MartialHall, "无任何可操作武学项时外层红点必须熄灭");
            for (int t = 0; t < 5; t++)
                Assert.IsFalse(tabs0[t], $"无资源时武学子页签 {t} 红点必须熄灭");

            // 仅给 140 铜钱（Lv0→1 = 120 铜钱）：外层 MartialHall = true，且严格只有强化页签(tab 4)亮红点，单焦点推荐槽位 GetRecommendedEnhanceSlot() >= 0！
            Assert.AreEqual(-1, session.GetRecommendedEnhanceSlot(), "铜钱耗尽时不应有推荐强化槽");
            session.AddCurrency(CurrencyType.Gold, 140);
            session.Tick(0.05f);
            bool[] tabs1 = session.GetMartialTabRedDots();
            Assert.IsTrue(session.RedDots.MartialHall, "有足够铜钱强化时外层武学红点必须亮起");
            Assert.IsTrue(tabs1[4], "强化页签红点必须亮起");
            Assert.IsFalse(tabs1[0]);
            Assert.IsFalse(tabs1[2]);

            int recSlot = session.GetRecommendedEnhanceSlot();
            Assert.GreaterOrEqual(recSlot, 0, "强化页签亮红点时，必须精准指向唯一最低阶可强化推荐槽位！");
            Assert.IsTrue(session.CanEnhanceSlot((EquipSlot)recSlot));

            // 一键强化耗尽铜钱后，强化红点与外层红点必须立即同步熄灭！
            int enhanced = session.TryOneKeyEnhanceSlots(5);
            Assert.AreEqual(1, enhanced);
            session.Tick(0.05f);
            Assert.IsFalse(session.GetMartialTabRedDots()[4], "铜钱耗尽后强化红点必须立即熄灭");
            Assert.AreEqual(-1, session.GetRecommendedEnhanceSlot(), "铜钱耗尽后推荐强化槽必须归位 -1");
            Assert.IsFalse(session.RedDots.MartialHall, "所有武学子页签红点熄灭后外层武学红点必须同步熄灭");
        }

        [Test]
        public void AutoBattle_UnifiedSpeed2x_And_ProgressiveReliefMilestones()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 5050);

            // 1. 内外倍速 100% 单一真相源：未获 2x 特权前严禁越权开启 2x！
            Assert.IsFalse(session.HasSpeed2xPrivilege);
            Assert.IsFalse(session.TryToggleBattleSpeed2x(out bool needsPriv));
            Assert.IsTrue(needsPriv, "未解锁 2x 特权时必须返回 needsPrivilege=true");
            Assert.AreEqual(1.0f, session.Battle.SpeedScale, 0.001f);
            Assert.AreEqual(1.0f, session.Profile.AutoSettings.SpeedScale, 0.001f);

            // 观看 1 次倍速激励获得 20 分钟 2x：内外同步切 2.0x / 1.0x，到期自动回落！
            session.RecordAdWatched("auto_privilege");
            Assert.IsTrue(session.HasSpeed2xPrivilege);
            Assert.Greater(session.GetSpeed2xPrivilegeLeftSec(), 1100L);
            Assert.IsTrue(session.TryToggleBattleSpeed2x(out needsPriv));
            Assert.IsFalse(needsPriv);
            Assert.AreEqual(2.0f, session.Battle.SpeedScale, 0.001f);
            Assert.AreEqual(2.0f, session.Profile.AutoSettings.SpeedScale, 0.001f);

            // 20 分钟后限时特权到期，Tick 必须自动将内外同步回落至 1.0x
            clock.AdvanceSeconds(1205);
            session.Tick(0.05f);
            Assert.IsFalse(session.HasSpeed2xPrivilege);
            Assert.AreEqual(1.0f, session.Battle.SpeedScale, 0.001f);
            Assert.AreEqual(1.0f, session.Profile.AutoSettings.SpeedScale, 0.001f);

            // 当日第 2 次倍速观影：升级为「今日全天极速（-1）」，杜绝纯 IAA 核心变现锚点永久免费漏水！
            session.RecordAdWatched("auto_privilege");
            Assert.IsTrue(session.HasSpeed2xPrivilege);
            Assert.AreEqual(-1L, session.GetSpeed2xPrivilegeLeftSec(), "今日第 2 次倍速观影后应升级为今日全天极速（-1）");

            // 跨日零点重置后，倍速权限自动归零待次日续看
            clock.AdvanceSeconds(86400);
            session.Tick(0.05f);
            Assert.IsFalse(session.HasSpeed2xPrivilege, "跨日重置后每日倍速必须重新激活");
            Assert.AreEqual(1.0f, session.Battle.SpeedScale, 0.001f);

            // 2. 五阶渐进自动托管解锁梯次（开局 1/5 → 通关2关 2/5 → 通关3关 3/5 → 通关4关/树5级 4/5 自动换装 → 通关5关/树6级 5/5）
            Assert.AreEqual(1, session.GetUnlockedAutoModuleCount(), "开局仅应解锁低战自动分解 1 项，保留前期手动换装爽感");
            Assert.IsTrue(session.IsAutoModuleUnlocked(AutoModuleId.AutoSalvageWorse, out _));
            Assert.IsFalse(session.IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _));
            Assert.IsFalse(session.IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _));
            Assert.IsFalse(session.IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _));
            Assert.IsFalse(session.IsAutoModuleUnlocked(AutoModuleId.AutoChallengeBoss, out _));

            // 未解锁模块即使写入 AutoSettings 也绝不越权生效到 BattleSim
            session.ApplyAutoSettings(s => { s.AutoEquipBetter = true; s.AutoChallengeBoss = true; });
            Assert.IsFalse(session.Battle.AutoEquipBetter, "前期未达 4 关 / 树 5 级时自动换装不得生效");
            Assert.IsFalse(session.Battle.AutoChallengeBoss, "未达 5 关 / 树 6 级时自动挑妖王不得生效");

            // 升至世界之树 2 级 & 通关第 1 关：自动换装仍须保持锁定，避免过早剥夺前期换装乐趣！
            session.AddCurrency(CurrencyType.ArcaneDust, 80);
            Assert.IsTrue(session.TryUpgradeForge());
            Assert.AreEqual(2, session.Profile.ForgeLevel);
            session.Profile.HighestStageCleared = 1;
            Assert.AreEqual(1, session.GetUnlockedAutoModuleCount(), "第 1 关与世界之树 2 级阶段仍不得过早放出高阶自动化");
            Assert.IsFalse(session.IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _));

            // 通关第 2 关 -> 解锁主线自动领奖（2/5）并点亮温和红点；自动换装依旧锁定
            session.Profile.HighestStageCleared = 2;
            Assert.AreEqual(2, session.GetUnlockedAutoModuleCount());
            Assert.IsTrue(session.IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _));
            Assert.IsFalse(session.IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _));
            Assert.IsTrue(session.HasAnyUnenabledUnlockedAutoModule(), "解锁新托管选项后应点亮温和红点提醒玩家开启");

            // 通关第 3 关 -> 解锁多倍魂晶（3/5）；自动换装仍须等到第 4 关
            session.Profile.HighestStageCleared = 3;
            Assert.AreEqual(3, session.GetUnlockedAutoModuleCount());
            Assert.IsTrue(session.IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _));
            Assert.IsFalse(session.IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _));

            // 通关第 4 关 -> 解锁高战自动穿戴（4/5），开启后立即同步生效！
            session.Profile.HighestStageCleared = 4;
            Assert.AreEqual(4, session.GetUnlockedAutoModuleCount());
            Assert.IsTrue(session.IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _));
            session.EnableAllUnlockedAutoModules();
            Assert.IsTrue(session.Battle.AutoEquipBetter, "通关第 4 关后开启自动换装应立即同步生效");

            // 通关第 5 关 -> 全 5/5 解锁（含满波自动挑战妖王）！
            session.Profile.HighestStageCleared = 5;
            Assert.AreEqual(5, session.GetUnlockedAutoModuleCount());
            session.EnableAllUnlockedAutoModules();
            Assert.IsTrue(session.Battle.AutoChallengeBoss, "通关第 5 关后自动挑妖王应正常开启生效");
        }

        [Test]
        public void SoulStone_NoTrashMobInflation_EliteBossDrops_And_ZeroJargonCopy()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 6161);

            // 1. 普通小怪击杀严禁再静默印魂晶，仅产铜钱且 EnemyDied 携带真实 goldDrop / IsElite / IsBoss
            int soulStart = session.GetCurrency(CurrencyType.SoulStone);
            int goldStart = session.GetCurrency(CurrencyType.Gold);
            session.Battle.Enemies.Clear();
            for (int k = 0; k < 6; k++)
            {
                var mob = session.Battle.DebugSpawnEnemyForStudy(EnemyArchetype.Goblin, BattleSim.HeroX + 1.0f);
                mob.IsElite = false;
                mob.IsBoss = false;
                mob.Hp = mob.MaxHp = 1;
            }
            bool sawMobGoldEvent = false;
            for (int step = 0; step < 80; step++)
            {
                session.Tick(0.1f);
                for (int i = 0; i < session.Battle.Events.Count; i++)
                {
                    var ev = session.Battle.Events[i];
                    if (ev.Type == BattleEventType.EnemyDied && !ev.BoolParam && !ev.BoolParam2 && ev.IntParam > 0)
                        sawMobGoldEvent = true;
                }
                if (session.Profile.TotalKills >= 6) break;
            }
            Assert.GreaterOrEqual(session.Profile.TotalKills, 6);
            Assert.IsTrue(sawMobGoldEvent, "小怪击杀事件必须携带铜钱掉落数值以便前端展示清晰飘字");
            Assert.Greater(session.GetCurrency(CurrencyType.Gold), goldStart, "击杀小怪应正常掉落铜钱");
            Assert.LessOrEqual(session.GetCurrency(CurrencyType.SoulStone), soulStart, "普通小怪击杀严禁再每 3 杀静默增发魂晶");

            // 2. 精英怪与关底首领击杀必产明确魂晶
            int soulBeforeElite = session.GetCurrency(CurrencyType.SoulStone);
            session.Battle.Enemies.Clear();
            var elite = session.Battle.DebugSpawnEnemyForStudy(EnemyArchetype.Goblin, BattleSim.HeroX + 1.0f);
            elite.IsElite = true;
            elite.IsBoss = false;
            elite.Hp = elite.MaxHp = 1;
            for (int step = 0; step < 30 && !elite.Dead; step++) session.Tick(0.1f);
            Assert.IsTrue(elite.Dead);
            Assert.GreaterOrEqual(session.GetCurrency(CurrencyType.SoulStone), soulBeforeElite, "精英怪击杀应产出魂晶（扣除可能同时触发的1枚爆装消耗后不亏）");

            // 3. 玩家可见文案中严禁泄露「减负」等策划黑话
            foreach (FeatureId fid in Enum.GetValues(typeof(FeatureId)))
            {
                GameSession.GetFeatureDetailInfo(fid, out string nm, out string hint, out _, out string b1, out string b2, out _);
                Assert.IsFalse((nm + hint + b1 + b2).Contains("减负"), $"FeatureId.{fid} 玩家可见文案不得含'减负'");
            }
            foreach (GuideTopic gt in Enum.GetValues(typeof(GuideTopic)))
            {
                GameSession.GetGuideOnboardingInfo(gt, out string h, out string p, out string a, out string d);
                Assert.IsFalse((h + p + a + d).Contains("减负"), $"GuideTopic.{gt} 玩家可见文案不得含'减负'");
            }
            foreach (AutoModuleId am in Enum.GetValues(typeof(AutoModuleId)))
            {
                session.IsAutoModuleUnlocked(am, out string uHint);
                Assert.IsFalse((uHint ?? "").Contains("减负"), $"AutoModuleId.{am} 解锁提示不得含'减负'");
            }
        }

        [Test]
        public void SpiritCabinet_UnlockAutoGiftsStarterSpirit_AutoEquipsAndRunsFullLoop()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 7071);

            // 1. 开局未解锁剑灵阁：无剑灵、未赠礼
            Assert.IsFalse(session.IsFeatureUnlocked(FeatureId.SpiritCabinet));
            Assert.IsFalse(session.Profile.StarterSpiritGifted);
            Assert.AreEqual(0, session.Profile.OwnedSpiritIds.Count);
            Assert.AreEqual(-1, session.Profile.EquippedSpiritIds[0]);

            int powerBefore = session.Battle.Stats.TotalPower;
            int ticketsBefore = session.GetCurrency(CurrencyType.SummonTicket);

            // 2. 解锁剑灵阁（主线 14 / 通关第 4 关）：立刻赠送首发剑灵【青霜剑灵】自动主战出战 + 附赠 3 张唤灵符！
            session.UnlockFeature(FeatureId.SpiritCabinet);
            Assert.IsTrue(session.Profile.StarterSpiritGifted, "解锁剑灵阁后应立即标记首发赠礼已发放");
            Assert.AreEqual(1, session.Profile.OwnedSpiritIds.Count, "应立刻拥有首发剑灵");
            Assert.AreEqual(GameSession.StarterSpiritId, session.Profile.OwnedSpiritIds[0], "首发剑灵应为【青霜剑灵】");
            Assert.AreEqual(GameSession.StarterSpiritId, session.Profile.EquippedSpiritIds[0], "首发剑灵应自动上阵主战位");
            Assert.AreEqual(GameSession.StarterSpiritId, session.Battle.ActiveSpiritIds[0], "首发剑灵应立即同步至局内战斗引擎");
            Assert.AreEqual(ticketsBefore + GameSession.StarterSpiritBonusTickets, session.GetCurrency(CurrencyType.SummonTicket), "应附赠 3 张唤灵符供立即体验抽卡");
            Assert.Greater(session.Battle.Stats.TotalPower, powerBefore, "首发剑灵出战后战力应立即可感知上涨");

            // 3. 幂等校验：重复调用 GrantStarterSpiritGiftIfEligible 或 SyncStageMilestoneUnlocks 绝不重复发放！
            int ticketsAfterGift = session.GetCurrency(CurrencyType.SummonTicket);
            Assert.IsFalse(session.GrantStarterSpiritGiftIfEligible());
            session.SyncStageMilestoneUnlocks(false);
            Assert.AreEqual(ticketsAfterGift, session.GetCurrency(CurrencyType.SummonTicket), "首发赠礼必须严格幂等防重发");

            // 4. 局内实机战斗立刻触发首发剑灵伴飞协同助战事件（主流程跑通！）
            bool sawStarterAssist = false;
            for (int step = 0; step < 120; step++)
            {
                session.Tick(0.1f);
                for (int i = 0; i < session.Battle.Events.Count; i++)
                {
                    var ev = session.Battle.Events[i];
                    if (ev.Type == BattleEventType.SpiritAssist && ev.IntParam == GameSession.StarterSpiritId)
                        sawStarterAssist = true;
                }
                if (sawStarterAssist) break;
            }
            Assert.IsTrue(sawStarterAssist, "获赠【青霜剑灵】后局内战斗应自动触发剑灵协同施法");

            // 5. 直接消耗赠送的 3 张唤灵符连续完成 3 次免费唤灵并升级首发剑灵！
            for (int pull = 0; pull < 3; pull++)
            {
                Assert.IsTrue(session.TrySummonSpirit(false, out var res), $"第 {pull + 1} 次免费唤灵应成功");
                Assert.AreEqual(1, res.Count);
            }
            session.AddCurrency(CurrencyType.Gold, 500);
            session.AddCurrency(CurrencyType.ArcaneDust, 200);
            int pBeforeLv = session.Battle.Stats.TotalPower;
            Assert.IsTrue(session.TryLevelUpSpirit(GameSession.StarterSpiritId));
            Assert.AreEqual(2, session.GetSpiritLevel(GameSession.StarterSpiritId));
            Assert.Greater(session.Battle.Stats.TotalPower, pBeforeLv);

            // 6. 云端冲突合并保留 StarterSpiritGifted；GM 一键清档完整重置！
            var freshCloud = SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8);
            var merged = SaveData.MergeConflict(session.ExportSave(), freshCloud);
            Assert.IsTrue(merged.StarterSpiritGifted, "云端合并必须单调保留 StarterSpiritGifted");

            Assert.IsTrue(GmCommandService.ResetFreshSave(session, _ => true, () => { }).Ok);
            Assert.IsFalse(session.Profile.StarterSpiritGifted, "GM 一键清档后首发剑灵赠礼标志必须归零");
            Assert.AreEqual(0, session.Profile.OwnedSpiritIds.Count, "GM 清档后剑灵列表必须清空");
        }

        [Test]
        public void WorldTree_EarlyCd_And_SpeedupCommercialization_Rhythm()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 6060);

            // 1. Lv.1→2 瞬时升阶（80 红晶，顺滑衔接新手主线 4），杜绝卡新手
            Assert.AreEqual(0, MetaConfig.GetForgeUpgradeDurationSec(1));
            Assert.AreEqual(80, MetaConfig.GetForgeUpgradeCost(1));
            session.AddCurrency(CurrencyType.ArcaneDust, 80);
            Assert.IsTrue(session.TryUpgradeForge());
            Assert.AreEqual(2, session.Profile.ForgeLevel);
            Assert.AreEqual(0L, session.GetForgeCountdownLeftSec());

            // 2. Lv.2→3 立刻引入真实升阶冷却（90s）与更稳健的红晶门槛（420），根治开局连点秒冲 4 级！
            Assert.GreaterOrEqual(MetaConfig.GetForgeUpgradeDurationSec(2), 60);
            Assert.GreaterOrEqual(MetaConfig.GetForgeUpgradeCost(2), 400);
            session.AddCurrency(CurrencyType.ArcaneDust, MetaConfig.GetForgeUpgradeCost(2));
            Assert.IsTrue(session.TryUpgradeForge());
            Assert.AreEqual(2, session.Profile.ForgeLevel, "升阶冷却期间等级不得提前秒涨");
            Assert.Greater(session.GetForgeCountdownLeftSec(), 0L, "Lv.2→3 必须进入真实升级倒计时");

            // 使用 1 张加速符（-15m）瞬间完成 90s 冷却升至 Lv.3！
            session.AddCurrency(CurrencyType.SpeedupTicket, 2);
            int ticketsBefore = session.GetCurrency(CurrencyType.SpeedupTicket);
            Assert.IsTrue(session.TrySpeedupForge(true, MetaConfig.SpeedupTicketReduceSec));
            Assert.AreEqual(3, session.Profile.ForgeLevel);
            Assert.AreEqual(0L, session.GetForgeCountdownLeftSec());
            Assert.AreEqual(ticketsBefore - 1, session.GetCurrency(CurrencyType.SpeedupTicket));

            // 3. Lv.3→4 冷却（300s）支持游戏内免费产出灵玉直完（全 IAA 无内购）
            session.AddCurrency(CurrencyType.ArcaneDust, MetaConfig.GetForgeUpgradeCost(3));
            session.AddCurrency(CurrencyType.Jade, 200);
            Assert.IsTrue(session.TryUpgradeForge());
            Assert.AreEqual(300L, session.GetForgeCountdownLeftSec());
            Assert.IsTrue(session.TrySpeedupForgeWithJade());
            Assert.AreEqual(4, session.Profile.ForgeLevel);
            Assert.AreEqual(0L, session.GetForgeCountdownLeftSec());
        }

        [Test]
        public void EnhanceRedDot_TutorialImmediate_Then_BatchRhythmAndDismissCooldown()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 7070);
            session.UnlockFeature(FeatureId.MartialHall, false);
            session.Profile.DailyFreeEngravingLeft = 0;
            session.Profile.Currencies[(int)CurrencyType.TalentScroll] = 0;
            AllocateAllBlessings(session);

            // 1. 完成新手 2 次强化并越过 Quest 8，进入持续挂机刷怪节奏期（Lv0→1 = 120 铜钱）
            session.Profile.CurrentQuestIndex = 10;
            session.AddCurrency(CurrencyType.Gold, 250);
            Assert.AreEqual(2, session.TryOneKeyEnhanceSlots(2));
            Assert.GreaterOrEqual(session.Profile.TotalEnhances, 2);

            // 清空残余铜钱后仅补足 2 步铜钱（250 = 120×2）：内部单槽仍可手动点，但外层强化红点保持静默不轰炸！
            session.Battle.AddCurrencies(-session.Battle.Gold, 0);
            session.Profile.Currencies[(int)CurrencyType.Gold] = 0;
            session.AddCurrency(CurrencyType.Gold, 250);
            session.Tick(0.05f);
            Assert.GreaterOrEqual(session.GetRecommendedEnhanceSlot(), 0, "内部单槽仍可手动强化");
            Assert.AreEqual(2, session.GetAffordableEnhanceSteps(8));
            Assert.IsFalse(session.GetMartialTabRedDots()[4], "非新手期仅够 1~2 步强化时，强化红点必须克制熄灭，拒绝高频轰炸！");

            // 2. 攒够 3 步成组强化铜钱（+120 = 370，够 120×3=360）：强化红点立即亮起，带给玩家有重量感的成组强化节奏！
            session.AddCurrency(CurrencyType.Gold, 120);
            session.Tick(0.05f);
            Assert.GreaterOrEqual(session.GetAffordableEnhanceSteps(8), 3);
            Assert.IsTrue(session.GetMartialTabRedDots()[4], "攒足 >=3 步批量强化时，强化红点应亮起提醒");

            // 3. 玩家离开武学殿进入 45s 静默冷却窗：3 步暂不重复扰民；46s 后自然恢复提醒！
            session.MarkMartialVisited();
            Assert.IsFalse(session.GetMartialTabRedDots()[4], "刚离开武学殿 45 秒静默期内不得立即重复弹窗亮红点");
            clock.AdvanceSeconds(46);
            session.Tick(0.05f);
            Assert.IsTrue(session.GetMartialTabRedDots()[4], "45 秒静默窗结束后若仍攒足批量强化，应重新亮起红点");
        }

        [Test]
        public void GoldEconomy_ControlledEarlyPace_CurrencyIsolation_And_OneKeyPreviewCap()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 8080);

            // 1. 货币职责绝对隔离：分解装备只产红晶，绝不双发铜钱导致强化通胀！
            session.Battle.AddCurrencies(-session.Battle.Gold, 0);
            session.Profile.Currencies[(int)CurrencyType.Gold] = 0;
            int dustBefore = session.GetCurrency(CurrencyType.ArcaneDust);
            var dummy = new EquipItem { Slot = EquipSlot.Weapon, Rarity = Rarity.Rare, Level = 5, Attack = 30 };
            session.Battle.SalvageItem(dummy);
            Assert.AreEqual(0, session.GetCurrency(CurrencyType.Gold), "分解装备必须严格只产红晶（给世界之树），绝不得双发铜钱！");
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dustBefore, "分解装备必须正常产出红晶");

            // 2. 槽位强化梯度陡峭健康：Lv0→1 = 120, Lv4→5 >= 900, Lv10→11 >= 3500（杜绝前期铜钱泛滥秒冲 +15 级！）
            Assert.AreEqual(120, MetaConfig.GetSlotEnhanceGoldCost(0));
            Assert.GreaterOrEqual(MetaConfig.GetSlotEnhanceGoldCost(4), 900);
            Assert.GreaterOrEqual(MetaConfig.GetSlotEnhanceGoldCost(10), 3500);
            Assert.GreaterOrEqual(MetaConfig.GetSlotEnhanceGoldCost(20), 20000);

            // 3. 一键强化步数预览与单次上限（<=5 级）精确一致：即使塞入海量铜钱，单次点击也受控升 5 级，不失控狂跳！
            session.AddCurrency(CurrencyType.Gold, 50000);
            session.AddCurrency(CurrencyType.EnhanceStone, 200);
            session.GetOneKeyEnhancePreview(5, out int previewSteps, out int previewGold, out int previewStones);
            Assert.AreEqual(5, previewSteps, "资源充足时一键强化单次应精确受控在 5 级上限");
            Assert.AreEqual(600, previewGold, "5 个 0 级槽位总消耗应精确为 120 × 5 = 600 铜钱");
            Assert.AreEqual(0, previewStones);

            int goldBefore = session.GetCurrency(CurrencyType.Gold);
            int actualSteps = session.TryOneKeyEnhanceSlots();
            Assert.AreEqual(previewSteps, actualSteps, "TryOneKeyEnhanceSlots 实际升阶步数必须与 GetOneKeyEnhancePreview 100% 一致");
            Assert.AreEqual(goldBefore - previewGold, session.GetCurrency(CurrencyType.Gold), "实际扣除铜钱必须与预览值精确相等");

            // 4. 自然前 3 分钟（180s）打怪+主线积累的铜钱：足够完成 Quest 8（2~6 次强化），绝不会出现开局瞬间爆升 15+ 级！
            var fresh = new GameSession(null, new ManualSimClock(1760000000L), 9090);
            for (int step = 1; step <= 1800; step++)
            {
                if (step % 10 == 0) clock.AdvanceSeconds(1);
                ResolvePendingLoot(fresh);
                while (fresh.CanClaimCurrentQuest()) fresh.ClaimCurrentQuest();
                fresh.Tick(0.1f);
            }
            int affordable3Min = fresh.GetAffordableEnhanceSteps(20);
            Assert.GreaterOrEqual(affordable3Min, 2, $"自然游玩 3 分钟铜钱 ({fresh.GetCurrency(CurrencyType.Gold)}) 应至少够 2 级强化以推进主线");
            Assert.LessOrEqual(affordable3Min, 8, $"自然游玩 3 分钟可强化 {affordable3Min} 级（铜钱 {fresh.GetCurrency(CurrencyType.Gold)}）过高，存在铜钱通胀失控！");
        }

        [Test]
        public void SkillAutoRotation_AllFiveSkillsFireWithoutStarvation_Pause_And_AutoSoulBoost()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 9191);
            session.UnlockAllFeaturesForInspect();
            session.Battle.DebugEquipFullSet(3);
            session.Battle.RecalcStats(true);

            // 1. 全部 5 大主动技能在自动战斗下必须独立冷却均衡轮换，绝不得出现“只有护盾自动、其它技能饿死不放”！
            var castCounts = new int[5];
            session.Battle.DebugStartBossStageForInspect(3, 0, 1.5f);
            session.Battle.Enemies[0].MaxHp = session.Battle.Enemies[0].Hp = 9999999;
            session.Battle.Enemies[0].Attack = Math.Max(8, session.Battle.Stats.MaxHp / 40);
            for (int step = 0; step < 300; step++) // 30s 实机战斗
            {
                session.Tick(0.1f);
                for (int i = 0; i < session.Battle.Events.Count; i++)
                {
                    var ev = session.Battle.Events[i];
                    if (ev.Type == BattleEventType.HeroSkill && ev.IntParam >= 0 && ev.IntParam < 5)
                        castCounts[ev.IntParam]++;
                }
            }
            for (int sk = 0; sk < 5; sk++)
                Assert.GreaterOrEqual(castCounts[sk], 1, $"自动技能开启时，技能 {sk} ({session.Battle.Skills[sk].Name}) 30 秒内至少应自动释放 1 次，严禁被低费技能或护盾饿死！");

            // 2. 关闭 AutoCastSkills 后，所有技能严禁自动释放（仅允许玩家手动点放）
            session.ApplyAutoSettings(s => s.AutoCastSkills = false);
            for (int sk = 0; sk < 5; sk++) session.Battle.Skills[sk].CooldownLeft = 0f;
            int manualWindowCasts = 0;
            for (int step = 0; step < 60; step++)
            {
                session.Tick(0.1f);
                for (int i = 0; i < session.Battle.Events.Count; i++)
                    if (session.Battle.Events[i].Type == BattleEventType.HeroSkill) manualWindowCasts++;
            }
            Assert.AreEqual(0, manualWindowCasts, "关闭自动技能开关后不得私自自动释放任何技能");
            Assert.IsTrue(session.Battle.TryCastSkill(SkillId.Whirlwind, true), "关闭自动技能时玩家手点技能应可正常释放");

            // 3. 暂停战斗必须彻底冻结战斗计时、Boss 倒计时与技能冷却，继续后立即恢复
            float timerBeforePause = session.Battle.BossTimerLeft;
            session.SetBattlePaused(true);
            Assert.IsTrue(session.IsBattlePaused);
            for (int step = 0; step < 30; step++) session.Tick(0.1f);
            Assert.AreEqual(timerBeforePause, session.Battle.BossTimerLeft, 0.0001f, "战斗暂停期间 Boss 倒计时必须严格冻结");
            Assert.IsFalse(session.Battle.TryCastSkill(SkillId.HeavySlash, true), "暂停期间不得释放技能");
            session.SetBattlePaused(false);
            session.Tick(0.1f);
            Assert.Less(session.Battle.BossTimerLeft, timerBeforePause, "恢复战斗后倒计时应立即恢复推进");

            // 4. 开启 AutoSoulBoost（AutoCraftFurnace）若倍数仍为 1×，必须自动提至 2× 确保立即生效！
            session.ApplyAutoSettings(s => { s.AutoCraftFurnace = false; s.SoulCrystalMultiplier = 1; });
            session.ApplyAutoSettings(s => s.AutoCraftFurnace = true);
            Assert.GreaterOrEqual(session.Profile.AutoSettings.SoulCrystalMultiplier, 2, "开启自动多倍魂晶开关后应自动升至 ≥2 倍立即可感知生效");
            Assert.GreaterOrEqual(session.Battle.SoulDropMultiplier, 2);
        }

        [Test]
        public void EnemyVisibility_NoOffscreenSilentKill_KnockbackClamped_And_GuideWipeReset()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 9292);
            session.UnlockAllFeaturesForInspect();

            // 1. 仍在屏幕右侧之外（X > MaxVisibleCombatX）的怪物绝不得被任何 AoE 技能隔空击杀或打掉血！
            session.Battle.Enemies.Clear();
            var nearEnemy = session.Battle.DebugSpawnEnemyForStudy(EnemyArchetype.Goblin, BattleSim.HeroX + 1.2f);
            nearEnemy.MaxHp = nearEnemy.Hp = 999999;
            var offscreenEnemy = new EnemyUnit
            {
                Id = 9999,
                Type = EnemyArchetype.Archer,
                Name = "屏外弓手",
                MaxHp = 100,
                Hp = 100,
                Attack = 10,
                MoveSpeed = 0f,
                AttackRange = 2.6f,
                AttackInterval = 2f,
                X = BattleSim.MaxVisibleCombatX + 0.85f
            };
            session.Battle.Enemies.Add(offscreenEnemy);

            // 连续释放全屏大招（万剑归宗 + 崩山裂地）：屏内怪受击，但屏外未露面怪必须满血存活！
            session.Battle.TryCastSkill(SkillId.SwordRain, true);
            session.Battle.TryCastSkill(SkillId.EarthCleave, true);
            for (int step = 0; step < 12; step++) session.Tick(0.1f);
            Assert.IsFalse(offscreenEnemy.Dead, "尚未走入可见屏幕的怪物严禁被隔空打死消失！");
            Assert.AreEqual(100, offscreenEnemy.Hp, "屏外未露面怪物不得在玩家看不到时凭空掉血");
            Assert.LessOrEqual(nearEnemy.X, BattleSim.MaxKnockbackX + 0.01f, "受击击退严禁将怪物推出屏幕右侧边界");

            // 2. 首次入场自然迎新气泡位掩码：标记已读后不再重复弹；GM 全量清档后必须彻底归零重走新手体验！
            Assert.IsFalse(session.HasSeenGuide(GuideTopic.MartialEnhance));
            session.MarkGuideSeen(GuideTopic.MartialEnhance);
            session.MarkGuideSeen(GuideTopic.WorldTree);
            Assert.IsTrue(session.HasSeenGuide(GuideTopic.MartialEnhance));

            bool localCleared = false;
            SaveData freshCaptured = null;
            var res = GmCommandService.ResetFreshSave(session, _ => true, () => localCleared = true, f => freshCaptured = f);
            Assert.IsTrue(res.Ok);
            Assert.IsTrue(localCleared);
            Assert.IsNotNull(freshCaptured);
            Assert.AreEqual(0, session.Profile.SeenGuidesMask, "GM 全量清档必须同步清空全部首次迎新引导位掩码");
            Assert.AreEqual(1, session.Battle.StageIndex, "GM 全量清档必须回到第 1 关");
            Assert.AreEqual(0, session.Profile.UnlockedFeatureMask, "GM 全量清档必须归零功能解锁状态");
        }

        [Test]
        public void WipeThenPickupEquip_ZeroOldDataResurrection_And_SwordRainWaitsForImpact()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 9393);
            session.UnlockAllFeaturesForInspect();
            session.Battle.DebugEquipFullSet(4);
            session.AddCurrency(CurrencyType.Gold, 199000);
            session.AddCurrency(CurrencyType.ArcaneDust, 18000);
            session.Battle.RecalcStats(true);

            // 1. 触发全量清档后，内存中的旧装备、旧铜钱、旧护盾、旧怒气与旧技能冷却必须 100% 清零
            var wipeRes = GmCommandService.ResetFreshSave(session, _ => true, () => { });
            Assert.IsTrue(wipeRes.Ok);
            Assert.AreEqual(100, session.GetCurrency(CurrencyType.Gold), "清档后铜钱必须回到初始 100，严禁残留旧铜钱");
            Assert.AreEqual(100, session.Battle.Gold, "BattleSim.Gold 也必须同步归位为 100");
            Assert.AreEqual(1, session.Battle.EquippedSlotCount, "清档后全身仅保留 1 把初始武器");
            Assert.AreEqual(0, session.Battle.HeroShield);
            Assert.AreEqual(0f, session.Battle.HeroRage, 0.001f);

            // 2. 清档后拿起第 1 件新装备并推进战斗同步存盘：全身装备只能是 2 件、铜钱绝不得反弹回 199,000！
            var newChest = session.Battle.CreatePresetItem(EquipSlot.Chest, Rarity.Uncommon, 2, 1);
            session.Battle.EquipDirect(newChest);
            session.Tick(0.1f);
            var exported = session.ExportSave();
            Assert.AreEqual(2, session.Battle.EquippedSlotCount, "清档后穿 1 件新装，内存中必须严格只有 2 件装备（初始剑+新甲），绝不突然多出旧装");
            Assert.Less(exported.Currencies[(int)CurrencyType.Gold], 500, "清档拿装后铜钱绝不得回弹成旧铜钱");

            // 3. 万剑归宗「所见即所打」时序校验：刚播剑阵发射帧(0.10s)飞剑尚未落地，走路怪不得提前瞬间暴毙；0.22s 飞剑贯地后才真实命中！
            var combat = new GameSession(null, clock, 9494);
            combat.UnlockAllFeaturesForInspect();
            combat.Battle.AutoCastSkills = false;
            combat.Battle.Enemies.Clear();
            var walker = combat.Battle.DebugSpawnEnemyForStudy(EnemyArchetype.Goblin, BattleSim.HeroX + 3.20f);
            walker.MaxHp = walker.Hp = 50000;
            walker.MoveSpeed = 0f;

            Assert.IsTrue(combat.Battle.TryCastSkill(SkillId.SwordRain, true));
            // 推进 0.12s（恰好触发第一波 SwordRainStrike，飞剑刚在天幕出现尚未落到地面）
            combat.Tick(0.06f);
            combat.Tick(0.06f);
            Assert.AreEqual(50000, walker.Hp, "飞剑刚从天幕出发尚未触地时，走路中的怪物不得提前掉血或消失！");

            // 再推进 0.32s（分步避开单帧 0.1s 夹紧，飞剑 0.22s 真正贯地命中）
            for (int st = 0; st < 4; st++) combat.Tick(0.08f);
            Assert.Less(walker.Hp, 50000, "飞剑真实贯地后，屏内可见怪物必须正常结算受击伤害");
        }

        [Test]
        public void OpeningHookPacing_And_WorldTreeLv2To3Countdown_NeverResets()
        {
            // 1. 验证前期钩子节奏加快 + 掉率略升 + 3 阶段递减规律完整保留
            SimBalance.GetLootPacingParams(1, 2, out float cdHook, out float chHook, out _, out _, out float gapHook, out _);
            SimBalance.GetLootPacingParams(1, 6, out float cdEarlyFull, out float chEarlyFull, out _, out _, out float gapEarlyFull, out _);
            SimBalance.GetLootPacingParams(5, 8, out float cdMid, out float chMid, out _, out _, out float gapMid, out _);
            SimBalance.GetLootPacingParams(12, 10, out float cdLate, out float chLate, out _, out _, out float gapLate, out _);

            Assert.LessOrEqual(cdHook, 12.0f, "开局首套钩子期掉落冷却应 <= 12s，确保玩家快速凑齐首套可视神装");
            Assert.GreaterOrEqual(chHook, 0.28f, "开局首套钩子期掉率应明显提升 (>= 28%)");
            Assert.Less(cdHook, cdEarlyFull, "凑齐首套 6 件后冷却应平滑拉长");
            Assert.Less(cdEarlyFull, cdMid, "中期冷却应慢于前期");
            Assert.Less(cdMid, cdLate, "后期冷却应更慢于中期");
            Assert.Greater(chHook, chMid);
            Assert.Greater(chMid, chLate);
            Assert.Less(gapHook, gapMid);
            Assert.Less(gapMid, gapLate);

            // 2. 验证世界之树 2→3 级升级倒计时（90s）在持续战斗与导出存档期间严格单调递减，绝不中途重置回 0！
            var clock = new ManualSimClock(1796500000L);
            var session = new GameSession(null, clock, 4455);
            session.AddCurrency(CurrencyType.ArcaneDust, 1200);
            Assert.AreEqual(1, session.Profile.ForgeLevel);

            // Lv.1→2 瞬时完成
            Assert.IsTrue(session.TryUpgradeForge());
            Assert.AreEqual(2, session.Profile.ForgeLevel);
            Assert.AreEqual(0, session.GetForgeCountdownLeftSec());

            // Lv.2→3 启动 90s 倒计时
            Assert.IsTrue(session.TryUpgradeForge());
            Assert.AreEqual(2, session.Profile.ForgeLevel, "Lv.2→3 应进入倒计时态而非瞬间跳过");
            Assert.AreEqual(90, session.GetForgeCountdownLeftSec(), "Lv.2→3 初始倒计时应为 90 秒");
            long finishUtc = session.Profile.ForgeUpgradeFinishUtcSec;
            Assert.Greater(finishUtc, clock.UtcNowSeconds);

            // 模拟中途持续挂机战斗 60 秒并反复 ExportSave，验证倒计时严守 finishUtc 永不重置
            for (int sec = 1; sec <= 60; sec++)
            {
                clock.AdvanceSeconds(1);
                session.Tick(0.1f);
                var snap = session.ExportSave();
                Assert.AreEqual(2, snap.ForgeLevel, $"第 {sec} 秒未到 90s 不得提前变级");
                Assert.AreEqual(finishUtc, snap.ForgeUpgradeFinishUtcSec, $"第 {sec} 秒世界之树倒计时绝不得被中途重置清零！");
                Assert.AreEqual(90 - sec, session.GetForgeCountdownLeftSec());
            }

            // 再推进 30 秒达到 90s 完工 -> 自动晋升 3 级并清零倒计时
            clock.AdvanceSeconds(30);
            session.Tick(0.1f);
            Assert.AreEqual(3, session.Profile.ForgeLevel, "倒计时结束后必须准时晋升至 3 级");
            Assert.AreEqual(3, session.Battle.ForgeLevel, "BattleSim 炉阶必须同步至 3 级");
            Assert.AreEqual(0, session.Profile.ForgeUpgradeFinishUtcSec);
        }

        [Test]
        public void Stage2BossChallenge_StaysAlive_And_RuneRedDotsStayRestrained()
        {
            var clock = new ManualSimClock(1796510000L);
            var session = new GameSession(null, clock, 9191);
            session.Battle.GmJumpToStage(2);
            session.Profile.CurrentQuestIndex = 10; // 第 2 关玄甲石魔将主线

            // 模拟切首领前处于旋风/暂停态，点击挑战后必须立刻恢复激战并稳稳保留玄甲石魔将
            session.Battle.IsPaused = true;
            session.Battle.TriggerBossFight();
            Assert.IsFalse(session.Battle.IsPaused, "点击挑战首领后应自动解除暂停");
            Assert.AreEqual(BattlePhase.BossIntro, session.Battle.Phase);
            Assert.AreEqual(1, session.Battle.Enemies.Count);
            Assert.IsTrue(session.Battle.Enemies[0].IsBoss);
            StringAssert.Contains("玄甲石魔将", session.Battle.Enemies[0].Name);

            // 推进 1.5 秒进入 BossFight，确认第 2 关首领稳稳在场且不会无故消失
            for (int i = 0; i < 15; i++) session.Tick(0.1f);
            Assert.AreEqual(BattlePhase.BossFight, session.Battle.Phase);
            Assert.AreEqual(1, session.Battle.Enemies.Count);
            Assert.IsFalse(session.Battle.Enemies[0].Dead, "第 2 关玄甲石魔将不应出场即消失");

            // 符文页红点克制断言：未解锁技能不得亮升级红点，且点进符文页后 60 秒内残卷软红点熄灭、专属碎片红点保留
            var fresh = new GameSession(null, clock, 9192);
            fresh.AddCurrency(CurrencyType.TalentScroll, 3);
            Assert.IsTrue(fresh.CanUpgradeSkillOnly(SkillId.HeavySlash), "已解锁的 1 技可升级");
            Assert.IsFalse(fresh.CanUpgradeSkillOnly(SkillId.Whirlwind), "未解锁的 2 技严禁亮升级红点");
            Assert.IsFalse(fresh.CanUpgradeSkillOnly(SkillId.SwordRain), "未解锁的 5 技严禁亮升级红点");

            fresh.MarkRuneTabVisited();
            Assert.AreEqual(-1, fresh.GetRecommendedSkillUpgradeDotIndex(), "查看符文页后 60 秒内应熄灭残卷软红点，避免老是有红点骚扰");
            Assert.IsFalse(fresh.GetMartialTabRedDots()[1], "无专属符文碎片时，刚看过符文页的 tab 红点应立即熄灭");

            // 若获得该技专属符文碎片且足够升级，专属红点精准提示
            fresh.Profile.RuneShards[0] = fresh.GetRuneUpgradeNeed(1);
            Assert.IsTrue(fresh.HasDedicatedRuneShardUpgrade(SkillId.HeavySlash, 0));
            Assert.IsTrue(fresh.GetMartialTabRedDots()[1], "拥有专属符文碎片足够升级时应精准亮起红点");
        }

        static void ResolvePendingLoot(GameSession session)
        {
            int guard = 0;
            while (session.Battle.ActiveModalLoot != null && guard++ < 12)
            {
                var it = session.Battle.ActiveModalLoot;
                var cur = session.Battle.Equipped[(int)it.Slot];
                if (cur == null || session.Battle.PreviewEquipPowerDelta(it) > 0)
                    session.Battle.ConfirmEquipActive();
                else
                    session.Battle.ConfirmSalvageActive();
            }
        }

        static void AllocateAllBlessings(GameSession session)
        {
            int free = session.GetFreeBlessingPoints();
            if (free <= 0) return;
            var deltas = new int[8];
            int[] prio = { 0, 3, 4, 2, 7, 5, 6, 1 };
            for (int k = 0; free > 0; k = (k + 1) % prio.Length)
            {
                deltas[prio[k]]++;
                free--;
            }
            session.TryApplyBlessingAllocation(deltas);
        }

        static void RunDailyRoutine(GameSession session, ref int adsLeft, bool wantSpeed)
        {
            if (session.IsFeatureUnlocked(FeatureId.SectHall))
                session.TryClaimDailySignIn();

            if (session.IsFeatureUnlocked(FeatureId.Shop))
            {
                session.TryClaimDailyFreeGift(0); // 每日免费灵玉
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

            if (session.IsFeatureUnlocked(FeatureId.Guild))
            {
                session.TryGuildDonate(0, out _);
                session.TryGuildDonate(1, out _);
                while (session.Profile.DailyGuildBossLeft > 0)
                    session.TryChallengeGuildBoss(out _, out _, out _);
                for (int t = 0; t < 4; t++) session.TryUpgradeGuildTech(t);
                session.TryBuyGuildShopOffer(0);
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

        static void ClaimAllMilestonesAndCultivate(GameSession session)
        {
            for (int a = 0; a < SkillAndTalentConfig.Achievements.Length; a++)
                session.TryClaimAchievement(a);
            for (int g = 0; g < SkillAndTalentConfig.SevenDayTasks.Length; g++)
                session.TryClaimSevenDay(g);
            for (int m = 0; m < GameSession.MilestonePacks.Length; m++)
                session.TryClaimMilestonePack(m);

            for (int i = 0; i < session.Profile.OwnedSpiritIds.Count; i++)
            {
                int sid = session.Profile.OwnedSpiritIds[i];
                session.TryStarUpSpirit(sid);
                session.TryLevelUpSpirit(sid);
            }
        }

        static int CountBits(int mask)
        {
            int c = 0;
            while (mask != 0) { c += mask & 1; mask >>= 1; }
            return c;
        }
    }
}
