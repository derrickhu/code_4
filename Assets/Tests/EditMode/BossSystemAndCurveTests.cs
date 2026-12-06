using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.24 首领妖域场景、6 大首领多技能轮换、破招打断与 36+ 关锯齿防溢出曲线全自动回归门禁。
    /// </summary>
    public sealed class BossSystemAndCurveTests
    {
        [Test]
        public void BossCurve_Stages1To60_ZeroInt32Overflow_And_SawtoothBottlenecks()
        {
            long prevChapterPeakHp = 0;
            for (int st = 1; st <= 60; st++)
            {
                float bossScale = SimBalance.StageBossScale(st);
                float mobScale = SimBalance.StageMobScale(st);
                float atkScale = SimBalance.StageEnemyAtkScale(st);
                int recPower = SimBalance.GetBossRecommendedPower(st);

                Assert.Greater(bossScale, 0f, $"Stage {st} BossScale 必须为正");
                Assert.Greater(mobScale, 0f, $"Stage {st} MobScale 必须为正");
                Assert.Greater(atkScale, 0f, $"Stage {st} AtkScale 必须为正");
                Assert.Greater(recPower, 0, $"Stage {st} 推荐战力不得负溢出");
                Assert.LessOrEqual(recPower, int.MaxValue / 2, $"Stage {st} 推荐战力必须留在安全上限内");

                // 实测真实 BattleSim 生成每关首领，确保 MaxHp / Attack 零 int32 溢出变脆！
                var sim = new BattleSim(4000 + st);
                sim.GmJumpToStage(st);
                sim.TriggerBossFight();
                Assert.AreEqual(1, sim.Enemies.Count);
                var boss = sim.Enemies[0];
                Assert.IsTrue(boss.IsBoss);
                Assert.GreaterOrEqual(boss.MaxHp, 10000L, $"Stage {st} 首领血量异常回落（疑似溢出）: {boss.MaxHp}");
                Assert.LessOrEqual(boss.MaxHp, 1_000_000_000_000_000L, $"Stage {st} 首领血量超出 Int64 安全域");
                Assert.GreaterOrEqual(boss.Attack, 70, $"Stage {st} 首领攻击力异常: {boss.Attack}");

                // 验证每章收官大妖（St.6 / 11 / 16 / 21 / 26 / 31 / 36）严格单调递增（彻底消灭旧版 St.23 溢出变 100 血漏洞！）
                if (st == 6 || (st >= 11 && st <= 36 && (st - 6) % 5 == 0))
                {
                    Assert.Greater(boss.MaxHp, prevChapterPeakHp, $"章节首领峰值 Stage {st} 必须高于上一章峰值");
                    prevChapterPeakHp = boss.MaxHp;
                }
            }

            // 验证 St.26 不再触发旧版 int32 负溢出（64 位长整型血量稳健突破 21.47 亿且永不归 100 血！）
            var sim26 = new BattleSim(4026);
            sim26.GmJumpToStage(26);
            sim26.TriggerBossFight();
            Assert.Greater(sim26.Enemies[0].MaxHp, (long)int.MaxValue, "Stage 26 妖王血量必须通过 Int64 突破旧版 int32 上限且零负溢出");

            // 验证标准锯齿节奏张弛（章节收官大妖 St.16 跨步峰值 > 1.85×，紧接的呼吸谷 St.17 跨步温和 < 1.25×！）
            Assert.Less(SimBalance.GetStageSawtoothMultiplier(17), SimBalance.GetStageSawtoothMultiplier(16));
            Assert.Less(SimBalance.GetStageSawtoothMultiplier(22), SimBalance.GetStageSawtoothMultiplier(21));
            float peakJump16 = SimBalance.StageBossScale(16) / SimBalance.StageBossScale(15);
            float valleyStep17 = SimBalance.StageBossScale(17) / SimBalance.StageBossScale(16);
            Assert.Greater(peakJump16, 1.85f, "St.16 章节大妖应形成清晰成长检验峰值");
            Assert.Less(valleyStep17, 1.25f, "St.17 应为 St.16 强压大妖后的锯齿舒缓呼吸谷");
        }

        [Test]
        public void AllSixBosses_EmitArenaEnter_And_ExecuteMultiSkillRotations()
        {
            for (int mechIdx = 0; mechIdx < 6; mechIdx++)
            {
                var mech = (BossMechanicKind)mechIdx;
                var sim = new BattleSim(7100 + mechIdx);
                // 保持主角高血耐打、首领 5 亿长血以便完整观察 26 秒内 Boss 的两套技能轮换
                sim.DebugEquipFullSet(3);
                sim.AutoCastSkills = false;
                sim.GmJumpToStage(3);
                sim.TriggerBossFight(mech);
                sim.Enemies[0].MaxHp = 500_000_000L;
                sim.Enemies[0].Hp = 500_000_000L;

                bool sawArenaEnter = false;
                var seenTelegraphs = new HashSet<BossSkillKind>();
                var seenCasts = new HashSet<BossSkillKind>();
                bool sawMechState = false;
                bool sawHazardTick = false;

                // 模拟 26 秒实机 Boss 战（每帧保持主角满血以便完整跑完轮换）
                for (int step = 0; step < 260; step++)
                {
                    sim.Tick(0.1f);
                    for (int i = 0; i < sim.Events.Count; i++)
                    {
                        var ev = sim.Events[i];
                        if (ev.Type == BattleEventType.BossArenaEnter)
                            sawArenaEnter = true;
                        else if (ev.Type == BattleEventType.BossTelegraph && ev.IntParam > 0)
                            seenTelegraphs.Add((BossSkillKind)ev.IntParam);
                        else if (ev.Type == BattleEventType.BossSkillCast && ev.IntParam > 0 && !ev.BoolParam)
                            seenCasts.Add((BossSkillKind)ev.IntParam);
                        else if (ev.Type == BattleEventType.BossMechanicState)
                            sawMechState = true;
                        else if (ev.Type == BattleEventType.BossHazardTick)
                            sawHazardTick = true;
                    }
                    if (sim.HeroHp < sim.Stats.MaxHp / 2)
                        sim.RecalcStats(true);
                }

                Assert.IsTrue(sawArenaEnter, $"Boss 机制 {mech} 触发战斗时必须派发 BossArenaEnter 切场事件");

                Assert.GreaterOrEqual(seenTelegraphs.Count, 1, $"Boss {mech} 必须触发带技能标识的地面预警（BossTelegraph）");
                Assert.GreaterOrEqual(seenCasts.Count, 1, $"Boss {mech} 必须真实施放至少 1 套主动大招（BossSkillCast）");

                if (mech == BossMechanicKind.MoltenShield || mech == BossMechanicKind.VenomSummon
                    || mech == BossMechanicKind.FrostThorns || mech == BossMechanicKind.InfernoPhase)
                {
                    Assert.GreaterOrEqual(seenCasts.Count, 2, $"Boss {mech} 在 26 秒内应轮换施放至少 2 套不同主动技能，实际: {seenCasts.Count}");
                }
                else
                {
                    Assert.IsTrue(sawMechState, $"Boss {mech} 必须触发核心机制态（金身/四连袭）并与主动技能轮换");
                }

                if (mech == BossMechanicKind.VenomSummon)
                    Assert.IsTrue(sawHazardTick, "白骨毒巫王施放腐骨毒潭后必须真实产生持续毒区跳伤（BossHazardTick）");
            }
        }

        [Test]
        public void BoneShaman_InterruptibleChannel_BrokenByEarthCleaveStun_AppliesVulnerable()
        {
            var sim = new BattleSim(8808);
            sim.AutoCastSkills = false;
            sim.DebugEquipFullSet(2);
            sim.GmJumpToStage(10);
            sim.DebugStartBossStageForInspect(10, 0, initialSpecialCd: 0.05f, overrideMech: BossMechanicKind.VenomSummon);

            // 确保崩山裂地装配 0 号震岳符文（带 2.0s 眩晕）且冷却就绪
            sim.Skills[(int)SkillId.EarthCleave].Unlocked = true;
            sim.Skills[(int)SkillId.EarthCleave].RuneIndex = 0;
            sim.Skills[(int)SkillId.EarthCleave].CooldownLeft = 0f;

            // 推进 0.15s 让白骨毒巫王进入可打断咏唱（VenomRitualChannel）
            sim.Tick(0.15f);
            var boss = sim.Enemies[0];
            Assert.IsTrue(boss.IsTelegraphing, "白骨毒巫王应已进入冥毒唤骨咏唱蓄力态");
            Assert.IsTrue(boss.BossSkillInterruptible, "冥毒唤骨咏唱必须标记为可打断");
            Assert.AreEqual(BossSkillKind.VenomRitualChannel, boss.ActiveBossSkill);

            // 主角立刻释放崩山裂地（震岳眩晕），推进 0.40s 让落地眩晕生效！
            Assert.IsTrue(sim.TryCastSkill(SkillId.EarthCleave, true));
            bool sawInterruptEvent = false;
            for (int i = 0; i < 6; i++)
            {
                sim.Tick(0.08f);
                for (int k = 0; k < sim.Events.Count; k++)
                {
                    var ev = sim.Events[k];
                    if (ev.Type == BattleEventType.BossSkillCast && ev.BoolParam && ev.IntParam == (int)BossSkillKind.VenomRitualChannel)
                        sawInterruptEvent = true;
                }
            }

            Assert.IsTrue(sawInterruptEvent, "震岳眩晕命中咏唱中的白骨毒巫王必须触发破招打断事件（BoolParam=true）");
            Assert.IsFalse(boss.IsTelegraphing, "被打断后首领蓄力预警必须立即终止");
            Assert.GreaterOrEqual(boss.VulnerableTimer, 3.0f, "破招打断后首领必须进入高额易伤窗口");
        }

        [Test]
        public void AllBossArenaAndBossVfxAssets_ExistOnDisk_NonPlaceholder()
        {
            string resArt = Path.Combine(Application.dataPath, "Resources", "Art");
            for (int ch = 0; ch < 6; ch++)
            {
                EnemyCatalog.GetBossArenaInfo(ch, out string arenaNm, out string bgKey);
                Assert.IsFalse(string.IsNullOrEmpty(arenaNm));
                string file = Path.Combine(resArt, bgKey + ".png");
                Assert.IsTrue(File.Exists(file), $"缺少第 {ch} 章首领妖域底图: {file}");
                Assert.Greater(new FileInfo(file).Length, 50_000, $"第 {ch} 章首领妖域底图体积异常过小: {file}");
            }

            string[] requiredVfx =
            {
                "Fx/fx_boss_rune_ring.png",
                "Fx/fx_boss_magma_pillar.png",
                "Fx/fx_boss_charge_wave.png",
                "Fx/fx_boss_blood_claw.png",
                "Fx/fx_boss_venom_pool.png",
                "Fx/fx_boss_frost_nova.png",
                "Fx/fx_boss_meteor_burst.png",
                "Fx/fx_boss_demon_slash.png",
            };
            for (int i = 0; i < requiredVfx.Length; i++)
            {
                string file = Path.Combine(resArt, requiredVfx[i]);
                Assert.IsTrue(File.Exists(file), $"缺少首领手绘技能特效: {file}");
                Assert.Greater(new FileInfo(file).Length, 5_000, $"首领特效文件体积异常过小: {file}");
            }
        }
    }
}
