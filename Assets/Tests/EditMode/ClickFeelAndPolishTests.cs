using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.37 顶级点击节点手感、触感震动、战场点屏助威与性能/对比度收口回归单测：
    /// 1. 魂晶大球连点响应加速至 0.24s（更贴合极速连点手感）；
    /// 2. 战场点屏助威轻剑气（0 魂晶消耗、0.25s 冷却、15% 攻击微额助威、暂停态拦截）；
    /// 3. 全游真机触感震动服务 Haptics + 设置页震动开关 + 5 处主界面点击死角清零源码契约；
    /// 4. BattleHudView 脏标节流与首领妖域高空清雾对比度层次契约。
    /// </summary>
    public sealed class ClickFeelAndPolishTests
    {
        static bool HasAliveEnemyNear(BattleSim sim, float maxRange = 6.5f)
        {
            for (int i = 0; i < sim.Enemies.Count; i++)
            {
                var e = sim.Enemies[i];
                if (e != null && !e.Dead && System.Math.Abs(e.X - BattleSim.HeroX) <= maxRange)
                    return true;
            }
            return false;
        }

        [Test]
        public void SoulOrbTap_RespondsSnappilyAt240msGcd()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202637);
            var sim = session.Battle;
            // 推进至敌方进入射程
            for (int i = 0; i < 60 && !HasAliveEnemyNear(sim); i++)
                session.Tick(0.05f);

            Assert.IsTrue(session.TryTriggerOrbSkill(out int spent1, out bool outOfSoul1, out bool noEnemy1));
            Assert.IsFalse(outOfSoul1);
            Assert.IsFalse(noEnemy1);
            Assert.GreaterOrEqual(spent1, 1);

            // 立即连点应被 0.24s 防误触间隔拦截
            Assert.IsFalse(session.TryTriggerOrbSkill(out _, out _, out _));

            // 仅需推进 0.26s 即可再次爽快点球释放（优于旧版 0.42s）
            for (int i = 0; i < 6; i++) session.Tick(0.05f);
            for (int i = 0; i < 60 && !HasAliveEnemyNear(sim); i++)
                session.Tick(0.05f);

            Assert.IsTrue(session.TryTriggerOrbSkill(out _, out _, out _), "0.24s 冷却后应能立刻再次点球放技");
        }

        [Test]
        public void BattlefieldTapAssist_CostsZeroSoul_RespectsCooldownAndPause()
        {
            var clock = new ManualSimClock();
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202637);
            var sim = session.Battle;
            for (int i = 0; i < 60 && !HasAliveEnemyNear(sim); i++)
                session.Tick(0.05f);

            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            Assert.IsTrue(sim.TryTapAssistStrike(out int dmg, out int targetId));
            Assert.Greater(dmg, 0);
            Assert.Greater(targetId, 0);
            Assert.AreEqual(1, sim.TotalTapAssists);
            Assert.AreEqual(soulBefore, session.GetCurrency(CurrencyType.SoulStone), "战场点屏助威绝不消耗魂晶");

            // 0.25s 冷却内不重复触发
            Assert.IsFalse(sim.TryTapAssistStrike(out _, out _));

            // 冷却结束后恢复可用
            for (int i = 0; i < 6; i++) session.Tick(0.05f);
            for (int i = 0; i < 60 && !HasAliveEnemyNear(sim); i++)
                session.Tick(0.05f);
            Assert.IsTrue(sim.TryTapAssistStrike(out int dmg2, out _));
            Assert.Greater(dmg2, 0);
            Assert.AreEqual(2, sim.TotalTapAssists);

            // 暂停期间严禁触发点屏助威
            for (int i = 0; i < 6; i++) session.Tick(0.05f);
            session.ToggleBattlePaused();
            Assert.IsFalse(sim.TryTapAssistStrike(out _, out _));
        }

        [Test]
        public void HapticsAndZeroDeadClickContracts_AreWiredAcrossPlatformHudAndStage()
        {
            string hapticsPath = Path.Combine(Application.dataPath, "Scripts", "Platform", "Haptics.cs");
            Assert.IsTrue(File.Exists(hapticsPath), "缺失统一触感服务 Assets/Scripts/Platform/Haptics.cs");
            string hapticsSrc = File.ReadAllText(hapticsPath);
            StringAssert.Contains("WX.VibrateShort", hapticsSrc);
            StringAssert.Contains("DefaultMinGapSec = 0.045f", hapticsSrc);

            string settingsSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "Game", "UI", "MetaDrawerHost.Settings.cs"));
            StringAssert.Contains("HapticSwitch", settingsSrc, "设置面板应包含独立震动开关");

            string hudModalsSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "Game", "BattleHudView.ModalsAndBanners.cs"));
            StringAssert.Contains("槽位待装", hudModalsSrc, "空装备槽点击必须给清晰提示，不可静默");
            StringAssert.Contains("PlayCombo(\"salvage\"", hudModalsSrc, "装备分解应接入递增音阶与专属音效");
            StringAssert.Contains("Play(\"equip\"", hudModalsSrc, "装备穿戴应接入专属穿戴音效与槽位脉冲");

            string hudTickSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "Game", "BattleHudView.Tick.cs"));
            StringAssert.Contains("_hudRefreshAccum", hudTickSrc, "HUD RefreshAll 应启用脏标节流以压低帧耗");
            StringAssert.Contains("fullDrawerCoveringHud", hudTickSrc, "全屏殿堂开启时应停止隐藏背后 HUD 动画重建");

            string stageSrc = File.ReadAllText(Path.Combine(Application.dataPath, "Scripts", "Game", "BattleStageView.cs"));
            StringAssert.Contains("BossArenaSkyMist", stageSrc, "首领/秘境舞台应包含冷月清雾层次分离层");
            StringAssert.Contains("TickBattlefieldTapInput", stageSrc, "主战场应支持点屏涟漪与零消耗助威火花");
        }
    }
}
