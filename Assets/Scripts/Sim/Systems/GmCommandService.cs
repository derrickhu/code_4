using System;

namespace ShadowForge.Sim
{
    public struct GmCommandResult
    {
        public bool Ok;
        public string Message;
        public string DeniedPermission;

        public static GmCommandResult Success(string msg) => new GmCommandResult { Ok = true, Message = msg };
        public static GmCommandResult Denied(string perm, string label) => new GmCommandResult
        {
            Ok = false,
            DeniedPermission = perm,
            Message = $"当前 GM 账号未开启「{label}」({perm}) 权限",
        };
    }

    /// <summary>
    /// 《刷宝大侠》纯逻辑 GM 指令服务（位于 ShadowForge.Sim，零引擎依赖、100% 单元测试可覆盖）：
    /// 统一收敛所有 GM 调试指令与细粒度权限校验（grant / skip_stage / battle_gm / guide / wipe），
    /// 供 MetaDrawerHost 调试工坊与 EditMode 自动化测试共用同一真相源。
    /// </summary>
    public static class GmCommandService
    {
        public const string PermGrant = "grant";
        public const string PermSkipStage = "skip_stage";
        public const string PermBattleGm = "battle_gm";
        public const string PermGuide = "guide";
        public const string PermWipe = "wipe";

        static bool Check(Func<string, bool> hasPerm, string perm)
            => hasPerm != null && hasPerm(perm);

        public static GmCommandResult GrantTestResources(GameSession session, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermGrant, "资源发放");
            if (!Check(hasPerm, PermGrant)) return GmCommandResult.Denied(PermGrant, "资源发放");

            session.AddCurrency(CurrencyType.Gold, 5000);
            session.AddCurrency(CurrencyType.ArcaneDust, 1500);
            session.AddCurrency(CurrencyType.SoulStone, 50);
            session.AddCurrency(CurrencyType.Jade, 600);
            session.AddCurrency(CurrencyType.SummonTicket, 10);
            session.AddCurrency(CurrencyType.TalentScroll, 30);
            session.AddCurrency(CurrencyType.EnhanceStone, 30);
            session.AddCurrency(CurrencyType.SpeedupTicket, 10);
            session.SaveDirty = true;
            return GmCommandResult.Success("已发放全套测试资源（铜钱/红晶/魂晶/灵玉/残卷/精铁/唤灵符/加速符）");
        }

        public static GmCommandResult UpgradeWorldTree(GameSession session, int delta, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermGrant, "世界之树升阶");
            if (!Check(hasPerm, PermGrant)) return GmCommandResult.Denied(PermGrant, "世界之树升阶");

            int next = Math.Clamp(session.Profile.ForgeLevel + Math.Max(1, delta), 1, MetaConfig.MaxForgeLevel);
            session.Profile.ForgeLevel = next;
            session.Profile.ForgeUpgradeFinishUtcSec = 0;
            session.Battle.SetForgeLevel(next);
            session.SaveDirty = true;
            return GmCommandResult.Success($"世界之树已升至 Lv.{next}");
        }

        public static GmCommandResult EquipTierSet(GameSession session, int tier, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermGrant, "套装穿戴");
            if (!Check(hasPerm, PermGrant)) return GmCommandResult.Denied(PermGrant, "套装穿戴");

            int safeTier = Math.Clamp(tier, 1, 5);
            session.Battle.DebugEquipFullSet(safeTier);
            session.Battle.RecalcStats(true);
            session.SaveDirty = true;
            return GmCommandResult.Success($"已穿戴全套 T{safeTier} 阶神装（当前战力 {session.Battle.Stats.TotalPower:N0}）");
        }

        public static GmCommandResult SkipStages(GameSession session, int delta, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermSkipStage, "跳关调试");
            if (!Check(hasPerm, PermSkipStage)) return GmCommandResult.Denied(PermSkipStage, "跳关调试");

            int step = Math.Max(1, delta);
            int nextStage = Math.Max(1, session.Battle.StageIndex + step);
            session.Profile.StageIndex = nextStage;
            session.Profile.HighestStageCleared = Math.Max(session.Profile.HighestStageCleared, nextStage - 1);
            session.Battle.GmJumpToStage(nextStage);
            session.SaveDirty = true;
            return GmCommandResult.Success($"已跳至第 {nextStage} 关（最高通关记录第 {session.Profile.HighestStageCleared} 关）");
        }

        public static GmCommandResult UnlockAllFeatures(GameSession session, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermSkipStage, "全功能解锁");
            if (!Check(hasPerm, PermSkipStage)) return GmCommandResult.Denied(PermSkipStage, "全功能解锁");

            session.UnlockAllFeaturesForInspect();
            session.SaveDirty = true;
            return GmCommandResult.Success("已解锁全部 10 大玩法与养成系统");
        }

        public static GmCommandResult PromoteRealmAndEnhanceAll(GameSession session, int enhanceDelta, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermGrant, "境界与强化调试");
            if (!Check(hasPerm, PermGrant)) return GmCommandResult.Denied(PermGrant, "境界与强化调试");

            int maxRealm = MetaConfig.Realms.Length - 1;
            if (session.Profile.RealmLevel < maxRealm)
                session.Profile.RealmLevel++;
            int addEnh = Math.Max(1, enhanceDelta);
            for (int i = 0; i < session.Profile.SlotEnhanceLevels.Length; i++)
                session.Profile.SlotEnhanceLevels[i] = Math.Min(50, session.Profile.SlotEnhanceLevels[i] + addEnh);
            session.Battle.RecalcStats(true);
            session.SaveDirty = true;
            return GmCommandResult.Success($"境界升至【{session.CurrentRealm.Name}】，12 槽位全部 +{addEnh} 强化");
        }

        public static GmCommandResult UnlockAllSpirits(GameSession session, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermGrant, "剑灵全解锁");
            if (!Check(hasPerm, PermGrant)) return GmCommandResult.Denied(PermGrant, "剑灵全解锁");

            var p = session.Profile;
            for (int sid = 0; sid < SkillAndTalentConfig.Spirits.Length; sid++)
            {
                int idx = p.OwnedSpiritIds.IndexOf(sid);
                if (idx < 0)
                {
                    p.OwnedSpiritIds.Add(sid);
                    p.OwnedSpiritStars.Add(1);
                    p.OwnedSpiritLevels.Add(1);
                    p.OwnedSpiritShards.Add(20);
                }
                else
                {
                    p.OwnedSpiritShards[idx] += 20;
                }
            }
            if (p.EquippedSpiritIds[0] < 0) p.EquippedSpiritIds[0] = 0;
            if (p.EquippedSpiritIds[1] < 0) p.EquippedSpiritIds[1] = 1;
            session.Battle.RecalcStats(true);
            session.SaveDirty = true;
            return GmCommandResult.Success("已解锁全部 8 只剑灵并各赠 20 枚升星碎片");
        }

        public static GmCommandResult ResetDailyLimits(GameSession session, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermGrant, "重置每日次数");
            if (!Check(hasPerm, PermGrant)) return GmCommandResult.Denied(PermGrant, "重置每日次数");

            var p = session.Profile;
            p.SignedInToday = false;
            p.DailyShopRefreshLeft = 2;
            p.DailyDungeonLeft = new[] { 2, 2, 0, 5 };
            p.DailyShopBought = new int[6];
            p.DailyFreeEngravingLeft = 2;
            p.DailyCavernRefillLeft = 3;
            p.DailyFreeShopClaimedMask = 0;
            p.DailyGuildDonateLeft = 3;
            p.DailyGuildBossLeft = 2;
            p.DailyGuildShopBought = new int[4];
            p.DailyArenaShopBought = new int[4];
            p.DailyFreeReforgeLeft = 2;
            p.CavernStamina = 10;
            session.SaveDirty = true;
            return GmCommandResult.Success("已重置今日副本/签到/免费坊市/仙盟/刻印/洗炼/灵脉体力");
        }

        public static GmCommandResult TriggerBossNow(GameSession session, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermBattleGm, "首领战触发");
            if (!Check(hasPerm, PermBattleGm)) return GmCommandResult.Denied(PermBattleGm, "首领战触发");

            session.Battle.TriggerBossFight();
            return GmCommandResult.Success($"已立即召唤第 {session.Battle.StageIndex} 关关底首领");
        }

        public static GmCommandResult InstantClearCurrentWave(GameSession session, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermBattleGm, "瞬间清波");
            if (!Check(hasPerm, PermBattleGm)) return GmCommandResult.Denied(PermBattleGm, "瞬间清波");

            int killed = session.Battle.GmInstantClearCurrentWave();
            return GmCommandResult.Success($"已瞬间击溃当前场内 {killed} 只妖魔");
        }

        public static GmCommandResult ResetGuide(GameSession session, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermGuide, "指引调试");
            if (!Check(hasPerm, PermGuide)) return GmCommandResult.Denied(PermGuide, "指引调试");

            session.Profile.CurrentQuestIndex = 0;
            session.Profile.CurrentQuestProgress = 0;
            session.SaveDirty = true;
            return GmCommandResult.Success("已重置主线新手指引至第 1 步");
        }

        public static GmCommandResult SkipGuideToMidgame(GameSession session, Func<string, bool> hasPerm)
        {
            if (session == null) return GmCommandResult.Denied(PermGuide, "指引调试");
            if (!Check(hasPerm, PermGuide)) return GmCommandResult.Denied(PermGuide, "指引调试");

            session.Profile.CurrentQuestIndex = Math.Max(session.Profile.CurrentQuestIndex, 12);
            session.Profile.CurrentQuestProgress = 0;
            session.UnlockAllFeaturesForInspect();
            session.SaveDirty = true;
            return GmCommandResult.Success("已跳过前期新手引导并解锁全系统");
        }

        public static GmCommandResult ResetFreshSave(
            GameSession session,
            Func<string, bool> hasPerm,
            Action clearLocalStorage,
            Action<SaveData> onFreshCreated = null)
        {
            if (session == null) return GmCommandResult.Denied(PermWipe, "全量清档重置");
            if (!Check(hasPerm, PermWipe)) return GmCommandResult.Denied(PermWipe, "全量清档重置");

            clearLocalStorage?.Invoke();
            var fresh = SaveData.CreateFresh(session.Clock.UtcNowSeconds, session.Clock.LocalDayKeyUtc8);
            session.ReloadFromSave(fresh);
            session.SaveDirty = false;
            onFreshCreated?.Invoke(fresh);
            return GmCommandResult.Success("已清空本地与云端存档，重建第 1 关全新侠客档案");
        }
    }
}
