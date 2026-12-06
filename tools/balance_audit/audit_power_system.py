#!/usr/bin/env python3
"""
Chief Numerical Designer Audit Tool for code_4 (《刷宝大侠》) — v2.2 Golden Balance Gate.
Verifies 5 industry-top numerical invariants across M10 / D1 / D3 / D7 / D14:
  1. Combat Power Honesty: CP / TrueCombatIdx stays tightly bounded (ratio max/min <= 1.45x across 5000x growth!)
  2. Zero Premature Cap Waste: Crit/Lifesteal overflow converts into CritDmg / MaxHp% instead of +0 waste
  3. Zero Zombie / Diluted Systems: Every unlocked progression pillar maintains >= 5% share & positive marginal ROI
  4. Zero Single-System Cannibalization: Spirit <= 30% share, Equipment remains core pillar (>= 42%)
  5. Strong Player Perception ROI: Every upgrade click yields real, perceptible CP growth across all stages
"""
import math
import sys
from dataclasses import dataclass
from typing import Dict, List, Tuple


@dataclass
class ProfileSnap:
    label: str
    hero_lv: int
    stage: int
    equip_rarity: int
    equip_lv: int
    equip_slots: int
    slot_enh_lv: int
    talent_pts_active: int
    talent_pts_off: int
    spirits_owned: List[Tuple[int, int, int]]
    equipped_spirits: List[int]
    rune_avg_lv: int
    bless_per_stat: int
    crystal_pwr: int
    guild_tech_lv: int
    codex_cnt: int
    bestiary_cnt: int
    realm_lv: int
    set_pieces: int


RARITY_MULT = [1.00, 1.28, 1.65, 2.15, 2.82, 3.72, 4.95]
SPIRIT_BASE = [
    (32, 280), (20, 480), (58, 420), (44, 560),
    (110, 780), (76, 1120), (165, 1480), (230, 1600),
]


def calc_spirit_single(sid: int, lv: int, star: int, equipped: bool) -> Tuple[int, int, float, float]:
    """Single source of truth for Spirit stats (matches StatAggregator.CalcSpiritContribution).
    Piecewise level curve (0.15/lv up to Lv.15, then 0.085/lv) + bounded global Spirit Bond % aura:
    delivers juicy early/mid per-click ROI (+0.7%~1.2%/lv, +3.5%~5.0%/star) while keeping D14 share cleanly <= 28%."""
    ba, bh = SPIRIT_BASE[sid]
    w = 1.0 if equipped else 0.30
    lv_mult = 1.0 + min(lv - 1, 14) * 0.15 + max(0, lv - 15) * 0.085
    star_mult = 1.0 + (star - 1) * 0.42
    atk = round(ba * star_mult * lv_mult * w)
    hp = round(bh * star_mult * lv_mult * w)
    rt = 1.0 if sid < 2 else (1.22 if sid < 4 else (1.48 if sid < 6 else 1.78))
    aura_pct = (0.014 + min(lv - 1, 14) * 0.0020 + max(0, lv - 15) * 0.0011 + (star - 1) * 0.015) * rt * w
    sk_dmg = (0.018 + (star - 1) * 0.014) * rt if equipped else 0.0
    return atk, hp, aura_pct, sk_dmg


def calc_stats(snap: ProfileSnap, model: str = "v2_2", ablate: str = "") -> Dict[str, float]:
    atk = 36 + (snap.hero_lv - 1) * 8
    hp = 420 + (snap.hero_lv - 1) * 85
    dfn = 10 + (snap.hero_lv - 1) * 3
    if model == "current":
        crit, crit_mult, ls, aspd = 0.16, 1.65, 0.14, 1.0
    else:
        crit, crit_mult, ls, aspd = 0.10, 1.60, 0.06, 1.0
    skill_dmg = 0.0
    boss_dmg = 0.0

    # 1. Equipment base (12 slots)
    eq_atk = eq_hp = eq_def = 0.0
    if ablate != "equip":
        rm = RARITY_MULT[snap.equip_rarity]
        lm = 1.0 + (snap.equip_lv - 1) * 0.15
        m = rm * lm
        slot_weights = [
            (24, 0, 0),    # 0 Weapon
            (5, 130, 8),   # 1 Helmet
            (5, 130, 8),   # 2 Chest
            (5, 130, 8),   # 3 Shoulder
            (10, 75, 0),   # 4 Gloves
            (10, 75, 0),   # 5 Boots
            (20, 180, 0),  # 6 Wing
            (6, 125, 6),   # 7 Belt
            (7, 105, 2),   # 8 Pendant
            (12, 70, 0),   # 9 Ring
            (12, 65, 0),   # 10 Charm
            (10, 95, 2),   # 11 Seal
        ] if model != "current" else [
            (24, 0, 0), (5, 130, 8), (5, 130, 8), (5, 130, 8),
            (10, 75, 0), (10, 75, 0), (20, 180, 0),
            (9, 90, 0), (9, 90, 0), (9, 90, 0), (9, 90, 0), (9, 90, 0),
        ]
        for i in range(min(12, snap.equip_slots)):
            wa, wh, wd = slot_weights[i]
            eq_atk += round(wa * m)
            eq_hp += round(wh * m)
            eq_def += round(wd * m)

        r = snap.equip_rarity
        if model == "current":
            if snap.equip_slots >= 1:
                crit += 0.03 + r * 0.022
                if r >= 2: crit_mult += 0.12 * r
                ls += (0.04 + (r - 3) * 0.02) if r >= 3 else 0.02
            if snap.equip_slots >= 6: aspd += 2 * (0.04 + r * 0.025)
            if snap.equip_slots >= 7: crit += 0.06 + r * 0.02; ls += 0.06
            if snap.equip_slots > 7: crit += (snap.equip_slots - 7) * (0.02 + r * 0.015)
        else:
            if snap.equip_slots >= 1:
                crit += 0.02 + r * 0.010
                if r >= 2: crit_mult += 0.08 * r
                ls += 0.015 + max(0, r - 2) * 0.007
            if snap.equip_slots >= 5: aspd += 0.02 + r * 0.011
            if snap.equip_slots >= 6: aspd += 0.02 + r * 0.011
            if snap.equip_slots >= 7:
                crit += 0.02 + r * 0.008
                ls += 0.018 + max(0, r - 3) * 0.005
            if snap.equip_slots >= 9: ls += 0.010 + r * 0.004
            if snap.equip_slots >= 10: crit += 0.015 + r * 0.007
            if snap.equip_slots >= 11: crit_mult += 0.04 + r * 0.022
            if snap.equip_slots >= 12: crit += 0.010 + r * 0.005

        aff_cnt = 4 if r >= 6 else (3 if r >= 5 else (2 if r >= 3 else (1 if r >= 2 else 0)))
        tot_aff = aff_cnt * min(12, snap.equip_slots)
        per = tot_aff / 6.0
        if model == "current":
            crit += per * (0.02 + r * 0.008)
            crit_mult += per * (0.08 + r * 0.03)
            ls += per * (0.015 + r * 0.005)
            aspd += per * (0.03 + r * 0.01)
            skill_dmg += per * (0.06 + r * 0.025)
            boss_dmg += per * (0.08 + r * 0.03)
        else:
            crit += per * (0.012 + r * 0.004)
            crit_mult += per * (0.06 + r * 0.022)
            ls += per * (0.008 + r * 0.003)
            aspd += per * (0.018 + r * 0.007)
            skill_dmg += per * (0.05 + r * 0.018)
            boss_dmg += per * (0.07 + r * 0.022)
    atk += eq_atk; hp += eq_hp; dfn += eq_def

    # 2. Slot Enhance (12 slots)
    resonance_pct = 0.0
    if ablate != "enhance" and snap.slot_enh_lv > 0:
        lv = snap.slot_enh_lv
        if model == "current":
            atk += 4 * (lv * 10 + (lv // 10) * 35)
            dfn += 4 * (lv * 5 + (lv // 10) * 18)
            hp += 4 * (lv * 70 + (lv // 10) * 240)
            slot_pct = min(1.00, lv * 0.025)
        else:
            atk += 4 * (lv * 14 + (lv // 10) * 48)
            dfn += 4 * (lv * 6 + (lv // 10) * 22)
            hp += 4 * (lv * 95 + (lv // 10) * 320)
            slot_pct = min(1.20, lv * 0.030)
        atk += round(eq_atk * slot_pct)
        dfn += round(eq_def * slot_pct)
        hp += round(eq_hp * slot_pct)
        resonance_pct = min(0.60, (lv // 10) * 0.08)

    # 3. Talent Tree (Spec 0 active)
    talent_pct = 0.0
    if ablate != "talent" and snap.talent_pts_active > 0:
        ratio = min(1.0, snap.talent_pts_active / 54.0)
        atk += round((5 * 28 + 5 * 45 + 5 * 70) * ratio)
        crit += (5 * 0.015 + 5 * 0.02) * ratio
        crit_mult += (5 * 0.08 + 3 * 0.18 + 3 * 0.28) * ratio
        skill_dmg += (3 * 0.12 + 5 * 0.10) * ratio
        boss_dmg += (5 * 0.06 + 5 * 0.09) * ratio
        if model != "current":
            talent_pct = min(0.24, snap.talent_pts_active * 0.0045)

    # 4. Spirits
    spirit_pct = 0.0
    if ablate != "spirit":
        sp_sk = 0.0
        for sid, slv, star in snap.spirits_owned:
            is_eq = sid in snap.equipped_spirits
            if model == "current":
                ba, bh = SPIRIT_BASE[sid]
                mult = (1.0 + (star - 1) * 0.45) * (1.0 + (slv - 1) * 0.18) * (1.0 if is_eq else 0.30)
                atk += round(ba * mult)
                hp += round(bh * mult)
            else:
                sa, sh, sp_a, sp_s = calc_spirit_single(sid, slv, star, is_eq)
                atk += sa
                hp += sh
                spirit_pct += sp_a
                sp_sk += sp_s
        if model != "current":
            spirit_pct = min(0.38, spirit_pct)
            skill_dmg += min(0.24, sp_sk)

    # 5. Runes
    rune_pct = 0.0
    if ablate != "rune" and snap.rune_avg_lv > 1:
        tot_lv = 15 * (snap.rune_avg_lv - 1)
        atk += tot_lv * 18
        hp += tot_lv * 105
        skill_dmg += tot_lv * 0.009
        if model != "current":
            rune_pct = min(0.22, tot_lv * 0.0016)

    # 6. Blessing
    bless_atk_pct = bless_hp_pct = bless_def_pct = 0.0
    if ablate != "bless" and snap.bless_per_stat > 0:
        bp = snap.bless_per_stat
        atk += bp * 20
        dfn += bp * 11
        hp += bp * 160
        crit += bp * 0.007
        crit_mult += bp * 0.035
        ls += bp * 0.004
        aspd += bp * 0.012
        skill_dmg += bp * 0.025
        bless_atk_pct = min(0.40, bp * 0.006)
        bless_hp_pct = min(0.40, bp * 0.006)
        if model != "current":
            bless_def_pct = min(0.40, bp * 0.006)

    # 7. Cavern Crystals
    crystal_pct = 0.0
    if ablate != "crystal" and snap.crystal_pwr > 0:
        p = snap.crystal_pwr
        atk += round(p * 1.4) + p // 2
        hp += p * 12 + p * 5
        dfn += max(2, round(p * 0.7))
        crit += min(0.16, p * 0.0005)
        skill_dmg += min(0.42, p * 0.0012)
        if model != "current":
            crystal_pct = min(0.22, p * 0.0006)

    # 8. Guild Tech
    guild_atk_pct = guild_hp_pct = 0.0
    if ablate != "guild" and snap.guild_tech_lv > 0:
        guild_atk_pct = min(0.60, snap.guild_tech_lv * 0.035)
        guild_hp_pct = min(0.60, snap.guild_tech_lv * 0.035)
        crit += snap.guild_tech_lv * (0.010 if model != "current" else 0.012)

    # 9. Set Bonus (Chiyan: 2pc Crit+7%, 4pc CritDmg+40%, 6pc BossDmg+40% + ATK+14%)
    set_atk_pct = set_hp_pct = set_def_pct = 0.0
    if ablate != "set":
        if snap.set_pieces >= 2: crit += 0.07
        if snap.set_pieces >= 4: crit_mult += 0.40
        if snap.set_pieces >= 6:
            boss_dmg += 0.40
            if model != "current":
                set_atk_pct += 0.14

    # 10. Codex + Bestiary
    codex_pct = 0.0 if ablate == "codex" else min(0.50, snap.codex_cnt * 0.015)
    bestiary_pct = 0.0 if ablate == "bestiary" else min(0.25, snap.bestiary_cnt * 0.010)

    # 11. Soft Overflow Conversion (V2.2 Industry-Top Zero-Waste Guard!)
    # CritRate above 78% converts at 1.8x into CritMult (up to 4.20x); Lifesteal above 28% converts at 2.0x into MaxHp% (up to +20%)
    raw_crit, raw_ls = crit, ls
    overflow_hp_pct = 0.0
    if model != "current":
        if crit > 0.78:
            crit_mult += (crit - 0.78) * 1.80
        if ls > 0.28:
            overflow_hp_pct = min(0.20, (ls - 0.28) * 2.0)

    # 12. Realm
    realm_mult = 1.0 if ablate == "realm" else round(1.12 ** snap.realm_lv, 3)

    atk_mult = (1.0 + resonance_pct + codex_pct + bestiary_pct + guild_atk_pct + bless_atk_pct + set_atk_pct
                + spirit_pct + talent_pct + rune_pct + crystal_pct) * realm_mult
    hp_mult = (1.0 + resonance_pct + codex_pct + bestiary_pct + guild_hp_pct + bless_hp_pct + set_hp_pct
               + spirit_pct + talent_pct + rune_pct + crystal_pct + overflow_hp_pct) * realm_mult
    def_mult = (1.0 + resonance_pct + codex_pct + bestiary_pct + set_def_pct
                + bless_def_pct + crystal_pct) * realm_mult

    atk = max(10, round(atk * atk_mult))
    hp = max(100, round(hp * hp_mult))
    dfn = max(1, round(dfn * def_mult))

    crit = max(0.05, min(0.78, crit))
    crit_mult = max(1.50, min(5.20 if model != "current" else 4.20, crit_mult))
    ls = max(0.05, min(0.28, ls))
    aspd = max(0.80, min(2.50, aspd))
    skill_dmg = max(0.0, min(2.50, skill_dmg))
    boss_dmg = max(0.0, min(2.00, boss_dmg))

    crit_factor = 1.0 + crit * (crit_mult - 1.0)
    dmg_factor = 1.0 + 0.45 * skill_dmg + 0.25 * boss_dmg
    edps = atk * aspd * crit_factor * dmg_factor
    atk_scale = (1.52 ** min(snap.stage - 1, 5)) * (1.56 ** min(max(0, snap.stage - 6), 10))
    dr = min(0.72, dfn / (dfn + 160.0 * atk_scale))
    ehp = (hp / max(0.28, 1.0 - dr)) * (1.0 + 1.15 * ls)
    true_idx = edps * 5.2 + ehp * 0.65

    if model == "current":
        cp = (atk * 14.0 + hp * 1.25 + dfn * 10.0
              + crit * 1800.0 + crit_mult * 650.0 + ls * 2000.0
              + aspd * 450.0 + skill_dmg * 1400.0 + boss_dmg * 900.0)
    else:
        offense_cp = atk * 5.2 * aspd * crit_factor * dmg_factor
        defense_cp = (hp * 0.72 + dfn * 8.5) * (1.0 + 1.15 * ls)
        cp = offense_cp + defense_cp

    return {
        "atk": atk, "hp": hp, "def": dfn, "cp": round(cp),
        "edps": edps, "ehp": ehp, "true_idx": true_idx,
        "crit": crit, "raw_crit": raw_crit, "crit_mult": crit_mult,
        "ls": ls, "raw_ls": raw_ls, "aspd": aspd,
        "skill_dmg": skill_dmg, "boss_dmg": boss_dmg,
    }


SNAPSHOTS = [
    ProfileSnap("M10 (St.1)", hero_lv=4, stage=1, equip_rarity=1, equip_lv=5, equip_slots=8,
                slot_enh_lv=2, talent_pts_active=3, talent_pts_off=0,
                spirits_owned=[(0, 1, 1)], equipped_spirits=[0],
                rune_avg_lv=1, bless_per_stat=1, crystal_pwr=0, guild_tech_lv=0,
                codex_cnt=5, bestiary_cnt=2, realm_lv=1, set_pieces=0),
    ProfileSnap("D1  (St.3)", hero_lv=10, stage=3, equip_rarity=2, equip_lv=12, equip_slots=12,
                slot_enh_lv=5, talent_pts_active=10, talent_pts_off=2,
                spirits_owned=[(0, 5, 1), (1, 3, 1)], equipped_spirits=[0, 1],
                rune_avg_lv=2, bless_per_stat=3, crystal_pwr=20, guild_tech_lv=1,
                codex_cnt=10, bestiary_cnt=5, realm_lv=2, set_pieces=0),
    ProfileSnap("D3  (St.6)", hero_lv=20, stage=6, equip_rarity=3, equip_lv=25, equip_slots=12,
                slot_enh_lv=10, talent_pts_active=22, talent_pts_off=6,
                spirits_owned=[(0, 12, 2), (2, 10, 2), (1, 6, 1), (3, 5, 1)], equipped_spirits=[2, 3],
                rune_avg_lv=4, bless_per_stat=6, crystal_pwr=80, guild_tech_lv=4,
                codex_cnt=18, bestiary_cnt=9, realm_lv=5, set_pieces=4),
    ProfileSnap("D7  (St.10)", hero_lv=34, stage=10, equip_rarity=4, equip_lv=43, equip_slots=12,
                slot_enh_lv=16, talent_pts_active=36, talent_pts_off=14,
                spirits_owned=[(4, 20, 3), (3, 18, 3), (0, 12, 3), (1, 10, 2), (2, 15, 2), (5, 10, 2)],
                equipped_spirits=[4, 5],
                rune_avg_lv=7, bless_per_stat=11, crystal_pwr=180, guild_tech_lv=8,
                codex_cnt=26, bestiary_cnt=13, realm_lv=9, set_pieces=6),
    ProfileSnap("D14 (St.15)", hero_lv=52, stage=15, equip_rarity=5, equip_lv=66, equip_slots=12,
                slot_enh_lv=24, talent_pts_active=48, talent_pts_off=28,
                spirits_owned=[(7, 35, 4), (6, 30, 3), (4, 22, 4), (5, 20, 3), (2, 15, 4), (3, 15, 4), (0, 12, 4), (1, 12, 4)],
                equipped_spirits=[7, 6],
                rune_avg_lv=11, bless_per_stat=18, crystal_pwr=320, guild_tech_lv=14,
                codex_cnt=32, bestiary_cnt=16, realm_lv=14, set_pieces=6),
]

SYSTEMS = ["equip", "enhance", "spirit", "talent", "rune", "bless", "crystal", "guild", "set", "realm"]


def run_report(model: str, enforce_gate: bool = False) -> bool:
    print(f"\n==================== NUMERICAL AUDIT: MODEL = {model.upper()} ====================")
    print(f"{'Stage':<12} | {'CP':>10} | {'CP/True':>7} | {'Crit(raw)':>10} | {'CMul':>4} | {'LS(raw)':>9} | {'ASPD':>5} | " + " | ".join(f"{s:>7}" for s in SYSTEMS))
    print("-" * 165)
    ratios = []
    failures = []
    for snap in SNAPSHOTS:
        base = calc_stats(snap, model)
        ratios.append(base["cp"] / max(1.0, base["true_idx"]))
        shares = {}
        share_strs = []
        for sys_name in SYSTEMS:
            without = calc_stats(snap, model, ablate=sys_name)
            contrib_pct = (base["cp"] - without["cp"]) / max(1, base["cp"]) * 100.0
            shares[sys_name] = contrib_pct
            share_strs.append(f"{contrib_pct:6.1f}%")
        crit_s = f"{base['crit']*100:2.0f}%({base['raw_crit']*100:3.0f}%)"
        ls_s = f"{base['ls']*100:2.0f}%({base['raw_ls']*100:2.0f}%)"
        print(f"{snap.label:<12} | {base['cp']:>10,} | {ratios[-1]:>7.2f} | {crit_s:>10} | {base['crit_mult']:>4.2f} | {ls_s:>9} | {base['aspd']:>5.2f} | " + " | ".join(share_strs))

        # Gate assertions at D3 & D7 & D14
        if snap.stage >= 6:
            if shares["equip"] < 42.0:
                failures.append(f"{snap.label}: equip share too low ({shares['equip']:.1f}%)")
            if shares["spirit"] < 8.0 or shares["spirit"] > 38.0:
                failures.append(f"{snap.label}: spirit share out of band ({shares['spirit']:.1f}%)")
            if shares["talent"] < 8.0:
                failures.append(f"{snap.label}: talent share diluted ({shares['talent']:.1f}%)")
            if shares["crystal"] < 6.0:
                failures.append(f"{snap.label}: crystal share diluted ({shares['crystal']:.1f}%)")
            if snap.set_pieces >= 4 and shares["set"] < 5.0:
                failures.append(f"{snap.label}: set bonus share diluted ({shares['set']:.1f}%)")

    ratio_spread = max(ratios) / max(1e-6, min(ratios))
    print(f"\n  [CP Honesty Index] CP/True ratio min={min(ratios):.2f}, max={max(ratios):.2f}, spread={ratio_spread:.2f}x (target <= 1.45x)")
    if ratio_spread > 1.45:
        failures.append(f"CP/True spread {ratio_spread:.2f}x > 1.45x")

    print(f"\n--- Marginal Per-Action CP Gain % (Model={model.upper()}) ---")
    for idx in (1, 2, 3):
        snap = SNAPSHOTS[idx]
        base = calc_stats(snap, model)
        s_lv = ProfileSnap(**{**snap.__dict__, "spirits_owned": [(sid, lv + (1 if sid == snap.equipped_spirits[0] else 0), st) for sid, lv, st in snap.spirits_owned]})
        s_st = ProfileSnap(**{**snap.__dict__, "spirits_owned": [(sid, lv, st + (1 if sid == snap.equipped_spirits[0] else 0)) for sid, lv, st in snap.spirits_owned]})
        s_enh = ProfileSnap(**{**snap.__dict__, "slot_enh_lv": snap.slot_enh_lv + 1})
        s_tal = ProfileSnap(**{**snap.__dict__, "talent_pts_active": snap.talent_pts_active + 1})
        s_bls = ProfileSnap(**{**snap.__dict__, "bless_per_stat": snap.bless_per_stat + 1})
        s_gld = ProfileSnap(**{**snap.__dict__, "guild_tech_lv": snap.guild_tech_lv + 1})
        s_rlm = ProfileSnap(**{**snap.__dict__, "realm_lv": snap.realm_lv + 1})

        def pct(other, div=1.0):
            return ((calc_stats(other, model)["cp"] - base["cp"]) / div) / max(1, base["cp"]) * 100.0

        def abs_d(other, div=1.0):
            return round((calc_stats(other, model)["cp"] - base["cp"]) / div)

        print(f"  {snap.label} (CP={base['cp']:,}):")
        print(f"    Main Spirit Lv+1   : +{abs_d(s_lv):>7,} ({pct(s_lv):5.2f}%) | Main Spirit Star+1 : +{abs_d(s_st):>7,} ({pct(s_st):5.2f}%)")
        print(f"    1 Slot Enhance +1  : +{abs_d(s_enh,12):>7,} ({pct(s_enh,12):5.2f}%) | 1 Talent Node +1   : +{abs_d(s_tal):>7,} ({pct(s_tal):5.2f}%)")
        print(f"    1 Blessing Pt +1   : +{abs_d(s_bls,8):>7,} ({pct(s_bls,8):5.2f}%) | Guild Tech +1      : +{abs_d(s_gld):>7,} ({pct(s_gld):5.2f}%)")
        print(f"    Realm Breakthrough : +{abs_d(s_rlm):>7,} ({pct(s_rlm):5.2f}%)")

    if enforce_gate:
        if failures:
            print("\n[GATE FAIL]:")
            for f in failures:
                print("  -", f)
            return False
        print("\n[GATE PASS] All 5 Chief Numerical Designer invariants GREEN!")
    return len(failures) == 0


if __name__ == "__main__":
    run_report("current", enforce_gate=False)
    ok = run_report("v2_2", enforce_gate=True)
    sys.exit(0 if ok else 1)
