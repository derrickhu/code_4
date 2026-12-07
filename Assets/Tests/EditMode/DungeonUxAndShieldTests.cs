using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.25 秘境体验重构、红晶矿洞实景可破矿脉、首通解扫与清晰文案回归门禁：
    /// 1. 严防未打先扫：全新存档必须锁定秘境扫荡，直至实机通关第 1 层；
    /// 2. 严防主界面不死铠甲兵：红晶矿洞必须刷出实体可破赤晶巨矿脉（dg_crystal_vein，非 en_knight，非 IsDummy），且能在 25s 内击碎并解锁扫荡；
    /// 3. 严防静默失败：秘境战中再次点击入场必须返回明确中文提示；
    /// 4. 严防生硬难懂简称：所有秘境展示名称、描述与产出严禁出现「令进 / 令扫 / 灵尘矿脉」，且分层推荐战力与收益严格递进；
    /// 5. 校验红晶矿洞 3 张专用美术资产（dg_crystal_vein / dungeon_mine_bg / dg_banner_0）完整落盘。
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

            // 无尽剑塔为爬塔玩法，永远不走扫荡
            Assert.IsFalse(session.CanSweepDungeon(2, out _, out string towerReason));
            StringAssert.Contains("爬塔", towerReason);
        }

        [Test]
        public void T2_CrystalMine_SpawnsKillableCrystalVein_NotInvincibleKnight_AndUnlocksSweep()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2502);
            session.UnlockAllFeaturesForInspect();
            session.Battle.IsPaused = true; // 模拟玩家暂停状态下点入场，必须自动解除暂停

            int dustBefore = session.GetCurrency(CurrencyType.ArcaneDust);
            int goldBefore = session.GetCurrency(CurrencyType.Gold);

            Assert.IsTrue(session.TryEnterDungeon(0, out string failReason), failReason);
            Assert.AreEqual(BattleMode.DungeonDustMine, session.Battle.Mode);
            Assert.IsFalse(session.Battle.IsPaused, "进入秘境必须自动解除暂停，避免进入后发呆卡住");
            Assert.AreEqual(1, session.Battle.Enemies.Count, "红晶矿洞应刷出唯一实体赤晶巨矿脉");

            var vein = session.Battle.Enemies[0];
            Assert.AreEqual("Enemies/dg_crystal_vein", vein.ArtKey, "严禁再刷旧版 en_knight 铠甲兵！");
            Assert.IsFalse(vein.IsDummy, "赤晶巨矿脉必须是可被击碎的实体目标，不得设为 5.36 亿血不死木桩！");
            Assert.Less(vein.MaxHp, 50_000L, "第 1 层矿脉血量须适配刚解锁秘境的新手战力，严防打不死");
            Assert.Greater(vein.MaxHp, 1_000L);

            // 模拟真实战斗击碎第 1 层矿脉（25 秒限时内必须能清晰击碎）
            for (int step = 0; step < 520 && session.Battle.Mode != BattleMode.MainCampaign; step++)
                session.Tick(0.05f);
            session.Tick(0.05f);

            Assert.AreEqual(BattleMode.MainCampaign, session.Battle.Mode, "击碎矿脉后必须自动凯旋回到主线推关");
            Assert.AreEqual(1, session.GetDungeonClearedTier(0), "首通第 1 层后必须记录已通层级为 1");
            Assert.AreEqual(2, session.GetDungeonNextTier(0), "首通第 1 层后下次挑战应晋级至第 2 层");
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dustBefore, "击碎矿脉必须发放红晶");
            Assert.Greater(session.GetCurrency(CurrencyType.Gold), goldBefore, "击碎矿脉必须发放铜钱");

            // 首通后立即解锁一键扫荡！
            Assert.IsTrue(session.CanSweepDungeon(0, out _, out _), "首通第 1 层后必须立刻解锁红晶矿洞一键扫荡");
            int dustBeforeSweep = session.GetCurrency(CurrencyType.ArcaneDust);
            Assert.IsTrue(session.TrySweepDungeon(0, out string sweepFail), sweepFail);
            Assert.Greater(session.GetCurrency(CurrencyType.ArcaneDust), dustBeforeSweep);
        }

        [Test]
        public void T3_EnterDungeon_WhileAlreadyInDungeon_ReturnsExplicitReason_NeverSilent()
        {
            var session = new GameSession(null, new ManualSimClock(1760000000L), 2503);
            session.UnlockAllFeaturesForInspect();

            Assert.IsTrue(session.TryEnterDungeon(0, out _));
            Assert.IsFalse(session.TryEnterDungeon(1, out string failReason), "正在秘境激战中时不得直接切入另一个秘境");
            Assert.IsFalse(string.IsNullOrEmpty(failReason), "入场被拦截时必须返回可读中文原因，严禁静默无反应");
            StringAssert.Contains("秘境战斗中", failReason);
        }

        [Test]
        public void T4_DungeonDisplayInfo_ClearChineseNaming_NoAwkwardJargon_AndTierScaling()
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
                StringAssert.DoesNotContain("灵尘矿脉", info.Name);
                StringAssert.DoesNotContain("令进", info.RuleDetail);
                StringAssert.DoesNotContain("令扫", info.RuleDetail);

                int p1 = session.GetDungeonRecommendedPower(idx, 1);
                int p2 = session.GetDungeonRecommendedPower(idx, 2);
                Assert.Greater(p1, 0);
                Assert.Greater(p2, p1, $"秘境 {idx} 第 2 层推荐战力应高于第 1 层");

                session.GetDungeonPreviewRewards(idx, 1, out string r1a, out string r1b);
                session.GetDungeonPreviewRewards(idx, 2, out string r2a, out string r2b);
                Assert.IsFalse(string.IsNullOrEmpty(r1a));
                Assert.IsFalse(string.IsNullOrEmpty(r1b));
                Assert.AreNotEqual(r1a, r2a, $"秘境 {idx} 奖励预览应随层数真实抬升");
            }
        }

        [Test]
        public void T5_CrystalMineArtAssets_ExistOnDisk_AndNonEmpty()
        {
            string[] relPaths =
            {
                "Resources/Art/Enemies/dg_crystal_vein.png",
                "Resources/Art/Bg/dungeon_mine_bg.png",
                "Resources/Art/UI/dg_banner_0.png",
            };
            foreach (string rel in relPaths)
            {
                string full = Path.Combine(Application.dataPath, rel);
                Assert.IsTrue(File.Exists(full), $"缺少红晶矿洞美术资产：{rel}");
                Assert.Greater(new FileInfo(full).Length, 10_000, $"红晶矿洞美术资产文件过小疑似损坏：{rel}");
            }
        }
    }
}
