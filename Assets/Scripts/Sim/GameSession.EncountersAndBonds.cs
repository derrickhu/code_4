using System;

namespace ShadowForge.Sim
{
    public sealed class SpiritBondDef
    {
        public int Id;
        public string Name;
        public string ComboName;
        public int SpiritA;
        public int SpiritB;
        public string PassiveDesc;
        public string ComboDesc;
        public string ColorHexA;
        public string ColorHexB;
        public float AtkPct;
        public float HpPct;
        public float CritRate;
        public float CritMult;
        public float AttackSpeed;
        public float SkillDamageBonus;
        public float BossDamageBonus;
        public float ComboDamageMult;
        public float ComboShieldPct;
        public float ComboHealPct;
        public bool ComboVulnerable;
        public float ComboBossShieldChunkPct;
    }

    public enum InkEncounterKind
    {
        GoldenLootPig = 0,   // 招财金猪突袭（连点5下爆金爆红晶 + 观影双倍全收）
        SwordImmortal = 1,   // 剑仙传功（3选1即时强化/厚礼 + 观影三项全收）
        AncientSwordTomb = 2,// 古剑冢拔剑（3连拔剑：首抽免费 + 红晶抽 + 观影圣剑必出高品）
        DemonWager = 3,      // 剑魔赌约（策略博弈：稳收灵礼 vs 挑战剑魔赢3倍大奖）
        MasterBlacksmith = 4,// 天工游侠（免费槽位锻造+1 vs 观影大师连铸+3）
        LootFrenzyPortal = 5 // 墨火狂潮（开启30s/90s攻速+25%狂暴波峰与魂晶爆发）
    }

    public sealed class InkEncounterState
    {
        public bool Active;
        public InkEncounterKind Kind;
        public float TimeLeftSec;
        public int PigTaps;           // 0..5
        public bool PigBaseClaimed;
        public bool PigAdDoubled;
        public int PigGoldEarned;
        public int PigDustEarned;
        public bool ImmortalResolved;
        public int TombPullsUsed;     // 0..3
        public bool TacticalResolved; // 供 3..5 策略奇遇复用
        public string LastResultMsg = "";
    }

    /// <summary>
    /// Sprint 2 微创新核心领域：
    /// 1. 微创新 #3【双灵合击羁绊】：4 组跨阶水墨剑灵同阵激活永久战力羁绊 + 每 13.5s 触发全屏双色元素合击技；
    /// 2. 微创新 #1【墨火奇遇】：挂机战斗中周期降临 3 大江湖奇遇（招财金猪 / 剑仙传功 / 古剑冢拔剑），100% 纯 IAA 零内购！
    /// </summary>
    public sealed partial class GameSession
    {
        // ==================== 微创新 #3：双灵合击羁绊（4 组核心搭档） ====================

        public static readonly SpiritBondDef[] SpiritBonds =
        {
            new SpiritBondDef
            {
                Id = 0, Name = "霜龟玄守", ComboName = "霜甲寒潮",
                SpiritA = 0, SpiritB = 1,
                PassiveDesc = "攻击 +6% · 生命 +10%",
                ComboDesc = "360% 寒潮全屏伤害 + 12% 冰晶护盾",
                ColorHexA = "22E2FF", ColorHexB = "5CE698",
                AtkPct = 0.06f, HpPct = 0.10f,
                ComboDamageMult = 3.60f, ComboShieldPct = 0.12f
            },
            new SpiritBondDef
            {
                Id = 1, Name = "墨狐鸾舞", ComboName = "幽狐青莲",
                SpiritA = 2, SpiritB = 3,
                PassiveDesc = "攻速 +8% · 技能伤害 +14%",
                ComboDesc = "460% 影刃全屏齐射 + 回复 14% 生命",
                ColorHexA = "B96BFF", ColorHexB = "32F0A8",
                AttackSpeed = 0.08f, SkillDamageBonus = 0.14f,
                ComboDamageMult = 4.60f, ComboHealPct = 0.14f
            },
            new SpiritBondDef
            {
                Id = 2, Name = "赤霄镇岳", ComboName = "熔岩金岳",
                SpiritA = 4, SpiritB = 5,
                PassiveDesc = "暴击 +5% · 暴击伤害 +22%",
                ComboDesc = "580% 熔岩震岳 + 易伤 3.5 秒 + 15% 金盾",
                ColorHexA = "FF6E24", ColorHexB = "FFC842",
                CritRate = 0.05f, CritMult = 0.22f,
                ComboDamageMult = 5.80f, ComboShieldPct = 0.15f, ComboVulnerable = true
            },
            new SpiritBondDef
            {
                Id = 3, Name = "太古凰诛", ComboName = "凤鸣诛仙",
                SpiritA = 6, SpiritB = 7,
                PassiveDesc = "攻击 +12% · 首领伤 +20% · 暴伤 +28%",
                ComboDesc = "760% 凤剑诛仙 + 削 Boss 盾 10% + 回血 16%",
                ColorHexA = "FF4B82", ColorHexB = "FFD954",
                AtkPct = 0.12f, BossDamageBonus = 0.20f, CritMult = 0.28f,
                ComboDamageMult = 7.60f, ComboHealPct = 0.16f, ComboBossShieldChunkPct = 0.10f
            }
        };

        /// <summary>查询当前上阵双灵（主战 + 助战，顺序无关）是否激活合击羁绊；未激活返回 null。</summary>
        public static SpiritBondDef FindActiveSpiritBond(int sp0, int sp1)
        {
            if (sp0 < 0 || sp1 < 0 || sp0 == sp1) return null;
            for (int i = 0; i < SpiritBonds.Length; i++)
            {
                var b = SpiritBonds[i];
                if ((b.SpiritA == sp0 && b.SpiritB == sp1) || (b.SpiritA == sp1 && b.SpiritB == sp0))
                    return b;
            }
            return null;
        }

        /// <summary>查询任意单只剑灵所属羁绊及搭档 ID，供剑灵阁直观提示「同阵激活合击」。</summary>
        public static SpiritBondDef FindBondForSpirit(int spiritId, out int partnerSpiritId)
        {
            partnerSpiritId = -1;
            for (int i = 0; i < SpiritBonds.Length; i++)
            {
                var b = SpiritBonds[i];
                if (b.SpiritA == spiritId) { partnerSpiritId = b.SpiritB; return b; }
                if (b.SpiritB == spiritId) { partnerSpiritId = b.SpiritA; return b; }
            }
            return null;
        }

        public SpiritBondDef ActiveSpiritBond =>
            FindActiveSpiritBond(Profile.EquippedSpiritIds[0], Profile.EquippedSpiritIds[1]);

        internal static void ApplySpiritBondStats(SaveData profile, ref StatBuildContext ctx)
        {
            if (profile == null || profile.EquippedSpiritIds == null || profile.EquippedSpiritIds.Length < 2) return;
            var bond = FindActiveSpiritBond(profile.EquippedSpiritIds[0], profile.EquippedSpiritIds[1]);
            if (bond == null) return;
            ctx.AtkPct += bond.AtkPct;
            ctx.HpPct += bond.HpPct;
            ctx.Stats.CritRate += bond.CritRate;
            ctx.Stats.CritMult += bond.CritMult;
            ctx.Stats.AttackSpeed += bond.AttackSpeed;
            ctx.Stats.SkillDamageBonus += bond.SkillDamageBonus;
            ctx.Stats.BossDamageBonus += bond.BossDamageBonus;
        }

        // ==================== 微创新 #1：墨火奇遇（6 大策略江湖奇遇 · 抗疲劳 135s 黄金间隔） ====================

        public const int DailyEncounterCap = 8;
        public const float EncounterFirstSpawnSec = 36f;
        public const float EncounterRespawnIntervalSec = 135f; // 2分15秒高含金量节奏，根治 52 秒频繁弹扰！
        public const float EncounterLifetimeSec = 45f;
        public const int EncounterAtkBuffDurationSec = 600; // 剑仙传功：10 分钟攻击 +20%
        public const int EncounterFrenzyDurationFreeSec = 30;
        public const int EncounterFrenzyDurationAdSec = 90;

        public readonly InkEncounterState ActiveEncounter = new InkEncounterState();
        float _encounterSpawnClock = 0f;
        int _encounterCycleCursor = 0;
        bool _hadEncounterAtkBuffLastTick;
        bool _hadEncounterFrenzyLastTick;
        bool _hadFriendAssistBuffLastTick;

        public int DailyEncountersClaimed => Profile.GetExtInt("daily_encounters_claimed", 0);
        public int DailyEncountersRemaining => Math.Max(0, DailyEncounterCap - DailyEncountersClaimed);

        public long EncounterAtkBuffLeftSec
        {
            get
            {
                int until = Profile.GetExtInt("encounter_atk_buff_until", 0);
                if (until <= 0) return 0;
                return Math.Max(0, until - Clock.UtcNowSeconds);
            }
        }

        public bool HasEncounterAtkBuff => EncounterAtkBuffLeftSec > 0;

        public long LootFrenzyLeftSec
        {
            get
            {
                int until = Profile.GetExtInt("encounter_frenzy_until", 0);
                if (until <= 0) return 0;
                return Math.Max(0, until - Clock.UtcNowSeconds);
            }
        }

        public bool HasLootFrenzyBuff => LootFrenzyLeftSec > 0;

        internal void ApplyEncounterBuffStats(HeroStats stats)
        {
            if (HasEncounterAtkBuff)
                stats.Attack = (int)Math.Round(stats.Attack * 1.20f);
            if (HasLootFrenzyBuff)
                stats.AttackSpeed = Math.Min(SimBalance.MaxAttackSpeed, stats.AttackSpeed + 0.25f);
            if (HasFriendAssistBuff)
            {
                stats.Attack = (int)Math.Round(stats.Attack * 1.12f);
                stats.MaxHp = (int)Math.Round(stats.MaxHp * 1.12f);
                stats.BossDamageBonus += 0.15f;
            }
        }

        void SyncEncounterBuffState()
        {
            bool nowActive = HasEncounterAtkBuff;
            bool nowFrenzy = HasLootFrenzyBuff;
            bool nowAssist = HasFriendAssistBuff;
            int atkFlag = nowActive ? 1 : 0;
            int frenzyFlag = nowFrenzy ? 1 : 0;
            int assistFlag = nowAssist ? 1 : 0;
            bool changed = Profile.GetExtInt("encounter_atk_buff_active", 0) != atkFlag
                || Profile.GetExtInt("encounter_frenzy_active", 0) != frenzyFlag
                || Profile.GetExtInt("friend_assist_active", 0) != assistFlag
                || nowActive != _hadEncounterAtkBuffLastTick
                || nowFrenzy != _hadEncounterFrenzyLastTick
                || nowAssist != _hadFriendAssistBuffLastTick;
            if (changed)
            {
                Profile.SetExtInt("encounter_atk_buff_active", atkFlag, monotonicMax: false);
                Profile.SetExtInt("encounter_frenzy_active", frenzyFlag, monotonicMax: false);
                Profile.SetExtInt("friend_assist_active", assistFlag, monotonicMax: false);
                _hadEncounterAtkBuffLastTick = nowActive;
                _hadEncounterFrenzyLastTick = nowFrenzy;
                _hadFriendAssistBuffLastTick = nowAssist;
                Battle.RecalcStats(false);
            }
        }

        void TickInkEncounters(float rawDt)
        {
            SyncEncounterBuffState();
            if (Battle.IsPaused || Battle.Mode != BattleMode.MainCampaign) return;
            if (Battle.Phase == BattlePhase.BossFight || Battle.Phase == BattlePhase.BossIntro) return;

            float dt = Math.Clamp(rawDt, 0f, 0.1f);
            if (ActiveEncounter.Active)
            {
                ActiveEncounter.TimeLeftSec -= dt;
                if (ActiveEncounter.TimeLeftSec <= 0f)
                {
                    ActiveEncounter.Active = false;
                    ActiveEncounter.TimeLeftSec = 0f;
                }
                return;
            }

            if (DailyEncountersRemaining <= 0) return;
            _encounterSpawnClock += dt;
            float threshold = _encounterCycleCursor == 0 ? EncounterFirstSpawnSec : EncounterRespawnIntervalSec;
            if (_encounterSpawnClock >= threshold)
            {
                _encounterSpawnClock = 0f;
                var kind = (InkEncounterKind)(_encounterCycleCursor % 6);
                _encounterCycleCursor++;
                SpawnEncounter(kind);
            }
        }

        void SpawnEncounter(InkEncounterKind kind)
        {
            ActiveEncounter.Active = true;
            ActiveEncounter.Kind = kind;
            ActiveEncounter.TimeLeftSec = EncounterLifetimeSec;
            ActiveEncounter.PigTaps = 0;
            ActiveEncounter.PigBaseClaimed = false;
            ActiveEncounter.PigAdDoubled = false;
            ActiveEncounter.PigGoldEarned = 0;
            ActiveEncounter.PigDustEarned = 0;
            ActiveEncounter.ImmortalResolved = false;
            ActiveEncounter.TombPullsUsed = 0;
            ActiveEncounter.TacticalResolved = false;
            ActiveEncounter.LastResultMsg = "";
        }

        public void DebugTriggerEncounter(InkEncounterKind kind)
        {
            SpawnEncounter(kind);
        }

        public void DismissActiveEncounter()
        {
            ActiveEncounter.Active = false;
            ActiveEncounter.TimeLeftSec = 0f;
        }

        public static string GetEncounterTitle(InkEncounterKind kind) => kind switch
        {
            InkEncounterKind.GoldenLootPig => "招财金猪突袭",
            InkEncounterKind.SwordImmortal => "剑仙云游传功",
            InkEncounterKind.AncientSwordTomb => "上古剑冢现世",
            InkEncounterKind.DemonWager => "剑魔残影赌约",
            InkEncounterKind.MasterBlacksmith => "天工神匠游历",
            _ => "墨火狂潮降临"
        };

        public static string GetEncounterShortBadge(InkEncounterKind kind) => kind switch
        {
            InkEncounterKind.GoldenLootPig => "金猪奇遇",
            InkEncounterKind.SwordImmortal => "剑仙传功",
            InkEncounterKind.AncientSwordTomb => "古剑冢",
            InkEncounterKind.DemonWager => "剑魔赌约",
            InkEncounterKind.MasterBlacksmith => "天工锻造",
            _ => "墨火狂潮"
        };

        void MarkEncounterCompleted()
        {
            Profile.AddExtInt("daily_encounters_claimed", 1, monotonicMax: false);
            AddBattlePassXp(15);
            CommitMutation(MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots | MutationFlags.Quests);
        }

        // --- 奇遇①：招财金猪 5 连拍爆仓 + 观影双倍 ---

        public bool TryTapEncounterPig(out int goldGain, out int dustGain, out int soulBonus, out bool finished)
        {
            goldGain = 0;
            dustGain = 0;
            soulBonus = 0;
            finished = false;
            if (!ActiveEncounter.Active || ActiveEncounter.Kind != InkEncounterKind.GoldenLootPig || ActiveEncounter.PigBaseClaimed)
                return false;

            float scale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            ActiveEncounter.PigTaps = Math.Min(5, ActiveEncounter.PigTaps + 1);
            goldGain = Math.Max(120, (int)Math.Round(180 * scale));
            dustGain = Math.Max(40, (int)Math.Round(55 * scale));
            AddCurrency(CurrencyType.Gold, goldGain);
            AddCurrency(CurrencyType.ArcaneDust, dustGain);
            ActiveEncounter.PigGoldEarned += goldGain;
            ActiveEncounter.PigDustEarned += dustGain;

            if (ActiveEncounter.PigTaps >= 5)
            {
                ActiveEncounter.PigBaseClaimed = true;
                soulBonus = 15;
                AddCurrency(CurrencyType.SoulStone, soulBonus);
                finished = true;
                ActiveEncounter.LastResultMsg = $"金猪破仓！累计爆出 铜钱+{ActiveEncounter.PigGoldEarned:N0} · 红晶+{ActiveEncounter.PigDustEarned:N0} · 魂晶+{soulBonus}";
                PushLog($"【招财金猪奇遇】连拍爆仓，收获铜钱+{ActiveEncounter.PigGoldEarned:N0}、红晶+{ActiveEncounter.PigDustEarned:N0}、魂晶+{soulBonus}！");
                MarkEncounterCompleted();
            }
            else
            {
                ActiveEncounter.LastResultMsg = $"第 {ActiveEncounter.PigTaps}/5 拍！爆出 铜钱+{goldGain:N0} · 红晶+{dustGain:N0}";
                CommitMutation(MutationFlags.Save);
            }
            return true;
        }

        public bool TryClaimPigDoubleByAd(out int extraGold, out int extraDust, out int extraSoul)
        {
            extraGold = 0;
            extraDust = 0;
            extraSoul = 0;
            if (!ActiveEncounter.Active || ActiveEncounter.Kind != InkEncounterKind.GoldenLootPig || ActiveEncounter.PigAdDoubled)
                return false;
            if (!ActiveEncounter.PigBaseClaimed)
            {
                while (!ActiveEncounter.PigBaseClaimed)
                    TryTapEncounterPig(out _, out _, out _, out _);
            }
            extraGold = Math.Max(500, ActiveEncounter.PigGoldEarned);
            extraDust = Math.Max(180, ActiveEncounter.PigDustEarned);
            extraSoul = 20;
            ActiveEncounter.PigAdDoubled = true;
            AddCurrency(CurrencyType.Gold, extraGold);
            AddCurrency(CurrencyType.ArcaneDust, extraDust);
            AddCurrency(CurrencyType.SoulStone, extraSoul);
            RecordAdWatched("encounter_pig_2x");
            ActiveEncounter.LastResultMsg = $"★ 双倍全收到账！再获 铜钱+{extraGold:N0} · 红晶+{extraDust:N0} · 魂晶+{extraSoul}";
            PushLog($"【招财金猪双倍】额外收入 铜钱+{extraGold:N0}、红晶+{extraDust:N0}、魂晶+{extraSoul}！");
            CommitMutation(MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        // --- 奇遇②：剑仙传功 3 选 1 + 观影三项全收 ---

        public bool TryClaimImmortalPick(int pickIdx, out string summary)
        {
            summary = "";
            if (!ActiveEncounter.Active || ActiveEncounter.Kind != InkEncounterKind.SwordImmortal || ActiveEncounter.ImmortalResolved)
                return false;

            float scale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            int dustGift = Math.Max(180, (int)Math.Round(240 * scale));
            if (pickIdx == 0)
            {
                AddCurrency(CurrencyType.SoulStone, 25);
                summary = "已领【聚灵灌顶】：魂晶 +25！";
            }
            else if (pickIdx == 1)
            {
                Profile.SetExtInt("encounter_atk_buff_until", (int)(Clock.UtcNowSeconds + EncounterAtkBuffDurationSec), monotonicMax: false);
                Profile.SetExtInt("encounter_atk_buff_active", 1, monotonicMax: false);
                _hadEncounterAtkBuffLastTick = true;
                Battle.RecalcStats(false);
                summary = "已启【剑意淬体】：攻击 +20%（持续 10 分钟）！";
            }
            else
            {
                AddCurrency(CurrencyType.Jade, 60);
                AddCurrency(CurrencyType.ArcaneDust, dustGift);
                summary = $"已领【仙玉馈赠】：灵玉 +60 · 红晶 +{dustGift:N0}！";
            }

            ActiveEncounter.ImmortalResolved = true;
            ActiveEncounter.LastResultMsg = summary;
            PushLog($"【剑仙传功】{summary}");
            MarkEncounterCompleted();
            return true;
        }

        public bool TryClaimImmortalAllByAd(out string summary)
        {
            summary = "";
            if (!ActiveEncounter.Active || ActiveEncounter.Kind != InkEncounterKind.SwordImmortal || ActiveEncounter.ImmortalResolved)
                return false;

            float scale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            int dustGift = Math.Max(180, (int)Math.Round(240 * scale));
            AddCurrency(CurrencyType.SoulStone, 25);
            Profile.SetExtInt("encounter_atk_buff_until", (int)(Clock.UtcNowSeconds + EncounterAtkBuffDurationSec), monotonicMax: false);
            Profile.SetExtInt("encounter_atk_buff_active", 1, monotonicMax: false);
            _hadEncounterAtkBuffLastTick = true;
            AddCurrency(CurrencyType.Jade, 60);
            AddCurrency(CurrencyType.ArcaneDust, dustGift);
            RecordAdWatched("encounter_immortal_all");
            Battle.RecalcStats(false);

            ActiveEncounter.ImmortalResolved = true;
            summary = $"★ 三项全收！魂晶+25 · 攻击+20%(10分) · 灵玉+60 · 红晶+{dustGift:N0}";
            ActiveEncounter.LastResultMsg = summary;
            PushLog($"【剑仙传功·三项全收】{summary}");
            MarkEncounterCompleted();
            return true;
        }

        // --- 奇遇③：古剑冢三连拔剑（0=免费首拔 / 1=60红晶再拔 / 2=观影拔太古圣剑） ---

        public const int TombSecondPullDustCost = 60;

        public bool TryPullAncientTombSword(int pullIndex, out EquipItem droppedItem, out string summary)
        {
            droppedItem = null;
            summary = "";
            if (!ActiveEncounter.Active || ActiveEncounter.Kind != InkEncounterKind.AncientSwordTomb)
                return false;
            if (pullIndex != ActiveEncounter.TombPullsUsed || pullIndex < 0 || pullIndex >= 3)
            {
                summary = "请按顺序依次拔剑";
                return false;
            }

            if (pullIndex == 1)
            {
                if (!SpendCurrency(CurrencyType.ArcaneDust, TombSecondPullDustCost))
                {
                    summary = $"红晶不足（需 {TombSecondPullDustCost} 红晶）";
                    return false;
                }
            }
            else if (pullIndex == 2)
            {
                RecordAdWatched("encounter_tomb_pull3");
            }

            int rarityBoost = pullIndex == 0 ? 2 : (pullIndex == 1 ? 3 : 4);
            droppedItem = Battle.RollEquipDrop(rarityBoost, pullIndex == 2 ? 0.55f : 0.25f);
            var cur = Battle.Equipped[(int)droppedItem.Slot];
            bool equipped = cur == null || Battle.PreviewEquipPowerDelta(droppedItem) > 0;
            if (equipped)
                Battle.EquipDirect(droppedItem);
            else
                Battle.SalvageItem(droppedItem, true);
            RegisterCodexFromEquip(droppedItem, true);

            int soulBonus = pullIndex == 0 ? 15 : (pullIndex == 1 ? 20 : 30);
            int jadeBonus = pullIndex == 0 ? 20 : (pullIndex == 1 ? 40 : 60);
            AddCurrency(CurrencyType.SoulStone, soulBonus);
            AddCurrency(CurrencyType.Jade, jadeBonus);
            if (pullIndex == 2) AddCurrency(CurrencyType.SummonTicket, 1);

            ActiveEncounter.TombPullsUsed++;
            string gearTxt = equipped ? $"直穿[{droppedItem.Name}]" : $"[{droppedItem.Name}]化红晶";
            string extraTicket = pullIndex == 2 ? " · 唤灵符+1" : "";
            summary = $"第 {pullIndex + 1} 剑出鞘！{gearTxt} · 魂晶+{soulBonus} · 灵玉+{jadeBonus}{extraTicket}";
            ActiveEncounter.LastResultMsg = summary;
            PushLog($"【古剑冢拔剑】{summary}");

            if (ActiveEncounter.TombPullsUsed == 1)
                MarkEncounterCompleted();
            else
                CommitMutation(MutationFlags.Stats | MutationFlags.Save | MutationFlags.RedDots);
            return true;
        }

        // --- 奇遇④：剑魔残影赌约（0=稳收灵礼 / 1=策略博弈3倍大奖 / 2=观影必胜全收） ---

        public bool TryResolveDemonWager(int choice, out string summary)
        {
            summary = "";
            if (!ActiveEncounter.Active || ActiveEncounter.Kind != InkEncounterKind.DemonWager || ActiveEncounter.TacticalResolved)
                return false;

            float scale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
            int baseDust = Math.Max(220, (int)Math.Round(280 * scale));

            if (choice == 0)
            {
                AddCurrency(CurrencyType.Jade, 65);
                AddCurrency(CurrencyType.ArcaneDust, baseDust);
                AddCurrency(CurrencyType.SoulStone, 22);
                summary = $"稳收剑魔贡礼：灵玉+65 · 红晶+{baseDust:N0} · 魂晶+22";
            }
            else if (choice == 2)
            {
                RecordAdWatched("encounter_wager_win");
                AddCurrency(CurrencyType.DungeonTicket, 2);
                AddCurrency(CurrencyType.EnhanceStone, 15);
                AddCurrency(CurrencyType.TalentScroll, 30);
                AddCurrency(CurrencyType.SoulStone, 50);
                AddCurrency(CurrencyType.SummonTicket, 1);
                summary = "★ 剑魔折服全收！秘境令+2 · 精铁+15 · 残卷+30 · 魂晶+50 · 唤灵符+1";
            }
            else
            {
                // 暴击与战力越高胜率越高（基础 68% + 暴击加成最高 92%），失利亦享丰厚慰问
                double winChance = Math.Clamp(0.68 + Battle.Stats.CritRate * 0.45, 0.68, 0.94);
                bool won = _metaRng.NextDouble() < winChance;
                if (won)
                {
                    AddCurrency(CurrencyType.DungeonTicket, 2);
                    AddCurrency(CurrencyType.EnhanceStone, 14);
                    AddCurrency(CurrencyType.TalentScroll, 28);
                    AddCurrency(CurrencyType.SoulStone, 42);
                    summary = "★ 赌约大捷！斩灭剑魔残影，赢 3× 大奖：秘境令+2 · 精铁+14 · 残卷+28 · 魂晶+42";
                }
                else
                {
                    int consolationDust = Math.Max(140, (int)Math.Round(160 * scale));
                    AddCurrency(CurrencyType.SoulStone, 18);
                    AddCurrency(CurrencyType.ArcaneDust, consolationDust);
                    summary = $"惜败一招！领悟剑意获慰问礼：魂晶+18 · 红晶+{consolationDust:N0}";
                }
            }

            ActiveEncounter.TacticalResolved = true;
            ActiveEncounter.LastResultMsg = summary;
            PushLog($"【剑魔赌约】{summary}");
            MarkEncounterCompleted();
            return true;
        }

        // --- 奇遇⑤：天工神匠游历（0=免费最低槽位锻造+1 / 1=观影大师连铸+3并赠红晶灵玉） ---

        public bool TryResolveMasterBlacksmith(bool useAd, out int levelsAdded, out string summary)
        {
            levelsAdded = 0;
            summary = "";
            if (!ActiveEncounter.Active || ActiveEncounter.Kind != InkEncounterKind.MasterBlacksmith || ActiveEncounter.TacticalResolved)
                return false;

            int steps = useAd ? 3 : 1;
            if (useAd) RecordAdWatched("encounter_blacksmith_3x");

            int lastSlot = 0;
            for (int k = 0; k < steps; k++)
            {
                int minSlot = 0;
                int minLv = Profile.SlotEnhanceLevels[0];
                for (int sl = 1; sl < 12; sl++)
                {
                    if (Profile.SlotEnhanceLevels[sl] < minLv)
                    {
                        minLv = Profile.SlotEnhanceLevels[sl];
                        minSlot = sl;
                    }
                }
                Profile.SlotEnhanceLevels[minSlot]++;
                Profile.TotalEnhances++;
                RecordDailyActivityAction("daily_act_enhances", 1);
                lastSlot = minSlot;
                levelsAdded++;
            }

            if (useAd)
            {
                float scale = MetaConfig.GetStageEconomyScale(Math.Max(Battle.StageIndex, Profile.HighestStageCleared + 1));
                int dust = Math.Max(260, (int)Math.Round(340 * scale));
                AddCurrency(CurrencyType.ArcaneDust, dust);
                AddCurrency(CurrencyType.Jade, 80);
                summary = $"★ 天工连铸 +{levelsAdded} 级（免费免铜钱）· 红晶+{dust:N0} · 灵玉+80";
            }
            else
            {
                AddCurrency(CurrencyType.EnhanceStone, 8);
                summary = $"天工淬炼【{SimBalance.SlotNames[lastSlot]}】免费 +1 级 · 精铁+8";
            }

            ActiveEncounter.TacticalResolved = true;
            ActiveEncounter.LastResultMsg = summary;
            PushLog($"【天工神匠】{summary}");
            MarkEncounterCompleted();
            return true;
        }

        // --- 奇遇⑥：墨火狂潮降临（0=免费 30s 攻速+25%狂潮 / 1=观影 90s 极速狂潮 + 60 魂晶） ---

        public bool TryActivateLootFrenzy(bool useAd, out string summary)
        {
            summary = "";
            if (!ActiveEncounter.Active || ActiveEncounter.Kind != InkEncounterKind.LootFrenzyPortal || ActiveEncounter.TacticalResolved)
                return false;

            int dur = useAd ? EncounterFrenzyDurationAdSec : EncounterFrenzyDurationFreeSec;
            if (useAd) RecordAdWatched("encounter_frenzy_90s");

            long baseUntil = Math.Max(Clock.UtcNowSeconds, Profile.GetExtInt("encounter_frenzy_until", 0));
            Profile.SetExtInt("encounter_frenzy_until", (int)(baseUntil + dur), monotonicMax: false);
            Profile.SetExtInt("encounter_frenzy_active", 1, monotonicMax: false);
            _hadEncounterFrenzyLastTick = true;
            Battle.AddSwordIntent(50f);
            Battle.RecalcStats(false);

            int soul = useAd ? 60 : 30;
            AddCurrency(CurrencyType.SoulStone, soul);
            if (useAd) AddCurrency(CurrencyType.Jade, 60);

            summary = useAd
                ? $"★ 墨火极速狂潮 90 秒开启！攻速+25% · 剑意+50% · 魂晶+{soul} · 灵玉+60"
                : $"墨火狂潮 30 秒开启！攻速+25% · 剑意+50% · 魂晶+{soul}";
            ActiveEncounter.TacticalResolved = true;
            ActiveEncounter.LastResultMsg = summary;
            PushLog($"【墨火狂潮】{summary}");
            MarkEncounterCompleted();
            return true;
        }
    }
}
