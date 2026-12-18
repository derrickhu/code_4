using System;
using System.Collections.Generic;

namespace ShadowForge.Sim
{
    /// <summary>
    /// 第一期核心 Demo 战斗与刷宝换装纯逻辑引擎（零 UnityEngine 依赖，可完整 NUnit 确定性压测）。
    /// 核心改进：
    /// 1. 独立 _outOfTickEvents 队列：任何 UI 交互（手动穿戴/分解/升级熔炉/手点技能）绝不被下一帧 Tick 清空丢失。
    /// 2. 3 段重剑连击 + 精准前摇命中节拍（PendingStrike）：伤害与刀光严格落在刀锋触敌瞬间，告别隔空滑步。
    /// 3. 近身实打实交战距离：主角剑锋真实斩入怪物身体。
    /// </summary>
    public sealed class BattleSim
    {
        public const float HeroX = -2.05f;
        public const float MeleeReach = 1.72f;
        public const float SpawnX = 5.2f;
        public const float MaxVisibleCombatX = 3.55f; // 严禁击杀仍在屏幕右侧未露面的怪物（防“没打到怪却消失”）
        public const float MaxKnockbackX = 3.25f;     // 击退严禁将怪物推出屏幕右侧视野外
        public const int WavesPerStage = 5;
        public const float BossTimeLimit = 40f;

        readonly Random _rng;
        int _nextId = 1;

        public BattleMode Mode { get; private set; } = BattleMode.MainCampaign;
        public BattlePhase Phase { get; private set; } = BattlePhase.Running;
        public int StageIndex { get; private set; } = 1;
        public int WaveInStage { get; private set; } = 0; // 0..WavesPerStage
        public float RunProgressTimer { get; private set; }
        public float ScrollSpeed { get; private set; }
        public float DungeonTimerLeft { get; private set; }
        public float DungeonTimeLimit { get; private set; } = 25f;
        public float DungeonElapsedSec { get; private set; }
        public long DungeonDamageDealt { get; private set; }
        public int DungeonFloor { get; private set; } = 1;
        public int DungeonSubWave { get; private set; } = 1;
        public int DungeonSubWaveTotal { get; private set; } = 1;
        public float DungeonProgress01 { get; private set; }
        public int DungeonMilestonesCleared { get; private set; }
        public float DungeonIntroTimer { get; private set; }
        public float DungeonResultAnimTimer { get; private set; }
        public bool HoldDungeonResultForUi { get; set; } = false; // 由 BattleHudView 开启：实机 UI 停留秘境场景展示结算大弹窗直至玩家确认；纯 Sim 无头仿真自动退场
        public bool DungeonLastVictory { get; private set; }
        public BattleMode DungeonLastMode { get; private set; }
        public string DungeonActiveAffix { get; private set; } = "";
        int _dungeonWaveInitialCount = 1;

        public int HeroLevel { get; private set; } = 1;
        public int HeroExp { get; private set; } = 0;
        // 阶梯稳健升级曲线：前 3 级约 25~55s 渐进解锁二阶技能，5m 约 Lv.6~7，15m 约 Lv.11~14，彻底告别每 5 秒刷屏升级
        public int HeroExpNeed => 105 + (HeroLevel - 1) * 90 + (HeroLevel - 1) * (HeroLevel - 1) * 22;
        public int HeroHp { get; private set; }
        public int HeroShield { get; private set; }
        public float HeroShieldTimer { get; private set; }
        public float FrenzyTimer { get; private set; }
        public float HeroRage { get; private set; } // 0..100
        public HeroStats Stats { get; private set; } = new HeroStats();

        public int Gold { get; private set; } = 0;
        public int ArcaneDust { get; private set; } = 0;
        public int ForgeLevel { get; private set; } = 1;
        public int TotalKills { get; private set; } = 0;
        public int TotalDrops { get; private set; } = 0;
        public int TotalModalPopups { get; private set; } = 0;
        public int EquipVisualRevision { get; private set; } = 0;
        public void BumpEquipVisualRevision() => EquipVisualRevision++;

        // 微创新 #2A：【墨火剑意 · 一指斩天】全屏无双必杀槽（0..100，攻击/暴击/放技攒满，手点 ×1.25 爆发或自动智能释放，0 魂晶消耗！）
        public const float SwordIntentMax = 100f;
        public float SwordIntent { get; private set; } = 0f;
        public bool IsSwordIntentReady => SwordIntent >= SwordIntentMax;
        public int TotalSwordIntentCasts { get; private set; } = 0;
        public bool AutoCastSwordIntent { get; set; } = true;
        float _swordIntentReadyHoldTimer = 0f;

        public void AddSwordIntent(float delta)
        {
            if (delta <= 0f) return;
            SwordIntent = Math.Min(SwordIntentMax, SwordIntent + delta);
        }

        public void DebugSetSwordIntent(float value)
        {
            SwordIntent = Math.Clamp(value, 0f, SwordIntentMax);
            if (!IsSwordIntentReady) _swordIntentReadyHoldTimer = 0f;
        }

        public bool AutoCastSkills { get; set; } = true;
        public bool IsPaused { get; set; } = false;
        public bool AutoEquipBetter { get; set; } = false;
        public bool AutoSalvageWorse { get; set; } = true;
        public bool AutoChallengeBoss { get; set; } = false;
        public int MinKeepRarity { get; set; } = 3;
        public float SpeedScale { get; set; } = 1.0f;
        public float ForgeLuckBoost { get; set; } = 0f;
        public float LiveOpsBossHpMult { get; set; } = 1.0f;
        public float LiveOpsDropRateMult { get; set; } = 1.0f;
        public int ForgeEpicPity { get; set; } = 0;
        public int ForgeLegPity { get; set; } = 0;
        public Action<HeroStats> MetaStatsHook { get; set; }
        /// <summary>主线/波次综合首领挑战门控钩子（由 GameSession 注入，自动挑战与手动挑战共用唯一真源）。</summary>
        public Func<bool> CanChallengeBossHook { get; set; }
        /// <summary>主线刷怪释放技能时消耗魂晶的回调（入参=期望消耗倍数 1..10，返回=实际消耗魂晶数；<=0 代表魂晶耗尽，停放技能但保留免费普攻平A！）。</summary>
        public Func<int, int> ConsumeSoulForSkillHook { get; set; }
        /// <summary>查询当前可用魂晶余额（未注入时默认无限，确保纯战斗仿真单测无外部依赖）。</summary>
        public Func<int> GetAvailableSoulHook { get; set; }
        /// <summary>向下兼容旧钩子名称（不再于掉落期二次扣晶）。</summary>
        public Func<int, int> ConsumeSoulForBattleDropHook { get; set; }
        public int SoulDropMultiplier { get; set; } = 1;
        /// <summary>当前是否处于「主线小怪刷宝」态（仅此态放技能消耗魂晶；关底首领战与全部秘境副本放技能 100% 免费！）。</summary>
        public bool IsMainMobSkillCostActive => Mode == BattleMode.MainCampaign && (Phase == BattlePhase.Running || Phase == BattlePhase.Fighting);
        /// <summary>主线刷怪期间魂晶是否已耗尽（归 0 时技能停放但保留免费普攻平 A，绝不卡死罚站！）。</summary>
        public bool IsSkillStarvedOfSoul => IsMainMobSkillCostActive && GetAvailableSoulHook != null && GetAvailableSoulHook() <= 0;
        /// <summary>最近一次耗魂晶放技能赋予的增幅倍数（同时决定主线击杀的「掉落倍数」与「经验倍数」）。</summary>
        public int ActiveSoulSkillMult { get; private set; } = 0;
        float _soulEmpowerTimer = 0f;
        float _orbTapGcd = 0f;
        float _tapAssistCd = 0f;
        public int TotalTapAssists { get; private set; } = 0;

        // 三大武学流派实时战斗触发链状态（0=狂刃炽印破盾 / 1=墨风墨焰引爆 / 2=霸体玄甲反震）
        public int ActiveSpecIndex { get; private set; } = 0;
        public int BlazingMarkStacks { get; private set; } = 0;
        public float BulwarkShieldCooldown { get; private set; } = 0f;
        public float BulwarkReflectCooldown { get; private set; } = 0f;
        public int LastSpecProcCount { get; private set; } = 0;
        public int LastBossShieldBreaks { get; private set; } = 0;

        public void SetActiveSpec(int specIdx)
        {
            int next = Math.Clamp(specIdx, 0, 2);
            if (ActiveSpecIndex != next)
            {
                ActiveSpecIndex = next;
                BlazingMarkStacks = 0;
                BulwarkShieldCooldown = 0.6f;
                BulwarkReflectCooldown = 0f;
            }
        }

        public static BossMechanicKind GetStageBossMechanic(int stageIndex)
            => EnemyCatalog.GetStageBossMechanic(stageIndex);

        public static int GetCounterSpecForMechanic(BossMechanicKind mech)
            => EnemyCatalog.GetCounterSpecForMechanic(mech);

        public static void GetBossArchetypeInfo(
            int stageIndex, out BossMechanicKind mech, out string title,
            out string mechTag, out string mechDesc, out int counterSpec)
        {
            GetBossArchetypeInfo(stageIndex, out mech, out _, out title, out _, out mechTag, out mechDesc, out counterSpec);
        }

        public static void GetBossArchetypeInfo(
            int stageIndex, out BossMechanicKind mech, out EnemyArchetype bossType,
            out string title, out string artKey, out string mechTag, out string mechDesc, out int counterSpec)
        {
            mech = EnemyCatalog.GetStageBossMechanic(stageIndex);
            EnemyCatalog.GetBossDisplayInfo(mech, out bossType, out title, out artKey, out mechTag, out mechDesc, out counterSpec);
        }

        public float BossTimerLeft { get; private set; }
        public bool BossReady => WaveInStage >= WavesPerStage && Phase != BattlePhase.BossFight && Phase != BattlePhase.BossIntro && Phase != BattlePhase.StageClear;

        public readonly EquipItem[] Equipped = new EquipItem[12];
        public readonly List<SkillSlotState> Skills = new List<SkillSlotState>();
        public readonly List<EnemyUnit> Enemies = new List<EnemyUnit>();
        public readonly List<GroundLoot> GroundLoots = new List<GroundLoot>();
        public readonly Queue<EquipItem> PendingLoot = new Queue<EquipItem>();
        public EquipItem ActiveModalLoot { get; private set; }
        public bool ActiveModalLootFromSoulCrystal { get; private set; }
        public bool ActiveModalLootFromBoss { get; private set; }

        public int EquippedSlotCount
        {
            get
            {
                int cnt = 0;
                for (int i = 0; i < Equipped.Length; i++)
                    if (Equipped[i] != null) cnt++;
                return cnt;
            }
        }

        public readonly List<BattleEvent> Events = new List<BattleEvent>(64);
        readonly List<BattleEvent> _outOfTickEvents = new List<BattleEvent>(32);
        bool _inTick;

        struct PendingStrike
        {
            public float Delay;
            public float DamageMult;
            public float MinReach;
            public float Reach;
            public float Knockback;
            public int StrikeKind; // 0/1/2 普攻三连，10 狂怒顺劈，12 裂地重斩，14 万剑归宗，15 剑灵飞弹
            public bool Heavy;
            public float RageGain;
            public bool ApplyVulnerable;
            public float StunSeconds;
            public bool BonusBossDamage;
            public bool IsSkill;
            public int SpecificTargetId;
            public int MaxTargets;
            public bool SuppressImpactEvent;
        }
        struct PendingSkillWave
        {
            public float Delay;
            public int SkillBookId;
            public int RuneIndex;
            public int WaveIndex;
            public float DamageMult;
            public float Reach;
            public float Knockback;
            public float StunSeconds;
            public bool ApplyVulnerable;
            public float BossBonusDmgPct;
            public float ExtraCritRate;
            public float ExtraCritDmgBonus;
            public int BurnStacksToAdd;
            public float ShieldShredMult;
            public float DirectBossShieldStripPct;
            public float HealMaxHpPct;
            public float ShieldMaxHpPct;
            public float LifestealBonusPct;
            public bool OverflowHealToShield;
            public float RageGain;
            public float SwordIntentGain;
            public bool IgnoreIronArmor;
            public bool RefundCdOnKillOrBreak;
            public int SourceSlotIdx;
            public bool Heavy;
        }
        readonly List<PendingSkillWave> _pendingSkillWaves = new List<PendingSkillWave>(16);

        float _whirlwindDamageMult = 0.76f;
        int _whirlwindRuneIndex = 0;
        float _swordRainDamageMult = 1.38f;
        int _swordRainRuneIndex = 0;

        readonly List<PendingStrike> _pendingStrikes = new List<PendingStrike>(8);

        struct PendingEnemyStrike
        {
            public int EnemyId;
            public EnemyArchetype Type;
            public EnemyProjectileKind Projectile;
            public bool IsProjectile;
            public bool IsVampiric;
            public float Delay;
            public int Damage;
        }
        readonly List<PendingEnemyStrike> _pendingEnemyStrikes = new List<PendingEnemyStrike>(16);
        float _thornsReflectCd;

        float _attackCooldown;
        int _comboIndex;
        float _skillLockTimer;
        float _autoSkillGcd;
        int _whirlwindTicksLeft;
        float _whirlwindTickTimer;
        bool _whirlwindBloodRune;
        int _swordRainWavesLeft;
        float _swordRainTimer;
        bool _swordRainSingleBurst;
        float _phaseTimer;
        bool _firstDropGuaranteed = true;
        float _dropCooldown = 0f;
        float _modalGapTimer = 0f;
        int _savedCampaignStage = 1;
        int _savedCampaignWave = 0;

        readonly int[] _equippedSpiritIds = { -1, -1 };
        readonly int[] _equippedSpiritStars = { 1, 1 };
        readonly float[] _spiritCooldowns = { 3.2f, 5.4f };
        float _spiritBondComboCd = 5.0f;
        public int TotalSpiritBondCombos { get; private set; } = 0;

        public int[] ActiveSpiritIds => _equippedSpiritIds;

        public BattleSim(int seed = 202612)
        {
            _rng = new Random(seed);
            InitSkills();
            InitStarterGear();
            RecalcStats(true);
            StartNextWave();
        }

        void InitSkills()
        {
            Skills.Clear();
            // 对标《无尽宝藏》《英雄没有闪》独立冷却循环体系（RageCost = 0，彻底消灭低费技能吸干怒气导致高阶技能永不自动释放的饿死病！）
            // 5 个战斗槽默认装载首发 5 招（bookId = 0..4），玩家可在武学殿自由替换 15 招国潮神技秘籍！
            for (int i = 0; i < 5; i++)
            {
                var def = SkillAndTalentConfig.GetHeroSkill(i);
                Skills.Add(new SkillSlotState
                {
                    Id = (SkillId)i,
                    SkillBookId = def.Id,
                    Name = def.Name,
                    IconKey = def.IconKey,
                    Rarity = def.Rarity,
                    RoleTag = def.RoleTag,
                    FeelSummary = def.FeelLine,
                    ElementHex = def.ElementHex,
                    Cooldown = def.Cooldown,
                    RageCost = 0f,
                    Unlocked = true,
                    Level = 1,
                    Star = 1,
                    RuneIndex = 0,
                    DamageMult = def.DamageMult
                });
            }
        }

        public void SyncHeroSkillLoadout(int[] equippedBookIds, int[] ownedLevels, int[] ownedStars, int[] ownedRunes, int sp0, int star0, int sp1, int star1)
        {
            for (int i = 0; i < Skills.Count; i++)
            {
                int bookId = (equippedBookIds != null && i < equippedBookIds.Length)
                    ? Math.Clamp(equippedBookIds[i], 0, SkillAndTalentConfig.TotalHeroSkills - 1)
                    : i;
                var def = SkillAndTalentConfig.GetHeroSkill(bookId);
                var sk = Skills[i];
                sk.SkillBookId = bookId;
                sk.Name = def.Name;
                sk.IconKey = def.IconKey;
                sk.Rarity = def.Rarity;
                sk.RoleTag = def.RoleTag;
                sk.FeelSummary = def.FeelLine;
                sk.ElementHex = def.ElementHex;
                sk.Cooldown = def.Cooldown;
                sk.DamageMult = def.DamageMult;
                if (sk.CooldownLeft > sk.Cooldown) sk.CooldownLeft = sk.Cooldown;

                sk.Level = (ownedLevels != null && bookId < ownedLevels.Length) ? Math.Max(1, ownedLevels[bookId]) : Math.Max(1, sk.Level);
                sk.Star = (ownedStars != null && bookId < ownedStars.Length) ? Math.Max(1, ownedStars[bookId]) : 1;
                sk.RuneIndex = (ownedRunes != null && bookId < ownedRunes.Length) ? Math.Clamp(ownedRunes[bookId], 0, 2) : 0;
            }
            _equippedSpiritIds[0] = sp0;
            _equippedSpiritStars[0] = Math.Max(1, star0);
            _equippedSpiritIds[1] = sp1;
            _equippedSpiritStars[1] = Math.Max(1, star1);
        }

        public void SyncSkillsAndSpirits(int[] skillLevels, int[] skillRunes, int sp0, int star0, int sp1, int star1)
        {
            for (int i = 0; i < Skills.Count; i++)
            {
                if (skillLevels != null && i < skillLevels.Length)
                    Skills[i].Level = Math.Max(1, skillLevels[i]);
                if (skillRunes != null && i < skillRunes.Length)
                    Skills[i].RuneIndex = Math.Clamp(skillRunes[i], 0, 2);
            }
            _equippedSpiritIds[0] = sp0;
            _equippedSpiritStars[0] = Math.Max(1, star0);
            _equippedSpiritIds[1] = sp1;
            _equippedSpiritStars[1] = Math.Max(1, star1);
        }

        void InitStarterGear()
        {
            // 开局纯裸身武侠少侠：只有 1 把初始重剑，其余 11 个部位全空！打怪爆装穿上即实时蜕变！
            Equipped[(int)EquipSlot.Weapon] = CreatePresetItem(EquipSlot.Weapon, Rarity.Common, 1, 0);
            EquipVisualRevision++;
        }

        public void RecalcStats(bool fillHp = false)
        {
            float hpPct = Stats.MaxHp > 0 ? (float)HeroHp / Stats.MaxHp : 1f;
            EvaluateHeroStatsForCurrentLoadout(Stats);
            HeroHp = fillHp ? Stats.MaxHp : Math.Clamp((int)Math.Round(Stats.MaxHp * hpPct), 1, Stats.MaxHp);
        }

        void EvaluateHeroStatsForCurrentLoadout(HeroStats dst)
        {
            int maxHp = 420 + (HeroLevel - 1) * 85;
            int atk = 36 + (HeroLevel - 1) * 8;
            int def = 10 + (HeroLevel - 1) * 3;
            float crit = 0.10f;
            float critDmg = 0f;
            float lifesteal = 0.06f;
            float aspd = 1.0f;

            for (int i = 0; i < Equipped.Length; i++)
            {
                var eq = Equipped[i];
                if (eq == null) continue;
                maxHp += eq.MaxHp;
                atk += eq.Attack;
                def += eq.Defense;
                crit += eq.CritRate;
                critDmg += eq.CritDamage;
                lifesteal += eq.Lifesteal;
                aspd += eq.AttackSpeed;
            }

            dst.MaxHp = maxHp;
            dst.Attack = atk;
            dst.Defense = def;
            dst.CritRate = crit;
            dst.CritMult = 1.60f + critDmg;
            dst.Lifesteal = lifesteal;
            dst.AttackSpeed = aspd;
            dst.SkillDamageBonus = 0f;
            dst.BossDamageBonus = 0f;

            if (MetaStatsHook != null)
            {
                MetaStatsHook.Invoke(dst);
            }
            else
            {
                dst.CritRate = Math.Clamp(dst.CritRate, 0.05f, SimBalance.MaxCritRate);
                dst.CritMult = Math.Clamp(dst.CritMult, 1.50f, SimBalance.MaxCritMult);
                dst.Lifesteal = Math.Clamp(dst.Lifesteal, 0.05f, SimBalance.MaxLifesteal);
                dst.AttackSpeed = Math.Clamp(dst.AttackSpeed, 0.80f, SimBalance.MaxAttackSpeed);
                dst.TotalPower = SimBalance.CalcHeroPower(dst);
            }
        }

        /// <summary>
        /// 零副作用精准预估穿戴某件装备后的真实总战力增量（完整计入 2/4/6 件套羁绊、槽位强化倍率与副属性软溢转化）。
        /// 杜绝高单件评分替换拆散 6 件套导致总战力反降的“伪提升”陷阱！
        /// </summary>
        public int PreviewEquipPowerDelta(EquipItem candidate)
        {
            if (candidate == null) return 0;
            int slotIdx = (int)candidate.Slot;
            if (slotIdx < 0 || slotIdx >= Equipped.Length) return 0;
            var prev = Equipped[slotIdx];
            if (ReferenceEquals(prev, candidate)) return 0;

            var baseline = new HeroStats();
            EvaluateHeroStatsForCurrentLoadout(baseline);

            var scratch = new HeroStats();
            Equipped[slotIdx] = candidate;
            try
            {
                EvaluateHeroStatsForCurrentLoadout(scratch);
            }
            finally
            {
                Equipped[slotIdx] = prev;
            }
            return scratch.TotalPower - baseline.TotalPower;
        }

        public void Tick(float rawDt)
        {
            _inTick = true;
            try
            {
                // 保留所有自上一帧以来由 UI 交互（手动穿戴/分解/升级/手点技能）发出的事件，绝不丢失！
                Events.Clear();
                if (_outOfTickEvents.Count > 0)
                {
                    Events.AddRange(_outOfTickEvents);
                    _outOfTickEvents.Clear();
                }

                // 战斗暂停门控：冻结战斗进度、计时、怪物移动与攻击，同时保持界面/装备/设置 100% 流畅操作！
                if (IsPaused)
                {
                    ScrollSpeed = 0f;
                    return;
                }

                float realDt = Math.Clamp(rawDt, 0f, 0.1f);
                float dt = realDt * SpeedScale;

                // 技能 CD、护盾与狂暴 Buff 刷新
                for (int i = 0; i < Skills.Count; i++)
                {
                    if (Skills[i].CooldownLeft > 0f)
                        Skills[i].CooldownLeft = Math.Max(0f, Skills[i].CooldownLeft - dt);
                }
                if (HeroShieldTimer > 0f)
                {
                    HeroShieldTimer = Math.Max(0f, HeroShieldTimer - dt);
                    if (HeroShieldTimer <= 0f) HeroShield = 0;
                }
                if (FrenzyTimer > 0f)
                    FrenzyTimer = Math.Max(0f, FrenzyTimer - dt);
                if (BulwarkReflectCooldown > 0f)
                    BulwarkReflectCooldown = Math.Max(0f, BulwarkReflectCooldown - dt);
                if (_thornsReflectCd > 0f)
                    _thornsReflectCd = Math.Max(0f, _thornsReflectCd - dt);
                if (_orbTapGcd > 0f)
                    _orbTapGcd = Math.Max(0f, _orbTapGcd - realDt);
                if (_tapAssistCd > 0f)
                    _tapAssistCd = Math.Max(0f, _tapAssistCd - realDt);
                if (_soulEmpowerTimer > 0f)
                {
                    _soulEmpowerTimer = Math.Max(0f, _soulEmpowerTimer - dt);
                    if (_soulEmpowerTimer <= 0f) ActiveSoulSkillMult = 0;
                }

                // 霸体流派（Spec 2）：每 4.5s 自动凝聚 16% 最大生命玄甲护体
                if (ActiveSpecIndex == 2 && (Phase == BattlePhase.Fighting || Phase == BattlePhase.BossFight))
                {
                    BulwarkShieldCooldown -= dt;
                    if (BulwarkShieldCooldown <= 0f)
                    {
                        BulwarkShieldCooldown = 4.5f;
                        int cap = Math.Max(50, (int)Math.Round(Stats.MaxHp * 0.55f));
                        int add = Math.Max(30, (int)Math.Round(Stats.MaxHp * 0.16f));
                        HeroShield = Math.Min(cap, HeroShield + add);
                        HeroShieldTimer = Math.Max(HeroShieldTimer, 5.5f);
                        Emit(new BattleEvent { Type = BattleEventType.HeroBuffed, IntParam = 0, FloatParam = HeroShield });
                    }
                }

                // 地面掉落装备自动拾取流转（掉落/弹窗冷却按真实秒 realDt 计时，避免开启 2× 战斗倍速时把弹窗频率加倍！）
                TickGroundLoots(dt, realDt);

                if (Phase == BattlePhase.Defeated)
                {
                    ScrollSpeed = 0f;
                    _pendingStrikes.Clear();
                    _pendingEnemyStrikes.Clear();
                    _whirlwindTicksLeft = 0;
                    _swordRainWavesLeft = 0;
                    if (Mode != BattleMode.MainCampaign)
                    {
                        FinishDungeon(false);
                        return;
                    }
                    _phaseTimer -= dt;
                    if (_phaseTimer <= 0f)
                    {
                        HeroHp = Stats.MaxHp;
                        HeroShield = 0;
                        HeroRage = 40f;
                        Enemies.Clear();
                        Phase = BattlePhase.Running;
                        Emit(new BattleEvent { Type = BattleEventType.HeroRevived });
                        StartNextWave();
                    }
                    return;
                }

                if (Phase == BattlePhase.StageClear)
                {
                    ScrollSpeed = 1.55f;
                    _pendingStrikes.Clear();
                    _pendingSkillWaves.Clear();
                    _pendingEnemyStrikes.Clear();
                    _phaseTimer -= dt;
                    if (_phaseTimer <= 0f)
                    {
                        StageIndex++;
                        WaveInStage = 0;
                        Emit(new BattleEvent { Type = BattleEventType.StageAdvanced, IntParam = StageIndex });
                        StartNextWave();
                    }
                    return;
                }

                if (Phase == BattlePhase.DungeonIntro)
                {
                    DungeonIntroTimer = Math.Max(0f, DungeonIntroTimer - dt);
                    ScrollSpeed = DungeonIntroTimer > 0.55f ? 1.85f : 0f;
                    if (DungeonIntroTimer <= 0f)
                    {
                        Phase = BattlePhase.Fighting;
                        ScrollSpeed = 0f;
                    }
                    return;
                }

                if (Phase == BattlePhase.DungeonResult)
                {
                    ScrollSpeed = 0f;
                    _pendingStrikes.Clear();
                    _pendingSkillWaves.Clear();
                    _pendingEnemyStrikes.Clear();
                    _whirlwindTicksLeft = 0;
                    _swordRainWavesLeft = 0;
                    if (DungeonResultAnimTimer > 0f)
                        DungeonResultAnimTimer = Math.Max(0f, DungeonResultAnimTimer - dt);
                    else if (!HoldDungeonResultForUi)
                        ReturnFromDungeonResult();
                    return;
                }

                if (Phase == BattlePhase.BossIntro)
                {
                    ScrollSpeed = 0f;
                    _phaseTimer -= dt;
                    if (_phaseTimer <= 0f)
                        Phase = BattlePhase.BossFight;
                    return;
                }

                // 推进精准命中帧（前摇结束、刀锋触敌瞬间结算伤害与刀光！）
                TickPendingStrikes(dt);
                TickPendingSkillWaves(dt);
                TickPendingEnemyStrikes(dt);

                // 旋风斩多段持续判定（使用施放时锁定的倍率与符文，支持任意槽位装配与实机试招！）
                if (_whirlwindTicksLeft > 0)
                {
                    _whirlwindTickTimer -= dt;
                    if (_whirlwindTickTimer <= 0f)
                    {
                        _whirlwindTicksLeft--;
                        _whirlwindTickTimer = 0.16f;
                        Emit(new BattleEvent { Type = BattleEventType.HeroStrikeImpact, IntParam = 11, TargetId = _whirlwindRuneIndex });
                        DealAoeDamage(_whirlwindDamageMult, 2.25f, 0.22f, isSkill: true, lifestealScale: _whirlwindBloodRune ? 2.0f : 1.0f, isWhirlwindTick: true);
                    }
                }

                // 万剑归宗多波剑雨判定（使用施放时锁定的倍率与符文，支持任意槽位装配与实机试招！）
                if (_swordRainWavesLeft > 0)
                {
                    _swordRainTimer -= dt;
                    if (_swordRainTimer <= 0f)
                    {
                        _swordRainWavesLeft--;
                        _swordRainTimer = 0.28f;
                        Emit(new BattleEvent { Type = BattleEventType.SwordRainStrike, IntParam = _swordRainWavesLeft, TargetId = _swordRainRuneIndex });
                        _pendingStrikes.Add(new PendingStrike
                        {
                            Delay = 0.22f,
                            DamageMult = _swordRainDamageMult,
                            Reach = _swordRainWavesLeft == 0 ? 4.55f : 4.05f,
                            Knockback = 0.20f,
                            StrikeKind = 14,
                            Heavy = _swordRainWavesLeft == 0,
                            BonusBossDamage = _swordRainSingleBurst,
                            IsSkill = true,
                            SuppressImpactEvent = true
                        });
                    }
                }

                if (_skillLockTimer > 0f)
                    _skillLockTimer = Math.Max(0f, _skillLockTimer - dt);
                if (_autoSkillGcd > 0f)
                    _autoSkillGcd = Math.Max(0f, _autoSkillGcd - dt);

                if (Phase == BattlePhase.Running)
                {
                    ScrollSpeed = 2.65f;
                    RunProgressTimer -= dt;
                    MoveEnemies(dt, 1.35f);
                    TickRangedOpeningVolleys(dt);
                    if (RunProgressTimer <= 0f || HasEnemyInRange(MeleeReach + 0.15f))
                    {
                        Phase = BattlePhase.Fighting;
                        ScrollSpeed = 0f;
                    }
                    return;
                }

                // Fighting 或 BossFight（含秘境倒计时与实时进度更新）
                ScrollSpeed = 0f;
                if (Mode != BattleMode.MainCampaign)
                {
                    DungeonElapsedSec += dt;
                    DungeonTimerLeft = Math.Max(0f, DungeonTimerLeft - dt);
                    UpdateDungeonLiveProgress();
                    if (DungeonTimerLeft <= 0f)
                    {
                        // 仅仙盟魔尊为 30s 累计打伤害分红；红晶矿渊/妖王悬赏/无尽剑塔/演武剑台均须限时击破目标判胜！
                        FinishDungeon(Mode == BattleMode.DungeonGuildBoss);
                        return;
                    }
                }
                else if (Phase == BattlePhase.BossFight)
                {
                    BossTimerLeft -= dt;
                    if (BossTimerLeft <= 0f)
                    {
                        HeroHp = Stats.MaxHp;
                        Enemies.Clear();
                        _pendingStrikes.Clear();
                        WaveInStage = WavesPerStage;
                        Phase = BattlePhase.Running;
                        StartNextWave();
                        return;
                    }
                }

                MoveEnemies(dt, 1.0f);
                TickSpirits(dt);
                TickHeroCombat(dt);
                TickEnemyCombat(dt);

                // 检查清波
                bool anyAlive = false;
                for (int i = 0; i < Enemies.Count; i++)
                    if (!Enemies[i].Dead) { anyAlive = true; break; }

                if (!anyAlive)
                {
                    _pendingStrikes.Clear();
                    _pendingSkillWaves.Clear();
                    _pendingEnemyStrikes.Clear();
                    _whirlwindTicksLeft = 0;
                    _swordRainWavesLeft = 0;

                    if (Mode != BattleMode.MainCampaign)
                    {
                        if (DungeonSubWave < DungeonSubWaveTotal && AdvanceDungeonNextSubWave())
                            return;
                        FinishDungeon(true);
                        return;
                    }

                    if (Phase == BattlePhase.BossFight)
                    {
                        Phase = BattlePhase.StageClear;
                        _phaseTimer = 2.0f;
                    }
                    else
                    {
                        if (WaveInStage < WavesPerStage) WaveInStage++;
                        bool bossAllowed = CanChallengeBossHook == null || CanChallengeBossHook();
                        if (BossReady && AutoChallengeBoss && bossAllowed)
                            TriggerBossFight();
                        else
                            StartNextWave();
                    }
                }
            }
            finally
            {
                _inTick = false;
            }
        }

        void TickPendingStrikes(float dt)
        {
            for (int i = _pendingStrikes.Count - 1; i >= 0; i--)
            {
                var s = _pendingStrikes[i];
                s.Delay -= dt;
                if (s.Delay <= 0f)
                {
                    _pendingStrikes.RemoveAt(i);
                    if (!s.SuppressImpactEvent)
                    {
                        Emit(new BattleEvent
                        {
                            Type = BattleEventType.HeroStrikeImpact,
                            IntParam = s.StrikeKind,
                            BoolParam = s.Heavy
                        });
                    }
                    DealAoeDamage(s.DamageMult, s.Reach, s.Knockback,
                        isSkill: s.IsSkill,
                        applyVulnerable: s.ApplyVulnerable,
                        stunSec: s.StunSeconds,
                        bonusBossDmg: s.BonusBossDamage,
                        maxTargets: s.MaxTargets > 0 ? s.MaxTargets : 99,
                        minReach: s.MinReach,
                        specificTargetId: s.SpecificTargetId);
                    if (!s.IsSkill) AddSwordIntent(s.Heavy ? 6.5f : 4.5f);
                    if (s.RageGain > 0f) AddRage(s.RageGain);
                }
                else
                {
                    _pendingStrikes[i] = s;
                }
            }
        }

        void TickPendingSkillWaves(float dt)
        {
            for (int i = _pendingSkillWaves.Count - 1; i >= 0; i--)
            {
                var w = _pendingSkillWaves[i];
                w.Delay -= dt;
                if (w.Delay > 0f)
                {
                    _pendingSkillWaves[i] = w;
                    continue;
                }
                _pendingSkillWaves.RemoveAt(i);

                float fxX = HeroX + 1.85f;
                for (int k = 0; k < Enemies.Count; k++)
                {
                    if (!Enemies[k].Dead && Enemies[k].X <= MaxVisibleCombatX + 0.6f)
                    {
                        fxX = Enemies[k].X;
                        break;
                    }
                }
                Emit(new BattleEvent
                {
                    Type = BattleEventType.HeroSkillWave,
                    TargetId = w.RuneIndex,
                    IntParam = w.SkillBookId,
                    IntParam2 = w.WaveIndex,
                    FloatParam = fxX,
                    BoolParam = w.Heavy
                });

                long totalDealt = 0;
                bool anyKillOrBreak = false;
                if (w.DamageMult > 0f)
                {
                    float skillFactor = 1f + Stats.SkillDamageBonus;
                    float missingHpRatio = Stats.MaxHp > 0 ? Math.Clamp(1f - (float)HeroHp / Stats.MaxHp, 0f, 0.85f) : 0f;
                    float bulwarkDmgBoost = ActiveSpecIndex == 2 ? (1f + missingHpRatio * 0.55f) : 1f;
                    float shieldShred = w.ShieldShredMult > 0f ? w.ShieldShredMult : 1.75f;

                    for (int k = 0; k < Enemies.Count; k++)
                    {
                        var e = Enemies[k];
                        if (e.Dead || e.X > MaxVisibleCombatX + 0.8f) continue;
                        if (e.X - HeroX > w.Reach) continue;

                        if (w.DirectBossShieldStripPct > 0f && e.Shield > 0 && e.ShieldMax > 0)
                        {
                            long strip = Math.Max(1L, (long)Math.Round(e.ShieldMax * w.DirectBossShieldStripPct));
                            e.Shield = Math.Max(0L, e.Shield - strip);
                            if (e.Shield <= 0)
                            {
                                anyKillOrBreak = true;
                                e.IsTelegraphing = false;
                                e.BossSkillInterruptible = false;
                                e.ActiveBossSkill = BossSkillKind.None;
                                e.StunTimer = Math.Max(e.StunTimer, 1.4f);
                                e.ShieldBreakWeakTimer = Math.Max(e.ShieldBreakWeakTimer, 3.6f);
                                LastBossShieldBreaks++;
                                Emit(new BattleEvent { Type = BattleEventType.BossMechanicState, TargetId = e.Id, IntParam = 1, FloatParam = e.ShieldBreakWeakTimer });
                            }
                        }

                        float effCritRate = Math.Min(1.0f, Stats.CritRate + (ActiveSpecIndex == 0 ? 0.14f : 0f) + w.ExtraCritRate);
                        bool isCrit = _rng.NextDouble() < effCritRate;
                        float variance = 0.93f + (float)_rng.NextDouble() * 0.14f;
                        float bossFactor = (e.IsBoss || e.IsElite) ? (1f + Stats.BossDamageBonus + w.BossBonusDmgPct) : 1f;
                        float vulnFactor = e.VulnerableTimer > 0f ? 1.25f : 1f;
                        float critMult = isCrit ? (Stats.CritMult + w.ExtraCritDmgBonus) : 1f;
                        double raw = (double)Stats.Attack * w.DamageMult * skillFactor * bossFactor * vulnFactor * bulwarkDmgBoost * variance * critMult;
                        int dmg = ApplyDamageToEnemy(e, (int)Math.Clamp(Math.Round(raw), 1.0, int.MaxValue / 2.0), isCrit, isTrueDot: w.IgnoreIronArmor, shieldShredMult: shieldShred, emitDamageEvent: true);
                        totalDealt += dmg;
                        if (e.Dead) anyKillOrBreak = true;

                        if (!e.Dead)
                        {
                            if (w.ApplyVulnerable) e.VulnerableTimer = Math.Max(e.VulnerableTimer, 5.0f);
                            if (w.BurnStacksToAdd > 0)
                            {
                                e.BurnStacks = Math.Min(8, e.BurnStacks + w.BurnStacksToAdd);
                                e.BurnTimer = Math.Max(e.BurnTimer, 5.5f);
                                if (e.BurnTickTimer <= 0f) e.BurnTickTimer = 0.55f;
                            }
                            if (w.StunSeconds > 0f && !e.IsDummy)
                            {
                                e.StunTimer = Math.Max(e.StunTimer, e.IsBoss ? w.StunSeconds * 0.55f : w.StunSeconds);
                                if (e.IsBoss && e.IsTelegraphing && e.BossSkillInterruptible)
                                {
                                    var brokenSkill = e.ActiveBossSkill;
                                    e.IsTelegraphing = false;
                                    e.BossSkillInterruptible = false;
                                    e.ActiveBossSkill = BossSkillKind.None;
                                    e.SpecialTelegraphTimer = 0f;
                                    e.SpecialCooldown = Math.Max(e.SpecialCooldown, 5.8f);
                                    e.VulnerableTimer = Math.Max(e.VulnerableTimer, 4.0f);
                                    e.ShieldBreakWeakTimer = Math.Max(e.ShieldBreakWeakTimer, 2.4f);
                                    anyKillOrBreak = true;
                                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)brokenSkill, BoolParam = true });
                                }
                            }
                            if (!e.IsBoss && !e.IsDummy && e.MoveSpeed > 0.01f && w.Knockback > 0f)
                                e.X = Math.Min(MaxKnockbackX, e.X + w.Knockback * (e.IsElite ? 0.30f : 0.72f));
                        }
                    }
                }

                if (w.LifestealBonusPct > 0f && totalDealt > 0)
                {
                    int healAmt = Math.Max(1, (int)Math.Round(totalDealt * w.LifestealBonusPct));
                    int before = HeroHp;
                    int after = Math.Min(Stats.MaxHp, HeroHp + healAmt);
                    HeroHp = after;
                    int overflow = Math.Max(0, (before + healAmt) - Stats.MaxHp);
                    if (after > before)
                        Emit(new BattleEvent { Type = BattleEventType.HeroHeal, IntParam = after - before });
                    if (w.OverflowHealToShield && overflow > 0)
                    {
                        HeroShield = Math.Min(Stats.MaxHp, HeroShield + overflow);
                        HeroShieldTimer = Math.Max(HeroShieldTimer, 5.5f);
                    }
                }
                if (w.HealMaxHpPct > 0f)
                {
                    int heal = Math.Max(20, (int)Math.Round(Stats.MaxHp * w.HealMaxHpPct));
                    int before = HeroHp;
                    HeroHp = Math.Min(Stats.MaxHp, HeroHp + heal);
                    if (HeroHp > before)
                        Emit(new BattleEvent { Type = BattleEventType.HeroHeal, IntParam = HeroHp - before });
                }
                if (w.ShieldMaxHpPct > 0f)
                {
                    int addSh = Math.Max(25, (int)Math.Round(Stats.MaxHp * w.ShieldMaxHpPct));
                    HeroShield = Math.Min(Stats.MaxHp, HeroShield + addSh);
                    HeroShieldTimer = Math.Max(HeroShieldTimer, 5.5f);
                }
                if (w.RageGain > 0f) AddRage(w.RageGain);
                if (w.SwordIntentGain > 0f) AddSwordIntent(w.SwordIntentGain);
                if (w.RefundCdOnKillOrBreak && anyKillOrBreak && w.SourceSlotIdx >= 0 && w.SourceSlotIdx < Skills.Count)
                {
                    Skills[w.SourceSlotIdx].CooldownLeft *= 0.60f;
                }
            }
        }

        void TickSpirits(float dt)
        {
            if (Enemies.Count == 0) return;
            for (int s = 0; s < 2; s++)
            {
                int spId = _equippedSpiritIds[s];
                if (spId < 0 || spId >= SkillAndTalentConfig.Spirits.Length) continue;
                _spiritCooldowns[s] -= dt;
                if (_spiritCooldowns[s] > 0f) continue;

                var def = SkillAndTalentConfig.Spirits[spId];
                int star = _equippedSpiritStars[s];
                _spiritCooldowns[s] = Math.Max(2.2f, def.Cooldown - (star - 1) * 0.2f);
                float powerMult = 1f + (star - 1) * 0.35f;

                if (def.Role == SpiritRole.Burst)
                {
                    // 仅对已在屏幕内可见的前方敌群生效（<= MaxVisibleCombatX），杜绝剑灵隔屏秒杀尚未露面的怪物！
                    EnemyUnit frontTarget = null;
                    for (int k = 0; k < Enemies.Count; k++)
                    {
                        var cand = Enemies[k];
                        if (!cand.Dead && cand.X <= MaxVisibleCombatX && cand.X - HeroX <= 4.35f)
                        {
                            if (frontTarget == null || cand.X < frontTarget.X) frontTarget = cand;
                        }
                    }
                    if (frontTarget == null)
                    {
                        _spiritCooldowns[s] = 0.45f;
                        continue;
                    }
                    float dmgMult = 1.25f * powerMult;
                    Emit(new BattleEvent { Type = BattleEventType.SpiritAssist, TargetId = frontTarget.Id, IntParam = spId, BoolParam = true, FloatParam = s });
                    // 延迟 0.20s 对齐剑灵光弹真实飞行触达目标瞬间，且精确锁定该目标 ID，杜绝光弹还没飞到就让远处走着的怪莫名消失！
                    _pendingStrikes.Add(new PendingStrike
                    {
                        Delay = 0.20f,
                        DamageMult = dmgMult,
                        Reach = 4.35f,
                        Knockback = 0.16f,
                        StrikeKind = 15,
                        IsSkill = true,
                        SpecificTargetId = frontTarget.Id,
                        MaxTargets = 1,
                        SuppressImpactEvent = true
                    });
                }
                else if (def.Role == SpiritRole.Heal)
                {
                    int heal = Math.Max(20, (int)Math.Round(Stats.MaxHp * 0.11f * powerMult));
                    int before = HeroHp;
                    HeroHp = Math.Min(Stats.MaxHp, HeroHp + heal);
                    Emit(new BattleEvent { Type = BattleEventType.SpiritAssist, IntParam = spId, BoolParam = false, FloatParam = s });
                    if (HeroHp > before)
                        Emit(new BattleEvent { Type = BattleEventType.HeroHeal, IntParam = HeroHp - before });
                }
                else
                {
                    int shieldAdd = Math.Max(30, (int)Math.Round(Stats.MaxHp * 0.15f * powerMult));
                    HeroShield = Math.Min(Stats.MaxHp, HeroShield + shieldAdd);
                    HeroShieldTimer = Math.Max(HeroShieldTimer, 5.0f);
                    Emit(new BattleEvent { Type = BattleEventType.SpiritAssist, IntParam = spId, BoolParam = false, FloatParam = s });
                }
            }

            // 微创新 #3：【双灵合击羁绊】主战与助战凑齐搭档时，每 13.5 秒自动发动双色元素全屏合击绝技！
            var activeBond = GameSession.FindActiveSpiritBond(_equippedSpiritIds[0], _equippedSpiritIds[1]);
            if (activeBond != null)
            {
                _spiritBondComboCd -= dt;
                if (_spiritBondComboCd <= 0f)
                {
                    if (!HasEnemyInRange(6.2f))
                    {
                        _spiritBondComboCd = 0.6f;
                    }
                    else
                    {
                        _spiritBondComboCd = 13.5f;
                        TotalSpiritBondCombos++;
                        float avgStarMult = 1f + ((_equippedSpiritStars[0] + _equippedSpiritStars[1]) * 0.5f - 1f) * 0.28f;
                        bool shieldChunked = false;
                        long comboTotalDmg = 0;
                        for (int k = 0; k < Enemies.Count; k++)
                        {
                            var e = Enemies[k];
                            if (e.Dead || e.X > MaxVisibleCombatX + 0.8f) continue;
                            if (activeBond.ComboBossShieldChunkPct > 0f && e.Shield > 0 && e.ShieldMax > 0)
                            {
                                long strip = Math.Max(1L, (long)Math.Round(e.ShieldMax * activeBond.ComboBossShieldChunkPct));
                                e.Shield = Math.Max(0L, e.Shield - strip);
                                shieldChunked = true;
                            }
                            float bossFactor = (e.IsBoss || e.IsElite) ? (1f + Stats.BossDamageBonus) : 1f;
                            double raw = (double)Stats.Attack * activeBond.ComboDamageMult * avgStarMult * (1f + Stats.SkillDamageBonus) * bossFactor;
                            int dmg = ApplyDamageToEnemy(e, (int)Math.Clamp(Math.Round(raw), 1.0, int.MaxValue / 2.0), isCrit: true, isTrueDot: false, shieldShredMult: 1.8f, emitDamageEvent: true);
                            comboTotalDmg += dmg;
                            if (!e.Dead && activeBond.ComboVulnerable)
                                e.VulnerableTimer = Math.Max(e.VulnerableTimer, 3.5f);
                        }
                        if (activeBond.ComboShieldPct > 0f)
                        {
                            int addSh = Math.Max(30, (int)Math.Round(Stats.MaxHp * activeBond.ComboShieldPct * avgStarMult));
                            HeroShield = Math.Min(Stats.MaxHp, HeroShield + addSh);
                            HeroShieldTimer = Math.Max(HeroShieldTimer, 5.5f);
                        }
                        if (activeBond.ComboHealPct > 0f && HeroHp < Stats.MaxHp)
                        {
                            int heal = Math.Max(25, (int)Math.Round(Stats.MaxHp * activeBond.ComboHealPct * avgStarMult));
                            int before = HeroHp;
                            HeroHp = Math.Min(Stats.MaxHp, HeroHp + heal);
                            if (HeroHp > before)
                                Emit(new BattleEvent { Type = BattleEventType.HeroHeal, IntParam = HeroHp - before });
                        }
                        Emit(new BattleEvent
                        {
                            Type = BattleEventType.SpiritBondCombo,
                            IntParam = activeBond.Id,
                            IntParam2 = (int)Math.Min(int.MaxValue, comboTotalDmg),
                            BoolParam = shieldChunked
                        });
                    }
                }
            }
        }

        // 演武场真 1v1 擂台对决上下文（支持云端真人异步镜像与宗师幻影）
        public bool ArenaDuelActive { get; private set; }
        public string ArenaDuelRivalName { get; private set; } = "";
        public int ArenaDuelRivalPower { get; private set; }
        public int ArenaDuelRivalSpec { get; private set; }
        public bool ArenaDuelIsRealPlayer { get; private set; }

        bool _pendingCustomArenaDuel;
        string _pendingArenaName = "";
        int _pendingArenaPower;
        int _pendingArenaSpec;
        bool _pendingArenaRealPlayer;

        public bool EnterArenaDuel(string rivalName, int rivalPower, int rivalSpecIndex, bool isRealPlayer, int displayTier = 1)
        {
            _pendingCustomArenaDuel = true;
            _pendingArenaName = string.IsNullOrEmpty(rivalName) ? "玄影剑宗" : rivalName;
            _pendingArenaPower = Math.Max(800, rivalPower);
            _pendingArenaSpec = Math.Clamp(rivalSpecIndex, 0, 2);
            _pendingArenaRealPlayer = isRealPlayer;
            bool ok = EnterDungeon(BattleMode.DungeonArena, Math.Max(1, displayTier));
            _pendingCustomArenaDuel = false;
            return ok;
        }

        public bool EnterDungeon(BattleMode mode, int towerFloor = 1)
        {
            if (mode == BattleMode.MainCampaign) return false;
            if (Mode == BattleMode.MainCampaign)
            {
                _savedCampaignStage = StageIndex;
                _savedCampaignWave = WaveInStage;
            }

            Mode = mode;
            IsPaused = false; // 进本立即开打，彻底杜绝暂停态进本卡死不动！
            DungeonFloor = Math.Max(1, towerFloor);
            DungeonDamageDealt = 0;
            DungeonElapsedSec = 0f;
            DungeonMilestonesCleared = 0;
            DungeonSubWave = 1;
            DungeonSubWaveTotal = 1;
            DungeonProgress01 = 0f;
            DungeonLastVictory = false;
            DungeonLastMode = mode;
            DungeonResultAnimTimer = 0f;
            _dungeonWaveInitialCount = 1;

            Enemies.Clear();
            GroundLoots.Clear();
            _pendingStrikes.Clear();
            _pendingEnemyStrikes.Clear();
            _whirlwindTicksLeft = 0;
            _swordRainWavesLeft = 0;
            HeroHp = Stats.MaxHp;
            HeroShield = 0;
            HeroRage = Math.Max(HeroRage, 65f);

            // 业界顶配 1.15s 秘境入场开场仪式（0 帧满屏切入专属实景 + 霸气标题横幅 + 角色跑入落位，绝不 0.1s 秒杀闪退！）
            Phase = BattlePhase.DungeonIntro;
            DungeonIntroTimer = 1.15f;
            ScrollSpeed = 1.85f;

            float scale = SimBalance.StageMobScale(StageIndex);
            int tier = Math.Max(1, DungeonFloor);

            if (mode == BattleMode.DungeonDustMine)
            {
                // ① 赤晶矿渊：地底赤晶矿脉「4 阶护晶裂变 · 每破 25% 爆红晶喷泉」
                DungeonTimeLimit = 25f;
                DungeonTimerLeft = 25f;
                DungeonSubWave = 1;
                DungeonSubWaveTotal = 4;
                DungeonActiveAffix = "四阶裂变 · 每破25%爆红晶喷泉";
                long veinHp = (long)Math.Clamp(Math.Round(6000.0 * Math.Pow(1.62, Math.Min(tier - 1, 35))), 5500.0, 8e12);
                var vein = new EnemyUnit
                {
                    Id = _nextId++,
                    Type = EnemyArchetype.Goblin,
                    Role = EnemyRole.Tank,
                    Name = $"赤晶巨矿脉 · 第{tier}层",
                    ArtKey = "Enemies/dg_crystal_vein",
                    VisualScale = 1.56f,
                    IsElite = true,
                    IsBoss = false,
                    IsDummy = false,
                    CrystalStageGatesLeft = 3, // 75% / 50% / 25% 三道护晶爆发阀 + 0% 终极爆矿 = 4 阶红晶喷泉！
                    MaxHp = veinHp,
                    Hp = veinHp,
                    Attack = 0,
                    MoveSpeed = 0f,
                    AttackRange = 9f,
                    AttackInterval = 99f,
                    AttackTimer = 99f,
                    X = HeroX + 1.82f
                };
                Enemies.Add(vein);
            }
            else if (mode == BattleMode.DungeonBossBounty)
            {
                // ② 妖王悬赏（暗能裂隙二段战）：先清 4 只精锐妖潮充能 0%→100%，满能瞬间悬赏大妖王雷鸣降临！
                DungeonTimeLimit = 45f;
                DungeonTimerLeft = 45f;
                DungeonSubWave = 1;
                DungeonSubWaveTotal = 2;
                int chIdx = (tier - 1) % EnemyCatalog.TotalChapters;
                var ch = EnemyCatalog.Chapters[chIdx];
                string bossTitle = EnemyCatalog.Get(ch.BossType).Name;
                DungeonActiveAffix = $"先清妖潮充能 · {bossTitle}降临";

                float mobHpScale = (float)Math.Clamp(Math.Pow(1.52, Math.Min(tier - 1, 32)), 1.0, 1e8);
                float mobAtkScale = (float)Math.Clamp(Math.Pow(1.30, Math.Min(tier - 1, 32)), 1.0, 1e6);
                var f = CreateEnemy(ch.FrontPool[_rng.Next(ch.FrontPool.Length)], mobHpScale * 1.1f, HeroX + 2.15f, mobAtkScale * 0.72f);
                var m = CreateEnemy(ch.MidPool[_rng.Next(ch.MidPool.Length)], mobHpScale * 1.2f, HeroX + 2.85f, mobAtkScale * 0.75f);
                var el = CreateEnemy(ch.ElitePool[_rng.Next(ch.ElitePool.Length)], mobHpScale * 1.6f, HeroX + 3.45f, mobAtkScale * 0.85f);
                el.Name = $"悬赏妖卫 · 难度{tier}";
                var b = CreateEnemy(ch.BackPool[_rng.Next(ch.BackPool.Length)], mobHpScale * 1.05f, HeroX + 4.35f, mobAtkScale * 0.72f);
                Enemies.Add(f);
                Enemies.Add(m);
                Enemies.Add(el);
                Enemies.Add(b);
                _dungeonWaveInitialCount = Enemies.Count;
            }
            else if (mode == BattleMode.DungeonEndlessTower)
            {
                // ③ 无尽剑塔：常规层双波连战（云端剑塔专属实景）；每 5 层直面章节大妖首领镇守（10 管血条 + 章节妖域）！
                DungeonTimeLimit = 45f;
                DungeonTimerLeft = 45f;
                bool isBossFloor = tier % 5 == 0;
                DungeonSubWave = 1;
                DungeonSubWaveTotal = isBossFloor ? 1 : 2;
                DungeonActiveAffix = isBossFloor ? "五层大妖 · 破招试炼" : "双波连战 · 逐层登顶";

                float tScale = 0.85f * (float)Math.Pow(1.24, Math.Min(Math.Max(0, tier - 1), 40));
                float aScale = 0.75f * (float)Math.Pow(1.18, Math.Min(Math.Max(0, tier - 1), 40));
                var ch = EnemyCatalog.Chapters[(tier - 1) % EnemyCatalog.TotalChapters];
                if (isBossFloor)
                {
                    var boss = CreateEnemy(ch.BossType, tScale * 0.22f, HeroX + 3.05f, aScale * 0.65f,
                        EnemyCatalog.RollAffixes(StageIndex + tier, true, EnemyCatalog.Get(ch.BossType).Projectile != EnemyProjectileKind.None, _rng),
                        ch.BossMechanic);
                    boss.Name = $"剑塔首领·{EnemyCatalog.Get(ch.BossType).Name}";
                    boss.MaxHp = Math.Max(4500L, (long)Math.Round(boss.MaxHp * 1.25));
                    boss.Hp = boss.MaxHp;
                    Enemies.Add(boss);
                    Enemies.Add(CreateEnemy(ch.BackPool[_rng.Next(ch.BackPool.Length)], tScale * 0.85f, HeroX + 4.35f, aScale * 0.65f));
                    Emit(new BattleEvent
                    {
                        Type = BattleEventType.BossArenaEnter,
                        TargetId = boss.Id,
                        IntParam = ch.Index,
                        IntParam2 = (int)ch.BossType,
                        BoolParam = true
                    });
                }
                else
                {
                    Enemies.Add(CreateEnemy(ch.FrontPool[_rng.Next(ch.FrontPool.Length)], tScale, HeroX + 2.10f, aScale));
                    Enemies.Add(CreateEnemy(ch.MidPool[_rng.Next(ch.MidPool.Length)], tScale * 1.08f, HeroX + 2.85f, aScale));
                    Enemies.Add(CreateEnemy(ch.BackPool[_rng.Next(ch.BackPool.Length)], tScale * 0.95f, HeroX + 4.15f, aScale));
                }
                _dungeonWaveInitialCount = Enemies.Count;
            }
            else if (mode == BattleMode.DungeonArena)
            {
                // ④ 演武场真 1v1 山巅擂台实机对决（支持云端真人异步镜像与诚实标注的宗师幻影，10 管血条 + 半血剑意金盾！）
                DungeonTimeLimit = 35f;
                DungeonTimerLeft = 35f;
                DungeonSubWave = 1;
                DungeonSubWaveTotal = 1;

                if (_pendingCustomArenaDuel)
                {
                    ArenaDuelActive = true;
                    ArenaDuelRivalName = _pendingArenaName;
                    ArenaDuelRivalPower = _pendingArenaPower;
                    ArenaDuelRivalSpec = _pendingArenaSpec;
                    ArenaDuelIsRealPlayer = _pendingArenaRealPlayer;

                    string specLbl = _pendingArenaSpec == 0 ? "狂刃" : (_pendingArenaSpec == 1 ? "墨风" : "霸体");
                    string tagLbl = _pendingArenaRealPlayer ? "云端真人镜像" : "宗师幻影试炼";
                    DungeonActiveAffix = $"1v1 {tagLbl} · {specLbl}流派 · 半血剑盾";

                    BossMechanicKind duelMech = _pendingArenaSpec switch
                    {
                        0 => BossMechanicKind.FrenzyAssault,
                        1 => BossMechanicKind.IronArmor,
                        _ => BossMechanicKind.MoltenShield
                    };

                    double myPwr = Math.Max(100.0, Stats.TotalPower);
                    double ratio = Math.Clamp(_pendingArenaPower / myPwr, 0.25, 8.0);
                    double heroCrit = 1.0 + Stats.CritRate * Math.Max(0.0, Stats.CritMult - 1.0);
                    double heroDps = Math.Max(120.0, Stats.Attack * Stats.AttackSpeed * heroCrit * (1.85 + 0.55 * Stats.SkillDamageBonus));
                    long rivalHp = (long)Math.Clamp(Math.Round(heroDps * 13.5 * Math.Pow(ratio, 0.94)), 3600.0, 8e12);
                    int rivalAtk = (int)Math.Clamp(Math.Round((Stats.MaxHp * 0.085 + Stats.Defense * 0.50) * Math.Pow(ratio, 0.88)), 16.0, 8_000_000.0);

                    var rival = new EnemyUnit
                    {
                        Id = _nextId++,
                        Type = EnemyArchetype.BossTreant,
                        Role = EnemyRole.BossMelee,
                        Projectile = EnemyProjectileKind.None,
                        BossMechanic = duelMech,
                        Name = _pendingArenaName,
                        ArtKey = "Enemies/dg_mirror_swordsman",
                        VisualScale = 1.32f,
                        IsElite = true,
                        IsBoss = true,
                        IsDummy = false,
                        CrystalStageGatesLeft = 1,
                        MaxHp = rivalHp,
                        Attack = rivalAtk,
                        MoveSpeed = 1.70f,
                        AttackRange = 1.85f,
                        AttackInterval = _pendingArenaSpec == 0 ? 1.25f : 1.45f,
                        AttackTimer = 0.95f,
                        SpecialCooldown = 4.8f,
                        X = HeroX + 2.65f
                    };
                    rival.Hp = rival.MaxHp;
                    Enemies.Add(rival);
                }
                else
                {
                    ArenaDuelActive = false;
                    ArenaDuelRivalName = $"玄影剑宗 · 第{tier}阶";
                    ArenaDuelRivalPower = 0;
                    ArenaDuelRivalSpec = 2;
                    ArenaDuelIsRealPlayer = false;
                    DungeonActiveAffix = "1v1 宗师镜像 · 半血剑意护体";
                    var rival = new EnemyUnit
                    {
                        Id = _nextId++,
                        Type = EnemyArchetype.BossTreant,
                        Role = EnemyRole.BossMelee,
                        Projectile = EnemyProjectileKind.None,
                        BossMechanic = BossMechanicKind.MoltenShield,
                        Name = $"玄影剑宗 · 第{tier}阶",
                        ArtKey = "Enemies/dg_mirror_swordsman",
                        VisualScale = 1.32f,
                        IsElite = true,
                        IsBoss = true,
                        IsDummy = false,
                        CrystalStageGatesLeft = 1, // 半血触发「剑意护体」金盾转阶段！
                        MaxHp = (long)Math.Clamp(Math.Round(7200.0 * Math.Pow(1.58, Math.Min(tier - 1, 35))), 6400.0, 8e12),
                        Attack = (int)Math.Clamp(Math.Round(46.0 * Math.Pow(1.34, Math.Min(tier - 1, 35))), 18.0, 8_000_000.0),
                        MoveSpeed = 1.65f,
                        AttackRange = 1.85f,
                        AttackInterval = 1.45f,
                        AttackTimer = 1.05f,
                        SpecialCooldown = 5.2f,
                        X = HeroX + 2.65f
                    };
                    rival.Hp = rival.MaxHp;
                    Enemies.Add(rival);
                }
            }
            else if (mode == BattleMode.DungeonGuildBoss)
            {
                DungeonTimeLimit = 30f;
                DungeonTimerLeft = 30f;
                DungeonSubWave = 1;
                DungeonSubWaveTotal = 1;
                DungeonActiveAffix = "限时30秒 · 累计伤害分红";
                var raidBoss = CreateEnemy(EnemyArchetype.BossInfernoLord, scale, HeroX + 2.95f, overrideMech: BossMechanicKind.InfernoPhase);
                raidBoss.Name = $"九幽焚天魔尊 (第{tier}阶)";
                raidBoss.MaxHp = int.MaxValue / 4;
                raidBoss.Hp = raidBoss.MaxHp;
                raidBoss.Attack = Math.Max(14, (int)Math.Round(Stats.MaxHp * 0.06f));
                raidBoss.SpecialCooldown = 3.2f;
                Enemies.Add(raidBoss);
                Emit(new BattleEvent
                {
                    Type = BattleEventType.BossArenaEnter,
                    TargetId = raidBoss.Id,
                    IntParam = 5,
                    IntParam2 = (int)EnemyArchetype.BossInfernoLord,
                    BoolParam = true
                });
            }

            Emit(new BattleEvent
            {
                Type = BattleEventType.DungeonIntroStarted,
                IntParam = (int)mode,
                IntParam2 = tier,
                FloatParam = DungeonIntroTimer
            });
            Emit(new BattleEvent
            {
                Type = BattleEventType.DungeonWavePhase,
                IntParam = DungeonSubWave,
                IntParam2 = DungeonSubWaveTotal,
                BoolParam = mode == BattleMode.DungeonArena || mode == BattleMode.DungeonGuildBoss
            });
            return true;
        }

        bool AdvanceDungeonNextSubWave()
        {
            int tier = Math.Max(1, DungeonFloor);
            if (Mode == BattleMode.DungeonBossBounty && DungeonSubWave == 1)
            {
                // 妖潮充能 100% 满！悬赏大妖王雷鸣降临！
                DungeonSubWave = 2;
                DungeonMilestonesCleared = 1;
                Enemies.Clear();
                int chIdx = (tier - 1) % EnemyCatalog.TotalChapters;
                var ch = EnemyCatalog.Chapters[chIdx];
                float scale = SimBalance.StageMobScale(StageIndex);
                var boss = CreateEnemy(ch.BossType, scale * 0.85f, HeroX + 3.05f, overrideMech: ch.BossMechanic);
                boss.Name = $"{EnemyCatalog.Get(ch.BossType).Name}·难{tier}";
                boss.MaxHp = (long)Math.Clamp(Math.Round(9600.0 * Math.Pow(1.64, Math.Min(tier - 1, 35))), 8800.0, 12e12);
                boss.Hp = boss.MaxHp;
                boss.Attack = (int)Math.Clamp(Math.Round(52.0 * Math.Pow(1.38, Math.Min(tier - 1, 35))), 20.0, 10_000_000.0);
                boss.Affixes = EnemyCatalog.RollAffixes(tier + 2, true, boss.Projectile != EnemyProjectileKind.None, _rng);
                Enemies.Add(boss);

                Emit(new BattleEvent { Type = BattleEventType.DungeonMilestone, IntParam = 100, IntParam2 = chIdx });
                Emit(new BattleEvent
                {
                    Type = BattleEventType.BossArenaEnter,
                    TargetId = boss.Id,
                    IntParam = chIdx,
                    IntParam2 = (int)ch.BossType,
                    BoolParam = true
                });
                Emit(new BattleEvent
                {
                    Type = BattleEventType.DungeonWavePhase,
                    IntParam = 2,
                    IntParam2 = 2,
                    BoolParam = true
                });
                // 0.65s 妖王威压登场定格，让玩家看清悬赏大妖降临！
                Phase = BattlePhase.DungeonIntro;
                DungeonIntroTimer = 0.65f;
                return true;
            }

            if (Mode == BattleMode.DungeonEndlessTower && DungeonSubWave == 1)
            {
                DungeonSubWave = 2;
                Enemies.Clear();
                float tScale = 0.92f * (float)Math.Pow(1.24, Math.Min(Math.Max(0, tier - 1), 40));
                float aScale = 0.80f * (float)Math.Pow(1.18, Math.Min(Math.Max(0, tier - 1), 40));
                var ch = EnemyCatalog.Chapters[(tier - 1) % EnemyCatalog.TotalChapters];
                bool isBossFloor = tier % 5 == 0;
                if (isBossFloor)
                {
                    var boss = CreateEnemy(ch.BossType, tScale * 0.22f, HeroX + 3.05f, aScale * 0.65f,
                        EnemyCatalog.RollAffixes(StageIndex + tier, true, EnemyCatalog.Get(ch.BossType).Projectile != EnemyProjectileKind.None, _rng),
                        ch.BossMechanic);
                    boss.Name = $"剑塔大妖·{EnemyCatalog.Get(ch.BossType).Name}";
                    boss.MaxHp = Math.Max(4500L, (long)Math.Round(boss.MaxHp * 1.25));
                    boss.Hp = boss.MaxHp;
                    Enemies.Add(boss);
                    Enemies.Add(CreateEnemy(ch.BackPool[_rng.Next(ch.BackPool.Length)], tScale * 0.85f, HeroX + 4.35f, aScale * 0.65f));
                    Emit(new BattleEvent
                    {
                        Type = BattleEventType.BossArenaEnter,
                        TargetId = boss.Id,
                        IntParam = ch.Index,
                        IntParam2 = (int)ch.BossType,
                        BoolParam = true
                    });
                }
                else
                {
                    var chief = CreateEnemy(ch.ElitePool[_rng.Next(ch.ElitePool.Length)], tScale * 1.45f, HeroX + 2.75f, aScale * 0.90f);
                    chief.Name = $"剑塔镇守 · 第{tier}层";
                    chief.IsElite = true;
                    Enemies.Add(chief);
                    Enemies.Add(CreateEnemy(ch.FrontPool[_rng.Next(ch.FrontPool.Length)], tScale * 1.05f, HeroX + 2.05f, aScale * 0.80f));
                    Enemies.Add(CreateEnemy(ch.BackPool[_rng.Next(ch.BackPool.Length)], tScale * 0.95f, HeroX + 4.10f, aScale * 0.78f));
                }
                _dungeonWaveInitialCount = Enemies.Count;
                Emit(new BattleEvent
                {
                    Type = BattleEventType.DungeonWavePhase,
                    IntParam = 2,
                    IntParam2 = 2,
                    BoolParam = isBossFloor
                });
                return true;
            }
            return false;
        }

        void UpdateDungeonLiveProgress()
        {
            if (Mode == BattleMode.DungeonDustMine)
            {
                if (Enemies.Count > 0 && Enemies[0].MaxHp > 0)
                    DungeonProgress01 = Math.Clamp(1f - (float)((double)Enemies[0].Hp / Enemies[0].MaxHp), 0f, 1f);
                else
                    DungeonProgress01 = 1f;
            }
            else if (Mode == BattleMode.DungeonBossBounty)
            {
                if (DungeonSubWave == 1)
                {
                    int alive = 0;
                    for (int i = 0; i < Enemies.Count; i++) if (!Enemies[i].Dead) alive++;
                    int total = Math.Max(1, _dungeonWaveInitialCount);
                    DungeonProgress01 = Math.Clamp((total - alive) / (float)total, 0f, 1f);
                }
                else if (Enemies.Count > 0 && Enemies[0].MaxHp > 0)
                {
                    DungeonProgress01 = Math.Clamp(1f - (float)((double)Enemies[0].Hp / Enemies[0].MaxHp), 0f, 1f);
                }
            }
            else if (Mode == BattleMode.DungeonEndlessTower)
            {
                int alive = 0;
                for (int i = 0; i < Enemies.Count; i++) if (!Enemies[i].Dead) alive++;
                int total = Math.Max(1, _dungeonWaveInitialCount);
                float wavePct = Math.Clamp((total - alive) / (float)total, 0f, 1f);
                DungeonProgress01 = Math.Clamp(((DungeonSubWave - 1) + wavePct) / Math.Max(1, DungeonSubWaveTotal), 0f, 1f);
            }
            else if (Mode == BattleMode.DungeonArena)
            {
                if (Enemies.Count > 0 && Enemies[0].MaxHp > 0)
                    DungeonProgress01 = Math.Clamp(1f - (float)((double)Enemies[0].Hp / Enemies[0].MaxHp), 0f, 1f);
            }
            else
            {
                DungeonProgress01 = Math.Clamp(1f - DungeonTimerLeft / Math.Max(1f, DungeonTimeLimit), 0f, 1f);
            }
        }

        public void ExitDungeonToCampaign()
        {
            if (Mode == BattleMode.MainCampaign) return;
            if (Phase != BattlePhase.DungeonResult)
                FinishDungeon(false);
            ReturnFromDungeonResult();
        }

        /// <summary>玩家在【秘境结算大弹窗】点击返回主线/返回秘境后，正式退回主线挂机战场。</summary>
        public void ReturnFromDungeonResult()
        {
            if (Mode == BattleMode.MainCampaign) return;
            Mode = BattleMode.MainCampaign;
            StageIndex = Math.Max(1, _savedCampaignStage);
            WaveInStage = Math.Clamp(_savedCampaignWave, 0, WavesPerStage);
            HeroHp = Stats.MaxHp;
            HeroShield = 0;
            Enemies.Clear();
            _pendingStrikes.Clear();
            _pendingSkillWaves.Clear();
            _pendingEnemyStrikes.Clear();
            _whirlwindTicksLeft = 0;
            _swordRainWavesLeft = 0;
            StartNextWave();
        }

        void FinishDungeon(bool victory)
        {
            var finishedMode = Mode;
            if (victory && finishedMode == BattleMode.DungeonDustMine)
                DungeonMilestonesCleared = 4;
            DungeonProgress01 = victory ? 1f : DungeonProgress01;
            DungeonLastVictory = victory;
            DungeonLastMode = finishedMode;
            Phase = BattlePhase.DungeonResult;
            DungeonResultAnimTimer = 0.65f;
            ScrollSpeed = 0f;
            _pendingStrikes.Clear();
            _pendingSkillWaves.Clear();
            _pendingEnemyStrikes.Clear();
            _whirlwindTicksLeft = 0;
            _swordRainWavesLeft = 0;
            if (victory) Enemies.Clear();

            Emit(new BattleEvent
            {
                Type = BattleEventType.DungeonFinished,
                IntParam = (int)finishedMode,
                IntParam2 = Math.Max(1, DungeonFloor),
                BoolParam = victory,
                FloatParam = Math.Min(float.MaxValue, DungeonDamageDealt)
            });
        }

        void StartNextWave()
        {
            Enemies.Clear();
            Phase = BattlePhase.Running;
            RunProgressTimer = 1.30f;
            ScrollSpeed = 2.65f;

            float stageScale = SimBalance.StageMobScale(StageIndex);
            float atkScale = SimBalance.StageEnemyAtkScale(StageIndex);
            EnemyCatalog.ResolveStageChapter(StageIndex, out int chIdx, out _, out _, out _);
            var ch = EnemyCatalog.Chapters[chIdx];
            int waveSeed = WaveInStage % 4;

            if (waveSeed == 3)
            {
                // 精英阵型：1 名词缀精英前排 + 1 名中距卫兵 + 1 名真远程后排（总计 3 只）
                var eliteType = ch.ElitePool[(StageIndex + WaveInStage) % ch.ElitePool.Length];
                var eliteDef = EnemyCatalog.Get(eliteType);
                var eliteAffix = EnemyCatalog.RollAffixes(StageIndex, isBoss: false, isRanged: eliteDef.Projectile != EnemyProjectileKind.None, _rng);
                Enemies.Add(CreateEnemy(eliteType, stageScale, SpawnX + 0.10f, atkScale, eliteAffix));

                var midType = ch.MidPool[(StageIndex + WaveInStage) % ch.MidPool.Length];
                Enemies.Add(CreateEnemy(midType, stageScale, SpawnX + 1.25f, atkScale));

                var backType = ch.BackPool[(StageIndex + WaveInStage) % ch.BackPool.Length];
                Enemies.Add(CreateEnemy(backType, stageScale, SpawnX + 2.55f, atkScale));
            }
            else
            {
                // 标准立体阵型（总计 4 只）：前排冲锋(2) + 中距长柄/喷毒(1) + 后排真远程/法系/辅助(1)
                var f0 = ch.FrontPool[(StageIndex + waveSeed) % ch.FrontPool.Length];
                var f1 = ch.FrontPool[(StageIndex + waveSeed + 1) % ch.FrontPool.Length];
                var mid = ch.MidPool[(StageIndex + waveSeed) % ch.MidPool.Length];
                var back = ch.BackPool[(StageIndex + waveSeed) % ch.BackPool.Length];

                Enemies.Add(CreateEnemy(f0, stageScale, SpawnX + 0.05f + (float)_rng.NextDouble() * 0.18f, atkScale));
                Enemies.Add(CreateEnemy(f1, stageScale, SpawnX + 0.72f + (float)_rng.NextDouble() * 0.20f, atkScale));
                Enemies.Add(CreateEnemy(mid, stageScale, SpawnX + 1.55f + (float)_rng.NextDouble() * 0.20f, atkScale));
                Enemies.Add(CreateEnemy(back, stageScale, SpawnX + 2.55f + (float)_rng.NextDouble() * 0.22f, atkScale));
            }
        }

        public void TriggerBossFight() => TriggerBossFight(null);

        public void TriggerBossFight(BossMechanicKind? overrideMech)
        {
            Mode = BattleMode.MainCampaign;
            IsPaused = false;
            WaveInStage = WavesPerStage;
            Enemies.Clear();
            _pendingStrikes.Clear();
            _pendingEnemyStrikes.Clear();
            _whirlwindTicksLeft = 0;
            _whirlwindTickTimer = 0f;
            _swordRainWavesLeft = 0;
            _swordRainTimer = 0f;
            _attackCooldown = 0f;
            _skillLockTimer = 0f;
            _autoSkillGcd = 0f;
            BlazingMarkStacks = 0;
            BulwarkShieldCooldown = ActiveSpecIndex == 2 ? 0.35f : 0f;
            Phase = BattlePhase.BossIntro;
            _phaseTimer = 0.92f;
            BossTimerLeft = BossTimeLimit;
            HeroHp = Stats.MaxHp;
            HeroShield = 0;
            HeroRage = Math.Max(HeroRage, 40f);
            // Boss 开场渐进蓄势错峰：避免 0 秒同时砸出 4 个大招秒杀首关 Boss 跳过蓄力重砸心跳节奏
            if (Skills.Count >= 5)
            {
                Skills[(int)SkillId.Whirlwind].CooldownLeft = Math.Max(Skills[(int)SkillId.Whirlwind].CooldownLeft, 3.6f);
                Skills[(int)SkillId.EarthCleave].CooldownLeft = Math.Max(Skills[(int)SkillId.EarthCleave].CooldownLeft, 5.4f);
                Skills[(int)SkillId.SwordRain].CooldownLeft = Math.Max(Skills[(int)SkillId.SwordRain].CooldownLeft, 7.2f);
            }

            float stageScale = SimBalance.StageBossScale(StageIndex);
            float atkScale = SimBalance.StageEnemyAtkScale(StageIndex);
            BossMechanicKind mech = overrideMech ?? EnemyCatalog.GetStageBossMechanic(StageIndex);
            EnemyCatalog.GetBossDisplayInfo(mech, out var bossType, out _, out _, out _, out _, out _);
            var def = EnemyCatalog.Get(bossType);
            var affixes = overrideMech.HasValue
                ? EnemyAffixFlags.None
                : EnemyCatalog.RollAffixes(StageIndex, isBoss: true, isRanged: def.Projectile != EnemyProjectileKind.None, _rng);
            var boss = CreateEnemy(bossType, stageScale, HeroX + 3.45f, atkScale, affixes, mech);
            Enemies.Add(boss);
            Emit(new BattleEvent
            {
                Type = BattleEventType.BossArenaEnter,
                TargetId = boss.Id,
                IntParam = Math.Clamp(def.HomeChapter, 0, EnemyCatalog.TotalChapters - 1),
                IntParam2 = (int)bossType,
                BoolParam = false
            });
        }

        /// <summary>GM 调试专用：直接跳转至指定主线关卡第 1 波并满状态进入推图。</summary>
        public void GmJumpToStage(int targetStage)
        {
            Mode = BattleMode.MainCampaign;
            StageIndex = Math.Max(1, targetStage);
            WaveInStage = 0;
            Phase = BattlePhase.Running;
            _phaseTimer = 0f;
            Enemies.Clear();
            _pendingStrikes.Clear();
            _pendingEnemyStrikes.Clear();
            HeroHp = Stats.MaxHp;
            HeroShield = 0;
            StartNextWave();
        }

        /// <summary>GM 调试专用：瞬间清场当前波/首领，快速验证击杀掉落与过关流程。</summary>
        public int GmInstantClearCurrentWave()
        {
            int killed = 0;
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e == null || e.Dead || e.IsDummy) continue;
                e.Shield = 0;
                e.Hp = 0;
                OnEnemyKilled(e);
                killed++;
            }
            return killed;
        }

        /// <summary>供自动化验收与 3×3 / 6-Boss BD 克制矩阵测试精准开启指定关卡与流派的 Boss 实机战。</summary>
        public void DebugStartBossStageForInspect(int stageIndex, int specIndex, float initialSpecialCd = 0.25f, BossMechanicKind? overrideMech = null)
        {
            Mode = BattleMode.MainCampaign;
            StageIndex = Math.Max(1, stageIndex);
            WaveInStage = WavesPerStage;
            SetActiveSpec(specIndex);
            TriggerBossFight(overrideMech);
            Phase = BattlePhase.BossFight;
            _phaseTimer = 0f;
            if (Enemies.Count > 0)
            {
                Enemies[0].X = HeroX + 1.82f;
                Enemies[0].SpecialCooldown = initialSpecialCd;
            }
        }

        /// <summary>供自动化测试生成自定义编队（近战+中距+远程）验证真远程射程与主角追击解耦物理。</summary>
        public EnemyUnit DebugSpawnCustomEnemy(EnemyArchetype type, float spawnX, EnemyAffixFlags affixes = EnemyAffixFlags.None, int customHp = -1)
        {
            Phase = BattlePhase.Fighting;
            ScrollSpeed = 0f;
            var e = CreateEnemy(type, 1f, spawnX, 1f, affixes);
            if (customHp > 0) { e.MaxHp = customHp; e.Hp = customHp; }
            Enemies.Add(e);
            return e;
        }

        public void DebugClearEnemiesForFormationTest()
        {
            Enemies.Clear();
            _pendingStrikes.Clear();
            _pendingEnemyStrikes.Clear();
            Phase = BattlePhase.Fighting;
            ScrollSpeed = 0f;
            HeroHp = Stats.MaxHp;
        }

        /// <summary>供自动化怪物动作验收（-enemy-study）精准生成单只满血目标演示完整走路与 4 拍攻击循环。</summary>
        public EnemyUnit DebugSpawnEnemyForStudy(EnemyArchetype type, float spawnX)
        {
            Enemies.Clear();
            _pendingStrikes.Clear();
            _pendingEnemyStrikes.Clear();
            Phase = BattlePhase.Fighting;
            ScrollSpeed = 0f;
            HeroHp = Stats.MaxHp;
            var e = CreateEnemy(type, 1f, spawnX);
            e.MaxHp = e.Hp = 999999;
            e.Attack = 1;
            e.AttackTimer = 0.08f;
            e.SpecialCooldown = 99f;
            Enemies.Add(e);
            return e;
        }

        EnemyUnit CreateEnemy(
            EnemyArchetype type, float scale, float spawnX,
            float atkScale = -1f, EnemyAffixFlags affixes = EnemyAffixFlags.None,
            BossMechanicKind? overrideMech = null)
        {
            float effAtkScale = atkScale > 0f ? atkScale : scale;
            var def = EnemyCatalog.Get(type);
            string affixPrefix = EnemyCatalog.FormatAffixPrefix(affixes);

            var e = new EnemyUnit
            {
                Id = _nextId++,
                Type = type,
                Role = def.Role,
                Projectile = def.Projectile,
                ProjectileSpeed = def.ProjectileSpeed,
                BurstCount = def.BurstCount,
                Affixes = affixes,
                ArtKey = def.ArtKey,
                VisualScale = def.VisualScale,
                IsElite = def.IsElite || affixes != EnemyAffixFlags.None,
                IsBoss = def.IsBoss,
                MoveSpeed = def.MoveSpeed,
                AttackRange = def.AttackRange,
                AttackInterval = def.AttackInterval,
                X = spawnX,
                Y = 0f,
                AttackTimer = def.Projectile != EnemyProjectileKind.None
                    ? (0.48f + (float)_rng.NextDouble() * 0.25f)
                    : (0.68f + (float)_rng.NextDouble() * 0.30f),
                SupportCooldown = 3.2f,
                RegenTimer = 2.5f
            };

            if (def.IsBoss)
            {
                var bMech = overrideMech ?? EnemyCatalog.GetStageBossMechanic(StageIndex);
                e.BossMechanic = bMech;
                e.Name = $"{affixPrefix}{def.Name} Lv.{StageIndex * 5}";
                double rawBossHp = (double)def.BaseHp * scale * Math.Clamp(LiveOpsBossHpMult, 0.6f, 2.0f);
                e.MaxHp = (long)Math.Clamp(Math.Round(rawBossHp), 100.0, 1e15);
                double rawBossAtk = (double)def.BaseAtk * effAtkScale;
                e.Attack = (int)Math.Clamp((long)Math.Round(rawBossAtk), 10L, 200_000_000L);
                e.SpecialCooldown = 0.45f;
                e.SpecialChargeDuration = 0.90f;
            }
            else
            {
                e.Name = $"{affixPrefix}{def.Name}";
                double rawMobHp = (double)def.BaseHp * scale;
                e.MaxHp = (long)Math.Clamp(Math.Round(rawMobHp), 20.0, 1e14);
                double rawMobAtk = (double)def.BaseAtk * effAtkScale;
                e.Attack = (int)Math.Clamp((long)Math.Round(rawMobAtk), 3L, 100_000_000L);
            }

            // 应用 8 种高周目/精英机制词缀
            if ((affixes & EnemyAffixFlags.Swift) != 0)
            {
                e.MoveSpeed *= 1.25f;
                e.AttackInterval = Math.Max(0.72f, e.AttackInterval * 0.82f);
            }
            if ((affixes & EnemyAffixFlags.Frenzy) != 0)
            {
                e.Attack = Math.Max(3, (int)Math.Round(e.Attack * 1.32f));
            }
            if ((affixes & EnemyAffixFlags.Shielded) != 0)
            {
                e.ShieldMax = Math.Max(80L, (long)Math.Round(e.MaxHp * 0.28));
                e.Shield = e.ShieldMax;
            }
            if ((affixes & EnemyAffixFlags.Multishot) != 0)
            {
                e.BurstCount = Math.Max(2, e.BurstCount);
            }

            e.Hp = e.MaxHp;
            return e;
        }

        bool HasAnyAliveEnemy()
        {
            for (int i = 0; i < Enemies.Count; i++)
                if (!Enemies[i].Dead) return true;
            return false;
        }

        /// <summary>是否有活敌正在主动步入主角近战斩击范围内（<= MeleeReach + 0.16f）；若无则主角必主动疾奔贴脸，数学级杜绝任何射程僵持死锁！</summary>
        bool HasEnemyApproachingMelee()
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead || e.IsDummy || e.StunTimer > 0f) continue;
                if (e.AttackRange <= MeleeReach + 0.16f && e.X > HeroX + e.AttackRange + 0.04f)
                    return true;
            }
            return false;
        }

        void MoveEnemies(float dt, float speedMult)
        {
            // 物理分离核心：
            // 1. 屏幕右侧远程/中距怪到达自身射程内（<= Min(MaxVisibleCombatX - 0.15, HeroX + AttackRange)）立即原地定脚（IsSelfMoving=false）稳态输出；
            // 2. 当主角近战范围无敌且没有任何怪正主动步入近战圈时，主角主动疾奔追近（ScrollSpeed=2.85f 驱动场景与全员左移），远程怪仍定脚原位继续放箭，数学级保证零挥空、零卡死！
            bool inCombat = Phase == BattlePhase.Fighting || Phase == BattlePhase.BossFight;
            bool heroChasing = inCombat && !HasEnemyInRange(MeleeReach + 0.15f) && HasAnyAliveEnemy() && !HasEnemyApproachingMelee();
            float worldScroll = Phase == BattlePhase.Running ? ScrollSpeed : (heroChasing ? 2.85f : 0f);
            if (heroChasing) ScrollSpeed = worldScroll;

            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead) { e.IsSelfMoving = false; continue; }
                if (e.IsDummy) { e.IsSelfMoving = false; continue; }

                float minStopX = HeroX + (e.IsBoss ? 1.55f : 1.32f);
                float desiredStopX = Math.Min(MaxVisibleCombatX - 0.15f, HeroX + e.AttackRange);
                desiredStopX = Math.Max(minStopX, desiredStopX);

                // (A) 世界卷轴位移：主角跑图或追击后排时，整个地面带着怪物相对向左靠近主角（不触发远程怪自身走路动画！）
                if (worldScroll > 0f && e.X > minStopX)
                {
                    e.X = Math.Max(minStopX, e.X - worldScroll * dt);
                }

                // (B) 怪物自主迈步：眩晕时静止；远程到达自身射程且已在屏幕内后彻底停步架弓/施法！
                if (e.StunTimer > 0f)
                {
                    e.IsSelfMoving = false;
                    continue;
                }

                if (e.X > desiredStopX + 0.02f)
                {
                    // 跑图阶段 worldScroll 已承载主角奔跑速度，叠加温和步速精准对齐 3.5f/s 接敌节奏与前期铜钱产速！
                    float selfFactor = Phase == BattlePhase.Running ? (e.IsRanged ? 0.16f : 0.24f) : 1.0f;
                    e.X = Math.Max(desiredStopX, e.X - e.MoveSpeed * selfFactor * speedMult * dt);
                    e.IsSelfMoving = true;
                }
                else
                {
                    e.IsSelfMoving = false;
                }
            }
        }

        /// <summary>跑图接近波次期间，已在可见屏幕内且进入自身射程的远程/法系怪提前开弓放箭压制！</summary>
        void TickRangedOpeningVolleys(float dt)
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead || e.IsDummy || e.StunTimer > 0f || !e.IsRanged) continue;
                if (e.X > MaxVisibleCombatX || e.X - HeroX > e.AttackRange + 0.15f) continue;

                e.AttackTimer -= dt;
                if (e.AttackTimer <= 0f)
                    FireEnemyBasicAttack(e);
            }
        }

        bool HasEnemyInRange(float reach)
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (!e.Dead && e.X - HeroX <= reach) return true;
            }
            return false;
        }

        void TickHeroCombat(float dt)
        {
            if (_attackCooldown > 0f)
                _attackCooldown = Math.Max(0f, _attackCooldown - dt);

            if (!HasEnemyInRange(MeleeReach + 0.18f)) return;

            // 【墨火剑意 · 一指斩天】蓄满后留出 1.8s 手点爆发窗（手动 ×1.25 增幅），未手点则由自动战斗智能引爆，挂机绝不浪费大招！
            if (IsSwordIntentReady)
            {
                if (AutoCastSkills && AutoCastSwordIntent && _skillLockTimer <= 0f)
                {
                    _swordIntentReadyHoldTimer += dt;
                    if (_swordIntentReadyHoldTimer >= 1.8f && TryCastSwordIntentUltimate(manualTap: false))
                        return;
                }
            }
            else
            {
                _swordIntentReadyHoldTimer = 0f;
            }

            // 自动技能循环（受 AutoCastSkills 与主线魂晶余额控制；主线 0 魂晶时技能自动停放并无缝降级为下方免费普攻平 A，绝不卡死罚站！）
            if (AutoCastSkills && !IsSkillStarvedOfSoul && _skillLockTimer <= 0f && _autoSkillGcd <= 0f)
            {
                // 优先高阶槽位输出大招（槽5→槽3→槽2→槽1→槽4），防护/纯护盾技仅在需防御或 Boss 战时智能施放
                SkillId[] autoOrder = { SkillId.SwordRain, SkillId.EarthCleave, SkillId.Whirlwind, SkillId.HeavySlash, SkillId.IronShield };
                for (int k = 0; k < autoOrder.Length; k++)
                {
                    var sid = autoOrder[k];
                    var slotSk = Skills[(int)sid];
                    if (slotSk.SkillBookId == 3)
                    {
                        bool needDefense = HeroShield <= (int)(Stats.MaxHp * 0.12f)
                                        && (Phase == BattlePhase.BossFight || HeroHp < (int)(Stats.MaxHp * 0.94f) || HasEnemyInRange(MeleeReach + 0.45f));
                        if (!needDefense) continue;
                    }
                    if (TryCastSkill(sid))
                    {
                        _autoSkillGcd = IsMainMobSkillCostActive ? 1.65f : 1.10f;
                        return;
                    }
                }
            }

            if (_attackCooldown <= 0f && _skillLockTimer <= 0f)
            {
                int combo = _comboIndex % 3;
                _comboIndex++;
                float specAspdBoost = ActiveSpecIndex == 0 ? (1f + BlazingMarkStacks * 0.04f) : 1f;
                float effectiveAspd = Stats.AttackSpeed * (FrenzyTimer > 0f ? 1.35f : 1f) * specAspdBoost;
                float baseCd = combo == 2 ? 0.68f : (combo == 1 ? 0.52f : 0.54f);
                _attackCooldown = baseCd / effectiveAspd;

                // 精准侠客剑式前摇节拍（蓄势 -> 鞭打触敌 -> 沉实顿帧），命中半径与重剑视觉挥砍严格一致！
                float windup = (combo == 0 ? 0.155f : (combo == 1 ? 0.145f : 0.195f)) / Math.Min(1.75f, effectiveAspd);
                Emit(new BattleEvent { Type = BattleEventType.HeroAttack, IntParam = combo, FloatParam = windup });
                _pendingStrikes.Add(new PendingStrike
                {
                    Delay = windup,
                    DamageMult = combo == 0 ? 1.0f : (combo == 1 ? 1.12f : 1.48f),
                    Reach = MeleeReach + (combo == 2 ? 0.36f : 0.24f),
                    Knockback = combo == 2 ? 0.30f : 0.16f,
                    StrikeKind = combo,
                    Heavy = combo == 2,
                    RageGain = combo == 2 ? 14f : 10f
                });
            }
        }

        /// <summary>
        /// 点击底部中央雕龙【魂晶】大球即刻挥剑放技能（1:1 复刻《无尽宝藏》核心手感）：
        /// - 主线 0 魂晶时返回 outOfSoul=true，供前端一键弹出极简《补充魂晶》窗；
        /// - 优先释放当前就绪的高阶大招；若全技能在冷却中且视野内有敌，立刻瞬发破空焰斩确保每次点球都有刀光与爆装反馈；
        /// - 首领战与全部秘境副本放技能 100% 免费不扣魂晶！
        /// </summary>
        public bool TryTriggerOrbSkill(out int soulSpent, out bool outOfSoul, out bool noEnemy)
        {
            soulSpent = 0;
            outOfSoul = false;
            noEnemy = false;
            if (IsPaused) return false;
            if (IsSkillStarvedOfSoul)
            {
                outOfSoul = true;
                return false;
            }
            if (_orbTapGcd > 0f) return false;
            if (!HasEnemyInRange(6.8f))
            {
                noEnemy = true;
                return false;
            }

            SkillId[] order = { SkillId.SwordRain, SkillId.EarthCleave, SkillId.Whirlwind, SkillId.HeavySlash, SkillId.IronShield };
            for (int i = 0; i < order.Length; i++)
            {
                if (Skills[(int)order[i]].SkillBookId == 3 && i < order.Length - 1) continue;
                if (TryCastSkill(order[i], ignoreRage: true, bypassCooldownForOrb: false, out soulSpent))
                {
                    _orbTapGcd = 0.24f;
                    return true;
                }
            }
            if (TryCastSkill(SkillId.HeavySlash, ignoreRage: true, bypassCooldownForOrb: true, out soulSpent))
            {
                _orbTapGcd = 0.24f;
                return true;
            }
            return false;
        }

        /// <summary>战场点屏助威轻剑气（0 魂晶消耗、0.25s 冷却、15% 攻击微额伤害，不破数值平衡但让手点爽感拉满）。</summary>
        public bool TryTapAssistStrike(out int dealt, out int targetEnemyId)
        {
            dealt = 0;
            targetEnemyId = -1;
            if (IsPaused || _tapAssistCd > 0f || Phase == BattlePhase.Defeated || Phase == BattlePhase.DungeonResult)
                return false;
            EnemyUnit best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e == null || e.Dead) continue;
                float d = Math.Abs(e.X - HeroX);
                if (d <= 6.6f && d < bestDist)
                {
                    bestDist = d;
                    best = e;
                }
            }
            if (best == null) return false;
            _tapAssistCd = 0.25f;
            int raw = Math.Max(1, (int)Math.Round(Stats.Attack * 0.15f));
            dealt = ApplyDamageToEnemy(best, raw, isCrit: false, isTrueDot: false, shieldShredMult: 0.20f, emitDamageEvent: false);
            targetEnemyId = best.Id;
            TotalTapAssists++;
            return dealt > 0;
        }

        public bool TryCastSkill(SkillId id, bool ignoreRage = false)
            => TryCastSkill(id, ignoreRage, bypassCooldownForOrb: false, out _);

        public bool TryCastSkill(SkillId id, bool ignoreRage, bool bypassCooldownForOrb, out int soulSpent)
        {
            soulSpent = 0;
            if (IsPaused) return false;
            int idx = (int)id;
            if (idx < 0 || idx >= Skills.Count) return false;
            var sk = Skills[idx];
            if (!sk.Unlocked) return false;
            if (!bypassCooldownForOrb && sk.CooldownLeft > 0f) return false;
            if (!ignoreRage && sk.RageCost > 0f && HeroRage < sk.RageCost) return false;
            int bookId = Math.Clamp(sk.SkillBookId, 0, SkillAndTalentConfig.TotalHeroSkills - 1);
            bool selfBuffOnly = bookId == 3;
            float reachCheck = bypassCooldownForOrb ? 6.8f : 5.2f;
            if (!selfBuffOnly && !HasEnemyInRange(reachCheck)) return false;

            // 主线刷怪释放技能消耗魂晶（1:1 复刻《无尽宝藏》）：首领战与秘境副本 100% 免费放技！
            if (IsMainMobSkillCostActive && ConsumeSoulForSkillHook != null)
            {
                int want = Math.Clamp(SoulDropMultiplier, 1, 10);
                soulSpent = ConsumeSoulForSkillHook(want);
                if (soulSpent <= 0) return false; // 0 魂晶停放技能，交由普攻免费平 A 保底不断档
                ActiveSoulSkillMult = soulSpent;
                _soulEmpowerTimer = 8.0f;
                GainExp(Math.Max(2, soulSpent * 2));
            }
            if (!selfBuffOnly)
                HeroRage = Math.Min(100f, HeroRage + 10f);

            // 战意沸腾加成：怒气 >= 60 时自动放大本次技能伤害 +12% 并消耗 35 怒气（绝不阻塞任何技能冷却释放！）
            float rageOverdrive = 1f;
            if (!selfBuffOnly && HeroRage >= 60f)
            {
                rageOverdrive = 1.12f;
                HeroRage = Math.Max(0f, HeroRage - 35f);
            }
            else if (!ignoreRage && sk.RageCost > 0f)
            {
                HeroRage = Math.Max(0f, HeroRage - sk.RageCost);
            }
            float cd = sk.Cooldown;
            if (bookId == 0 && sk.RuneIndex == 0) cd *= 0.75f; // 疾风符：CD -25%
            sk.CooldownLeft = cd;

            AddSwordIntent(12f);
            ExecuteHeroSkillPayload(bookId, sk.RuneIndex, sk.Level, Math.Max(1, sk.Star), rageOverdrive, soulSpent, idx, isTrialPreview: false);
            return true;
        }

        /// <summary>
        /// 【实机试招】0 魂晶消耗、0 冷却占用、哪怕尚未拥有神话绝学也能直接在实机战场立刻挥出全套 5 层特效！
        /// 让玩家在武学殿看一眼文字就忍不住点一下试招，切身体验每一招的炸屏手感！
        /// </summary>
        public bool TryCastPreviewSkill(int skillBookId, int runeIndex, int previewLevel = 5, int previewStar = 3)
        {
            int bookId = Math.Clamp(skillBookId, 0, SkillAndTalentConfig.TotalHeroSkills - 1);
            int rune = Math.Clamp(runeIndex, 0, 2);
            ExecuteHeroSkillPayload(bookId, rune, Math.Max(1, previewLevel), Math.Max(1, previewStar), 1.15f, soulSpent: 0, sourceSlotIdx: -1, isTrialPreview: true);
            return true;
        }

        void ExecuteHeroSkillPayload(int bookId, int runeIdx, int skillLv, int skillStar, float rageOverdrive, int soulSpent, int sourceSlotIdx, bool isTrialPreview)
        {
            var def = SkillAndTalentConfig.GetHeroSkill(bookId);
            float starMult = 1f + (Math.Clamp(skillStar, 1, 5) - 1) * 0.18f;
            float levelMult = (1f + (Math.Max(1, skillLv) - 1) * 0.14f) * starMult * rageOverdrive;

            Emit(new BattleEvent
            {
                Type = BattleEventType.HeroSkill,
                TargetId = runeIdx,
                IntParam = bookId,
                IntParam2 = soulSpent,
                BoolParam = isTrialPreview
            });

            switch (bookId)
            {
                case 0: // 破空焰斩
                {
                    _skillLockTimer = 0.40f;
                    _pendingStrikes.Add(new PendingStrike
                    {
                        Delay = 0.18f,
                        DamageMult = def.DamageMult * levelMult,
                        MinReach = 0f,
                        Reach = 2.15f,
                        Knockback = 0.36f,
                        StrikeKind = 10,
                        Heavy = true,
                        RageGain = runeIdx == 2 ? 18f : 0f,
                        ApplyVulnerable = runeIdx == 1,
                        IsSkill = true
                    });
                    _pendingStrikes.Add(new PendingStrike
                    {
                        Delay = 0.34f,
                        DamageMult = def.DamageMult * levelMult,
                        MinReach = 2.05f,
                        Reach = 2.95f,
                        Knockback = 0.36f,
                        StrikeKind = 10,
                        Heavy = true,
                        ApplyVulnerable = runeIdx == 1,
                        IsSkill = true,
                        SuppressImpactEvent = true
                    });
                    break;
                }
                case 1: // 墨火旋风
                {
                    int ticks = runeIdx == 0 ? 8 : 6;
                    _skillLockTimer = ticks == 8 ? 1.24f : 0.98f;
                    _whirlwindTicksLeft = ticks;
                    _whirlwindTickTimer = 0.08f;
                    _whirlwindRuneIndex = runeIdx;
                    _whirlwindDamageMult = def.DamageMult * (1f + (Math.Max(1, skillLv) - 1) * 0.14f) * starMult * (runeIdx == 1 ? 1.28f : 1f);
                    _whirlwindBloodRune = runeIdx == 2;
                    break;
                }
                case 2: // 崩山裂地
                {
                    _skillLockTimer = 0.68f;
                    _pendingStrikes.Add(new PendingStrike
                    {
                        Delay = 0.34f,
                        DamageMult = def.DamageMult * levelMult,
                        Reach = 3.45f,
                        Knockback = 0.56f,
                        StrikeKind = 12,
                        Heavy = true,
                        StunSeconds = runeIdx == 0 ? 2.0f : 0f,
                        BonusBossDamage = runeIdx == 2,
                        IsSkill = true
                    });
                    if (runeIdx == 1)
                    {
                        _pendingStrikes.Add(new PendingStrike
                        {
                            Delay = 0.58f,
                            DamageMult = 1.65f * levelMult,
                            Reach = 3.65f,
                            Knockback = 0.34f,
                            StrikeKind = 12,
                            Heavy = false,
                            IsSkill = true
                        });
                    }
                    break;
                }
                case 3: // 金钟血怒
                {
                    _skillLockTimer = 0.25f;
                    if (runeIdx == 0)
                    {
                        HeroShield = Math.Min(Stats.MaxHp, HeroShield + (int)Math.Round(Stats.MaxHp * 0.35f * levelMult));
                        HeroShieldTimer = 6.5f;
                    }
                    else if (runeIdx == 1)
                    {
                        FrenzyTimer = 6.5f;
                        HeroShield = Math.Min(Stats.MaxHp, HeroShield + (int)Math.Round(Stats.MaxHp * 0.16f * levelMult));
                        HeroShieldTimer = Math.Max(HeroShieldTimer, 5.0f);
                    }
                    else
                    {
                        int heal = (int)Math.Round(Stats.MaxHp * 0.24f * levelMult);
                        int before = HeroHp;
                        HeroHp = Math.Min(Stats.MaxHp, HeroHp + heal);
                        if (HeroHp > before)
                            Emit(new BattleEvent { Type = BattleEventType.HeroHeal, IntParam = HeroHp - before });
                        HeroShield = Math.Min(Stats.MaxHp, HeroShield + (int)Math.Round(Stats.MaxHp * 0.20f * levelMult));
                        HeroShieldTimer = Math.Max(HeroShieldTimer, 5.0f);
                    }
                    Emit(new BattleEvent { Type = BattleEventType.HeroBuffed, IntParam = runeIdx, FloatParam = HeroShield });
                    break;
                }
                case 4: // 万剑归宗
                {
                    _skillLockTimer = 0.45f;
                    _swordRainSingleBurst = runeIdx == 1;
                    _swordRainRuneIndex = runeIdx;
                    _swordRainDamageMult = def.DamageMult * (1f + (Math.Max(1, skillLv) - 1) * 0.15f) * starMult * rageOverdrive * (_swordRainSingleBurst ? 1.65f : 1.0f);
                    _swordRainWavesLeft = runeIdx == 0 ? 4 : (runeIdx == 1 ? 2 : 3);
                    _swordRainTimer = 0.10f;
                    if (runeIdx == 2 && !isTrialPreview)
                    {
                        for (int k = 0; k < Skills.Count; k++)
                        {
                            if (k == sourceSlotIdx) continue;
                            Skills[k].CooldownLeft *= 0.55f;
                        }
                    }
                    break;
                }
                case 5: // 寒霜裂冰斩（冰冻控场）
                {
                    _skillLockTimer = 0.52f;
                    _pendingSkillWaves.Add(new PendingSkillWave
                    {
                        Delay = 0.24f,
                        SkillBookId = bookId,
                        RuneIndex = runeIdx,
                        WaveIndex = 0,
                        DamageMult = def.DamageMult * levelMult,
                        Reach = 4.10f,
                        Knockback = 0.28f,
                        StunSeconds = runeIdx == 0 ? 2.2f : 1.5f,
                        ExtraCritRate = runeIdx == 1 ? 0.25f : 0f,
                        ExtraCritDmgBonus = runeIdx == 1 ? 0.35f : 0f,
                        ShieldMaxHpPct = runeIdx == 2 ? 0.18f : 0f,
                        Heavy = true
                    });
                    break;
                }
                case 6: // 烈焰炎龙波（火龙灼烧穿甲）
                {
                    _skillLockTimer = 0.48f;
                    _pendingSkillWaves.Add(new PendingSkillWave
                    {
                        Delay = 0.22f,
                        SkillBookId = bookId,
                        RuneIndex = runeIdx,
                        WaveIndex = 0,
                        DamageMult = def.DamageMult * levelMult,
                        Reach = 5.40f,
                        Knockback = 0.40f,
                        BurnStacksToAdd = runeIdx == 0 ? 6 : 3,
                        ShieldShredMult = runeIdx == 1 ? 2.60f : 1.80f,
                        LifestealBonusPct = runeIdx == 2 ? 0.15f : 0f,
                        Heavy = true
                    });
                    break;
                }
                case 7: // 瞬影五连斩（5~7段高频暴击）
                {
                    int slashes = runeIdx == 1 ? 7 : 5;
                    _skillLockTimer = 0.12f * slashes + 0.14f;
                    for (int s = 0; s < slashes; s++)
                    {
                        _pendingSkillWaves.Add(new PendingSkillWave
                        {
                            Delay = 0.10f + s * 0.11f,
                            SkillBookId = bookId,
                            RuneIndex = runeIdx,
                            WaveIndex = s,
                            DamageMult = def.DamageMult * levelMult,
                            Reach = 3.85f,
                            Knockback = 0.10f,
                            ExtraCritRate = 0.25f,
                            ExtraCritDmgBonus = runeIdx == 0 ? 0.45f : 0f,
                            RageGain = runeIdx == 2 ? 5f : 0f,
                            LifestealBonusPct = runeIdx == 2 ? 0.14f : 0f,
                            Heavy = s == slashes - 1
                        });
                    }
                    break;
                }
                case 8: // 噬血魔刃（巨幅血月十字吸血）
                {
                    _skillLockTimer = 0.50f;
                    if (runeIdx == 1) FrenzyTimer = Math.Max(FrenzyTimer, 5.0f);
                    _pendingSkillWaves.Add(new PendingSkillWave
                    {
                        Delay = 0.25f,
                        SkillBookId = bookId,
                        RuneIndex = runeIdx,
                        WaveIndex = 0,
                        DamageMult = def.DamageMult * levelMult,
                        Reach = 4.10f,
                        Knockback = 0.34f,
                        LifestealBonusPct = runeIdx == 0 ? 0.55f : 0.35f,
                        OverflowHealToShield = runeIdx == 0,
                        ApplyVulnerable = runeIdx == 2,
                        Heavy = true
                    });
                    break;
                }
                case 9: // 碧玉青莲阵（4跳回血+震伤）
                {
                    _skillLockTimer = 0.36f;
                    if (runeIdx == 2)
                    {
                        HeroShield = Math.Min(Stats.MaxHp, HeroShield + (int)Math.Round(Stats.MaxHp * 0.24f));
                        HeroShieldTimer = Math.Max(HeroShieldTimer, 6.0f);
                    }
                    for (int w = 0; w < 4; w++)
                    {
                        _pendingSkillWaves.Add(new PendingSkillWave
                        {
                            Delay = 0.20f + w * 0.38f,
                            SkillBookId = bookId,
                            RuneIndex = runeIdx,
                            WaveIndex = w,
                            DamageMult = def.DamageMult * levelMult,
                            Reach = 5.20f,
                            Knockback = 0.14f,
                            HealMaxHpPct = runeIdx == 0 ? 0.11f : 0.08f,
                            ApplyVulnerable = runeIdx == 1,
                            Heavy = w == 0
                        });
                    }
                    break;
                }
                case 10: // 紫霄天雷引（5~7道连雷麻痹破招）
                {
                    int bolts = runeIdx == 2 ? 7 : 5;
                    _skillLockTimer = 0.54f;
                    if (runeIdx == 1 && !isTrialPreview)
                    {
                        for (int k = 0; k < Skills.Count; k++)
                        {
                            if (k == sourceSlotIdx) continue;
                            Skills[k].CooldownLeft *= 0.72f;
                        }
                    }
                    for (int b = 0; b < bolts; b++)
                    {
                        _pendingSkillWaves.Add(new PendingSkillWave
                        {
                            Delay = 0.14f + b * 0.18f,
                            SkillBookId = bookId,
                            RuneIndex = runeIdx,
                            WaveIndex = b,
                            DamageMult = def.DamageMult * levelMult * (runeIdx == 0 ? 1.30f : 1f),
                            Reach = 5.60f,
                            Knockback = 0.16f,
                            StunSeconds = b == 0 ? (runeIdx == 2 ? 2.2f : 1.6f) : 0.4f,
                            ShieldShredMult = runeIdx == 0 ? 3.20f : 2.10f,
                            Heavy = b == 0 || b == bolts - 1
                        });
                    }
                    break;
                }
                case 11: // 太极剑域（5~7跳八卦领域）
                {
                    int pulses = runeIdx == 1 ? 7 : 5;
                    _skillLockTimer = 0.44f;
                    for (int p = 0; p < pulses; p++)
                    {
                        _pendingSkillWaves.Add(new PendingSkillWave
                        {
                            Delay = 0.18f + p * 0.28f,
                            SkillBookId = bookId,
                            RuneIndex = runeIdx,
                            WaveIndex = p,
                            DamageMult = def.DamageMult * levelMult,
                            Reach = 5.60f,
                            Knockback = 0.12f,
                            ApplyVulnerable = true,
                            BossBonusDmgPct = runeIdx == 0 ? 0.30f : 0f,
                            HealMaxHpPct = runeIdx == 2 ? 0.06f : 0f,
                            ShieldMaxHpPct = runeIdx == 2 ? 0.05f : 0f,
                            SwordIntentGain = 3.0f,
                            Heavy = p == 0
                        });
                    }
                    break;
                }
                case 12: // 修罗分身斩（3~4段必暴分身十字斩）
                {
                    int hits = runeIdx == 2 ? 4 : 3;
                    _skillLockTimer = 0.56f;
                    if (runeIdx == 1) AddSwordIntent(35f);
                    for (int h = 0; h < hits; h++)
                    {
                        _pendingSkillWaves.Add(new PendingSkillWave
                        {
                            Delay = 0.15f + h * 0.19f,
                            SkillBookId = bookId,
                            RuneIndex = runeIdx,
                            WaveIndex = h,
                            DamageMult = def.DamageMult * levelMult,
                            Reach = 4.65f,
                            Knockback = 0.24f,
                            ExtraCritRate = 1.0f,
                            IgnoreIronArmor = runeIdx == 0,
                            BossBonusDmgPct = runeIdx == 0 ? 0.35f : 0f,
                            LifestealBonusPct = (runeIdx == 2 && h == hits - 1) ? 0.40f : 0f,
                            Heavy = h == hits - 1
                        });
                    }
                    break;
                }
                case 13: // 焚天陨星坠（神话·4~5颗巨陨全屏轰炸）
                {
                    int meteors = runeIdx == 1 ? 5 : 4;
                    _skillLockTimer = 0.60f;
                    if (runeIdx == 2)
                    {
                        HeroShield = Math.Min(Stats.MaxHp, HeroShield + (int)Math.Round(Stats.MaxHp * 0.25f));
                        HeroShieldTimer = Math.Max(HeroShieldTimer, 6.5f);
                    }
                    for (int m = 0; m < meteors; m++)
                    {
                        _pendingSkillWaves.Add(new PendingSkillWave
                        {
                            Delay = 0.18f + m * 0.22f,
                            SkillBookId = bookId,
                            RuneIndex = runeIdx,
                            WaveIndex = m,
                            DamageMult = def.DamageMult * levelMult,
                            Reach = 6.00f,
                            Knockback = 0.36f,
                            ExtraCritRate = runeIdx == 0 ? 1.0f : 0.25f,
                            ExtraCritDmgBonus = runeIdx == 0 ? 0.50f : 0f,
                            StunSeconds = m == 0 ? (runeIdx == 2 ? 2.4f : 1.5f) : 0.4f,
                            BurnStacksToAdd = 2,
                            ShieldShredMult = 2.60f,
                            Heavy = true
                        });
                    }
                    break;
                }
                case 14: // 诛仙太古剑（神话·百丈天剑一击斩神）
                {
                    _skillLockTimer = 0.66f;
                    _pendingSkillWaves.Add(new PendingSkillWave
                    {
                        Delay = 0.34f,
                        SkillBookId = bookId,
                        RuneIndex = runeIdx,
                        WaveIndex = 0,
                        DamageMult = def.DamageMult * levelMult,
                        Reach = 6.20f,
                        Knockback = 0.62f,
                        ExtraCritRate = 0.65f,
                        DirectBossShieldStripPct = runeIdx == 2 ? 0.45f : 0.30f,
                        BossBonusDmgPct = runeIdx == 0 ? 0.60f : 0.25f,
                        HealMaxHpPct = runeIdx == 2 ? 0.25f : 0f,
                        StunSeconds = 1.8f,
                        ApplyVulnerable = true,
                        ShieldShredMult = 3.50f,
                        RefundCdOnKillOrBreak = runeIdx == 1 && !isTrialPreview,
                        SourceSlotIdx = sourceSlotIdx,
                        Heavy = true
                    });
                    break;
                }
            }
        }

        void DealAoeDamage(float mult, float reach, float knockback, bool isSkill = false,
            bool applyVulnerable = false, float stunSec = 0f, bool bonusBossDmg = false, float lifestealScale = 1f,
            bool isWhirlwindTick = false, int maxTargets = 99, float minReach = 0f, int specificTargetId = 0)
        {
            int totalDealt = 0;
            int hitCount = 0;
            int critCount = 0;
            float skillFactor = isSkill ? (1f + Stats.SkillDamageBonus) : 1f;
            float missingHpRatio = Stats.MaxHp > 0 ? Math.Clamp(1f - (float)HeroHp / Stats.MaxHp, 0f, 0.85f) : 0f;
            float bulwarkDmgBoost = ActiveSpecIndex == 2 ? (1f + missingHpRatio * 0.55f) : 1f;
            float shieldShredMult = isSkill && !isWhirlwindTick ? 1.75f : 1.0f;

            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead || e.X > MaxVisibleCombatX) continue;
                float dist = e.X - HeroX;
                if (specificTargetId > 0)
                {
                    if (e.Id != specificTargetId || dist > reach) continue;
                }
                else
                {
                    if (dist < minReach || dist > reach) continue;
                }
                if (hitCount >= maxTargets) break;
                hitCount++;

                float effCritRate = ActiveSpecIndex == 0 ? Math.Min(0.95f, Stats.CritRate + 0.14f) : Stats.CritRate;
                bool isCrit = _rng.NextDouble() < effCritRate;
                if (isCrit) critCount++;
                float variance = 0.92f + (float)_rng.NextDouble() * 0.16f;
                float bossFactor = (e.IsBoss || e.IsElite) ? (1f + Stats.BossDamageBonus + (bonusBossDmg ? 0.35f : 0f)) : 1f;
                float vulnFactor = e.VulnerableTimer > 0f ? 1.25f : 1f;
                float raw = Stats.Attack * mult * skillFactor * bossFactor * vulnFactor * bulwarkDmgBoost * variance * (isCrit ? Stats.CritMult : 1f);
                int dmg = ApplyDamageToEnemy(e, Math.Max(1, (int)Math.Round(raw)), isCrit, isTrueDot: false, shieldShredMult, emitDamageEvent: true);
                totalDealt += dmg;

                if (!e.Dead)
                {
                    if (applyVulnerable) e.VulnerableTimer = Math.Max(e.VulnerableTimer, 5.0f);
                    if (stunSec > 0f && !e.IsDummy)
                    {
                        e.StunTimer = Math.Max(e.StunTimer, e.IsBoss ? stunSec * 0.5f : stunSec);
                        // 破招打断：眩晕命中正在咏唱「可打断技能」的首领，立即打断蓄力并施加 4 秒破招易伤！
                        if (e.IsBoss && e.IsTelegraphing && e.BossSkillInterruptible)
                        {
                            var brokenSkill = e.ActiveBossSkill;
                            e.IsTelegraphing = false;
                            e.BossSkillInterruptible = false;
                            e.ActiveBossSkill = BossSkillKind.None;
                            e.SpecialTelegraphTimer = 0f;
                            e.SpecialCooldown = Math.Max(e.SpecialCooldown, 5.8f);
                            e.VulnerableTimer = Math.Max(e.VulnerableTimer, 4.0f);
                            e.ShieldBreakWeakTimer = Math.Max(e.ShieldBreakWeakTimer, 2.4f);
                            Emit(new BattleEvent
                            {
                                Type = BattleEventType.BossSkillCast,
                                TargetId = e.Id,
                                IntParam = (int)brokenSkill,
                                FloatParam = 0f,
                                BoolParam = true
                            });
                        }
                    }

                    if (!e.IsBoss && !e.IsDummy && e.MoveSpeed > 0.01f)
                        e.X = Math.Min(MaxKnockbackX, e.X + knockback * (e.IsElite ? 0.30f : 0.72f));

                    // --- 流派 0（狂刃）：暴击叠炽刃印记（上限 4 层；破盾期双倍叠层），满层引爆 260% 炽刃爆斩 + 4.5x 破盾倍率！ ---
                    if (ActiveSpecIndex == 0 && isCrit)
                    {
                        BlazingMarkStacks += e.Shield > 0 ? 2 : 1;
                        if (BlazingMarkStacks >= 4)
                        {
                            BlazingMarkStacks = 0;
                            LastSpecProcCount++;
                            int burstRaw = Math.Max(1, (int)Math.Round(Stats.Attack * 2.60f * bossFactor * vulnFactor * (Stats.CritMult * 0.92f)));
                            int burstDealt = ApplyDamageToEnemy(e, burstRaw, isCrit: true, isTrueDot: false, shieldShredMult: 4.50f, emitDamageEvent: false);
                            totalDealt += burstDealt;
                            Emit(new BattleEvent { Type = BattleEventType.SpecProc, TargetId = e.Id, IntParam = 0, FloatParam = burstDealt });
                        }
                    }

                    // --- 流派 1（墨风）：普攻/旋风叠墨焰灼烧（无视玄铁金身），主技能/满层引爆墨焰真伤 + 大幅回怒！ ---
                    if (ActiveSpecIndex == 1 && !e.Dead)
                    {
                        if (!isSkill || isWhirlwindTick)
                        {
                            e.BurnStacks = Math.Min(8, e.BurnStacks + 1);
                            e.BurnTimer = 5.0f;
                            if (e.BurnTickTimer <= 0f) e.BurnTickTimer = 0.65f;
                        }
                        if (((isSkill && !isWhirlwindTick && e.BurnStacks >= 2) || e.BurnStacks >= 8) && !e.Dead)
                        {
                            int stacks = e.BurnStacks;
                            e.BurnStacks = 0;
                            float ironPenBonus = e.IronArmorTimer > 0f ? 1.55f : 1.0f;
                            int detRaw = Math.Max(1, (int)Math.Round(Stats.Attack * 0.62f * stacks * bossFactor * ironPenBonus));
                            int detDealt = ApplyDamageToEnemy(e, detRaw, isCrit: true, isTrueDot: true, shieldShredMult: 0.35f, emitDamageEvent: false);
                            totalDealt += detDealt;
                            LastSpecProcCount++;
                            AddRage(6f + stacks * 1.5f);
                            Emit(new BattleEvent { Type = BattleEventType.SpecProc, TargetId = e.Id, IntParam = 1, FloatParam = detDealt });
                        }
                    }
                }
            }

            if (critCount > 0)
                AddSwordIntent(Math.Min(5f, critCount * 1.8f));

            if (totalDealt > 0 && HeroHp < Stats.MaxHp)
            {
                float bulwarkLs = ActiveSpecIndex == 2 ? missingHpRatio * 0.14f : 0f;
                float ls = Math.Min(SimBalance.MaxTempLifesteal, (Stats.Lifesteal + (FrenzyTimer > 0f ? 0.12f : 0f) + bulwarkLs) * lifestealScale);
                int heal = Math.Max(1, (int)Math.Round(totalDealt * ls));
                int before = HeroHp;
                HeroHp = Math.Min(Stats.MaxHp, HeroHp + heal);
                if (HeroHp > before)
                    Emit(new BattleEvent { Type = BattleEventType.HeroHeal, IntParam = HeroHp - before });
            }
        }

        /// <summary>
        /// 施放【墨火剑意 · 一指斩天】全屏无双必杀（0 魂晶消耗！）：
        /// - 手动点按触发 ×1.25 爆发倍率（900% 攻击全屏必暴斩击 + 削减 20% 首领最大护盾），自动战斗施放 720% + 削盾 15%；
        /// - 可直接打断正在咏唱的可打断首领技，震退眩晕全场小怪，并回复侠客 10% 最大生命！
        /// </summary>
        public bool TryCastSwordIntentUltimate(bool manualTap = false)
        {
            if (IsPaused || !IsSwordIntentReady) return false;
            if (!HasEnemyInRange(6.8f)) return false;

            SwordIntent = 0f;
            _swordIntentReadyHoldTimer = 0f;
            TotalSwordIntentCasts++;
            _skillLockTimer = Math.Max(_skillLockTimer, 0.34f);

            float manualMult = manualTap ? 1.25f : 1.0f;
            float shieldChunkRatio = manualTap ? 0.20f : 0.15f;
            float skillFactor = 1f + Stats.SkillDamageBonus;
            long totalDealt = 0;
            int hitCount = 0;
            long totalShieldStripped = 0;
            bool anyKillOrBreak = false;

            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead || e.X > MaxVisibleCombatX + 1.2f) continue;
                hitCount++;

                // 优先斩裂首领/精英护盾（手动 20% / 自动 15% 最大盾值）
                if (e.Shield > 0 && e.ShieldMax > 0)
                {
                    long strip = Math.Max(1L, (long)Math.Round(e.ShieldMax * shieldChunkRatio));
                    long actualStrip = Math.Min(e.Shield, strip);
                    e.Shield = Math.Max(0L, e.Shield - actualStrip);
                    totalShieldStripped += actualStrip;
                    if (e.Shield <= 0)
                    {
                        anyKillOrBreak = true;
                        e.IsTelegraphing = false;
                        e.BossSkillInterruptible = false;
                        e.ActiveBossSkill = BossSkillKind.None;
                        e.StunTimer = Math.Max(e.StunTimer, 1.35f);
                        e.ShieldBreakWeakTimer = Math.Max(e.ShieldBreakWeakTimer, 3.6f);
                        e.SpecialCooldown = Math.Max(e.SpecialCooldown, 5.8f);
                        LastBossShieldBreaks++;
                        Emit(new BattleEvent
                        {
                            Type = BattleEventType.BossMechanicState,
                            TargetId = e.Id,
                            IntParam = 1,
                            FloatParam = e.ShieldBreakWeakTimer
                        });
                    }
                }

                float bossFactor = (e.IsBoss || e.IsElite) ? (1f + Stats.BossDamageBonus + 0.20f) : 1f;
                float vulnFactor = e.VulnerableTimer > 0f ? 1.25f : 1f;
                double raw = (double)Stats.Attack * 7.2 * manualMult * skillFactor * bossFactor * vulnFactor * Stats.CritMult;
                int clampedRaw = (int)Math.Clamp(Math.Round(raw), 1.0, int.MaxValue / 2.0);
                int dmg = ApplyDamageToEnemy(e, clampedRaw, isCrit: true, isTrueDot: false, shieldShredMult: 2.2f, emitDamageEvent: true);
                totalDealt += dmg;

                if (e.Dead)
                {
                    anyKillOrBreak = true;
                }
                else
                {
                    if (e.IsBoss && e.IsTelegraphing && e.BossSkillInterruptible)
                    {
                        var brokenSkill = e.ActiveBossSkill;
                        e.IsTelegraphing = false;
                        e.BossSkillInterruptible = false;
                        e.ActiveBossSkill = BossSkillKind.None;
                        e.SpecialTelegraphTimer = 0f;
                        e.SpecialCooldown = Math.Max(e.SpecialCooldown, 5.8f);
                        e.VulnerableTimer = Math.Max(e.VulnerableTimer, 4.0f);
                        anyKillOrBreak = true;
                        Emit(new BattleEvent
                        {
                            Type = BattleEventType.BossSkillCast,
                            TargetId = e.Id,
                            IntParam = (int)brokenSkill,
                            FloatParam = 0f,
                            BoolParam = true
                        });
                    }
                    else if (!e.IsBoss && !e.IsDummy)
                    {
                        e.StunTimer = Math.Max(e.StunTimer, 0.85f);
                        if (e.MoveSpeed > 0.01f)
                            e.X = Math.Min(MaxKnockbackX, e.X + 0.65f);
                    }
                }
            }

            // 战意回气：立即恢复 10% 最大生命
            if (HeroHp > 0 && HeroHp < Stats.MaxHp)
            {
                int heal = Math.Max(1, (int)Math.Round(Stats.MaxHp * 0.10f));
                int before = HeroHp;
                HeroHp = Math.Min(Stats.MaxHp, HeroHp + heal);
                if (HeroHp > before)
                    Emit(new BattleEvent { Type = BattleEventType.HeroHeal, IntParam = HeroHp - before });
            }

            Emit(new BattleEvent
            {
                Type = BattleEventType.SwordIntentUltimate,
                IntParam = (int)Math.Min(int.MaxValue, totalDealt),
                IntParam2 = hitCount,
                FloatParam = totalShieldStripped,
                BoolParam = manualTap,
                BoolParam2 = anyKillOrBreak
            });
            return true;
        }

        int ApplyDamageToEnemy(EnemyUnit e, int rawDmg, bool isCrit, bool isTrueDot, float shieldShredMult, bool emitDamageEvent)
        {
            if (e == null || e.Dead) return 0;
            float finalDmg = rawDmg;
            if (e.Shield > 0)
                finalDmg *= 0.50f;                             // 炎魔护盾/结界：减伤 50%（需狂刃高破盾率炸碎！）
            if (!isTrueDot && e.IronArmorTimer > 0f)
                finalDmg *= 0.36f;                             // 玄铁金身：物理直伤减免 64%（持续墨焰真伤可完全穿透！）
            if (!isTrueDot && e.StoneSkinTimer > 0f)
                finalDmg *= 0.70f;                             // 青石傀儡石肤：减直伤 30%
            if (!isTrueDot && (e.Affixes & EnemyAffixFlags.Ironhide) != 0)
                finalDmg *= 0.76f;                             // 坚甲词缀：减直伤 24%
            if (!isTrueDot && e.FrenzyHitsLeft > 0)
                finalDmg *= 0.68f;                             // 嗜血四连袭：疾影扑击减免 32% 直击，唯有霸体反震无视闪避直击要害！
            if (e.ShieldBreakWeakTimer > 0f)
                finalDmg *= 1.55f;                             // 破盾虚弱期间额外受伤害 +55%

            int dmg = Math.Max(1, (int)Math.Round(finalDmg));

            if (e.Shield > 0)
            {
                float effShred = isTrueDot ? Math.Min(shieldShredMult, 0.35f) : shieldShredMult;
                long shieldHit = Math.Max(1L, (long)Math.Round((double)dmg * effShred));
                e.Shield = Math.Max(0L, e.Shield - shieldHit);
                if (e.Shield <= 0)
                {
                    e.IsTelegraphing = false;
                    e.BossSkillInterruptible = false;
                    e.ActiveBossSkill = BossSkillKind.None;
                    e.StunTimer = Math.Max(e.StunTimer, 1.15f);
                    e.ShieldBreakWeakTimer = 3.6f;
                    e.SpecialCooldown = Math.Max(e.SpecialCooldown, 5.8f);
                    LastBossShieldBreaks++;
                    Emit(new BattleEvent
                    {
                        Type = BattleEventType.BossMechanicState,
                        TargetId = e.Id,
                        IntParam = 1,
                        FloatParam = e.ShieldBreakWeakTimer
                    });
                }
            }

            // 秘境阶段阀（红晶矿渊 4 阶护晶爆喷 & 玄影剑宗半血剑意护体）：确保高战玩家也能体验完整 4 次爆晶喷泉与转阶段爽感，绝不 0.1s 蒸发！
            if (e.CrystalGateLockTimer > 0f)
            {
                // 破阶爆晶演出顿帧窗口内仅飘伤害数字不提前击穿下一阶
                if (Mode != BattleMode.MainCampaign && dmg > 0)
                    DungeonDamageDealt += dmg;
                if (emitDamageEvent)
                {
                    Emit(new BattleEvent
                    {
                        Type = BattleEventType.DamageDealt,
                        TargetId = e.Id,
                        IntParam = dmg,
                        BoolParam = isCrit,
                        BoolParam2 = false
                    });
                }
                return dmg;
            }

            long nextHp = Math.Max(0L, e.Hp - dmg);
            if (e.CrystalStageGatesLeft > 0 && e.MaxHp > 0)
            {
                if (e.ArtKey == "Enemies/dg_crystal_vein")
                {
                    long gateHp = Math.Max(1L, e.MaxHp * e.CrystalStageGatesLeft / 4L);
                    if (nextHp <= gateHp)
                    {
                        nextHp = gateHp;
                        int stageCleared = 4 - e.CrystalStageGatesLeft; // 1, 2, 3
                        e.CrystalStageGatesLeft--;
                        e.CrystalGateLockTimer = 0.30f;
                        DungeonMilestonesCleared = Math.Max(DungeonMilestonesCleared, stageCleared);
                        DungeonSubWave = Math.Min(4, stageCleared + 1);
                        Emit(new BattleEvent
                        {
                            Type = BattleEventType.DungeonMilestone,
                            TargetId = e.Id,
                            IntParam = stageCleared,
                            IntParam2 = Math.Max(1, DungeonFloor)
                        });
                    }
                }
                else if (e.ArtKey == "Enemies/dg_mirror_swordsman")
                {
                    long halfHp = Math.Max(1L, e.MaxHp / 2L);
                    if (nextHp <= halfHp)
                    {
                        nextHp = halfHp;
                        e.CrystalStageGatesLeft = 0;
                        e.CrystalGateLockTimer = 0.28f;
                        e.ShieldMax = Math.Max(100L, (long)Math.Round(e.MaxHp * 0.22));
                        e.Shield = e.ShieldMax;
                        DungeonMilestonesCleared = 1;
                        Emit(new BattleEvent
                        {
                            Type = BattleEventType.BossMechanicState,
                            TargetId = e.Id,
                            IntParam = 0,
                            FloatParam = e.Shield
                        });
                        Emit(new BattleEvent
                        {
                            Type = BattleEventType.DungeonMilestone,
                            TargetId = e.Id,
                            IntParam = 50,
                            IntParam2 = Math.Max(1, DungeonFloor)
                        });
                    }
                }
            }

            e.Hp = nextHp;
            if (e.Hp <= 0 && e.ArtKey == "Enemies/dg_crystal_vein")
            {
                DungeonMilestonesCleared = 4;
                Emit(new BattleEvent
                {
                    Type = BattleEventType.DungeonMilestone,
                    TargetId = e.Id,
                    IntParam = 4,
                    IntParam2 = Math.Max(1, DungeonFloor)
                });
            }
            if (Mode != BattleMode.MainCampaign && dmg > 0)
                DungeonDamageDealt += dmg;

            if (emitDamageEvent)
            {
                Emit(new BattleEvent
                {
                    Type = BattleEventType.DamageDealt,
                    TargetId = e.Id,
                    IntParam = dmg,
                    BoolParam = isCrit,
                    BoolParam2 = false
                });
            }

            if (e.Dead)
                OnEnemyKilled(e);
            else if (!isTrueDot && _thornsReflectCd <= 0f && HeroHp > 1
                     && (e.ThornsTimer > 0f || (e.Affixes & EnemyAffixFlags.Thorns) != 0))
            {
                // 寒霜荆棘 / 荆棘词缀：温和反伤（带 0.55s 防多段瞬秒节流，护盾优先吸收）
                _thornsReflectCd = 0.55f;
                int reflectDmg = Math.Clamp((int)Math.Round(dmg * 0.06f), 2, Math.Max(6, (int)Math.Round(Stats.MaxHp * 0.035f)));
                ApplyDamageToHero(reflectDmg, e.Id, false);
            }

            return dmg;
        }

        void FireEnemyBasicAttack(EnemyUnit e, float damageScale = 1.0f, EnemyProjectileKind? overrideProj = null)
        {
            var def = EnemyCatalog.Get(e.Type);
            e.AttackTimer = e.AttackInterval;
            float defDr = SimBalance.CalcDefenseReduction(Stats.Defense, StageIndex);
            int dmg = Math.Max(3, (int)Math.Round(e.Attack * damageScale * (1f - defDr)));
            float windup = def.Windup > 0f ? def.Windup : 0.28f;
            var proj = overrideProj ?? e.Projectile;
            bool isProj = proj != EnemyProjectileKind.None;
            float dist = Math.Max(0.4f, e.X - HeroX);
            float projSpd = Math.Max(4.8f, e.ProjectileSpeed > 0f ? e.ProjectileSpeed : 8.5f);
            float travel = isProj ? Math.Clamp(dist / projSpd, 0.16f, 0.52f) : 0f;
            int shots = Math.Clamp(e.BurstCount, 1, 2);
            bool isVamp = (e.Affixes & EnemyAffixFlags.Vampiric) != 0;

            Emit(new BattleEvent
            {
                Type = BattleEventType.EnemyAttackStart,
                TargetId = e.Id,
                IntParam = (int)e.Type,
                IntParam2 = (int)proj,
                FloatParam = windup,
                FloatParam2 = travel,
                BoolParam = isProj,
                BoolParam2 = shots > 1
            });

            _pendingEnemyStrikes.Add(new PendingEnemyStrike
            {
                EnemyId = e.Id,
                Type = e.Type,
                Projectile = proj,
                IsProjectile = isProj,
                IsVampiric = isVamp,
                Delay = windup + travel,
                Damage = dmg
            });

            if (shots > 1)
            {
                _pendingEnemyStrikes.Add(new PendingEnemyStrike
                {
                    EnemyId = e.Id,
                    Type = e.Type,
                    Projectile = proj,
                    IsProjectile = isProj,
                    IsVampiric = isVamp,
                    Delay = windup + travel + 0.15f,
                    Damage = Math.Max(2, (int)Math.Round(dmg * 0.78f))
                });
            }
        }

        void TickEnemyCombat(float dt)
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead) continue;

                if (e.VulnerableTimer > 0f) e.VulnerableTimer = Math.Max(0f, e.VulnerableTimer - dt);
                if (e.CrystalGateLockTimer > 0f) e.CrystalGateLockTimer = Math.Max(0f, e.CrystalGateLockTimer - dt);
                if (e.ShieldBreakWeakTimer > 0f) e.ShieldBreakWeakTimer = Math.Max(0f, e.ShieldBreakWeakTimer - dt);
                if (e.IronArmorTimer > 0f) e.IronArmorTimer = Math.Max(0f, e.IronArmorTimer - dt);
                if (e.StoneSkinTimer > 0f) e.StoneSkinTimer = Math.Max(0f, e.StoneSkinTimer - dt);
                if (e.ThornsTimer > 0f) e.ThornsTimer = Math.Max(0f, e.ThornsTimer - dt);

                // 墨风流派「墨焰灼烧」持续真实伤害（无视玄铁金身并享 +55% 蚀甲穿透）
                if (e.BurnStacks > 0 && e.BurnTimer > 0f)
                {
                    e.BurnTimer = Math.Max(0f, e.BurnTimer - dt);
                    e.BurnTickTimer -= dt;
                    if (e.BurnTickTimer <= 0f)
                    {
                        e.BurnTickTimer = 0.65f;
                        float ironPen = e.IronArmorTimer > 0f ? 1.55f : 1.0f;
                        int tickRaw = Math.Max(1, (int)Math.Round(Stats.Attack * 0.24f * e.BurnStacks * ironPen));
                        int tickDealt = ApplyDamageToEnemy(e, tickRaw, isCrit: false, isTrueDot: true, shieldShredMult: 0.25f, emitDamageEvent: false);
                        Emit(new BattleEvent { Type = BattleEventType.BurnTick, TargetId = e.Id, IntParam = tickDealt, FloatParam = e.BurnStacks });
                        if (e.Dead) continue;
                    }
                    if (e.BurnTimer <= 0f) e.BurnStacks = 0;
                }

                // 首领已落地的持续毒潭/危域独立结算（即使首领被控或走位，已展开的地表毒阵仍按节拍跳伤）
                if (e.HazardPoolTimer > 0f)
                {
                    e.HazardPoolTimer = Math.Max(0f, e.HazardPoolTimer - dt);
                    e.HazardPoolTickTimer -= dt;
                    if (e.HazardPoolTickTimer <= 0f)
                    {
                        e.HazardPoolTickTimer = 0.95f;
                        int hDmg = Math.Max(4, e.HazardPoolDmg);
                        ApplyDamageToHero(hDmg, e.Id, false);
                        Emit(new BattleEvent
                        {
                            Type = BattleEventType.BossHazardTick,
                            TargetId = e.Id,
                            IntParam = hDmg,
                            IntParam2 = (int)BossSkillKind.VenomPool
                        });
                    }
                }

                if (e.StunTimer > 0f)
                {
                    e.StunTimer = Math.Max(0f, e.StunTimer - dt);
                    continue; // 眩晕状态暂停攻击与蓄力
                }
                if (e.IsDummy) continue;

                // 再生词缀（未被灼烧/眩晕时每 2.6s 回血 4.5%）
                if ((e.Affixes & EnemyAffixFlags.Regen) != 0 && e.BurnStacks == 0 && e.Hp < e.MaxHp)
                {
                    e.RegenTimer -= dt;
                    if (e.RegenTimer <= 0f)
                    {
                        e.RegenTimer = 2.6f;
                        long healAmt = Math.Max(8L, (long)Math.Round(e.MaxHp * 0.045));
                        e.Hp = Math.Min(e.MaxHp, e.Hp + healAmt);
                    }
                }

                // 职能小怪主动特性：青石傀儡石肤 / 招魂祭司后排回血套盾
                if (!e.IsBoss)
                {
                    if (e.Type == EnemyArchetype.StoneGolem)
                    {
                        e.SupportCooldown -= dt;
                        if (e.SupportCooldown <= 0f && e.X <= MaxVisibleCombatX)
                        {
                            e.StoneSkinTimer = 3.2f;
                            e.SupportCooldown = 7.5f;
                            Emit(new BattleEvent { Type = BattleEventType.EnemySupportCast, TargetId = e.Id, IntParam = e.Id, IntParam2 = 1, FloatParam = 3.2f });
                        }
                    }
                    else if (e.Type == EnemyArchetype.SoulShaman && e.X <= MaxVisibleCombatX)
                    {
                        e.SupportCooldown -= dt;
                        if (e.SupportCooldown <= 0f)
                        {
                            EnemyUnit injured = null;
                            float lowestPct = 0.96f;
                            for (int k = 0; k < Enemies.Count; k++)
                            {
                                var ally = Enemies[k];
                                if (ally.Dead || ally.Id == e.Id || ally.IsDummy) continue;
                                float pct = ally.MaxHp > 0 ? (float)((double)ally.Hp / ally.MaxHp) : 1f;
                                if (pct < lowestPct) { lowestPct = pct; injured = ally; }
                            }
                            if (injured != null)
                            {
                                e.SupportCooldown = 4.2f;
                                long heal = Math.Max(14L, (long)Math.Round(injured.MaxHp * 0.14));
                                injured.Hp = Math.Min(injured.MaxHp, injured.Hp + heal);
                                Emit(new BattleEvent { Type = BattleEventType.EnemySupportCast, TargetId = injured.Id, IntParam = e.Id, IntParam2 = 0, FloatParam = (float)Math.Min(heal, int.MaxValue) });
                            }
                            else
                            {
                                e.SupportCooldown = 1.2f;
                            }
                        }
                    }
                }

                if (e.IsBoss)
                {
                    if (TickBossMultiSkill(e, dt))
                        continue;
                }

                if (e.X <= MaxVisibleCombatX && e.X - HeroX <= e.AttackRange + 0.15f)
                {
                    e.AttackTimer -= dt;
                    if (e.AttackTimer <= 0f)
                        FireEnemyBasicAttack(e);
                }
            }
        }

        /// <summary>
        /// 6 大首领多技能轮换与地面妖纹预警引擎（返回 true 表示当前帧处于连招/蓄力态，跳过普通平 A）：
        /// 每一位首领均拥有 2~3 套特色技能轮换 + 清晰地面预警圈 + 流派反制/眩晕破招窗口！
        /// </summary>
        bool TickBossMultiSkill(EnemyUnit e, float dt)
        {
            // (1) 若正在蓄力预警中：推进蓄力倒计时并在归零瞬间结算对应技能爆发
            if (e.IsTelegraphing)
            {
                e.SpecialTelegraphTimer -= dt;
                if (e.SpecialTelegraphTimer <= 0f)
                {
                    var skill = e.ActiveBossSkill;
                    e.IsTelegraphing = false;
                    e.BossSkillInterruptible = false;
                    e.ActiveBossSkill = BossSkillKind.None;
                    ResolveBossSkillCast(e, skill);
                }
                return true;
            }

            // (2) 血影妖狼王「嗜血四连袭」高速连扑执行段
            if (e.FrenzyHitsLeft > 0)
            {
                e.FrenzyHitTimer -= dt;
                if (e.FrenzyHitTimer <= 0f)
                {
                    e.FrenzyHitsLeft--;
                    e.FrenzyHitTimer = 0.40f;
                    float defDr = SimBalance.CalcDefenseReduction(Stats.Defense, StageIndex);
                    int fDmg = Math.Max(6, (int)Math.Round(e.Attack * 1.05f * (1f - defDr)));
                    Emit(new BattleEvent
                    {
                        Type = BattleEventType.EnemyAttackStart,
                        TargetId = e.Id,
                        IntParam = (int)e.Type,
                        FloatParam = 0.16f,
                        BoolParam = false
                    });
                    _pendingEnemyStrikes.Add(new PendingEnemyStrike
                    {
                        EnemyId = e.Id,
                        Type = e.Type,
                        Delay = 0.16f,
                        Damage = fDmg
                    });
                }
                return true;
            }

            // (3) 九幽焚天魔尊半血二阶段狂暴检查（仙盟魔尊亦会在剩余 ≤15s 触发二阶段！）
            if (e.BossMechanic == BossMechanicKind.InfernoPhase && !e.Phase2Triggered)
            {
                bool hitHalfHp = Mode != BattleMode.DungeonGuildBoss && e.Hp <= (e.MaxHp >> 1);
                bool raidPhase2 = Mode == BattleMode.DungeonGuildBoss && DungeonTimerLeft <= 15f;
                if (hitHalfHp || raidPhase2)
                {
                    e.Phase2Triggered = true;
                    e.ShieldMax = Math.Max(280L, (long)Math.Round(Math.Min(e.MaxHp, 100_000_000_000L) * 0.24));
                    e.Shield = e.ShieldMax;
                    e.AttackInterval = Math.Max(0.95f, e.AttackInterval * 0.80f);
                    e.SpecialCooldown = Math.Min(e.SpecialCooldown, 1.4f);
                    Emit(new BattleEvent { Type = BattleEventType.BossMechanicState, TargetId = e.Id, IntParam = 6, FloatParam = (float)Math.Min(e.ShieldMax, int.MaxValue) });
                }
            }

            // (4) 推进技能冷却，到达施放条件时按 BossSkillStep 轮换 2~3 套招牌绝技！
            e.SpecialCooldown -= dt;
            if (e.SpecialCooldown > 0f) return false;

            bool inReach = e.IsRanged ? (e.X <= MaxVisibleCombatX) : (e.X - HeroX <= e.AttackRange + 0.65f);
            if (!inReach) return false;

            int step = e.BossSkillStep++;
            switch (e.BossMechanic)
            {
                case BossMechanicKind.MoltenShield: // 炎魔牛王：炎魔护盾+熔岩裂地爆柱 ↔ 烈焰践踏波
                    if (step % 2 == 0)
                    {
                        if (e.Shield <= 0)
                        {
                            e.ShieldMax = Math.Max(260L, (long)Math.Round(e.MaxHp * 0.30));
                            e.Shield = e.ShieldMax;
                            Emit(new BattleEvent { Type = BattleEventType.BossMechanicState, TargetId = e.Id, IntParam = 0, FloatParam = (float)Math.Min(e.ShieldMax, int.MaxValue) });
                        }
                        StartBossTelegraph(e, BossSkillKind.MoltenSlam, 0.90f, interruptible: false);
                    }
                    else
                    {
                        StartBossTelegraph(e, BossSkillKind.FlameStompWave, 0.95f, interruptible: false);
                    }
                    return true;

                case BossMechanicKind.IronArmor: // 玄甲石魔将：玄铁金身 ↔ 镇岳巨盾冲撞（保留首回合必开玄铁金身保墨风克制！）
                    if (step % 2 == 0)
                    {
                        e.IronArmorTimer = 4.6f;
                        e.SpecialCooldown = 3.8f;
                        Emit(new BattleEvent { Type = BattleEventType.BossMechanicState, TargetId = e.Id, IntParam = 2, FloatParam = e.IronArmorTimer });
                        return false;
                    }
                    else
                    {
                        StartBossTelegraph(e, BossSkillKind.ShieldCharge, 1.05f, interruptible: false);
                        return true;
                    }

                case BossMechanicKind.FrenzyAssault: // 血影妖狼王：嗜血四连袭 ↔ 血月十字扑杀（首回合必放四连袭保霸体反震克制！）
                    if (step % 2 == 0)
                    {
                        e.FrenzyHitsLeft = 4;
                        e.FrenzyHitTimer = 0.14f;
                        e.SpecialCooldown = 4.6f;
                        Emit(new BattleEvent { Type = BattleEventType.BossMechanicState, TargetId = e.Id, IntParam = 3, FloatParam = 4f });
                        return true;
                    }
                    else
                    {
                        StartBossTelegraph(e, BossSkillKind.BloodLeapClaw, 0.92f, interruptible: false);
                        return true;
                    }

                case BossMechanicKind.VenomSummon: // 白骨毒巫王：可打断冥毒唤骨咏唱 ↔ 腐骨毒潭阵
                    if (step % 2 == 0)
                    {
                        StartBossTelegraph(e, BossSkillKind.VenomRitualChannel, 1.35f, interruptible: true);
                    }
                    else
                    {
                        StartBossTelegraph(e, BossSkillKind.VenomPool, 0.95f, interruptible: false);
                    }
                    return true;

                case BossMechanicKind.FrostThorns: // 玄冰剑傀主：寒霜荆棘+万冰御剑齐射 ↔ 极寒碎冰环
                    if (step % 2 == 0)
                    {
                        if (e.ThornsTimer <= 0f)
                        {
                            e.ThornsTimer = 4.2f;
                            Emit(new BattleEvent { Type = BattleEventType.BossMechanicState, TargetId = e.Id, IntParam = 5, FloatParam = e.ThornsTimer });
                        }
                        StartBossTelegraph(e, BossSkillKind.FrostSwordVolley, 0.95f, interruptible: false);
                    }
                    else
                    {
                        StartBossTelegraph(e, BossSkillKind.FrostNova, 1.05f, interruptible: false);
                    }
                    return true;

                default: // 九幽焚天魔尊：九幽陨火连轰 ↔ 焚天魔月斩（二阶段冷却更急促！）
                    if (step % 2 == 0)
                        StartBossTelegraph(e, BossSkillKind.MeteorBarrage, e.Phase2Triggered ? 0.92f : 1.12f, interruptible: false);
                    else
                        StartBossTelegraph(e, BossSkillKind.InfernoDemonSlash, e.Phase2Triggered ? 0.88f : 1.05f, interruptible: false);
                    return true;
            }
        }

        void StartBossTelegraph(EnemyUnit e, BossSkillKind skill, float duration, bool interruptible)
        {
            e.IsTelegraphing = true;
            e.ActiveBossSkill = skill;
            e.BossSkillInterruptible = interruptible;
            e.SpecialChargeDuration = duration;
            e.SpecialTelegraphTimer = duration;
            Emit(new BattleEvent
            {
                Type = BattleEventType.BossTelegraph,
                TargetId = e.Id,
                IntParam = (int)skill,
                FloatParam = duration,
                BoolParam = interruptible
            });
        }

        void ResolveBossSkillCast(EnemyUnit e, BossSkillKind skill)
        {
            float defDr = SimBalance.CalcDefenseReduction(Stats.Defense, StageIndex);
            float phaseCdMult = e.Phase2Triggered ? 0.78f : 1.0f;

            switch (skill)
            {
                case BossSkillKind.MoltenSlam:
                {
                    e.SpecialCooldown = 4.8f;
                    int rawSlam = Math.Max((int)Math.Round(e.Attack * 2.5f), (int)Math.Round(Stats.MaxHp * 0.36f));
                    int slamDmg = Math.Max(16, (int)Math.Round(rawSlam * (1f - defDr * 0.22f)));
                    Emit(new BattleEvent { Type = BattleEventType.BossSlam, TargetId = e.Id, IntParam = (int)skill });
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = slamDmg });
                    ApplyDamageToHero(slamDmg, e.Id, true);
                    break;
                }
                case BossSkillKind.FlameStompWave:
                {
                    e.SpecialCooldown = 4.8f;
                    int dmg = Math.Max(14, (int)Math.Round(e.Attack * 1.95f * (1f - defDr * 0.35f)));
                    Emit(new BattleEvent { Type = BattleEventType.BossSlam, TargetId = e.Id, IntParam = (int)skill });
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = dmg });
                    ApplyDamageToHero(dmg, e.Id, true);
                    break;
                }
                case BossSkillKind.ShieldCharge:
                case BossSkillKind.BronzeQuake:
                {
                    e.SpecialCooldown = 3.2f;
                    int dmg = Math.Max(14, (int)Math.Round(e.Attack * 2.05f * (1f - defDr * 0.35f)));
                    Emit(new BattleEvent { Type = BattleEventType.BossSlam, TargetId = e.Id, IntParam = (int)skill });
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = dmg });
                    ApplyDamageToHero(dmg, e.Id, true);
                    break;
                }
                case BossSkillKind.BloodLeapClaw:
                {
                    e.SpecialCooldown = 4.4f;
                    int dmg = Math.Max(14, (int)Math.Round(e.Attack * 1.95f * (1f - defDr * 0.38f)));
                    long heal = Math.Max(20L, (long)Math.Round(e.MaxHp * 0.025));
                    e.Hp = Math.Min(e.MaxHp, e.Hp + heal);
                    Emit(new BattleEvent { Type = BattleEventType.BossSlam, TargetId = e.Id, IntParam = (int)skill });
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = dmg });
                    ApplyDamageToHero(dmg, e.Id, true);
                    break;
                }
                case BossSkillKind.VenomRitualChannel:
                {
                    e.SpecialCooldown = 5.4f;
                    int liveSummons = 0;
                    for (int k = 0; k < Enemies.Count; k++)
                        if (!Enemies[k].Dead && Enemies[k].IsSummon) liveSummons++;
                    int toSpawn = Math.Max(0, 2 - liveSummons);
                    for (int s = 0; s < toSpawn; s++)
                    {
                        var mType = s == 0 ? EnemyArchetype.Goblin : EnemyArchetype.BoneSpearman;
                        var add = CreateEnemy(mType, SimBalance.StageMobScale(StageIndex) * 0.58f,
                            Math.Min(MaxVisibleCombatX - 0.15f, e.X - 0.55f + s * 0.45f),
                            SimBalance.StageEnemyAtkScale(StageIndex) * 0.65f);
                        add.IsSummon = true;
                        add.Name = "白骨召卒";
                        Enemies.Add(add);
                    }
                    long healAmt = Math.Max(30L, (long)Math.Round(e.MaxHp * 0.052));
                    e.Hp = Math.Min(e.MaxHp, e.Hp + healAmt);
                    Emit(new BattleEvent { Type = BattleEventType.BossMechanicState, TargetId = e.Id, IntParam = 4, FloatParam = (float)Math.Min(healAmt, int.MaxValue) });
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = (float)Math.Min(healAmt, int.MaxValue) });
                    break;
                }
                case BossSkillKind.VenomPool:
                {
                    e.SpecialCooldown = 5.0f;
                    e.HazardPoolTimer = 3.8f;
                    e.HazardPoolTickTimer = 0.25f;
                    e.HazardPoolDmg = Math.Max(8, (int)Math.Round(e.Attack * 0.62f * (1f - defDr * 0.45f)));
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = e.HazardPoolTimer });
                    break;
                }
                case BossSkillKind.FrostSwordVolley:
                {
                    e.SpecialCooldown = 4.6f;
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = 3f });
                    for (int k = 0; k < 3; k++)
                    {
                        int dmg = Math.Max(8, (int)Math.Round(e.Attack * 0.80f * (1f - defDr * 0.40f)));
                        _pendingEnemyStrikes.Add(new PendingEnemyStrike
                        {
                            EnemyId = e.Id,
                            Type = e.Type,
                            Projectile = EnemyProjectileKind.FrostBlade,
                            IsProjectile = true,
                            Delay = 0.16f + k * 0.14f,
                            Damage = dmg
                        });
                    }
                    break;
                }
                case BossSkillKind.FrostNova:
                {
                    e.SpecialCooldown = 4.8f;
                    int dmg = Math.Max(14, (int)Math.Round(e.Attack * 1.98f * (1f - defDr * 0.35f)));
                    Emit(new BattleEvent { Type = BattleEventType.BossSlam, TargetId = e.Id, IntParam = (int)skill });
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = dmg });
                    ApplyDamageToHero(dmg, e.Id, true);
                    break;
                }
                case BossSkillKind.MeteorBarrage:
                {
                    e.SpecialCooldown = 4.8f * phaseCdMult;
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = 3f });
                    for (int k = 0; k < 3; k++)
                    {
                        int dmg = Math.Max(10, (int)Math.Round(e.Attack * 0.90f * (1f - defDr * 0.38f)));
                        _pendingEnemyStrikes.Add(new PendingEnemyStrike
                        {
                            EnemyId = e.Id,
                            Type = e.Type,
                            Projectile = EnemyProjectileKind.InfernoMeteor,
                            IsProjectile = true,
                            Delay = 0.20f + k * 0.22f,
                            Damage = dmg
                        });
                    }
                    break;
                }
                case BossSkillKind.InfernoDemonSlash:
                {
                    e.SpecialCooldown = 4.8f * phaseCdMult;
                    int dmg = Math.Max(18, (int)Math.Round(e.Attack * 2.25f * (1f - defDr * 0.28f)));
                    Emit(new BattleEvent { Type = BattleEventType.BossSlam, TargetId = e.Id, IntParam = (int)skill });
                    Emit(new BattleEvent { Type = BattleEventType.BossSkillCast, TargetId = e.Id, IntParam = (int)skill, FloatParam = dmg });
                    ApplyDamageToHero(dmg, e.Id, true);
                    break;
                }
            }
        }

        void TickPendingEnemyStrikes(float dt)
        {
            for (int i = _pendingEnemyStrikes.Count - 1; i >= 0; i--)
            {
                var ps = _pendingEnemyStrikes[i];
                ps.Delay -= dt;
                if (ps.Delay <= 0f)
                {
                    _pendingEnemyStrikes.RemoveAt(i);
                    EnemyUnit attacker = null;
                    for (int k = 0; k < Enemies.Count; k++)
                    {
                        if (Enemies[k].Id == ps.EnemyId) { attacker = Enemies[k]; break; }
                    }
                    // 已射出的空中弹道不受施法者死亡取消；近战挥击若施法者被击杀或打断则取消
                    if (!ps.IsProjectile && (attacker == null || attacker.Dead || attacker.StunTimer > 0f))
                        continue;
                    if (Phase == BattlePhase.Fighting || Phase == BattlePhase.BossFight || (ps.IsProjectile && Phase == BattlePhase.Running))
                    {
                        ApplyDamageToHero(ps.Damage, ps.EnemyId, false);
                        if (ps.IsVampiric && attacker != null && !attacker.Dead)
                        {
                            int vampHeal = Math.Max(8, (int)Math.Round(ps.Damage * 0.55f));
                            attacker.Hp = Math.Min(attacker.MaxHp, attacker.Hp + vampHeal);
                        }
                    }
                }
                else
                {
                    _pendingEnemyStrikes[i] = ps;
                }
            }
        }

        void ApplyDamageToHero(int dmg, int attackerId, bool isCrit)
        {
            int remain = dmg;
            if (HeroShield > 0)
            {
                int absorb = Math.Min(HeroShield, remain);
                HeroShield -= absorb;
                remain -= absorb;
                bool broken = HeroShield <= 0;
                if (broken) HeroShieldTimer = 0f;
                Emit(new BattleEvent
                {
                    Type = BattleEventType.HeroShieldHit,
                    TargetId = attackerId,
                    IntParam = absorb,
                    BoolParam = broken
                });
            }
            HeroHp = Math.Max(0, HeroHp - remain);
            AddRage(6f);
            Emit(new BattleEvent
            {
                Type = BattleEventType.DamageDealt,
                TargetId = attackerId,
                IntParam = dmg,
                BoolParam = isCrit,
                BoolParam2 = true
            });

            // 霸体流派（Spec 2）：受击立即触发「玄甲反震」，将高频狂攻反杀成高额震波反伤并回怒！
            if (HeroHp > 0 && ActiveSpecIndex == 2 && BulwarkReflectCooldown <= 0f)
            {
                EnemyUnit atkUnit = null;
                for (int k = 0; k < Enemies.Count; k++)
                {
                    if (Enemies[k].Id == attackerId) { atkUnit = Enemies[k]; break; }
                }
                if (atkUnit != null && !atkUnit.Dead && !atkUnit.IsDummy)
                {
                    BulwarkReflectCooldown = 0.20f;
                    bool inFrenzyWindow = atkUnit.FrenzyHitsLeft > 0
                                       || (atkUnit.IsBoss && atkUnit.BossMechanic == BossMechanicKind.FrenzyAssault && atkUnit.SpecialCooldown >= 5.9f);
                    float frenzyBonus = inFrenzyWindow ? 4.45f : 1.0f;
                    int refRaw = Math.Max(16, (int)Math.Round((Stats.Defense * 6.8f + Stats.Attack * 1.65f) * frenzyBonus));
                    int refDealt = ApplyDamageToEnemy(atkUnit, refRaw, isCrit: true, isTrueDot: true, shieldShredMult: 0.45f, emitDamageEvent: false);
                    AddRage(5f);
                    LastSpecProcCount++;
                    Emit(new BattleEvent { Type = BattleEventType.SpecProc, TargetId = atkUnit.Id, IntParam = 2, FloatParam = refDealt });
                }
            }

            if (HeroHp <= 0)
            {
                Phase = BattlePhase.Defeated;
                _phaseTimer = 1.6f;
            }
        }

        void OnEnemyKilled(EnemyUnit e)
        {
            TotalKills++;
            // 赤焰力士阵亡熔火自爆溅射（紧贴主角时触发轻微炙伤 + 爆发特效）
            if (e.Type == EnemyArchetype.FlameBrute && !e.IsDummy && e.X - HeroX <= 2.35f && HeroHp > 1)
            {
                float defDr = SimBalance.CalcDefenseReduction(Stats.Defense, StageIndex);
                int blast = Math.Max(4, (int)Math.Round(e.Attack * 0.62f * (1f - defDr)));
                Emit(new BattleEvent { Type = BattleEventType.EnemySupportCast, TargetId = e.Id, IntParam = (int)e.Type, IntParam2 = 2, FloatParam = blast });
                ApplyDamageToHero(blast, e.Id, false);
            }

            // 对标《无尽宝藏》《英雄没有闪》铜钱收敛产出曲线：前期克制（第1关小怪4/首领55），中后期温和增长防后期百万铜钱通胀
            float goldStageFactor = 1f + (StageIndex - 1) * 0.42f;
            int goldDrop = e.IsSummon ? 0
                : e.IsBoss
                    ? Math.Max(55, (int)Math.Round(55f * goldStageFactor))
                    : (e.IsElite
                        ? Math.Max(14, (int)Math.Round(14f * goldStageFactor))
                        : Math.Max(4, (int)Math.Round(4f * goldStageFactor)));
            if (goldDrop > 0) Gold += goldDrop;
            // 主线小怪受魂晶技能增幅时：经验倍数 = 魂晶消耗倍数（1:1 对齐《无尽宝藏》经验倍数）
            int activeSkillMult = (Mode == BattleMode.MainCampaign && !e.IsBoss && _soulEmpowerTimer > 0f && ActiveSoulSkillMult > 0)
                ? ActiveSoulSkillMult
                : 0;
            if (!e.IsSummon)
            {
                int baseExp = e.IsBoss ? 85 : (e.IsElite ? 24 : 10);
                int expGain = (!e.IsBoss && activeSkillMult > 1) ? baseExp * activeSkillMult : baseExp;
                GainExp(expGain);
            }

            Emit(new BattleEvent
            {
                Type = BattleEventType.EnemyDied,
                TargetId = e.Id,
                IntParam = goldDrop,
                IntParam2 = (int)e.Type,
                BoolParam = e.IsBoss,
                BoolParam2 = e.IsElite && !e.IsSummon
            });

            if (Mode != BattleMode.MainCampaign || e.IsSummon)
                return;

            // 三阶段递减爆装节奏（对齐《无尽宝藏》《英雄没有闪》《寻道大千》）：
            // - 前期（St.1~3 且未满 8 槽）较快爽感填槽；中期（St.4~10）明显放慢；后期（St.11+）长线更慢重策略；
            // - 掉落冷却严格按真实时间走表，不受 2× 倍速压缩；普通小怪主产魂晶/经验/铜钱，关底妖王 100% 必掉核心高品装！
            SimBalance.GetLootPacingParams(
                StageIndex, EquippedSlotCount,
                out float mobDropCd, out float mobDropChance,
                out float eliteDropCd, out float eliteDropChance,
                out _, out _);

            int drops = 0;
            bool forceFirstStarterArmor = false;
            if (e.IsBoss)
            {
                drops = 1;
                _dropCooldown = Math.Max(10.0f, mobDropCd * 0.55f);
            }
            else if (_firstDropGuaranteed && TotalKills >= 2)
            {
                drops = 1;
                forceFirstStarterArmor = true;
                _firstDropGuaranteed = false;
                _dropCooldown = Math.Min(mobDropCd, 7.5f);
            }
            else if (e.IsElite)
            {
                if (_dropCooldown <= 2.0f && _rng.NextDouble() < eliteDropChance)
                {
                    drops = 1;
                    _dropCooldown = eliteDropCd;
                }
            }
            else if (_dropCooldown <= 0f && _rng.NextDouble() < Math.Min(0.45, mobDropChance * Math.Clamp(LiveOpsDropRateMult, 0.5f, 2.5f)))
            {
                drops = 1;
                _dropCooldown = mobDropCd;
            }
            for (int d = 0; d < drops; d++)
            {
                EquipItem item;
                int soulUsed = 0;
                int extraDust = 0;
                if (forceFirstStarterArmor)
                {
                    item = CreatePresetItem(EquipSlot.Chest, Rarity.Uncommon, Math.Max(2, HeroLevel + 1), 1);
                }
                else
                {
                    // 1:1 对齐《无尽宝藏》掉落倍数（魂晶已在释放技能时扣除，此处绝不二次重复扣晶！）：
                    // - 免费普攻平 A 击杀（0 魂晶 / 关自动放技）：稳掉 1 件基础装，永不卡死进度；
                    // - 魂晶技能 M 倍增幅击杀：独立抽检 (1 + M) 次并叠加高品幸运，留最强 1 件，其余 M 件全化红晶喂养世界之树；
                    // - 首领击杀免费保底 2 选 1 + 品阶抬升。
                    soulUsed = e.IsBoss ? 0 : activeSkillMult;
                    int rolls = e.IsBoss ? 2 : (1 + soulUsed);
                    float catalystLuck = e.IsBoss ? 0.18f : SimBalance.GetSoulCatalystLuckBonus(soulUsed);
                    int boost = e.IsBoss ? 1 : 0;
                    int dustBefore = ArcaneDust;
                    EquipItem best = null;
                    for (int r = 0; r < rolls; r++)
                    {
                        var rolled = RollEquipDrop(boost, catalystLuck);
                        if (best == null) best = rolled;
                        else if (rolled.Power > best.Power)
                        {
                            SalvageItem(best, true);
                            best = rolled;
                        }
                        else
                        {
                            SalvageItem(rolled, true);
                        }
                    }
                    extraDust = Math.Max(0, ArcaneDust - dustBefore);
                    item = best;
                }
                float dropX = e.X + (d - (drops - 1) * 0.5f) * 0.55f;
                GroundLoots.Add(new GroundLoot
                {
                    Id = _nextId++,
                    Item = item,
                    X = dropX,
                    Age = 0f,
                    FromBoss = e.IsBoss
                });
                TotalDrops++;
                Emit(new BattleEvent
                {
                    Type = BattleEventType.LootDropped,
                    Item = item,
                    IntParam = soulUsed,
                    IntParam2 = extraDust,
                    FloatParam = dropX
                });
            }
        }

        void TickGroundLoots(float dt, float realDt)
        {
            if (_dropCooldown > 0f) _dropCooldown = Math.Max(0f, _dropCooldown - realDt);
            if (_modalGapTimer > 0f) _modalGapTimer = Math.Max(0f, _modalGapTimer - realDt);

            for (int i = GroundLoots.Count - 1; i >= 0; i--)
            {
                var g = GroundLoots[i];
                g.Age += dt;
                if (g.Age >= 1.15f)
                {
                    GroundLoots.RemoveAt(i);
                    ProcessCollectedLoot(g.Item, bypassAutoSalvage: false, fromSoulCrystal: false, fromBoss: g.FromBoss);
                }
            }

            if (ActiveModalLoot == null && _modalGapTimer <= 0f && PendingLoot.Count > 0)
            {
                ActiveModalLoot = PendingLoot.Dequeue();
                ActiveModalLootFromSoulCrystal = false;
                ActiveModalLootFromBoss = false;
                TotalModalPopups++;
                Emit(new BattleEvent { Type = BattleEventType.LootPending, Item = ActiveModalLoot });
            }
        }

        void ProcessCollectedLoot(EquipItem item, bool bypassAutoSalvage = false, bool fromSoulCrystal = false, bool fromBoss = false)
        {
            var cur = Equipped[(int)item.Slot];
            bool isEmptySlot = cur == null;
            int realPowerDelta = isEmptySlot ? item.Power : PreviewEquipPowerDelta(item);
            bool isBetter = isEmptySlot || realPowerDelta > 0;
            bool isRarityJump = !isEmptySlot && item.Rarity > cur.Rarity;
            bool isHighRarity = (int)item.Rarity >= MinKeepRarity;

            if (isBetter && AutoEquipBetter)
            {
                EquipDirect(item);
                return;
            }
            if (!bypassAutoSalvage && !isBetter && AutoSalvageWorse && !isHighRarity)
            {
                SalvageItem(item, true);
                return;
            }

            // 中后期被动小怪微涨过滤：非空槽、非妖王、非主动魂晶炼装、非升品/史诗以上的微弱白绿蓝装，不频繁弹窗打断战斗心流！
            if (!bypassAutoSalvage && !fromSoulCrystal && !fromBoss && !isEmptySlot && !isRarityJump && !isHighRarity && AutoSalvageWorse)
            {
                SimBalance.GetLootPacingParams(StageIndex, EquippedSlotCount, out _, out _, out _, out _, out _, out float minGain);
                float gainRatio = cur.Power > 0 ? (float)(item.Power - cur.Power) / cur.Power : 1f;
                if (gainRatio < minGain)
                {
                    SalvageItem(item, true);
                    return;
                }
            }

            bool immediate = fromSoulCrystal || fromBoss || bypassAutoSalvage;
            if (ActiveModalLoot == null && (_modalGapTimer <= 0f || immediate))
            {
                ActiveModalLoot = item;
                ActiveModalLootFromSoulCrystal = fromSoulCrystal;
                ActiveModalLootFromBoss = fromBoss;
                TotalModalPopups++;
                Emit(new BattleEvent { Type = BattleEventType.LootPending, Item = item });
            }
            else if (PendingLoot.Count < 1)
            {
                PendingLoot.Enqueue(item);
            }
            else
            {
                // 队列已满：只保留更高战力的 1 件待对比，其余静默化尘防连环弹窗折磨！
                var queued = PendingLoot.Peek();
                if (item.Power > queued.Power)
                {
                    PendingLoot.Dequeue();
                    SalvageItem(queued, true);
                    PendingLoot.Enqueue(item);
                }
                else
                {
                    SalvageItem(item, true);
                }
            }
        }

        public void ConfirmEquipActive()
        {
            if (ActiveModalLoot == null) return;
            var item = ActiveModalLoot;
            ActiveModalLoot = null;
            ActiveModalLootFromSoulCrystal = false;
            ActiveModalLootFromBoss = false;
            SimBalance.GetLootPacingParams(StageIndex, EquippedSlotCount, out _, out _, out _, out _, out float gapSec, out _);
            _modalGapTimer = gapSec;
            EquipDirect(item);
        }

        public void ConfirmSalvageActive()
        {
            if (ActiveModalLoot == null) return;
            var item = ActiveModalLoot;
            ActiveModalLoot = null;
            ActiveModalLootFromSoulCrystal = false;
            ActiveModalLootFromBoss = false;
            SimBalance.GetLootPacingParams(StageIndex, EquippedSlotCount, out _, out _, out _, out _, out float gapSec, out _);
            _modalGapTimer = gapSec;
            SalvageItem(item, false);
        }

        void TryPopNextModal()
        {
            if (PendingLoot.Count > 0)
            {
                ActiveModalLoot = PendingLoot.Dequeue();
                TotalModalPopups++;
                Emit(new BattleEvent { Type = BattleEventType.LootPending, Item = ActiveModalLoot });
            }
        }

        public void EquipDirect(EquipItem item)
        {
            int idx = (int)item.Slot;
            var old = Equipped[idx];
            int oldPower = Stats.TotalPower;
            Equipped[idx] = item;
            EquipVisualRevision++;
            if (old != null)
                SalvageItem(old, true);
            RecalcStats(false);
            Emit(new BattleEvent
            {
                Type = BattleEventType.EquipChanged,
                Item = item,
                IntParam = Stats.TotalPower - oldPower
            });
        }

        public void SalvageItem(EquipItem item, bool isAutoSalvage = false)
        {
            // 单一货币职责清晰分工：分解装备纯粹产出【红晶】（供世界之树升阶），不再双倍滥发铜钱导致一键强化通胀！
            int dust = SimBalance.SalvageDustByRarity[(int)item.Rarity] + Math.Min(45, item.Level / 2);
            ArcaneDust += dust;
            Emit(new BattleEvent
            {
                Type = BattleEventType.EquipSalvaged,
                Item = item,
                IntParam = dust,
                BoolParam = isAutoSalvage
            });
        }

        public bool TryUpgradeForge()
        {
            int cost = SimBalance.ForgeUpgradeCost(ForgeLevel);
            if (cost <= 0 || ArcaneDust < cost) return false;
            ArcaneDust -= cost;
            ForgeLevel++;
            Emit(new BattleEvent { Type = BattleEventType.ForgeUpgraded, IntParam = ForgeLevel });
            return true;
        }

        public EquipItem CraftLootFromFurnace()
        {
            var item = RollEquipDrop(0);
            DeliverCraftedLoot(item);
            return item;
        }

        public void DeliverCraftedLoot(EquipItem item, bool bypassAutoSalvage = false, bool fromSoulCrystal = true)
        {
            if (item == null) return;
            TotalDrops++;
            ProcessCollectedLoot(item, bypassAutoSalvage, fromSoulCrystal: fromSoulCrystal, fromBoss: false);
        }

        public void AddCurrencies(int goldDelta, int dustDelta)
        {
            Gold = Math.Max(0, Gold + goldDelta);
            ArcaneDust = Math.Max(0, ArcaneDust + dustDelta);
        }

        public void GrantBonusExp(int exp)
        {
            if (exp <= 0) return;
            HeroExp += exp;
            while (HeroExp >= HeroExpNeed)
            {
                HeroExp -= HeroExpNeed;
                HeroLevel++;
                RecalcStats(true);
                Emit(new BattleEvent { Type = BattleEventType.LevelUp, IntParam = HeroLevel });
            }
        }

        public void SetForgeLevel(int level)
        {
            ForgeLevel = Math.Clamp(level, 1, MetaConfig.MaxForgeLevel);
            Emit(new BattleEvent { Type = BattleEventType.ForgeUpgraded, IntParam = ForgeLevel });
        }

        public void SyncCurrenciesFromProfile(SaveData data)
        {
            if (data == null) return;
            data.EnsureArrayIntegrity();
            Gold = Math.Max(0, data.Currencies[(int)CurrencyType.Gold]);
            ArcaneDust = Math.Max(0, data.Currencies[(int)CurrencyType.ArcaneDust]);
        }

        public void RestoreFromSave(SaveData data)
        {
            if (data == null) return;
            data.EnsureArrayIntegrity();
            StageIndex = Math.Max(1, data.StageIndex);
            WaveInStage = Math.Clamp(data.WaveInStage, 0, WavesPerStage);
            HeroLevel = Math.Max(1, data.HeroLevel);
            HeroExp = Math.Max(0, data.HeroExp);
            ForgeLevel = Math.Clamp(data.ForgeLevel, 1, MetaConfig.MaxForgeLevel);
            ForgeEpicPity = Math.Max(0, data.ForgeEpicPity);
            ForgeLegPity = Math.Max(0, data.ForgeLegPity);
            TotalKills = Math.Max(0, data.TotalKills);
            TotalDrops = Math.Max(0, data.TotalDrops);
            Gold = Math.Max(0, data.Currencies[(int)CurrencyType.Gold]);
            ArcaneDust = Math.Max(0, data.Currencies[(int)CurrencyType.ArcaneDust]);

            bool hasAnyWeapon = false;
            for (int i = 0; i < 12; i++)
            {
                var eq = data.Equipped[i];
                // JsonUtility 可能把 null 数组元素反序列化成空对象（Id==0 且 Name 为空），需清理回 null
                if (eq != null && eq.Id == 0 && string.IsNullOrEmpty(eq.Name))
                    eq = null;
                Equipped[i] = eq;
                if (i == (int)EquipSlot.Weapon && eq != null) hasAnyWeapon = true;
            }
            if (!hasAnyWeapon)
                Equipped[(int)EquipSlot.Weapon] = CreatePresetItem(EquipSlot.Weapon, Rarity.Common, 1, 0);

            _firstDropGuaranteed = TotalDrops == 0;
            EquipVisualRevision++;
            // 清零全部瞬态战斗状态与缓存队列，杜绝 GM 清档或云档重载后残留旧弹道/冷却/护盾/待弹装备！
            Mode = BattleMode.MainCampaign;
            IsPaused = false;
            _savedCampaignStage = StageIndex;
            _savedCampaignWave = WaveInStage;
            _pendingStrikes.Clear();
            _pendingEnemyStrikes.Clear();
            _outOfTickEvents.Clear();
            Events.Clear();
            _whirlwindTicksLeft = 0;
            _whirlwindTickTimer = 0f;
            _swordRainWavesLeft = 0;
            _swordRainTimer = 0f;
            _attackCooldown = 0f;
            _comboIndex = 0;
            _skillLockTimer = 0f;
            _autoSkillGcd = 0f;
            _dropCooldown = 0f;
            _modalGapTimer = 0f;
            TotalModalPopups = 0;
            HeroShield = 0;
            HeroShieldTimer = 0f;
            HeroRage = 0f;
            FrenzyTimer = 0f;
            BlazingMarkStacks = 0;
            BulwarkShieldCooldown = 0f;
            BulwarkReflectCooldown = 0f;
            _thornsReflectCd = 0f;
            for (int i = 0; i < Skills.Count; i++) Skills[i].CooldownLeft = 0f;
            RecalcStats(true);
            Enemies.Clear();
            GroundLoots.Clear();
            PendingLoot.Clear();
            ActiveModalLoot = null;
            ActiveModalLootFromSoulCrystal = false;
            ActiveModalLootFromBoss = false;
            Phase = BattlePhase.Running;
            StartNextWave();
        }

        /// <summary>
        /// 运行期后台云档温和同步：仅合入更优的局外货币/树等级/装备/统计，
        /// 严禁清空当前战场敌人、严禁打断首领激战、严禁抹掉玩家尚未点击的装备对比弹窗！
        /// </summary>
        public void SoftSyncMetaFromSave(SaveData data)
        {
            if (data == null) return;
            data.EnsureArrayIntegrity();
            if (data.StageIndex > StageIndex && Mode == BattleMode.MainCampaign
                && Phase != BattlePhase.BossFight && Phase != BattlePhase.BossIntro)
            {
                StageIndex = data.StageIndex;
                WaveInStage = Math.Clamp(data.WaveInStage, 0, WavesPerStage);
            }
            if (data.HeroLevel > HeroLevel)
            {
                HeroLevel = data.HeroLevel;
                HeroExp = Math.Max(0, data.HeroExp);
            }
            else if (data.HeroLevel == HeroLevel)
            {
                HeroExp = Math.Max(HeroExp, data.HeroExp);
            }
            ForgeLevel = Math.Max(ForgeLevel, Math.Clamp(data.ForgeLevel, 1, 20));
            ForgeEpicPity = Math.Max(ForgeEpicPity, data.ForgeEpicPity);
            ForgeLegPity = Math.Max(ForgeLegPity, data.ForgeLegPity);
            TotalKills = Math.Max(TotalKills, data.TotalKills);
            TotalDrops = Math.Max(TotalDrops, data.TotalDrops);
            Gold = Math.Max(Gold, data.Currencies[(int)CurrencyType.Gold]);
            ArcaneDust = Math.Max(ArcaneDust, data.Currencies[(int)CurrencyType.ArcaneDust]);

            bool gearChanged = false;
            for (int i = 0; i < 12; i++)
            {
                var eq = data.Equipped[i];
                if (eq != null && eq.Id == 0 && string.IsNullOrEmpty(eq.Name)) eq = null;
                if (eq == null) continue;
                var cur = Equipped[i];
                if (cur == null || eq.Power > cur.Power)
                {
                    Equipped[i] = eq;
                    gearChanged = true;
                }
            }
            if (gearChanged) EquipVisualRevision++;
            RecalcStats(false);
        }

        public void SyncToSave(SaveData data)
        {
            if (data == null) return;
            data.EnsureArrayIntegrity();
            data.StageIndex = StageIndex;
            data.WaveInStage = WaveInStage;
            data.HeroLevel = HeroLevel;
            data.HeroExp = HeroExp;
            data.ForgeLevel = ForgeLevel;
            data.ForgeEpicPity = ForgeEpicPity;
            data.ForgeLegPity = ForgeLegPity;
            data.TotalKills = TotalKills;
            data.TotalDrops = TotalDrops;
            data.Currencies[(int)CurrencyType.Gold] = Gold;
            data.Currencies[(int)CurrencyType.ArcaneDust] = ArcaneDust;
            for (int i = 0; i < 12; i++)
                data.Equipped[i] = Equipped[i];
        }

#if STUDIO_TEST_HARNESS
        public void AuditForceActiveModalLoot(EquipItem item)
        {
            PendingLoot.Clear();
            ActiveModalLoot = item;
            _modalGapTimer = 0f;
            Emit(new BattleEvent { Type = BattleEventType.LootPending, Item = item });
        }
#endif

        public void DebugEquipFullSet(int tier)
        {
            tier = Math.Clamp(tier, 0, 5);
            Rarity r = tier == 5 ? Rarity.Mythic : (Rarity)tier;
            int lv = 1 + tier * 5;
            for (int s = 0; s < 12; s++)
            {
                var slot = (EquipSlot)s;
                if (tier == 0 && (slot == EquipSlot.Helmet || slot == EquipSlot.Shoulder || slot == EquipSlot.Wing))
                {
                    Equipped[s] = null;
                    continue;
                }
                if (tier < 4 && slot == EquipSlot.Wing)
                {
                    Equipped[s] = null;
                    continue;
                }
                var item = CreatePresetItem(slot, r, lv, tier, deterministicPreset: true);
                Equipped[s] = item;
                Emit(new BattleEvent { Type = BattleEventType.EquipChanged, Item = item, IntParam = 0 });
            }
            EquipVisualRevision++;
            RecalcStats(true);
        }

        public void DebugRandomizeOneVisualSlot()
        {
            EquipSlot slot = (EquipSlot)_rng.Next(0, 7);
            int tier = slot == EquipSlot.Wing ? _rng.Next(4, 6)
                     : (slot == EquipSlot.Helmet || slot == EquipSlot.Shoulder) ? _rng.Next(1, 6)
                     : _rng.Next(0, 6);
            Rarity r = (Rarity)Math.Min(6, tier);
            var item = CreatePresetItem(slot, r, HeroLevel + tier * 3, tier);
            EquipDirect(item);
        }

        public void DebugSpawnHighLoot()
        {
            var item = RollEquipDrop(3);
            GroundLoots.Add(new GroundLoot
            {
                Id = _nextId++,
                Item = item,
                X = HeroX + 1.9f,
                Age = 0f
            });
            Emit(new BattleEvent { Type = BattleEventType.LootDropped, Item = item, FloatParam = HeroX + 1.9f });
        }

        public int ActiveSpecAffinity = 0;       // 0狂刃(赤炎) / 1墨风(沧澜) / 2霸体(玄甲)，套装掉落轻微倾斜 45%
        public bool HighGradeAffixBonus = false; // 累计观影 100 次荣誉：洗炼极品词缀概率提升

        public EquipItem RollEquipDrop(int rarityBoost = 0, float catalystLuckBonus = 0f)
        {
            // 四层金字塔装备体系：羽翼彻底移出普通掉落池（归属独立【灵翼神兵阁】活动/累计观影/战令体系）！
            // 日常刷宝仅掉落 11 个战备槽位（0..5 六大可视主装 + 7..11 五大饰品）
            EquipSlot slot;
            if (StageIndex <= 2 && EquippedSlotCount < 6 && _rng.NextDouble() < 0.78)
            {
                int emptyCount = 0;
                int chosenEmpty = -1;
                for (int s = 0; s < 6; s++)
                {
                    if (Equipped[s] == null)
                    {
                        emptyCount++;
                        if (_rng.Next(emptyCount) == 0) chosenEmpty = s;
                    }
                }
                slot = chosenEmpty >= 0 ? (EquipSlot)chosenEmpty : (EquipSlot)_rng.Next(0, 6);
            }
            else if (_rng.NextDouble() < 0.78)
                slot = (EquipSlot)_rng.Next(0, 6);
            else
                slot = (EquipSlot)_rng.Next(7, 12);

            Rarity rarity = RollRarity(ForgeLevel, rarityBoost, catalystLuckBonus);

            int tier = SimBalance.RarityToVisualTier(rarity);
            if ((slot == EquipSlot.Helmet || slot == EquipSlot.Shoulder) && tier == 0)
            {
                rarity = Rarity.Uncommon;
                tier = 1;
            }

            int level = Math.Max(1, HeroLevel + (StageIndex - 1) + _rng.Next(0, 2));
            return CreatePresetItem(slot, rarity, level, tier);
        }

        Rarity RollRarity(int forgeLv, int boost, float catalystLuckBonus = 0f)
        {
            int row = Math.Clamp(forgeLv - 1, 0, SimBalance.ForgeDropTable.GetLength(0) - 1);
            float luck = Math.Clamp(ForgeLuckBoost + Math.Max(0f, catalystLuckBonus), 0f, 0.95f);
            float roll = (float)(_rng.NextDouble() * 100.0);
            float acc = 0f;
            int picked = 0;

            // 仙盟「盟运」+ 魂晶催化高品幸运平滑向高阶倾斜：降低白/绿/蓝低品占比，按权补入本阶已开放的高品区间（每行总和严格 = 100%）
            float lowPenalty = 0f;
            float highMass = 0f;
            int lowCutoff = row >= 6 ? 2 : 1; // 树 Lv.7+ 同步压低蓝装占比，让高倍魂晶对紫/橙/红/太古提升肉眼可见！
            for (int c = 0; c < 7; c++)
            {
                float w = SimBalance.ForgeDropTable[row, c];
                if (c <= lowCutoff) lowPenalty += w * luck * 0.52f;
                else if (w > 0f) highMass += w;
            }

            for (int c = 0; c < 7; c++)
            {
                float w = SimBalance.ForgeDropTable[row, c];
                if (c <= lowCutoff && highMass > 0f) w -= w * luck * 0.52f;
                else if (c > lowCutoff && w > 0f && highMass > 0f) w += lowPenalty * (w / highMass);
                acc += w;
                if (roll <= acc || c == 6) { picked = c; break; }
            }

            picked = Math.Clamp(picked + boost, 0, 6);

            // 防非酋保底机制（对齐《无尽宝藏》爽快正反馈，避免连出白绿弃坑）
            ForgeEpicPity++;
            ForgeLegPity++;
            if (row >= 3 && ForgeLegPity >= 28 && picked < (int)Rarity.Legendary)
                picked = (int)Rarity.Legendary;
            else if (row >= 1 && ForgeEpicPity >= 10 && picked < (int)Rarity.Epic)
                picked = (int)Rarity.Epic;

            if (picked >= (int)Rarity.Epic) ForgeEpicPity = 0;
            if (picked >= (int)Rarity.Legendary) ForgeLegPity = 0;

            return (Rarity)picked;
        }

        /// <summary>
        /// 装备词缀洗炼（支持锁定指定条数位掩码 lockMask，对齐《无尽宝藏》极品神装洗炼循环）：
        /// 未锁定词条重随属性与品质浮动（0.90x~1.22x），并立即重算主角属性与战力。
        /// </summary>
        public bool RerollEquipAffixes(EquipItem item, int lockMask)
        {
            if (item == null) return false;
            if (item.Affixes == null) item.Affixes = new List<EquipAffix>();

            int targetCount = item.Rarity >= Rarity.Ancient ? 4
                            : item.Rarity >= Rarity.Mythic ? 3
                            : item.Rarity >= Rarity.Epic ? 2
                            : item.Rarity >= Rarity.Uncommon ? 1 : 0;
            if (targetCount <= 0) return false;

            while (item.Affixes.Count < targetCount)
                item.Affixes.Add(RollOneAffix(item.Rarity, -1));

            bool anyUnlocked = false;
            for (int i = 0; i < item.Affixes.Count; i++)
            {
                if ((lockMask & (1 << i)) != 0) continue;
                anyUnlocked = true;
                int prevType = (int)item.Affixes[i].Type;
                item.Affixes[i] = RollOneAffix(item.Rarity, prevType);
            }
            if (!anyUnlocked) return false;

            int oldPower = Stats.TotalPower;
            RecalcStats(false);
            Emit(new BattleEvent
            {
                Type = BattleEventType.EquipChanged,
                Item = item,
                IntParam = Stats.TotalPower - oldPower
            });
            return true;
        }

        EquipAffix RollOneAffix(Rarity rarity, int avoidType)
        {
            int t = _rng.Next(0, 6);
            if (t == avoidType && _rng.NextDouble() < 0.65)
                t = (t + 1 + _rng.Next(0, 5)) % 6;
            AffixType at = (AffixType)t;
            float baseVal = at switch
            {
                AffixType.CritRate => 0.02f + (int)rarity * 0.008f,
                AffixType.CritDamage => 0.08f + (int)rarity * 0.03f,
                AffixType.Lifesteal => 0.015f + (int)rarity * 0.005f,
                AffixType.AttackSpeed => 0.03f + (int)rarity * 0.01f,
                AffixType.SkillDamage => 0.06f + (int)rarity * 0.025f,
                _ => 0.08f + (int)rarity * 0.03f
            };
            float qualityMult = 0.90f + (float)_rng.NextDouble() * 0.34f + (HighGradeAffixBonus ? 0.08f : 0f);
            qualityMult = Math.Min(1.30f, qualityMult);
            return new EquipAffix { Type = at, Value = (float)Math.Round(baseVal * qualityMult, 3) };
        }

        public EquipItem CreatePresetItem(EquipSlot slot, Rarity rarity, int level, int visualTier, bool deterministicPreset = false)
        {
            float rm = SimBalance.RarityStatMult[(int)rarity];
            float lm = 1f + (level - 1) * 0.15f;
            float m = rm * lm;

            var it = new EquipItem
            {
                Id = _nextId++,
                Slot = slot,
                Rarity = rarity,
                Level = level,
                VisualTier = visualTier,
                Name = $"{SimBalance.SetPrefixes[Math.Clamp(visualTier, 0, 5)]}{SimBalance.SlotNames[(int)slot]}",
                ArtKey = SimBalance.GetArtKey(slot, visualTier),
            };

            switch (slot)
            {
                case EquipSlot.Weapon:
                    it.Attack = (int)Math.Round(24 * m);
                    it.CritRate = 0.02f + (int)rarity * 0.010f;
                    it.CritDamage = (int)rarity >= 2 ? 0.08f * (int)rarity : 0f;
                    it.Lifesteal = 0.015f + Math.Max(0, (int)rarity - 2) * 0.007f;
                    break;
                case EquipSlot.Helmet:
                case EquipSlot.Chest:
                case EquipSlot.Shoulder:
                    it.MaxHp = (int)Math.Round(130 * m);
                    it.Defense = (int)Math.Round(8 * m);
                    it.Attack = (int)Math.Round(5 * m);
                    break;
                case EquipSlot.Gloves:
                case EquipSlot.Boots:
                    it.MaxHp = (int)Math.Round(75 * m);
                    it.Attack = (int)Math.Round(10 * m);
                    it.AttackSpeed = 0.02f + (int)rarity * 0.011f;
                    break;
                case EquipSlot.Wing:
                    it.Attack = (int)Math.Round(20 * m);
                    it.MaxHp = (int)Math.Round(180 * m);
                    it.CritRate = 0.02f + (int)rarity * 0.008f;
                    it.Lifesteal = 0.018f + Math.Max(0, (int)rarity - 3) * 0.005f;
                    break;
                case EquipSlot.Belt:
                    it.Attack = (int)Math.Round(6 * m);
                    it.MaxHp = (int)Math.Round(125 * m);
                    it.Defense = (int)Math.Round(6 * m);
                    break;
                case EquipSlot.Necklace:
                    it.Attack = (int)Math.Round(7 * m);
                    it.MaxHp = (int)Math.Round(105 * m);
                    it.Defense = (int)Math.Round(2 * m);
                    it.Lifesteal = 0.010f + (int)rarity * 0.004f;
                    break;
                case EquipSlot.Ring:
                    it.Attack = (int)Math.Round(12 * m);
                    it.MaxHp = (int)Math.Round(70 * m);
                    it.CritRate = 0.015f + (int)rarity * 0.007f;
                    break;
                case EquipSlot.Earring:
                    it.Attack = (int)Math.Round(12 * m);
                    it.MaxHp = (int)Math.Round(65 * m);
                    it.CritDamage = 0.04f + (int)rarity * 0.022f;
                    break;
                default: // 护符 Charm
                    it.Attack = (int)Math.Round(10 * m);
                    it.MaxHp = (int)Math.Round(95 * m);
                    it.Defense = (int)Math.Round(2 * m);
                    it.CritRate = 0.010f + (int)rarity * 0.005f;
                    break;
            }

            // 蓝装及以上附加随机词条（含 0.90x~1.24x 极品波动评级）；紫装起自由随机归属三大宗师套装（向主修流派倾斜 45%）；太古紫金装必带 1 条【太古秘技】！
            int affixCount = rarity >= Rarity.Ancient ? 4
                           : rarity >= Rarity.Mythic ? 3
                           : rarity >= Rarity.Epic ? 2
                           : rarity >= Rarity.Rare ? 1 : 0;
            for (int a = 0; a < affixCount; a++)
            {
                AffixType at = (AffixType)_rng.Next(0, 6);
                float baseVal = at switch
                {
                    AffixType.CritRate => 0.012f + (int)rarity * 0.004f,
                    AffixType.CritDamage => 0.06f + (int)rarity * 0.022f,
                    AffixType.Lifesteal => 0.008f + (int)rarity * 0.003f,
                    AffixType.AttackSpeed => 0.018f + (int)rarity * 0.007f,
                    AffixType.SkillDamage => 0.05f + (int)rarity * 0.018f,
                    _ => 0.07f + (int)rarity * 0.022f // BossDamage
                };
                float rollMult = deterministicPreset
                    ? 1f
                    : (0.90f + (float)_rng.NextDouble() * 0.36f + (HighGradeAffixBonus ? 0.08f : 0f));
                it.Affixes.Add(new EquipAffix { Type = at, Value = (float)Math.Round(baseVal * Math.Min(1.32f, rollMult), 3) });
            }
            if (rarity >= Rarity.Epic)
            {
                if (deterministicPreset)
                {
                    it.SetId = (EquipSetId)(1 + (Math.Abs(visualTier + (int)slot) % 3));
                }
                else
                {
                    EquipSetId preferredSet = ActiveSpecAffinity == 0 ? EquipSetId.ChiyanBurst
                        : (ActiveSpecAffinity == 1 ? EquipSetId.CanglanWind : EquipSetId.XuanjiaGuard);
                    it.SetId = _rng.NextDouble() < 0.45 ? preferredSet : (EquipSetId)(1 + _rng.Next(0, 3));
                }
            }
            if (rarity >= Rarity.Ancient)
            {
                it.AncientPerkId = deterministicPreset ? (1 + ((int)slot % 6)) : (1 + _rng.Next(0, 6));
            }

            return it;
        }

        void AddRage(float amount)
        {
            HeroRage = Math.Min(100f, HeroRage + amount);
            Emit(new BattleEvent { Type = BattleEventType.RageGain, IntParam = (int)amount });
        }

        void GainExp(int exp)
        {
            HeroExp += exp;
            while (HeroExp >= HeroExpNeed)
            {
                HeroExp -= HeroExpNeed;
                HeroLevel++;
                RecalcStats(true);
                Emit(new BattleEvent { Type = BattleEventType.LevelUp, IntParam = HeroLevel });
            }
        }

        void Emit(BattleEvent ev)
        {
            if (_inTick) Events.Add(ev);
            else _outOfTickEvents.Add(ev);
        }
    }
}
