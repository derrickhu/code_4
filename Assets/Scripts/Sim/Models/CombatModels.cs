using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    public enum EnemyArchetype
    {
        Goblin = 0,   // 朽木哥布林（近战群）
        Wolf = 1,     // 狂啸影狼（高速扑击）
        Archer = 2,   // 沼泽骨弓手（远程毒箭）
        Knight = 3,   // 铁甲掘墓卫（精英重盾）
        BossTreant = 4 // 深渊树妖领主（20 管血限时 Boss）
    }

    public enum BattleMode
    {
        MainCampaign = 0,        // 主线推关
        DungeonDustMine = 1,     // 妖窟秘境：灵尘矿脉（30s 木桩打伤害分档）
        DungeonBossBounty = 2,   // 妖窟秘境：妖王悬赏（45s 挑变异妖王）
        DungeonEndlessTower = 3, // 妖窟秘境：无尽剑塔（逐层爬塔）
        DungeonArena = 4         // 妖窟秘境：演武幻境（单挑侠客镜像）
    }

    public enum BattlePhase
    {
        Running = 0,      // 赶路卷轴推进
        Fighting = 1,     // 遭遇小怪群激战
        BossIntro = 2,    // Boss 登场特写
        BossFight = 3,    // 关底限时 Boss 死斗
        StageClear = 4,   // 击败 Boss 庆祝大爆装
        Defeated = 5,     // 倒地等待短暂自动复活
    }

    public sealed class EnemyUnit
    {
        public int Id;
        public EnemyArchetype Type;
        public string Name;
        public string ArtKey;
        public bool IsElite;
        public bool IsBoss;

        public float X;
        public float Y;
        public int MaxHp;
        public int Hp;
        public int Attack;
        public float MoveSpeed;
        public float AttackRange;
        public float AttackInterval;
        public float AttackTimer;

        // Boss 蓄力重击预警与受控状态
        public float SpecialCooldown;
        public float SpecialTelegraphTimer;
        public bool IsTelegraphing;
        public float SpecialChargeDuration;
        public float StunTimer;
        public float VulnerableTimer; // 破甲易伤(+20%受伤害)
        public bool IsDummy;          // 灵尘矿脉木桩怪（不反击，专注测DPS）

        public bool Dead => Hp <= 0;
    }

    public sealed class GroundLoot
    {
        public int Id;
        public EquipItem Item;
        public float X;
        public float Age;
        public bool Collected;
    }

    /// <summary>Sim 层向表现层派发的单帧事件，驱动刀光、顿帧、飘字、音效、换装闪光。</summary>
    public enum BattleEventType
    {
        HeroAttack,       // 主角普攻起手前摇（IntParam: 0顺劈 1上挑 2旋身重斩）
        HeroSkill,        // 主角技能起手（IntParam: SkillId）
        HeroStrikeImpact, // 刀锋命中瞬间（IntParam: 0/1/2普攻 10狂怒顺劈 12裂地重斩, BoolParam: 是否重击）
        DamageDealt,      // 伤害结算（TargetId, IntParam: damage, BoolParam: isCrit, BoolParam2: toHero）
        HeroHeal,         // 主角吸血回复（IntParam: heal）
        RageGain,         // 怒气获取（IntParam: amount）
        EnemyDied,        // 怪物击杀（TargetId, BoolParam: isBoss）
        BossTelegraph,    // Boss 地面红圈蓄力预警（TargetId, FloatParam: duration）
        BossSlam,         // Boss 砸地爆发（TargetId）
        LootDropped,      // 装备掉落地表光柱（Item, FloatParam: X）
        LootPending,      // 装备弹窗待确认（Item）
        EquipChanged,     // 装备穿戴成功（Item, IntParam: powerDelta）
        EquipSalvaged,    // 装备分解得魔尘（Item, IntParam: dustGain）
        ForgeUpgraded,    // 祝福熔炉升级（IntParam: newLevel）
        LevelUp,          // 主角升级（IntParam: newLevel）
        StageAdvanced,    // 通关进入下一关（IntParam: stageIndex）
        HeroRevived,      // 主角复活
        HeroBuffed,       // 主角开启护盾/血怒（IntParam: 0金钟护盾 1血怒狂暴 2反震）
        SwordRainStrike,  // 万剑归宗剑雨落点（IntParam: waveIdx, FloatParam: X）
        SpiritAssist,     // 剑灵助战触发（IntParam: spiritId, BoolParam: 是否治疗/护盾型）
        DungeonFinished,  // 秘境结算（IntParam: BattleMode, BoolParam: victory）
        EnemyAttackStart, // 怪物攻击起手前摇（TargetId: enemyId, IntParam: EnemyArchetype, FloatParam: windupDur, BoolParam: isRanged）
    }

    public struct BattleEvent
    {
        public BattleEventType Type;
        public int TargetId;
        public int IntParam;
        public float FloatParam;
        public bool BoolParam;
        public bool BoolParam2;
        public EquipItem Item;
    }
}
