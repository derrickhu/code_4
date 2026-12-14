using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 武学殿 4 大直觉页签（v1.0.34 对标《无尽宝藏》× 零困惑轻度重构）：
    /// - 页签 0【流派心法】：浏览与启用彻底分离（点顶部 3 系 Tab 仅预览，只有当前战斗生效流派挂「生效中」，需玩家主动点底钮【启用】才切换）；
    ///   12 节点回归纯粹被动属性树（主修 100% 生效 + 另两系 20% 永久常驻），点任意节点立见效果/+战力，残卷不足点击弹来源指引绝不装死！
    /// - 页签 1【技能符文】：5 大主动技 + 3 枚流派符文（附「配狂刃/配墨风/配霸体」抄作业标签）+ 顶栏【一键套用推荐符文】&【符文刻印神坛】入口；
    ///   刻印抽满碎片当场自动突破升阶并实时拔升战力，彻底消灭「抽完攻击+0」断层！
    /// - 页签 2【经脉赐福】：8 维免费属性加点 + 按当前生效流派权重【一键推荐加点】+ 手动选点实时预览【预计战力 +X】！
    /// - 页签 3【槽位强化】：12 槽无损继承强化 + 单焦点【推荐】+【一键强化】+ 缺资源点击清晰弹来源引导！
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        bool[] ComputeMartialTabRedDots()
        {
            return _session != null ? _session.GetMartialTabRedDots() : new bool[5];
        }

        bool[] ComputeMartial4TabRedDots()
        {
            bool[] d = ComputeMartialTabRedDots();
            return new[] { d[0], d[1] || d[2], d[3], d[4] };
        }

        void BuildMartialTemple()
        {
            int gold = _session.GetCurrency(CurrencyType.Gold);
            int stones = _session.GetCurrency(CurrencyType.EnhanceStone);
            int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            int jade = _session.GetCurrency(CurrencyType.Jade);

            _martialTab = Mathf.Clamp(_martialTab, 0, 3);
            if (_viewingSpecIndex < 0 || _viewingSpecIndex > 2)
                _viewingSpecIndex = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);

            string[] tabTitles = { "流派心法", "技能符文", "经脉赐福", "槽位强化" };
            bool[] tabDots = ComputeMartial4TabRedDots();
            string resTxt = _martialTab == 1
                ? $"残卷 {UiTokens.FormatCompactNum(scrolls)}  |  灵玉 {UiTokens.FormatCompactNum(jade)}  |  免费刻印 {_session.Profile.DailyFreeEngravingLeft}"
                : _martialTab == 2
                    ? $"可用赐福点 {_session.GetFreeBlessingPoints()} / {_session.GetTotalBlessingPoints()}"
                    : $"残卷 {UiTokens.FormatCompactNum(scrolls)}  |  铜钱 {UiTokens.FormatCompactNum(gold)}  |  精铁 {UiTokens.FormatCompactNum(stones)}";
            SetFullHeader($"武学殿 · {tabTitles[_martialTab]}", _martialTab == 1 ? "ic_jade" : "ic_scroll", resTxt, "ui_talent_bg", true);

            BuildBottomHexTabs(tabTitles, _martialTab, idx =>
            {
                _martialTab = idx;
                _martialFeedbackMsg = "";
                if (idx == 0) _viewingSpecIndex = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
                if (idx == 1) _session.MarkRuneTabVisited();
                ClearPendingBless();
                RebuildContent(DrawerKind.Martial);
            }, tabDots);

            switch (_martialTab)
            {
                case 0: BuildVisualTalentTree(scrolls); break;
                case 1: BuildMartialSkillTab(scrolls, jade); break;
                case 2: BuildMeridianBlessingTab(); break;
                default: BuildMartialEnhanceTab(gold, stones); break;
            }
        }

        // ==================== 页签 0：流派心法（先预览再主动启用 + 纯粹被动心法树 + 零死按钮） ====================

        static int ResolveTalentIconIndex(TalentNodeDef def, int localIdx)
        {
            switch (def.StatKind)
            {
                case TalentStatKind.AttackFlat:  return localIdx % 3 == 0 ? 0 : (localIdx % 3 == 1 ? 1 : 9);
                case TalentStatKind.CritRate:    return localIdx % 2 == 0 ? 2 : 12;
                case TalentStatKind.CritDamage:  return localIdx % 2 == 0 ? 6 : 14;
                case TalentStatKind.MaxHpFlat:   return 4;
                case TalentStatKind.DefenseFlat: return localIdx % 2 == 0 ? 3 : 13;
                case TalentStatKind.Lifesteal:   return 7;
                case TalentStatKind.AttackSpeed: return 8;
                case TalentStatKind.SkillDamage: return localIdx % 2 == 0 ? 11 : 5;
                default:                         return localIdx % 2 == 0 ? 10 : 15;
            }
        }

        void BuildVisualTalentTree(int scrolls)
        {
            int activeSpec = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
            int viewSpec = Mathf.Clamp(_viewingSpecIndex, 0, 2);
            bool viewingActive = viewSpec == activeSpec;
            int selLocal = Mathf.Clamp(_selectedTalentLocalIdx, 0, 11);

            // 1. 顶部 3 枚流派浏览页签（点击仅预览，绝不偷切流派！仅真正生效的流派贴绿章「生效中」！）
            for (int s = 0; s < 3; s++)
            {
                int spec = s;
                bool isViewed = spec == viewSpec;
                bool isActive = spec == activeSpec;
                var tabRt = UiTokens.MakeRect($"SpecBanner_{s}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-248f + s * 248f, -8f), new Vector2(232f, 68f));
                UiTokens.AddImage(tabRt, UiTokens.UiSprite(isViewed ? "ui_btn_gold" : "ui_res_ribbon"),
                    isViewed ? Color.white : new Color(0.30f, 0.23f, 0.17f, 0.96f), true);
                string tabLbl = isViewed && !isActive ? $"{SkillAndTalentConfig.SpecNames[s]}·预览" : SkillAndTalentConfig.SpecNames[s];
                UiTokens.AddText(tabRt, tabLbl, 28,
                    isViewed ? UiTokens.TextDark : ArtLib.Hex("FFF3D6"), TextAnchor.MiddleCenter, !isViewed, true);

                if (isActive)
                {
                    var tag = UiTokens.MakeColoredPill(tabRt, "OnTag", new Vector2(0f, 1f), new Vector2(4f, 12f), new Vector2(106f, 36f),
                        ArtLib.Hex("2CA850"), "生效中", 26);
                    tag.pivot = new Vector2(0f, 1f);
                }
                tabRt.gameObject.AddComponent<UiPressScale>();
                tabRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _viewingSpecIndex = spec;
                    _selectedTalentLocalIdx = 0;
                    _martialFeedbackMsg = spec == activeSpec
                        ? ""
                        : $"正在预览【{SkillAndTalentConfig.SpecNames[spec]}】被动与机制（未启用）· 点左下【启用】后生效";
                    ProceduralSfx.I?.Play("click", 0.50f);
                    RebuildContent(DrawerKind.Martial);
                });
            }

            // 2. 流派核心机制说明卡（左）+ 整齐并排「总属性 / 方案」双章（右）
            var mechCard = UiTokens.MakeRect("SpecMechCard", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-112f, -82f), new Vector2(772f, 102f));
            Color cardTint = viewSpec == 0 ? new Color(0.28f, 0.14f, 0.08f, 0.94f)
                           : viewSpec == 1 ? new Color(0.08f, 0.22f, 0.27f, 0.94f)
                           : new Color(0.24f, 0.19f, 0.08f, 0.94f);
            UiTokens.AddImage(mechCard, UiTokens.UiSprite("ui_res_ribbon"), cardTint);

            var mechTitleRt = UiTokens.MakeRect("MechTitle", mechCard, new Vector2(0f, 1f), new Vector2(0.58f, 1f), new Vector2(18f, -8f), new Vector2(-8f, 38f));
            mechTitleRt.pivot = new Vector2(0f, 1f);
            string statePrefix = viewingActive ? "★ 战斗特效：" : "☆ 预览特效：";
            UiTokens.AddText(mechTitleRt, $"{statePrefix}{SkillAndTalentConfig.SpecMechanicTitles[viewSpec]}", 26,
                viewSpec == 1 ? ArtLib.Hex("86F8FF") : ArtLib.Hex("FFE282"), TextAnchor.MiddleLeft, true, true);

            var counterPill = UiTokens.MakeRect("CounterTag", mechCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -6f), new Vector2(292f, 40f));
            counterPill.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(counterPill, UiTokens.UiSprite("ui_bar_frame"),
                viewSpec == 0 ? ArtLib.Hex("9E3219") : (viewSpec == 1 ? ArtLib.Hex("196A7A") : ArtLib.Hex("8A6618")));
            UiTokens.AddText(counterPill, SkillAndTalentConfig.SpecCounterTags[viewSpec], 26, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            var mechDescRt = UiTokens.MakeRect("MechDesc", mechCard, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 8f), new Vector2(-30f, 44f));
            mechDescRt.pivot = new Vector2(0f, 0f);
            UiTokens.AddText(mechDescRt, SkillAndTalentConfig.SpecMechanicDescs[viewSpec], 26, ArtLib.Hex("F6EEDD"), TextAnchor.MiddleLeft, false, true);

            BuildTalentTopToolBtn("TotalStatsBtn", 336f, -82f, "ui_round_stats_btn", "总属性", OpenTotalStatsModal);
            BuildTalentTopToolBtn("PresetBtn", 442f, -82f, "ui_round_preset_btn", "方案", OpenBuildPresetModal);

            // 2.5 规则一句通 / 实时交互回执条（彻底消灭“不知道干嘛”和“点了没反应”！）
            bool hasFb = !string.IsNullOrEmpty(_martialFeedbackMsg);
            var ruleBar = UiTokens.MakeRect("TalentRuleBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -189f), new Vector2(986f, 52f));
            UiTokens.AddImage(ruleBar, UiTokens.UiSprite("ui_res_ribbon"),
                hasFb ? new Color(0.32f, 0.16f, 0.06f, 0.94f)
                      : (viewingActive ? new Color(0.11f, 0.09f, 0.06f, 0.90f) : new Color(0.14f, 0.24f, 0.30f, 0.94f)));
            string ruleText = hasFb
                ? $"★ {_martialFeedbackMsg}"
                : (viewingActive
                    ? "主修 100% 生效 · 另两系 20% 永久常驻"
                    : $"预览【{SkillAndTalentConfig.SpecNames[viewSpec]}】中 · 点左下【启用】生效");
            UiTokens.AddText(UiTokens.MakeStretch("T", ruleBar, 14f, 2f, 14f, 2f), ruleText, 26,
                hasFb ? ArtLib.Hex("FFE680") : (viewingActive ? ArtLib.Hex("EFE5CE") : ArtLib.Hex("B8F5FF")),
                TextAnchor.MiddleCenter, true, true);

            // 3. 100% 纯粹被动心法星图（12 节点全为被动属性，零假冒技能槽、零重复符文弹窗！）
            var graphRoot = UiTokens.MakeStretch("TalentGraph", _fullBody, 16f, 248f, 16f, 244f);
            var stageBg = UiTokens.MakeStretch("StageShade", graphRoot, 0f, 0f, 0f, 0f);
            UiTokens.AddImage(stageBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.08f, 0.06f, 0.04f, 0.42f));

            Vector2[] pos =
            {
                new Vector2(-264f,  376f), // 0: 一重左翼
                new Vector2( 264f,  376f), // 1: 一重右翼
                new Vector2(-184f,  192f), // 2: 二重左菱翼
                new Vector2(   0f,  376f), // 3: ★ 一重秘传被动
                new Vector2( 184f,  192f), // 4: 二重右菱翼
                new Vector2(-264f,    8f), // 5: 三重左翼
                new Vector2( 264f,    8f), // 6: 三重右翼
                new Vector2(   0f,    8f), // 7: ★ 三重秘传被动
                new Vector2(-264f, -176f), // 8: 四重左翼
                new Vector2(   0f, -352f), // 9: 巅峰 · 镇派绝学
                new Vector2( 264f, -176f), // 10: 四重右翼
                new Vector2(   0f, -176f), // 11: ★ 四重秘传被动
            };

            string[] tierLabels = { "一重\n根基", "二重\n淬炼", "三重\n觉醒", "四重\n宗师" };
            float[] tierYs = { 376f, 192f, 8f, -176f };
            for (int t = 0; t < tierLabels.Length; t++)
            {
                var lineRt = UiTokens.MakeRect($"TierLine_{t}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(28f, tierYs[t]), new Vector2(812f, 2f));
                UiTokens.AddImage(lineRt, ArtLib.WhiteRect, new Color(0.84f, 0.68f, 0.36f, 0.14f));

                var stampRt = UiTokens.MakeRect($"TierStamp_{t}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-444f, tierYs[t]), new Vector2(92f, 74f));
                UiTokens.AddImage(stampRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.18f, 0.13f, 0.08f, 0.72f));
                UiTokens.AddText(stampRt, tierLabels[t], 26, ArtLib.Hex("E8D4A8"), TextAnchor.MiddleCenter, true, false).lineSpacing = 1.02f;
            }

            int[,] edges =
            {
                { 0, 3 }, { 1, 3 },
                { 3, 2 }, { 3, 4 }, { 2, 7 }, { 4, 7 },
                { 5, 7 }, { 6, 7 },
                { 7, 11 },
                { 8, 11 }, { 10, 11 },
                { 11, 9 }
            };

            int baseIdx = viewSpec * 12;
            for (int e = 0; e < edges.GetLength(0); e++)
            {
                bool lit = _session.Profile.TalentNodeLevels[baseIdx + edges[e, 0]] > 0
                        && _session.Profile.TalentNodeLevels[baseIdx + edges[e, 1]] > 0;
                bool halfLit = _session.Profile.TalentNodeLevels[baseIdx + edges[e, 0]] > 0
                            || _session.Profile.TalentNodeLevels[baseIdx + edges[e, 1]] > 0;
                DrawTreeEdge(graphRoot, pos[edges[e, 0]], pos[edges[e, 1]], lit || halfLit);
            }

            string[] keystoneTags = { "核心秘传", "高阶秘传", "终极秘传" };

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
                int icIdx = ResolveTalentIconIndex(def, i);

                if (def.IsKeystone)
                {
                    int kOrder = i == 3 ? 0 : (i == 7 ? 1 : 2);
                    var nodeRt = UiTokens.MakeRect($"KeyNode_{i}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(126f, 126f));

                    if (selected)
                    {
                        var selRing = UiTokens.MakeRect("SelRing", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));
                        UiTokens.AddImage(selRing, ArtLib.CircleRing, ArtLib.Hex("FFE26A"), false, Image.Type.Simple);
                    }
                    if (learned || can)
                    {
                        var gRt = UiTokens.MakeRect("Glow", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(158f, 158f));
                        UiTokens.AddImage(gRt, ArtLib.CircleSoft,
                            learned ? new Color(1f, 0.78f, 0.26f, 0.44f) : new Color(0.45f, 0.92f, 0.52f, 0.24f), false, Image.Type.Simple);
                    }
                    UiTokens.AddImage(UiTokens.MakeStretch("Socket", nodeRt), UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);
                    UiTokens.AddIcon(nodeRt, "Art", UiTokens.UiSprite($"talent_ic_{icIdx}"), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(76f, 76f),
                        learned ? Color.white : new Color(0.80f, 0.76f, 0.70f, 0.94f));

                    UiTokens.AddText(UiTokens.MakeRect("KTag", nodeRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 16f), new Vector2(168f, 34f)),
                        keystoneTags[kOrder], 26, ArtLib.Hex("FFE9A2"), TextAnchor.MiddleCenter, true, true);

                    if (can)
                    {
                        var dot = UiTokens.MakeRect("UpGem", nodeRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(22f, 22f));
                        UiTokens.AddImage(dot, ArtLib.CircleSoft, ArtLib.Hex("38E86E"), false, Image.Type.Simple);
                    }

                    var namePlaque = UiTokens.MakeRect("NmBg", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -24f), new Vector2(226f, 40f));
                    UiTokens.AddImage(namePlaque, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.08f, 0.05f, 0.92f));
                    UiTokens.AddText(namePlaque, $"{cleanName} {lv}/{def.MaxLevel}", 26,
                        learned ? ArtLib.Hex("FFE67C") : ArtLib.Hex("E8DFCE"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnClickTalentNode(localIdx, gIdx));
                }
                else
                {
                    bool isApex = i == 9;
                    float sz = isApex ? 106f : 96f;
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

                    float icSz = isApex ? 62f : 56f;
                    UiTokens.AddIcon(nodeRt, "Art", UiTokens.UiSprite($"talent_ic_{icIdx}"), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(icSz, icSz),
                        learned ? Color.white : new Color(0.76f, 0.72f, 0.66f, 0.88f));

                    if (can)
                    {
                        var dot = UiTokens.MakeRect("UpGem", nodeRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(20f, 20f));
                        UiTokens.AddImage(dot, ArtLib.CircleSoft, ArtLib.Hex("38E86E"), false, Image.Type.Simple);
                    }

                    var lblBg = UiTokens.MakeRect("LblBg", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -24f), new Vector2(212f, 40f));
                    UiTokens.AddImage(lblBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.08f, 0.05f, 0.92f));
                    UiTokens.AddText(lblBg, $"{cleanName} {lv}/{def.MaxLevel}", 26,
                        learned ? ArtLib.Hex("FFE696") : ArtLib.Hex("DDD2BE"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnClickTalentNode(localIdx, gIdx));
                }
            }

            // 4. 选中被动节点实时属性详情与直点升级栏（100% 透明：当前属性 → 下级属性 + 精确战力增量！）
            int selGlobal = baseIdx + selLocal;
            var selDef = SkillAndTalentConfig.TalentNodes[selGlobal];
            int selLv = _session.Profile.TalentNodeLevels[selGlobal];
            int selCost = SkillAndTalentConfig.GetTalentNodeScrollCost(selDef, selLv);
            bool selMax = selLv >= selDef.MaxLevel;
            bool selCan = !selMax && scrolls >= selCost;
            string selName = selDef.Name.TrimStart('★');

            var insp = UiTokens.MakeRect("TalentInspector", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(986f, 134f));
            insp.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(insp, UiTokens.UiSprite("ui_parchment_card"), new Color(0.95f, 0.90f, 0.80f, 0.96f));

            var inspIcBox = UiTokens.MakeRect("InspIc", insp, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(82f, 82f));
            inspIcBox.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", inspIcBox), UiTokens.UiSprite(selDef.IsKeystone ? "ui_skill_socket" : "ui_talent_hex_on"), Color.white, false, Image.Type.Simple);
            Sprite selSp = UiTokens.UiSprite($"talent_ic_{ResolveTalentIconIndex(selDef, selLocal)}");
            if (selSp != null) UiTokens.AddIcon(inspIcBox, "Sp", selSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56f, 56f));

            string curStatTxt = FormatTalentTotalBonus(selDef, selLv);
            int talentPwDelta = selMax ? 0 : _session.PreviewTalentNodePowerDelta(selGlobal);
            string pwHint = talentPwDelta > 0 ? $" · <color=#B84A00>战力+{UiTokens.FormatCompactNum(talentPwDelta)}</color>" : "";
            string nextStatTxt = selMax ? "已修至圆满" : $"下级：{FormatTalentTotalBonus(selDef, selLv + 1)}{pwHint}";
            string roleTag = selDef.IsKeystone ? "核心被动" : (selLocal == 9 ? "镇派被动" : "被动属性");

            var inspTxt = UiTokens.MakeRect("InspTxt", insp, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(114f, 0f), new Vector2(-396f, 118f));
            inspTxt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(inspTxt,
                $"{selName}  Lv.{selLv}/{selDef.MaxLevel}  [{roleTag}]\n<size=26><color=#5B442A>{curStatTxt} → {nextStatTxt}</color></size>",
                28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.12f;

            // 升级按钮永远可点（零静默死钮！残卷不足点它立刻告知缺口与获取途径）
            UiTokens.MakeComicButton(insp, "StudyBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(256f, 82f),
                selMax ? "已满级" : $"升级 ({selCost}卷)",
                selCan ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () => TryUpgradeNodeAndRefresh(selGlobal), true);

            // 5. 底部双主控钮：左「启用【XX】流派 / ✓ 当前生效」+ 右「一键升级当前系」
            if (!viewingActive)
            {
                int swDelta = _session.PreviewSpecSwitchPowerDelta(viewSpec);
                string enableLbl = swDelta > 0
                    ? $"启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】(+{UiTokens.FormatCompactNum(swDelta)})"
                    : $"启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】流派";
                UiTokens.MakeComicButton(_fullBody, "EnableSpecBtn", new Vector2(0.5f, 0f), new Vector2(-222f, 12f), new Vector2(414f, 92f),
                    enableLbl, UiBtnStyle.Gold, 30, () =>
                    {
                        if (_session.SwitchActiveSpec(viewSpec))
                        {
                            _martialFeedbackMsg = $"已启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】流派！{SkillAndTalentConfig.SpecMechanicTitles[viewSpec]}已投入战斗";
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, true);
            }
            else
            {
                UiTokens.MakeComicButton(_fullBody, "SpecStateBtn", new Vector2(0.5f, 0f), new Vector2(-222f, 12f), new Vector2(414f, 92f),
                    $"✓ 当前生效 · {SkillAndTalentConfig.SpecNames[activeSpec]}", UiBtnStyle.Jade, 30, () =>
                    {
                        _martialFeedbackMsg = $"【{SkillAndTalentConfig.SpecNames[activeSpec]}】正在战斗中生效 · 点顶部另外两系可先预览再决定启用";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                    }, true);
            }

            bool canAnyInView = _session.CanUpgradeAnyNodeInSpec(viewSpec, out int cheapestCost, out bool allMaxed);
            string oneKeyLbl = allMaxed ? "本系已满级" : (canAnyInView ? $"一键升级 ({scrolls}卷)" : $"残卷不足 (需{cheapestCost}卷)");
            var oneKeyBtn = UiTokens.MakeComicButton(_fullBody, "OneKeyUpgrade", new Vector2(0.5f, 0f), new Vector2(222f, 12f), new Vector2(414f, 92f),
                oneKeyLbl, canAnyInView ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                {
                    if (allMaxed)
                    {
                        _martialFeedbackMsg = $"【{SkillAndTalentConfig.SpecNames[viewSpec]}】全部 12 项心法已圆满！可切其他流派修习 20% 常驻加成";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                        return;
                    }
                    int pBefore = _session.Battle.Stats.TotalPower;
                    int cnt = _session.OneKeyUpgradeSpec(viewSpec);
                    if (cnt > 0)
                    {
                        int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                        _martialFeedbackMsg = $"已升级【{SkillAndTalentConfig.SpecNames[viewSpec]}】心法 +{cnt} 级" + (pGain > 0 ? $" · 战力 +{UiTokens.FormatCompactNum(pGain)}！" : "！");
                        ProceduralSfx.I?.Play("levelup", 0.80f);
                        ShadowForge.Platform.Haptics.Medium();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                    else
                    {
                        _martialFeedbackMsg = $"心法残卷不足（最低需 {cheapestCost} 卷，当前 {scrolls} 卷）· 可去【无尽剑塔】或【江湖坊市】获取";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                    }
                }, true);
            if (canAnyInView)
                UiTokens.MakeRedDot(oneKeyBtn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 24f, startActive: true);
        }

        void OnClickTalentNode(int localIdx, int globalIdx)
        {
            var def = SkillAndTalentConfig.TalentNodes[globalIdx];
            string cleanName = def.Name.TrimStart('★');
            if (_selectedTalentLocalIdx == localIdx)
            {
                TryUpgradeNodeAndRefresh(globalIdx);
            }
            else
            {
                _selectedTalentLocalIdx = localIdx;
                int lv = _session.Profile.TalentNodeLevels[globalIdx];
                int cost = SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv);
                _martialFeedbackMsg = lv >= def.MaxLevel
                    ? $"已选中【{cleanName}】（已圆满：{FormatTalentTotalBonus(def, lv)}）"
                    : $"已选中【{cleanName}】· 再点一次或点右下【升级({cost}卷)】提升 {def.Desc}";
                ProceduralSfx.I?.Play("click", 0.45f);
                RebuildContent(DrawerKind.Martial);
            }
        }

        void TryUpgradeNodeAndRefresh(int gIdx)
        {
            var def = SkillAndTalentConfig.TalentNodes[gIdx];
            string cleanName = def.Name.TrimStart('★');
            int lv = _session.Profile.TalentNodeLevels[gIdx];
            if (lv >= def.MaxLevel)
            {
                _martialFeedbackMsg = $"【{cleanName}】已修至满级（{FormatTalentTotalBonus(def, lv)}）";
                ProceduralSfx.I?.Play("click", 0.45f);
                RebuildContent(DrawerKind.Martial);
                return;
            }
            int cost = SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv);
            int curScrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            if (curScrolls < cost)
            {
                _martialFeedbackMsg = $"残卷不足：升级【{cleanName}】需 {cost} 卷（当前 {curScrolls} 卷）· 去【无尽剑塔】获取";
                ProceduralSfx.I?.Play("click", 0.45f);
                RebuildContent(DrawerKind.Martial);
                return;
            }
            int pBefore = _session.Battle.Stats.TotalPower;
            if (_session.TryUpgradeTalentNode(gIdx))
            {
                int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                _martialFeedbackMsg = $"【{cleanName}】升至 Lv.{lv + 1}（{FormatTalentTotalBonus(def, lv + 1)}）" + (pGain > 0 ? $" · 战力+{UiTokens.FormatCompactNum(pGain)}" : "");
                ProceduralSfx.I?.PlayCombo("upgrade", 0.78f);
                ShadowForge.Platform.Haptics.Light();
                _onChanged?.Invoke();
                RebuildContent(DrawerKind.Martial);
            }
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

        void OpenSkillRuneDetailModal(SkillId skillId)
        {
            int idx = (int)skillId;
            var sk = _session.Battle.Skills[idx];
            int skLv = _session.Profile.SkillLevels[idx];
            int curRune = _session.Profile.SkillRunes[idx];
            int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            int skCost = _session.GetSkillUpgradeScrollCost(skillId);
            bool unlocked = _session.IsSkillUnlocked(skillId);
            GetSkillRoleVisual(skillId, out string roleTag, out Color roleCol);

            ShowSubModal($"{sk.Name} · Lv.{skLv}", 956f, 1000f, body =>
            {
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
                int skPwDelta = unlocked ? _session.PreviewSkillUpgradePowerDelta(skillId) : 0;
                string statLine = skillId == SkillId.IronShield
                    ? $"冷却 {sk.Cooldown:0.0}秒   ·   护盾增幅 +{(skLv - 1) * 14}%"
                    : $"冷却 {sk.Cooldown:0.0}秒   ·   威能 {multPct:0}%";
                string nextLine = !unlocked
                    ? "解锁后战斗自动释放 · 可随时切符文"
                    : (skLv >= 20
                        ? "技能已满级"
                        : (skPwDelta > 0
                            ? $"升1级：威能+14% · 预计战力 <color=#147A38>+{skPwDelta:N0}</color>"
                            : "升级威能 +14%（消耗心法残卷）"));
                var tRt = UiTokens.MakeRect("Txt", top, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(174f, 16f), new Vector2(-192f, 96f));
                tRt.pivot = new Vector2(0f, 0f);
                UiTokens.AddText(tRt, $"{statLine}\n<color=#624E3A>{nextLine}</color>", 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.20f;

                if (!string.IsNullOrEmpty(_martialFeedbackMsg))
                {
                    var tipRt = UiTokens.MakeRect("DetailFeedback", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 122f), new Vector2(884f, 48f));
                    UiTokens.AddImage(tipRt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.06f, 0.94f));
                    UiTokens.AddText(UiTokens.MakeStretch("T", tipRt, 14f, 2f, 14f, 2f), $"★ {_martialFeedbackMsg}", 26, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
                }

                AddSectionHeader(body, -204f, "三枚形态符文（0 消耗自由切换 · 刻印碎片满自动突破）");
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
                    string specTag = SkillAndTalentConfig.SpecNames[Mathf.Clamp(rDef.RecommendedSpec, 0, 2)];

                    var rCard = UiTokens.MakeRect($"RCard_{r}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(-296f + r * 296f, -252f), new Vector2(284f, 412f));
                    UiTokens.AddImage(rCard, UiTokens.UiSprite("ui_parchment_card"), eq ? ArtLib.Hex("FFF1C4") : Color.white);

                    UiTokens.AddIcon(rCard, "Cr", UiTokens.UiSprite($"ic_crystal_{r + 1}"), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(76f, 76f));
                    UiTokens.AddText(UiTokens.MakeRect("Nm", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(264f, 40f)),
                        $"{rDef.Name} Lv.{rLv}", 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
                    UiTokens.AddText(UiTokens.MakeRect("Ds", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -138f), new Vector2(264f, 100f)),
                        $"{rDef.Desc}\n<color=#1D7A36>推荐配【{specTag}】</color>\n碎片 {rShards}/{rNeed}", 26, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false).lineSpacing = 1.12f;

                    UiTokens.MakeComicButton(rCard, "UseBtn", new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(246f, 62f),
                        !unlocked ? "未解锁" : (eq ? "✓ 使用中" : "切 换"),
                        (!unlocked || eq) ? UiBtnStyle.Stone : UiBtnStyle.Jade, 28, () =>
                        {
                            if (!unlocked)
                            {
                                GameSession.GetSkillUnlockRequirement(skillId, out int reqLv, out int reqSt, out _);
                                string cond = reqSt > 0 ? $"升至 {reqLv} 级或通关第 {reqSt} 关" : $"升至 {reqLv} 级";
                                _martialFeedbackMsg = $"{cond}解锁【{sk.Name}】后可装配符文！";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenSkillRuneDetailModal(skillId);
                                return;
                            }
                            if (eq) return;
                            if (_session.SetSkillRune(skillId, rIdx))
                            {
                                _martialFeedbackMsg = $"【{sk.Name}】已切换【{rDef.Name}】：{rDef.Desc}";
                                ProceduralSfx.I?.Play("equip", 0.6f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Martial);
                                OpenSkillRuneDetailModal(skillId);
                            }
                        }, true);

                    var upRuneBtn = UiTokens.MakeComicButton(rCard, "UpRune", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(246f, 62f),
                        rLv >= 15 ? "已满级" : (rShards >= rNeed ? $"碎片升 ({rNeed}片)" : $"残卷升 ({rNeed}卷)"),
                        canUpRune ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                        {
                            if (!unlocked)
                            {
                                GameSession.GetSkillUnlockRequirement(skillId, out int reqLv, out int reqSt, out _);
                                _martialFeedbackMsg = $"先解锁【{sk.Name}】({(reqSt > 0 ? $"第{reqSt}关/{reqLv}级" : $"{reqLv}级")})再升级符文！";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenSkillRuneDetailModal(skillId);
                                return;
                            }
                            if (rLv >= 15)
                            {
                                _martialFeedbackMsg = $"【{rDef.Name}】已达满级 Lv.15！";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenSkillRuneDetailModal(skillId);
                                return;
                            }
                            if (_session.TryUpgradeRune(skillId, rIdx))
                            {
                                _martialFeedbackMsg = $"【{rDef.Name}】升至 Lv.{rLv + 1}！永久攻+18 血+105 技伤+0.9%";
                                ProceduralSfx.I?.Play("levelup", 0.72f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Martial);
                                OpenSkillRuneDetailModal(skillId);
                            }
                            else
                            {
                                _martialFeedbackMsg = $"碎片({rShards}/{rNeed})与残卷({scrolls}/{rNeed})不足 · 点左下「符文刻印」或去无尽剑塔获取！";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenSkillRuneDetailModal(skillId);
                            }
                        }, true);
                    if (shardReady)
                        UiTokens.MakeRedDot(upRuneBtn.GetComponent<RectTransform>(), new Vector2(-6f, -6f), 20f, startActive: true);
                }

                // 底部双按钮：左「前往符文刻印」+ 右「升级技能」
                UiTokens.MakeComicButton(body, "GoEngraveBtn", new Vector2(0.5f, 0f), new Vector2(-218f, 18f), new Vector2(414f, 90f),
                    _session.Profile.DailyFreeEngravingLeft > 0 ? $"免费刻印 ({_session.Profile.DailyFreeEngravingLeft}/2)" : "符文刻印抽碎片",
                    UiBtnStyle.Jade, 30, OpenRuneEngravingModal, true);

                bool canSk = unlocked && skLv < 20 && scrolls >= skCost;
                string skBtnTxt = !unlocked ? "未解锁" : (skLv >= 20 ? "技能已满级" : $"升级技能 ({skCost}卷)");
                UiTokens.MakeComicButton(body, "UpSkill", new Vector2(0.5f, 0f), new Vector2(218f, 18f), new Vector2(414f, 90f),
                    skBtnTxt, canSk ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                    {
                        if (!unlocked)
                        {
                            GameSession.GetSkillUnlockRequirement(skillId, out int reqLv, out int reqSt, out _);
                            _martialFeedbackMsg = $"需{(reqSt > 0 ? $"通关第 {reqSt} 关或升至 {reqLv} 级" : $"升至 {reqLv} 级")}解锁【{sk.Name}】！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenSkillRuneDetailModal(skillId);
                            return;
                        }
                        if (skLv >= 20)
                        {
                            _martialFeedbackMsg = $"【{sk.Name}】已达满级 Lv.20！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenSkillRuneDetailModal(skillId);
                            return;
                        }
                        int beforePw = _session.Battle.Stats.TotalPower;
                        if (_session.TryUpgradeSkill(skillId))
                        {
                            int pwGain = Math.Max(0, _session.Battle.Stats.TotalPower - beforePw);
                            _martialFeedbackMsg = pwGain > 0
                                ? $"【{sk.Name}】升至 Lv.{skLv + 1} · 威能+14% · 战力 +{pwGain:N0}！"
                                : $"【{sk.Name}】升至 Lv.{skLv + 1}，技能威能提升 +14%！";
                            ProceduralSfx.I?.Play("levelup", 0.8f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenSkillRuneDetailModal(skillId);
                        }
                        else
                        {
                            _martialFeedbackMsg = $"心法残卷不足（需 {skCost} 卷，当前 {scrolls}）· 无尽剑塔与主线任务可获！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenSkillRuneDetailModal(skillId);
                        }
                    }, true);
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
            ShowSubModal("武学流派方案（一键切心法+符文）", 948f, 810f, body =>
            {
                string[] titles = { "方案一 · 破盾暴击（狂刃）", "方案二 · 真伤高频（墨风）", "方案三 · 护盾反伤（霸体）" };
                int cur = Mathf.Clamp(_session.Profile.ActivePresetIndex, 0, 2);
                for (int p = 0; p < 3; p++)
                {
                    int idx = p;
                    bool active = idx == cur;
                    int spec = Mathf.Clamp(_session.Profile.PresetSpecs[idx], 0, 2);
                    var card = UiTokens.MakeRect($"Preset_{p}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f - p * 214f), new Vector2(876f, 198f));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), active ? ArtLib.Hex("FFF4D2") : Color.white);

                    string runeSummary = "";
                    for (int s = 0; s < 5; s++)
                    {
                        int rIdx = Mathf.Clamp(_session.Profile.PresetRunes[idx * 5 + s], 0, 2);
                        runeSummary += SkillAndTalentConfig.SkillRunes[s * 3 + rIdx].Name + (s < 4 ? " · " : "");
                    }
                    var tRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(600f, 174f));
                    tRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(tRt, $"{titles[p]}\n主修流派：【{SkillAndTalentConfig.SpecNames[spec]}】\n符文：{runeSummary}", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                    UiTokens.MakeComicButton(card, "Use", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(216f, 86f),
                        active ? "生效中" : "启 用", active ? UiBtnStyle.Jade : UiBtnStyle.Gold, 30, () =>
                        {
                            _session.SwitchBuildPreset(idx);
                            _viewingSpecIndex = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
                            _martialFeedbackMsg = $"已启用{titles[idx]}！";
                            ProceduralSfx.I?.Play("levelup", 0.65f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenBuildPresetModal();
                        });
                }
            });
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

        // ==================== 页签 1：技能符文总览 + 顶栏【一键套用推荐符文】&【符文刻印神坛】入口 ====================

        void BuildMartialSkillTab(int scrolls, int jade)
        {
            int activeSpec = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
            string activeSpecName = SkillAndTalentConfig.SpecNames[activeSpec];
            int freeEngLeft = _session.Profile.DailyFreeEngravingLeft;
            int totalRuneLv = 0;
            for (int r = 0; r < 15; r++) totalRuneLv += Math.Max(1, _session.Profile.RuneLevels[r]) - 1;

            // 顶部紧凑功能聚合条（1012×106）：左侧显示符文刻印实时战力收益/操作反馈，右侧双键【套用推荐】+【符文刻印(免费)】！
            var topBar = UiTokens.MakeRect("SkillEngBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1012f, 106f));
            UiTokens.AddImage(topBar, UiTokens.UiSprite("ui_res_ribbon"),
                !string.IsNullOrEmpty(_martialFeedbackMsg) ? new Color(0.28f, 0.14f, 0.06f, 0.95f) : new Color(0.12f, 0.10f, 0.08f, 0.94f));

            string line1 = totalRuneLv > 0
                ? $"符文 +{totalRuneLv}级 · 攻+{totalRuneLv * 18} 血+{totalRuneLv * 105}"
                : "5大技换符文 · 刻印满片自动涨战";
            string line2 = !string.IsNullOrEmpty(_martialFeedbackMsg)
                ? $"★ {_martialFeedbackMsg}"
                : $"当前【{activeSpecName}】· 点符文 0 消耗切换";
            var barTxtRt = UiTokens.MakeRect("Txt", topBar, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(16f, 0f), new Vector2(-492f, 96f));
            barTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(barTxtRt, $"{line1}\n<color=#FFE99A>{line2}</color>",
                26, ArtLib.Hex("EFE6D5"), TextAnchor.MiddleLeft, true, true).lineSpacing = 1.12f;

            UiTokens.MakeComicButton(topBar, "ApplySpecRunesBtn", new Vector2(1f, 0.5f), new Vector2(-268f, 0f), new Vector2(214f, 76f),
                $"配【{activeSpecName}】", UiBtnStyle.Stone, 26, () =>
                {
                    int changed = _session.ApplyRecommendedRunesForSpec(activeSpec);
                    _martialFeedbackMsg = changed > 0
                        ? $"已一键配齐【{activeSpecName}】推荐 5 枚符文（变更 {changed} 处）！"
                        : $"当前 5 技符文已是【{activeSpecName}】最佳搭配！";
                    ProceduralSfx.I?.Play("equip", 0.72f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                }, true);

            string engBtnLbl = freeEngLeft > 0 ? $"免费刻印({freeEngLeft})" : "符文刻印";
            var engOpenBtn = UiTokens.MakeComicButton(topBar, "OpenEngravingBtn", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(242f, 76f),
                engBtnLbl, freeEngLeft > 0 ? UiBtnStyle.Gold : UiBtnStyle.Jade, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    OpenRuneEngravingModal();
                }, true);
            if (freeEngLeft > 0)
                UiTokens.MakeRedDot(engOpenBtn.GetComponent<RectTransform>(), new Vector2(-8f, -8f), 22f, startActive: true);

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

                float y = -122f - i * 262f;
                var card = UiTokens.MakeRect($"SkCard_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1012f, 250f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white);

                var hdr = UiTokens.MakeRect("SkHdr", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(984f, 72f));
                UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_parchment_card"), unlocked ? ArtLib.Hex("F5EAD3") : ArtLib.Hex("DED5C3"));

                var skSlot = UiTokens.MakeRect("SkIc", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(64f, 64f));
                skSlot.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Sock", skSlot), UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);
                var sp = ArtLib.Load(sk.IconKey);
                if (sp != null) UiTokens.AddIcon(skSlot, "Img", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50f, 50f), unlocked ? Color.white : new Color(0.58f, 0.55f, 0.52f, 0.88f));
                skSlot.gameObject.AddComponent<UiPressScale>();
                skSlot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    OpenSkillRuneDetailModal(skId);
                });

                var nmRt = UiTokens.MakeRect("Nm", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(208f, 44f));
                nmRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(nmRt, $"{sk.Name} Lv.{lv}", 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                var roleRt = UiTokens.MakeColoredPill(hdr, "Role", new Vector2(0f, 0.5f), new Vector2(292f, 0f), new Vector2(174f, 40f),
                    unlocked ? roleCol : ArtLib.Hex("6B5F52"), roleTag, 26);
                roleRt.pivot = new Vector2(0f, 0.5f);

                string statStr;
                string lockHintText = "";
                if (!unlocked)
                {
                    GameSession.GetSkillUnlockRequirement(skId, out int reqLv, out int reqSt, out string lockTag);
                    statStr = $"{lockTag}解锁";
                    lockHintText = $"需主角 {reqLv} 级或通关第 {reqSt} 关自动解锁【{sk.Name}】";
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
                var stRt = UiTokens.MakeRect("Stat", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(472f, 0f), new Vector2(194f, 40f));
                stRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(stRt, statStr, 26, unlocked ? UiTokens.TextSub : ArtLib.Hex("8A3820"), TextAnchor.MiddleLeft, false, true);

                var detBtn = UiTokens.MakeComicButton(hdr, $"Detail_{i}", new Vector2(1f, 0.5f), new Vector2(-206f, 0f), new Vector2(104f, 60f),
                    "详情", UiBtnStyle.Stone, 28, () => OpenSkillRuneDetailModal(skId), true);
                if (hasShardUp)
                    UiTokens.MakeRedDot(detBtn.GetComponent<RectTransform>(), new Vector2(-6f, -6f), 20f, startActive: true);

                string upLbl = !unlocked ? "未解锁" : (lv >= 20 ? "已满级" : $"升级({skCost}卷)");
                var upBtn = UiTokens.MakeComicButton(hdr, $"UpSk_{i}", new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(188f, 60f),
                    upLbl, canUpSkill ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                    {
                        if (!unlocked)
                        {
                            _martialFeedbackMsg = lockHintText;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                            return;
                        }
                        if (lv >= 20)
                        {
                            _martialFeedbackMsg = $"【{sk.Name}】已达满级 Lv.20！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                            return;
                        }
                        if (scrolls < skCost)
                        {
                            _martialFeedbackMsg = $"残卷不足：升级【{sk.Name}】需 {skCost} 卷（当前 {scrolls} 卷）· 去【无尽剑塔】获取";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                            return;
                        }
                        if (_session.TryUpgradeSkill(skId))
                        {
                            _martialFeedbackMsg = $"【{sk.Name}】升至 Lv.{lv + 1}！战斗技能威能提升 +14%";
                            ProceduralSfx.I?.Play("levelup", 0.78f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, true);
                if (i == recSkillDotIdx)
                    UiTokens.MakeRedDot(upBtn.GetComponent<RectTransform>(), new Vector2(-6f, -6f), 20f, startActive: true);

                // 底行：3 枚带流派抄作业标签的符文卡（点未装配立即 0 消耗切换形态并弹回执！）
                for (int r = 0; r < 3; r++)
                {
                    int runeIdx = r;
                    var rDef = SkillAndTalentConfig.SkillRunes[i * 3 + r];
                    int rLv = _session.GetRuneLevel(skId, r);
                    int rShards = _session.GetRuneShards(skId, r);
                    int rNeed = _session.GetRuneUpgradeNeed(rLv);
                    bool sel = curRune == r;
                    bool matchesSpec = rDef.RecommendedSpec == activeSpec;
                    string recSpecName = SkillAndTalentConfig.SpecNames[Mathf.Clamp(rDef.RecommendedSpec, 0, 2)];

                    var rBtnRt = UiTokens.MakeRect($"Rune_{i}_{r}", card, new Vector2(0f, 0f), new Vector2(0f, 0f),
                        new Vector2(17f + r * 332f, 12f), new Vector2(316f, 150f));
                    rBtnRt.pivot = new Vector2(0f, 0f);
                    UiTokens.AddImage(rBtnRt, UiTokens.UiSprite(sel ? "ui_btn_gold" : "ui_btn_stone"), Color.white, true);

                    UiTokens.AddIcon(rBtnRt, "Cr", UiTokens.UiSprite($"ic_crystal_{r + 1}"), new Vector2(0f, 1f), new Vector2(12f, -14f), new Vector2(44f, 44f));
                    Color titleCol = sel ? UiTokens.TextDark : ArtLib.Hex("FFF6DC");
                    Color descCol = sel ? ArtLib.Hex("4A3114") : ArtLib.Hex("EFE6D5");
                    var rtTxt = UiTokens.MakeRect("RT", rBtnRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(62f, -14f), new Vector2(-114f, 42f));
                    rtTxt.pivot = new Vector2(0f, 1f);
                    UiTokens.AddText(rtTxt, $"{rDef.Name} Lv.{rLv}", 26, titleCol, TextAnchor.MiddleLeft, !sel, true);

                    if (sel)
                    {
                        var chk = UiTokens.MakeColoredPill(rBtnRt, "EqMark", new Vector2(1f, 1f), new Vector2(-10f, -14f), new Vector2(44f, 36f),
                            ArtLib.Hex("2CA850"), "✓", 26);
                        chk.pivot = new Vector2(1f, 1f);
                    }

                    var rdRt = UiTokens.MakeRect("RD", rBtnRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(292f, 44f));
                    rdRt.pivot = new Vector2(0.5f, 0f);
                    UiTokens.AddText(rdRt, rDef.Desc, 26, descCol, TextAnchor.MiddleCenter, !sel, true);

                    string metaHex = matchesSpec ? (sel ? "#145C2B" : "#8AFFA6") : (sel ? "#6D5434" : "#CFC4B0");
                    var metaRt = UiTokens.MakeRect("RM", rBtnRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(292f, 34f));
                    metaRt.pivot = new Vector2(0.5f, 0f);
                    UiTokens.AddText(metaRt, $"<color={metaHex}>配{recSpecName}</color> · 碎片{rShards}/{rNeed}", 26, descCol, TextAnchor.MiddleCenter, !sel, false);

                    rBtnRt.gameObject.AddComponent<UiPressScale>();
                    rBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        if (!unlocked)
                        {
                            GameSession.GetSkillUnlockRequirement(skId, out int reqLv, out int reqSt, out _);
                            string cond = reqSt > 0 ? $"升至 {reqLv} 级或通关第 {reqSt} 关" : $"升至 {reqLv} 级";
                            _martialFeedbackMsg = $"{cond}解锁【{sk.Name}】后可自由切换符文！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                            return;
                        }
                        if (sel)
                        {
                            ProceduralSfx.I?.Play("click", 0.5f);
                            OpenSkillRuneDetailModal(skId);
                        }
                        else if (_session.SetSkillRune(skId, runeIdx))
                        {
                            _martialFeedbackMsg = $"【{sk.Name}】已换装【{rDef.Name}】：{rDef.Desc}（0 消耗生效！）";
                            ProceduralSfx.I?.Play("equip", 0.65f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                    });
                }
            }
        }

        // ==================== 符文刻印神坛弹窗（整合进「技能符文」顶栏 · 抽满碎片立即自动突破涨战力！） ====================

        void OpenRuneEngravingModal()
        {
            int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            int jade = _session.GetCurrency(CurrencyType.Jade);
            int pityLeft = 10 - _session.Profile.EngravingPityCounter;
            int freeLeft = _session.Profile.DailyFreeEngravingLeft;
            int totalRuneLv = 0;
            for (int r = 0; r < 15; r++) totalRuneLv += Math.Max(1, _session.Profile.RuneLevels[r]) - 1;

            ShowSubModal("符文刻印神坛 · 满片自动突破涨战", 956f, 1040f, body =>
            {
                // 顶部祭坛主景卡（RectMask2D + 原比例裁切手绘 ui_engraving_altar_bg，1.00x 零拉伸畸变！）
                var stage = UiTokens.MakeRect("AltarStage", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(880f, 520f));
                UiTokens.AddImage(stage, UiTokens.UiSprite("ui_slot_frame"), Color.white);
                var bgClip = UiTokens.MakeStretch("BgClip", stage, 6f, 6f, 6f, 6f);
                bgClip.gameObject.AddComponent<RectMask2D>();
                var bgRt = UiTokens.MakeRect("Bg", bgClip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(868f, 1414f));
                UiTokens.AddImage(bgRt, UiTokens.UiSprite("ui_engraving_altar_bg"), Color.white, false, Image.Type.Simple);

                var pityBar = UiTokens.MakeRect("PityBar", stage, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(832f, 92f));
                UiTokens.AddImage(pityBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.08f, 0.06f, 0.92f));
                UiTokens.AddText(UiTokens.MakeRect("Title", pityBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(800f, 40f)),
                    "抽满碎片立即自动升级对应符文，当场永久加攻血技伤！", 26, ArtLib.Hex("FFE98A"), TextAnchor.MiddleCenter, true, true);
                UiTokens.AddText(UiTokens.MakeRect("Pity", pityBar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(800f, 38f)),
                    $"再抽 {pityLeft} 次必出传奇碎片  ·  今日免费 {freeLeft}/2  ·  灵玉 {UiTokens.FormatCompactNum(jade)}", 26, ArtLib.Hex("C8F8FF"), TextAnchor.MiddleCenter, true, true);

                var altarGlow = UiTokens.MakeRect("AltarGlow", stage, new Vector2(0.5f, 0.44f), new Vector2(0.5f, 0.44f), Vector2.zero, new Vector2(280f, 280f));
                UiTokens.AddImage(altarGlow, ArtLib.CircleSoft, new Color(0.32f, 0.88f, 0.95f, 0.36f), false, Image.Type.Simple);
                UiTokens.AddIcon(stage, "AltarCrystal", UiTokens.UiSprite("ic_crystal_5"), new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(196f, 196f));

                // 中段实时修为收益卡（勾选「极速连抽」后同步在原地播报本次自动突破与战力增量！）
                var statStrip = UiTokens.MakeRect("EngStat", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -542f), new Vector2(880f, 128f));
                UiTokens.AddImage(statStrip, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                string statLine = !string.IsNullOrEmpty(_martialFeedbackMsg) && _session.Profile.SkipEngravingAnim
                    ? $"<color=#145C2B>★ {_martialFeedbackMsg}</color>\n累计符文修为 +{totalRuneLv} 级 · 攻+{totalRuneLv * 18} · 血+{totalRuneLv * 105} · 技+{totalRuneLv * 0.9f:0.#}%"
                    : $"已自动突破符文修为：+{totalRuneLv} 级\n攻击 +{totalRuneLv * 18}   ·   气血 +{totalRuneLv * 105}   ·   技能伤害 +{totalRuneLv * 0.9f:0.#}%";
                UiTokens.AddText(statStrip, statLine, 27, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true).lineSpacing = 1.24f;

                // 跳过动画复选框（必须自带透明 raycast=true 触控底图，真实生效：勾选后跳过结算二级弹窗原地极速连抽！）
                var skipRow = UiTokens.MakeRect("SkipRow", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 146f), new Vector2(400f, 62f));
                UiTokens.AddImage(skipRow, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);
                UiTokens.AddIcon(skipRow, "Cb", UiTokens.UiSprite(_session.Profile.SkipEngravingAnim ? "ui_checkbox_on" : "ui_checkbox_off"),
                    new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(44f, 44f));
                var skipTxt = UiTokens.AddText(UiTokens.MakeRect("T", skipRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(78f, 0f), new Vector2(-82f, 46f)),
                    "跳过结算弹窗（极速连抽）", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                skipTxt.rectTransform.pivot = new Vector2(0f, 0.5f);
                skipRow.gameObject.AddComponent<UiPressScale>();
                skipRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    _session.Profile.SkipEngravingAnim = !_session.Profile.SkipEngravingAnim;
                    _session.SaveDirty = true;
                    OpenRuneEngravingModal();
                });

                // 底部双漫画大钮（全部可点，资源不足给出清晰提示）
                bool can1 = freeLeft > 0 || scrolls >= 2 || jade >= 30;
                string lbl1 = freeLeft > 0 ? $"免费刻印 ({freeLeft}/2)" : (scrolls >= 2 ? "单次刻印 (2卷)" : "单次刻印 (30玉)");
                var eng1Btn = UiTokens.MakeComicButton(body, "Eng1", new Vector2(0.5f, 0f), new Vector2(-218f, 22f), new Vector2(414f, 102f),
                    lbl1, can1 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 32, () =>
                    {
                        if (_session.TryEngraveRunes(false, freeLeft > 0, out var drops, out int lvGain, out int pwDelta))
                        {
                            _lastEngravingDrops = drops;
                            _lastEngravingLevelsGained = lvGain;
                            _lastEngravingPowerDelta = pwDelta;
                            string firstNm = drops.Count > 0 ? SkillAndTalentConfig.GetRune(drops[0].Skill, drops[0].RuneIndex).Name : "符文";
                            int firstSh = drops.Count > 0 ? drops[0].Shards : 0;
                            _martialFeedbackMsg = lvGain > 0
                                ? $"【{firstNm}】突破 +{lvGain} 级 · 战力 +{UiTokens.FormatCompactNum(pwDelta)}！"
                                : $"获【{firstNm}】碎片 ×{firstSh} · 集满自动突破涨战";
                            ProceduralSfx.I?.Play("levelup", 0.80f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            if (_session.Profile.SkipEngravingAnim)
                                OpenRuneEngravingModal();
                            else
                                OpenEngravingResultModal(drops, lvGain, pwDelta);
                        }
                        else
                        {
                            _martialFeedbackMsg = "灵玉与残卷不足 · 可明日领免费 2 次或去无尽剑塔获取";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            HideSubModal();
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, true);
                if (freeLeft > 0)
                    UiTokens.MakeRedDot(eng1Btn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 24f, startActive: true);

                bool can10 = scrolls >= 18 || jade >= 260;
                string lbl10 = scrolls >= 18 ? "十连刻印 (18卷)" : "十连刻印 (260玉)";
                UiTokens.MakeComicButton(body, "Eng10", new Vector2(0.5f, 0f), new Vector2(218f, 22f), new Vector2(414f, 102f),
                    lbl10, can10 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 32, () =>
                    {
                        if (_session.TryEngraveRunes(true, false, out var drops, out int lvGain, out int pwDelta))
                        {
                            _lastEngravingDrops = drops;
                            _lastEngravingLevelsGained = lvGain;
                            _lastEngravingPowerDelta = pwDelta;
                            _martialFeedbackMsg = lvGain > 0
                                ? $"十连自动突破 +{lvGain} 级 · 战力暴涨 +{UiTokens.FormatCompactNum(pwDelta)}！"
                                : "十连符文碎片已全部入库！";
                            ProceduralSfx.I?.Play("levelup", 0.92f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            if (_session.Profile.SkipEngravingAnim)
                                OpenRuneEngravingModal();
                            else
                                OpenEngravingResultModal(drops, lvGain, pwDelta);
                        }
                        else
                        {
                            _martialFeedbackMsg = "十连刻印需 18 残卷或 260 灵玉 · 先领每日免费刻印吧";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            HideSubModal();
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, true);
            });
        }

        void OpenEngravingResultModal(List<EngravingDrop> drops, int totalLevelsGained = 0, int powerDelta = 0)
        {
            if (drops == null || drops.Count == 0) return;
            ShowSubModal("刻印天成 · 自动突破结算", 956f, drops.Count > 1 ? 1040f : 650f, body =>
            {
                // 顶部直白战力暴涨喜报（彻底告别「抽完修为+0」懵逼感！）
                var sumBar = UiTokens.MakeRect("EngResultSum", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(880f, 68f));
                UiTokens.AddImage(sumBar, UiTokens.UiSprite("ui_res_ribbon"),
                    totalLevelsGained > 0 ? new Color(0.11f, 0.30f, 0.17f, 0.95f) : new Color(0.18f, 0.13f, 0.08f, 0.94f));
                string sumText = totalLevelsGained > 0
                    ? $"★ 自动突破 +{totalLevelsGained} 级符文 · 战力实涨 +{UiTokens.FormatCompactNum(powerDelta)}！（已永久生效）"
                    : "★ 符文碎片已入库 · 集满升级门槛将立即自动突破涨战力！";
                UiTokens.AddText(sumBar, sumText, 26,
                    totalLevelsGained > 0 ? ArtLib.Hex("B8FFD0") : ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

                int cols = drops.Count == 1 ? 1 : 4;
                float cellW = 208f, cellH = 224f, gapX = 14f, gapY = 14f;
                for (int i = 0; i < drops.Count; i++)
                {
                    var d = drops[i];
                    var rDef = SkillAndTalentConfig.GetRune(d.Skill, d.RuneIndex);
                    int rIdx = Mathf.Clamp((int)d.DropRarity, 0, UiTokens.RaritySlotColors.Length - 1);
                    int col = i % cols;
                    int row = i / cols;
                    float totalRowW = Math.Min(cols, drops.Count - row * cols) * cellW + (Math.Min(cols, drops.Count - row * cols) - 1) * gapX;
                    float x = -totalRowW * 0.5f + cellW * 0.5f + col * (cellW + gapX);
                    float y = -88f - row * (cellH + gapY);

                    var card = UiTokens.MakeRect($"Drop_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(cellW, cellH));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), d.LevelsGained > 0 ? ArtLib.Hex("FFF4CF") : Color.white);

                    var box = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(96f, 96f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rIdx]);
                    UiTokens.AddIcon(box, "Cr", UiTokens.UiSprite($"ic_crystal_{Mathf.Clamp(rIdx, 1, 5)}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                    if (d.LevelsGained > 0)
                    {
                        var upBadge = UiTokens.MakeColoredPill(card, "LvUpTag", new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(126f, 36f),
                            ArtLib.Hex("1D8E46"), $"↑Lv.{d.NewRuneLevel}", 26);
                        upBadge.pivot = new Vector2(1f, 1f);
                    }
                    else if (d.IsRecommended)
                    {
                        var rec = UiTokens.MakeRect("Rec", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(100f, 38f));
                        UiTokens.AddImage(rec, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
                        UiTokens.AddText(rec, "传奇", 26, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);
                    }

                    UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(198f, 40f)),
                        rDef.Name, 28, UiTokens.RarityTextOnPaper[rIdx], TextAnchor.MiddleCenter, false, true);
                    string amtStr = d.LevelsGained > 0 ? $"碎片×{d.Shards} 突破" : $"碎片 ×{d.Shards}";
                    UiTokens.AddText(UiTokens.MakeRect("Amt", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(198f, 42f)),
                        amtStr, 26, d.LevelsGained > 0 ? ArtLib.Hex("145C2B") : UiTokens.TextSub, TextAnchor.MiddleCenter, false, d.LevelsGained > 0);
                }

                UiTokens.MakeComicButton(body, "AgainBtn", new Vector2(0.5f, 0f), new Vector2(-218f, 18f), new Vector2(404f, 90f),
                    "返回神坛再抽", UiBtnStyle.Jade, 30, OpenRuneEngravingModal, true);

                UiTokens.MakeComicButton(body, "OkBtn", new Vector2(0.5f, 0f), new Vector2(218f, 18f), new Vector2(404f, 90f),
                    "收 入 囊 中", UiBtnStyle.Gold, 32, HideSubModal, true);
            });
        }

        // ==================== 页签 2：经脉赐福（按流派推荐一键加点 + 手动选点实时预览战力增量！） ====================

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
            int activeSpec = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
            string specName = SkillAndTalentConfig.SpecNames[activeSpec];

            var hdr = UiTokens.MakeRect("BlessHdr", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(1004f, 108f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_parchment_panel"), Color.white);
            var hTxt = UiTokens.MakeRect("Txt", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(720f, 88f));
            hTxt.pivot = new Vector2(0f, 0.5f);
            string subLine = !string.IsNullOrEmpty(_martialFeedbackMsg)
                ? $"<color=#145C2B>★ {_martialFeedbackMsg}</color>"
                : "<color=#624A32>升级 +3 · 渡劫 +5 · 0 消耗随时重置</color>";
            UiTokens.AddText(hTxt, $"经脉赐福 · 剩余 {remain} 点\n<size=26>{subLine}</size>",
                29, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            bool canReset = _session.GetSpentBlessingPoints() > 0 || pendingSum > 0;
            UiTokens.MakeComicButton(hdr, "ResetBtn", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(212f, 80f),
                "免费重置", canReset ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 30, () =>
                {
                    if (!canReset)
                    {
                        _martialFeedbackMsg = "尚未分配任何赐福点，无需重置";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                        return;
                    }
                    ClearPendingBless();
                    _session.TryResetBlessingPoints();
                    _martialFeedbackMsg = "已免费返还全部经脉赐福点！";
                    ProceduralSfx.I?.Play("click", 0.6f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                }, true);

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

                UiTokens.AddText(UiTokens.MakeRect("Val", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-204f, 0f), new Vector2(92f, 58f)),
                    $"{cur + add}", 30, add > 0 ? ArtLib.Hex("1D7E38") : UiTokens.TextDark, TextAnchor.MiddleCenter, false, true, true);

                UiTokens.MakeComicButton(row, "Plus5", new Vector2(1f, 0.5f), new Vector2(-114f, 0f), new Vector2(80f, 76f),
                    "+5", remain > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                    {
                        if (remain <= 0)
                        {
                            _martialFeedbackMsg = "剩余点数为 0 · 主角升级(+3)或境界渡劫(+5)获取";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                            return;
                        }
                        _pendingBless[idx] += Math.Min(5, remain);
                        ProceduralSfx.I?.Play("click", 0.5f);
                        RebuildContent(DrawerKind.Martial);
                    }, true);

                UiTokens.MakeComicButton(row, "Plus", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(80f, 76f),
                    "+", remain > 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 34, () =>
                    {
                        if (remain <= 0)
                        {
                            _martialFeedbackMsg = "剩余点数为 0 · 主角升级(+3)或境界渡劫(+5)获取";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                            return;
                        }
                        _pendingBless[idx]++;
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                    }, true);
            }

            // 底部双大钮：左「按当前流派一键推荐加点」+ 右「确认加点（含实时战力+X预览！）」
            var autoBlessBtn = UiTokens.MakeComicButton(_fullBody, "AutoBless", new Vector2(0.5f, 0f), new Vector2(-232f, 10f), new Vector2(442f, 96f),
                remain > 0 ? $"一键【{specName}】加点 (+{remain})" : "已全部分配", remain > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                {
                    if (remain <= 0)
                    {
                        _martialFeedbackMsg = "暂无可用赐福点 · 主角升级(+3)或境界渡劫(+5)即可获得";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                        return;
                    }
                    int left = remain;
                    int[] prio = GameSession.GetBlessingPriorityForSpec(activeSpec);
                    for (int k = 0; left > 0; k = (k + 1) % prio.Length)
                    {
                        _pendingBless[prio[k]]++;
                        left--;
                    }
                    int pBefore = _session.Battle.Stats.TotalPower;
                    int totalApply = SumPendingBless();
                    if (_session.TryApplyBlessingAllocation(_pendingBless))
                    {
                        ClearPendingBless();
                        int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                        _martialFeedbackMsg = $"已按【{specName}】分配 +{totalApply} 点 · 战力 +{UiTokens.FormatCompactNum(pGain)}！";
                        ProceduralSfx.I?.Play("levelup", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                }, true);
            if (remain >= 3)
                UiTokens.MakeRedDot(autoBlessBtn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 24f, startActive: true);

            int previewPwDelta = pendingSum > 0 ? _session.PreviewBlessingAllocationPowerDelta(_pendingBless) : 0;
            string confirmLbl = pendingSum > 0
                ? (previewPwDelta > 0 ? $"确认 (+{pendingSum} · 战+{UiTokens.FormatCompactNum(previewPwDelta)})" : $"确认加点 (+{pendingSum})")
                : "点上方 + 选点确认";
            var confirmBlessBtn = UiTokens.MakeComicButton(_fullBody, "ConfirmBless", new Vector2(0.5f, 0f), new Vector2(232f, 10f), new Vector2(442f, 96f),
                confirmLbl, pendingSum > 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 28, () =>
                {
                    if (pendingSum <= 0)
                    {
                        _martialFeedbackMsg = remain > 0
                            ? "请先点上方【+ / +5】选属性，或直接点左侧【一键加点】"
                            : "暂无可用赐福点 · 主角升级(+3)或境界渡劫(+5)即可获得";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                        return;
                    }
                    int pBefore = _session.Battle.Stats.TotalPower;
                    int applied = pendingSum;
                    if (_session.TryApplyBlessingAllocation(_pendingBless))
                    {
                        ClearPendingBless();
                        int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                        _martialFeedbackMsg = $"经脉赐福 +{applied} 点生效 · 战力 +{UiTokens.FormatCompactNum(pGain)}！";
                        ProceduralSfx.I?.Play("levelup", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                }, true);
            if (pendingSum > 0)
                UiTokens.MakeRedDot(confirmBlessBtn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 24f, startActive: true);
        }

        // ==================== 页签 3：12 槽位无损强化（保留清爽体验 + 补齐缺资源点击引导） ====================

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

            _session.GetOneKeyEnhancePreview(5, out int okSteps, out int okGold, out _);
            var hdrRow = UiTokens.MakeRect("EnhTopBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1004f, 116f));
            UiTokens.AddImage(hdrRow, UiTokens.UiSprite("ui_parchment_panel"), anyCanEnh ? ArtLib.Hex("FFF6DC") : Color.white, true);

            var titleRt = UiTokens.MakeRect("EnhTitle", hdrRow, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -12f), new Vector2(648f, 44f));
            titleRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(titleRt, $"槽位强化 · 共鸣 {minLv}/{nextRes}（换装继承）", 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            var hintRt = UiTokens.MakeRect("EnhHint", hdrRow, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 12f), new Vector2(648f, 42f));
            hintRt.pivot = new Vector2(0f, 0f);
            string recLine = !string.IsNullOrEmpty(_martialFeedbackMsg)
                ? $"★ {_martialFeedbackMsg}"
                : (recSlot >= 0
                    ? $"优先【{SimBalance.SlotNames[recSlot]}】 · 一键 +{Math.Max(1, okSteps)} 级（{okGold} 铜）"
                    : "铜钱或精铁不足 · 斩妖、红晶矿洞与妖王悬赏获取");
            UiTokens.AddText(hintRt, recLine, 26,
                !string.IsNullOrEmpty(_martialFeedbackMsg) ? ArtLib.Hex("9E2E14") : (recSlot >= 0 ? ArtLib.Hex("145C2B") : UiTokens.TextSub),
                TextAnchor.MiddleLeft, false, true);

            var oneKeyEnh = UiTokens.MakeComicButton(hdrRow, "OneKeyEnhance", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(310f, 88f),
                anyCanEnh ? $"一键强化 (+{Math.Max(1, okSteps)})" : "资源不足", anyCanEnh ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                {
                    int pBefore = _session.Battle.Stats.TotalPower;
                    int done = _session.TryOneKeyEnhanceSlots(5);
                    if (done > 0)
                    {
                        int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                        _martialFeedbackMsg = $"一键强化 +{done} 级 · 战力 +{UiTokens.FormatCompactNum(pGain)}！";
                        ProceduralSfx.I?.Play("levelup", 0.80f);
                        ShadowForge.Platform.Haptics.Medium();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                    else
                    {
                        _martialFeedbackMsg = "铜钱或强化精铁不足 · 去【红晶矿洞/妖王悬赏】获取";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                    }
                }, true);
            if (anyCanEnh)
                UiTokens.MakeRedDot(oneKeyEnh.GetComponent<RectTransform>(), new Vector2(-8f, -8f), 26f, startActive: true);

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
                        if (!can)
                        {
                            _martialFeedbackMsg = stones < sCost
                                ? $"精铁不足（需 {sCost} 铁，当前 {stones}）· 去【妖王悬赏】获取"
                                : $"铜钱不足（需 {gCost} 铜，当前 {gold}）· 挂机或【红晶矿洞】获取";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                            return;
                        }
                        if (_session.TryEnhanceSlot(slot))
                        {
                            _martialFeedbackMsg = "";
                            ProceduralSfx.I?.PlayCombo("upgrade", 0.76f);
                            ShadowForge.Platform.Haptics.Light();
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, true);
            }
        }
    }
}
