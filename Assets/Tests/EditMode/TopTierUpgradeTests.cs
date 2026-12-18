using System;
using System.IO;
using NUnit.Framework;
using ShadowForge;
using ShadowForge.Sim;
using UnityEngine;

namespace ShadowForge.Tests
{
    /// <summary>
    /// v1.0.46 T0 品质全面跃迁专项确定性回归门禁（TopTierUpgradeTests）：
    /// 1. 美术/音频实盘资产完整性（7 阶暗金装备槽 + 扫光 + 4 首分场景 BGM + 8 条武侠 CV）；
    /// 2. 流派方案预设 PresetSkillIds 初始与老存档全零自愈，杜绝【破空焰斩×5】重复槽位；
    /// 3. 四段终局数值曲线（St.1..60 零溢出、破除 28 关死墙）+ 无尽任务红晶/铜钱动态放量；
    /// 4. 6 种策略奇遇（剑魔赌约 / 天工游侠 / 墨火狂潮攻速+25%到期干净回退）+ 抗疲劳 135s 节奏；
    /// 5. 江湖助手一键清日常（原子化执行签到/商铺/扫荡/魔窟/活跃领奖）；
    /// 6. 20 人同段位周末镇魔杯四档阶梯羽魂奖励 + 好友借剑灵助战（+12%攻血/+15%王伤，到期回退，次日重置）。
    /// </summary>
    public sealed class TopTierUpgradeTests
    {
        [Test]
        public void T0Assets_CarvedSlots_FourBgms_AndEightWuxiaVoices_ExistOnDisk()
        {
            string uiDir = Path.Combine(Application.dataPath, "Resources", "Art", "UI");
            for (int t = 0; t <= 6; t++)
            {
                string p = Path.Combine(uiDir, $"ui_slot_tier_{t}.png");
                Assert.IsTrue(File.Exists(p), $"缺失 7 阶暗金雕花槽位底图: {p}");
                Assert.Greater(new FileInfo(p).Length, 5_000, $"槽位贴图过小: {p}");
            }
            Assert.IsTrue(File.Exists(Path.Combine(uiDir, "ui_slot_sheen.png")), "缺失扫光贴图 ui_slot_sheen.png");

            string sfxDir = Path.Combine(Application.dataPath, "Resources", "Sfx");
            string[] bgms = { "bgm_battle.mp3", "bgm_boss.mp3", "bgm_sect.mp3", "bgm_dungeon.mp3" };
            foreach (var b in bgms)
            {
                string p = Path.Combine(sfxDir, b);
                Assert.IsTrue(File.Exists(p), $"缺失分场景 BGM: {b}");
                Assert.Greater(new FileInfo(p).Length, 100_000, $"BGM 文件过小: {b}");
            }

            string[] voices =
            {
                "vo_sword_intent.mp3", "vo_skill_burst.mp3", "vo_boss_enter.mp3", "vo_boss_break.mp3",
                "vo_ancient_drop.mp3", "vo_realm_up.mp3", "vo_victory.mp3", "vo_wing_unlock.mp3"
            };
            foreach (var v in voices)
            {
                string p = Path.Combine(sfxDir, v);
                Assert.IsTrue(File.Exists(p), $"缺失武侠 CV 语音: {v}");
                Assert.Greater(new FileInfo(p).Length, 6_000, $"CV 语音过小: {v}");
            }
        }

        [Test]
        public void PresetSkillIds_FreshAndLegacyAllZeroSave_AutoHealedWithDistinctSkills()
        {
            var fresh = SaveData.CreateFresh(1760000000L, 20261219);
            Assert.AreEqual(15, fresh.PresetSkillIds.Length);
            for (int p = 0; p < 3; p++)
            {
                for (int s = 0; s < 5; s++)
                    Assert.AreEqual(s, fresh.PresetSkillIds[p * 5 + s], $"新存档方案 {p} 槽位 {s} 应默认装配不同招式 {s}");
            }

            // 模拟老存档反序列化出全 0 的 PresetSkillIds，调用 EnsureArrayIntegrity() 必须自愈！
            var legacy = SaveData.CreateFresh(1760000000L, 20261219);
            Array.Clear(legacy.PresetSkillIds, 0, legacy.PresetSkillIds.Length);
            legacy.EnsureArrayIntegrity();
            for (int p = 0; p < 3; p++)
            {
                for (int s = 0; s < 5; s++)
                    Assert.AreEqual(s, legacy.PresetSkillIds[p * 5 + s], $"老存档全零方案 {p} 槽位 {s} 自愈失败");
            }
        }

        [Test]
        public void EndgameCurveAndEndlessQuestRewards_SmoothlyScaleWithoutStage28Wall()
        {
            // 四段终局曲线：St.27..60 平滑递增且零溢出
            double prevBoss = SimBalance.StageBossScale(1);
            for (int st = 2; st <= 60; st++)
            {
                double curBoss = SimBalance.StageBossScale(st);
                double curMob = SimBalance.StageMobScale(st);
                double curAtk = SimBalance.StageEnemyAtkScale(st);
                Assert.Greater(curBoss, 0.0);
                Assert.IsFalse(double.IsNaN(curBoss) || double.IsInfinity(curBoss));
                Assert.Greater(curMob, 0.0);
                Assert.Greater(curAtk, 0.0);
                if (st >= 27)
                {
                    // 第 4 段平滑步进（含 5 关章末锯齿峰 1.20 * 1.18/1.02 ≈ 1.39×），彻底告别 St.28+ 旧版 1.71× 死墙
                    double step = curBoss / prevBoss;
                    Assert.Less(step, 1.42, $"第 {st} 关终局 Boss 血量倍率步进过高 ({step:F3})");
                }
                prevBoss = curBoss;
            }

            // 30 关以上无尽主线任务红晶/铜钱奖励必须按关卡通胀放量（突破旧版 6000 蚊子腿上限）
            int maxDustOrGold = 0;
            for (int qIdx = 148; qIdx <= 155; qIdx++)
            {
                var q = MetaConfig.GetQuestDef(qIdx);
                Assert.IsNotNull(q);
                if (q.RewardCurrency == CurrencyType.ArcaneDust || q.RewardCurrency == CurrencyType.Gold)
                    maxDustOrGold = Math.Max(maxDustOrGold, q.RewardAmount);
                if (q.BonusCurrency == CurrencyType.ArcaneDust || q.BonusCurrency == CurrencyType.Gold)
                    maxDustOrGold = Math.Max(maxDustOrGold, q.BonusAmount);
            }
            Assert.Greater(maxDustOrGold, 6_000, "后期无尽主线任务红晶/铜钱奖励不应卡死在 6000 蚊子腿");
        }

        [Test]
        public void SixTacticalEncounters_DemonWager_Blacksmith_AndLootFrenzy_WorkCleanly()
        {
            Assert.GreaterOrEqual(GameSession.EncounterRespawnIntervalSec, 120f, "抗疲劳奇遇间隔应 >= 120 秒");

            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202646);

            // 1. 剑魔赌约（稳收灵礼 + 赌约博弈）
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            session.DebugTriggerEncounter(InkEncounterKind.DemonWager);
            Assert.IsTrue(session.TryResolveDemonWager(1, out string wMsg));
            Assert.IsFalse(string.IsNullOrEmpty(wMsg));
            Assert.Greater(session.GetCurrency(CurrencyType.SoulStone), soulBefore, "剑魔赌约无论胜负都应有魂晶保底/大奖收益");
            Assert.IsFalse(session.TryResolveDemonWager(0, out _), "同次赌约不可重复结算");

            // 2. 天工游侠（免费槽位锻造 +1）
            int totalSlotLvBefore = 0;
            for (int i = 0; i < session.Profile.SlotEnhanceLevels.Length; i++)
                totalSlotLvBefore += session.Profile.SlotEnhanceLevels[i];
            session.DebugTriggerEncounter(InkEncounterKind.MasterBlacksmith);
            Assert.IsTrue(session.TryResolveMasterBlacksmith(false, out int levelsAdded, out _));
            Assert.AreEqual(1, levelsAdded);
            int totalSlotLvAfter = 0;
            for (int i = 0; i < session.Profile.SlotEnhanceLevels.Length; i++)
                totalSlotLvAfter += session.Profile.SlotEnhanceLevels[i];
            Assert.AreEqual(totalSlotLvBefore + 1, totalSlotLvAfter);

            // 3. 墨火狂潮（+25% 攻速 Buff，到期自动干净回退）
            float spdBefore = session.Battle.Stats.AttackSpeed;
            session.DebugTriggerEncounter(InkEncounterKind.LootFrenzyPortal);
            Assert.IsTrue(session.TryActivateLootFrenzy(false, out _));
            Assert.IsTrue(session.HasLootFrenzyBuff);
            Assert.Greater(session.Battle.Stats.AttackSpeed, spdBefore + 0.20f, "墨火狂潮应真实提升 25% 攻速");

            clock.AdvanceSeconds(GameSession.EncounterFrenzyDurationFreeSec + 5);
            session.Tick(0.05f);
            Assert.IsFalse(session.HasLootFrenzyBuff);
            Assert.AreEqual(spdBefore, session.Battle.Stats.AttackSpeed, 0.001f, "狂潮到期后攻速应精确还原");
        }

        [Test]
        public void OneKeyDailyAssist_ExecutesPendingRoutineAtomically()
        {
            var clock = new ManualSimClock(1760000000L);
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202646);
            // 解锁常用日常功能以覆盖签到 + 商铺免礼 + 秘境扫荡 + 魔窟探秘 + 战令
            session.UnlockAllFeaturesForInspect();
            session.Profile.HighestStageCleared = 6;
            session.Profile.DungeonClearedTier[0] = 3;
            session.Profile.DungeonClearedTier[1] = 2;
            session.Profile.DungeonClearedTier[3] = 2;
            session.Profile.DailyDungeonLeft[0] = 2;
            session.Profile.DailyDungeonLeft[1] = 2;
            session.Profile.DailyDungeonLeft[3] = 2;

            int pendingBefore = session.CountPendingOneKeyDailyActions();
            Assert.GreaterOrEqual(pendingBefore, 3, "新一天应检测到多项待清日常");

            Assert.IsTrue(session.TryOneKeyClearDailyRoutine(out int actionsDone, out string summary));
            Assert.GreaterOrEqual(actionsDone, 3);
            Assert.IsFalse(string.IsNullOrEmpty(summary));
            Assert.IsTrue(session.Profile.SignedInToday, "一键清日常应自动完成当日签到");
            Assert.AreEqual(0, session.CountPendingOneKeyDailyActions(), "一键清完后待办日常应归零");
        }

        [Test]
        public void TwentyPlayerWeekendCup_And_FriendSpiritAssist_WorkAndExpireCleanly()
        {
            // 2026-12-12 12:00 UTC+8 is Saturday
            long satUtc = new DateTimeOffset(2026, 12, 12, 12, 0, 0, TimeSpan.FromHours(8)).ToUnixTimeSeconds();
            var clock = new ManualSimClock(satUtc);
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202646);

            // 1. 镇魔杯榜自动组建 20 人同段位小组
            session.Profile.GuildBossBestDamage = 200_000;
            var cupEntries = session.GetLeaderboardEntries(2, out int myCupRank, out _);
            Assert.AreEqual(20, cupEntries.Count, "周末镇魔杯必须组建 20 人同段位分组赛");
            Assert.GreaterOrEqual(myCupRank, 1);
            Assert.LessOrEqual(myCupRank, 20);

            int jadeBefore = session.GetCurrency(CurrencyType.Jade);
            int ticketsBefore = session.GetCurrency(CurrencyType.SummonTicket);
            int wingCountBefore = session.GetOwnedWingCount();
            Assert.IsTrue(session.TryClaimWeekendCupReward(out string cupMsg));
            Assert.IsTrue(cupMsg.Contains("羽魂"), $"领奖摘要应展示羽魂奖励: {cupMsg}");
            Assert.Greater(session.GetCurrency(CurrencyType.Jade), jadeBefore);
            Assert.Greater(session.GetCurrency(CurrencyType.SummonTicket), ticketsBefore);
            Assert.GreaterOrEqual(session.GetOwnedWingCount(), wingCountBefore + 1, "首次领周末杯羽魂奖应解锁 1★ 灵翼");

            // 2. 好友借剑灵助战：+12% 攻/血 + 15% 首领伤，20 分钟后干净还原，次日恢复 3 次
            int atkBefore = session.Battle.Stats.Attack;
            int hpBefore = session.Battle.Stats.MaxHp;
            float bossDmgBefore = session.Battle.Stats.BossDamageBonus;
            Assert.AreEqual(3, session.DailyFriendAssistLeft);

            Assert.IsTrue(session.TryActivateFriendSpiritAssist("青莲剑仙", false, out string assistMsg));
            Assert.IsTrue(session.HasFriendAssistBuff);
            Assert.AreEqual("青莲剑仙", session.FriendAssistHelperName);
            Assert.AreEqual(2, session.DailyFriendAssistLeft);
            Assert.Greater(session.Battle.Stats.Attack, atkBefore);
            Assert.Greater(session.Battle.Stats.MaxHp, hpBefore);
            Assert.AreEqual(bossDmgBefore + 0.15f, session.Battle.Stats.BossDamageBonus, 0.001f);
            Assert.IsFalse(string.IsNullOrEmpty(assistMsg));

            // 20 分钟后到期自动回退
            clock.AdvanceSeconds(GameSession.FriendAssistDurationSec + 5);
            session.Tick(0.05f);
            Assert.IsFalse(session.HasFriendAssistBuff);
            Assert.AreEqual(atkBefore, session.Battle.Stats.Attack, "借灵助战到期后攻击应精确还原");
            Assert.AreEqual(hpBefore, session.Battle.Stats.MaxHp, "借灵助战到期后生命应精确还原");
            Assert.AreEqual(bossDmgBefore, session.Battle.Stats.BossDamageBonus, 0.001f);

            // 用满今日 3 次后拦截，跨日重置恢复 3 次
            Assert.IsTrue(session.TryActivateFriendSpiritAssist("太虚剑圣", false, out _));
            Assert.IsTrue(session.TryActivateFriendSpiritAssist("九幽刀魔", true, out _));
            Assert.AreEqual(0, session.DailyFriendAssistLeft);
            Assert.IsFalse(session.TryActivateFriendSpiritAssist("孤月侠客", false, out _));

            clock.AdvanceDays(1);
            session.Tick(0.05f);
            Assert.AreEqual(3, session.DailyFriendAssistLeft, "跨日重置后好友借剑灵次数应恢复 3 次");
        }

        [Test]
        public void LaunchOps_CloudGiftCodes_SystemMailbox_AdUnitSplit_And_ZeroTextDrift()
        {
            // 1. 零文案漂移：境界说明必须与 36 阶实表 100% 对齐
            GameSession.GetGuideOnboardingInfo(GuideTopic.Realm, out _, out _, out _, out string realmDetail);
            StringAssert.Contains("36 重", realmDetail, "境界说明必须明确为 36 重，杜绝 24 重文案漂移");

            // 2. 分场景独立广告位热配路由 + 1004 无填充识别
            var cfg = LiveOpsConfigPayload.CreateSafeDefault();
            cfg.ads.defaultUnitId = "adunit-default";
            cfg.ads.battlePassUnitId = "adunit-bp";
            cfg.ads.encounterUnitId = "adunit-enc";
            cfg.ads.bossBlessingUnitId = "adunit-boss";
            cfg.ads.lockedReforgeUnitId = "adunit-lockref";
            cfg.giftCodes = new[]
            {
                new LiveOpsGiftCodeDef
                {
                    code = "XHS888",
                    title = "小红书专属礼",
                    expiresAt = "2027-12-31T23:59:59+08:00",
                    rewards = new[] { new LiveOpsRewardItem { itemId = "jade", qty = 188 } }
                },
                new LiveOpsGiftCodeDef
                {
                    code = "EXPIRED001",
                    title = "过期测试码",
                    expiresAt = "2020-01-01T00:00:00+08:00",
                    rewards = new[] { new LiveOpsRewardItem { itemId = "jade", qty = 99 } }
                }
            };
            cfg.mails = new[]
            {
                new LiveOpsMailDef
                {
                    id = "mail_patch_comp_v1",
                    title = "维护补偿礼",
                    sender = "墨韵掌教",
                    body = "感谢少侠支持！",
                    expiresAt = "2027-12-31T23:59:59+08:00",
                    rewards = new[] { new LiveOpsRewardItem { itemId = "soul_stone", qty = 50 } }
                }
            };

            Assert.AreEqual("adunit-bp", LiveOpsEvaluator.ResolveAdUnitId(cfg, "battlepass_premium"));
            Assert.AreEqual("adunit-enc", LiveOpsEvaluator.ResolveAdUnitId(cfg, "encounter_pig_double"));
            Assert.AreEqual("adunit-boss", LiveOpsEvaluator.ResolveAdUnitId(cfg, "boss_blessing"));
            Assert.AreEqual("adunit-lockref", LiveOpsEvaluator.ResolveAdUnitId(cfg, "locked_reforge"));
            Assert.IsTrue(LiveOpsEvaluator.IsAdNoFillError(1004, ""));
            Assert.IsFalse(LiveOpsEvaluator.IsAdNoFillError(0, "ok"));

            // 3. 云端热配兑换码 + 去重 + 过期拦截
            long nowUtc = new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.FromHours(8)).ToUnixTimeSeconds();
            var clock = new ManualSimClock(nowUtc);
            var session = new GameSession(SaveData.CreateFresh(clock.UtcNowSeconds, clock.LocalDayKeyUtc8), clock, 202647);
            session.ApplyLiveOpsConfig(cfg, nowUtc, "1.0.47");

            int jadeBefore = session.GetCurrency(CurrencyType.Jade);
            Assert.IsTrue(session.TryRedeemGiftCode("xhs888", out string okMsg));
            Assert.AreEqual(jadeBefore + 188, session.GetCurrency(CurrencyType.Jade));
            StringAssert.Contains("小红书专属礼", okMsg);
            Assert.IsFalse(session.TryRedeemGiftCode("XHS888", out _), "同账号不可重复领取同一云端密令");
            Assert.IsFalse(session.TryRedeemGiftCode("EXPIRED001", out _), "已过期云端密令必须被拦截");

            // 4. 飞鸽传书系统邮件箱（云端补偿邮件一键全领 + 防重领）
            Assert.AreEqual(1, session.GetUnclaimedSystemMailCount());
            int soulBefore = session.GetCurrency(CurrencyType.SoulStone);
            Assert.IsTrue(session.TryClaimAllSystemMails(out int mailCnt, out _));
            Assert.AreEqual(1, mailCnt);
            Assert.AreEqual(soulBefore + 50, session.GetCurrency(CurrencyType.SoulStone));
            Assert.AreEqual(0, session.GetUnclaimedSystemMailCount());
            Assert.IsFalse(session.TryClaimSystemMail("mail_patch_comp_v1", out _), "已领邮件不得重复领奖");
        }
    }
}
