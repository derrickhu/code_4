using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// 2.5D 剑灵重塑、主战伴飞/助战护法分离规则与五幕唤灵仪式完整回归测试。
    /// </summary>
    public sealed class SpiritUpgradeAndGachaTests
    {
        [Test]
        public void All25DSpiritAndGachaAssets_ExistWithHighResolution()
        {
            string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string uiDir = Path.Combine(projRoot, "Assets/Resources/Art/UI");
            string fxDir = Path.Combine(projRoot, "Assets/Resources/Art/Fx");
            string shDir = Path.Combine(projRoot, "Assets/Resources/Shaders");

            Assert.AreEqual(8, SkillAndTalentConfig.Spirits.Length);
            for (int i = 0; i < 8; i++)
            {
                string p = Path.Combine(uiDir, $"spirit_{i}.png");
                Assert.IsTrue(File.Exists(p), $"缺失 2.5D 剑灵立绘: {p}");
                Assert.Greater(new FileInfo(p).Length, 120 * 1024, $"spirit_{i}.png 体量异常偏低，疑未替换 512px 2.5D 雕刻图");
            }

            string[] requiredUi =
            {
                "gacha_altar_bg.png",
                "gacha_card_back.png",
                "gacha_frame_rare.png",
                "gacha_frame_epic.png",
                "gacha_frame_legendary.png",
                "gacha_frame_mythic.png",
                "fx_gacha_mandala.png",
                "fx_gacha_burst.png",
                "fx_gacha_meteor.png",
                "fx_gacha_crack.png",
            };
            foreach (var f in requiredUi)
                Assert.IsTrue(File.Exists(Path.Combine(uiDir, f)), $"缺失唤灵仪式资产: UI/{f}");

            string[] requiredFx =
            {
                "fx_spirit_proj_ice.png",
                "fx_spirit_proj_fox.png",
                "fx_spirit_proj_flame.png",
                "fx_spirit_proj_sword.png",
            };
            foreach (var f in requiredFx)
                Assert.IsTrue(File.Exists(Path.Combine(fxDir, f)), $"缺失剑灵手绘光学弹道: FX/{f}");

            Assert.IsTrue(File.Exists(Path.Combine(shDir, "Spirit25D.shader")), "缺失 Spirit25D.shader");
            Assert.IsTrue(File.Exists(Path.Combine(shDir, "OpticalGlow.shader")), "缺失 OpticalGlow.shader");
        }

        [Test]
        public void TrySummonSpiritDetailed_TracksNewVsShardsAndPityAccurately()
        {
            var clock = new ManualSimClock(1_760_000_000L);
            var session = new GameSession(null, clock, seed: 20261206);
            session.AddCurrency(CurrencyType.SummonTicket, 80);

            var firstSeen = new HashSet<int>(session.Profile.OwnedSpiritIds);
            int totalPulls = 0;
            bool sawLegendaryOrHigher = false;

            for (int round = 0; round < 8; round++)
            {
                Assert.IsTrue(session.TrySummonSpiritDetailed(true, out var records));
                Assert.AreEqual(10, records.Count);
                for (int i = 0; i < records.Count; i++)
                {
                    var r = records[i];
                    totalPulls++;
                    bool expectedNew = firstSeen.Add(r.SpiritId);
                    Assert.AreEqual(expectedNew, r.IsNew, $"第 {totalPulls} 抽 spirit_{r.SpiritId} 的 IsNew 标记不准确");
                    Assert.AreEqual(expectedNew ? 0 : 10, r.GainShards, $"第 {totalPulls} 抽碎片转化数应精确为 0(新) 或 10(重复)");
                    if (SkillAndTalentConfig.Spirits[r.SpiritId].Rarity >= Rarity.Legendary)
                        sawLegendaryOrHigher = true;
                }
            }

            Assert.IsTrue(sawLegendaryOrHigher, "80 抽保底内必须至少产出 1 只传说或神话剑灵");
            Assert.GreaterOrEqual(session.Profile.OwnedSpiritIds.Count, 2);
        }

        [Test]
        public void SpiritEquipAndBattleAssist_BothMainAndAssistTriggersEmitValidSlotEvents()
        {
            var clock = new ManualSimClock(1_760_000_000L);
            var session = new GameSession(null, clock, seed: 8888);
            session.AddCurrency(CurrencyType.SummonTicket, 40);
            for (int r = 0; r < 4; r++)
                session.TrySummonSpiritDetailed(true, out _);

            Assert.GreaterOrEqual(session.Profile.OwnedSpiritIds.Count, 2, "40 抽后应至少拥有 2 只剑灵用于主战+护法测试");
            int mainId = session.Profile.OwnedSpiritIds[0];
            int assistId = session.Profile.OwnedSpiritIds[1];
            Assert.IsTrue(session.EquipSpirit(0, mainId));
            Assert.IsTrue(session.EquipSpirit(1, assistId));
            Assert.AreEqual(mainId, session.Profile.EquippedSpiritIds[0]);
            Assert.AreEqual(assistId, session.Profile.EquippedSpiritIds[1]);

            // 一键把护法升为主战时，原主战自动无缝互换至护法位，绝不丢失上阵槽
            Assert.IsTrue(session.EquipSpirit(0, assistId));
            Assert.AreEqual(assistId, session.Profile.EquippedSpiritIds[0]);
            Assert.AreEqual(mainId, session.Profile.EquippedSpiritIds[1]);

            // 推进战斗，验证主战(slot 0)与助战护法(slot 1)均会在冷却就绪时正常触发 SpiritAssist 事件！
            var sim = session.Battle;
            sim.DebugClearEnemiesForFormationTest();
            sim.DebugSpawnCustomEnemy(EnemyArchetype.Goblin, BattleSim.HeroX + 1.5f, customHp: 50000);
            bool sawSlot0 = false, sawSlot1 = false;
            for (int f = 0; f < 160; f++)
            {
                sim.Tick(0.05f);
                for (int i = 0; i < sim.Events.Count; i++)
                {
                    var ev = sim.Events[i];
                    if (ev.Type == BattleEventType.SpiritAssist)
                    {
                        if (Mathf.RoundToInt(ev.FloatParam) == 0) sawSlot0 = true;
                        if (Mathf.RoundToInt(ev.FloatParam) == 1) sawSlot1 = true;
                    }
                }
            }
            Assert.IsTrue(sawSlot0, "主战剑灵（Slot 0）应在战斗中正常触发伴飞技能");
            Assert.IsTrue(sawSlot1, "助战护法（Slot 1）虽不常驻占位，但应在冷却就绪时正常触发护法技与瞬闪事件");
        }

        [Test]
        public void SpiritRigView_ArchitectureGuards_MainOnlySpringFollowAndNoFlatFlip()
        {
            string projRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string rigPath = Path.Combine(projRoot, "Assets/Scripts/Game/SpiritRigView.cs");
            Assert.IsTrue(File.Exists(rigPath));
            string src = File.ReadAllText(rigPath);

            Assert.IsTrue(src.Contains("IsAssistSlotPermanentlyVisible => false"), "必须明文锁定助战不常驻战场规则");
            Assert.IsTrue(src.Contains("TickAssistPhantom"), "助战触发须走短暂虚影现世演出而非常驻挂屏");
            Assert.IsTrue(src.Contains("ArtLib.SpiritProjectileSprite"), "剑灵攻击必须使用手绘全彩光学元素弹道");
            Assert.IsTrue(src.Contains("CreateSpirit25DMaterial"), "剑灵渲染必须赋能 Spirit25D 边缘光体积材质");
            // 校验 8 只 2.5D 新剑灵的 FlipFacingRight 全部为 false
            Assert.IsFalse(Regex.IsMatch(src, @"new SpiritMotionSpec\([^;]+,\s*true\s*,\s*[0-9.]+f"),
                "全部 8 只新 2.5D 剑灵已原生朝右，不应残留 FlipFacingRight = true");
        }
    }
}
