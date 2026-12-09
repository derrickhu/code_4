using System.IO;
using System.Linq;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// Sprint 1（v1.0.35）核心体验封口与微创新确定性回归单测：
    /// 1. 3 枚新货币手绘图标与 Boss 专属燃曲 bgm_boss.mp3 实盘与映射零撞车；
    /// 2. 微创新 #2A【墨火剑意 · 一指斩天】：普攻/放技蓄能、0 魂晶免费放、手点 ×1.25 爆发、削减 Boss 护盾 20% 并触发破盾；
    /// 3. 微创新 #2B【神兵衣柜 · 外观幻化】：解锁校验、0 战力损失、换高战新装自动保持幻化造型、清除复位、云存档 ExtStrings 持久化；
    /// 4. 装备洗炼【流派推荐锁】：三大流派各自精准推荐核心毕业词缀。
    /// </summary>
    public sealed class Sprint1PolishAndInnovationTests
    {
        [Test]
        public void CurrencyIcons_AreDistinctAndExistOnDisk()
        {
            string uiDir = Path.Combine(Application.dataPath, "Resources", "Art", "UI");
            Assert.IsTrue(File.Exists(Path.Combine(uiDir, "ic_enhance_iron.png")), "缺失 ic_enhance_iron.png");
            Assert.IsTrue(File.Exists(Path.Combine(uiDir, "ic_summon_ticket.png")), "缺失 ic_summon_ticket.png");
            Assert.IsTrue(File.Exists(Path.Combine(uiDir, "ic_dungeon_ticket.png")), "缺失 ic_dungeon_ticket.png");

            string uiTokensPath = Path.Combine(Application.dataPath, "Scripts", "Game", "UI", "UiTokens.cs");
            string uiTokensSrc = File.ReadAllText(uiTokensPath);
            StringAssert.Contains("CurrencyType.EnhanceStone: return \"ic_enhance_iron\";", uiTokensSrc);
            StringAssert.Contains("CurrencyType.SummonTicket: return \"ic_summon_ticket\";", uiTokensSrc);
            StringAssert.Contains("CurrencyType.DungeonTicket: return \"ic_dungeon_ticket\";", uiTokensSrc);

            string bossBgm = Path.Combine(Application.dataPath, "Resources", "Sfx", "bgm_boss.mp3");
            Assert.IsTrue(File.Exists(bossBgm), "缺失首领战专属燃曲 Resources/Sfx/bgm_boss.mp3");
            Assert.Greater(new FileInfo(bossBgm).Length, 100_000, "bgm_boss.mp3 体积异常过小");
        }

        [Test]
        public void DungeonRewards_UseDistinctEnhanceIronAndSummonTicketIcons()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202635);
            var bountyPreview = session.GetDungeonPreviewRewardItems(1, 1);
            Assert.IsTrue(bountyPreview.Any(x => x.IconKey == "ic_enhance_iron"), "妖王悬赏精铁应使用 ic_enhance_iron");
            Assert.IsTrue(bountyPreview.Any(x => x.IconKey == "ic_summon_ticket"), "妖王悬赏唤灵符应使用 ic_summon_ticket");

            var towerPreview = session.GetDungeonPreviewRewardItems(2, 1);
            Assert.IsTrue(towerPreview.Any(x => x.IconKey == "ic_summon_ticket"), "无尽剑塔唤灵符应使用 ic_summon_ticket");
        }

        [Test]
        public void SwordIntentUltimate_ChargesInCombat_CostsZeroSoul_AndDealsManualBonusAndShieldChunk()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202635);
            var sim = session.Battle;
            sim.AutoCastSwordIntent = false; // 单独验证蓄能，避免中途自动释放

            // 持续战斗 35s 必然攒满 100 剑意
            for (int i = 0; i < 700; i++)
            {
                sim.Tick(0.05f);
                if (sim.IsSwordIntentReady) break;
            }
            Assert.IsTrue(sim.IsSwordIntentReady, $"35 秒实战内剑意应攒满 100（实际 {sim.SwordIntent:0.#}）");

            // 清空魂晶验证：一指斩天 0 魂晶消耗，魂晶归 0 仍可痛快释放！
            int curSoul = session.GetCurrency(CurrencyType.SoulStone);
            if (curSoul > 0) session.SpendCurrency(CurrencyType.SoulStone, curSoul);
            Assert.AreEqual(0, session.GetCurrency(CurrencyType.SoulStone));

            // 测试手动 ×1.25 vs 自动 ×1.0 的单目标伤害与 Boss 护盾削减
            sim.DebugClearEnemiesForFormationTest();
            var bossA = sim.DebugSpawnCustomEnemy(EnemyArchetype.BossTreant, BattleSim.HeroX + 1.8f, EnemyAffixFlags.Shielded, 500_000);
            bossA.IsBoss = true;
            bossA.ShieldMax = 100_000;
            bossA.Shield = 100_000;

            sim.DebugSetSwordIntent(BattleSim.SwordIntentMax);
            Assert.IsTrue(session.TryCastSwordIntentUltimate(manualTap: true));
            Assert.AreEqual(0f, sim.SwordIntent, 0.01f);
            Assert.AreEqual(1, sim.TotalSwordIntentCasts);

            // 校验护盾被精准削减 >= 20% (含伤害附带破盾)
            Assert.LessOrEqual(bossA.Shield, 80_000, "手动斩天应至少斩裂 Boss 20% 护盾");
            long manualDmgDealt = 500_000 - bossA.Hp;

            sim.DebugClearEnemiesForFormationTest();
            var bossB = sim.DebugSpawnCustomEnemy(EnemyArchetype.BossTreant, BattleSim.HeroX + 1.8f, EnemyAffixFlags.None, 500_000);
            bossB.IsBoss = true;
            sim.DebugSetSwordIntent(BattleSim.SwordIntentMax);
            Assert.IsTrue(session.TryCastSwordIntentUltimate(manualTap: false));
            long autoDmgDealt = 500_000 - bossB.Hp;

            // 无盾测试同条件：重做一次公平对比无盾手点 vs 自动
            sim.DebugClearEnemiesForFormationTest();
            var bossC = sim.DebugSpawnCustomEnemy(EnemyArchetype.BossTreant, BattleSim.HeroX + 1.8f, EnemyAffixFlags.None, 500_000);
            bossC.IsBoss = true;
            sim.DebugSetSwordIntent(BattleSim.SwordIntentMax);
            Assert.IsTrue(session.TryCastSwordIntentUltimate(manualTap: true));
            long manualUnshielded = 500_000 - bossC.Hp;

            Assert.Greater(manualDmgDealt, 0);
            Assert.Greater(manualUnshielded, autoDmgDealt, "手动点按【墨火斩天】应稳定享有 ×1.25 爆发倍率");
            Assert.AreEqual(0, session.GetCurrency(CurrencyType.SoulStone), "斩天大招严禁扣除魂晶");
        }

        [Test]
        public void EquipTransmog_LocksStyleWithoutLosingStats_SurvivesGearUpgradeAndSaveRoundTrip()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202635);

            // 未解锁的高阶外观不可幻化
            Assert.IsFalse(session.TrySetTransmogTier(EquipSlot.Helmet, 3, out _), "未收集的玄竹黑斗笠不可提前幻化");

            // 穿戴一次 T3 玄竹黑斗笠自动点亮图鉴，再换上 T5 太古紫金翼盔
            var helmT3 = session.Battle.CreatePresetItem(EquipSlot.Helmet, Rarity.Epic, 12, 3);
            session.Battle.EquipDirect(helmT3);
            session.Profile.UnlockedCodexKeys.Add(GameSession.FormatVisualCodexKey(EquipSlot.Helmet, 3));

            var helmT5 = session.Battle.CreatePresetItem(EquipSlot.Helmet, Rarity.Mythic, 40, 5);
            session.Battle.EquipDirect(helmT5);
            int powerBeforeTransmog = session.Battle.Stats.TotalPower;

            // 应用 T3 玄竹黑斗笠外观幻化
            int revBefore = session.Battle.EquipVisualRevision;
            Assert.IsTrue(session.TrySetTransmogTier(EquipSlot.Helmet, 3, out _));
            Assert.Greater(session.Battle.EquipVisualRevision, revBefore, "切换幻化必须自增 EquipVisualRevision 驱动角色实时换模");
            Assert.AreEqual(powerBeforeTransmog, session.Battle.Stats.TotalPower, "外观幻化必须 0 战力损失");

            var vis = session.GetEffectiveVisualItem(EquipSlot.Helmet);
            Assert.IsNotNull(vis);
            Assert.AreEqual(3, vis.VisualTier);
            Assert.AreEqual("Equip/helm_t3", vis.ArtKey);
            Assert.AreEqual(Rarity.Mythic, vis.Rarity, "幻化应保留实穿高阶神装的品阶流光");

            // 换上更高等级 T5 新头盔后，外观幻化仍稳稳锁定 T3 斗笠！
            var helmT5Better = session.Battle.CreatePresetItem(EquipSlot.Helmet, Rarity.Ancient, 60, 5);
            session.Battle.EquipDirect(helmT5Better);
            Assert.AreEqual(3, session.GetTransmogTier(EquipSlot.Helmet));
            Assert.AreEqual("Equip/helm_t3", session.GetEffectiveVisualItem(EquipSlot.Helmet).ArtKey);

            // 存档序列化/反序列化后幻化状态 100% 持久化不丢失
            string json = JsonUtility.ToJson(session.Profile);
            var loaded = JsonUtility.FromJson<SaveData>(json);
            var session2 = new GameSession(loaded, clock, 202635);
            Assert.AreEqual(3, session2.GetTransmogTier(EquipSlot.Helmet));

            // 一键恢复原装外观
            Assert.IsTrue(session.TrySetTransmogTier(EquipSlot.Helmet, -1, out _));
            Assert.AreEqual(-1, session.GetTransmogTier(EquipSlot.Helmet));
            Assert.AreEqual(5, session.GetEffectiveVisualItem(EquipSlot.Helmet).VisualTier);
        }

        [Test]
        public void ReforgeSpecRecommendation_MatchesAllThreeSpecs()
        {
            Assert.IsTrue(GameSession.IsAffixRecommendedForSpec(0, AffixType.CritRate));
            Assert.IsTrue(GameSession.IsAffixRecommendedForSpec(0, AffixType.CritDamage));
            Assert.IsTrue(GameSession.IsAffixRecommendedForSpec(0, AffixType.BossDamage));
            Assert.IsFalse(GameSession.IsAffixRecommendedForSpec(0, AffixType.Lifesteal));

            Assert.IsTrue(GameSession.IsAffixRecommendedForSpec(1, AffixType.AttackSpeed));
            Assert.IsTrue(GameSession.IsAffixRecommendedForSpec(1, AffixType.SkillDamage));
            Assert.IsFalse(GameSession.IsAffixRecommendedForSpec(1, AffixType.Lifesteal));

            Assert.IsTrue(GameSession.IsAffixRecommendedForSpec(2, AffixType.Lifesteal));
            Assert.IsTrue(GameSession.IsAffixRecommendedForSpec(2, AffixType.CritRate));
            Assert.IsFalse(GameSession.IsAffixRecommendedForSpec(2, AffixType.AttackSpeed));
        }
    }
}
