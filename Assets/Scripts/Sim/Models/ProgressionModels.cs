using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>全游戏 7 大货币/核心消耗品，构成完整的产出与消耗经济闭环。</summary>
    public enum CurrencyType
    {
        Gold = 0,         // 铜钱：强化槽位、升级技能、坊市
        ArcaneDust = 1,   // 灵尘：升级八卦炼魂炉（核心大坑）
        SoulStone = 2,    // 灵火：中央大钮开炉炼装（永不卡平A）
        Jade = 3,         // 灵玉：剑灵召唤、坊市珍品、稀缺材料
        TalentScroll = 4, // 心法残卷：3系心法树与符文解锁
        EnhanceStone = 5, // 强化石：装备槽位每 +10 级突破
        SpeedupTicket = 6,// 加速符：缩减炼魂炉倒计时
        DungeonTicket = 7,// 秘境令：额外挑战妖窟秘境
        SummonTicket = 8  // 唤灵符：剑灵阁免费抽卡
    }

    /// <summary>局外与减负功能渐进解锁键（按主线任务与推关节点依次开放，避免开局糊屏）。</summary>
    public enum FeatureId
    {
        Furnace = 0,       // 世界之树（任务 3 / 魂晶直召后解锁）
        AutoBattle = 1,    // 自动挂机设置抽屉（任务 5 / 世界之树 2 级）
        MartialHall = 2,   // 武学殿：心法树与槽位强化（任务 7 / 通关第 1 关）
        Realm = 3,         // 境界渡劫头衔（任务 7 / 通关第 1 关）
        Dungeon = 4,       // 妖窟秘境（任务 11 / 通关第 2 关）
        SectHall = 5,      // 宗门：离线聚灵阵/图鉴/签到/7日（任务 13 / 通关第 3 关）
        Shop = 6,          // 江湖坊市与侠客特权（任务 8 / 强化槽位后）
        SpiritCabinet = 7, // 剑灵阁（任务 14 / 战力 5000 或第 4 关）
        Guild = 8,         // 仙盟（任务 13 / 通关第 3 关）
        Arena = 9          // 演武场（任务 11 / 通关第 2 关）
    }

    /// <summary>装备附加随机词条类型。</summary>
    public enum AffixType
    {
        CritRate = 0,
        CritDamage = 1,
        Lifesteal = 2,
        AttackSpeed = 3,
        SkillDamage = 4,
        BossDamage = 5,
        KillRage = 6
    }

    [Serializable]
    public struct EquipAffix
    {
        public AffixType Type;
        public float Value;
    }

    /// <summary>3 大流派套装 ID（紫装起概率携带，2/4/6 件触发羁绊）。</summary>
    public enum EquipSetId
    {
        None = 0,
        CanglanWind = 1,  // 沧澜风套：旋风斩与攻速流
        ChiyanBurst = 2,  // 赤焰爆套：暴击与暴伤流
        XuanjiaGuard = 3  // 玄甲反套：生命、防御与高吸血反伤流
    }

    /// <summary>首次进入各功能页签的自然体验迎新气泡主题（持久化于 SaveData.SeenGuidesMask，全量清档自动归零）。</summary>
    public enum GuideTopic
    {
        WorldTree = 0,
        AutoSettings = 1,
        MartialTalent = 2,
        MartialRunes = 3,
        MartialEngraving = 4,
        MartialBlessing = 5,
        MartialEnhance = 6,
        Spirit = 7,
        Dungeon = 8,
        Cavern = 9,
        Sect = 10,
        Shop = 11,
        Guild = 12,
        Arena = 13,
        Realm = 14
    }

    /// <summary>自动战斗渐进式减负模块 ID（随世界之树与推关进度依次解锁，越往后越省心！）。</summary>
    public enum AutoModuleId
    {
        AutoSalvageWorse = 0,  // 开局解锁：低战白/绿/蓝自动分解化红晶（告别刷屏弹窗）
        AutoEquipBetter = 1,   // 世界之树 2 级解锁：高战力新装备自动穿戴
        AutoClaimQuest = 2,    // 通关第 1 关解锁：主线任务达成自动领奖推进
        AutoSoulBoost = 3,     // 树 3 级或通关第 1 关解锁：魂晶多倍催化战斗爆装（1~3×择优）
        AutoChallengeBoss = 4  // 通关第 2 关解锁：攒满 5 波自动挑战关底妖王
    }

    /// <summary>自动挂机与装备智能筛选配置（对标《无尽宝藏》《英雄没有闪》全套自动战斗管理）。</summary>
    [Serializable]
    public sealed class AutoBattleSettings
    {
        public bool AutoCastSkills = true;      // 默认开启：全部已解锁技能按独立冷却轮流自动释放，关闭可手动控技破盾
        public float SpeedScale = 1.0f;         // 1x / 2x / 3x
        public int SoulCrystalMultiplier = 1;   // 魂晶单次召唤消耗倍数（1x / 2x / 3x，对标《无尽宝藏》！）
        public bool AutoChallengeBoss = false;  // 攒满 5 波自动进妖王战
        public bool AutoClaimQuest = false;     // 主线任务达成自动领奖
        public bool AutoEquipBetter = false;    // 战力更高自动穿戴
        public bool AutoSalvageWorse = true;    // 默认开启：低战力白/绿/蓝自动分解化红晶，彻底告别刷屏点分解！
        public int MinKeepRarity = 3;           // 史诗(紫)及以上弹窗确认防误拆（套装/极品词缀保留）
        public bool AutoCraftFurnace = false;   // 战斗自动消耗多倍魂晶催化爆装
    }

    public enum QuestGoalType
    {
        KillEnemies = 0,
        EquipAnyGear = 1,
        CraftFromFurnace = 2,
        UpgradeForgeLevel = 3,
        SalvageGear = 4,
        ClearStage = 5,
        EnhanceAnySlot = 6,
        RealmBreakthrough = 7,
        ReachPower = 8,
        EnableAutoBattle = 9,
        StudyTalent = 10,
        AllocateBlessing = 11,
        ClaimShopGift = 12,
        ClearDungeon = 13,
        ExploreCavern = 14,
        SummonSpirit = 15,
        UpgradeSpirit = 16,
        SectSignIn = 17,
        ArenaChallenge = 18,
        GuildDonate = 19,
        GuildTech = 20,
        UpgradeRuneTotal = 21,
        DemonTrial = 22,
        UseHeroSkill = 23
    }

    public sealed class QuestDef
    {
        public int Id;
        public string Title;
        public QuestGoalType GoalType;
        public int TargetValue;
        public bool CumulativeFromProfile; // true 表示直接读档案当前值（如炉等级/战力/关卡）
        public CurrencyType RewardCurrency;
        public int RewardAmount;
        public CurrencyType BonusCurrency;
        public int BonusAmount;
        public int UnlockFeatureId = -1; // >=0 时领奖瞬间触发新功能解锁仪式
    }

    public sealed class RealmDef
    {
        public int Level;            // 0..23
        public string Name;          // 如「凡胎初阶」「筑基中期」「剑仙圆满」
        public int ReqStage;
        public int ReqPower;
        public float StatMultiplier; // 全属性乘法增幅（1.00 -> 4.60）
        public string UnlockHint;    // 关键境界解锁说明（如「解锁剑翼槽」「解锁第2剑灵槽」）
    }

    public sealed class OfflineRewardSummary
    {
        public long ElapsedSeconds;
        public long ClampedSeconds;
        public int Gold;
        public int ArcaneDust;
        public int SoulStone;
        public int HeroExp;
        public bool HasReward => ClampedSeconds >= 60 && (Gold > 0 || ArcaneDust > 0);
    }

    /// <summary>纯逻辑计算的全界面红点快照，UI 层只读绑定，零散落判断。</summary>
    public struct RedDotSnapshot
    {
        public bool MainQuest;
        public bool Furnace;
        public bool WorldTree;
        public bool Realm;
        public bool MartialHall;
        public bool SectHall;
        public bool SpiritCabinet;
        public bool Dungeon;
        public bool Guild;
        public bool Arena;
        public bool Shop;
        public bool AutoBattle;
    }

    public enum MetaEventType
    {
        CurrencyChanged = 0,
        PowerChanged = 1,
        QuestUpdated = 2,
        QuestClaimed = 3,
        FeatureUnlocked = 4,
        SlotEnhanced = 5,
        RealmPromoted = 6,
        CodexUnlocked = 7,
        SignInClaimed = 8,
        OfflineClaimed = 9,
        AdPrivilegeGained = 10,
        DailyReset = 11,
        RedDotChanged = 12,
        DungeonCleared = 13,
        SpiritObtained = 14
    }

    public struct MetaEvent
    {
        public MetaEventType Type;
        public int IntA;
        public int IntB;
        public string Text;
    }
}
