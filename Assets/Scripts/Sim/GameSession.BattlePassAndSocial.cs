using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    public sealed class BattlePassTierDef
    {
        public int Level; // 1..14
        public int ReqXp;
        public CurrencyType FreeCur;
        public int FreeAmt;
        public CurrencyType PremCur;
        public int PremAmt;
    }

    public sealed class LeaderboardEntry
    {
        public int Rank;
        public string Name;
        public string Title;
        public int Power;
        public int Stage;
        public int DemonDamage;
        public bool IsRealPlayer;
        public bool IsSelf;
    }

    /// <summary>
    /// Sprint 3 长线留存与纯 IAA 运营闭环领域（GameSession.BattlePassAndSocial）：
    /// 1. 14 日循环【IAA 侠客战令 · 墨韵令】（免费线 + 观影 3 次永久解锁本季全部 14 阶 3× 尊享线 + 一键全领）；
    /// 2. 云端真实全服 Top-30 天榜（战力榜 / 推关榜 / 周末镇魔杯）缓存与透明补位；
    /// 3. 微信「我的小程序」每日回访礼 + 高品神装每日炫耀分享礼（100% 合规纯 IAA）。
    /// </summary>
    public sealed partial class GameSession
    {
        // ==================== 1. 14 日循环 IAA 侠客战令（墨韵令） ====================

        public const int BattlePassCycleDays = 14;
        public const int BattlePassXpPerLevel = 100;
        public const int BattlePassPremiumAdGoal = 3;

        public static readonly BattlePassTierDef[] BattlePassTiers =
        {
            new BattlePassTierDef { Level = 1,  ReqXp = 0,    FreeCur = CurrencyType.SoulStone,     FreeAmt = 30,  PremCur = CurrencyType.SoulStone,     PremAmt = 90 },
            new BattlePassTierDef { Level = 2,  ReqXp = 100,  FreeCur = CurrencyType.ArcaneDust,    FreeAmt = 240, PremCur = CurrencyType.ArcaneDust,    PremAmt = 720 },
            new BattlePassTierDef { Level = 3,  ReqXp = 200,  FreeCur = CurrencyType.EnhanceStone,  FreeAmt = 6,   PremCur = CurrencyType.EnhanceStone,  PremAmt = 18 },
            new BattlePassTierDef { Level = 4,  ReqXp = 300,  FreeCur = CurrencyType.Jade,          FreeAmt = 60,  PremCur = CurrencyType.Jade,          PremAmt = 180 },
            new BattlePassTierDef { Level = 5,  ReqXp = 400,  FreeCur = CurrencyType.SummonTicket,  FreeAmt = 1,   PremCur = CurrencyType.SummonTicket,  PremAmt = 3 },
            new BattlePassTierDef { Level = 6,  ReqXp = 500,  FreeCur = CurrencyType.TalentScroll,  FreeAmt = 16,  PremCur = CurrencyType.TalentScroll,  PremAmt = 48 },
            new BattlePassTierDef { Level = 7,  ReqXp = 600,  FreeCur = CurrencyType.SoulStone,     FreeAmt = 50,  PremCur = CurrencyType.SoulStone,     PremAmt = 150 },
            new BattlePassTierDef { Level = 8,  ReqXp = 700,  FreeCur = CurrencyType.DungeonTicket, FreeAmt = 1,   PremCur = CurrencyType.DungeonTicket, PremAmt = 3 },
            new BattlePassTierDef { Level = 9,  ReqXp = 800,  FreeCur = CurrencyType.EnhanceStone,  FreeAmt = 10,  PremCur = CurrencyType.EnhanceStone,  PremAmt = 30 },
            new BattlePassTierDef { Level = 10, ReqXp = 900,  FreeCur = CurrencyType.SummonTicket,  FreeAmt = 2,   PremCur = CurrencyType.SummonTicket,  PremAmt = 5 },
            new BattlePassTierDef { Level = 11, ReqXp = 1000, FreeCur = CurrencyType.ArcaneDust,    FreeAmt = 480, PremCur = CurrencyType.ArcaneDust,    PremAmt = 1440 },
            new BattlePassTierDef { Level = 12, ReqXp = 1100, FreeCur = CurrencyType.Jade,          FreeAmt = 120, PremCur = CurrencyType.Jade,          PremAmt = 360 },
            new BattlePassTierDef { Level = 13, ReqXp = 1200, FreeCur = CurrencyType.SoulStone,     FreeAmt = 80,  PremCur = CurrencyType.SoulStone,     PremAmt = 240 },
            new BattlePassTierDef { Level = 14, ReqXp = 1300, FreeCur = CurrencyType.SummonTicket,  FreeAmt = 3,   PremCur = CurrencyType.SummonTicket,  PremAmt = 8 },
        };

        public int BattlePassSeasonIndex => Math.Max(1, ((GetAccountAgeDay() - 1) / BattlePassCycleDays) + 1);
        public int BattlePassDayInSeason => ((GetAccountAgeDay() - 1) % BattlePassCycleDays) + 1;
        public int BattlePassDaysLeft => Math.Max(1, BattlePassCycleDays - BattlePassDayInSeason + 1);

        public void EnsureBattlePassSeasonSynced()
        {
            int curSeason = BattlePassSeasonIndex;
            int savedSeason = Profile.GetExtInt("bp_season", 0);
            if (savedSeason == curSeason) return;
            Profile.SetExtInt("bp_season", curSeason, monotonicMax: false);
            Profile.SetExtInt("bp_xp", 0, monotonicMax: false);
            Profile.SetExtInt("bp_free_mask", 0, monotonicMax: false);
            Profile.SetExtInt("bp_prem_mask", 0, monotonicMax: false);
            Profile.SetExtInt("bp_prem_ads", 0, monotonicMax: false);
        }

        public int BattlePassXp
        {
            get { EnsureBattlePassSeasonSynced(); return Math.Max(0, Profile.GetExtInt("bp_xp", 0)); }
        }

        public int BattlePassLevel => Math.Clamp(1 + BattlePassXp / BattlePassXpPerLevel, 1, BattlePassTiers.Length);
        public int BattlePassPremiumAdCount
        {
            get { EnsureBattlePassSeasonSynced(); return Math.Clamp(Profile.GetExtInt("bp_prem_ads", 0), 0, BattlePassPremiumAdGoal); }
        }
        public bool IsBattlePassPremiumUnlocked => BattlePassPremiumAdCount >= BattlePassPremiumAdGoal;

        public void AddBattlePassXp(int amount)
        {
            if (amount <= 0) return;
            EnsureBattlePassSeasonSynced();
            int next = Math.Min(BattlePassTiers.Length * BattlePassXpPerLevel, BattlePassXp + amount);
            Profile.SetExtInt("bp_xp", next, monotonicMax: false);
        }

        public bool IsBattlePassTierClaimed(int level, bool premium)
        {
            EnsureBattlePassSeasonSynced();
            if (level < 1 || level > BattlePassTiers.Length) return false;
            int mask = Profile.GetExtInt(premium ? "bp_prem_mask" : "bp_free_mask", 0);
            return (mask & (1 << (level - 1))) != 0;
        }

        public bool CanClaimBattlePassTier(int level, bool premium)
        {
            if (level < 1 || level > BattlePassTiers.Length) return false;
            if (BattlePassLevel < level) return false;
            if (premium && !IsBattlePassPremiumUnlocked) return false;
            return !IsBattlePassTierClaimed(level, premium);
        }

        public bool HasAnyBattlePassReward()
        {
            for (int lv = 1; lv <= BattlePassTiers.Length; lv++)
            {
                if (CanClaimBattlePassTier(lv, false) || CanClaimBattlePassTier(lv, true))
                    return true;
            }
            return false;
        }

        public bool TryWatchBattlePassPremiumAd(out bool unlockedNow)
        {
            EnsureBattlePassSeasonSynced();
            unlockedNow = false;
            if (IsBattlePassPremiumUnlocked) return false;
            int next = Math.Min(BattlePassPremiumAdGoal, BattlePassPremiumAdCount + 1);
            Profile.SetExtInt("bp_prem_ads", next, monotonicMax: false);
            RecordAdWatched("battlepass_premium");
            AddBattlePassXp(30); // 每次观影同时助推 +30 战令经验！
            unlockedNow = next >= BattlePassPremiumAdGoal;
            PushLog(unlockedNow
                ? $"★ 【墨韵尊享战令】第 {BattlePassSeasonIndex} 季全解锁！14 阶 3× 豪礼任君领取！"
                : $"【墨韵尊享战令】观影激活进度 {next}/{BattlePassPremiumAdGoal}（再赠战令经验 +30）");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public bool TryClaimBattlePassTier(int level, bool premium)
        {
            if (!CanClaimBattlePassTier(level, premium)) return false;
            var def = BattlePassTiers[level - 1];
            CurrencyType cur = premium ? def.PremCur : def.FreeCur;
            int amt = ScaleDailyCurrencyIfNeeded(cur, premium ? def.PremAmt : def.FreeAmt);
            string key = premium ? "bp_prem_mask" : "bp_free_mask";
            int mask = Profile.GetExtInt(key, 0) | (1 << (level - 1));
            Profile.SetExtInt(key, mask, monotonicMax: false);
            AddCurrency(cur, amt);
            if (premium && level == BattlePassTiers.Length)
            {
                // 14 日墨韵战令 Lv.14 尊享终极大奖：必得传说仙翼【赤焰焚天翼】（已有则转羽魂 ×15 升星！）
                GrantWingOrShards(1, 15, true);
                PushLog($"★ 战令满阶尊享大奖：【赤焰焚天翼】+ {cur} ×{amt:N0}！");
            }
            else
            {
                PushLog($"领取【墨韵战令】Lv.{level} {(premium ? "尊享" : "免费")}礼：{cur} ×{amt:N0}");
            }
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public bool TryClaimAllBattlePassRewards(out int claimedCount)
        {
            claimedCount = 0;
            for (int lv = 1; lv <= BattlePassTiers.Length; lv++)
            {
                if (CanClaimBattlePassTier(lv, false) && TryClaimBattlePassTier(lv, false)) claimedCount++;
                if (CanClaimBattlePassTier(lv, true) && TryClaimBattlePassTier(lv, true)) claimedCount++;
            }
            return claimedCount > 0;
        }

        // ==================== 2. 云端真实全服 Top-30 天榜 & 周末镇魔杯 ====================

        readonly List<LeaderboardEntry>[] _cloudLeaderboards =
        {
            new List<LeaderboardEntry>(), // 0: 战力天榜
            new List<LeaderboardEntry>(), // 1: 推关天榜
            new List<LeaderboardEntry>(), // 2: 镇魔杯榜
        };
        readonly int[] _cloudLeaderboardMyRank = { 0, 0, 0 };
        readonly int[] _cloudLeaderboardRealCount = { 0, 0, 0 };
        bool _cloudWeekendCupFlag;

        /// <summary>北京时间周六/周日自动开启【周末镇魔杯】，讨伐镇魔试炼可领周末杯赛豪礼！</summary>
        public bool IsWeekendDemonCupActive
        {
            get
            {
                if (_cloudWeekendCupFlag) return true;
                var utc8 = DateTimeOffset.FromUnixTimeSeconds(Clock.UtcNowSeconds).ToOffset(TimeSpan.FromHours(8));
                return utc8.DayOfWeek == DayOfWeek.Saturday || utc8.DayOfWeek == DayOfWeek.Sunday;
            }
        }

        public int CurrentIsoWeekKeyUtc8
        {
            get
            {
                var utc8 = DateTimeOffset.FromUnixTimeSeconds(Clock.UtcNowSeconds).ToOffset(TimeSpan.FromHours(8));
                int daysSinceEpoch = (int)(utc8.Date - new DateTime(1970, 1, 5)).TotalDays; // 1970-01-05 is Monday
                return Math.Max(1, daysSinceEpoch / 7);
            }
        }

        public bool IsWeekendCupRewardClaimed =>
            Profile.GetExtInt("weekend_cup_claimed_week", 0) == CurrentIsoWeekKeyUtc8;

        public bool CanClaimWeekendCupReward =>
            IsWeekendDemonCupActive && !IsWeekendCupRewardClaimed && Profile.GuildBossBestDamage > 0;

        /// <summary>20人同段位【周末镇魔杯】四档名次阶梯奖励（羽魂 + 唤灵符 + 灵玉 + 魂晶 + 战令经验）。</summary>
        public static void GetWeekendCupTierInfo(int rank, out string tierName, out int wingShards, out int summonTickets, out int jade, out int soulStone, out int bpXp)
        {
            soulStone = 40;
            if (rank <= 1)
            {
                tierName = "魁首";
                wingShards = 15;
                summonTickets = 3;
                jade = 300;
                bpXp = 80;
            }
            else if (rank <= 3)
            {
                tierName = "三甲";
                wingShards = 10;
                summonTickets = 2;
                jade = 220;
                bpXp = 60;
            }
            else if (rank <= 10)
            {
                tierName = "十强";
                wingShards = 6;
                summonTickets = 1;
                jade = 160;
                bpXp = 50;
            }
            else
            {
                tierName = "入围";
                wingShards = 3;
                summonTickets = 1;
                jade = 120;
                bpXp = 40;
            }
        }

        public bool TryClaimWeekendCupReward(out string summary)
        {
            summary = "";
            if (!IsWeekendDemonCupActive) { summary = "每周六、周日开启【周末镇魔杯】领奖"; return false; }
            if (IsWeekendCupRewardClaimed) { summary = "本周末镇魔杯豪礼已领取"; return false; }
            if (Profile.GuildBossBestDamage <= 0) { summary = "请先前往【妖窟秘境 · 镇魔试炼】打出 1 次伤害记录"; return false; }

            GetLeaderboardEntries(2, out int myRank, out _);
            GetWeekendCupTierInfo(myRank, out string tierName, out int wingShards, out int tickets, out int jade, out int soul, out int bpXp);

            Profile.SetExtInt("weekend_cup_claimed_week", CurrentIsoWeekKeyUtc8, monotonicMax: false);
            AddCurrency(CurrencyType.SoulStone, soul);
            AddCurrency(CurrencyType.Jade, jade);
            AddCurrency(CurrencyType.SummonTicket, tickets);
            AddBattlePassXp(bpXp);
            int targetWingId = GetActiveWingId() >= 0 ? GetActiveWingId() : 0;
            GrantWingOrShards(targetWingId, wingShards, emitLog: false);

            summary = $"周末镇魔杯【#{myRank}·{tierName}】到账！羽魂+{wingShards} · 唤灵符+{tickets} · 灵玉+{jade} · 魂晶+{soul}";
            PushLog($"★ {summary}");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public void SetCloudLeaderboard(int boardIdx, List<LeaderboardEntry> entries, int myRank, bool isWeekendCup)
        {
            int idx = Math.Clamp(boardIdx, 0, 2);
            _cloudLeaderboards[idx].Clear();
            int realCnt = 0;
            if (entries != null)
            {
                for (int i = 0; i < entries.Count && i < 30; i++)
                {
                    if (entries[i] != null)
                    {
                        _cloudLeaderboards[idx].Add(entries[i]);
                        if (entries[i].IsRealPlayer) realCnt++;
                    }
                }
            }
            _cloudLeaderboardRealCount[idx] = realCnt;
            _cloudLeaderboardMyRank[idx] = Math.Max(0, myRank);
            _cloudWeekendCupFlag = isWeekendCup;
        }

        public int GetCloudLeaderboardRealCount(int boardIdx)
            => _cloudLeaderboardRealCount[Math.Clamp(boardIdx, 0, 2)];

        public List<LeaderboardEntry> GetLeaderboardEntries(int boardIdx, out int myDisplayRank, out int realCount)
        {
            int idx = Math.Clamp(boardIdx, 0, 2);
            realCount = _cloudLeaderboardRealCount[idx];
            var result = new List<LeaderboardEntry>(30);
            for (int i = 0; i < _cloudLeaderboards[idx].Count; i++)
                result.Add(_cloudLeaderboards[idx][i]);

            // 战力/推关榜至少 10 席基准榜；镇魔杯榜自动组建【20 人同段位分组赛】，绝不冒充真人！
            int targetSize = idx == 2 ? 20 : 10;
            int myPwr = Math.Max(Battle.Stats.TotalPower, Profile.HighestPower);
            int myStage = Math.Max(1, Math.Max(Battle.StageIndex, Profile.HighestStageCleared));
            int myDmg = Math.Max(0, Profile.GuildBossBestDamage);
            bool hasSelf = false;
            for (int i = 0; i < result.Count; i++) if (result[i].IsSelf) hasSelf = true;
            if (!hasSelf)
            {
                result.Add(new LeaderboardEntry
                {
                    Rank = _cloudLeaderboardMyRank[idx] > 0 ? _cloudLeaderboardMyRank[idx] : result.Count + 1,
                    Name = "墨羽侠客（我）",
                    Title = $"{CurrentRealm.Name} · {SkillAndTalentConfig.SpecNames[Math.Clamp(Profile.ActiveSpecIndex, 0, 2)]}",
                    Power = myPwr,
                    Stage = myStage,
                    DemonDamage = myDmg,
                    IsRealPlayer = true,
                    IsSelf = true
                });
            }

            string[] phantomNames =
            {
                "太虚剑圣", "九幽刀魔", "青莲剑仙", "玄冰宗师", "沧澜散人",
                "赤焰枪王", "孤月侠客", "白眉道长", "墨雪剑客", "破军统领",
                "流云剑主", "紫霄真人", "天枢阁主", "赤霞仙子", "寒潭剑影",
                "焚天戟神", "幽篁隐士", "霜华游侠", "丹青墨客", "惊鸿刀客"
            };
            float[] pwrRatios =
            {
                1.62f, 1.48f, 1.36f, 1.26f, 1.18f,
                1.11f, 1.05f, 0.99f, 0.94f, 0.89f,
                0.84f, 0.79f, 0.75f, 0.70f, 0.66f,
                0.62f, 0.58f, 0.54f, 0.50f, 0.46f
            };
            int dmgAnchor = myDmg > 0 ? myDmg : Math.Max(25000, myPwr * 4);
            for (int k = 0; result.Count < targetSize && k < phantomNames.Length; k++)
            {
                float ratio = idx == 2 ? pwrRatios[k] : (2.60f - k * 0.22f);
                ratio = Math.Max(0.45f, ratio);
                int rPwr = Math.Max(1500, (int)Math.Round(Math.Max(3000, myPwr) * ratio));
                int rStage = Math.Max(1, myStage + (5 - k));
                int rDmg = Math.Max(8000, (int)Math.Round(dmgAnchor * ratio));
                result.Add(new LeaderboardEntry
                {
                    Rank = k + 1,
                    Name = phantomNames[k],
                    Title = idx == 2
                        ? $"同段位小组 · {SkillAndTalentConfig.SpecNames[k % 3]}"
                        : $"宗师幻影 · {SkillAndTalentConfig.SpecNames[k % 3]}",
                    Power = rPwr,
                    Stage = rStage,
                    DemonDamage = rDmg,
                    IsRealPlayer = false,
                    IsSelf = false
                });
            }

            result.Sort((a, b) =>
            {
                int cmp = idx == 0 ? b.Power.CompareTo(a.Power)
                        : (idx == 1 ? b.Stage.CompareTo(a.Stage) : b.DemonDamage.CompareTo(a.DemonDamage));
                return cmp != 0 ? cmp : b.Power.CompareTo(a.Power);
            });

            myDisplayRank = _cloudLeaderboardMyRank[idx];
            for (int i = 0; i < result.Count; i++)
            {
                result[i].Rank = i + 1;
                if (result[i].IsSelf && myDisplayRank <= 0) myDisplayRank = i + 1;
            }
            if (myDisplayRank <= 0) myDisplayRank = result.Count + 1;
            return result;
        }

        // ==================== 2.5 江湖互助 · 好友借剑灵助战（异步轻社交） ====================

        public const int DailyFriendAssistMax = 3;
        public const int FriendAssistDurationSec = 1200; // 20 分钟全局攻血 +12% · 首领伤 +15%

        public int DailyFriendAssistUsed => Profile.GetExtInt("daily_friend_assist_used", 0);
        public int DailyFriendAssistLeft => Math.Max(0, DailyFriendAssistMax - DailyFriendAssistUsed);
        public string FriendAssistHelperName { get; private set; } = "";

        public long FriendAssistLeftSec
        {
            get
            {
                int until = Profile.GetExtInt("friend_assist_until", 0);
                if (until <= 0) return 0;
                return Math.Max(0, until - Clock.UtcNowSeconds);
            }
        }

        public bool HasFriendAssistBuff => FriendAssistLeftSec > 0;

        public bool TryActivateFriendSpiritAssist(string helperName, bool fromShareBonus, out string summary)
        {
            summary = "";
            if (DailyFriendAssistLeft <= 0)
            {
                summary = "今日借剑灵助战次数已满（3/3），明日零点重置！";
                return false;
            }

            string cleanHelper = string.IsNullOrWhiteSpace(helperName) ? "江湖豪侠" : helperName.Trim();
            FriendAssistHelperName = cleanHelper;
            Profile.AddExtInt("daily_friend_assist_used", 1, monotonicMax: false);
            Profile.SetExtInt("friend_assist_until", (int)(Clock.UtcNowSeconds + FriendAssistDurationSec), monotonicMax: false);

            int soulGain = fromShareBonus ? 30 : 20;
            AddCurrency(CurrencyType.SoulStone, soulGain);
            AddBattlePassXp(20);
            SyncEncounterBuffState();

            summary = $"借得【{cleanHelper}】剑灵助战 20 分钟！攻血+12% · 王伤+15% · 互赠魂晶+{soulGain}";
            PushLog($"★ 【江湖互助】{summary}");
            CommitMutation(MutationPresets.CombatGrowth);
            return true;
        }

        // ==================== 3. 微信「我的小程序」回访礼 & 神装炫耀分享礼 ====================

        public const int DailyGearShareCap = 3;
        public bool EnteredFromWeChatRevisit { get; private set; }
        public int LastWeChatLaunchScene { get; private set; }

        /// <summary>由 GameApp 启动时传入微信小游戏真实 scene 值（1104=我的小程序 / 1089=最近使用下拉 / 1103=发现栏 / 1001=发现入口）。</summary>
        public void NotifyWeChatLaunchScene(int sceneCode)
        {
            LastWeChatLaunchScene = sceneCode;
            if (sceneCode == 1104 || sceneCode == 1089 || sceneCode == 1103 || sceneCode == 1001 || sceneCode == 1023)
                EnteredFromWeChatRevisit = true;
        }

        public bool IsWeChatRevisitClaimedToday => Profile.GetExtInt("daily_wx_revisit_claimed", 0) > 0;
        public bool CanClaimWeChatRevisitBonus => EnteredFromWeChatRevisit && !IsWeChatRevisitClaimedToday;

        public bool TryClaimWeChatRevisitBonus(out string summary)
        {
            summary = "";
            if (IsWeChatRevisitClaimedToday)
            {
                summary = "今日「我的小程序」回访礼已领取，明日下拉回访再领！";
                return false;
            }
            if (!EnteredFromWeChatRevisit)
            {
                summary = "从微信下拉「我的小程序」或最近使用进入游戏，即可免费领今日回访豪礼！";
                return false;
            }
            Profile.SetExtInt("daily_wx_revisit_claimed", 1, monotonicMax: false);
            AddCurrency(CurrencyType.SoulStone, 50);
            AddCurrency(CurrencyType.Jade, 40);
            AddBattlePassXp(30);
            summary = "回访豪礼到账！魂晶 +50 · 灵玉 +40 · 战令经验 +30";
            PushLog($"★ 【我的小程序回访礼】{summary}");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public int DailyGearShareUsed => Profile.GetExtInt("daily_gear_share_count", 0);
        public int DailyGearShareLeft => Math.Max(0, DailyGearShareCap - DailyGearShareUsed);

        public bool TryClaimGearShareReward(string equipName, out int soulGain, out int jadeGain, out string summary)
        {
            soulGain = 0;
            jadeGain = 0;
            summary = "";
            if (DailyGearShareLeft <= 0)
            {
                summary = "今日神装炫耀分享奖励已领满（3/3），明日零点重置！";
                return false;
            }
            Profile.AddExtInt("daily_gear_share_count", 1, monotonicMax: false);
            soulGain = 20;
            jadeGain = 15;
            AddCurrency(CurrencyType.SoulStone, soulGain);
            AddCurrency(CurrencyType.Jade, jadeGain);
            AddBattlePassXp(20);
            summary = $"炫耀【{equipName}】成功！获 魂晶+{soulGain} · 灵玉+{jadeGain}（今日余 {DailyGearShareLeft}/{DailyGearShareCap} 次）";
            PushLog($"★ {summary}");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }
    }
}
