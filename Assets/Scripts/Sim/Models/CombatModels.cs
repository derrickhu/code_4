using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 18 套独立水墨骨骼怪物与首领枚举（0..4 严格保持旧存档兼容，5..12 为新增小怪，13..17 为新增独立首领）。
    /// </summary>
    public enum EnemyArchetype
    {
        Goblin = 0,         // 朽木矿工（前排近战群）
        Wolf = 1,           // 狂啸影狼（高速扑击突进）
        Archer = 2,         // 沼泽骨弓（后排远程毒箭 3.85）
        Knight = 3,         // 掘墓铁卫（重盾重戟精英）
        BossTreant = 4,     // 炎魔牛王（第1章首领·炎魔护盾）

        // 新增 8 只基础/精英小怪（覆盖重坦/重锤/刺客/中距长柄/中距喷毒/远程法系/远程连弩/远程辅助）
        StoneGolem = 5,     // 青石傀儡（重坦·周期石肤减伤）
        FlameBrute = 6,     // 赤焰力士（重锤·亡语熔火溅射）
        ShadowAssassin = 7, // 鬼面夜叉（高速双刃连击）
        BoneSpearman = 8,   // 骨枪长矛卫（中距长柄 2.25）
        VenomToad = 9,      // 毒瘴蟾妖（中距毒液喷吐 2.55）
        TalismanMage = 10,  // 符箓妖道（后排远程符球 4.35）
        CrossbowGuard = 11, // 机关连弩手（后排二连弩箭 4.10）
        SoulShaman = 12,    // 招魂祭司（后排远程灵弹 + 给前排回血加盾 4.65）

        // 新增 5 位独立外观与独立机制大妖首领（彻底告别首领换色复用）
        BossIronGolem = 13,   // 玄甲石魔将（第2章首领·玄铁金身）
        BossBloodWolf = 14,   // 血影妖狼王（第3章首领·嗜血四连袭）
        BossBoneShaman = 15,  // 白骨毒巫王（第4章首领·远程毒雾弹幕+召卒/回血 3.75）
        BossFrostPuppet = 16, // 玄冰剑傀主（第5章首领·中远程御剑+寒霜荆棘 3.15）
        BossInfernoLord = 17, // 九幽焚天魔尊（第6章终极首领 & 仙盟魔尊·陨火+半血二阶段）
    }

    public enum EnemyRole
    {
        MeleeFront = 0, // 前排近战
        Tank = 1,       // 前排重坦
        Flanker = 2,    // 高速突进/刺客
        MidRange = 3,   // 中距长柄/喷吐
        Ranged = 4,     // 后排远程物理
        Caster = 5,     // 后排远程法系
        Support = 6,    // 后排远程辅助（治疗/套盾）
        BossMelee = 7,  // 近中程首领
        BossRanged = 8, // 远程法系/御剑首领
    }

    public enum EnemyProjectileKind
    {
        None = 0,
        SoulArrow = 1,      // 幽青毒箭（沼泽骨弓）
        CrossbowBolt = 2,   // 琥珀连弩箭（机关连弩手）
        TalismanOrb = 3,    // 墨火紫符球（符箓妖道）
        VenomGlob = 4,      // 毒瘴绿液弹（毒瘴蟾妖 / 白骨毒巫王）
        SoulHealBolt = 5,   // 幽玉灵弹（招魂祭司）
        FrostBlade = 6,     // 寒霜飞剑（玄冰剑傀主）
        InfernoMeteor = 7,  // 九幽陨火弹（九幽焚天魔尊）
    }

    /// <summary>精英与高周目首领可组合词缀位掩码（8 种核心对策词缀，支持高周目双词缀叠加）。</summary>
    [Flags]
    public enum EnemyAffixFlags
    {
        None = 0,
        Swift = 1 << 0,     // 疾风：移速+30%、攻速+28%
        Frenzy = 1 << 1,    // 狂暴：攻击+32%
        Ironhide = 1 << 2,  // 坚甲：物理直伤-25%
        Thorns = 1 << 3,    // 荆棘：受击反伤（可被护盾格挡）
        Vampiric = 1 << 4,  // 嗜血：命中回血
        Multishot = 1 << 5, // 连射：远程攻击追加第2发弹道
        Shielded = 1 << 6,  // 结界：开场自带28%最大生命护盾
        Regen = 1 << 7,     // 再生：周期回复5%生命（眩晕中断）
    }

    /// <summary>关底首领六大特色机制（全面覆盖近战破盾/真伤穿透/反震/远程打断/荆棘爆发/双阶段大考）。</summary>
    public enum BossMechanicKind
    {
        MoltenShield = 0,  // 炎魔护盾（炎魔牛王）：蓄力举盾减伤 50%，破盾晕眩 +55% 易伤（克制：狂刃）
        IronArmor = 1,     // 玄铁金身（玄甲石魔将）：直伤减免 64%，持续墨焰真伤穿透 +55%（克制：墨风）
        FrenzyAssault = 2, // 嗜血四连袭（血影妖狼王）：高频 4 连狂扑，撞击玄甲反震爆发反伤（克制：霸体）
        VenomSummon = 3,   // 幽冥召魂（白骨毒巫王）：远程毒雾弹幕 + 召骨卒护卫并回血（克制：墨风清场/震岳打断）
        FrostThorns = 4,   // 寒霜荆棘（玄冰剑傀主）：中远程御剑飞刃 + 寒霜反伤甲（克制：狂刃重斩破甲）
        InfernoPhase = 5,  // 焚天二阶段（九幽焚天魔尊）：全屏陨火 + 半血护盾狂暴变身（克制：霸体护盾反震）
    }

    /// <summary>6 大首领差异化主动技能枚举（每位首领均拥有 2~3 套轮换招式 + 地面妖纹预警 + 专属手绘光学特效）。</summary>
    public enum BossSkillKind
    {
        None = 0,
        MoltenSlam = 1,         // 炎魔牛王 · 熔岩裂地爆柱
        FlameStompWave = 2,     // 炎魔牛王 · 烈焰践踏波
        ShieldCharge = 3,       // 玄甲石魔将 · 镇岳巨盾冲撞
        BronzeQuake = 4,        // 玄甲石魔将 · 玄铁震岳击
        BloodLeapClaw = 5,      // 血影妖狼王 · 血月十字扑杀（附吸血）
        VenomRitualChannel = 6, // 白骨毒巫王 · 冥毒唤骨咏唱（可眩晕打断触发破招易伤！）
        VenomPool = 7,          // 白骨毒巫王 · 腐骨毒潭阵（持续地表毒区跳伤）
        FrostSwordVolley = 8,   // 玄冰剑傀主 · 万冰御剑齐射（3 剑错峰齐射）
        FrostNova = 9,          // 玄冰剑傀主 · 极寒碎冰环
        MeteorBarrage = 10,     // 九幽焚天魔尊 · 九幽陨火连轰（3 陨石连炸）
        InfernoDemonSlash = 11, // 九幽焚天魔尊 · 焚天魔月斩（巨型暗红魔刃波）
    }

    public enum BattleMode
    {
        MainCampaign = 0,        // 主线推关
        DungeonDustMine = 1,     // 妖窟秘境：灵尘矿脉（24s 木桩打伤害分档）
        DungeonBossBounty = 2,   // 妖窟秘境：妖王悬赏（40s 挑变异妖王）
        DungeonEndlessTower = 3, // 妖窟秘境：无尽剑塔（逐层爬塔，每5层独立守关大妖）
        DungeonArena = 4,        // 妖窟秘境：演武幻境（单挑侠客镜像）
        DungeonGuildBoss = 5,    // 仙盟秘境：实机讨伐九幽焚天魔尊（30s 实机伤害分红）
    }

    public enum BattlePhase
    {
        Running = 0,       // 赶路卷轴推进
        Fighting = 1,      // 遭遇小怪群激战
        BossIntro = 2,     // Boss 登场特写
        BossFight = 3,     // 关底限时 Boss 死斗
        StageClear = 4,    // 击败 Boss 庆祝大爆装
        Defeated = 5,      // 倒地等待短暂自动复活
        DungeonIntro = 6,  // 秘境专属入场仪式（1.15s：满屏切场 + 开场横幅 + 角色跑入落位，杜绝闪退秒杀）
        DungeonResult = 7, // 秘境战后定格结算态（停留秘境实景内播 0.65s 爆奖演出再弹结算大卡，玩家确认后再离开）
    }

    public sealed class EnemyUnit
    {
        public int Id;
        public EnemyArchetype Type;
        public EnemyRole Role;
        public EnemyProjectileKind Projectile;
        public float ProjectileSpeed;
        public int BurstCount = 1;
        public EnemyAffixFlags Affixes;

        public string Name;
        public string ArtKey;
        public float VisualScale = 1f;
        public bool IsElite;
        public bool IsBoss;
        public bool IsSummon;

        public float X;
        public float Y;
        public long MaxHp;
        public long Hp;
        public int Attack;
        public float MoveSpeed;
        public float AttackRange;
        public float AttackInterval;
        public float AttackTimer;
        public bool IsSelfMoving; // true=怪物自己迈步前进；false=已停在射程内或随主角追击卷轴平移（绝不误播跑步腿！）

        // Boss 蓄力重击预警、六大机制状态与异常层数
        public BossMechanicKind BossMechanic;
        public long ShieldMax;
        public long Shield;
        public float ShieldBreakWeakTimer; // 破盾虚弱(+55%受伤害)
        public float IronArmorTimer;       // 玄铁金身(直伤减免64%，持续异常真伤穿透+55%)
        public float StoneSkinTimer;       // 青石傀儡石肤(直伤减免30%)
        public float ThornsTimer;          // 寒霜荆棘/荆棘词缀反伤窗口
        public bool Phase2Triggered;       // 九幽焚天魔尊半血二阶段已触发
        public int FrenzyHitsLeft;         // 嗜血狂袭剩余连扑次数
        public float FrenzyHitTimer;       // 嗜血连扑节拍计时
        public int BurnStacks;             // 墨风流派「墨焰灼烧」层数 (0..8)
        public float BurnTimer;            // 墨焰持续时间
        public float BurnTickTimer;        // 墨焰跳伤计时

        public float SpecialCooldown;
        public float SpecialTelegraphTimer;
        public bool IsTelegraphing;
        public float SpecialChargeDuration;
        public BossSkillKind ActiveBossSkill;  // 当前蓄力/施放的首领技能类型
        public int BossSkillStep;              // 首领双/三技能轮换步进计数器
        public bool BossSkillInterruptible;    // 当前蓄力是否可被主角眩晕技能打断（破招易伤！）
        public float HazardPoolTimer;          // 持续地表毒潭/火域剩余秒数
        public float HazardPoolTickTimer;      // 地表危域跳伤节拍
        public int HazardPoolDmg;              // 地表危域单跳伤害
        public float SupportCooldown;      // 招魂祭司治疗/护盾冷却、再生词缀计时
        public float RegenTimer;
        public float StunTimer;
        public float VulnerableTimer;      // 破甲易伤(+25%受伤害)
        public bool IsDummy;               // 木桩怪（不反击，专注测DPS）
        public int CrystalStageGatesLeft;  // 秘境阶段阀（红晶矿渊 4 阶护晶爆喷 / 玄影剑宗半血护体，杜绝高战 0.1s 蒸发！）
        public float CrystalGateLockTimer; // 破阶爆晶顿帧缓冲窗口（0.32s）

        public bool Dead => Hp <= 0;
        public bool IsRanged => Role == EnemyRole.Ranged || Role == EnemyRole.Caster
                             || Role == EnemyRole.Support || Role == EnemyRole.BossRanged;
    }

    public sealed class GroundLoot
    {
        public int Id;
        public EquipItem Item;
        public float X;
        public float Age;
        public bool Collected;
        public bool FromBoss;
    }

    /// <summary>Sim 层向表现层派发的单帧事件，驱动刀光、顿帧、飘字、音效、弹道与换装闪光。</summary>
    public enum BattleEventType
    {
        HeroAttack,       // 主角普攻起手前摇（IntParam: 0顺劈 1上挑 2旋身重斩）
        HeroSkill,        // 主角技能起手（IntParam: SkillId）
        HeroStrikeImpact, // 刀锋命中瞬间（IntParam: 0/1/2普攻 10狂怒顺劈 12裂地重斩, BoolParam: 是否重击）
        DamageDealt,      // 伤害结算（TargetId, IntParam: damage, BoolParam: isCrit, BoolParam2: toHero）
        HeroHeal,         // 主角吸血回复（IntParam: heal）
        RageGain,         // 怒气获取（IntParam: amount）
        EnemyDied,        // 怪物击杀（TargetId, IntParam: goldDrop, IntParam2: EnemyArchetype, BoolParam: isBoss, BoolParam2: isElite）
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
        SpiritAssist,     // 剑灵助战触发（IntParam: spiritId, BoolParam: 是否攻击型）
        DungeonFinished,  // 秘境结算（IntParam: BattleMode, BoolParam: victory, FloatParam: damageDealt）
        EnemyAttackStart, // 怪物攻击起手前摇（TargetId, IntParam: EnemyArchetype, IntParam2: EnemyProjectileKind, FloatParam: windupDur, FloatParam2: travelDur, BoolParam: isRanged, BoolParam2: isMultiShot）
        SpecProc,         // 流派核心触发链爆发（IntParam: 0狂刃炽刃爆斩 / 1墨风墨焰引爆 / 2霸体玄甲反震, TargetId, FloatParam: damage）
        BossMechanicState,// Boss 机制态切换（TargetId, IntParam: 0炎魔护盾 / 1破盾虚弱 / 2玄铁金身 / 3嗜血四连袭 / 4幽冥召魂 / 5寒霜荆棘 / 6焚天二阶段, FloatParam: val）
        BurnTick,         // 墨焰灼烧真伤跳字（TargetId, IntParam: damage, FloatParam: stacks）
        HeroShieldHit,    // 主角护盾吸收伤害（IntParam: absorbed, BoolParam: brokenAfterHit）
        EnemySupportCast, // 怪物辅助技能（TargetId: casterId, IntParam: allyId, IntParam2: 0治疗/1护盾/2自爆, FloatParam: amount）
        BossArenaEnter,   // 切入专属首领妖域场景（IntParam: chapterIdx 0..5, IntParam2: EnemyArchetype, BoolParam: isDungeonRaid）
        BossSkillCast,      // 首领主动技能施放或被打断（TargetId: bossId, IntParam: BossSkillKind, FloatParam: dmgOrVal, BoolParam: interrupted）
        BossHazardTick,     // 首领地表毒潭/危域持续跳伤（TargetId: bossId, IntParam: dmg, IntParam2: BossSkillKind）
        DungeonIntroStarted,// 秘境入场开场仪式开始（IntParam: BattleMode, IntParam2: tier, FloatParam: introDur）
        DungeonMilestone,   // 秘境阶段里程碑爆发（红晶矿渊 1..4 阶爆晶喷泉 / 悬赏妖潮充能 100% / 剑宗半血剑盾）
        DungeonWavePhase,   // 秘境多段推进（IntParam: curPhase, IntParam2: totalPhases, BoolParam: isBossWave）
        SwordIntentUltimate,// 墨火剑意·一指斩天全屏大招（IntParam: totalDmg, IntParam2: hitCount, FloatParam: shieldStripped, BoolParam: manualTap, BoolParam2: anyKillOrBreak）
        SpiritBondCombo,    // 双灵合击羁绊大招（IntParam: bondId 0..3, IntParam2: totalDmg, BoolParam: bossShieldChunked）
        HeroSkillWave,      // 15 招神技多段/连雷/剑域/分身/陨星视觉与命中波次（TargetId: runeIdx, IntParam: skillBookId, IntParam2: waveIdx, FloatParam: xPos, BoolParam: heavy）
    }

    public struct BattleEvent
    {
        public BattleEventType Type;
        public int TargetId;
        public int IntParam;
        public int IntParam2;
        public float FloatParam;
        public float FloatParam2;
        public bool BoolParam;
        public bool BoolParam2;
        public EquipItem Item;
    }
}
