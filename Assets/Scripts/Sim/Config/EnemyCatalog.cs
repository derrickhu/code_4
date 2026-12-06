using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    public readonly struct EnemyTemplateDef
    {
        public readonly EnemyArchetype Type;
        public readonly string Name;
        public readonly string RoleLabel;
        public readonly string ArtKey;
        public readonly EnemyRole Role;
        public readonly EnemyProjectileKind Projectile;
        public readonly float ProjectileSpeed;
        public readonly int BurstCount;
        public readonly bool IsElite;
        public readonly bool IsBoss;
        public readonly float BaseHp;
        public readonly float BaseAtk;
        public readonly float MoveSpeed;
        public readonly float AttackRange;
        public readonly float AttackInterval;
        public readonly float Windup;
        public readonly float VisualScale;
        public readonly int BestiaryJade;
        public readonly int HomeChapter;
        public readonly string Brief;

        public EnemyTemplateDef(
            EnemyArchetype type, string name, string roleLabel, string artKey,
            EnemyRole role, EnemyProjectileKind proj, float projSpeed, int burstCount,
            bool isElite, bool isBoss,
            float baseHp, float baseAtk, float moveSpeed, float attackRange,
            float attackInterval, float windup, float visualScale,
            int bestiaryJade, int homeChapter, string brief)
        {
            Type = type;
            Name = name;
            RoleLabel = roleLabel;
            ArtKey = artKey;
            Role = role;
            Projectile = proj;
            ProjectileSpeed = projSpeed;
            BurstCount = burstCount;
            IsElite = isElite;
            IsBoss = isBoss;
            BaseHp = baseHp;
            BaseAtk = baseAtk;
            MoveSpeed = moveSpeed;
            AttackRange = attackRange;
            AttackInterval = attackInterval;
            Windup = windup;
            VisualScale = visualScale;
            BestiaryJade = bestiaryJade;
            HomeChapter = homeChapter;
            Brief = brief;
        }
    }

    public readonly struct BiomeChapterDef
    {
        public readonly int Index;
        public readonly string Name;
        public readonly string BossArenaName;
        public readonly string BossArenaBgKey;
        public readonly EnemyArchetype BossType;
        public readonly BossMechanicKind BossMechanic;
        public readonly EnemyArchetype[] FrontPool;
        public readonly EnemyArchetype[] MidPool;
        public readonly EnemyArchetype[] BackPool;
        public readonly EnemyArchetype[] ElitePool;

        public BiomeChapterDef(
            int index, string name, string bossArenaName, string bossArenaBgKey,
            EnemyArchetype bossType, BossMechanicKind bossMech,
            EnemyArchetype[] frontPool, EnemyArchetype[] midPool, EnemyArchetype[] backPool, EnemyArchetype[] elitePool)
        {
            Index = index;
            Name = name;
            BossArenaName = bossArenaName;
            BossArenaBgKey = bossArenaBgKey;
            BossType = bossType;
            BossMechanic = bossMech;
            FrontPool = frontPool;
            MidPool = midPool;
            BackPool = backPool;
            ElitePool = elitePool;
        }
    }

    /// <summary>
    /// 《刷宝大侠》180 天长线怪物与首领单一真相配置库（对标《无尽宝藏》×《英雄没有闪》四维乘法扩容架构）：
    /// - 18 套独立水墨骨骼原型（12 只多职能小怪 + 6 位独立首领），严格区分 4 层射程站位带；
    /// - 6 大生态大章 × 6 档周目难度（普通/困难/苦难/噩梦/炼狱/太古）× 8 种精英/首领机制词缀；
    /// - 主线 / 妖王悬赏 / 无尽剑塔 / 仙盟魔尊 / 妖魔图鉴五端共用同一套数据表，0 硬编码漂移。
    /// </summary>
    public static class EnemyCatalog
    {
        public const int TotalArchetypes = 18;
        public const int StagesPerLongChapter = 5;
        public const int TotalChapters = 6;
        public const int StagesPerCycle = 30; // St.1..6 六首领初见章，St.7..36 起每 30 关升 1 档周目难度

        public static readonly string[] DifficultyCycles =
        {
            "普通", "困难", "苦难", "噩梦", "炼狱", "太古"
        };

        public static readonly EnemyTemplateDef[] Templates =
        {
            // ---- 0..4 经典 5 怪（索引 100% 向后兼容旧存档，Archer 射程修正至真远程 3.85）----
            new EnemyTemplateDef(EnemyArchetype.Goblin, "朽木矿工", "近战群", "Enemies/en_goblin",
                EnemyRole.MeleeFront, EnemyProjectileKind.None, 0f, 1, false, false,
                320f, 18f, 2.65f, 1.28f, 1.48f, 0.24f, 0.98f, 15, 0, "成群挥镐冲锋的前排矿妖"),

            new EnemyTemplateDef(EnemyArchetype.Wolf, "狂啸影狼", "高速突进", "Enemies/en_wolf",
                EnemyRole.Flanker, EnemyProjectileKind.None, 0f, 1, false, false,
                275f, 23f, 3.70f, 1.36f, 1.18f, 0.20f, 0.96f, 15, 0, "疾奔扑咬的高频突袭妖兽"),

            new EnemyTemplateDef(EnemyArchetype.Archer, "沼泽骨弓", "远程物理", "Enemies/en_archer",
                EnemyRole.Ranged, EnemyProjectileKind.SoulArrow, 9.2f, 1, false, false,
                245f, 21f, 2.45f, 3.85f, 1.92f, 0.30f, 0.98f, 15, 0, "稳守后排远射幽青毒箭"),

            new EnemyTemplateDef(EnemyArchetype.Knight, "掘墓铁卫", "重盾精英", "Enemies/en_knight",
                EnemyRole.Tank, EnemyProjectileKind.None, 0f, 1, true, false,
                760f, 34f, 1.95f, 1.45f, 1.82f, 0.32f, 1.18f, 20, 2, "重甲长戟镇守前排的精英妖卫"),

            new EnemyTemplateDef(EnemyArchetype.BossTreant, "炎魔牛王", "章节首领", "Enemies/boss_treant",
                EnemyRole.BossMelee, EnemyProjectileKind.None, 0f, 1, false, true,
                11400f, 76f, 2.15f, 1.85f, 1.75f, 0.32f, 1.52f, 40, 0, "墨韵竹林镇守大妖，举盾减伤蓄力重砸"),

            // ---- 5..12 新增 8 只差异化职能小怪 ----
            new EnemyTemplateDef(EnemyArchetype.StoneGolem, "青石傀儡", "石肤重坦", "Enemies/en_stone_golem",
                EnemyRole.Tank, EnemyProjectileKind.None, 0f, 1, true, false,
                840f, 31f, 1.72f, 1.38f, 2.02f, 0.36f, 1.18f, 20, 1, "古寺机关石像，周期凝结石肤减伤30%"),

            new EnemyTemplateDef(EnemyArchetype.FlameBrute, "赤焰力士", "熔锤重击", "Enemies/en_flame_brute",
                EnemyRole.MeleeFront, EnemyProjectileKind.None, 0f, 1, true, false,
                690f, 38f, 2.25f, 1.50f, 1.86f, 0.34f, 1.16f, 20, 5, "赤焰铁锤重砸，阵亡时触发熔火溅射"),

            new EnemyTemplateDef(EnemyArchetype.ShadowAssassin, "鬼面夜叉", "双刃刺客", "Enemies/en_shadow_assassin",
                EnemyRole.Flanker, EnemyProjectileKind.None, 0f, 2, false, false,
                265f, 17f, 4.05f, 1.42f, 1.12f, 0.18f, 0.96f, 15, 2, "疾影突脸的高攻速双刃刺客"),

            new EnemyTemplateDef(EnemyArchetype.BoneSpearman, "骨枪长矛卫", "中距长柄", "Enemies/en_bone_spearman",
                EnemyRole.MidRange, EnemyProjectileKind.None, 0f, 1, false, false,
                340f, 24f, 2.40f, 2.25f, 1.56f, 0.26f, 1.02f, 15, 1, "藏身前排之后的中距长矛突刺兵"),

            new EnemyTemplateDef(EnemyArchetype.VenomToad, "毒瘴蟾妖", "中距喷毒", "Enemies/en_venom_toad",
                EnemyRole.MidRange, EnemyProjectileKind.VenomGlob, 7.6f, 1, false, false,
                335f, 23f, 2.15f, 2.55f, 1.98f, 0.32f, 1.00f, 15, 3, "中距喷吐腐蚀毒液的沼泽大妖"),

            new EnemyTemplateDef(EnemyArchetype.TalismanMage, "符箓妖道", "远程法系", "Enemies/en_talisman_mage",
                EnemyRole.Caster, EnemyProjectileKind.TalismanOrb, 7.8f, 1, false, false,
                235f, 26f, 2.20f, 4.35f, 2.12f, 0.36f, 1.00f, 15, 2, "后排祭出诡异墨火符球远程轰击"),

            new EnemyTemplateDef(EnemyArchetype.CrossbowGuard, "机关连弩手", "远程连射", "Enemies/en_crossbow_guard",
                EnemyRole.Ranged, EnemyProjectileKind.CrossbowBolt, 10.6f, 2, false, false,
                260f, 15f, 2.35f, 4.10f, 2.04f, 0.28f, 1.00f, 15, 4, "稳守后排发射二连琥珀机关弩箭"),

            new EnemyTemplateDef(EnemyArchetype.SoulShaman, "招魂祭司", "远程辅助", "Enemies/en_soul_shaman",
                EnemyRole.Support, EnemyProjectileKind.SoulHealBolt, 7.2f, 1, false, false,
                240f, 16f, 2.05f, 4.65f, 2.25f, 0.34f, 1.02f, 20, 3, "极远后排持幡施法，为前排回血套盾"),

            // ---- 13..17 新增 5 位独立外观 + 独立机制大妖首领 ----
            new EnemyTemplateDef(EnemyArchetype.BossIronGolem, "玄甲石魔将", "章节首领", "Enemies/boss_iron_golem",
                EnemyRole.BossMelee, EnemyProjectileKind.None, 0f, 1, false, true,
                11400f, 76f, 1.98f, 1.85f, 1.82f, 0.34f, 1.54f, 40, 1, "银杏孤峰巨盾魔将，玄铁金身减免直伤"),

            new EnemyTemplateDef(EnemyArchetype.BossBloodWolf, "血影妖狼王", "章节首领", "Enemies/boss_blood_wolf",
                EnemyRole.BossMelee, EnemyProjectileKind.None, 0f, 1, false, true,
                11400f, 76f, 2.95f, 1.78f, 1.52f, 0.24f, 1.50f, 40, 2, "伏妖古刹血影巨狼，嗜血四连狂扑"),

            new EnemyTemplateDef(EnemyArchetype.BossBoneShaman, "白骨毒巫王", "远程首领", "Enemies/boss_bone_shaman",
                EnemyRole.BossRanged, EnemyProjectileKind.VenomGlob, 8.2f, 2, false, true,
                11000f, 68f, 2.05f, 3.75f, 1.90f, 0.34f, 1.50f, 40, 3, "幽冥沼泽法系妖王，远射毒雾并召卒回血"),

            new EnemyTemplateDef(EnemyArchetype.BossFrostPuppet, "玄冰剑傀主", "御剑首领", "Enemies/boss_frost_puppet",
                EnemyRole.BossRanged, EnemyProjectileKind.FrostBlade, 10.2f, 2, false, true,
                11600f, 72f, 2.20f, 3.15f, 1.78f, 0.30f, 1.52f, 40, 4, "寒霜剑冢古傀剑尊，御剑齐射伴寒霜荆棘"),

            new EnemyTemplateDef(EnemyArchetype.BossInfernoLord, "九幽焚天魔尊", "终极魔尊", "Enemies/boss_inferno_lord",
                EnemyRole.BossMelee, EnemyProjectileKind.InfernoMeteor, 8.8f, 1, false, true,
                12000f, 78f, 2.25f, 2.20f, 1.68f, 0.32f, 1.58f, 50, 5, "赤焰妖窟与仙盟镇压魔尊，陨火轰炸+半血二阶段"),
        };

        public static readonly BiomeChapterDef[] Chapters =
        {
            new BiomeChapterDef(0, "墨韵竹林", "赤炎焚林妖坛", "Bg/boss_arena_0", EnemyArchetype.BossTreant, BossMechanicKind.MoltenShield,
                new[] { EnemyArchetype.Goblin, EnemyArchetype.Wolf },
                new[] { EnemyArchetype.BoneSpearman, EnemyArchetype.VenomToad },
                new[] { EnemyArchetype.Archer },
                new[] { EnemyArchetype.Knight }),

            new BiomeChapterDef(1, "银杏孤峰", "玄铁古峰天坛", "Bg/boss_arena_1", EnemyArchetype.BossIronGolem, BossMechanicKind.IronArmor,
                new[] { EnemyArchetype.Goblin, EnemyArchetype.Wolf },
                new[] { EnemyArchetype.BoneSpearman },
                new[] { EnemyArchetype.CrossbowGuard, EnemyArchetype.Archer },
                new[] { EnemyArchetype.StoneGolem, EnemyArchetype.Knight }),

            new BiomeChapterDef(2, "伏妖古刹", "血月伏妖荒殿", "Bg/boss_arena_2", EnemyArchetype.BossBloodWolf, BossMechanicKind.FrenzyAssault,
                new[] { EnemyArchetype.Wolf, EnemyArchetype.ShadowAssassin },
                new[] { EnemyArchetype.BoneSpearman },
                new[] { EnemyArchetype.TalismanMage, EnemyArchetype.SoulShaman },
                new[] { EnemyArchetype.Knight, EnemyArchetype.StoneGolem }),

            new BiomeChapterDef(3, "幽冥沼泽", "幽冥骨渊祭坛", "Bg/boss_arena_3", EnemyArchetype.BossBoneShaman, BossMechanicKind.VenomSummon,
                new[] { EnemyArchetype.Goblin, EnemyArchetype.ShadowAssassin },
                new[] { EnemyArchetype.VenomToad, EnemyArchetype.BoneSpearman },
                new[] { EnemyArchetype.Archer, EnemyArchetype.SoulShaman },
                new[] { EnemyArchetype.StoneGolem, EnemyArchetype.Knight }),

            new BiomeChapterDef(4, "寒霜剑冢", "寒霜断剑冰渊", "Bg/boss_arena_4", EnemyArchetype.BossFrostPuppet, BossMechanicKind.FrostThorns,
                new[] { EnemyArchetype.ShadowAssassin, EnemyArchetype.Wolf },
                new[] { EnemyArchetype.BoneSpearman },
                new[] { EnemyArchetype.CrossbowGuard, EnemyArchetype.TalismanMage },
                new[] { EnemyArchetype.Knight, EnemyArchetype.StoneGolem }),

            new BiomeChapterDef(5, "赤焰妖窟", "九幽焚天魔殿", "Bg/boss_arena_5", EnemyArchetype.BossInfernoLord, BossMechanicKind.InfernoPhase,
                new[] { EnemyArchetype.FlameBrute, EnemyArchetype.ShadowAssassin },
                new[] { EnemyArchetype.VenomToad, EnemyArchetype.BoneSpearman },
                new[] { EnemyArchetype.TalismanMage, EnemyArchetype.CrossbowGuard, EnemyArchetype.SoulShaman },
                new[] { EnemyArchetype.FlameBrute, EnemyArchetype.StoneGolem }),
        };

        public static EnemyTemplateDef Get(EnemyArchetype type)
        {
            int idx = (int)type;
            if (idx >= 0 && idx < Templates.Length) return Templates[idx];
            return Templates[0];
        }

        /// <summary>
        /// 关卡章节与周目映射真源：
        /// - 第 1~6 关：首轮 6 大水墨生态与 6 位独立首领逐一亮相（0 撞脸，首 15 分钟体验满格新鲜感）；
        /// - 第 7 关起：按 6 大章 × 每章 5 关 = 30 关完整长线循环，每 30 关自动升 1 档周目难度（困难/苦难/噩梦/炼狱/太古）并叠加精英/首领词缀！
        /// </summary>
        public static void ResolveStageChapter(
            int stageIndex,
            out int chapterIdx, out string biomeName,
            out int cycleIdx, out string cycleName)
        {
            int st = Math.Max(1, stageIndex);
            if (st <= 6)
            {
                chapterIdx = st - 1;
                cycleIdx = 0;
            }
            else
            {
                int offset = st - 7;
                chapterIdx = (offset / StagesPerLongChapter) % TotalChapters;
                cycleIdx = Math.Min(DifficultyCycles.Length - 1, (offset / StagesPerCycle) + 1);
                // 第 7~36 关仍属于普通长线展开，37 关起正式切入「困难」周目
                if (st <= 36) cycleIdx = 0;
                else cycleIdx = Math.Min(DifficultyCycles.Length - 1, ((st - 37) / StagesPerCycle) + 1);
            }
            biomeName = Chapters[chapterIdx].Name;
            cycleName = DifficultyCycles[cycleIdx];
        }

        public static string FormatStageBadge(int stageIndex)
        {
            ResolveStageChapter(stageIndex, out _, out string biome, out int cycleIdx, out string cycleName);
            return cycleIdx > 0 ? $"[{cycleName}·{biome}] 第 {stageIndex} 关" : $"[{biome}] 第 {stageIndex} 关";
        }

        public static EnemyArchetype GetStageBossArchetype(int stageIndex)
        {
            ResolveStageChapter(stageIndex, out int chIdx, out _, out _, out _);
            return Chapters[chIdx].BossType;
        }

        public static BossMechanicKind GetStageBossMechanic(int stageIndex)
        {
            ResolveStageChapter(stageIndex, out int chIdx, out _, out _, out _);
            return Chapters[chIdx].BossMechanic;
        }

        public static int GetCounterSpecForMechanic(BossMechanicKind mech)
        {
            return mech switch
            {
                BossMechanicKind.MoltenShield => 0,  // 狂刃
                BossMechanicKind.IronArmor => 1,     // 墨风
                BossMechanicKind.FrenzyAssault => 2, // 霸体
                BossMechanicKind.VenomSummon => 1,   // 墨风（剑雨清场+真伤穿透）
                BossMechanicKind.FrostThorns => 0,   // 狂刃（高爆重斩避高频刮痧）
                BossMechanicKind.InfernoPhase => 2,  // 霸体（护盾抗陨火+反震二阶段）
                _ => 0
            };
        }

        public static void GetBossDisplayInfo(
            BossMechanicKind mech,
            out EnemyArchetype bossType,
            out string title,
            out string artKey,
            out string mechTag,
            out string mechDesc,
            out int counterSpec)
        {
            counterSpec = GetCounterSpecForMechanic(mech);
            switch (mech)
            {
                case BossMechanicKind.MoltenShield:
                    bossType = EnemyArchetype.BossTreant;
                    title = "炎魔牛王";
                    mechTag = "炎魔护盾·裂地";
                    mechDesc = "炎魔护盾减伤50% + 熔岩裂地爆柱 · 狂刃破盾虚弱+55%";
                    break;
                case BossMechanicKind.IronArmor:
                    bossType = EnemyArchetype.BossIronGolem;
                    title = "玄甲石魔将";
                    mechTag = "玄铁金身·盾撞";
                    mechDesc = "玄铁金身减直伤64% + 镇岳巨盾冲撞 · 墨风真伤穿透";
                    break;
                case BossMechanicKind.FrenzyAssault:
                    bossType = EnemyArchetype.BossBloodWolf;
                    title = "血影妖狼王";
                    mechTag = "血月连袭·扑杀";
                    mechDesc = "嗜血四连袭 + 血月十字扑杀吸血 · 霸体玄甲反震克制";
                    break;
                case BossMechanicKind.VenomSummon:
                    bossType = EnemyArchetype.BossBoneShaman;
                    title = "白骨毒巫王";
                    mechTag = "冥毒召魂·毒潭";
                    mechDesc = "可打断冥毒咏唱(眩晕破招!) + 腐骨毒潭 · 墨风清场";
                    break;
                case BossMechanicKind.FrostThorns:
                    bossType = EnemyArchetype.BossFrostPuppet;
                    title = "玄冰剑傀主";
                    mechTag = "寒霜荆棘·剑阵";
                    mechDesc = "寒霜荆棘反伤 + 万冰御剑齐射 + 极寒霜环 · 狂刃爆发";
                    break;
                default:
                    bossType = EnemyArchetype.BossInfernoLord;
                    title = "九幽焚天魔尊";
                    mechTag = "焚天二阶·陨火";
                    mechDesc = "九幽陨火连轰 + 焚天魔月斩 + 半血狂暴护盾 · 霸体硬抗";
                    break;
            }
            artKey = Get(bossType).ArtKey;
        }

        /// <summary>获取首领妖域场景名称、贴图路径与主题氛围色（主线与悬赏/仙盟副本共用单一真相）。</summary>
        public static void GetBossArenaInfo(int chapterIdx, out string arenaName, out string bgKey)
        {
            int idx = Math.Clamp(chapterIdx, 0, Chapters.Length - 1);
            arenaName = Chapters[idx].BossArenaName;
            bgKey = Chapters[idx].BossArenaBgKey;
        }

        public static string GetBossSkillDisplayName(BossSkillKind skill)
        {
            return skill switch
            {
                BossSkillKind.MoltenSlam => "熔岩裂地爆柱",
                BossSkillKind.FlameStompWave => "烈焰践踏波",
                BossSkillKind.ShieldCharge => "镇岳盾撞",
                BossSkillKind.BronzeQuake => "玄铁震岳击",
                BossSkillKind.BloodLeapClaw => "血月十字扑杀",
                BossSkillKind.VenomRitualChannel => "冥毒唤骨咏唱",
                BossSkillKind.VenomPool => "腐骨毒潭阵",
                BossSkillKind.FrostSwordVolley => "万冰御剑齐射",
                BossSkillKind.FrostNova => "极寒碎冰环",
                BossSkillKind.MeteorBarrage => "九幽陨火连轰",
                BossSkillKind.InfernoDemonSlash => "焚天魔月斩",
                _ => "妖王绝技"
            };
        }

        public static string FormatAffixPrefix(EnemyAffixFlags affixes)
        {
            if (affixes == EnemyAffixFlags.None) return "";
            var tags = new List<string>(2);
            if ((affixes & EnemyAffixFlags.Swift) != 0) tags.Add("疾风");
            if ((affixes & EnemyAffixFlags.Frenzy) != 0) tags.Add("狂暴");
            if ((affixes & EnemyAffixFlags.Ironhide) != 0) tags.Add("坚甲");
            if ((affixes & EnemyAffixFlags.Thorns) != 0) tags.Add("荆棘");
            if ((affixes & EnemyAffixFlags.Vampiric) != 0) tags.Add("嗜血");
            if ((affixes & EnemyAffixFlags.Multishot) != 0) tags.Add("连射");
            if ((affixes & EnemyAffixFlags.Shielded) != 0) tags.Add("结界");
            if ((affixes & EnemyAffixFlags.Regen) != 0) tags.Add("再生");
            return tags.Count > 0 ? $"[{string.Join("·", tags)}]" : "";
        }

        /// <summary>按关卡与周目为精英或高周目首领抽选合规词缀（第 1~2 关保持纯净教学，第 3 关起精英带 1 词缀，困难周目+ 带双词缀）。</summary>
        public static EnemyAffixFlags RollAffixes(int stageIndex, bool isBoss, bool isRanged, Random rng)
        {
            if (rng == null) return EnemyAffixFlags.None;
            ResolveStageChapter(stageIndex, out _, out _, out int cycleIdx, out _);
            int wantCount = 0;
            if (isBoss)
                wantCount = cycleIdx >= 2 ? 2 : (cycleIdx >= 1 || stageIndex >= 12 ? 1 : 0);
            else
                wantCount = cycleIdx >= 1 ? 2 : (stageIndex >= 3 ? 1 : 0);

            if (wantCount <= 0) return EnemyAffixFlags.None;

            EnemyAffixFlags[] pool = isRanged
                ? new[] { EnemyAffixFlags.Swift, EnemyAffixFlags.Frenzy, EnemyAffixFlags.Multishot, EnemyAffixFlags.Shielded, EnemyAffixFlags.Vampiric }
                : new[] { EnemyAffixFlags.Swift, EnemyAffixFlags.Frenzy, EnemyAffixFlags.Ironhide, EnemyAffixFlags.Thorns, EnemyAffixFlags.Vampiric, EnemyAffixFlags.Shielded, EnemyAffixFlags.Regen };

            EnemyAffixFlags mask = EnemyAffixFlags.None;
            for (int i = 0; i < wantCount; i++)
            {
                var pick = pool[rng.Next(pool.Length)];
                mask |= pick;
            }
            return mask;
        }
    }
}
