using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.28 秘境系统业界顶配重构全链路自动化回归门禁（11 项硬断言）：
    /// 1. 未首通严禁扫荡 + 明确中文提示；
    /// 2. 红晶矿洞四态状态机（DungeonIntro 1.15s -> Fighting 4 阶护晶爆喷 -> 绝不 0.15s 秒退 -> DungeonResult 停屏结算 -> ReturnFromDungeonResult 回主线）；
    /// 3. 激战中重复入场显式报错 + 结算态支持一键无缝连冲下一层；
    /// 4. 4 大秘境中文命名、3 枚词缀微章、零孤行标点、图标化结构奖励与分层推荐战力递增；
    /// 5. 全套 9 张秘境专属美术资产落盘（含无尽剑塔实景 / 演武剑台实景 / 玄影剑宗镜像 / 4 张横幅）；
    /// 6. 妖王悬赏二段战（先清妖潮充能 0->100% -> 悬赏大妖王降临 IsBoss=true -> 斩杀爆神装）；
    /// 7. 无尽剑塔双波推进 + 5 层大妖 + 结算态一键连冲第 2 层；
    /// 8. 演武剑台 1v1 玄影剑宗镜像（dg_mirror_swordsman, IsBoss=true, 半血触发剑意金盾）；
    /// 9. 备战弹窗自由选层（< 第N层 >）与指定已通层扫荡；
    /// 10. 红晶矿洞阶梯保底宝箱（破 2 阶收益严格高于破 0 阶，永不空手）；
    /// 11. 纯 IAA 每日观影补秘境令（2 次/日上限）+ MetaDrawerHost.TickDrawer 豁免秘境大厅 0.75s 销毁防吞点击静态守卫。
    /// </summary>
    public sealed class DungeonUxAndShieldTests
    {
        [Test]
        public void T1_FreshSave_BlocksSweepUntilFirstClear_WithClearChineseReason()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2501);
            session.UnlockAllFeaturesForInspect();

            foreach (int idx in new[] { 0, 1, 3 })
            {
                Assert.AreEqual(0, session.GetDungeonClearedTier(idx), $"新号秘境 {idx} 初始已通层数应为 0");
                Assert.AreEqual(1, session.GetDungeonNextTier(idx), $"新号秘境 {idx} 下一挑战层数应为 1");
                Assert.IsFalse(session.CanSweepDungeon(idx, out _, out string lockReason), $"新号未首通秘境 {idx} 前严禁开放一键扫荡");
                StringAssert.Contains("第 1 层", lockReason);
                Assert.IsFalse(session.TrySweepDungeon(idx, out string failReason));
                Assert.IsFalse(string.IsNullOrEmpty(failReason));
            }

            Assert.IsFalse(session.CanSweepDungeon(2, out _, out string towerReason));
            StringAssert.Contains("爬塔", towerReason);
        }

        [Test]
        public void T2_CrystalMine_FourPhaseStateMachine_FourChestBursts_AndStaysInSettlementModal()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2502);
            session.UnlockAllFeaturesForInspect();
            session.Battle.HoldDungeonResultForUi = true;
            session.Battle.DebugEquipFullSet(4); // 模拟高战老玩家进 1 层，验证也绝不会 0.15s 一刀秒退！
            session.Battle.IsPaused = true;

            int dustBefore = session.GetCurrency(CurrencyType.ArcaneDust);
            int goldBefore = session.GetCurrency(CurrencyType.Gold);

            Assert.IsTrue(session.TryEnterDungeon(0, out string failReason), failReason);
            Assert.AreEqual(BattleMode.DungeonDustMine, session.Battle.Mode);
            Assert.AreEqual(BattlePhase.DungeonIntro, session.Battle.Phase, "进秘境首帧必须进入 1.15s 入场开场仪式，绝不瞬间秒退！");
            Assert.IsFalse(session.Battle.IsPaused, "进入秘境必须自动解除暂停");
            Assert.AreEqual(1, session.Battle.Enemies.Count);

            var vein = session.Battle.Enemies[0];
            Assert.AreEqual("Enemies/dg_crystal_vein", vein.ArtKey);
            Assert.IsFalse(vein.IsDummy);
            Assert.AreEqual(3, vein.CrystalStageGatesLeft, "赤晶巨矿脉必须具备 3 道护晶裂变阀（共 4 阶红晶喷泉）");

            // 推进 0.5 秒：仍在 DungeonIntro，绝不可能 0.15s 秒杀踢回草地！
            for (int i = 0; i < 10; i++) session.Tick(0.05f);
            Assert.AreEqual(BattlePhase.DungeonIntro, session.Battle.Phase, "0.5s 内仍处于秘境开场仪式，确保玩家完整看清场景");
            Assert.AreEqual(BattleMode.DungeonDustMine, session.Battle.Mode);

            // 继续推进直至进入结算态（验证 4 阶护晶依次爆裂，总历时必须 >= 2.0s）
            float elapsed = 0.5f;
            for (int step = 0; step < 520 && session.Battle.Phase != BattlePhase.DungeonResult; step++)
            {
                session.Tick(0.05f);
                elapsed += 0.05f;
            }
            session.Tick(0.05f);

            Assert.GreaterOrEqual(elapsed, 1.9f, "哪怕高战碾压局也必须经历开场仪式 + 4 阶爆晶，杜绝 0.15s 闪退错觉！");
            Assert.AreEqual(BattlePhase.DungeonResult, session.Battle.Phase, "通关后必须停泊在秘境结算定格态展示战利品大弹窗，严禁私自踢回主线草地！");
            Assert.AreEqual(BattleMode.DungeonDustMine, session.Battle.Mode, "结算态期间背景必须保持在红晶矿洞实景内！");
            Assert.AreEqual(4, session.Battle.DungeonMilestonesCleared, "击碎矿脉后 4 阶晶箱应全部点亮");
            Assert.IsNotNull(session.LastDungeonSettlement, "必须生成结构化结算快照驱动图标战利品弹窗");
            Assert.IsTrue(session.LastDungeonSettlement.Victory);
            Assert.IsTrue(session.LastDungeonSettlement.FirstClearSweepUnlocked);
            Assert.GreaterOrEqual(session.LastDungeonSettlement.Rewards.Count, 2);

            Assert.AreEqual(1, session.GetDungeonClearedTier(0));
            Assert.AreEqual(2, session.GetDungeonNextTier(0));
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dustBefore);
            Assert.Greater(session.GetCurrency(CurrencyType.Gold), goldBefore);

            // 玩家点结算弹窗关闭/返回后才正式回到主线
            session.Battle.ReturnFromDungeonResult();
            Assert.AreEqual(BattleMode.MainCampaign, session.Battle.Mode);

            // 首通后立即解锁一键扫荡！
            Assert.IsTrue(session.CanSweepDungeon(0, out _, out _));
            int dustBeforeSweep = session.GetCurrency(CurrencyType.ArcaneDust);
            Assert.IsTrue(session.TrySweepDungeon(0, out string sweepFail), sweepFail);
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dustBeforeSweep);
        }

        [Test]
        public void T3_EnterDungeon_WhileFightingBlocked_ButSeamlessContinueFromResultAllowed()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2503);
            session.UnlockAllFeaturesForInspect();
            session.Battle.HoldDungeonResultForUi = true;

            Assert.IsTrue(session.TryEnterDungeon(0, out _));
            Assert.IsFalse(session.TryEnterDungeon(1, out string failReason), "秘境激战/入场期间不得重复切入另一个秘境");
            StringAssert.Contains("秘境战斗中", failReason);

            // 打完第 1 层停留在 DungeonResult，此时点击「挑战下一层」必须无需退回草地即可直入第 2 层！
            for (int step = 0; step < 520 && session.Battle.Phase != BattlePhase.DungeonResult; step++)
                session.Tick(0.05f);
            Assert.AreEqual(BattlePhase.DungeonResult, session.Battle.Phase);

            Assert.IsTrue(session.TryContinueNextDungeonTier(out string contErr), contErr);
            Assert.AreEqual(BattleMode.DungeonDustMine, session.Battle.Mode);
            Assert.AreEqual(BattlePhase.DungeonIntro, session.Battle.Phase);
            Assert.AreEqual(2, session.Battle.DungeonFloor, "一键连冲必须晋级至第 2 层！");
        }

        [Test]
        public void T4_DungeonDisplayInfo_ClearChineseNaming_AffixTags_IconRewards_AndTierScaling()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2504);
            session.UnlockAllFeaturesForInspect();

            for (int idx = 0; idx < 4; idx++)
            {
                var info = GameSession.GetDungeonDisplayInfo(idx);
                Assert.IsFalse(string.IsNullOrEmpty(info.Name));
                Assert.IsFalse(string.IsNullOrEmpty(info.OutputTag));
                Assert.IsFalse(string.IsNullOrEmpty(info.ShortDesc));
                Assert.IsFalse(string.IsNullOrEmpty(info.RuleDetail));
                Assert.IsNotNull(info.AffixTags);
                Assert.AreEqual(3, info.AffixTags.Length, $"秘境 {idx} 须配置 3 枚精简玩法词缀微章");
                StringAssert.DoesNotContain("灵尘矿脉", info.Name);
                StringAssert.DoesNotContain("令进", info.RuleDetail);
                StringAssert.DoesNotContain("令扫", info.RuleDetail);

                int p1 = session.GetDungeonRecommendedPower(idx, 1);
                int p2 = session.GetDungeonRecommendedPower(idx, 2);
                Assert.Greater(p2, p1, $"秘境 {idx} 第 2 层推荐战力应高于第 1 层");

                var rew1 = session.GetDungeonPreviewRewardItems(idx, 1);
                var rew2 = session.GetDungeonPreviewRewardItems(idx, 2);
                Assert.GreaterOrEqual(rew1.Count, 2);
                Assert.Greater(rew2[0].Amount, rew1[0].Amount, $"秘境 {idx} 主奖励数量应随层数真实抬升");
            }
        }

        [Test]
        public void T5_AllDedicatedDungeonArtAssets_ExistOnDisk_AndNonEmpty()
        {
            string[] relPaths =
            {
                "Resources/Art/Enemies/dg_crystal_vein.png",
                "Resources/Art/Enemies/dg_mirror_swordsman.png",
                "Resources/Art/Bg/dungeon_mine_bg.png",
                "Resources/Art/Bg/dungeon_tower_bg.png",
                "Resources/Art/Bg/dungeon_arena_bg.png",
                "Resources/Art/UI/dg_banner_0.png",
                "Resources/Art/UI/dg_banner_1.png",
                "Resources/Art/UI/dg_banner_2.png",
                "Resources/Art/UI/dg_banner_3.png",
            };
            foreach (string rel in relPaths)
            {
                string full = Path.Combine(Application.dataPath, rel);
                Assert.IsTrue(File.Exists(full), $"缺少秘境专属美术资产：{rel}");
                Assert.Greater(new FileInfo(full).Length, 10_000, $"秘境美术资产过小疑似损坏：{rel}");
            }
        }

        [Test]
        public void T6_BossBounty_TwoPhase_MobChargeToBossDescent_AndLootSettlement()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2506);
            session.UnlockAllFeaturesForInspect();
            session.Battle.HoldDungeonResultForUi = true;
            session.Battle.DebugEquipFullSet(3);

            Assert.IsTrue(session.TryEnterDungeon(1, out string err), err);
            Assert.AreEqual(BattleMode.DungeonBossBounty, session.Battle.Mode);
            Assert.AreEqual(1, session.Battle.DungeonSubWave);
            Assert.AreEqual(2, session.Battle.DungeonSubWaveTotal);
            Assert.AreEqual(4, session.Battle.Enemies.Count, "妖王悬赏第 1 阶段须刷 4 只妖潮护卫充能");

            bool sawBossWave = false;
            for (int step = 0; step < 900 && session.Battle.Phase != BattlePhase.DungeonResult; step++)
            {
                session.Tick(0.05f);
                if (session.Battle.DungeonSubWave == 2 && session.Battle.Enemies.Count > 0 && session.Battle.Enemies[0].IsBoss)
                    sawBossWave = true;
            }
            session.Tick(0.05f);

            Assert.IsTrue(sawBossWave, "清空妖潮充能 100% 后必须召唤 IsBoss=true 的悬赏大妖王降临！");
            Assert.AreEqual(BattlePhase.DungeonResult, session.Battle.Phase);
            Assert.IsNotNull(session.LastDungeonSettlement);
            Assert.IsTrue(session.LastDungeonSettlement.Victory);
            Assert.AreEqual(1, session.GetDungeonClearedTier(1));
        }

        [Test]
        public void T7_EndlessTower_TwoWaves_AndSeamlessNextFloorPush()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2507);
            session.UnlockAllFeaturesForInspect();
            session.Battle.HoldDungeonResultForUi = true;
            session.Battle.DebugEquipFullSet(3);

            Assert.IsTrue(session.TryEnterDungeon(2, out string err), err);
            Assert.AreEqual(BattleMode.DungeonEndlessTower, session.Battle.Mode);
            Assert.AreEqual(2, session.Battle.DungeonSubWaveTotal);

            bool sawWave2 = false;
            for (int step = 0; step < 900 && session.Battle.Phase != BattlePhase.DungeonResult; step++)
            {
                session.Tick(0.05f);
                if (session.Battle.DungeonSubWave == 2) sawWave2 = true;
            }
            session.Tick(0.05f);

            Assert.IsTrue(sawWave2, "无尽剑塔须推进至第 2 波镇塔精英");
            Assert.AreEqual(BattlePhase.DungeonResult, session.Battle.Phase);
            Assert.AreEqual(1, session.GetDungeonClearedTier(2));

            // 无尽剑塔不限次，可直接从结算页一键连冲第 2 层！
            Assert.IsTrue(session.TryContinueNextDungeonTier(out string nextErr), nextErr);
            Assert.AreEqual(2, session.Battle.DungeonFloor);
            Assert.AreEqual(BattlePhase.DungeonIntro, session.Battle.Phase);
        }

        [Test]
        public void T8_MartialArena_SpawnsMirrorSwordmasterBoss_WithHalfHpShieldPhase()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2508);
            session.UnlockAllFeaturesForInspect();
            session.Battle.HoldDungeonResultForUi = true;
            session.Battle.DebugEquipFullSet(3);

            Assert.IsTrue(session.TryEnterDungeon(3, out string err), err);
            Assert.AreEqual(BattleMode.DungeonArena, session.Battle.Mode);
            Assert.AreEqual(1, session.Battle.Enemies.Count);

            var mirror = session.Battle.Enemies[0];
            Assert.AreEqual("Enemies/dg_mirror_swordsman", mirror.ArtKey, "演武剑台必须刷出专属玄影剑宗镜像，严禁再用普通杂兵盾卫！");
            Assert.IsTrue(mirror.IsBoss, "玄影剑宗须启用 10 管 Boss 血条与独立金盾轨");

            bool sawMirrorShield = false;
            for (int step = 0; step < 800 && session.Battle.Phase != BattlePhase.DungeonResult; step++)
            {
                session.Tick(0.05f);
                if (session.Battle.Enemies.Count > 0 && session.Battle.Enemies[0].Shield > 0)
                    sawMirrorShield = true;
            }
            session.Tick(0.05f);

            Assert.IsTrue(sawMirrorShield, "玄影剑宗半血时必须触发【剑意护体】金盾转阶段！");
            Assert.AreEqual(BattlePhase.DungeonResult, session.Battle.Phase);
            Assert.IsTrue(session.LastDungeonSettlement.Victory);
            Assert.AreEqual(1, session.GetDungeonClearedTier(3));
        }

        [Test]
        public void T9_FreeTierSelector_EnterAndSweepSpecificClearedTier()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2509);
            session.UnlockAllFeaturesForInspect();
            session.Profile.DungeonClearedTier[0] = 3;
            session.Profile.DailyDungeonLeft[0] = 3;

            // 支持自由回选已通的第 2 层扫荡（产出低于第 3 层，高于第 1 层）
            Assert.IsTrue(session.TrySweepDungeon(0, out string err2, overrideTier: 2), err2);
            Assert.AreEqual(2, session.LastDungeonSettlement.Tier);
            int dustT2 = session.LastDungeonSettlement.Rewards[0].Amount;

            Assert.IsTrue(session.TrySweepDungeon(0, out string err3, overrideTier: 3), err3);
            Assert.AreEqual(3, session.LastDungeonSettlement.Tier);
            int dustT3 = session.LastDungeonSettlement.Rewards[0].Amount;
            Assert.Greater(dustT3, dustT2, "扫荡第 3 层收益须严格高于第 2 层");

            // 也支持指定第 2 层实机进本复玩
            Assert.IsTrue(session.TryEnterDungeon(0, out string enterErr, overrideTier: 2), enterErr);
            Assert.AreEqual(2, session.Battle.DungeonFloor);
        }

        [Test]
        public void T10_CrystalMine_GraduatedMilestoneConsolationPayout()
        {
            var s0 = new GameSession(null, new ManualSimClock(1760000000L), 2510);
            s0.UnlockAllFeaturesForInspect();
            Assert.IsTrue(s0.TryEnterDungeon(0, out _));
            s0.Battle.ExitDungeonToCampaign(); // 0 阶撤退保底
            s0.Tick(0.05f);
            int dust0 = s0.LastDungeonSettlement.Rewards[0].Amount;

            var s2 = new GameSession(null, new ManualSimClock(1760000000L), 2510);
            s2.UnlockAllFeaturesForInspect();
            s2.Battle.DebugEquipFullSet(4);
            Assert.IsTrue(s2.TryEnterDungeon(0, out _));
            for (int i = 0; i < 120 && s2.Battle.DungeonMilestonesCleared < 2; i++)
                s2.Tick(0.05f);
            Assert.GreaterOrEqual(s2.Battle.DungeonMilestonesCleared, 2);
            s2.Battle.ExitDungeonToCampaign(); // 破 2 阶后撤退
            s2.Tick(0.05f);
            int dust2 = s2.LastDungeonSettlement.Rewards[0].Amount;

            Assert.Greater(dust2, dust0, "红晶矿洞击破 2 阶晶箱后保底收益须显著高于 0 阶保底");
        }

        [Test]
        public void T11_PureIaaAdDungeonTicket_AndZeroClickSwallowStaticGuard()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2511);
            session.UnlockAllFeaturesForInspect();
            Assert.AreEqual(2, session.GetDailyDungeonAdTicketLeft());

            int tk0 = session.GetCurrency(CurrencyType.DungeonTicket);
            Assert.IsTrue(session.TryClaimAdDungeonTicket());
            Assert.IsTrue(session.TryClaimAdDungeonTicket());
            Assert.IsFalse(session.TryClaimAdDungeonTicket(), "每日观影补秘境令上限应为 2 张");
            Assert.AreEqual(tk0 + 2, session.GetCurrency(CurrencyType.DungeonTicket));

            // 静态守卫：确保 MetaDrawerHost.TickDrawer 明确豁免 DrawerKind.Dungeon 的 0.75s 暴力重建，彻底根治吞点击！
            string hostCs = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts/Game/UI/MetaDrawerHost.cs"));
            StringAssert.Contains("CurrentDrawer == DrawerKind.Dungeon", hostCs, "MetaDrawerHost.TickDrawer 必须豁免 DrawerKind.Dungeon，防止 0.75s 销毁重建吞掉【开始挑战】点击！");
            StringAssert.Contains("UpdateDungeonLiveHeader()", hostCs);
        }
    }
}
