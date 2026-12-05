using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 武学殿全高商业页面（完全对标视频 2 0:49~1:20）：
    /// - 底部 5 枚六角页签：心法 / 符文 / 刻印 / 赐福 / 强化；
    /// - 心法树：顶部专精横牌 + 右上「总属性 / 流派预设」快捷圆章 + 节点绿标「可升级」+ 点击核心大圆槽弹出羊皮纸【技能与符文详情弹窗】！
    /// - 符文刻印祭坛：水墨悬浮灵晶神台 + 保底进度 + 跳过动画 + 每日免费/单抽/十连 + 3×4 爆发结果弹窗！
    /// - 经脉赐福：8 维属性自由加点（- / + 实时预览 / 一键重置 / 确认加点战力飙升）！
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        void BuildMartialTemple()
        {
            int gold = _session.GetCurrency(CurrencyType.Gold);
            int stones = _session.GetCurrency(CurrencyType.EnhanceStone);
            int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            int jade = _session.GetCurrency(CurrencyType.Jade);

            string[] tabTitles = { "心法", "符文", "刻印", "赐福", "强化" };
            string bgKey = _martialTab == 2 ? "ui_engraving_altar_bg" : "ui_talent_bg";
            string resTxt = _martialTab == 2
                ? $"残卷 {scrolls}  |  灵玉 {jade}  |  今日免费 {_session.Profile.DailyFreeEngravingLeft}"
                : _martialTab == 3
                    ? $"可用赐福点 {_session.GetFreeBlessingPoints()} / {_session.GetTotalBlessingPoints()}"
                    : $"残卷 {scrolls}  |  铜钱 {gold}  |  精铁 {stones}";
            SetFullHeader($"武学殿 · {tabTitles[_martialTab]}", _martialTab == 2 ? "ic_jade" : "ic_scroll", resTxt, bgKey, true);

            BuildBottomHexTabs(tabTitles, _martialTab, idx =>
            {
                _martialTab = idx;
                ClearPendingBless();
                RebuildContent(DrawerKind.Martial);
            });

            switch (_martialTab)
            {
                case 0: BuildVisualTalentTree(scrolls); break;
                case 1: BuildMartialSkillTab(scrolls); break;
                case 2: BuildRuneEngravingAltar(scrolls, jade); break;
                case 3: BuildMeridianBlessingTab(); break;
                default: BuildMartialEnhanceTab(gold, stones); break;
            }
        }

        // ==================== 页签 0：商业顶级视觉化心法树（严格对标《无尽宝藏》frame_035.jpg × 东方古铜武学殿堂！） ====================

        static int ResolveTalentIconIndex(TalentNodeDef def, int localIdx)
        {
            // 按 16 枚全手绘国风武学图标（talent_ic_0..15）真实语义精准对应！
            switch (def.StatKind)
            {
                case TalentStatKind.AttackFlat:  return localIdx % 3 == 0 ? 0 : (localIdx % 3 == 1 ? 1 : 9); // 烈焰剑/双刃/铁拳
                case TalentStatKind.CritRate:    return localIdx % 2 == 0 ? 2 : 12;                          // 暴击星芒/战号
                case TalentStatKind.CritDamage:  return localIdx % 2 == 0 ? 6 : 14;                          // 烈焰魔爪/赤血宝晶
                case TalentStatKind.MaxHpFlat:   return 4;                                                   // 碧玉血莲
                case TalentStatKind.DefenseFlat: return localIdx % 2 == 0 ? 3 : 13;                          // 盘龙盾/玄金战甲
                case TalentStatKind.Lifesteal:   return 7;                                                   // 噬魂血牙
                case TalentStatKind.AttackSpeed: return 8;                                                   // 疾风雷靴
                case TalentStatKind.SkillDamage: return localIdx % 2 == 0 ? 11 : 5;                          // 万剑齐发/墨岚旋风
                default:                         return localIdx % 2 == 0 ? 10 : 15;                         // 斩妖魔颅/太极八卦
            }
        }

        void BuildVisualTalentTree(int scrolls)
        {
            int activeSpec = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);

            // 顶部 3 枚古铜宣纸专精横牌（居中舒展，彻底取消左右挤死空间的长方形按钮！）
            for (int s = 0; s < 3; s++)
            {
                int spec = s;
                bool on = spec == activeSpec;
                var tabRt = UiTokens.MakeRect($"SpecBanner_{s}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-228f + s * 228f, -10f), new Vector2(210f, 66f));
                UiTokens.AddImage(tabRt, UiTokens.UiSprite(on ? "ui_btn_gold" : "ui_parchment_card"),
                    on ? Color.white : new Color(0.68f, 0.59f, 0.47f, 0.94f), true);
                UiTokens.AddText(tabRt, SkillAndTalentConfig.SpecNames[s], 26,
                    on ? UiTokens.TextDark : ArtLib.Hex("3E2E20"), TextAnchor.MiddleCenter, false, true);

                if (on)
                {
                    var tag = UiTokens.MakeColoredPill(tabRt, "OnTag", new Vector2(0f, 1f), new Vector2(4f, 10f), new Vector2(82f, 26f),
                        ArtLib.Hex("2CA850"), "已启用", 16);
                    tag.pivot = new Vector2(0f, 1f);
                }
                tabRt.gameObject.AddComponent<UiPressScale>();
                tabRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _session.SwitchActiveSpec(spec);
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                });
            }

            // 右缘优雅悬浮双圆章（「总属性」+「流派预设」，100% 复刻 frame_035.jpg 右上极简圆章！）
            BuildTalentSideCircleBtn("TotalStatsBtn", -94f, "ui_round_stats_btn", "总属性", OpenTotalStatsModal);
            BuildTalentSideCircleBtn("PresetBtn", -202f, "ui_round_preset_btn", "流派", OpenBuildPresetModal);

            // 纤雅流派副标题（浅鎏金轻提示，不抢核心树视觉焦点）
            UiTokens.AddText(
                UiTokens.MakeRect("SpecSub", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -82f), new Vector2(680f, 28f)),
                $"【{SkillAndTalentConfig.SpecNames[activeSpec]}】{SkillAndTalentConfig.SpecSubtitles[activeSpec]} · 点击大圆秘技配符文",
                18, ArtLib.Hex("EBD6A8"), TextAnchor.MiddleCenter, true, false);

            var graphRoot = UiTokens.MakeRect("TalentGraph", _fullBody, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -12f), new Vector2(960f, 1050f));

            // 对称菱形 + 分支脊柱拓扑（精准复刻 frame_035.jpg 天赋树骨架，零节点重叠！）
            Vector2[] pos =
            {
                new Vector2(-248f,  422f), // 0: 顶部左翼六角
                new Vector2( 248f,  422f), // 1: 顶部右翼六角
                new Vector2(-386f,  218f), // 2: 中上左外六角
                new Vector2(   0f,  312f), // 3: ★ 基础核心圆章
                new Vector2(-386f,   22f), // 4: 中下左外六角
                new Vector2(-204f,  -78f), // 5: 核心下方六角
                new Vector2( 232f,  122f), // 6: 右侧觉醒大六角
                new Vector2(-204f,  122f), // 7: ★ 核心旋风圆章
                new Vector2(-304f, -264f), // 8: 下部左翼六角
                new Vector2(   0f, -402f), // 9: 底部玄机六角
                new Vector2( 304f, -264f), // 10: 下部右翼六角
                new Vector2(   0f, -198f), // 11: ★ 终极奥义圆章
            };
            int[,] edges =
            {
                { 0, 3 }, { 1, 3 }, { 3, 7 }, { 3, 6 },
                { 2, 7 }, { 4, 7 }, { 7, 5 }, { 7, 11 },
                { 6, 11 }, { 8, 11 }, { 10, 11 }, { 9, 11 }
            };

            int baseIdx = activeSpec * 12;
            for (int e = 0; e < edges.GetLength(0); e++)
            {
                bool lit = _session.Profile.TalentNodeLevels[baseIdx + edges[e, 0]] > 0
                        || _session.Profile.TalentNodeLevels[baseIdx + edges[e, 1]] > 0;
                DrawTreeEdge(graphRoot, pos[edges[e, 0]], pos[edges[e, 1]], lit);
            }

            string[] keystoneIcons = { "Icons/skill_slash", "Icons/skill_whirlwind", "Icons/skill_cleave" };
            SkillId[] keystoneSkills = { SkillId.HeavySlash, SkillId.Whirlwind, SkillId.EarthCleave };
            string[] keystoneTags = { "基础", "核心", "终极" };

            for (int i = 0; i < 12; i++)
            {
                int gIdx = baseIdx + i;
                var def = SkillAndTalentConfig.TalentNodes[gIdx];
                int lv = _session.Profile.TalentNodeLevels[gIdx];
                int cost = SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv);
                bool learned = lv > 0;
                bool max = lv >= def.MaxLevel;
                bool can = !max && scrolls >= cost;
                string cleanName = def.Name.TrimStart('★');

                if (def.IsKeystone)
                {
                    int kOrder = i == 3 ? 0 : (i == 7 ? 1 : 2);
                    var skId = keystoneSkills[kOrder];
                    var nodeRt = UiTokens.MakeRect($"KeyNode_{i}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(156f, 156f));
                    if (learned || can)
                    {
                        var gRt = UiTokens.MakeRect("Glow", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(194f, 194f));
                        UiTokens.AddImage(gRt, ArtLib.CircleSoft,
                            learned ? new Color(1f, 0.78f, 0.26f, 0.48f) : new Color(0.45f, 0.92f, 0.52f, 0.28f), false, Image.Type.Simple);
                    }
                    UiTokens.AddImage(UiTokens.MakeStretch("Socket", nodeRt), UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);

                    var mask = UiTokens.MakeRect("Mask", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118f, 118f));
                    UiTokens.AddImage(mask, ArtLib.CircleSoft, Color.white, false, Image.Type.Simple);
                    mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                    var sp = ArtLib.Load(keystoneIcons[(kOrder + activeSpec) % 3]);
                    UiTokens.AddImage(UiTokens.MakeStretch("Ic", mask), sp ?? ArtLib.CircleSoft,
                        learned ? Color.white : new Color(0.74f, 0.72f, 0.70f, 0.92f), false, Image.Type.Simple);

                    // 顶部「基础/核心/终极」鎏金小标题（零丑蓝框遮挡画面！）
                    UiTokens.AddText(UiTokens.MakeRect("KTag", nodeRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(124f, 28f)),
                        keystoneTags[kOrder], 21, ArtLib.Hex("FFE9A2"), TextAnchor.MiddleCenter, true, true);

                    // 仅在可升级时右上角亮起一枚精致翠绿升级珠，绝不用大色块盖住原画！
                    if (can)
                    {
                        var dot = UiTokens.MakeRect("UpGem", nodeRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(24f, 24f));
                        UiTokens.AddImage(dot, ArtLib.CircleSoft, ArtLib.Hex("38E86E"), false, Image.Type.Simple);
                    }

                    // 下方深木渐隐铭牌（仅显示名称与等级，整洁利落）
                    var namePlaque = UiTokens.MakeRect("NmBg", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(188f, 36f));
                    UiTokens.AddImage(namePlaque, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.08f, 0.05f, 0.90f));
                    UiTokens.AddText(namePlaque, $"{cleanName} {lv}/{def.MaxLevel}", 18,
                        learned ? ArtLib.Hex("FFE67C") : ArtLib.Hex("E8DFCE"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        ProceduralSfx.I?.Play("click", 0.5f);
                        OpenSkillRuneDetailModal(skId, gIdx);
                    });
                }
                else
                {
                    bool isMastery = i == 6;
                    float sz = isMastery ? 124f : 108f;
                    var nodeRt = UiTokens.MakeRect($"HexNode_{i}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(sz, sz));
                    if (learned)
                    {
                        var glow = UiTokens.MakeRect("Glow", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sz + 26f, sz + 26f));
                        UiTokens.AddImage(glow, ArtLib.CircleSoft, new Color(1f, 0.76f, 0.24f, 0.34f), false, Image.Type.Simple);
                    }

                    UiTokens.AddImage(UiTokens.MakeStretch("Hex", nodeRt), UiTokens.UiSprite(learned ? "ui_talent_hex_on" : "ui_talent_hex_off"), Color.white, true, Image.Type.Simple);

                    // 镶嵌全手绘国风武学图标（彻底取代生硬的大号宋体字！）
                    int icIdx = ResolveTalentIconIndex(def, i);
                    float icSz = isMastery ? 72f : 62f;
                    UiTokens.AddIcon(nodeRt, "Art", UiTokens.UiSprite($"talent_ic_{icIdx}"), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(icSz, icSz),
                        learned ? Color.white : new Color(0.76f, 0.72f, 0.66f, 0.88f));

                    if (can)
                    {
                        var dot = UiTokens.MakeRect("UpGem", nodeRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(20f, 20f));
                        UiTokens.AddImage(dot, ArtLib.CircleSoft, ArtLib.Hex("38E86E"), false, Image.Type.Simple);
                    }

                    // 下方纤巧深棕铭牌：完整名称 + 等级（不生硬截断四字成语！）
                    var lblBg = UiTokens.MakeRect("LblBg", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -15f), new Vector2(168f, 30f));
                    UiTokens.AddImage(lblBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.08f, 0.05f, 0.90f));
                    UiTokens.AddText(lblBg, $"{cleanName} {lv}/{def.MaxLevel}", 18,
                        learned ? ArtLib.Hex("FFE696") : ArtLib.Hex("DDD2BE"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => TryUpgradeNodeAndRefresh(gIdx));
                }
            }

            UiTokens.MakeComicButton(_fullBody, "SpecStateBtn", new Vector2(0.5f, 0f), new Vector2(-206f, 20f), new Vector2(364f, 80f),
                $"已启用 · {SkillAndTalentConfig.SpecNames[activeSpec]}", UiBtnStyle.Stone, 24, () =>
                {
                    _session.SwitchActiveSpec((activeSpec + 1) % 3);
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                });

            UiTokens.MakeComicButton(_fullBody, "OneKeyUpgrade", new Vector2(0.5f, 0f), new Vector2(206f, 20f), new Vector2(364f, 80f),
                scrolls > 0 ? $"一 键 升 级 ({scrolls}卷)" : "残卷不足",
                scrolls > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                {
                    if (_session.OneKeyUpgradeActiveSpec() > 0)
                    {
                        ProceduralSfx.I?.Play("levelup", 0.8f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                }, scrolls > 0);
        }

        void BuildTalentSideCircleBtn(string name, float y, string iconKey, string label, Action onClick)
        {
            var rt = UiTokens.MakeRect(name, _fullBody, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-50f, y), new Vector2(88f, 112f));
            UiTokens.AddImage(rt, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);
            UiTokens.AddIcon(rt, "Ic", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(68f, 68f));
            var lblRt = UiTokens.MakeRect("L", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(92f, 26f));
            lblRt.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddText(lblRt, label, 18, ArtLib.Hex("F5E6C4"), TextAnchor.MiddleCenter, true, true);
            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                onClick?.Invoke();
            });
        }

        void OpenSkillRuneDetailModal(SkillId skillId, int talentGlobalIdx = -1)
        {
            int idx = (int)skillId;
            var sk = _session.Battle.Skills[idx];
            int skLv = _session.Profile.SkillLevels[idx];
            int curRune = _session.Profile.SkillRunes[idx];
            int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            int skCost = _session.GetSkillUpgradeScrollCost(skillId);

            ShowSubModal($"武学秘技 · {sk.Name}", 910f, 1020f, body =>
            {
                // 顶部技能主卡片（大圆技能章 + 等级 + CD + 伤害倍率，复刻视频 2 1:04！）
                var top = UiTokens.MakeRect("TopSk", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(820f, 210f));
                UiTokens.AddImage(top, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                var sock = UiTokens.MakeRect("Sock", top, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(148f, 148f));
                sock.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", sock), UiTokens.UiSprite("ui_skill_socket"), Color.white, false, Image.Type.Simple);
                var sp = ArtLib.Load(sk.IconKey);
                if (sp != null) UiTokens.AddIcon(sock, "Ic", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(116f, 116f));

                float multPct = sk.DamageMult * (1f + (skLv - 1) * 0.14f) * 100f;
                string skDesc = $"{sk.Name}   Lv.{skLv}\n冷却：{sk.Cooldown:0.0}秒   消耗怒气：{sk.RageCost:0}\n当前威能：{multPct:0}% 攻击倍率（升级+14%倍率）";
                var tRt = UiTokens.MakeRect("Txt", top, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(202f, 0f), new Vector2(-218f, 176f));
                tRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(tRt, skDesc, 22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.28f;

                // 中间 3 枚可选符文大卡（每枚带独立等级 Lv.X、碎片进度与「已装备」徽章！）
                AddSectionHeader(body, -238f, "选择流派符文（刻印可强化符文修为）");
                for (int r = 0; r < 3; r++)
                {
                    int rIdx = r;
                    var rDef = SkillAndTalentConfig.SkillRunes[idx * 3 + r];
                    bool eq = curRune == r;
                    int rLv = _session.GetRuneLevel(skillId, r);
                    int rShards = _session.GetRuneShards(skillId, r);
                    int rNeed = _session.GetRuneUpgradeNeed(rLv);
                    bool canUpRune = rLv < 15 && (rShards >= rNeed || scrolls >= rNeed);

                    var rCard = UiTokens.MakeRect($"RCard_{r}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(-276f + r * 276f, -290f), new Vector2(262f, 368f));
                    UiTokens.AddImage(rCard, UiTokens.UiSprite("ui_parchment_card"), eq ? ArtLib.Hex("FFF2CC") : Color.white);
                    if (eq)
                    {
                        UiTokens.MakeColoredPill(rCard, "EqTag", new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(128f, 34f),
                            ArtLib.Hex("2CA850"), "已装备", 18);
                    }

                    UiTokens.AddIcon(rCard, "Cr", UiTokens.UiSprite($"ic_crystal_{r + 1}"), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(88f, 88f));
                    UiTokens.AddText(UiTokens.MakeRect("Nm", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -148f), new Vector2(236f, 36f)),
                        $"{rDef.Name} Lv.{rLv}", 22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
                    UiTokens.AddText(UiTokens.MakeRect("Ds", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -186f), new Vector2(232f, 64f)),
                        $"{rDef.Desc}\n碎片 {rShards}/{rNeed}", 18, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false);

                    UiTokens.MakeComicButton(rCard, "UseBtn", new Vector2(0.5f, 0f), new Vector2(0f, 76f), new Vector2(210f, 52f),
                        eq ? "生效中" : "装配符文", eq ? UiBtnStyle.Stone : UiBtnStyle.Jade, 19, () =>
                        {
                            _session.SetSkillRune(skillId, rIdx);
                            ProceduralSfx.I?.Play("equip", 0.6f);
                            _onChanged?.Invoke();
                            OpenSkillRuneDetailModal(skillId, talentGlobalIdx);
                        }, !eq);

                    UiTokens.MakeComicButton(rCard, "UpRune", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(210f, 52f),
                        rLv >= 15 ? "符文满级" : $"强化 ({rNeed}{(rShards >= rNeed ? "片" : "卷")})",
                        canUpRune ? UiBtnStyle.Gold : UiBtnStyle.Stone, 18, () =>
                        {
                            if (_session.TryUpgradeRune(skillId, rIdx))
                            {
                                ProceduralSfx.I?.Play("levelup", 0.72f);
                                _onChanged?.Invoke();
                                OpenSkillRuneDetailModal(skillId, talentGlobalIdx);
                            }
                        }, canUpRune);
                }

                // 底部双按钮：升级对应心法大节点 + 升级主动技能等级
                if (talentGlobalIdx >= 0)
                {
                    var tDef = SkillAndTalentConfig.TalentNodes[talentGlobalIdx];
                    int tLv = _session.Profile.TalentNodeLevels[talentGlobalIdx];
                    int tCost = SkillAndTalentConfig.GetTalentNodeScrollCost(tDef, tLv);
                    bool canT = tLv < tDef.MaxLevel && scrolls >= tCost;
                    UiTokens.MakeComicButton(body, "UpTalent", new Vector2(0.5f, 0f), new Vector2(-202f, 24f), new Vector2(376f, 82f),
                        tLv >= tDef.MaxLevel ? "心法已圆满" : $"突破心法 ({tCost}卷)", canT ? UiBtnStyle.Jade : UiBtnStyle.Stone, 23, () =>
                        {
                            if (_session.TryUpgradeTalentNode(talentGlobalIdx))
                            {
                                ProceduralSfx.I?.Play("levelup", 0.75f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Martial);
                                OpenSkillRuneDetailModal(skillId, talentGlobalIdx);
                            }
                        }, canT);
                }

                bool canSk = skLv < 20 && scrolls >= skCost;
                UiTokens.MakeComicButton(body, "UpSkill", new Vector2(0.5f, 0f), new Vector2(talentGlobalIdx >= 0 ? 202f : 0f, 24f), new Vector2(376f, 82f),
                    skLv >= 20 ? "秘技已满级" : $"升级秘技 Lv.{skLv + 1} ({skCost}卷)",
                    canSk ? UiBtnStyle.Gold : UiBtnStyle.Stone, 23, () =>
                    {
                        if (_session.TryUpgradeSkill(skillId))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.8f);
                            _onChanged?.Invoke();
                            OpenSkillRuneDetailModal(skillId, talentGlobalIdx);
                        }
                    }, canSk);
            });
        }

        void OpenTotalStatsModal()
        {
            var st = _session.Battle.Stats;
            ShowSubModal("侠客总属性面板", 820f, 760f, body =>
            {
                string[] rows =
                {
                    $"综合战力：{st.TotalPower:N0}",
                    $"攻击力：{st.Attack:N0}      防御力：{st.Defense:N0}",
                    $"最大气血：{st.MaxHp:N0}      攻速倍率：{st.AttackSpeed:0.00}×",
                    $"暴击率：{st.CritRate * 100f:0.0}%      暴击伤害：{st.CritMult * 100f:0}%",
                    $"生命偷取：{st.Lifesteal * 100f:0.0}%      技能增伤：+{st.SkillDamageBonus * 100f:0}%",
                    $"妖王增伤：+{st.BossDamageBonus * 100f:0}%      当前境界：{_session.CurrentRealm.Name}"
                };
                for (int i = 0; i < rows.Length; i++)
                {
                    var card = UiTokens.MakeRect($"StatR_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f - i * 88f), new Vector2(730f, 74f));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                    UiTokens.AddText(card, rows[i], 23, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
                }
            });
        }

        void OpenBuildPresetModal()
        {
            ShowSubModal("武学流派一键方案", 880f, 840f, body =>
            {
                string[] titles = { "方案一 · 推图割草（狂刃）", "方案二 · 妖王斩杀（墨风）", "方案三 · 剑塔续航（霸体）" };
                int cur = Mathf.Clamp(_session.Profile.ActivePresetIndex, 0, 2);
                for (int p = 0; p < 3; p++)
                {
                    int idx = p;
                    bool active = idx == cur;
                    int spec = Mathf.Clamp(_session.Profile.PresetSpecs[idx], 0, 2);
                    var card = UiTokens.MakeRect($"Preset_{p}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f - p * 222f), new Vector2(800f, 200f));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                    string runeSummary = "";
                    for (int s = 0; s < 5; s++)
                    {
                        int rIdx = Mathf.Clamp(_session.Profile.PresetRunes[idx * 5 + s], 0, 2);
                        runeSummary += SkillAndTalentConfig.SkillRunes[s * 3 + rIdx].Name + (s < 4 ? " · " : "");
                    }
                    var tRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(530f, 160f));
                    tRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(tRt, $"{titles[p]}\n主修心法：【{SkillAndTalentConfig.SpecNames[spec]}】\n符文：{runeSummary}", 21, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                    UiTokens.MakeComicButton(card, "Use", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(204f, 78f),
                        active ? "启用中" : "一键切换", active ? UiBtnStyle.Jade : UiBtnStyle.Gold, 22, () =>
                        {
                            _session.SwitchBuildPreset(idx);
                            ProceduralSfx.I?.Play("levelup", 0.65f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenBuildPresetModal();
                        });
                }
            });
        }

        void TryUpgradeNodeAndRefresh(int gIdx)
        {
            if (_session.TryUpgradeTalentNode(gIdx))
            {
                ProceduralSfx.I?.Play("levelup", 0.65f);
                _onChanged?.Invoke();
                RebuildContent(DrawerKind.Martial);
            }
        }

        static void DrawTreeEdge(RectTransform parent, Vector2 a, Vector2 b, bool lit)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            var edgeRt = UiTokens.MakeRect("Edge", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), (a + b) * 0.5f, new Vector2(len, lit ? 12f : 9f));
            edgeRt.localRotation = Quaternion.Euler(0f, 0f, ang);
            UiTokens.AddImage(edgeRt, ArtLib.WhiteRect, new Color(0.11f, 0.07f, 0.04f, 0.90f));
            var core = UiTokens.MakeStretch("Core", edgeRt, 0f, 2.5f, 0f, 2.5f);
            UiTokens.AddImage(core, ArtLib.WhiteRect, lit ? ArtLib.Hex("ECA938") : ArtLib.Hex("4D3B28"));
        }

        // ==================== 页签 1：五技符文总览 ====================

        void BuildMartialSkillTab(int scrolls)
        {
            for (int i = 0; i < 5; i++)
            {
                var skId = (SkillId)i;
                var sk = _session.Battle.Skills[i];
                int lv = _session.Profile.SkillLevels[i];
                int curRune = _session.Profile.SkillRunes[i];
                float y = -16f - i * 240f;

                var card = UiTokens.MakeRect($"SkCard_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1004f, 224f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white);

                var skSlot = UiTokens.MakeRect("SkIc", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 16f), new Vector2(114f, 114f));
                skSlot.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Sock", skSlot), UiTokens.UiSprite("ui_skill_socket"), Color.white, false, Image.Type.Simple);
                var sp = ArtLib.Load(sk.IconKey);
                if (sp != null) UiTokens.AddIcon(skSlot, "Img", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));

                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 16f), new Vector2(142f, 34f)),
                    $"{sk.Name} Lv.{lv}", 18, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                for (int r = 0; r < 3; r++)
                {
                    int runeIdx = r;
                    var rDef = SkillAndTalentConfig.SkillRunes[i * 3 + r];
                    int rLv = _session.GetRuneLevel(skId, r);
                    bool sel = curRune == r;
                    UiTokens.MakeComicButton(card, $"Rune_{i}_{r}", new Vector2(0f, 0.5f), new Vector2(166f + r * 206f, 0f), new Vector2(194f, 148f),
                        $"{rDef.Name} Lv.{rLv}\n{rDef.Desc}", sel ? UiBtnStyle.Gold : UiBtnStyle.Stone, 18, () =>
                        {
                            _session.SetSkillRune(skId, runeIdx);
                            ProceduralSfx.I?.Play("click", 0.55f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        });
                }

                UiTokens.MakeComicButton(card, $"Detail_{i}", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(174f, 102f),
                    "详情升级", UiBtnStyle.Jade, 21, () => OpenSkillRuneDetailModal(skId));
            }
        }

        // ==================== 页签 2：符文刻印祭坛（对标视频 2 0:49~1:01 & 1:15~1:20！） ====================

        void BuildRuneEngravingAltar(int scrolls, int jade)
        {
            int pityLeft = 10 - _session.Profile.EngravingPityCounter;
            int freeLeft = _session.Profile.DailyFreeEngravingLeft;

            // 顶部保底金边横带
            var pityBar = UiTokens.MakeRect("PityBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(680f, 54f));
            UiTokens.AddImage(pityBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.08f, 0.90f));
            UiTokens.AddText(pityBar, $"再刻印 {pityLeft} 次必出【传奇符文结晶】 · 永久增幅全技能修为", 21, ArtLib.Hex("FFE98A"), TextAnchor.MiddleCenter, true, true);

            // 手绘莲台石坛正上方悬浮太古仙晶 + 青金灵韵光环！
            var altarGlow = UiTokens.MakeRect("AltarGlow", _fullBody, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(310f, 310f));
            UiTokens.AddImage(altarGlow, ArtLib.CircleSoft, new Color(0.32f, 0.88f, 0.95f, 0.34f), false, Image.Type.Simple);
            UiTokens.AddIcon(_fullBody, "AltarCrystal", UiTokens.UiSprite("ic_crystal_5"), new Vector2(0.5f, 0.57f), Vector2.zero, new Vector2(206f, 206f));

            // 祭坛下方当前符文总修为摘要条
            int totalRuneLv = 0;
            for (int r = 0; r < 15; r++) totalRuneLv += Math.Max(1, _session.Profile.RuneLevels[r]) - 1;
            var statStrip = UiTokens.MakeRect("EngStat", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(880f, 76f));
            UiTokens.AddImage(statStrip, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddText(statStrip, $"已刻印总修为 +{totalRuneLv} 级   |   攻击 +{totalRuneLv * 14}   气血 +{totalRuneLv * 90}   技伤 +{totalRuneLv * 0.8f:0.#}%",
                21, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            // 跳过动画勾选框
            var skipRow = UiTokens.MakeRect("SkipRow", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 184f), new Vector2(280f, 44f));
            UiTokens.AddIcon(skipRow, "Cb", UiTokens.UiSprite(_session.Profile.SkipEngravingAnim ? "ui_checkbox_on" : "ui_checkbox_off"),
                new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(36f, 36f));
            UiTokens.AddText(UiTokens.MakeRect("T", skipRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(74f, 0f), new Vector2(-80f, 38f)),
                "跳过刻印演出", 21, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleLeft, true, true).rectTransform.pivot = new Vector2(0f, 0.5f);
            skipRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _session.Profile.SkipEngravingAnim = !_session.Profile.SkipEngravingAnim;
                RebuildContent(DrawerKind.Martial);
            });

            // 底部双漫画大钮：左「免费刻印 / 单次刻印」+ 右「十连刻印」
            bool can1 = freeLeft > 0 || scrolls >= 2 || jade >= 30;
            string lbl1 = freeLeft > 0 ? $"免费刻印 ({freeLeft}/2)" : (scrolls >= 2 ? "刻印一次 (2卷)" : "刻印一次 (30玉)");
            UiTokens.MakeComicButton(_fullBody, "Eng1", new Vector2(0.5f, 0f), new Vector2(-216f, 52f), new Vector2(388f, 102f),
                lbl1, can1 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 24, () =>
                {
                    if (_session.TryEngraveRunes(false, freeLeft > 0, out var drops))
                    {
                        _lastEngravingDrops = drops;
                        ProceduralSfx.I?.Play("levelup", 0.78f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                        OpenEngravingResultModal(drops);
                    }
                }, can1);

            bool can10 = scrolls >= 18 || jade >= 260;
            string lbl10 = scrolls >= 18 ? "十连刻印 (18卷)" : "十连刻印 (260玉)";
            UiTokens.MakeComicButton(_fullBody, "Eng10", new Vector2(0.5f, 0f), new Vector2(216f, 52f), new Vector2(388f, 102f),
                lbl10, can10 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                {
                    if (_session.TryEngraveRunes(true, false, out var drops))
                    {
                        _lastEngravingDrops = drops;
                        ProceduralSfx.I?.Play("levelup", 0.92f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                        OpenEngravingResultModal(drops);
                    }
                }, can10);
        }

        void OpenEngravingResultModal(List<EngravingDrop> drops)
        {
            if (drops == null || drops.Count == 0) return;
            ShowSubModal("刻印天成 · 恭喜获得", 910f, drops.Count > 1 ? 940f : 560f, body =>
            {
                int cols = drops.Count == 1 ? 1 : 4;
                float cellW = 196f, cellH = 216f, gapX = 14f, gapY = 16f;
                for (int i = 0; i < drops.Count; i++)
                {
                    var d = drops[i];
                    var rDef = SkillAndTalentConfig.GetRune(d.Skill, d.RuneIndex);
                    int rIdx = Mathf.Clamp((int)d.DropRarity, 0, UiTokens.RaritySlotColors.Length - 1);
                    int col = i % cols;
                    int row = i / cols;
                    float totalRowW = Math.Min(cols, drops.Count - row * cols) * cellW + (Math.Min(cols, drops.Count - row * cols) - 1) * gapX;
                    float x = -totalRowW * 0.5f + cellW * 0.5f + col * (cellW + gapX);
                    float y = -22f - row * (cellH + gapY);

                    var card = UiTokens.MakeRect($"Drop_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(cellW, cellH));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                    var box = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(102f, 102f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rIdx]);
                    UiTokens.AddIcon(box, "Cr", UiTokens.UiSprite($"ic_crystal_{Mathf.Clamp(rIdx, 1, 5)}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                    if (d.IsRecommended)
                    {
                        var rec = UiTokens.MakeRect("Rec", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(82f, 30f));
                        UiTokens.AddImage(rec, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
                        UiTokens.AddText(rec, "推荐", 15, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);
                    }

                    UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(182f, 34f)),
                        rDef.Name, 20, UiTokens.RarityTextOnPaper[rIdx], TextAnchor.MiddleCenter, false, true);
                    UiTokens.AddText(UiTokens.MakeRect("Amt", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(182f, 28f)),
                        $"符文碎片 ×{d.Shards}", 18, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false);
                }

                UiTokens.MakeComicButton(body, "OkBtn", new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(360f, 80f),
                    "收 入 囊 中", UiBtnStyle.Gold, 24, HideSubModal);
            });
        }

        // ==================== 页签 3：经脉赐福 8 维自由加点（对标视频 2 1:07~1:14！） ====================

        int SumPendingBless()
        {
            int s = 0;
            for (int i = 0; i < 8; i++) s += _pendingBless[i];
            return s;
        }

        void ClearPendingBless()
        {
            for (int i = 0; i < 8; i++) _pendingBless[i] = 0;
        }

        void BuildMeridianBlessingTab()
        {
            int freeTotal = _session.GetFreeBlessingPoints();
            int pendingSum = SumPendingBless();
            int remain = Math.Max(0, freeTotal - pendingSum);

            // 顶部剩余点数羊皮纸卡 + 重置按钮
            var hdr = UiTokens.MakeRect("BlessHdr", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(980f, 96f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_parchment_panel"), Color.white);
            var hTxt = UiTokens.MakeRect("Txt", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(680f, 70f));
            hTxt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(hTxt, $"经脉赐福 · 剩余点数：{remain} / {_session.GetTotalBlessingPoints()}\n每升 1 级 +3 点 · 每次渡劫 +5 点 · 可随时免费重置",
                21, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            bool canReset = _session.GetSpentBlessingPoints() > 0 || pendingSum > 0;
            UiTokens.MakeComicButton(hdr, "ResetBtn", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(188f, 62f),
                "免费重置", canReset ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 21, () =>
                {
                    ClearPendingBless();
                    _session.TryResetBlessingPoints();
                    ProceduralSfx.I?.Play("click", 0.6f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                }, canReset);

            // 8 行属性加点列表（每行：手绘圆章图标 + 属性名 + 现有/新增点数 + [-] [+] 按钮！）
            for (int i = 0; i < 8; i++)
            {
                int idx = i;
                int cur = _session.Profile.BlessingPoints[i];
                int add = _pendingBless[i];
                float y = -124f - i * 124f;

                var row = UiTokens.MakeRect($"BlessRow_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(980f, 112f));
                UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), add > 0 ? ArtLib.Hex("FFF1C6") : Color.white);
                var icBox = UiTokens.MakeRect("IcBox", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(78f, 78f));
                icBox.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[i % 5 + 1]);
                UiTokens.AddIcon(icBox, "Ic", UiTokens.UiSprite($"ic_stat_{i}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62f, 62f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                var nRt = UiTokens.MakeRect("Nm", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(114f, 0f), new Vector2(440f, 84f));
                nRt.pivot = new Vector2(0f, 0.5f);
                string addSuffix = add > 0 ? $"  <color=#1E8838>(+{add})</color>" : "";
                UiTokens.AddText(nRt, $"{GameSession.BlessingNames[i]}  Lv.{cur}{addSuffix}\n每点效果：{GameSession.BlessingPerPointLabels[i]}",
                    21, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                // [-] 按钮
                UiTokens.MakeComicButton(row, "Minus", new Vector2(1f, 0.5f), new Vector2(-248f, 0f), new Vector2(74f, 66f),
                    "−", add > 0 ? UiBtnStyle.Stone : UiBtnStyle.Stone, 28, () =>
                    {
                        if (_pendingBless[idx] > 0)
                        {
                            _pendingBless[idx]--;
                            ProceduralSfx.I?.Play("click", 0.4f);
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, add > 0);

                // 点数读数
                UiTokens.AddText(UiTokens.MakeRect("Val", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-176f, 0f), new Vector2(88f, 52f)),
                    $"{cur + add}", 26, add > 0 ? ArtLib.Hex("1D7E38") : UiTokens.TextDark, TextAnchor.MiddleCenter, false, true, true);

                // [+] 按钮
                UiTokens.MakeComicButton(row, "Plus", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(74f, 66f),
                    "+", remain > 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 28, () =>
                    {
                        if (remain > 0)
                        {
                            _pendingBless[idx]++;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, remain > 0);

                // [+5] 快捷加点按钮
                UiTokens.MakeComicButton(row, "Plus5", new Vector2(1f, 0.5f), new Vector2(-104f, 0f), new Vector2(68f, 66f),
                    "+5", remain > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 20, () =>
                    {
                        if (remain > 0)
                        {
                            _pendingBless[idx] += Math.Min(5, remain);
                            ProceduralSfx.I?.Play("click", 0.5f);
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, remain > 0);
            }

            // 底部双按钮：一键均衡分配 + 确认加点
            UiTokens.MakeComicButton(_fullBody, "AutoBless", new Vector2(0.5f, 0f), new Vector2(-216f, 18f), new Vector2(380f, 82f),
                remain > 0 ? "一键推荐分配" : "已分配完毕", remain > 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 23, () =>
                {
                    int left = remain;
                    int[] prio = { 0, 3, 4, 2, 7, 5, 6, 1 };
                    for (int k = 0; left > 0; k = (k + 1) % prio.Length)
                    {
                        _pendingBless[prio[k]]++;
                        left--;
                    }
                    ProceduralSfx.I?.Play("click", 0.55f);
                    RebuildContent(DrawerKind.Martial);
                }, remain > 0);

            UiTokens.MakeComicButton(_fullBody, "ConfirmBless", new Vector2(0.5f, 0f), new Vector2(216f, 18f), new Vector2(380f, 82f),
                pendingSum > 0 ? $"确 认 加 点 (+{pendingSum})" : "请先选择属性",
                pendingSum > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                {
                    if (_session.TryApplyBlessingAllocation(_pendingBless))
                    {
                        ClearPendingBless();
                        ProceduralSfx.I?.Play("levelup", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                }, pendingSum > 0);
        }

        // ==================== 页签 4：12 槽位无损强化 ====================

        void BuildMartialEnhanceTab(int gold, int stones)
        {
            UiTokens.AddText(UiTokens.MakeRect("EnhHint", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(860f, 34f)),
                "槽位强化 100% 换装无损继承 · 全身每 +10 级触发锻体共鸣", 21, ArtLib.Hex("FFE699"), TextAnchor.MiddleCenter, true, true);

            for (int i = 0; i < 12; i++)
            {
                var slot = (EquipSlot)i;
                int col = i % 3;
                int row = i / 3;
                int lv = _session.Profile.SlotEnhanceLevels[i];
                int gCost = MetaConfig.GetSlotEnhanceGoldCost(lv);
                int sCost = MetaConfig.GetSlotEnhanceStoneCost(lv);
                bool can = gold >= gCost && stones >= sCost;

                float x = -336f + col * 336f;
                float y = -58f - row * 284f;
                var card = UiTokens.MakeRect($"EnhCard_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(316f, 266f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white);

                var eq = _session.Battle.Equipped[i];
                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(96f, 96f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite(eq != null ? "ui_slot_equipped" : "ui_slot_empty"),
                    eq != null ? UiTokens.RaritySlotColors[Mathf.Clamp((int)eq.Rarity, 0, 6)] : Color.white);
                Sprite icSp = eq != null ? ArtLib.Load(eq.ArtKey) : UiTokens.UiSprite($"ui_sil_{i}");
                if (icSp != null) UiTokens.AddIcon(icBox, "Sp", icSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));
                if (eq != null) UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(280f, 36f)),
                    $"{SimBalance.SlotNames[i]}  +{lv}", 22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                string costStr = sCost > 0 ? $"{gCost}铜+{sCost}铁" : $"{gCost} 铜钱";
                UiTokens.MakeComicButton(card, "EnhBtn", new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(256f, 70f),
                    $"强化 ({costStr})", can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 20, () =>
                    {
                        if (_session.TryEnhanceSlot(slot))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.65f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, can);
            }
        }
    }
}
