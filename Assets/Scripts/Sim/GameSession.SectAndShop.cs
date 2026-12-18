using System;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 宗门签到、离线聚灵、激励特权/自动减负、首次迎新引导、成就/7日与每日坊市领域（GameSession.SectAndShop）。
    /// </summary>
    public sealed partial class GameSession
    {
        // ==================== 宗门签到与离线聚灵 ====================

        public bool TryClaimDailySignIn()
        {
            if (Profile.SignedInToday) return false;
            int idx = Profile.SignInDaysClaimed % MetaConfig.SignInRewards.Length;
            var r = MetaConfig.SignInRewards[idx];
            int scaledAmt = ScaleDailyCurrencyIfNeeded(r.Cur, r.Amount);
            AddCurrency(r.Cur, scaledAmt);
            Profile.SignedInToday = true;
            Profile.SignInDaysClaimed++;
            AddBattlePassXp(30);
            EmitMeta(MetaEventType.SignInClaimed, Profile.SignInDaysClaimed, scaledAmt, r.Label);
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        public bool ClaimOfflineReward(bool doubleByAd)
        {
            if (PendingOfflineReward == null || !PendingOfflineReward.HasReward) return false;
            float mult = (doubleByAd ? 2f : 1f) * Math.Clamp(LiveOpsOfflineMult, 0.5f, 3.0f);
            int gold = Math.Max(1, (int)Math.Round(PendingOfflineReward.Gold * mult));
            int dust = Math.Max(1, (int)Math.Round(PendingOfflineReward.ArcaneDust * mult));
            int soul = Math.Max(1, (int)Math.Round(PendingOfflineReward.SoulStone * mult));
            int exp = Math.Max(1, (int)Math.Round(PendingOfflineReward.HeroExp * mult));
            AddCurrency(CurrencyType.Gold, gold);
            AddCurrency(CurrencyType.ArcaneDust, dust);
            AddCurrency(CurrencyType.SoulStone, soul);
            Battle.GrantBonusExp(exp);

            EmitMeta(MetaEventType.OfflineClaimed, gold, dust);
            PendingOfflineReward = null;
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        // ==================== 全 IAA 特权、战斗倍速（每日限时+2次封顶全天）与自动挂机减负 ====================

        public const int SpeedAdWindowSec = 1200; // 单次观影解锁 20 分钟 2.0×（当日第 2 次升今日全天，次日零点重置）

        public void RecordAdWatched(string sceneId)
        {
            Profile.TotalAdWatches++;
            Battle.HighGradeAffixBonus = Profile.TotalAdWatches >= 100;
            Profile.AddExtInt("daily_ad_watches", 1, monotonicMax: false);
            if (sceneId == "auto_privilege")
            {
                int spAds = Profile.AddExtInt("daily_speed_ads", 1, monotonicMax: false);
                if (spAds == 1)
                    Profile.SpeedPrivilegeUntilUtcSec = Math.Max(Clock.UtcNowSeconds, Profile.SpeedPrivilegeUntilUtcSec) + SpeedAdWindowSec;
                else
                    Profile.SpeedPrivilegeUntilUtcSec = Math.Max(Clock.UtcNowSeconds, Profile.SpeedPrivilegeUntilUtcSec) + 86400;
            }
            EmitMeta(MetaEventType.AdPrivilegeGained, Profile.TotalAdWatches, TodayAdWatches, sceneId);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
        }

        /// <summary>纯 IAA 黄金模型：当日观影满 2 次升今日全天 2.0×（次日零点重置），或在单次 20 分钟限时窗内生效；绝不 3 次永久免费丢掉 179 天头号变现位！</summary>
        public bool HasSpeed2xPrivilege => DailySpeedAdWatches >= 2 || Clock.UtcNowSeconds < Profile.SpeedPrivilegeUntilUtcSec;

        /// <summary>返回剩余秒数：-1 表示今日已看满 2 次畅享今日全天 2×，0 表示未激活，>0 表示限时窗口剩余秒数。</summary>
        public long GetSpeed2xPrivilegeLeftSec()
        {
            if (DailySpeedAdWatches >= 2) return -1;
            return Math.Max(0, Profile.SpeedPrivilegeUntilUtcSec - Clock.UtcNowSeconds);
        }

        /// <summary>特权期间可切换的最高倍速（境界 18 阶起升级 2.5× 极速档，其余为 2.0×）。</summary>
        public float MaxUnlockedBattleSpeed => Profile.RealmLevel >= 18 ? 2.5f : 2.0f;

        public bool TryToggleBattleSpeed2x(out bool needsPrivilege)
        {
            needsPrivilege = false;
            if (Profile.AutoSettings.SpeedScale >= 1.5f)
            {
                ApplyAutoSettings(s => s.SpeedScale = 1.0f);
                return true;
            }
            if (!HasSpeed2xPrivilege)
            {
                needsPrivilege = true;
                return false;
            }
            float target = MaxUnlockedBattleSpeed;
            ApplyAutoSettings(s => s.SpeedScale = target);
            return true;
        }

        public bool IsAutoModuleUnlocked(AutoModuleId id, out string unlockHint)
        {
            bool inspectAll = _allSkillsUnlockedForInspect;
            switch (id)
            {
                case AutoModuleId.AutoSalvageWorse:
                    unlockHint = "开局已解锁";
                    return true;
                case AutoModuleId.AutoClaimQuest:
                    unlockHint = "通关第 2 关解锁";
                    return inspectAll || Profile.HighestStageCleared >= 2;
                case AutoModuleId.AutoSoulBoost:
                    unlockHint = "3关 / 树4级解锁";
                    return inspectAll || Profile.HighestStageCleared >= 3 || Profile.ForgeLevel >= 4;
                case AutoModuleId.AutoEquipBetter:
                    unlockHint = "4关 / 树5级解锁";
                    return inspectAll || Profile.HighestStageCleared >= 4 || Profile.ForgeLevel >= 5;
                case AutoModuleId.AutoChallengeBoss:
                    unlockHint = "5关 / 树6级解锁";
                    return inspectAll || Profile.HighestStageCleared >= 5 || Profile.ForgeLevel >= 6;
                default:
                    unlockHint = "";
                    return false;
            }
        }

        public int GetUnlockedAutoModuleCount()
        {
            int c = 0;
            for (int i = 0; i <= (int)AutoModuleId.AutoChallengeBoss; i++)
                if (IsAutoModuleUnlocked((AutoModuleId)i, out _)) c++;
            return c;
        }

        public int GetEnabledAutoModuleCount()
        {
            var a = Profile.AutoSettings;
            int c = 0;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoSalvageWorse, out _) && a.AutoSalvageWorse) c++;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _) && a.AutoEquipBetter) c++;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _) && a.AutoClaimQuest) c++;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _) && a.AutoCraftFurnace) c++;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoChallengeBoss, out _) && a.AutoChallengeBoss) c++;
            return c;
        }

        public bool HasAnyUnenabledUnlockedAutoModule()
        {
            int unlocked = GetUnlockedAutoModuleCount();
            if (unlocked <= _lastVisitedAutoUnlockCount) return false;
            var a = Profile.AutoSettings;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _) && !a.AutoEquipBetter) return true;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _) && !a.AutoClaimQuest) return true;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _) && !a.AutoCraftFurnace) return true;
            if (IsAutoModuleUnlocked(AutoModuleId.AutoChallengeBoss, out _) && !a.AutoChallengeBoss) return true;
            return false;
        }

        public void MarkAutoSettingsVisited()
        {
            _lastVisitedAutoUnlockCount = Math.Max(_lastVisitedAutoUnlockCount, GetUnlockedAutoModuleCount());
            CommitMutation(MutationFlags.RedDots);
        }

        public void EnableAllUnlockedAutoModules()
        {
            ApplyAutoSettings(s =>
            {
                s.AutoCastSkills = true;
                if (IsAutoModuleUnlocked(AutoModuleId.AutoSalvageWorse, out _)) s.AutoSalvageWorse = true;
                if (IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _)) s.AutoEquipBetter = true;
                if (IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _)) s.AutoClaimQuest = true;
                if (IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _))
                {
                    s.AutoCraftFurnace = true;
                    if (s.SoulCrystalMultiplier < 2) s.SoulCrystalMultiplier = 2;
                }
                if (IsAutoModuleUnlocked(AutoModuleId.AutoChallengeBoss, out _)) s.AutoChallengeBoss = true;
            });
            MarkAutoSettingsVisited();
        }

        public bool IsBattlePaused => Battle.IsPaused;

        public void SetBattlePaused(bool paused) => Battle.IsPaused = paused;

        public bool ToggleBattlePaused()
        {
            Battle.IsPaused = !Battle.IsPaused;
            return Battle.IsPaused;
        }

        public void ApplyAutoSettings(Action<AutoBattleSettings> mutate)
        {
            bool prevSoulBoost = Profile.AutoSettings.AutoCraftFurnace;
            mutate?.Invoke(Profile.AutoSettings);
            if (!prevSoulBoost && Profile.AutoSettings.AutoCraftFurnace && Profile.AutoSettings.SoulCrystalMultiplier < 2)
                Profile.AutoSettings.SoulCrystalMultiplier = 2;
            CommitMutation(MutationFlags.AutoSettings | MutationFlags.Save | MutationFlags.RedDots);
        }

        void ApplyAutoSettingsToBattle()
        {
            var a = Profile.AutoSettings;
            float clampedSpd = HasSpeed2xPrivilege ? Math.Clamp(a.SpeedScale, 1f, 3f) : 1.0f;
            a.SpeedScale = clampedSpd;
            Battle.SpeedScale = clampedSpd;
            Battle.AutoCastSkills = a.AutoCastSkills;
            a.AutoChallengeBoss = IsAutoModuleUnlocked(AutoModuleId.AutoChallengeBoss, out _) && a.AutoChallengeBoss;
            a.AutoEquipBetter = IsAutoModuleUnlocked(AutoModuleId.AutoEquipBetter, out _) && a.AutoEquipBetter;
            a.AutoSalvageWorse = IsAutoModuleUnlocked(AutoModuleId.AutoSalvageWorse, out _) && a.AutoSalvageWorse;
            a.AutoClaimQuest = IsAutoModuleUnlocked(AutoModuleId.AutoClaimQuest, out _) && a.AutoClaimQuest;
            a.AutoCraftFurnace = IsAutoModuleUnlocked(AutoModuleId.AutoSoulBoost, out _) && a.AutoCraftFurnace;
            Battle.AutoChallengeBoss = a.AutoChallengeBoss;
            Battle.AutoEquipBetter = a.AutoEquipBetter;
            Battle.AutoSalvageWorse = a.AutoSalvageWorse;
            Battle.MinKeepRarity = Math.Clamp(a.MinKeepRarity, 0, 6);
            Battle.SoulDropMultiplier = GetActiveSoulCatalystMultiplier();
        }

        // ==================== 首次进入自然迎新气泡与按需详情 ====================

        public bool HasSeenGuide(GuideTopic topic)
            => (Profile.SeenGuidesMask & (1 << (int)topic)) != 0;

        public void MarkGuideSeen(GuideTopic topic)
        {
            int bit = 1 << (int)topic;
            if ((Profile.SeenGuidesMask & bit) != 0) return;
            Profile.SeenGuidesMask |= bit;
            SaveDirty = true;
        }

        public static void GetGuideOnboardingInfo(
            GuideTopic topic, out string headline, out string pitch, out string actionTip, out string exploreDetail)
        {
            switch (topic)
            {
                case GuideTopic.WorldTree:
                    headline = "世界之树";
                    pitch = "消耗红晶升阶，直接抬升神装爆率。";
                    actionTip = "点【开始升阶】提升掉率";
                    exploreDetail = "· 红晶来源：分解多余装备、红晶矿洞。\n· 升阶耗时：可用加速符（-15分）或视频（-30分）缩短。\n· 保底：2 级起 10 抽必紫，4 级起 28 抽必橙。";
                    break;
                case GuideTopic.AutoSettings:
                    headline = "自动战斗";
                    pitch = "主线放技能消耗魂晶，掉落与经验同步翻倍。";
                    actionTip = "可随时调魂晶消耗倍数或开关自动放技";
                    exploreDetail = "· 主线放技能耗魂晶；魂晶归 0 自动转免费普攻不卡关。\n· 挑战关底妖王与全部秘境副本放技能 100% 免费。\n· 当日观影解锁 20 分钟 2× 倍速，看满 2 次畅享今日全天。";
                    break;
                case GuideTopic.MartialTalent:
                    headline = "流派心法";
                    pitch = "三系流派先看再启，被动心法点亮永久加战。";
                    actionTip = "点顶栏预览流派，点底钮【启用】才切换生效";
                    exploreDetail = "· 狂刃：暴击 4 层爆斩破盾；墨风：墨焰真伤回怒；霸体：自动护盾反震。\n· 主修流派被动 100% 生效，其余 2 系被动 20% 永久常驻不浪费。\n· 残卷可于【无尽剑塔】与【坊市】轻松获取。";
                    break;
                case GuideTopic.MartialRunes:
                    headline = "神技装配";
                    pitch = "15 招神技自由装配 5 个战斗槽，点图标立看效果与获取途径。";
                    actionTip = "点神技图标可查看效果、升级、换符文或直接装入出战槽位";
                    exploreDetail = "· 首发 5 招随等级/推关自动解锁，其余稀世神技可在【藏经阁】参悟或推关里程碑获取。\n· 每招自带 3 枚变身符文，0 消耗自由切换适配流派。\n· 收集与升星同步提供永久全队图鉴属性加成。";
                    break;
                case GuideTopic.MartialEngraving:
                    headline = "藏经阁";
                    pitch = "每日 2 次免费参悟，10 抽保底史诗、30 抽保底传说/神话神技。";
                    actionTip = "点【免费参悟】即可抽取新神技，重复秘籍自动积残页升星涨战力";
                    exploreDetail = "· 抽到未拥有神技立刻解锁并永久增加图鉴攻血与技伤。\n· 抽到重复神技自动转化为同名残页，集满当场升星（1★→5★）。\n· 勾选【跳过结算】可极速连抽。";
                    break;
                case GuideTopic.MartialBlessing:
                    headline = "经脉赐福";
                    pitch = "升级与渡劫赠送免费属性点，按流派一键加点立涨战力。";
                    actionTip = "点【一键推荐加点】或手动微调后确认";
                    exploreDetail = "· 每次升级 +3 点，每次渡劫 +5 点。\n· 支持随时 0 消耗全额重置，实时预览战力增幅。";
                    break;
                case GuideTopic.MartialEnhance:
                    headline = "槽位强化";
                    pitch = "强化装备槽位，换新装 100% 继承。";
                    actionTip = "点【一键强化】均衡升级";
                    exploreDetail = "· 强化绑定槽位，换装无损继承。\n· 10 级起需精铁（妖王悬赏产出）。\n· 12 槽每齐升 10 级触发全身共鸣。";
                    break;
                case GuideTopic.Spirit:
                    headline = "剑灵阁";
                    pitch = "双剑灵随行助战，图鉴常驻 30% 属性。";
                    actionTip = "安排主战与护法双灵出战";
                    exploreDetail = "· 最多上阵 1 主战 + 1 护法，战斗自动助战。\n· 重复获得化为 10 枚升星碎片。";
                    break;
                case GuideTopic.Dungeon:
                    headline = "妖窟秘境";
                    pitch = "四大专属秘境：首通第 1 层解扫荡，支持一键全扫！";
                    actionTip = "点任意秘境自由选层，首通后点顶栏【一键全扫】更省心";
                    exploreDetail = "· 红晶矿洞：限时击碎赤晶巨矿，爆海量红晶与铜钱。\n· 妖王悬赏：斩悬赏妖王，必掉精铁、唤灵符与神装。\n· 无尽剑塔 / 镇魔试炼：不限次爬塔、30秒打魔尊赢魂晶与灵玉。";
                    break;
                case GuideTopic.Cavern:
                    headline = "灵脉洞穴";
                    pitch = "一键掘磨共鸣，永久拔升 5 座灵阵战力。";
                    actionTip = "点【一键掘磨共鸣】自动探矿打磨入阵";
                    exploreDetail = "· 探矿与打磨等级越高，灵晶品阶越高。\n· 5 座灵阵自动取最高灵晶共鸣，溢出化红晶与铜钱。";
                    break;
                case GuideTopic.Sect:
                    headline = "宗门山门";
                    pitch = "五座仙殿汇集签到、成就、七日礼与图鉴。";
                    actionTip = "聚灵宝殿每日签到领俸禄";
                    exploreDetail = "· 神兵图鉴：首次穿新阶装备自动点亮 +1.5% 全属性。\n· 离线聚灵：按当前关卡累计铜钱、红晶、魂晶。";
                    break;
                case GuideTopic.Shop:
                    headline = "江湖坊市";
                    pitch = "每日俸禄、推关豪礼、铜钱坊与侠客特权。";
                    actionTip = "每日先领免费江湖俸禄";
                    exploreDetail = "· 铜钱坊每日以铜钱/灵玉换残卷、精铁、魂晶。\n· 观影解锁今日 2× 倍速（2 次畅享全天），累观升离线与全产出。";
                    break;
                case GuideTopic.Guild:
                    headline = "镇魔试炼";
                    pitch = "限时 30 秒迎战九幽焚天魔尊，伤害越高分红越厚。";
                    actionTip = "每日 2 次免费挑战，稳赚魂晶、红晶与灵玉";
                    exploreDetail = "· 镇魔试炼已并入【妖窟秘境】第 4 座秘境。\n· 每日免费 2 次，首战留档后支持一键扫荡。";
                    break;
                case GuideTopic.Arena:
                    headline = "演武场";
                    pitch = "真 1v1 山巅擂台切磋，匹配云端真人异步镜像。";
                    actionTip = "挑绿色战力对手进擂台实机决胜";
                    exploreDetail = "· 每日 5 次实机 1v1 擂台切磋，胜负皆得演武荣誉。\n· 优先匹配全服真实玩家镜像，空位由【宗师幻影】透明补齐。";
                    break;
                default:
                    headline = "境界渡劫";
                    pitch = "破境全属性倍率跃升，另赠 +5 赐福点。";
                    actionTip = "达标即刻渡劫晋升";
                    exploreDetail = "· 共 36 重武道境界（12 大境 × 初/中/圆满），逐阶乘算增幅。\n· 每次渡劫另赠 5 点经脉赐福点。";
                    break;
            }
        }

        // ==================== 成就殿、7 日目标与每日坊市 ====================

        int ReadMetricValue(string metric)
        {
            return metric switch
            {
                "kills" => Profile.TotalKills,
                "soul_spent" => Math.Max(Profile.GetExtInt("total_soul_spent", 0), Profile.TotalCrafts),
                "crafts" => Math.Max(Profile.TotalCrafts, Profile.GetExtInt("total_soul_spent", 0)),
                "salvages" => Profile.TotalSalvages,
                "stage" => Profile.HighestStageCleared,
                "power" => Profile.HighestPower,
                "forge" => Profile.ForgeLevel,
                "enh" => Profile.TotalEnhances,
                "realm" => Profile.RealmLevel,
                "spirit" => Profile.OwnedSpiritIds.Count,
                "bestiary" => UnlockedBestiaryCount,
                _ => 0
            };
        }

        public int GetAchievementProgress(int achId)
        {
            if (achId < 0 || achId >= SkillAndTalentConfig.Achievements.Length) return 0;
            return ReadMetricValue(SkillAndTalentConfig.Achievements[achId].Metric);
        }

        public bool IsAchievementClaimed(int achId) => (Profile.ClaimedAchievementMask & (1 << achId)) != 0;

        public bool CanClaimAchievement(int achId)
        {
            if (achId < 0 || achId >= SkillAndTalentConfig.Achievements.Length) return false;
            if (IsAchievementClaimed(achId)) return false;
            return GetAchievementProgress(achId) >= SkillAndTalentConfig.Achievements[achId].Target;
        }

        public bool TryClaimAchievement(int achId)
        {
            if (!CanClaimAchievement(achId)) return false;
            var a = SkillAndTalentConfig.Achievements[achId];
            Profile.ClaimedAchievementMask |= (1 << achId);
            AddCurrency(CurrencyType.Jade, a.RewardJade);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        /// <summary>返回角色创号至今所处自然日数（UTC+8 基准，首日为 1），用于真实校验七日冲刺逐日解锁。</summary>
        public int GetAccountAgeDay()
        {
            long created = Profile.CreatedUtcSec;
            if (created <= 0) return 1;
            long createdDay = (created + 8L * 3600L) / 86400L;
            long nowDay = (Clock.UtcNowSeconds + 8L * 3600L) / 86400L;
            return (int)Math.Max(1L, nowDay - createdDay + 1L);
        }

        public bool IsSevenDayDayUnlocked(int id)
        {
            if (id < 0 || id >= SkillAndTalentConfig.SevenDayTasks.Length) return false;
            return GetAccountAgeDay() >= SkillAndTalentConfig.SevenDayTasks[id].Day;
        }

        public int GetSevenDayProgress(int id)
        {
            if (id < 0 || id >= SkillAndTalentConfig.SevenDayTasks.Length) return 0;
            return ReadMetricValue(SkillAndTalentConfig.SevenDayTasks[id].Metric);
        }

        public bool IsSevenDayClaimed(int id) => (Profile.ClaimedSevenDayMask & (1 << id)) != 0;

        public bool CanClaimSevenDay(int id)
        {
            if (id < 0 || id >= SkillAndTalentConfig.SevenDayTasks.Length) return false;
            if (IsSevenDayClaimed(id)) return false;
            if (!IsSevenDayDayUnlocked(id)) return false;
            return GetSevenDayProgress(id) >= SkillAndTalentConfig.SevenDayTasks[id].Target;
        }

        public bool TryClaimSevenDay(int id)
        {
            if (!CanClaimSevenDay(id)) return false;
            var g = SkillAndTalentConfig.SevenDayTasks[id];
            Profile.ClaimedSevenDayMask |= (1 << id);
            AddCurrency(g.RewardCur, g.RewardAmt);
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        public int GetScaledShopOfferRewardAmt(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= SkillAndTalentConfig.DailyShopOffers.Length) return 0;
            var offer = SkillAndTalentConfig.DailyShopOffers[slotIdx];
            return ScaleDailyCurrencyIfNeeded(offer.RewardCur, offer.RewardAmt);
        }

        public bool TryBuyShopOffer(int slotIdx)
        {
            if (slotIdx < 0 || slotIdx >= SkillAndTalentConfig.DailyShopOffers.Length) return false;
            var offer = SkillAndTalentConfig.DailyShopOffers[slotIdx];
            if (Profile.DailyShopBought[slotIdx] >= offer.DailyLimit) return false;
            if (!SpendCurrency(offer.CostCur, offer.CostAmt)) return false;

            Profile.DailyShopBought[slotIdx]++;
            Profile.TotalShopClaims++;
            RecordDailyActivityAction("daily_act_shop_arena", 1);
            AddCurrency(offer.RewardCur, GetScaledShopOfferRewardAmt(slotIdx));
            CommitMutation(MutationPresets.MetaProgress);
            return true;
        }

        public bool TryRefreshShopByAd()
        {
            if (Profile.DailyShopRefreshLeft <= 0) return false;
            Profile.DailyShopRefreshLeft--;
            for (int i = 0; i < Profile.DailyShopBought.Length; i++)
                Profile.DailyShopBought[i] = 0;
            RecordAdWatched("shop_refresh");
            CommitMutation(MutationFlags.RedDots);
            return true;
        }
    }
}
