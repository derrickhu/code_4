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
        bool[] ComputeMartialTabRedDots()
        {
            return _session != null ? _session.GetMartialTabRedDots() : new bool[5];
        }

        void BuildMartialTemple()
        {
            int gold = _session.GetCurrency(CurrencyType.Gold);
            int stones = _session.GetCurrency(CurrencyType.EnhanceStone);
            int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            int jade = _session.GetCurrency(CurrencyType.Jade);

            string[] tabTitles = { "心法", "符文", "刻印", "赐福", "强化" };
            bool[] tabDots = ComputeMartialTabRedDots();
            string bgKey = _martialTab == 2 ? "ui_engraving_altar_bg" : "ui_talent_bg";
            string resTxt = _martialTab == 2
                ? $"残卷 {UiTokens.FormatCompactNum(scrolls)}  |  灵玉 {UiTokens.FormatCompactNum(jade)}  |  今日免费 {_session.Profile.DailyFreeEngravingLeft}"
                : _martialTab == 3
                    ? $"可用赐福点 {_session.GetFreeBlessingPoints()} / {_session.GetTotalBlessingPoints()}"
                    : $"残卷 {UiTokens.FormatCompactNum(scrolls)}  |  铜钱 {UiTokens.FormatCompactNum(gold)}  |  精铁 {UiTokens.FormatCompactNum(stones)}";
            SetFullHeader($"武学殿 · {tabTitles[_martialTab]}", _martialTab == 2 ? "ic_jade" : "ic_scroll", resTxt, bgKey, true);

            BuildBottomHexTabs(tabTitles, _martialTab, idx =>
            {
                _martialTab = idx;
                if (idx == 1) _session.MarkRuneTabVisited();
                ClearPendingBless();
                RebuildContent(DrawerKind.Martial);
            }, tabDots);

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
            int selLocal = Mathf.Clamp(_selectedTalentLocalIdx, 0, 11);

            // 1. 顶部 3 枚古铜专精横牌（狂刃 / 墨风 / 霸体）
            for (int s = 0; s < 3; s++)
            {
                int spec = s;
                bool on = spec == activeSpec;
                var tabRt = UiTokens.MakeRect($"SpecBanner_{s}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-240f + s * 240f, -8f), new Vector2(224f, 68f));
                UiTokens.AddImage(tabRt, UiTokens.UiSprite(on ? "ui_btn_gold" : "ui_res_ribbon"),
                    on ? Color.white : new Color(0.32f, 0.24f, 0.18f, 0.96f), true);
                UiTokens.AddText(tabRt, SkillAndTalentConfig.SpecNames[s], 30,
                    on ? UiTokens.TextDark : ArtLib.Hex("FFF3D6"), TextAnchor.MiddleCenter, !on, true);

                if (on)
                {
                    var tag = UiTokens.MakeColoredPill(tabRt, "OnTag", new Vector2(0f, 1f), new Vector2(4f, 12f), new Vector2(106f, 36f),
                        ArtLib.Hex("2CA850"), "已启用", 26);
                    tag.pivot = new Vector2(0f, 1f);
                }
                tabRt.gameObject.AddComponent<UiPressScale>();
                tabRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedTalentLocalIdx = 0;
                    _session.SwitchActiveSpec(spec);
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                });
            }

            // 2. 流派核心机制卡（左）+ 整齐并排「总属性 / 流派」双章（右，不再侵入下方心法树画布！）
            var mechCard = UiTokens.MakeRect("SpecMechCard", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-112f, -82f), new Vector2(772f, 102f));
            Color cardTint = activeSpec == 0 ? new Color(0.28f, 0.14f, 0.08f, 0.94f)
                           : activeSpec == 1 ? new Color(0.08f, 0.22f, 0.27f, 0.94f)
                           : new Color(0.24f, 0.19f, 0.08f, 0.94f);
            UiTokens.AddImage(mechCard, UiTokens.UiSprite("ui_res_ribbon"), cardTint);

            var mechTitleRt = UiTokens.MakeRect("MechTitle", mechCard, new Vector2(0f, 1f), new Vector2(0.56f, 1f), new Vector2(18f, -8f), new Vector2(-8f, 38f));
            mechTitleRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(mechTitleRt, $"★ {SkillAndTalentConfig.SpecMechanicTitles[activeSpec]}", 28,
                activeSpec == 1 ? ArtLib.Hex("86F8FF") : ArtLib.Hex("FFE282"), TextAnchor.MiddleLeft, true, true);

            var counterPill = UiTokens.MakeRect("CounterTag", mechCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -6f), new Vector2(302f, 40f));
            counterPill.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(counterPill, UiTokens.UiSprite("ui_bar_frame"),
                activeSpec == 0 ? ArtLib.Hex("9E3219") : (activeSpec == 1 ? ArtLib.Hex("196A7A") : ArtLib.Hex("8A6618")));
            UiTokens.AddText(counterPill, SkillAndTalentConfig.SpecCounterTags[activeSpec], 26, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            var mechDescRt = UiTokens.MakeRect("MechDesc", mechCard, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 8f), new Vector2(-30f, 44f));
            mechDescRt.pivot = new Vector2(0f, 0f);
            UiTokens.AddText(mechDescRt, SkillAndTalentConfig.SpecMechanicDescs[activeSpec], 26, ArtLib.Hex("F6EEDD"), TextAnchor.MiddleLeft, false, true);

            BuildTalentTopToolBtn("TotalStatsBtn", 336f, -82f, "ui_round_stats_btn", "总属性", OpenTotalStatsModal);
            BuildTalentTopToolBtn("PresetBtn", 442f, -82f, "ui_round_preset_btn", "流派", OpenBuildPresetModal);

            // 3. 业界顶级对称 4 重境界心法星图（对标《无尽宝藏》对称几何脊柱 + 菱形经脉，零歪斜、零空洞、一目了然！）
            var graphRoot = UiTokens.MakeStretch("TalentGraph", _fullBody, 16f, 250f, 16f, 186f);
            var stageBg = UiTokens.MakeStretch("StageShade", graphRoot, 0f, 0f, 0f, 0f);
            UiTokens.AddImage(stageBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.08f, 0.06f, 0.04f, 0.42f));

            // 严格左右镜像对称的 5 层心法坐标（每层垂直步距 200px，完全留足金线与铭牌呼吸空间！）
            Vector2[] pos =
            {
                new Vector2(-264f,  408f), // 0: 一重左翼
                new Vector2( 264f,  408f), // 1: 一重右翼
                new Vector2(-184f,  208f), // 2: 二重左菱翼
                new Vector2(   0f,  408f), // 3: ★ 一重 · 基础圆章
                new Vector2( 184f,  208f), // 4: 二重右菱翼
                new Vector2(-264f,    8f), // 5: 三重左翼
                new Vector2( 264f,    8f), // 6: 三重右翼
                new Vector2(   0f,    8f), // 7: ★ 三重 · 核心圆章
                new Vector2(-264f, -192f), // 8: 四重左翼
                new Vector2(   0f, -380f), // 9: 巅峰 · 镇派绝学
                new Vector2( 264f, -192f), // 10: 四重右翼
                new Vector2(   0f, -192f), // 11: ★ 四重 · 终极圆章
            };

            // 左侧淡淡四重境界刻度线 + 竖向古金铭标（一眼识别自上而下修炼层级！）
            string[] tierLabels = { "一重\n根基", "二重\n淬炼", "三重\n觉醒", "四重\n宗师" };
            float[] tierYs = { 408f, 208f, 8f, -192f };
            for (int t = 0; t < tierLabels.Length; t++)
            {
                var lineRt = UiTokens.MakeRect($"TierLine_{t}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(28f, tierYs[t]), new Vector2(812f, 2f));
                UiTokens.AddImage(lineRt, ArtLib.WhiteRect, new Color(0.84f, 0.68f, 0.36f, 0.14f));

                var stampRt = UiTokens.MakeRect($"TierStamp_{t}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-444f, tierYs[t]), new Vector2(92f, 76f));
                UiTokens.AddImage(stampRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.18f, 0.13f, 0.08f, 0.72f));
                UiTokens.AddText(stampRt, tierLabels[t], 26, ArtLib.Hex("E8D4A8"), TextAnchor.MiddleCenter, true, false).lineSpacing = 1.02f;
            }

            // 100% 对称经脉连线（横翼 + 中央菱形经脉 + 终极脊柱，零交叉乱线！）
            int[,] edges =
            {
                { 0, 3 }, { 1, 3 },
                { 3, 2 }, { 3, 4 }, { 2, 7 }, { 4, 7 },
                { 5, 7 }, { 6, 7 },
                { 7, 11 },
                { 8, 11 }, { 10, 11 },
                { 11, 9 }
            };

            int baseIdx = activeSpec * 12;
            for (int e = 0; e < edges.GetLength(0); e++)
            {
                bool lit = _session.Profile.TalentNodeLevels[baseIdx + edges[e, 0]] > 0
                        && _session.Profile.TalentNodeLevels[baseIdx + edges[e, 1]] > 0;
                bool halfLit = _session.Profile.TalentNodeLevels[baseIdx + edges[e, 0]] > 0
                            || _session.Profile.TalentNodeLevels[baseIdx + edges[e, 1]] > 0;
                DrawTreeEdge(graphRoot, pos[edges[e, 0]], pos[edges[e, 1]], lit || halfLit);
            }

            string[] keystoneIcons = { "Icons/skill_slash", "Icons/skill_whirlwind", "Icons/skill_cleave" };
            SkillId[] keystoneSkills = { SkillId.HeavySlash, SkillId.Whirlwind, SkillId.EarthCleave };
            string[] keystoneTags = { "基础", "核心", "终极" };

            for (int i = 0; i < 12; i++)
            {
                int localIdx = i;
                int gIdx = baseIdx + i;
                var def = SkillAndTalentConfig.TalentNodes[gIdx];
                int lv = _session.Profile.TalentNodeLevels[gIdx];
                int cost = SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv);
                bool learned = lv > 0;
                bool max = lv >= def.MaxLevel;
                bool can = !max && scrolls >= cost;
                bool selected = localIdx == selLocal;
                string cleanName = def.Name.TrimStart('★');

                if (def.IsKeystone)
                {
                    int kOrder = i == 3 ? 0 : (i == 7 ? 1 : 2);
                    var skId = keystoneSkills[kOrder];
                    var nodeRt = UiTokens.MakeRect($"KeyNode_{i}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(134f, 134f));

                    if (selected)
                    {
                        var selRing = UiTokens.MakeRect("SelRing", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(158f, 158f));
                        UiTokens.AddImage(selRing, ArtLib.CircleRing, ArtLib.Hex("FFE26A"), false, Image.Type.Simple);
                    }
                    if (learned || can)
                    {
                        var gRt = UiTokens.MakeRect("Glow", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(168f, 168f));
                        UiTokens.AddImage(gRt, ArtLib.CircleSoft,
                            learned ? new Color(1f, 0.78f, 0.26f, 0.44f) : new Color(0.45f, 0.92f, 0.52f, 0.24f), false, Image.Type.Simple);
                    }
                    UiTokens.AddImage(UiTokens.MakeStretch("Socket", nodeRt), UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);

                    var mask = UiTokens.MakeRect("Mask", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(102f, 102f));
                    UiTokens.AddImage(mask, ArtLib.CircleSoft, Color.white, false, Image.Type.Simple);
                    mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
                    var sp = ArtLib.Load(keystoneIcons[(kOrder + activeSpec) % 3]);
                    UiTokens.AddImage(UiTokens.MakeStretch("Ic", mask), sp ?? ArtLib.CircleSoft,
                        learned ? Color.white : new Color(0.76f, 0.74f, 0.70f, 0.92f), false, Image.Type.Simple);

                    UiTokens.AddText(UiTokens.MakeRect("KTag", nodeRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 18f), new Vector2(140f, 34f)),
                        keystoneTags[kOrder], 26, ArtLib.Hex("FFE9A2"), TextAnchor.MiddleCenter, true, true);

                    if (can)
                    {
                        var dot = UiTokens.MakeRect("UpGem", nodeRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(22f, 22f));
                        UiTokens.AddImage(dot, ArtLib.CircleSoft, ArtLib.Hex("38E86E"), false, Image.Type.Simple);
                    }

                    var namePlaque = UiTokens.MakeRect("NmBg", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -26f), new Vector2(226f, 42f));
                    UiTokens.AddImage(namePlaque, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.08f, 0.05f, 0.92f));
                    UiTokens.AddText(namePlaque, $"{cleanName} {lv}/{def.MaxLevel}", 26,
                        learned ? ArtLib.Hex("FFE67C") : ArtLib.Hex("E8DFCE"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        _selectedTalentLocalIdx = localIdx;
                        ProceduralSfx.I?.Play("click", 0.5f);
                        OpenSkillRuneDetailModal(skId, gIdx);
                    });
                }
                else
                {
                    bool isApex = i == 9;
                    float sz = isApex ? 112f : 100f;
                    var nodeRt = UiTokens.MakeRect($"HexNode_{i}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(sz, sz));

                    if (selected)
                    {
                        var selRing = UiTokens.MakeRect("SelRing", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sz + 24f, sz + 24f));
                        UiTokens.AddImage(selRing, ArtLib.CircleRing, ArtLib.Hex("FFE26A"), false, Image.Type.Simple);
                    }
                    if (learned)
                    {
                        var glow = UiTokens.MakeRect("Glow", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(sz + 24f, sz + 24f));
                        UiTokens.AddImage(glow, ArtLib.CircleSoft, new Color(1f, 0.76f, 0.24f, 0.34f), false, Image.Type.Simple);
                    }

                    UiTokens.AddImage(UiTokens.MakeStretch("Hex", nodeRt), UiTokens.UiSprite(learned ? "ui_talent_hex_on" : "ui_talent_hex_off"), Color.white, true, Image.Type.Simple);

                    int icIdx = ResolveTalentIconIndex(def, i);
                    float icSz = isApex ? 66f : 58f;
                    UiTokens.AddIcon(nodeRt, "Art", UiTokens.UiSprite($"talent_ic_{icIdx}"), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(icSz, icSz),
                        learned ? Color.white : new Color(0.76f, 0.72f, 0.66f, 0.88f));

                    if (can)
                    {
                        var dot = UiTokens.MakeRect("UpGem", nodeRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(20f, 20f));
                        UiTokens.AddImage(dot, ArtLib.CircleSoft, ArtLib.Hex("38E86E"), false, Image.Type.Simple);
                    }

                    var lblBg = UiTokens.MakeRect("LblBg", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -26f), new Vector2(212f, 42f));
                    UiTokens.AddImage(lblBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.08f, 0.05f, 0.92f));
                    UiTokens.AddText(lblBg, $"{cleanName} {lv}/{def.MaxLevel}", 26,
                        learned ? ArtLib.Hex("FFE696") : ArtLib.Hex("DDD2BE"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        if (_selectedTalentLocalIdx == localIdx)
                        {
                            TryUpgradeNodeAndRefresh(gIdx);
                        }
                        else
                        {
                            _selectedTalentLocalIdx = localIdx;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                        }
                    });
                }
            }

            // 4. 选中节点实时属性详情栏（所点即所见：清楚展示当前属性 → 下级提升与消耗，告别盲点！）
            int selGlobal = baseIdx + selLocal;
            var selDef = SkillAndTalentConfig.TalentNodes[selGlobal];
            int selLv = _session.Profile.TalentNodeLevels[selGlobal];
            int selCost = SkillAndTalentConfig.GetTalentNodeScrollCost(selDef, selLv);
            bool selMax = selLv >= selDef.MaxLevel;
            bool selCan = !selMax && scrolls >= selCost;
            string selName = selDef.Name.TrimStart('★');

            var insp = UiTokens.MakeRect("TalentInspector", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(986f, 136f));
            insp.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(insp, UiTokens.UiSprite("ui_parchment_card"), new Color(0.95f, 0.90f, 0.80f, 0.96f));

            var inspIcBox = UiTokens.MakeRect("InspIc", insp, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(82f, 82f));
            inspIcBox.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", inspIcBox), UiTokens.UiSprite(selDef.IsKeystone ? "ui_skill_socket" : "ui_talent_hex_on"), Color.white, false, Image.Type.Simple);
            Sprite selSp = selDef.IsKeystone
                ? ArtLib.Load(keystoneIcons[((selLocal == 3 ? 0 : (selLocal == 7 ? 1 : 2)) + activeSpec) % 3])
                : UiTokens.UiSprite($"talent_ic_{ResolveTalentIconIndex(selDef, selLocal)}");
            if (selSp != null) UiTokens.AddIcon(inspIcBox, "Sp", selSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));

            string curStatTxt = FormatTalentTotalBonus(selDef, selLv);
            int talentPwDelta = selMax ? 0 : _session.PreviewTalentNodePowerDelta(selGlobal);
            string pwHint = talentPwDelta > 0 ? $" · <color=#B84A00>战力+{talentPwDelta:N0}</color>" : "";
            string nextStatTxt = selMax ? "已修至圆满" : $"下级：{FormatTalentTotalBonus(selDef, selLv + 1)}{pwHint}";
            string roleTag = selDef.IsKeystone ? "核心秘技" : (selLocal == 9 ? "镇派绝学" : "流派心法");

            var inspTxt = UiTokens.MakeRect("InspTxt", insp, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(114f, 0f), new Vector2(-396f, 118f));
            inspTxt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(inspTxt,
                $"{selName}  Lv.{selLv}/{selDef.MaxLevel}  [{roleTag}]\n<size=26><color=#5B442A>{curStatTxt} → {nextStatTxt}</color></size>",
                28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.12f;

            if (selDef.IsKeystone)
            {
                int kOrd = selLocal == 3 ? 0 : (selLocal == 7 ? 1 : 2);
                var skId = keystoneSkills[kOrd];
                UiTokens.MakeComicButton(insp, "OpenRuneBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(256f, 82f),
                    "技能符文", UiBtnStyle.Gold, 30, () =>
                    {
                        ProceduralSfx.I?.Play("click", 0.5f);
                        OpenSkillRuneDetailModal(skId, selGlobal);
                    });
            }
            else
            {
                UiTokens.MakeComicButton(insp, "StudyBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(256f, 82f),
                    selMax ? "已满级" : $"升级 ({selCost}卷)",
                    selCan ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () => TryUpgradeNodeAndRefresh(selGlobal), selCan);
            }

            // 5. 底部双主控钮（切换流派 + 一键升级）
            UiTokens.MakeComicButton(_fullBody, "SpecStateBtn", new Vector2(0.5f, 0f), new Vector2(-222f, 12f), new Vector2(414f, 92f),
                $"已启用 · {SkillAndTalentConfig.SpecNames[activeSpec]}", UiBtnStyle.Stone, 32, () =>
                {
                    _selectedTalentLocalIdx = 0;
                    _session.SwitchActiveSpec((activeSpec + 1) % 3);
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                });

            bool canAnyTalent = ComputeMartialTabRedDots()[0];
            var oneKeyBtn = UiTokens.MakeComicButton(_fullBody, "OneKeyUpgrade", new Vector2(0.5f, 0f), new Vector2(222f, 12f), new Vector2(414f, 92f),
                canAnyTalent ? $"一键升级 ({scrolls}卷)" : "残卷不足",
                canAnyTalent ? UiBtnStyle.Gold : UiBtnStyle.Stone, 32, () =>
                {
                    if (_session.OneKeyUpgradeActiveSpec() > 0)
                    {
                        ProceduralSfx.I?.Play("levelup", 0.8f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                }, canAnyTalent);
            if (canAnyTalent)
                UiTokens.MakeRedDot(oneKeyBtn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 24f, startActive: true);
        }

        static string FormatTalentTotalBonus(TalentNodeDef def, int level)
        {
            if (def == null) return "";
            if (level <= 0) return "未习得（" + def.Desc + "/级）";
            float val = def.PerLevelValue * level;
            switch (def.StatKind)
            {
                case TalentStatKind.AttackFlat: return $"攻击 +{val:0}";
                case TalentStatKind.MaxHpFlat: return $"生命 +{val:0}";
                case TalentStatKind.DefenseFlat: return $"防御 +{val:0}";
                case TalentStatKind.CritRate: return $"暴击 +{val * 100f:0.#}%";
                case TalentStatKind.CritDamage: return $"暴伤 +{val * 100f:0.#}%";
                case TalentStatKind.Lifesteal: return $"吸血 +{val * 100f:0.#}%";
                case TalentStatKind.AttackSpeed: return $"攻速 +{val * 100f:0.#}%";
                case TalentStatKind.SkillDamage: return $"技伤 +{val * 100f:0.#}%";
                default: return $"妖王伤 +{val * 100f:0.#}%";
            }
        }

        void BuildTalentTopToolBtn(string name, float x, float y, string iconKey, string label, Action onClick)
        {
            var rt = UiTokens.MakeRect(name, _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(98f, 102f));
            UiTokens.AddImage(rt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.18f, 0.13f, 0.08f, 0.88f), true);
            UiTokens.AddIcon(rt, "Ic", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(56f, 56f));
            var lblRt = UiTokens.MakeRect("L", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(96f, 34f));
            lblRt.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddText(lblRt, label, 26, ArtLib.Hex("F5E6C4"), TextAnchor.MiddleCenter, true, true);
            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                onClick?.Invoke();
            });
        }

        static void GetSkillRoleVisual(SkillId id, out string roleTag, out Color badgeColor)
        {
            switch (id)
            {
                case SkillId.HeavySlash:  roleTag = "剑气 · 远斩"; badgeColor = ArtLib.Hex("A82E22"); break;
                case SkillId.Whirlwind:   roleTag = "群攻 · 旋斩"; badgeColor = ArtLib.Hex("1B6E7D"); break;
                case SkillId.EarthCleave: roleTag = "重击 · 破地"; badgeColor = ArtLib.Hex("A65514"); break;
                case SkillId.IronShield:  roleTag = "护盾 · 续航"; badgeColor = ArtLib.Hex("2E7A3E"); break;
                default:                  roleTag = "全屏 · 剑雨"; badgeColor = ArtLib.Hex("5B359E"); break;
            }
        }

        void OpenSkillRuneDetailModal(SkillId skillId, int talentGlobalIdx = -1)
        {
            int idx = (int)skillId;
            var sk = _session.Battle.Skills[idx];
            int skLv = _session.Profile.SkillLevels[idx];
            int curRune = _session.Profile.SkillRunes[idx];
            int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            int skCost = _session.GetSkillUpgradeScrollCost(skillId);
            bool unlocked = _session.IsSkillUnlocked(skillId);
            GetSkillRoleVisual(skillId, out string roleTag, out Color roleCol);

            ShowSubModal($"{sk.Name} · Lv.{skLv}", 956f, 970f, body =>
            {
                // 顶部紧凑技能名片（图标 + 功能定位彩标 + 2行简洁数值，零废话）
                var top = UiTokens.MakeRect("TopSk", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(884f, 180f));
                UiTokens.AddImage(top, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                var sock = UiTokens.MakeRect("Sock", top, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(128f, 128f));
                sock.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", sock), UiTokens.UiSprite("ui_skill_socket"), Color.white, false, Image.Type.Simple);
                var sp = ArtLib.Load(sk.IconKey);
                if (sp != null) UiTokens.AddIcon(sock, "Ic", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(100f, 100f));

                var rolePill = UiTokens.MakeColoredPill(top, "RolePill", new Vector2(0f, 1f), new Vector2(174f, -20f), new Vector2(194f, 42f),
                    roleCol, roleTag, 26);
                rolePill.pivot = new Vector2(0f, 1f);

                float multPct = sk.DamageMult * (1f + (skLv - 1) * 0.14f) * 100f;
                string statLine = skillId == SkillId.IronShield
                    ? $"冷却 {sk.Cooldown:0.0}秒   ·   护盾增幅 +{(skLv - 1) * 14}%"
                    : $"冷却 {sk.Cooldown:0.0}秒   ·   威能 {multPct:0}%";
                string nextLine = skLv >= 20 ? "已满级" : "下级威能 +14%";
                var tRt = UiTokens.MakeRect("Txt", top, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(174f, 16f), new Vector2(-192f, 96f));
                tRt.pivot = new Vector2(0f, 0f);
                UiTokens.AddText(tRt, $"{statLine}\n<color=#624E3A>{nextLine}</color>", 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.20f;

                // 中间 3 枚符文卡（单层清晰状态，直接「装配」/「已装配」+「升级」，绝不重复写“装配符文”“符文升级”！）
                AddSectionHeader(body, -204f, "符文");
                for (int r = 0; r < 3; r++)
                {
                    int rIdx = r;
                    var rDef = SkillAndTalentConfig.SkillRunes[idx * 3 + r];
                    bool eq = curRune == r;
                    int rLv = _session.GetRuneLevel(skillId, r);
                    int rShards = _session.GetRuneShards(skillId, r);
                    int rNeed = _session.GetRuneUpgradeNeed(rLv);
                    bool shardReady = unlocked && rLv < 15 && rShards >= rNeed;
                    bool canUpRune = unlocked && rLv < 15 && (rShards >= rNeed || scrolls >= rNeed);

                    var rCard = UiTokens.MakeRect($"RCard_{r}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(-296f + r * 296f, -252f), new Vector2(284f, 396f));
                    UiTokens.AddImage(rCard, UiTokens.UiSprite("ui_parchment_card"), eq ? ArtLib.Hex("FFF1C4") : Color.white);

                    UiTokens.AddIcon(rCard, "Cr", UiTokens.UiSprite($"ic_crystal_{r + 1}"), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(84f, 84f));
                    UiTokens.AddText(UiTokens.MakeRect("Nm", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(264f, 42f)),
                        $"{rDef.Name} Lv.{rLv}", 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
                    UiTokens.AddText(UiTokens.MakeRect("Ds", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -156f), new Vector2(264f, 76f)),
                        $"{rDef.Desc}\n碎片 {rShards}/{rNeed}", 26, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false).lineSpacing = 1.16f;

                    UiTokens.MakeComicButton(rCard, "UseBtn", new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(246f, 64f),
                        eq ? "已装配" : "装 配", eq ? UiBtnStyle.Stone : UiBtnStyle.Jade, 28, () =>
                        {
                            _session.SetSkillRune(skillId, rIdx);
                            ProceduralSfx.I?.Play("equip", 0.6f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenSkillRuneDetailModal(skillId, talentGlobalIdx);
                        }, !eq);

                    var upRuneBtn = UiTokens.MakeComicButton(rCard, "UpRune", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(246f, 64f),
                        rLv >= 15 ? "已满级" : $"升级 ({rNeed}{(rShards >= rNeed ? "片" : "卷")})",
                        canUpRune ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                        {
                            if (_session.TryUpgradeRune(skillId, rIdx))
                            {
                                ProceduralSfx.I?.Play("levelup", 0.72f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Martial);
                                OpenSkillRuneDetailModal(skillId, talentGlobalIdx);
                            }
                        }, canUpRune);
                    if (shardReady)
                        UiTokens.MakeRedDot(upRuneBtn.GetComponent<RectTransform>(), new Vector2(-6f, -6f), 20f, startActive: true);
                }

                // 底部按钮：简洁「升级」
                if (talentGlobalIdx >= 0)
                {
                    var tDef = SkillAndTalentConfig.TalentNodes[talentGlobalIdx];
                    int tLv = _session.Profile.TalentNodeLevels[talentGlobalIdx];
                    int tCost = SkillAndTalentConfig.GetTalentNodeScrollCost(tDef, tLv);
                    bool canT = tLv < tDef.MaxLevel && scrolls >= tCost;
                    UiTokens.MakeComicButton(body, "UpTalent", new Vector2(0.5f, 0f), new Vector2(-218f, 20f), new Vector2(414f, 92f),
                        tLv >= tDef.MaxLevel ? "心法已满" : $"心法升级 ({tCost}卷)", canT ? UiBtnStyle.Jade : UiBtnStyle.Stone, 30, () =>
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

                bool canSk = unlocked && skLv < 20 && scrolls >= skCost;
                string skBtnTxt = !unlocked ? "未解锁" : (skLv >= 20 ? "已满级" : $"升 级 ({skCost}卷)");
                UiTokens.MakeComicButton(body, "UpSkill", new Vector2(0.5f, 0f), new Vector2(talentGlobalIdx >= 0 ? 218f : 0f, 20f), new Vector2(414f, 92f),
                    skBtnTxt, canSk ? UiBtnStyle.Gold : UiBtnStyle.Stone, 32, () =>
                    {
                        if (_session.TryUpgradeSkill(skillId))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.8f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenSkillRuneDetailModal(skillId, talentGlobalIdx);
                        }
                    }, canSk);
            });
        }

        void OpenTotalStatsModal()
        {
            var st = _session.Battle.Stats;
            ShowSubModal("侠客总属性面板", 920f, 790f, body =>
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
                    var card = UiTokens.MakeRect($"StatR_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f - i * 94f), new Vector2(844f, 80f));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                    UiTokens.AddText(card, rows[i], 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
                }
            });
        }

        void OpenBuildPresetModal()
        {
            ShowSubModal("武学流派方案", 948f, 810f, body =>
            {
                string[] titles = { "方案一 · 推图割草（狂刃）", "方案二 · 妖王斩杀（墨风）", "方案三 · 剑塔续航（霸体）" };
                int cur = Mathf.Clamp(_session.Profile.ActivePresetIndex, 0, 2);
                for (int p = 0; p < 3; p++)
                {
                    int idx = p;
                    bool active = idx == cur;
                    int spec = Mathf.Clamp(_session.Profile.PresetSpecs[idx], 0, 2);
                    var card = UiTokens.MakeRect($"Preset_{p}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f - p * 214f), new Vector2(876f, 198f));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                    string runeSummary = "";
                    for (int s = 0; s < 5; s++)
                    {
                        int rIdx = Mathf.Clamp(_session.Profile.PresetRunes[idx * 5 + s], 0, 2);
                        runeSummary += SkillAndTalentConfig.SkillRunes[s * 3 + rIdx].Name + (s < 4 ? " · " : "");
                    }
                    var tRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(600f, 174f));
                    tRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(tRt, $"{titles[p]}\n主修心法：【{SkillAndTalentConfig.SpecNames[spec]}】\n符文：{runeSummary}", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                    UiTokens.MakeComicButton(card, "Use", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(216f, 86f),
                        active ? "启用中" : "切 换", active ? UiBtnStyle.Jade : UiBtnStyle.Gold, 30, () =>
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

        // ==================== 页签 1：五技符文总览（两层清晰卡：顶行技能定位+一键升级，底行 3 枚带晶石符文一触装配！） ====================

        void BuildMartialSkillTab(int scrolls)
        {
            int recSkillDotIdx = _session.GetRecommendedSkillUpgradeDotIndex();
            for (int i = 0; i < 5; i++)
            {
                var skId = (SkillId)i;
                var sk = _session.Battle.Skills[i];
                int lv = _session.Profile.SkillLevels[i];
                int curRune = _session.Profile.SkillRunes[i];
                bool unlocked = _session.IsSkillUnlocked(skId);
                int skCost = _session.GetSkillUpgradeScrollCost(skId);
                bool canUpSkill = unlocked && lv < 20 && scrolls >= skCost;
                bool hasShardUp = _session.HasDedicatedRuneShardUpgrade(skId);
                GetSkillRoleVisual(skId, out string roleTag, out Color roleCol);

                float y = -10f - i * 274f;
                var card = UiTokens.MakeRect($"SkCard_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1012f, 262f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white);

                // 顶行：技能图标 + 名称等级 + 彩色功能定位章 + CD/威能 + 详情 & 一键升级（零贴边零重叠！）
                var hdr = UiTokens.MakeRect("SkHdr", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(984f, 76f));
                UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_parchment_card"), unlocked ? ArtLib.Hex("F5EAD3") : ArtLib.Hex("DED5C3"));

                var skSlot = UiTokens.MakeRect("SkIc", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(66f, 66f));
                skSlot.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Sock", skSlot), UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);
                var sp = ArtLib.Load(sk.IconKey);
                if (sp != null) UiTokens.AddIcon(skSlot, "Img", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(52f, 52f), unlocked ? Color.white : new Color(0.58f, 0.55f, 0.52f, 0.88f));
                skSlot.gameObject.AddComponent<UiPressScale>();
                skSlot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    OpenSkillRuneDetailModal(skId);
                });

                var nmRt = UiTokens.MakeRect("Nm", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(82f, 0f), new Vector2(208f, 46f));
                nmRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(nmRt, $"{sk.Name} Lv.{lv}", 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                var roleRt = UiTokens.MakeColoredPill(hdr, "Role", new Vector2(0f, 0.5f), new Vector2(294f, 0f), new Vector2(174f, 40f),
                    unlocked ? roleCol : ArtLib.Hex("6B5F52"), roleTag, 26);
                roleRt.pivot = new Vector2(0f, 0.5f);

                string statStr;
                if (!unlocked)
                {
                    GameSession.GetSkillUnlockRequirement(skId, out _, out _, out string lockTag);
                    statStr = $"{lockTag}解锁";
                }
                else if (skId == SkillId.IronShield)
                {
                    statStr = $"{sk.Cooldown:0.#}秒·护盾";
                }
                else
                {
                    float pct = sk.DamageMult * (1f + (lv - 1) * 0.14f) * 100f;
                    statStr = $"{sk.Cooldown:0.#}秒·{pct:0}%";
                }
                var stRt = UiTokens.MakeRect("Stat", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(474f, 0f), new Vector2(194f, 40f));
                stRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(stRt, statStr, 26, unlocked ? UiTokens.TextSub : ArtLib.Hex("8A3820"), TextAnchor.MiddleLeft, false, true);

                var detBtn = UiTokens.MakeComicButton(hdr, $"Detail_{i}", new Vector2(1f, 0.5f), new Vector2(-206f, 0f), new Vector2(104f, 62f),
                    "详情", UiBtnStyle.Stone, 28, () => OpenSkillRuneDetailModal(skId));
                if (hasShardUp)
                    UiTokens.MakeRedDot(detBtn.GetComponent<RectTransform>(), new Vector2(-6f, -6f), 20f, startActive: true);

                string upLbl = !unlocked ? "未解锁" : (lv >= 20 ? "已满级" : $"升级({skCost}卷)");
                var upBtn = UiTokens.MakeComicButton(hdr, $"UpSk_{i}", new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(188f, 62f),
                    upLbl, canUpSkill ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                    {
                        if (_session.TryUpgradeSkill(skId))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.78f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, canUpSkill);
                // 红点极度克制：仅当该技为单一推荐升级位时轻点提示，绝不出现 5 连红点刷屏！
                if (i == recSkillDotIdx)
                    UiTokens.MakeRedDot(upBtn.GetComponent<RectTransform>(), new Vector2(-6f, -6f), 20f, startActive: true);

                // 底行：3 枚宽敞带晶石图标的符文卡（点未装配卡直接一键装配，点已装配卡进详情看碎片升级！）
                for (int r = 0; r < 3; r++)
                {
                    int runeIdx = r;
                    var rDef = SkillAndTalentConfig.SkillRunes[i * 3 + r];
                    int rLv = _session.GetRuneLevel(skId, r);
                    bool sel = curRune == r;
                    bool rShardUp = _session.HasDedicatedRuneShardUpgrade(skId, r);

                    var rBtnRt = UiTokens.MakeRect($"Rune_{i}_{r}", card, new Vector2(0f, 0f), new Vector2(0f, 0f),
                        new Vector2(17f + r * 332f, 14f), new Vector2(316f, 154f));
                    rBtnRt.pivot = new Vector2(0f, 0f);
                    UiTokens.AddImage(rBtnRt, UiTokens.UiSprite(sel ? "ui_btn_gold" : "ui_btn_stone"), Color.white, true);

                    UiTokens.AddIcon(rBtnRt, "Cr", UiTokens.UiSprite($"ic_crystal_{r + 1}"), new Vector2(0f, 1f), new Vector2(14f, -16f), new Vector2(46f, 46f));
                    Color titleCol = sel ? UiTokens.TextDark : ArtLib.Hex("FFF6DC");
                    Color descCol = sel ? ArtLib.Hex("4A3114") : ArtLib.Hex("EFE6D5");
                    var rtTxt = UiTokens.MakeRect("RT", rBtnRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(66f, -16f), new Vector2(-120f, 46f));
                    rtTxt.pivot = new Vector2(0f, 1f);
                    UiTokens.AddText(rtTxt, $"{rDef.Name} Lv.{rLv}", 26, titleCol, TextAnchor.MiddleLeft, !sel, true);

                    if (sel)
                    {
                        var chk = UiTokens.MakeColoredPill(rBtnRt, "EqMark", new Vector2(1f, 1f), new Vector2(-12f, -16f), new Vector2(46f, 38f),
                            ArtLib.Hex("2CA850"), "✓", 26);
                        chk.pivot = new Vector2(1f, 1f);
                    }
                    if (rShardUp)
                    {
                        var shDot = UiTokens.MakeRect("ShardDot", rBtnRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(54f, -12f), new Vector2(18f, 18f));
                        UiTokens.AddImage(shDot, ArtLib.CircleSoft, ArtLib.Hex("FF3B30"), false, Image.Type.Simple);
                    }

                    var rdRt = UiTokens.MakeRect("RD", rBtnRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(292f, 64f));
                    rdRt.pivot = new Vector2(0.5f, 0f);
                    UiTokens.AddText(rdRt, rDef.Desc, 26, descCol, TextAnchor.MiddleCenter, !sel, false);

                    rBtnRt.gameObject.AddComponent<UiPressScale>();
                    rBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        if (sel)
                        {
                            ProceduralSfx.I?.Play("click", 0.5f);
                            OpenSkillRuneDetailModal(skId);
                        }
                        else
                        {
                            _session.SetSkillRune(skId, runeIdx);
                            ProceduralSfx.I?.Play("equip", 0.6f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                    });
                }
            }
        }

        // ==================== 页签 2：符文刻印祭坛（对标视频 2 0:49~1:01 & 1:15~1:20！） ====================

        void BuildRuneEngravingAltar(int scrolls, int jade)
        {
            int pityLeft = 10 - _session.Profile.EngravingPityCounter;
            int freeLeft = _session.Profile.DailyFreeEngravingLeft;

            var pityBar = UiTokens.MakeRect("PityBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(980f, 104f));
            UiTokens.AddImage(pityBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.08f, 0.92f));
            UiTokens.AddText(UiTokens.MakeRect("Title", pityBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(920f, 44f)),
                "符文刻印 · 永久增攻血技伤", 30, ArtLib.Hex("FFE98A"), TextAnchor.MiddleCenter, true, true);
            UiTokens.AddText(UiTokens.MakeRect("Pity", pityBar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(920f, 40f)),
                $"再抽 {pityLeft} 次必出传奇  ·  每日免费 2 次", 28, ArtLib.Hex("C8F8FF"), TextAnchor.MiddleCenter, true, true);

            // 手绘莲台石坛正上方悬浮太古仙晶 + 青金灵韵光环！
            var altarGlow = UiTokens.MakeRect("AltarGlow", _fullBody, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(330f, 330f));
            UiTokens.AddImage(altarGlow, ArtLib.CircleSoft, new Color(0.32f, 0.88f, 0.95f, 0.36f), false, Image.Type.Simple);
            UiTokens.AddIcon(_fullBody, "AltarCrystal", UiTokens.UiSprite("ic_crystal_5"), new Vector2(0.5f, 0.57f), Vector2.zero, new Vector2(226f, 226f));

            // 祭坛下方当前符文总修为大号摘要卡
            int totalRuneLv = 0;
            for (int r = 0; r < 15; r++) totalRuneLv += Math.Max(1, _session.Profile.RuneLevels[r]) - 1;
            var statStrip = UiTokens.MakeRect("EngStat", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 250f), new Vector2(980f, 100f));
            UiTokens.AddImage(statStrip, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddText(statStrip, $"已刻印修为 +{totalRuneLv} 级\n攻击 +{totalRuneLv * 18}   ·   气血 +{totalRuneLv * 105}   ·   技伤 +{totalRuneLv * 0.9f:0.#}%",
                28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            // 跳过动画勾选框（58px 达标触控热区）
            var skipRow = UiTokens.MakeRect("SkipRow", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 180f), new Vector2(340f, 58f));
            UiTokens.AddIcon(skipRow, "Cb", UiTokens.UiSprite(_session.Profile.SkipEngravingAnim ? "ui_checkbox_on" : "ui_checkbox_off"),
                new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(42f, 42f));
            UiTokens.AddText(UiTokens.MakeRect("T", skipRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(80f, 0f), new Vector2(-84f, 46f)),
                "跳过刻印演出", 28, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleLeft, true, true).rectTransform.pivot = new Vector2(0f, 0.5f);
            skipRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _session.Profile.SkipEngravingAnim = !_session.Profile.SkipEngravingAnim;
                RebuildContent(DrawerKind.Martial);
            });

            // 底部双漫画大钮：左「免费刻印 / 单次刻印」+ 右「十连刻印」
            bool can1 = freeLeft > 0 || scrolls >= 2 || jade >= 30;
            string lbl1 = freeLeft > 0 ? $"免费刻印 ({freeLeft}/2)" : (scrolls >= 2 ? "单次刻印 (2卷)" : "单次刻印 (30玉)");
            var eng1Btn = UiTokens.MakeComicButton(_fullBody, "Eng1", new Vector2(0.5f, 0f), new Vector2(-232f, 42f), new Vector2(436f, 114f),
                lbl1, can1 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 34, () =>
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
            if (freeLeft > 0)
                UiTokens.MakeRedDot(eng1Btn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 24f, startActive: true);

            bool can10 = scrolls >= 18 || jade >= 260;
            string lbl10 = scrolls >= 18 ? "十连刻印 (18卷)" : "十连刻印 (260玉)";
            UiTokens.MakeComicButton(_fullBody, "Eng10", new Vector2(0.5f, 0f), new Vector2(232f, 42f), new Vector2(436f, 114f),
                lbl10, can10 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 34, () =>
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
            ShowSubModal("刻印天成 · 恭喜获得", 956f, drops.Count > 1 ? 970f : 580f, body =>
            {
                int cols = drops.Count == 1 ? 1 : 4;
                float cellW = 208f, cellH = 224f, gapX = 14f, gapY = 16f;
                for (int i = 0; i < drops.Count; i++)
                {
                    var d = drops[i];
                    var rDef = SkillAndTalentConfig.GetRune(d.Skill, d.RuneIndex);
                    int rIdx = Mathf.Clamp((int)d.DropRarity, 0, UiTokens.RaritySlotColors.Length - 1);
                    int col = i % cols;
                    int row = i / cols;
                    float totalRowW = Math.Min(cols, drops.Count - row * cols) * cellW + (Math.Min(cols, drops.Count - row * cols) - 1) * gapX;
                    float x = -totalRowW * 0.5f + cellW * 0.5f + col * (cellW + gapX);
                    float y = -18f - row * (cellH + gapY);

                    var card = UiTokens.MakeRect($"Drop_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(cellW, cellH));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                    var box = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(102f, 102f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rIdx]);
                    UiTokens.AddIcon(box, "Cr", UiTokens.UiSprite($"ic_crystal_{Mathf.Clamp(rIdx, 1, 5)}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                    if (d.IsRecommended)
                    {
                        var rec = UiTokens.MakeRect("Rec", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(100f, 38f));
                        UiTokens.AddImage(rec, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
                        UiTokens.AddText(rec, "推荐", 26, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);
                    }

                    UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(198f, 40f)),
                        rDef.Name, 28, UiTokens.RarityTextOnPaper[rIdx], TextAnchor.MiddleCenter, false, true);
                    UiTokens.AddText(UiTokens.MakeRect("Amt", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(198f, 34f)),
                        $"碎片 ×{d.Shards}", 26, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false);
                }

                UiTokens.MakeComicButton(body, "OkBtn", new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(400f, 94f),
                    "收 入 囊 中", UiBtnStyle.Gold, 36, HideSubModal);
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

            // 顶部一句通大号功能标卡（清晰告知“免费加属性、战力立涨、随时重置”，零小字堆积！）
            var hdr = UiTokens.MakeRect("BlessHdr", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(1004f, 108f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_parchment_panel"), Color.white);
            var hTxt = UiTokens.MakeRect("Txt", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(720f, 88f));
            hTxt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(hTxt, $"经脉赐福 · 剩余 {remain} 点\n<size=26><color=#624A32>升级 +3 · 渡劫 +5 · 随时重置</color></size>",
                29, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            bool canReset = _session.GetSpentBlessingPoints() > 0 || pendingSum > 0;
            UiTokens.MakeComicButton(hdr, "ResetBtn", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(212f, 80f),
                "免费重置", canReset ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 30, () =>
                {
                    ClearPendingBless();
                    _session.TryResetBlessingPoints();
                    ProceduralSfx.I?.Play("click", 0.6f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                }, canReset);

            // 8 行放大清晰属性卡（28px 标题 + 26px 收益 + 大号手触加减钮！）
            for (int i = 0; i < 8; i++)
            {
                int idx = i;
                int cur = _session.Profile.BlessingPoints[i];
                int add = _pendingBless[i];
                float y = -128f - i * 134f;

                var row = UiTokens.MakeRect($"BlessRow_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1004f, 122f));
                UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), add > 0 ? ArtLib.Hex("FFF1C6") : Color.white);
                var icBox = UiTokens.MakeRect("IcBox", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(88f, 88f));
                icBox.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[i % 5 + 1]);
                UiTokens.AddIcon(icBox, "Ic", UiTokens.UiSprite($"ic_stat_{i}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70f, 70f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                var nRt = UiTokens.MakeRect("Nm", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(124f, 0f), new Vector2(474f, 100f));
                nRt.pivot = new Vector2(0f, 0.5f);
                string addSuffix = add > 0 ? $" <color=#1E8838>(+{add})</color>" : "";
                UiTokens.AddText(nRt, $"{GameSession.BlessingNames[i]}  Lv.{cur}{addSuffix}\n<size=26><color=#5B452F>{GameSession.BlessingPerPointLabels[i]} / 点</color></size>",
                    28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                // [-] 按钮
                UiTokens.MakeComicButton(row, "Minus", new Vector2(1f, 0.5f), new Vector2(-286f, 0f), new Vector2(80f, 76f),
                    "−", UiBtnStyle.Stone, 34, () =>
                    {
                        if (_pendingBless[idx] > 0)
                        {
                            _pendingBless[idx]--;
                            ProceduralSfx.I?.Play("click", 0.4f);
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, add > 0);

                // 点数读数
                UiTokens.AddText(UiTokens.MakeRect("Val", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-204f, 0f), new Vector2(92f, 58f)),
                    $"{cur + add}", 30, add > 0 ? ArtLib.Hex("1D7E38") : UiTokens.TextDark, TextAnchor.MiddleCenter, false, true, true);

                // [+5] 快捷加点按钮
                UiTokens.MakeComicButton(row, "Plus5", new Vector2(1f, 0.5f), new Vector2(-114f, 0f), new Vector2(80f, 76f),
                    "+5", remain > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                    {
                        if (remain > 0)
                        {
                            _pendingBless[idx] += Math.Min(5, remain);
                            ProceduralSfx.I?.Play("click", 0.5f);
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, remain > 0);

                // [+] 按钮
                UiTokens.MakeComicButton(row, "Plus", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(80f, 76f),
                    "+", remain > 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 34, () =>
                    {
                        if (remain > 0)
                        {
                            _pendingBless[idx]++;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, remain > 0);
            }

            // 底部双大钮：左「一键加点」+ 右「确认加点」
            var autoBlessBtn = UiTokens.MakeComicButton(_fullBody, "AutoBless", new Vector2(0.5f, 0f), new Vector2(-232f, 10f), new Vector2(442f, 96f),
                remain > 0 ? $"一键加点 (+{remain})" : "已加满", remain > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 34, () =>
                {
                    int left = remain;
                    int[] prio = { 0, 3, 4, 2, 7, 5, 6, 1 };
                    for (int k = 0; left > 0; k = (k + 1) % prio.Length)
                    {
                        _pendingBless[prio[k]]++;
                        left--;
                    }
                    if (_session.TryApplyBlessingAllocation(_pendingBless))
                    {
                        ClearPendingBless();
                        ProceduralSfx.I?.Play("levelup", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                }, remain > 0);
            if (remain >= 3)
                UiTokens.MakeRedDot(autoBlessBtn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 24f, startActive: true);

            var confirmBlessBtn = UiTokens.MakeComicButton(_fullBody, "ConfirmBless", new Vector2(0.5f, 0f), new Vector2(232f, 10f), new Vector2(442f, 96f),
                pendingSum > 0 ? $"确认加点 (+{pendingSum})" : "选点后确认",
                pendingSum > 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 34, () =>
                {
                    if (_session.TryApplyBlessingAllocation(_pendingBless))
                    {
                        ClearPendingBless();
                        ProceduralSfx.I?.Play("levelup", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                }, pendingSum > 0);
            if (pendingSum > 0)
                UiTokens.MakeRedDot(confirmBlessBtn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 24f, startActive: true);
        }

        // ==================== 页签 4：12 槽位无损强化（业界顶配单焦点克制：顶部大卡【一键强化】唯一红点 + 单格【推荐】高亮，彻底告别 12 连红点轰炸！） ====================

        void BuildMartialEnhanceTab(int gold, int stones)
        {
            int recSlot = _session.GetRecommendedEnhanceSlot();
            bool anyCanEnh = recSlot >= 0;
            int minLv = int.MaxValue;
            for (int k = 0; k < 12; k++)
            {
                if (_session.Profile.SlotEnhanceLevels[k] < minLv) minLv = _session.Profile.SlotEnhanceLevels[k];
            }
            if (minLv == int.MaxValue) minLv = 0;
            int nextRes = ((minLv / 10) + 1) * 10;

            // 1. 顶部焦点羊皮纸共鸣主卡（一句通功能标 + 精确步数预览一键强化，每次最多稳升 5 级不失控！）
            _session.GetOneKeyEnhancePreview(5, out int okSteps, out int okGold, out _);
            var hdrRow = UiTokens.MakeRect("EnhTopBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1004f, 116f));
            UiTokens.AddImage(hdrRow, UiTokens.UiSprite("ui_parchment_panel"), anyCanEnh ? ArtLib.Hex("FFF6DC") : Color.white, true);

            var titleRt = UiTokens.MakeRect("EnhTitle", hdrRow, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -12f), new Vector2(648f, 44f));
            titleRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(titleRt, $"槽位强化 · 共鸣 {minLv}/{nextRes}（换装继承）", 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            var hintRt = UiTokens.MakeRect("EnhHint", hdrRow, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 12f), new Vector2(648f, 42f));
            hintRt.pivot = new Vector2(0f, 0f);
            string recLine = recSlot >= 0
                ? $"优先【{SimBalance.SlotNames[recSlot]}】 · 一键 +{Math.Max(1, okSteps)} 级（{okGold} 铜）"
                : "铜钱或精铁不足 · 斩妖与秘境获取";
            UiTokens.AddText(hintRt, recLine, 26, recSlot >= 0 ? ArtLib.Hex("145C2B") : UiTokens.TextSub, TextAnchor.MiddleLeft, false, true);

            var oneKeyEnh = UiTokens.MakeComicButton(hdrRow, "OneKeyEnhance", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(310f, 88f),
                anyCanEnh ? $"一键强化 (+{Math.Max(1, okSteps)})" : "资源不足", anyCanEnh ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                {
                    if (_session.TryOneKeyEnhanceSlots(5) > 0)
                    {
                        ProceduralSfx.I?.Play("levelup", 0.80f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                }, anyCanEnh);
            if (anyCanEnh)
                UiTokens.MakeRedDot(oneKeyEnh.GetComponent<RectTransform>(), new Vector2(-8f, -8f), 26f, startActive: true);

            // 2. 下方 12 装备槽位大卡（326×300，大图标 + 29px 名称 + 84px 高按钮，填满视觉空间零留白！）
            for (int i = 0; i < 12; i++)
            {
                var slot = (EquipSlot)i;
                int col = i % 3;
                int row = i / 3;
                int lv = _session.Profile.SlotEnhanceLevels[i];
                int gCost = MetaConfig.GetSlotEnhanceGoldCost(lv);
                int sCost = MetaConfig.GetSlotEnhanceStoneCost(lv);
                bool can = _session.CanEnhanceSlot(slot);
                bool isRec = i == recSlot;

                float x = -338f + col * 338f;
                float y = -138f - row * 316f;
                var card = UiTokens.MakeRect($"EnhCard_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(326f, 300f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), isRec ? ArtLib.Hex("FFF2C8") : Color.white);

                if (isRec)
                {
                    var recTag = UiTokens.MakeColoredPill(card, "RecTag", new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(96f, 38f),
                        ArtLib.Hex("1D8E46"), "推荐", 26);
                    recTag.pivot = new Vector2(1f, 1f);
                }

                var eq = _session.Battle.Equipped[i];
                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(96f, 96f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite(eq != null ? "ui_slot_equipped" : "ui_slot_empty"),
                    eq != null ? UiTokens.RaritySlotColors[Mathf.Clamp((int)eq.Rarity, 0, 6)] : Color.white);
                Sprite icSp = eq != null ? ArtLib.Load(eq.ArtKey) : UiTokens.UiSprite($"ui_sil_{i}");
                if (icSp != null) UiTokens.AddIcon(icBox, "Sp", icSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 80f));
                if (eq != null) UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -114f), new Vector2(304f, 40f)),
                    $"{SimBalance.SlotNames[i]}  +{lv}", 29, isRec ? ArtLib.Hex("7D3B04") : UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                float pctBonus = Mathf.Min(120f, lv * 3.0f);
                int slotPwDelta = _session.PreviewSlotEnhancePowerDelta(slot);
                string subStr = slotPwDelta > 0
                    ? (lv > 0 ? $"+{pctBonus:0.#}% · 战力+{slotPwDelta:N0}" : $"强化战力 +{slotPwDelta:N0}")
                    : (lv > 0 ? $"装等增幅 +{pctBonus:0.#}%" : "强化即永久增幅");
                UiTokens.AddText(UiTokens.MakeRect("Sub", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -156f), new Vector2(314f, 38f)),
                    subStr, 26, slotPwDelta > 0 ? ArtLib.Hex("1D6A30") : ArtLib.Hex("6B5237"), TextAnchor.MiddleCenter, false, true);

                string costStr = sCost > 0 ? $"{gCost}铜+{sCost}铁" : $"{gCost}铜";
                UiBtnStyle btnStyle = !can ? UiBtnStyle.Stone : (isRec ? UiBtnStyle.Gold : UiBtnStyle.Jade);
                UiTokens.MakeComicButton(card, "EnhBtn", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(288f, 84f),
                    $"强化 ({costStr})", btnStyle, 28, () =>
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
