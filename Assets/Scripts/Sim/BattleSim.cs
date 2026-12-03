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
        public const float SpawnX = 5.8f;
        public const int WavesPerStage = 5;
        public const float BossTimeLimit = 40f;

        readonly Random _rng;
        int _nextId = 1;

        public BattlePhase Phase { get; private set; } = BattlePhase.Running;
        public int StageIndex { get; private set; } = 1;
        public int WaveInStage { get; private set; } = 0; // 0..WavesPerStage
        public float RunProgressTimer { get; private set; }
        public float ScrollSpeed { get; private set; }

        public int HeroLevel { get; private set; } = 1;
        public int HeroExp { get; private set; } = 0;
        public int HeroExpNeed => 80 + (HeroLevel - 1) * 55;
        public int HeroHp { get; private set; }
        public float HeroRage { get; private set; } // 0..100
        public HeroStats Stats { get; private set; } = new HeroStats();

        public int Gold { get; private set; } = 0;
        public int ArcaneDust { get; private set; } = 0;
        public int ForgeLevel { get; private set; } = 1;
        public int TotalKills { get; private set; } = 0;
        public int TotalDrops { get; private set; } = 0;
        public int EquipVisualRevision { get; private set; } = 0;

        public bool AutoEquipBetter { get; set; } = false;
        public bool AutoSalvageWorse { get; set; } = false;
        public bool AutoChallengeBoss { get; set; } = false;
        public float SpeedScale { get; set; } = 1.0f;

        public float BossTimerLeft { get; private set; }
        public bool BossReady => WaveInStage >= WavesPerStage && Phase != BattlePhase.BossFight && Phase != BattlePhase.BossIntro;

        public readonly EquipItem[] Equipped = new EquipItem[12];
        public readonly List<SkillSlotState> Skills = new List<SkillSlotState>();
        public readonly List<EnemyUnit> Enemies = new List<EnemyUnit>();
        public readonly List<GroundLoot> GroundLoots = new List<GroundLoot>();
        public readonly Queue<EquipItem> PendingLoot = new Queue<EquipItem>();
        public EquipItem ActiveModalLoot { get; private set; }

        public readonly List<BattleEvent> Events = new List<BattleEvent>(64);
        readonly List<BattleEvent> _outOfTickEvents = new List<BattleEvent>(32);
        bool _inTick;

        struct PendingStrike
        {
            public float Delay;
            public float DamageMult;
            public float Reach;
            public float Knockback;
            public int StrikeKind; // 0/1/2 普攻三连，10 狂怒顺劈，12 裂地重斩
            public bool Heavy;
            public float RageGain;
        }
        readonly List<PendingStrike> _pendingStrikes = new List<PendingStrike>(8);

        float _attackCooldown;
        int _comboIndex;
        float _skillLockTimer;
        float _whirlwindTicksLeft;
        float _whirlwindTickTimer;
        float _phaseTimer;
        bool _firstDropGuaranteed = true;
        float _dropCooldown = 0f;
        float _modalGapTimer = 0f;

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
            Skills.Add(new SkillSlotState
            {
                Id = SkillId.HeavySlash,
                Name = "破空焰斩",
                IconKey = "Icons/skill_slash",
                Cooldown = 2.4f,
                RageCost = 30f,
                Unlocked = true,
                DamageMult = 2.25f
            });
            Skills.Add(new SkillSlotState
            {
                Id = SkillId.Whirlwind,
                Name = "墨火旋风",
                IconKey = "Icons/skill_whirlwind",
                Cooldown = 5.0f,
                RageCost = 45f,
                Unlocked = true,
                DamageMult = 0.94f // 6段旋转 = 5.64x AOE
            });
            Skills.Add(new SkillSlotState
            {
                Id = SkillId.EarthCleave,
                Name = "崩山裂地",
                IconKey = "Icons/skill_cleave",
                Cooldown = 7.5f,
                RageCost = 60f,
                Unlocked = true,
                DamageMult = 4.05f
            });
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

            int maxHp = 420 + (HeroLevel - 1) * 75;
            int atk = 34 + (HeroLevel - 1) * 6;
            int def = 10 + (HeroLevel - 1) * 2;
            float crit = 0.16f;
            float critDmg = 0f;
            float lifesteal = 0.14f;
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

            Stats.MaxHp = maxHp;
            Stats.Attack = atk;
            Stats.Defense = def;
            Stats.CritRate = Math.Clamp(crit, 0.05f, 0.90f);
            Stats.CritMult = 1.65f + critDmg;
            Stats.Lifesteal = Math.Clamp(lifesteal, 0.08f, 0.50f);
            Stats.AttackSpeed = Math.Clamp(aspd, 0.8f, 2.8f);

            int power = (int)Math.Round(
                Stats.Attack * 14f + Stats.MaxHp * 1.25f + Stats.Defense * 10f
                + Stats.CritRate * 1800f + Stats.CritMult * 650f + Stats.Lifesteal * 2000f);
            Stats.TotalPower = Math.Max(100, power);

            HeroHp = fillHp ? Stats.MaxHp : Math.Clamp((int)Math.Round(Stats.MaxHp * hpPct), 1, Stats.MaxHp);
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

                float dt = Math.Clamp(rawDt, 0f, 0.1f) * SpeedScale;

                // 技能 CD 刷新
                for (int i = 0; i < Skills.Count; i++)
                {
                    if (Skills[i].CooldownLeft > 0f)
                        Skills[i].CooldownLeft = Math.Max(0f, Skills[i].CooldownLeft - dt);
                }

                // 地面掉落装备自动拾取流转
                TickGroundLoots(dt);

                if (Phase == BattlePhase.Defeated)
                {
                    ScrollSpeed = 0f;
                    _pendingStrikes.Clear();
                    _phaseTimer -= dt;
                    if (_phaseTimer <= 0f)
                    {
                        HeroHp = Stats.MaxHp;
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

                // 旋风斩多段持续判定
                if (_whirlwindTicksLeft > 0)
                {
                    _whirlwindTickTimer -= dt;
                    if (_whirlwindTickTimer <= 0f)
                    {
                        _whirlwindTicksLeft--;
                        _whirlwindTickTimer = 0.16f;
                        Emit(new BattleEvent { Type = BattleEventType.HeroStrikeImpact, IntParam = 11 });
                        DealAoeDamage(Skills[(int)SkillId.Whirlwind].DamageMult, 3.5f, 0.30f);
                    }
                }

                if (_skillLockTimer > 0f)
                    _skillLockTimer = Math.Max(0f, _skillLockTimer - dt);

                if (Phase == BattlePhase.Running)
                {
                    ScrollSpeed = 2.65f;
                    RunProgressTimer -= dt;
                    MoveEnemies(dt, 1.35f);
                    if (RunProgressTimer <= 0f || HasEnemyInRange(MeleeReach + 0.15f))
                    {
                        Phase = BattlePhase.Fighting;
                        ScrollSpeed = 0f;
                    }
                    return;
                }

                // Fighting 或 BossFight
                ScrollSpeed = 0f;
                if (Phase == BattlePhase.BossFight)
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
                TickHeroCombat(dt);
                TickEnemyCombat(dt);

                // 检查清波
                bool anyAlive = false;
                for (int i = 0; i < Enemies.Count; i++)
                    if (!Enemies[i].Dead) { anyAlive = true; break; }

                if (!anyAlive)
                {
                    _pendingStrikes.Clear();
                    if (Phase == BattlePhase.BossFight)
                    {
                        Phase = BattlePhase.StageClear;
                        _phaseTimer = 2.0f;
                    }
                    else
                    {
                        if (WaveInStage < WavesPerStage) WaveInStage++;
                        if (BossReady && AutoChallengeBoss)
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
                    Emit(new BattleEvent
                    {
                        Type = BattleEventType.HeroStrikeImpact,
                        IntParam = s.StrikeKind,
                        BoolParam = s.Heavy
                    });
                    DealAoeDamage(s.DamageMult, s.Reach, s.Knockback);
                    if (s.RageGain > 0f) AddRage(s.RageGain);
                }
                else
                {
                    _pendingStrikes[i] = s;
                }
            }
        }

        void StartNextWave()
        {
            Enemies.Clear();
            Phase = BattlePhase.Running;
            RunProgressTimer = 0.95f;
            ScrollSpeed = 2.65f;

            float stageScale = 1f + (StageIndex - 1) * 0.65f;
            int waveSeed = WaveInStage % 4;
            int count = waveSeed == 3 ? 3 : 4;

            for (int i = 0; i < count; i++)
            {
                EnemyArchetype type;
                if (waveSeed == 3 && i == 0)
                    type = EnemyArchetype.Knight;
                else if (i == count - 1 && waveSeed >= 1)
                    type = EnemyArchetype.Archer;
                else if (waveSeed == 2 && i < 2)
                    type = EnemyArchetype.Wolf;
                else
                    type = (i % 2 == 0) ? EnemyArchetype.Goblin : EnemyArchetype.Wolf;

                var e = CreateEnemy(type, stageScale, SpawnX + i * 0.95f + (float)_rng.NextDouble() * 0.25f);
                Enemies.Add(e);
            }
        }

        public void TriggerBossFight()
        {
            Enemies.Clear();
            _pendingStrikes.Clear();
            Phase = BattlePhase.BossIntro;
            _phaseTimer = 0.60f;
            BossTimerLeft = BossTimeLimit;
            HeroHp = Stats.MaxHp;
            HeroRage = Math.Max(HeroRage, 40f);

            float stageScale = 1f + (StageIndex - 1) * 0.72f;
            var boss = CreateEnemy(EnemyArchetype.BossTreant, stageScale, HeroX + 3.45f);
            Enemies.Add(boss);
        }

        EnemyUnit CreateEnemy(EnemyArchetype type, float scale, float spawnX)
        {
            var e = new EnemyUnit
            {
                Id = _nextId++,
                Type = type,
                X = spawnX,
                Y = 0f,
                AttackTimer = 0.75f + (float)_rng.NextDouble() * 0.35f
            };
            switch (type)
            {
                case EnemyArchetype.Goblin:
                    e.Name = "朽木矿工";
                    e.ArtKey = "Enemies/en_goblin";
                    e.MaxHp = (int)(135 * scale);
                    e.Attack = (int)(16 * scale);
                    e.MoveSpeed = 2.75f;
                    e.AttackRange = 1.28f;
                    e.AttackInterval = 1.45f;
                    break;
                case EnemyArchetype.Wolf:
                    e.Name = "狂啸影狼";
                    e.ArtKey = "Enemies/en_wolf";
                    e.MaxHp = (int)(115 * scale);
                    e.Attack = (int)(22 * scale);
                    e.MoveSpeed = 3.9f;
                    e.AttackRange = 1.36f;
                    e.AttackInterval = 1.15f;
                    break;
                case EnemyArchetype.Archer:
                    e.Name = "沼泽骨弓";
                    e.ArtKey = "Enemies/en_archer";
                    e.MaxHp = (int)(105 * scale);
                    e.Attack = (int)(20 * scale);
                    e.MoveSpeed = 2.4f;
                    e.AttackRange = 2.15f;
                    e.AttackInterval = 1.85f;
                    break;
                case EnemyArchetype.Knight:
                    e.Name = "掘墓铁卫";
                    e.ArtKey = "Enemies/en_knight";
                    e.IsElite = true;
                    e.MaxHp = (int)(360 * scale);
                    e.Attack = (int)(32 * scale);
                    e.MoveSpeed = 2.0f;
                    e.AttackRange = 1.45f;
                    e.AttackInterval = 1.80f;
                    break;
                case EnemyArchetype.BossTreant:
                    e.Name = $"炎魔牛王 Lv.{StageIndex * 5}";
                    e.ArtKey = "Enemies/boss_treant";
                    e.IsBoss = true;
                    e.MaxHp = (int)(12800 * scale);
                    e.Attack = (int)(62 * scale);
                    e.MoveSpeed = 2.15f;
                    e.AttackRange = 1.88f;
                    e.AttackInterval = 1.75f;
                    e.SpecialCooldown = 1.15f;
                    e.SpecialChargeDuration = 1.05f;
                    break;
            }
            e.Hp = e.MaxHp;
            return e;
        }

        void MoveEnemies(float dt, float speedMult)
        {
            // 若近战距离内没有活怪，主角自动追近远程怪，绝不挥空
            bool needChase = Phase == BattlePhase.Fighting && !HasEnemyInRange(MeleeReach + 0.15f);
            if (needChase) ScrollSpeed = 2.45f;

            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead) continue;
                float stopX = HeroX + (needChase ? 1.32f : e.AttackRange);
                if (e.X > stopX)
                {
                    float spd = needChase ? Math.Max(e.MoveSpeed, 3.4f) : e.MoveSpeed;
                    e.X = Math.Max(stopX, e.X - spd * speedMult * dt);
                }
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

            if (!HasEnemyInRange(MeleeReach + 0.85f)) return;

            // 自动优先放高阶技能（裂地斩 > 旋风斩 > 狂怒顺劈）
            if (_skillLockTimer <= 0f)
            {
                for (int i = Skills.Count - 1; i >= 0; i--)
                {
                    if (TryCastSkill((SkillId)i))
                        return;
                }
            }

            if (_attackCooldown <= 0f && _skillLockTimer <= 0f)
            {
                int combo = _comboIndex % 3;
                _comboIndex++;
                float baseCd = combo == 2 ? 0.64f : 0.50f;
                _attackCooldown = baseCd / Stats.AttackSpeed;

                // 精准前摇命中帧：等大剑蓄力挥下、剑锋扫过目标身体那一帧再结算伤害！
                float windup = (combo == 0 ? 0.11f : (combo == 1 ? 0.10f : 0.14f)) / Math.Min(1.6f, Stats.AttackSpeed);
                Emit(new BattleEvent { Type = BattleEventType.HeroAttack, IntParam = combo, FloatParam = windup });
                _pendingStrikes.Add(new PendingStrike
                {
                    Delay = windup,
                    DamageMult = combo == 0 ? 1.0f : (combo == 1 ? 1.12f : 1.48f),
                    Reach = MeleeReach + (combo == 2 ? 0.95f : 0.65f),
                    Knockback = combo == 2 ? 0.42f : 0.22f,
                    StrikeKind = combo,
                    Heavy = combo == 2,
                    RageGain = combo == 2 ? 14f : 10f
                });
            }
        }

        public bool TryCastSkill(SkillId id, bool ignoreRage = false)
        {
            var sk = Skills[(int)id];
            if (!sk.Unlocked || sk.CooldownLeft > 0f) return false;
            if (!ignoreRage && HeroRage < sk.RageCost) return false;
            if (!HasEnemyInRange(4.8f)) return false;

            if (!ignoreRage) HeroRage = Math.Max(0f, HeroRage - sk.RageCost);
            sk.CooldownLeft = sk.Cooldown;
            Emit(new BattleEvent { Type = BattleEventType.HeroSkill, IntParam = (int)id });

            if (id == SkillId.HeavySlash)
            {
                _skillLockTimer = 0.40f;
                _pendingStrikes.Add(new PendingStrike
                {
                    Delay = 0.14f,
                    DamageMult = sk.DamageMult,
                    Reach = 3.2f,
                    Knockback = 0.48f,
                    StrikeKind = 10,
                    Heavy = true,
                    RageGain = 0f
                });
            }
            else if (id == SkillId.Whirlwind)
            {
                _skillLockTimer = 0.98f;
                _whirlwindTicksLeft = 6;
                _whirlwindTickTimer = 0.08f;
            }
            else if (id == SkillId.EarthCleave)
            {
                _skillLockTimer = 0.68f;
                _pendingStrikes.Add(new PendingStrike
                {
                    Delay = 0.34f, // 精准对齐 HeroRigView EarthCleave 落地暴砸瞬间 (0.52 * 0.66s = 0.343s)！
                    DamageMult = sk.DamageMult,
                    Reach = 5.2f,
                    Knockback = 0.85f,
                    StrikeKind = 12,
                    Heavy = true,
                    RageGain = 0f
                });
            }
            return true;
        }

        void DealAoeDamage(float mult, float reach, float knockback)
        {
            int totalDealt = 0;
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead || e.X - HeroX > reach) continue;

                bool isCrit = _rng.NextDouble() < Stats.CritRate;
                float variance = 0.92f + (float)_rng.NextDouble() * 0.16f;
                float raw = Stats.Attack * mult * variance * (isCrit ? Stats.CritMult : 1f);
                int dmg = Math.Max(1, (int)Math.Round(raw));
                e.Hp = Math.Max(0, e.Hp - dmg);
                totalDealt += dmg;

                if (!e.IsBoss)
                    e.X = Math.Min(SpawnX - 0.5f, e.X + knockback * (e.IsElite ? 0.30f : 0.85f));

                Emit(new BattleEvent
                {
                    Type = BattleEventType.DamageDealt,
                    TargetId = e.Id,
                    IntParam = dmg,
                    BoolParam = isCrit,
                    BoolParam2 = false
                });

                if (e.Dead)
                    OnEnemyKilled(e);
            }

            if (totalDealt > 0 && HeroHp < Stats.MaxHp)
            {
                int heal = Math.Max(1, (int)Math.Round(totalDealt * Stats.Lifesteal));
                int before = HeroHp;
                HeroHp = Math.Min(Stats.MaxHp, HeroHp + heal);
                if (HeroHp > before)
                    Emit(new BattleEvent { Type = BattleEventType.HeroHeal, IntParam = HeroHp - before });
            }
        }

        void TickEnemyCombat(float dt)
        {
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead) continue;

                if (e.IsBoss)
                {
                    if (e.IsTelegraphing)
                    {
                        e.SpecialTelegraphTimer -= dt;
                        if (e.SpecialTelegraphTimer <= 0f)
                        {
                            e.IsTelegraphing = false;
                            e.SpecialCooldown = 5.4f;
                            Emit(new BattleEvent { Type = BattleEventType.BossSlam, TargetId = e.Id });
                            int slamDmg = Math.Max(e.Attack * 2, (int)(Stats.MaxHp * 0.36f));
                            ApplyDamageToHero(slamDmg, e.Id, true);
                        }
                        continue;
                    }
                    else
                    {
                        e.SpecialCooldown -= dt;
                        if (e.SpecialCooldown <= 0f && e.X - HeroX <= e.AttackRange + 0.5f)
                        {
                            e.IsTelegraphing = true;
                            e.SpecialTelegraphTimer = e.SpecialChargeDuration;
                            Emit(new BattleEvent
                            {
                                Type = BattleEventType.BossTelegraph,
                                TargetId = e.Id,
                                FloatParam = e.SpecialChargeDuration
                            });
                            continue;
                        }
                    }
                }

                if (e.X - HeroX <= e.AttackRange + 0.15f)
                {
                    e.AttackTimer -= dt;
                    if (e.AttackTimer <= 0f)
                    {
                        e.AttackTimer = e.AttackInterval;
                        int dmg = Math.Max(3, e.Attack - Stats.Defense / 3);
                        ApplyDamageToHero(dmg, e.Id, false);
                    }
                }
            }
        }

        void ApplyDamageToHero(int dmg, int attackerId, bool isCrit)
        {
            HeroHp = Math.Max(0, HeroHp - dmg);
            AddRage(6f);
            Emit(new BattleEvent
            {
                Type = BattleEventType.DamageDealt,
                TargetId = attackerId,
                IntParam = dmg,
                BoolParam = isCrit,
                BoolParam2 = true
            });

            if (HeroHp <= 0)
            {
                Phase = BattlePhase.Defeated;
                _phaseTimer = 1.6f;
            }
        }

        void OnEnemyKilled(EnemyUnit e)
        {
            TotalKills++;
            Gold += e.IsBoss ? 120 * StageIndex : (e.IsElite ? 28 * StageIndex : 8 * StageIndex);
            GainExp(e.IsBoss ? 90 : (e.IsElite ? 26 : 12));

            Emit(new BattleEvent
            {
                Type = BattleEventType.EnemyDied,
                TargetId = e.Id,
                BoolParam = e.IsBoss
            });

            // 舒缓从容的掉落节奏：普通小怪降率并加 4.2s 冷却防刷屏；精英 75%（2.6s 冷却）；Boss 吐 2 件核心极品
            int drops = 0;
            if (e.IsBoss)
            {
                drops = 2;
                _dropCooldown = 3.5f;
            }
            else if (e.IsElite)
            {
                if (_dropCooldown <= 1.6f && _rng.NextDouble() < 0.78)
                {
                    drops = 1;
                    _dropCooldown = 3.2f;
                }
            }
            else if (_firstDropGuaranteed)
            {
                drops = 1;
                _firstDropGuaranteed = false;
                _dropCooldown = 4.2f;
            }
            else if (_dropCooldown <= 0f && _rng.NextDouble() < 0.24)
            {
                drops = 1;
                _dropCooldown = 4.2f;
            }
            for (int d = 0; d < drops; d++)
            {
                var item = RollEquipDrop(e.IsBoss ? 2 : (e.IsElite ? 1 : 0));
                float dropX = e.X + (d - (drops - 1) * 0.5f) * 0.55f;
                GroundLoots.Add(new GroundLoot
                {
                    Id = _nextId++,
                    Item = item,
                    X = dropX,
                    Age = 0f
                });
                TotalDrops++;
                Emit(new BattleEvent
                {
                    Type = BattleEventType.LootDropped,
                    Item = item,
                    FloatParam = dropX
                });
            }
        }

        void TickGroundLoots(float dt)
        {
            if (_dropCooldown > 0f) _dropCooldown = Math.Max(0f, _dropCooldown - dt);
            if (_modalGapTimer > 0f) _modalGapTimer = Math.Max(0f, _modalGapTimer - dt);

            for (int i = GroundLoots.Count - 1; i >= 0; i--)
            {
                var g = GroundLoots[i];
                g.Age += dt;
                if (g.Age >= 1.05f)
                {
                    GroundLoots.RemoveAt(i);
                    ProcessCollectedLoot(g.Item);
                }
            }

            if (ActiveModalLoot == null && _modalGapTimer <= 0f && PendingLoot.Count > 0)
            {
                ActiveModalLoot = PendingLoot.Dequeue();
                Emit(new BattleEvent { Type = BattleEventType.LootPending, Item = ActiveModalLoot });
            }
        }

        void ProcessCollectedLoot(EquipItem item)
        {
            var cur = Equipped[(int)item.Slot];
            bool isBetter = cur == null || item.Power > cur.Power;

            if (isBetter && AutoEquipBetter)
            {
                EquipDirect(item);
                return;
            }
            if (!isBetter && AutoSalvageWorse)
            {
                SalvageItem(item);
                return;
            }

            if (ActiveModalLoot == null && _modalGapTimer <= 0f)
            {
                ActiveModalLoot = item;
                Emit(new BattleEvent { Type = BattleEventType.LootPending, Item = item });
            }
            else if (PendingLoot.Count < 3)
            {
                PendingLoot.Enqueue(item);
            }
            else
            {
                SalvageItem(item);
            }
        }

        public void ConfirmEquipActive()
        {
            if (ActiveModalLoot == null) return;
            var item = ActiveModalLoot;
            ActiveModalLoot = null;
            _modalGapTimer = 0.45f;
            EquipDirect(item);
        }

        public void ConfirmSalvageActive()
        {
            if (ActiveModalLoot == null) return;
            var item = ActiveModalLoot;
            ActiveModalLoot = null;
            _modalGapTimer = 0.45f;
            SalvageItem(item);
        }

        void TryPopNextModal()
        {
            if (PendingLoot.Count > 0)
            {
                ActiveModalLoot = PendingLoot.Dequeue();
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
                SalvageItem(old);
            RecalcStats(false);
            Emit(new BattleEvent
            {
                Type = BattleEventType.EquipChanged,
                Item = item,
                IntParam = Stats.TotalPower - oldPower
            });
        }

        public void SalvageItem(EquipItem item)
        {
            int dust = SimBalance.SalvageDustByRarity[(int)item.Rarity] + item.Level * 3;
            ArcaneDust += dust;
            Gold += 5 + item.Level * 2;
            Emit(new BattleEvent
            {
                Type = BattleEventType.EquipSalvaged,
                Item = item,
                IntParam = dust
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
                var item = CreatePresetItem(slot, r, lv, tier);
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

        public EquipItem RollEquipDrop(int rarityBoost = 0)
        {
            // 优先倾向于 7 个可视部位（80% 概率），确保玩家高频体验实时换装
            EquipSlot slot;
            if (_rng.NextDouble() < 0.80)
                slot = (EquipSlot)_rng.Next(0, 7);
            else
                slot = (EquipSlot)_rng.Next(7, 12);

            Rarity rarity = RollRarity(ForgeLevel, rarityBoost);
            if (slot == EquipSlot.Wing && rarity < Rarity.Legendary)
                slot = (EquipSlot)_rng.Next(0, 6);

            int tier = SimBalance.RarityToVisualTier(rarity);
            if ((slot == EquipSlot.Helmet || slot == EquipSlot.Shoulder) && tier == 0)
            {
                rarity = Rarity.Uncommon;
                tier = 1;
            }

            int level = Math.Max(1, HeroLevel + (StageIndex - 1) * 2 + _rng.Next(0, 3));
            return CreatePresetItem(slot, rarity, level, tier);
        }

        Rarity RollRarity(int forgeLv, int boost)
        {
            int row = Math.Clamp(forgeLv - 1, 0, SimBalance.ForgeDropTable.GetLength(0) - 1);
            float roll = (float)(_rng.NextDouble() * 100.0);
            float acc = 0f;
            int picked = 0;
            for (int c = 0; c < 7; c++)
            {
                acc += SimBalance.ForgeDropTable[row, c];
                if (roll <= acc) { picked = c; break; }
            }
            picked = Math.Clamp(picked + boost, 0, 6);
            return (Rarity)picked;
        }

        public EquipItem CreatePresetItem(EquipSlot slot, Rarity rarity, int level, int visualTier)
        {
            float rm = SimBalance.RarityStatMult[(int)rarity];
            float lm = 1f + (level - 1) * 0.16f;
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
                    it.CritRate = 0.03f + (int)rarity * 0.022f;
                    it.CritDamage = (int)rarity >= 2 ? 0.12f * (int)rarity : 0f;
                    it.Lifesteal = (int)rarity >= 3 ? 0.04f + ((int)rarity - 3) * 0.02f : 0.02f;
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
                    it.AttackSpeed = 0.04f + (int)rarity * 0.025f;
                    break;
                case EquipSlot.Wing:
                    it.Attack = (int)Math.Round(20 * m);
                    it.MaxHp = (int)Math.Round(180 * m);
                    it.CritRate = 0.06f + (int)rarity * 0.02f;
                    it.Lifesteal = 0.06f;
                    break;
                default:
                    it.Attack = (int)Math.Round(9 * m);
                    it.MaxHp = (int)Math.Round(90 * m);
                    it.CritRate = 0.02f + (int)rarity * 0.015f;
                    break;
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
