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

        public BattleMode Mode { get; private set; } = BattleMode.MainCampaign;
        public BattlePhase Phase { get; private set; } = BattlePhase.Running;
        public int StageIndex { get; private set; } = 1;
        public int WaveInStage { get; private set; } = 0; // 0..WavesPerStage
        public float RunProgressTimer { get; private set; }
        public float ScrollSpeed { get; private set; }
        public float DungeonTimerLeft { get; private set; }
        public int DungeonDamageDealt { get; private set; }
        public int DungeonFloor { get; private set; } = 1;

        public int HeroLevel { get; private set; } = 1;
        public int HeroExp { get; private set; } = 0;
        public int HeroExpNeed => 80 + (HeroLevel - 1) * 55;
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
        public int EquipVisualRevision { get; private set; } = 0;

        public bool AutoEquipBetter { get; set; } = false;
        public bool AutoSalvageWorse { get; set; } = false;
        public bool AutoChallengeBoss { get; set; } = false;
        public int MinKeepRarity { get; set; } = 4;
        public float SpeedScale { get; set; } = 1.0f;
        public float ForgeLuckBoost { get; set; } = 0f;
        public int ForgeEpicPity { get; set; } = 0;
        public int ForgeLegPity { get; set; } = 0;
        public Action<HeroStats> MetaStatsHook { get; set; }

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
            public int StrikeKind; // 0/1/2 普攻三连，10 狂怒顺劈，12 裂地重斩，14 万剑归宗
            public bool Heavy;
            public float RageGain;
            public bool ApplyVulnerable;
            public float StunSeconds;
            public bool BonusBossDamage;
            public bool IsSkill;
        }
        readonly List<PendingStrike> _pendingStrikes = new List<PendingStrike>(8);

        struct PendingEnemyStrike
        {
            public int EnemyId;
            public EnemyArchetype Type;
            public float Delay;
            public int Damage;
        }
        readonly List<PendingEnemyStrike> _pendingEnemyStrikes = new List<PendingEnemyStrike>(12);

        float _attackCooldown;
        int _comboIndex;
        float _skillLockTimer;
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
            Skills.Add(new SkillSlotState
            {
                Id = SkillId.IronShield,
                Name = "金钟血怒",
                IconKey = "Icons/skill_shield",
                Cooldown = 11.0f,
                RageCost = 40f,
                Unlocked = true,
                DamageMult = 0.35f // 护盾/回复比例基准
            });
            Skills.Add(new SkillSlotState
            {
                Id = SkillId.SwordRain,
                Name = "万剑归宗",
                IconKey = "Icons/skill_rain",
                Cooldown = 13.5f,
                RageCost = 75f,
                Unlocked = true,
                DamageMult = 1.65f // 每波伤害倍率（默认 3 波 = 4.95x 全屏）
            });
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
            Stats.CritRate = Math.Clamp(crit, 0.05f, SimBalance.MaxCritRate);
            Stats.CritMult = Math.Clamp(1.65f + critDmg, 1.50f, SimBalance.MaxCritMult);
            Stats.Lifesteal = Math.Clamp(lifesteal, 0.05f, SimBalance.MaxLifesteal);
            Stats.AttackSpeed = Math.Clamp(aspd, 0.80f, SimBalance.MaxAttackSpeed);
            Stats.SkillDamageBonus = 0f;
            Stats.BossDamageBonus = 0f;

            Stats.TotalPower = SimBalance.CalcHeroPower(Stats);

            MetaStatsHook?.Invoke(Stats);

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

                // 地面掉落装备自动拾取流转
                TickGroundLoots(dt);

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
                TickPendingEnemyStrikes(dt);

                // 旋风斩多段持续判定
                if (_whirlwindTicksLeft > 0)
                {
                    _whirlwindTickTimer -= dt;
                    if (_whirlwindTickTimer <= 0f)
                    {
                        _whirlwindTicksLeft--;
                        _whirlwindTickTimer = 0.16f;
                        var ww = Skills[(int)SkillId.Whirlwind];
                        float wwMult = ww.DamageMult * (1f + (ww.Level - 1) * 0.14f) * (ww.RuneIndex == 1 ? 1.28f : 1f);
                        Emit(new BattleEvent { Type = BattleEventType.HeroStrikeImpact, IntParam = 11 });
                        DealAoeDamage(wwMult, 3.65f, 0.30f, isSkill: true, lifestealScale: _whirlwindBloodRune ? 2.0f : 1.0f);
                    }
                }

                // 万剑归宗多波剑雨判定
                if (_swordRainWavesLeft > 0)
                {
                    _swordRainTimer -= dt;
                    if (_swordRainTimer <= 0f)
                    {
                        _swordRainWavesLeft--;
                        _swordRainTimer = 0.28f;
                        var sr = Skills[(int)SkillId.SwordRain];
                        float srMult = sr.DamageMult * (1f + (sr.Level - 1) * 0.15f) * (_swordRainSingleBurst ? 1.65f : 1.0f);
                        Emit(new BattleEvent { Type = BattleEventType.SwordRainStrike, IntParam = _swordRainWavesLeft });
                        DealAoeDamage(srMult, 7.2f, 0.25f, isSkill: true, bonusBossDmg: _swordRainSingleBurst);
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

                // Fighting 或 BossFight（含秘境倒计时）
                ScrollSpeed = 0f;
                if (Mode != BattleMode.MainCampaign)
                {
                    DungeonTimerLeft -= dt;
                    if (DungeonTimerLeft <= 0f)
                    {
                        // 灵尘矿脉时间到即胜利结算累计伤害；其它副本超时算失败
                        FinishDungeon(Mode == BattleMode.DungeonDustMine);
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
                    _pendingEnemyStrikes.Clear();
                    _whirlwindTicksLeft = 0;
                    _swordRainWavesLeft = 0;

                    if (Mode != BattleMode.MainCampaign)
                    {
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
                    DealAoeDamage(s.DamageMult, s.Reach, s.Knockback,
                        isSkill: s.IsSkill,
                        applyVulnerable: s.ApplyVulnerable,
                        stunSec: s.StunSeconds,
                        bonusBossDmg: s.BonusBossDamage);
                    if (s.RageGain > 0f) AddRage(s.RageGain);
                }
                else
                {
                    _pendingStrikes[i] = s;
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
                    float dmgMult = 1.25f * powerMult;
                    Emit(new BattleEvent { Type = BattleEventType.SpiritAssist, IntParam = spId, BoolParam = true, FloatParam = s });
                    DealAoeDamage(dmgMult, 6.5f, 0.2f, isSkill: true);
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
            DungeonFloor = Math.Max(1, towerFloor);
            DungeonDamageDealt = 0;
            Enemies.Clear();
            GroundLoots.Clear();
            _pendingStrikes.Clear();
            _pendingEnemyStrikes.Clear();
            _whirlwindTicksLeft = 0;
            _swordRainWavesLeft = 0;
            HeroHp = Stats.MaxHp;
            HeroShield = 0;
            HeroRage = Math.Max(HeroRage, 65f);
            Phase = BattlePhase.Fighting;
            ScrollSpeed = 0f;

            float scale = SimBalance.StageMobScale(StageIndex);
            if (mode == BattleMode.DungeonDustMine)
            {
                DungeonTimerLeft = 24f;
                var dummy = new EnemyUnit
                {
                    Id = _nextId++,
                    Type = EnemyArchetype.BossTreant,
                    Name = "赤晶灵石柱",
                    ArtKey = "Enemies/en_knight",
                    IsElite = true,
                    IsDummy = true,
                    MaxHp = int.MaxValue / 4,
                    Hp = int.MaxValue / 4,
                    Attack = 0,
                    MoveSpeed = 0f,
                    AttackRange = 9f,
                    AttackInterval = 99f,
                    X = HeroX + 1.58f
                };
                Enemies.Add(dummy);
            }
            else if (mode == BattleMode.DungeonBossBounty)
            {
                DungeonTimerLeft = 40f;
                var boss = CreateEnemy(EnemyArchetype.BossTreant, scale * 0.85f, HeroX + 2.8f);
                boss.Name = $"悬赏妖王·第{StageIndex}阶";
                boss.MaxHp = Math.Max(900, (int)(Stats.Attack * 68f));
                boss.Hp = boss.MaxHp;
                boss.Attack = Math.Max(18, (int)(Stats.MaxHp * 0.09f));
                Enemies.Add(boss);
            }
            else if (mode == BattleMode.DungeonEndlessTower)
            {
                DungeonTimerLeft = 40f;
                float tScale = 0.75f * (float)Math.Pow(1.24, Math.Max(0, DungeonFloor - 1));
                Enemies.Add(CreateEnemy(EnemyArchetype.Wolf, tScale, HeroX + 2.2f));
                Enemies.Add(CreateEnemy(EnemyArchetype.Knight, tScale * 1.15f, HeroX + 3.0f));
                var chief = CreateEnemy(EnemyArchetype.Knight, tScale * 1.35f, HeroX + 3.8f);
                chief.Name = $"剑塔镇守·{DungeonFloor}层";
                Enemies.Add(chief);
            }
            else if (mode == BattleMode.DungeonArena)
            {
                DungeonTimerLeft = 35f;
                var rival = CreateEnemy(EnemyArchetype.Knight, scale, HeroX + 2.4f);
                rival.Name = $"青衫剑客镜像·{StageIndex}段";
                rival.MaxHp = Math.Max(800, (int)(Stats.MaxHp * 1.35f));
                rival.Hp = rival.MaxHp;
                rival.Attack = Math.Max(22, (int)(Stats.Attack * 0.45f));
                Enemies.Add(rival);
            }
            return true;
        }

        public void ExitDungeonToCampaign()
        {
            if (Mode == BattleMode.MainCampaign) return;
            FinishDungeon(false);
        }

        void FinishDungeon(bool victory)
        {
            var finishedMode = Mode;
            int dmg = DungeonDamageDealt;
            Mode = BattleMode.MainCampaign;
            StageIndex = Math.Max(1, _savedCampaignStage);
            WaveInStage = Math.Clamp(_savedCampaignWave, 0, WavesPerStage);
            HeroHp = Stats.MaxHp;
            HeroShield = 0;
            Enemies.Clear();
            _pendingStrikes.Clear();
            _pendingEnemyStrikes.Clear();
            _whirlwindTicksLeft = 0;
            _swordRainWavesLeft = 0;

            Emit(new BattleEvent
            {
                Type = BattleEventType.DungeonFinished,
                IntParam = (int)finishedMode,
                BoolParam = victory,
                FloatParam = dmg
            });
            StartNextWave();
        }

        void StartNextWave()
        {
            Enemies.Clear();
            Phase = BattlePhase.Running;
            RunProgressTimer = 0.95f;
            ScrollSpeed = 2.65f;

            float stageScale = SimBalance.StageMobScale(StageIndex);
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
            _pendingEnemyStrikes.Clear();
            Phase = BattlePhase.BossIntro;
            _phaseTimer = 0.60f;
            BossTimerLeft = BossTimeLimit;
            HeroHp = Stats.MaxHp;
            HeroRage = Math.Max(HeroRage, 40f);

            float stageScale = SimBalance.StageBossScale(StageIndex);
            var boss = CreateEnemy(EnemyArchetype.BossTreant, stageScale, HeroX + 3.45f);
            Enemies.Add(boss);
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
                    e.MaxHp = (int)Math.Round(135f * scale);
                    e.Attack = (int)Math.Round(16f * scale);
                    e.MoveSpeed = 2.75f;
                    e.AttackRange = 1.28f;
                    e.AttackInterval = 1.45f;
                    break;
                case EnemyArchetype.Wolf:
                    e.Name = "狂啸影狼";
                    e.ArtKey = "Enemies/en_wolf";
                    e.MaxHp = (int)Math.Round(115f * scale);
                    e.Attack = (int)Math.Round(21f * scale);
                    e.MoveSpeed = 3.9f;
                    e.AttackRange = 1.36f;
                    e.AttackInterval = 1.15f;
                    break;
                case EnemyArchetype.Archer:
                    e.Name = "沼泽骨弓";
                    e.ArtKey = "Enemies/en_archer";
                    e.MaxHp = (int)Math.Round(105f * scale);
                    e.Attack = (int)Math.Round(19f * scale);
                    e.MoveSpeed = 2.6f;
                    e.AttackRange = 2.65f;
                    e.AttackInterval = 1.85f;
                    break;
                case EnemyArchetype.Knight:
                    e.Name = "掘墓铁卫";
                    e.ArtKey = "Enemies/en_knight";
                    e.IsElite = true;
                    e.MaxHp = (int)Math.Round(340f * scale);
                    e.Attack = (int)Math.Round(30f * scale);
                    e.MoveSpeed = 2.0f;
                    e.AttackRange = 1.45f;
                    e.AttackInterval = 1.80f;
                    break;
                case EnemyArchetype.BossTreant:
                    e.Name = $"炎魔牛王 Lv.{StageIndex * 5}";
                    e.ArtKey = "Enemies/boss_treant";
                    e.IsBoss = true;
                    e.MaxHp = (int)Math.Round(10800f * scale);
                    e.Attack = (int)Math.Round(56f * scale);
                    e.MoveSpeed = 2.15f;
                    e.AttackRange = 1.88f;
                    e.AttackInterval = 1.75f;
                    e.SpecialCooldown = 0.85f;
                    e.SpecialChargeDuration = 0.90f;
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

            if (!HasEnemyInRange(MeleeReach + 0.18f)) return;

            // 自动优先放高阶技能（万剑归宗 > 金钟血怒 > 崩山裂地 > 墨火旋风 > 破空焰斩）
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
                float effectiveAspd = Stats.AttackSpeed * (FrenzyTimer > 0f ? 1.35f : 1f);
                float baseCd = combo == 2 ? 0.68f : (combo == 1 ? 0.52f : 0.54f);
                _attackCooldown = baseCd / effectiveAspd;

                // 精准侠客剑式前摇节拍（蓄势 -> 鞭打触敌 -> 沉实顿帧），让每一剑的发力与斩击清晰可读！
                float windup = (combo == 0 ? 0.155f : (combo == 1 ? 0.145f : 0.195f)) / Math.Min(1.75f, effectiveAspd);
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
            int idx = (int)id;
            if (idx < 0 || idx >= Skills.Count) return false;
            var sk = Skills[idx];
            if (!sk.Unlocked || sk.CooldownLeft > 0f) return false;
            if (!ignoreRage && HeroRage < sk.RageCost) return false;
            if (id != SkillId.IronShield && !HasEnemyInRange(6.2f)) return false;

            if (!ignoreRage) HeroRage = Math.Max(0f, HeroRage - sk.RageCost);
            float cd = sk.Cooldown;
            if (id == SkillId.HeavySlash && sk.RuneIndex == 0) cd *= 0.75f; // 疾风符文：CD -25%
            sk.CooldownLeft = cd;

            float levelMult = 1f + (sk.Level - 1) * 0.14f;
            Emit(new BattleEvent { Type = BattleEventType.HeroSkill, IntParam = idx });

            if (id == SkillId.HeavySlash)
            {
                _skillLockTimer = 0.40f;
                _pendingStrikes.Add(new PendingStrike
                {
                    Delay = 0.14f,
                    DamageMult = sk.DamageMult * levelMult,
                    Reach = 3.25f,
                    Knockback = 0.48f,
                    StrikeKind = 10,
                    Heavy = true,
                    RageGain = sk.RuneIndex == 2 ? 18f : 0f, // 聚怒符文：回怒 18
                    ApplyVulnerable = sk.RuneIndex == 1,     // 破甲符文：挂易伤 5s
                    IsSkill = true
                });
            }
            else if (id == SkillId.Whirlwind)
            {
                int ticks = sk.RuneIndex == 0 ? 8 : 6; // 狂飙符文：段数 6->8
                _skillLockTimer = ticks == 8 ? 1.24f : 0.98f;
                _whirlwindTicksLeft = ticks;
                _whirlwindTickTimer = 0.08f;
                _whirlwindBloodRune = sk.RuneIndex == 2; // 血旋符文：吸血翻倍
            }
            else if (id == SkillId.EarthCleave)
            {
                _skillLockTimer = 0.68f;
                _pendingStrikes.Add(new PendingStrike
                {
                    Delay = 0.34f, // 精准对齐 HeroRigView EarthCleave 落地暴砸瞬间
                    DamageMult = sk.DamageMult * levelMult,
                    Reach = 5.4f,
                    Knockback = 0.85f,
                    StrikeKind = 12,
                    Heavy = true,
                    StunSeconds = sk.RuneIndex == 0 ? 2.0f : 0f, // 震岳符文：眩晕 2s
                    BonusBossDamage = sk.RuneIndex == 2,         // 斩首符文：对 Boss 额外 +35%
                    IsSkill = true
                });
                if (sk.RuneIndex == 1) // 余震符文：0.24s 后追加二次震地波
                {
                    _pendingStrikes.Add(new PendingStrike
                    {
                        Delay = 0.58f,
                        DamageMult = 1.65f * levelMult,
                        Reach = 5.8f,
                        Knockback = 0.45f,
                        StrikeKind = 12,
                        Heavy = false,
                        IsSkill = true
                    });
                }
            }
            else if (id == SkillId.IronShield)
            {
                _skillLockTimer = 0.25f;
                if (sk.RuneIndex == 0) // 金钟：高额 35% 护盾
                {
                    HeroShield = Math.Min(Stats.MaxHp, HeroShield + (int)Math.Round(Stats.MaxHp * 0.35f * levelMult));
                    HeroShieldTimer = 6.5f;
                }
                else if (sk.RuneIndex == 1) // 血怒：6s 狂暴（攻速+35%、吸血+12%）+ 16% 护盾
                {
                    FrenzyTimer = 6.5f;
                    HeroShield = Math.Min(Stats.MaxHp, HeroShield + (int)Math.Round(Stats.MaxHp * 0.16f * levelMult));
                    HeroShieldTimer = Math.Max(HeroShieldTimer, 5.0f);
                }
                else // 回春：立即回复 24% 最大生命 + 20% 护盾
                {
                    int heal = (int)Math.Round(Stats.MaxHp * 0.24f * levelMult);
                    int before = HeroHp;
                    HeroHp = Math.Min(Stats.MaxHp, HeroHp + heal);
                    if (HeroHp > before)
                        Emit(new BattleEvent { Type = BattleEventType.HeroHeal, IntParam = HeroHp - before });
                    HeroShield = Math.Min(Stats.MaxHp, HeroShield + (int)Math.Round(Stats.MaxHp * 0.20f * levelMult));
                    HeroShieldTimer = Math.Max(HeroShieldTimer, 5.0f);
                }
                Emit(new BattleEvent { Type = BattleEventType.HeroBuffed, IntParam = sk.RuneIndex, FloatParam = HeroShield });
            }
            else if (id == SkillId.SwordRain)
            {
                _skillLockTimer = 0.45f;
                _swordRainSingleBurst = sk.RuneIndex == 1;
                _swordRainWavesLeft = sk.RuneIndex == 0 ? 4 : (sk.RuneIndex == 1 ? 2 : 3);
                _swordRainTimer = 0.10f;
                if (sk.RuneIndex == 2) // 灵脉符文：缩短其余技能 45% 剩余冷却
                {
                    for (int k = 0; k < Skills.Count; k++)
                    {
                        if (k == idx) continue;
                        Skills[k].CooldownLeft *= 0.55f;
                    }
                }
            }
            return true;
        }

        void DealAoeDamage(float mult, float reach, float knockback, bool isSkill = false,
            bool applyVulnerable = false, float stunSec = 0f, bool bonusBossDmg = false, float lifestealScale = 1f)
        {
            int totalDealt = 0;
            float skillFactor = isSkill ? (1f + Stats.SkillDamageBonus) : 1f;
            for (int i = 0; i < Enemies.Count; i++)
            {
                var e = Enemies[i];
                if (e.Dead || e.X - HeroX > reach) continue;

                bool isCrit = _rng.NextDouble() < Stats.CritRate;
                float variance = 0.92f + (float)_rng.NextDouble() * 0.16f;
                float bossFactor = (e.IsBoss || e.IsElite) ? (1f + Stats.BossDamageBonus + (bonusBossDmg ? 0.35f : 0f)) : 1f;
                float vulnFactor = e.VulnerableTimer > 0f ? 1.25f : 1f;
                float raw = Stats.Attack * mult * skillFactor * bossFactor * vulnFactor * variance * (isCrit ? Stats.CritMult : 1f);
                int dmg = Math.Max(1, (int)Math.Round(raw));
                e.Hp = Math.Max(0, e.Hp - dmg);
                totalDealt += dmg;

                if (applyVulnerable) e.VulnerableTimer = Math.Max(e.VulnerableTimer, 5.0f);
                if (stunSec > 0f && !e.IsDummy) e.StunTimer = Math.Max(e.StunTimer, e.IsBoss ? stunSec * 0.5f : stunSec);

                if (!e.IsBoss && !e.IsDummy)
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

            if (Mode != BattleMode.MainCampaign && totalDealt > 0)
                DungeonDamageDealt += totalDealt;

            if (totalDealt > 0 && HeroHp < Stats.MaxHp)
            {
                float ls = Math.Min(SimBalance.MaxTempLifesteal, (Stats.Lifesteal + (FrenzyTimer > 0f ? 0.12f : 0f)) * lifestealScale);
                int heal = Math.Max(1, (int)Math.Round(totalDealt * ls));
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

                if (e.VulnerableTimer > 0f) e.VulnerableTimer = Math.Max(0f, e.VulnerableTimer - dt);
                if (e.StunTimer > 0f)
                {
                    e.StunTimer = Math.Max(0f, e.StunTimer - dt);
                    continue; // 眩晕状态暂停攻击与蓄力
                }
                if (e.IsDummy) continue;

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
                            float slamDr = SimBalance.CalcDefenseReduction(Stats.Defense, StageIndex);
                            int rawSlam = Math.Max((int)Math.Round(e.Attack * 2.6f), (int)Math.Round(Stats.MaxHp * 0.42f));
                            int slamDmg = Math.Max(16, (int)Math.Round(rawSlam * (1f - slamDr * 0.18f)));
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
                        float defDr = SimBalance.CalcDefenseReduction(Stats.Defense, StageIndex);
                        int dmg = Math.Max(3, (int)Math.Round(e.Attack * (1f - defDr)));
                        float windup = e.Type switch
                        {
                            EnemyArchetype.Wolf => 0.20f,
                            EnemyArchetype.Goblin => 0.24f,
                            EnemyArchetype.Archer => 0.30f,
                            EnemyArchetype.Knight => 0.32f,
                            _ => 0.32f
                        };
                        Emit(new BattleEvent
                        {
                            Type = BattleEventType.EnemyAttackStart,
                            TargetId = e.Id,
                            IntParam = (int)e.Type,
                            FloatParam = windup,
                            BoolParam = e.Type == EnemyArchetype.Archer
                        });
                        _pendingEnemyStrikes.Add(new PendingEnemyStrike
                        {
                            EnemyId = e.Id,
                            Type = e.Type,
                            Delay = windup + (e.Type == EnemyArchetype.Archer ? 0.18f : 0f),
                            Damage = dmg
                        });
                    }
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
                    if (ps.Type != EnemyArchetype.Archer && (attacker == null || attacker.Dead || attacker.StunTimer > 0f))
                        continue;
                    if (Phase == BattlePhase.Fighting || Phase == BattlePhase.BossFight)
                        ApplyDamageToHero(ps.Damage, ps.EnemyId, false);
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

            if (Mode != BattleMode.MainCampaign)
                return;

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
            if (!isBetter && AutoSalvageWorse && (int)item.Rarity < MinKeepRarity)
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

        public EquipItem CraftLootFromFurnace()
        {
            var item = RollEquipDrop(0);
            DeliverCraftedLoot(item);
            return item;
        }

        public void DeliverCraftedLoot(EquipItem item)
        {
            if (item == null) return;
            TotalDrops++;
            ProcessCollectedLoot(item);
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
            RecalcStats(true);
            Enemies.Clear();
            GroundLoots.Clear();
            PendingLoot.Clear();
            ActiveModalLoot = null;
            Phase = BattlePhase.Running;
            StartNextWave();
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
            float luck = Math.Clamp(ForgeLuckBoost, 0f, 0.80f);
            float roll = (float)(_rng.NextDouble() * 100.0);
            float acc = 0f;
            int picked = 0;

            // 仙盟「盟运」平滑向高阶倾斜：降低白/绿占比，按权补入本阶已开放的高品区间
            float lowPenalty = 0f;
            float highMass = 0f;
            for (int c = 0; c < 7; c++)
            {
                float w = SimBalance.ForgeDropTable[row, c];
                if (c <= 1) lowPenalty += w * luck * 0.45f;
                else if (w > 0f) highMass += w;
            }

            for (int c = 0; c < 7; c++)
            {
                float w = SimBalance.ForgeDropTable[row, c];
                if (c <= 1 && highMass > 0f) w -= w * luck * 0.45f;
                else if (c >= 2 && w > 0f && highMass > 0f) w += lowPenalty * (w / highMass);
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
            float qualityMult = 0.90f + (float)_rng.NextDouble() * 0.32f; // 0.90x..1.22x 极品波动
            return new EquipAffix { Type = at, Value = (float)Math.Round(baseVal * qualityMult, 3) };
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

            // 蓝装及以上附加随机词条；紫装及以上带 3 大武林套装之一（2/4/6 件套羁绊）
            int affixCount = rarity >= Rarity.Ancient ? 4
                           : rarity >= Rarity.Mythic ? 3
                           : rarity >= Rarity.Epic ? 2
                           : rarity >= Rarity.Rare ? 1 : 0;
            for (int a = 0; a < affixCount; a++)
            {
                AffixType at = (AffixType)_rng.Next(0, 6);
                float baseVal = at switch
                {
                    AffixType.CritRate => 0.02f + (int)rarity * 0.008f,
                    AffixType.CritDamage => 0.08f + (int)rarity * 0.03f,
                    AffixType.Lifesteal => 0.015f + (int)rarity * 0.005f,
                    AffixType.AttackSpeed => 0.03f + (int)rarity * 0.01f,
                    AffixType.SkillDamage => 0.06f + (int)rarity * 0.025f,
                    _ => 0.08f + (int)rarity * 0.03f // BossDamage
                };
                it.Affixes.Add(new EquipAffix { Type = at, Value = (float)Math.Round(baseVal, 3) });
            }
            if (rarity >= Rarity.Epic)
                it.SetId = (EquipSetId)(1 + (Math.Abs(visualTier + (int)slot) % 3));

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
