using System;
using System.Collections.Generic;
using NUnit.Framework;
using ShadowForge.Sim;

namespace ShadowForge.Tests
{
    /// <summary>
    /// 系统解耦、跨系统联动与长线可扩展框架回归门禁（ArchitectureFrameworkTests）：
    /// 1. FeatureRegistry 单一真源 100% 覆盖全部 FeatureId，杜绝锁标/提示/红点/解锁规则多处漂移；
    /// 2. QuestGoalRegistry 100% 覆盖全部 QuestGoalType，新增任务枚举绝不可能漏配进度读取器；
    /// 3. StatAggregator 可插拔 IStatContributor 管线 + 零侵入扩展第 11 套养成系统 + 实时战力构成消融表验证；
    /// 4. CommitMutation + SessionEventBus 原子级跨系统联动与强类型事件广播验证；
    /// 5. SaveMigrator 版本迁移、JsonUtility 友好扩展包双端合档、DailyResetService 自定义重置器与 LiveOps 远程功能热熔断验证。
    /// </summary>
    public sealed class ArchitectureFrameworkTests
    {
        sealed class MockArtifactContributor : IStatContributor
        {
            public string Id => "test_artifact";
            public string DisplayName => "测试法宝扩展系统";

            public void Apply(ref StatBuildContext ctx)
            {
                int lv = ctx.Profile.GetExtInt("test_artifact_lv", 0);
                if (lv <= 0) return;
                ctx.Stats.Attack += lv * 180;
                ctx.Stats.MaxHp += lv * 1200;
                ctx.AddSharedAllPct(Math.Min(0.20f, lv * 0.02f));
            }
        }

        [Test]
        public void FeatureRegistry_CompleteZeroDrift_AllFeaturesRegisteredWithValidMetadata()
        {
            var seenIds = new HashSet<FeatureId>();
            var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var d in FeatureRegistry.All)
            {
                Assert.IsTrue(seenIds.Add(d.Id), $"FeatureId {d.Id} 在 FeatureRegistry 中重复注册");
                Assert.IsFalse(string.IsNullOrEmpty(d.Key), $"FeatureId {d.Id} Key 不能为空");
                Assert.IsTrue(seenKeys.Add(d.Key), $"FeatureKey {d.Key} 重复");
                Assert.IsFalse(string.IsNullOrEmpty(d.Name));
                Assert.IsFalse(string.IsNullOrEmpty(d.ShortLockTag));
                Assert.LessOrEqual(d.ShortLockTag.Length, 5, $"{d.Id} 锁标【{d.ShortLockTag}】超过 5 字会在 HUD 裁切");
                Assert.IsFalse(string.IsNullOrEmpty(d.UnlockHint));
                Assert.IsFalse(string.IsNullOrEmpty(d.IconKey));
                Assert.IsFalse(string.IsNullOrEmpty(d.Bullet1));
                Assert.IsFalse(string.IsNullOrEmpty(d.Bullet2));
                Assert.GreaterOrEqual(d.TargetDrawerId, 1);
                Assert.LessOrEqual(d.TargetDrawerId, 10);
                Assert.IsNotNull(d.UnlockCondition, $"{d.Id} 必须声明 UnlockCondition");
                Assert.IsNotNull(d.RedDotEvaluator, $"{d.Id} 必须声明 RedDotEvaluator");
            }

            Assert.IsFalse(seenIds.Contains(FeatureId.Guild), "纯单机假仙盟已彻底移除，FeatureRegistry 不得再注册 FeatureId.Guild");
            foreach (FeatureId f in Enum.GetValues(typeof(FeatureId)))
            {
                if (f == FeatureId.Guild) continue;
                Assert.IsTrue(seenIds.Contains(f), $"枚举 FeatureId.{f} 尚未注册到 FeatureRegistry");
                var d = FeatureRegistry.Get(f);
                GameSession.GetFeatureDetailInfo(f, out string nm, out string hint, out string ic,
                    out string b1, out string b2, out int drawerId);
                Assert.AreEqual(d.Name, nm);
                Assert.AreEqual(d.UnlockHint, hint);
                Assert.AreEqual(d.IconKey, ic);
                Assert.AreEqual(d.Bullet1, b1);
                Assert.AreEqual(d.Bullet2, b2);
                Assert.AreEqual(d.TargetDrawerId, drawerId);
            }
        }

        [Test]
        public void QuestGoalRegistry_CoversEveryQuestGoalType_ZeroUnregisteredEnum()
        {
            foreach (QuestGoalType goal in Enum.GetValues(typeof(QuestGoalType)))
            {
                Assert.IsTrue(QuestGoalRegistry.HasHandler(goal),
                    $"QuestGoalType.{goal} 尚未注册到 QuestGoalRegistry，请补齐进度读取器与路由定义");
            }
        }

        [Test]
        public void StatAggregator_ModularContributors_LiveCustomSystemExtension_And_PowerBreakdown()
        {
            // 1. 内置 11 大贡献器 ID 唯一且完备（已彻底移除假仙盟 GuildTechStatContributor，新增独立灵翼神兵阁 WingAndCosmeticStatContributor！）
            Assert.AreEqual(11, StatAggregator.BuiltIns.Count);
            var ids = new HashSet<string>();
            foreach (var c in StatAggregator.BuiltIns)
            {
                Assert.AreNotEqual("guild_tech", c.Id, "假仙盟科技贡献器必须已移除");
                Assert.IsTrue(ids.Add(c.Id), $"重复贡献器 ID: {c.Id}");
            }

            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 20261206);
            session.Profile.SlotEnhanceLevels[0] = 6;
            session.Profile.TalentNodeLevels[0] = 4;
            session.Profile.RealmLevel = 2;
            session.CommitMutation(MutationPresets.CombatGrowth);

            int basePower = session.Battle.Stats.TotalPower;
            var baseBreakdown = session.GetPowerBreakdown();
            Assert.GreaterOrEqual(baseBreakdown.Count, 12); // equip_base + 11 built-ins

            // 2. 仅 1 行注册自定义第 12 套系统（法宝扩展），零改动任何核心类即可自动接入战力/预览/事件/拆解审计！
            int powerEventCalls = 0;
            int lastEventPower = 0;
            session.Events.PowerChanged += (oldP, newP) => { powerEventCalls++; lastEventPower = newP; };

            var mock = new MockArtifactContributor();
            StatAggregator.RegisterCustomContributor(mock);
            try
            {
                session.Profile.SetExtInt("test_artifact_lv", 5, monotonicMax: true);
                session.CommitMutation(MutationPresets.CombatGrowth);

                int boostedPower = session.Battle.Stats.TotalPower;
                Assert.Greater(boostedPower, basePower, "扩展贡献器注册后必须立刻抬升真实战力");
                Assert.AreEqual(boostedPower, lastEventPower, "CommitMutation 必须同步触发 Events.PowerChanged");
                Assert.GreaterOrEqual(powerEventCalls, 1);

                // Preview 快照与实机战力 0 整数误差
                int snapPower = StatAggregator.EvaluateHeroStatsSnapshot(
                    session.Battle.HeroLevel, session.Battle.Equipped, session.Profile).TotalPower;
                Assert.AreEqual(boostedPower, snapPower, "自定义扩展贡献器在 Preview 快照与实机重算间必须 0 误差");

                // 实时战力构成消融表自动包含新注册的扩展系统
                var extBreakdown = session.GetPowerBreakdown();
                bool foundExt = false;
                for (int i = 0; i < extBreakdown.Count; i++)
                {
                    if (extBreakdown[i].Id == "test_artifact")
                    {
                        foundExt = true;
                        Assert.Greater(extBreakdown[i].PowerDelta, 0);
                        Assert.Greater(extBreakdown[i].SharePct, 0f);
                    }
                }
                Assert.IsTrue(foundExt, "EvaluatePowerBreakdown 必须自动纳入扩展贡献器");
            }
            finally
            {
                StatAggregator.UnregisterCustomContributor(mock.Id);
            }

            // 3. 注销后战力干净回退，零状态泄漏
            session.CommitMutation(MutationFlags.Stats);
            Assert.AreEqual(basePower, session.Battle.Stats.TotalPower);
        }

        [Test]
        public void CommitMutation_And_SessionEventBus_CascadeCrossSystemLinkagesAtomically()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(null, clock, 20261206);

            int forgeEvents = 0;
            int unlockSpiritEvents = 0;
            int powerEvents = 0;
            int metaEventsCount = 0;
            int mutatedEvents = 0;

            session.Events.ForgeLevelChanged += lv => { if (lv == 4) forgeEvents++; };
            session.Events.FeatureUnlocked += f => { if (f == FeatureId.SpiritCabinet) unlockSpiritEvents++; };
            session.Events.PowerChanged += (_, __) => powerEvents++;
            session.Events.MetaEventEmitted += _ => metaEventsCount++;
            session.Events.SessionMutated += _ => mutatedEvents++;

            // 触发世界之树 Lv.3 -> Lv.4：原子级联「升阶完工 → 自动解锁剑灵阁 → 首赠青霜剑灵 → 属性重算涨战力 → 广播全事件 → 刷新任务与红点」
            session.Profile.ForgeLevel = 3;
            session.Battle.SetForgeLevel(3);
            session.AddCurrency(CurrencyType.ArcaneDust, 50000);
            Assert.IsTrue(session.TryUpgradeForge());
            clock.AdvanceSeconds(MetaConfig.GetForgeUpgradeDurationSec(3) + 5);
            session.Tick(0.1f);

            Assert.AreEqual(4, session.Profile.ForgeLevel);
            Assert.AreEqual(1, forgeEvents, "应广播 ForgeLevelChanged(4)");
            Assert.AreEqual(1, unlockSpiritEvents, "应自动级联触发 FeatureUnlocked(SpiritCabinet)");
            Assert.IsTrue(session.Profile.StarterSpiritGifted, "FeatureRegistry.OnUnlocked 应自动发放首赠剑灵");
            Assert.GreaterOrEqual(powerEvents, 1, "首赠剑灵上阵后应自动触发 PowerChanged");
            Assert.GreaterOrEqual(metaEventsCount, 2);
            Assert.GreaterOrEqual(mutatedEvents, 1);
        }

        [Test]
        public void SaveMigrator_ExtensionBag_DailyResetRegistry_And_RemoteKillSwitch()
        {
            var clock = new ManualSimClock(1760000000L);

            // 1. 老版本 v1 存档幂等迁移至 v4
            var v1 = SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8);
            v1.Version = 1;
            v1.GuildName = "墨剑仙盟";
            v1.ArenaRank = 0;
            v1.DailyFreeShopClaimedMask = 3; // 2 个免费礼已领
            v1.TotalShopClaims = 0;
            Assert.IsTrue(SaveMigrator.MigrateToCurrent(v1));
            Assert.AreEqual(SaveData.CurrentVersion, v1.Version);
            Assert.AreEqual("侠客仙盟", v1.GuildName);
            Assert.AreEqual(188, v1.ArenaRank);
            Assert.GreaterOrEqual(v1.TotalShopClaims, 2, "迁移器应自动回填旧档累计基线");
            Assert.IsFalse(SaveMigrator.MigrateToCurrent(v1), "二次调用迁移器必须幂等返回 false");

            // 2. JsonUtility 友好扩展包双端冲突合并（单调取大 + 字符串补齐）
            var local = SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8);
            local.HighestStageCleared = 5;
            local.SetExtInt("season1_score", 120, monotonicMax: true);
            local.SetExtString("season1_title", "初露锋芒");

            var cloud = SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8);
            cloud.HighestStageCleared = 4;
            cloud.SetExtInt("season1_score", 350, monotonicMax: true);
            cloud.SetExtInt("artifact_tier", 3, monotonicMax: true);
            cloud.SetExtString("cloud_only_tag", "ok");

            var merged = SaveData.MergeConflict(local, cloud);
            Assert.AreEqual(350, merged.GetExtInt("season1_score"), "单调扩展槽合档必须保留较高值");
            Assert.AreEqual(3, merged.GetExtInt("artifact_tier"), "另一端独有的扩展槽不得丢失");
            Assert.AreEqual("初露锋芒", merged.GetExtString("season1_title"));
            Assert.AreEqual("ok", merged.GetExtString("cloud_only_tag"));

            // 3. DailyResetService 自定义模块化跨天重置钩子
            int customResetFired = 0;
            DailyResetService.RegisterCustomResetHandler("test_season_reset", p =>
            {
                p.SetExtInt("daily_season_claims", 0, monotonicMax: false);
                customResetFired++;
            });
            try
            {
                var session = new GameSession(null, clock, 20261206);
                session.Profile.SetExtInt("daily_season_claims", 3, monotonicMax: false);
                int busDailyEvents = 0;
                session.Events.DailyResetOccurred += () => busDailyEvents++;

                clock.AdvanceSeconds(86400 + 60); // 跨越北京时间自然日
                session.Tick(0.1f);

                Assert.AreEqual(1, customResetFired, "跨天应自动执行已注册的自定义模块重置器");
                Assert.AreEqual(1, busDailyEvents, "跨天应广播 DailyResetOccurred 事件");
                Assert.AreEqual(0, session.Profile.GetExtInt("daily_season_claims"));
            }
            finally
            {
                DailyResetService.UnregisterCustomResetHandler("test_season_reset");
            }

            // 4. LiveOps 远程功能 1 分钟热熔断护栏
            var liveSess = new GameSession(null, clock, 20261206);
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            cfg.disabledFeatures = new[] { "arena", "dungeon" };
            liveSess.ApplyLiveOpsConfig(cfg, clock.UtcNowSeconds, "1.0.22");
            Assert.IsTrue(liveSess.IsFeatureDisabledRemotely(FeatureId.Arena));
            Assert.IsTrue(liveSess.IsFeatureDisabledRemotely(FeatureId.Dungeon));
            Assert.IsFalse(liveSess.IsFeatureDisabledRemotely(FeatureId.MartialHall));
            cfg.killSwitch = true;
            liveSess.ApplyLiveOpsConfig(cfg, clock.UtcNowSeconds, "1.0.22");
            Assert.IsFalse(liveSess.IsFeatureDisabledRemotely(FeatureId.Arena), "总熔断 killSwitch 开启时应回退至安全默认态");
        }
    }
}
