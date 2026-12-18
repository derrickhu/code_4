using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 武学殿 · 业界顶级清爽视觉 3 页签（零卡片按钮噪音、零奇怪试招钮、点图标立看效果与获取途径、主线自然引导）：
    /// - 页签 0【神技装配】：顶 5 槽出战条 + 中 4 列纯净大图标网格（卡片零按钮）+ 底选中神技详情操作卡（效果/获取/装配/升级/符文）；
    /// - 页签 1【流派心法】：清爽流派卡 + 经脉/属性/方案三章 + 纯被动星图；
    /// - 页签 2【藏经阁】：画廊式双神话绝学展台（直接展示威能效果，轻触看详情）+ 极简保底条 + 单抽/十连大钮；
    /// - 独立全屏【神兵锻造 · 全身强化】（DrawerKind.SlotEnhance）：归位主界面装备区。
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        bool[] ComputeMartialTabRedDots()
        {
            return _session != null ? _session.GetMartialTabRedDots() : new bool[5];
        }

        bool[] ComputeMartial3TabRedDots()
        {
            bool[] d = ComputeMartialTabRedDots();
            return new[] { d[1], d[0] || d[3], d[2] };
        }

        void BuildMartialTemple()
        {
            int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            int jade = _session.GetCurrency(CurrencyType.Jade);

            _martialTab = Mathf.Clamp(_martialTab, 0, 2);
            if (_viewingSpecIndex < 0 || _viewingSpecIndex > 2)
                _viewingSpecIndex = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
            _selectedSkillSlotIdx = Mathf.Clamp(_selectedSkillSlotIdx, 0, 4);

            string[] tabTitles = { "神技装配", "流派心法", "藏经阁" };
            bool[] tabDots = ComputeMartial3TabRedDots();
            string resTxt = _martialTab == 2
                ? $"残卷 {UiTokens.FormatCompactNum(scrolls)}  |  灵玉 {UiTokens.FormatCompactNum(jade)}  |  免费 {_session.Profile.DailyFreeEngravingLeft}/2"
                : $"已习得 {_session.GetOwnedHeroSkillCount()}/{SkillAndTalentConfig.TotalHeroSkills}  |  残卷 {UiTokens.FormatCompactNum(scrolls)}";
            SetFullHeader($"武学殿 · {tabTitles[_martialTab]}", _martialTab == 2 ? "ic_jade" : "ic_scroll", resTxt, "ui_talent_bg", true);

            BuildBottomHexTabs(tabTitles, _martialTab, idx =>
            {
                _martialTab = idx;
                _martialFeedbackMsg = "";
                if (idx == 0) _session.MarkRuneTabVisited();
                if (idx == 1) _viewingSpecIndex = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
                ClearPendingBless();
                RebuildContent(DrawerKind.Martial);
            }, tabDots);

            switch (_martialTab)
            {
                case 0: BuildMartialHeroSkillsTab(scrolls); break;
                case 1: BuildVisualTalentTree(scrolls); break;
                default: BuildMartialTomePavilionTab(scrolls, jade); break;
            }
        }

        void BuildSlotEnhanceHall()
        {
            int gold = _session.GetCurrency(CurrencyType.Gold);
            int stones = _session.GetCurrency(CurrencyType.EnhanceStone);
            string resTxt = $"铜钱 {UiTokens.FormatCompactNum(gold)}  |  精铁 {UiTokens.FormatCompactNum(stones)}  |  换装继承";
            SetFullHeader("神兵锻造 · 全身强化", "ic_enhance_iron", resTxt, "ui_talent_bg", false);
            BuildMartialEnhanceTab(gold, stones, DrawerKind.SlotEnhance);
        }

        // ==================== 页签 0：神技装配（顶5槽 + 中4列纯净图标网格零按钮 + 底选中神技效果/获取/操作卡） ====================

        static string FormatStars(int star)
        {
            int s = Mathf.Clamp(star, 0, 5);
            return s <= 0 ? "" : $"{s}★";
        }

        static Color RarityBadgeColor(Rarity r) => r switch
        {
            Rarity.Rare => ArtLib.Hex("236EA8"),
            Rarity.Epic => ArtLib.Hex("7C34B8"),
            Rarity.Legendary => ArtLib.Hex("C86812"),
            Rarity.Mythic => ArtLib.Hex("B82028"),
            _ => ArtLib.Hex("5C5248")
        };

        static string FormatSkillAcquireLine(HeroSkillBookDef def)
        {
            if (def.MilestoneStage > 0)
                return $"获取：通关第 {def.MilestoneStage} 关赠送 · 或藏经阁参悟";
            return "获取：藏经阁参悟（10抽保底史诗 · 30抽保底传说/神话）";
        }

        void BuildMartialHeroSkillsTab(int scrolls)
        {
            int activeSpec = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
            string activeSpecName = SkillAndTalentConfig.SpecNames[activeSpec];
            _session.SyncOwnedHeroSkillMilestones(false);
            _selectedHeroSkillId = Mathf.Clamp(_selectedHeroSkillId, 0, SkillAndTalentConfig.TotalHeroSkills - 1);

            // 1. 顶部清爽 5 槽出战条（1016 × 206）
            var loadCard = UiTokens.MakeRect("Active5SlotsCard", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1016f, 206f));
            UiTokens.AddImage(loadCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white);

            var hdrTxt = UiTokens.MakeRect("LoadHdr", loadCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -8f), new Vector2(-240f, 46f));
            hdrTxt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(hdrTxt, $"出战神技 · 选中槽{_selectedSkillSlotIdx + 1}", 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            UiTokens.MakeComicButton(loadCard, "OneKeyBestSkills", new Vector2(1f, 1f), new Vector2(-14f, -6f), new Vector2(198f, 56f),
                "一键配齐", UiBtnStyle.Gold, 26, () =>
                {
                    int changed = _session.ApplyBestBuildForSpec(activeSpec, out int skChg, out int rChg);
                    _selectedHeroSkillId = _session.GetEquippedSkillBookId(_selectedSkillSlotIdx);
                    _martialFeedbackMsg = changed > 0
                        ? $"已配齐【{activeSpecName}】神技({skChg})与符文({rChg})"
                        : $"当前已是【{activeSpecName}】最佳搭配";
                    ProceduralSfx.I?.Play("equip", 0.78f);
                    ShadowForge.Platform.Haptics.Light();
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                }, true);

            for (int s = 0; s < 5; s++)
            {
                int slotIdx = s;
                bool unlocked = _session.IsSkillUnlocked((SkillId)slotIdx);
                int bookId = _session.GetEquippedSkillBookId(slotIdx);
                var def = SkillAndTalentConfig.GetHeroSkill(bookId);
                bool sel = slotIdx == _selectedSkillSlotIdx;
                int rarIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);

                float cx = -396f + s * 198f;
                var cell = UiTokens.MakeRect($"EquipSlot_{s}", loadCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(cx, 10f), new Vector2(186f, 134f));
                UiTokens.AddImage(cell, UiTokens.UiSprite("ui_parchment_card"),
                    sel ? ArtLib.Hex("FFE699") : (unlocked ? Color.white : ArtLib.Hex("DDD4C4")), true);

                if (sel)
                {
                    var rim = UiTokens.MakeStretch("SelRim", cell, 0f, 0f, 0f, 0f);
                    UiTokens.AddImage(rim, UiTokens.UiSprite("ui_slot_frame"), ArtLib.Hex("D88412"), false);
                }

                var icBox = UiTokens.MakeRect("IcBox", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(76f, 76f));
                UiTokens.AddImage(UiTokens.MakeStretch("RarBg", icBox), ArtLib.CircleSoft, UiTokens.RaritySlotColors[rarIdx], false, Image.Type.Simple);
                var sp = ArtLib.Load(def.IconKey);
                if (sp != null)
                {
                    var img = UiTokens.AddIcon(icBox, "Sp", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(72f, 72f),
                        unlocked ? Color.white : new Color(0.52f, 0.48f, 0.44f, 0.85f));
                    img.preserveAspect = true;
                }

                var idxPill = UiTokens.MakeColoredPill(cell, "Idx", new Vector2(0f, 1f), new Vector2(4f, -4f), new Vector2(62f, 32f),
                    sel ? ArtLib.Hex("C85812") : ArtLib.Hex("4D3B28"), $"槽{s + 1}", 26);
                idxPill.pivot = new Vector2(0f, 1f);

                string botTxt;
                Color botCol;
                if (!unlocked)
                {
                    GameSession.GetSkillUnlockRequirement((SkillId)slotIdx, out _, out _, out string lockTag);
                    botTxt = $"{lockTag}解锁";
                    botCol = ArtLib.Hex("8A2C1E");
                }
                else
                {
                    botTxt = def.Name;
                    botCol = UiTokens.RarityTextOnPaper[rarIdx];
                }
                var nmRt = UiTokens.MakeRect("Nm", cell, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(178f, 42f));
                UiTokens.AddText(nmRt, botTxt, 26, botCol, TextAnchor.MiddleCenter, false, true);

                cell.gameObject.AddComponent<UiPressScale>();
                cell.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (!unlocked)
                    {
                        GameSession.GetSkillUnlockRequirement((SkillId)slotIdx, out int reqLv, out int reqSt, out _);
                        _martialFeedbackMsg = reqSt > 0 ? $"槽{slotIdx + 1}：{reqLv}级或通{reqSt}关解锁" : $"槽{slotIdx + 1}：{reqLv}级解锁";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                        return;
                    }
                    _selectedSkillSlotIdx = slotIdx;
                    _selectedHeroSkillId = bookId;
                    _martialFeedbackMsg = "";
                    ProceduralSfx.I?.Play("click", 0.48f);
                    RebuildContent(DrawerKind.Martial);
                });
            }

            // 2. 仅在有交互回执或当前主线正好引导神技时显示单行轻量提示，默认留白清爽！
            var curQuest = _session.CurrentQuest;
            bool questGuidesSkill = curQuest != null && curQuest.GoalType == QuestGoalType.UseHeroSkill && !_session.CanClaimCurrentQuest();
            string tipText = !string.IsNullOrEmpty(_martialFeedbackMsg)
                ? $"★ {_martialFeedbackMsg}"
                : (questGuidesSkill ? "主线指引：点下方任意神技，再点【升级】或【装入槽位】即可完成" : "");
            bool hasTip = !string.IsNullOrEmpty(tipText);
            if (hasTip)
            {
                var tipBar = UiTokens.MakeRect("HeroSkillRuleBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -218f), new Vector2(1016f, 50f));
                UiTokens.AddImage(tipBar, UiTokens.UiSprite("ui_res_ribbon"),
                    questGuidesSkill && string.IsNullOrEmpty(_martialFeedbackMsg)
                        ? new Color(0.11f, 0.30f, 0.17f, 0.94f)
                        : new Color(0.28f, 0.14f, 0.06f, 0.94f));
                UiTokens.AddText(UiTokens.MakeStretch("T", tipBar, 14f, 2f, 14f, 2f), tipText, 26,
                    ArtLib.Hex("FFE680"), TextAnchor.MiddleCenter, true, true);
            }

            // 3. 中部 4 列纯净神技图标网格（卡片零按钮、零废话！15 招一眼全览，点击即在底部看效果与获取途径）
            float scrollTop = hasTip ? 274f : 218f;
            var scrollRt = UiTokens.MakeStretch("HeroSkillScroll", _fullBody, 10f, 304f, 10f, scrollTop);
            UiTokens.AddImage(scrollRt, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0.01f), true);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 38f;

            var viewport = UiTokens.MakeStretch("Viewport", scrollRt);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport;

            var ordered = new List<int>(SkillAndTalentConfig.TotalHeroSkills);
            for (int i = 0; i < SkillAndTalentConfig.TotalHeroSkills; i++) ordered.Add(i);
            ordered.Sort((a, b) =>
            {
                bool oa = _session.IsHeroSkillOwned(a);
                bool ob = _session.IsHeroSkillOwned(b);
                int sa = _session.FindEquippedSlotOfSkill(a);
                int sb = _session.FindEquippedSlotOfSkill(b);
                int groupA = sa >= 0 ? 0 : (oa ? 1 : 2);
                int groupB = sb >= 0 ? 0 : (ob ? 1 : 2);
                if (groupA != groupB) return groupA.CompareTo(groupB);
                if (groupA == 0) return sa.CompareTo(sb);
                int rarCmp = SkillAndTalentConfig.GetHeroSkill(b).Rarity.CompareTo(SkillAndTalentConfig.GetHeroSkill(a).Rarity);
                return rarCmp != 0 ? rarCmp : a.CompareTo(b);
            });

            const int cols = 4;
            const float cardW = 242f;
            const float cardH = 212f;
            const float gapX = 12f;
            const float gapY = 12f;
            int rows = (ordered.Count + cols - 1) / cols;
            float contentH = rows * (cardH + gapY) + 12f;
            var content = UiTokens.MakeRect("Content", viewport, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1012f, contentH));
            content.pivot = new Vector2(0.5f, 1f);
            scroll.content = content;

            for (int idx = 0; idx < ordered.Count; idx++)
            {
                int bookId = ordered[idx];
                var def = SkillAndTalentConfig.GetHeroSkill(bookId);
                bool owned = _session.IsHeroSkillOwned(bookId);
                int star = _session.GetHeroSkillStar(bookId);
                int lv = _session.GetHeroSkillLevel(bookId);
                int eqSlot = _session.FindEquippedSlotOfSkill(bookId);
                int rarIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                bool isSel = bookId == _selectedHeroSkillId;

                int col = idx % cols;
                int row = idx / cols;
                float x = (-1.5f + col) * (cardW + gapX);
                float y = -4f - row * (cardH + gapY);

                var card = UiTokens.MakeRect($"HeroSkillCard_{bookId}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(cardW, cardH));
                Color cardBg = isSel ? ArtLib.Hex("FFF2C4") : (eqSlot >= 0 ? ArtLib.Hex("FFF9E6") : (owned ? Color.white : ArtLib.Hex("E6DED0")));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), cardBg, true);
                if (isSel)
                {
                    var selRim = UiTokens.MakeStretch("SelRim", card, 0f, 0f, 0f, 0f);
                    UiTokens.AddImage(selRim, UiTokens.UiSprite("ui_slot_frame"), ArtLib.Hex("D88412"), false);
                }

                card.gameObject.AddComponent<UiPressScale>();
                card.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedHeroSkillId = bookId;
                    _martialFeedbackMsg = "";
                    ProceduralSfx.I?.Play("click", 0.48f);
                    RebuildContent(DrawerKind.Martial);
                });

                // 左上状态小章（槽1 / 2★ / 未得）
                if (eqSlot >= 0)
                {
                    var p = UiTokens.MakeColoredPill(card, "EqPill", new Vector2(0f, 1f), new Vector2(6f, -6f), new Vector2(66f, 34f),
                        ArtLib.Hex("1E8640"), $"槽{eqSlot + 1}", 26);
                    p.pivot = new Vector2(0f, 1f);
                }
                else if (owned)
                {
                    var p = UiTokens.MakeColoredPill(card, "StarPill", new Vector2(0f, 1f), new Vector2(6f, -6f), new Vector2(66f, 34f),
                        ArtLib.Hex("9E5E10"), FormatStars(star), 26);
                    p.pivot = new Vector2(0f, 1f);
                }
                else
                {
                    var p = UiTokens.MakeColoredPill(card, "LockPill", new Vector2(0f, 1f), new Vector2(6f, -6f), new Vector2(74f, 34f),
                        ArtLib.Hex("5E5448"), "未得", 26);
                    p.pivot = new Vector2(0f, 1f);
                }

                // 右上品阶/等级小标
                var rPill = UiTokens.MakeColoredPill(card, "RarPill", new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(owned ? 82f : 74f, 34f),
                    RarityBadgeColor(def.Rarity), owned ? $"Lv.{lv}" : SimBalance.RarityNames[rarIdx], 26);
                rPill.pivot = new Vector2(1f, 1f);

                // 中央大圆章图标（108×108，纯净视觉焦点！）
                var icWrap = UiTokens.MakeRect("IconWrap", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(108f, 108f));
                UiTokens.AddImage(UiTokens.MakeStretch("RarGlow", icWrap), ArtLib.CircleSoft, UiTokens.RaritySlotColors[rarIdx], false, Image.Type.Simple);
                var sp = ArtLib.Load(def.IconKey);
                if (sp != null)
                {
                    var img = UiTokens.AddIcon(icWrap, "Icon", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(102f, 102f),
                        owned ? Color.white : new Color(0.68f, 0.64f, 0.60f, 0.90f));
                    img.preserveAspect = true;
                }

                // 底部单行神技名称（无按钮无副行，极度清爽！）
                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(232f, 42f)),
                    def.Name, 26, UiTokens.RarityTextOnPaper[rarIdx], TextAnchor.MiddleCenter, false, true);
            }

            // 4. 底部选中神技详情与操作卡（点任意图标即看：技能效果 + 获取途径 + 装配/升级/切换符文）
            var selDef = SkillAndTalentConfig.GetHeroSkill(_selectedHeroSkillId);
            bool selOwned = _session.IsHeroSkillOwned(_selectedHeroSkillId);
            int selStar = _session.GetHeroSkillStar(_selectedHeroSkillId);
            int selLv = _session.GetHeroSkillLevel(_selectedHeroSkillId);
            int selRuneIdx = _session.GetHeroSkillRuneIndex(_selectedHeroSkillId);
            var selRuneDef = SkillAndTalentConfig.GetHeroSkillRune(_selectedHeroSkillId, selRuneIdx);
            int selEqSlot = _session.FindEquippedSlotOfSkill(_selectedHeroSkillId);
            int selRarIdx = Mathf.Clamp((int)selDef.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
            int selSkCost = _session.GetHeroSkillUpgradeScrollCost(_selectedHeroSkillId);
            SkillAndTalentConfig.CalcHeroSkillCodexBonus(_selectedHeroSkillId, Math.Max(1, selStar), out int selCAtk, out int selCHp, out _);

            var insp = UiTokens.MakeRect("SelectedSkillInspector", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(1016f, 288f));
            UiTokens.AddImage(insp, UiTokens.UiSprite("ui_parchment_panel"), Color.white);

            // 左：大圆章 + 品阶标
            var sock = UiTokens.MakeRect("SelSock", insp, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(118f, 118f));
            sock.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", sock), ArtLib.CircleSoft, UiTokens.RaritySlotColors[selRarIdx], false, Image.Type.Simple);
            var selSp = ArtLib.Load(selDef.IconKey);
            if (selSp != null)
                UiTokens.AddIcon(sock, "Ic", selSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(112f, 112f),
                    selOwned ? Color.white : new Color(0.70f, 0.66f, 0.62f, 0.92f)).preserveAspect = true;

            var selRarPill = UiTokens.MakeColoredPill(insp, "SelRar", new Vector2(0f, 1f), new Vector2(18f, -138f), new Vector2(118f, 36f),
                RarityBadgeColor(selDef.Rarity), SimBalance.RarityNames[selRarIdx], 26);
            selRarPill.pivot = new Vector2(0f, 1f);

            // 右上行1：技名/星级 + 冷却与威能
            string headName = selOwned ? $"{selDef.Name} · Lv.{selLv} {FormatStars(selStar)}" : $"{selDef.Name} · 未习得";
            var hNameRt = UiTokens.MakeRect("SelName", insp, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(154f, -12f), new Vector2(440f, 44f));
            hNameRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(hNameRt, headName, 28, UiTokens.RarityTextOnPaper[selRarIdx], TextAnchor.MiddleLeft, false, true);

            float selMultPct = selDef.DamageMult * (1f + (selLv - 1) * 0.14f) * (1f + (Math.Max(1, selStar) - 1) * 0.18f) * 100f;
            var hStatRt = UiTokens.MakeRect("SelStat", insp, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -12f), new Vector2(390f, 44f));
            hStatRt.pivot = new Vector2(1f, 1f);
            UiTokens.AddText(hStatRt, $"冷却 {selDef.Cooldown:0.#}秒 · 威能 {selMultPct:0}%", 26, UiTokens.TextSub, TextAnchor.MiddleRight, false, true);

            // 右中行2：技能效果（直白 1 句看懂！）
            var effRt = UiTokens.MakeRect("SelEffect", insp, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(154f, -64f), new Vector2(-172f, 46f));
            effRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(effRt, $"效果：{selDef.FeelLine}", 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            // 右下行3：获取途径（未得）或 当前符文+图鉴加成（已得）
            string infoLine;
            Color infoCol;
            if (!selOwned)
            {
                infoLine = FormatSkillAcquireLine(selDef);
                infoCol = selDef.MilestoneStage > 0 ? ArtLib.Hex("145C2B") : ArtLib.Hex("8A450A");
            }
            else if (selCAtk > 0)
            {
                infoLine = $"当前符文：{selRuneDef.Name} · 图鉴 攻+{selCAtk} 血+{selCHp}";
                infoCol = ArtLib.Hex("145C2B");
            }
            else
            {
                infoLine = $"当前符文：{selRuneDef.Name}（{selRuneDef.Desc}）";
                infoCol = ArtLib.Hex("145C2B");
            }
            var srcRt = UiTokens.MakeRect("SelSource", insp, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(154f, -116f), new Vector2(-172f, 46f));
            srcRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(srcRt, infoLine, 26, infoCol, TextAnchor.MiddleLeft, false, true);

            // 底部精简操作钮（全屏仅此处 2~3 个按钮，极度清爽！）
            int selBookId = _selectedHeroSkillId;
            if (!selOwned)
            {
                UiTokens.MakeComicButton(insp, "PreviewRuneBtn", new Vector2(0.5f, 0f), new Vector2(-326f, 14f), new Vector2(312f, 76f),
                    "查看符文", UiBtnStyle.Stone, 27, () =>
                    {
                        ProceduralSfx.I?.Play("click", 0.50f);
                        OpenHeroSkillDetailModal(selBookId);
                    }, true);

                UiTokens.MakeComicButton(insp, "GoPavilionBtn", new Vector2(0.5f, 0f), new Vector2(168f, 14f), new Vector2(644f, 76f),
                    "前往藏经阁获取", UiBtnStyle.Crimson, 28, () =>
                    {
                        _martialTab = 2;
                        _martialFeedbackMsg = "";
                        ProceduralSfx.I?.Play("click", 0.55f);
                        RebuildContent(DrawerKind.Martial);
                    }, true);
            }
            else
            {
                bool alreadyInSlot = selEqSlot == _selectedSkillSlotIdx;
                string eqLbl = alreadyInSlot
                    ? $"已在槽{selEqSlot + 1}"
                    : (selEqSlot >= 0 ? $"互换槽{_selectedSkillSlotIdx + 1}" : $"装入槽{_selectedSkillSlotIdx + 1}");
                UiTokens.MakeComicButton(insp, "SelEquipBtn", new Vector2(0.5f, 0f), new Vector2(-326f, 14f), new Vector2(312f, 76f),
                    eqLbl, alreadyInSlot ? UiBtnStyle.Stone : UiBtnStyle.Gold, 27, () =>
                    {
                        if (alreadyInSlot)
                        {
                            _martialFeedbackMsg = $"【{selDef.Name}】已在槽{selEqSlot + 1} · 点顶部其它槽位可调整位置";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                            return;
                        }
                        if (_session.TryEquipHeroSkill(_selectedSkillSlotIdx, selBookId, out string fb))
                        {
                            _martialFeedbackMsg = fb;
                            ProceduralSfx.I?.Play("equip", 0.80f);
                            ShadowForge.Platform.Haptics.Light();
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                        else
                        {
                            _martialFeedbackMsg = fb;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, true);

                bool canUp = selLv < 20 && scrolls >= selSkCost;
                string upLbl = selLv >= 20 ? "已满级" : $"升级({selSkCost}卷)";
                var upBtn = UiTokens.MakeComicButton(insp, "SelUpgradeBtn", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(312f, 76f),
                    upLbl, canUp ? UiBtnStyle.Gold : UiBtnStyle.Stone, 27, () =>
                    {
                        if (selLv >= 20)
                        {
                            _martialFeedbackMsg = "已达满级 Lv.20";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                            return;
                        }
                        int pBefore = _session.Battle.Stats.TotalPower;
                        if (_session.TryUpgradeHeroSkill(selBookId))
                        {
                            int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                            _martialFeedbackMsg = pGain > 0 ? $"【{selDef.Name}】升至 Lv.{selLv + 1} · 战力 +{UiTokens.FormatCompactNum(pGain)}" : $"【{selDef.Name}】升至 Lv.{selLv + 1}";
                            ProceduralSfx.I?.Play("levelup", 0.78f);
                            ShadowForge.Platform.Haptics.Light();
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                        else
                        {
                            _martialFeedbackMsg = $"残卷不足（需 {selSkCost} 卷，当前 {scrolls}）";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, true);
                if (canUp)
                    UiTokens.MakeRedDot(upBtn.GetComponent<RectTransform>(), new Vector2(-8f, -8f), 22f, startActive: true);

                UiTokens.MakeComicButton(insp, "SelRuneBtn", new Vector2(0.5f, 0f), new Vector2(326f, 14f), new Vector2(312f, 76f),
                    "切换符文", UiBtnStyle.Jade, 27, () =>
                    {
                        ProceduralSfx.I?.Play("click", 0.50f);
                        OpenHeroSkillDetailModal(selBookId);
                    }, true);
            }
        }

        // ==================== 点击才开：神技符文弹窗（克制精准、零试招按钮、零 AI 话术！） ====================

        void OpenSkillRuneDetailModal(SkillId skillId) => OpenHeroSkillDetailModal((int)skillId);

        void OpenHeroSkillDetailModal(int bookId)
        {
            bookId = Mathf.Clamp(bookId, 0, SkillAndTalentConfig.TotalHeroSkills - 1);
            var def = SkillAndTalentConfig.GetHeroSkill(bookId);
            bool owned = _session.IsHeroSkillOwned(bookId);
            int star = _session.GetHeroSkillStar(bookId);
            int lv = _session.GetHeroSkillLevel(bookId);
            int curRune = _session.GetHeroSkillRuneIndex(bookId);
            int scrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            int skCost = _session.GetHeroSkillUpgradeScrollCost(bookId);
            int eqSlot = _session.FindEquippedSlotOfSkill(bookId);
            int rarIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
            SkillAndTalentConfig.CalcHeroSkillCodexBonus(bookId, Math.Max(1, star), out int cAtk, out int cHp, out _);

            string titleStr = owned
                ? $"{def.Name} · Lv.{lv} {FormatStars(star)}"
                : $"{def.Name} · {SimBalance.RarityNames[rarIdx]}";

            ShowSubModal(titleStr, 956f, 940f, body =>
            {
                // 顶部信息卡（h = 186，严格 3 行数值、效果与获取途径！）
                var top = UiTokens.MakeRect("TopSk", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(892f, 186f));
                UiTokens.AddImage(top, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                var sock = UiTokens.MakeRect("Sock", top, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(124f, 124f));
                sock.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", sock), ArtLib.CircleSoft, UiTokens.RaritySlotColors[rarIdx], false, Image.Type.Simple);
                var sp = ArtLib.Load(def.IconKey);
                if (sp != null) UiTokens.AddIcon(sock, "Ic", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118f, 118f)).preserveAspect = true;

                var rolePill = UiTokens.MakeColoredPill(top, "RolePill", new Vector2(0f, 1f), new Vector2(162f, -14f), new Vector2(226f, 40f),
                    RarityBadgeColor(def.Rarity), $"{SimBalance.RarityNames[rarIdx]} · {def.RoleTag}", 26);
                rolePill.pivot = new Vector2(0f, 1f);

                float multPct = def.DamageMult * (1f + (lv - 1) * 0.14f) * (1f + (Math.Max(1, star) - 1) * 0.18f) * 100f;
                var cdRt = UiTokens.MakeRect("CdStat", top, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -14f), new Vector2(460f, 40f));
                cdRt.pivot = new Vector2(1f, 1f);
                UiTokens.AddText(cdRt, $"冷却 {def.Cooldown:0.#}秒  ·  威能 {multPct:0}%", 26, UiTokens.TextSub, TextAnchor.MiddleRight, false, true);

                var effectRt = UiTokens.MakeRect("EffectLine", top, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(162f, -64f), new Vector2(-180f, 46f));
                effectRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(effectRt, $"效果：{def.FeelLine}", 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                int skPwDelta = owned ? _session.PreviewHeroSkillUpgradePowerDelta(bookId) : 0;
                string thirdLine;
                if (!owned)
                    thirdLine = FormatSkillAcquireLine(def);
                else if (cAtk > 0)
                    thirdLine = skPwDelta > 0 ? $"图鉴 攻+{cAtk} 血+{cHp}  ·  升级战力 +{skPwDelta:N0}" : $"图鉴永久 攻+{cAtk} 血+{cHp}";
                else
                    thirdLine = skPwDelta > 0 ? $"升级战力 +{skPwDelta:N0}  ·  升星开启图鉴加成" : "已满级 · 藏经阁升星解锁图鉴加成";
                var codexRt = UiTokens.MakeRect("CodexLine", top, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(162f, 14f), new Vector2(-180f, 44f));
                codexRt.pivot = new Vector2(0f, 0f);
                UiTokens.AddText(codexRt, thirdLine, 26, !owned && def.MilestoneStage <= 0 ? ArtLib.Hex("8A450A") : ArtLib.Hex("1D6A30"), TextAnchor.MiddleLeft, false, true);

                // 3 枚流派符文区（每卡仅 1 个切换钮，零试招杂钮！）
                AddSectionHeader(body, -206f, "三枚流派符文（0 耗自由切换）");
                for (int r = 0; r < 3; r++)
                {
                    int rIdx = r;
                    var rDef = SkillAndTalentConfig.GetHeroSkillRune(bookId, r);
                    bool eq = curRune == r;
                    string specTag = SkillAndTalentConfig.SpecNames[Mathf.Clamp(rDef.RecommendedSpec, 0, 2)];

                    var rCard = UiTokens.MakeRect($"RCard_{r}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(-298f + r * 298f, -252f), new Vector2(286f, 404f));
                    UiTokens.AddImage(rCard, UiTokens.UiSprite("ui_parchment_card"), eq ? ArtLib.Hex("FFF1C4") : Color.white);

                    UiTokens.AddIcon(rCard, "Cr", UiTokens.UiSprite($"ic_crystal_{r + 1}"), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(70f, 70f));
                    UiTokens.AddText(UiTokens.MakeRect("Nm", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(268f, 40f)),
                        rDef.Name, 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                    var visPill = UiTokens.MakeColoredPill(rCard, "VisTag", new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(256f, 40f),
                        Color.Lerp(ArtLib.Hex(rDef.TintHex), new Color(0.14f, 0.10f, 0.08f), 0.45f), rDef.VisualTag, 26);
                    visPill.pivot = new Vector2(0.5f, 1f);

                    var dsTxt = UiTokens.AddText(UiTokens.MakeRect("Ds", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(266f, 124f)),
                        $"{rDef.Desc}\n<color=#1D7A36>配【{specTag}】</color>", 26, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                    dsTxt.lineSpacing = 1.15f;

                    UiTokens.MakeComicButton(rCard, "UseBtn", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(248f, 66f),
                        !owned ? "未习得" : (eq ? "使用中" : "切换"),
                        (!owned || eq) ? UiBtnStyle.Stone : UiBtnStyle.Jade, 26, () =>
                        {
                            if (!owned)
                            {
                                _martialFeedbackMsg = FormatSkillAcquireLine(def);
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenHeroSkillDetailModal(bookId);
                                return;
                            }
                            if (eq) return;
                            if (_session.SetHeroSkillRune(bookId, rIdx))
                            {
                                _martialFeedbackMsg = $"已切换【{rDef.Name}】";
                                ProceduralSfx.I?.Play("equip", 0.65f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Martial);
                                OpenHeroSkillDetailModal(bookId);
                            }
                        }, true);
                }

                if (!string.IsNullOrEmpty(_martialFeedbackMsg))
                {
                    var tipRt = UiTokens.MakeRect("DetailFeedback", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(892f, 44f));
                    UiTokens.AddImage(tipRt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.06f, 0.94f));
                    UiTokens.AddText(UiTokens.MakeStretch("T", tipRt, 14f, 2f, 14f, 2f), $"★ {_martialFeedbackMsg}", 26, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
                }

                // 底部精简双主控钮（清爽直观，零试招杂钮！）
                if (!owned)
                {
                    UiTokens.MakeComicButton(body, "ModalGoDrawBtn", new Vector2(0.5f, 0f), new Vector2(-224f, 14f), new Vector2(428f, 84f),
                        "前往藏经阁获取", UiBtnStyle.Crimson, 28, () =>
                        {
                            HideSubModal();
                            _martialTab = 2;
                            RebuildContent(DrawerKind.Martial);
                        }, true);

                    UiTokens.MakeComicButton(body, "ModalCloseBtn", new Vector2(0.5f, 0f), new Vector2(224f, 14f), new Vector2(428f, 84f),
                        "返回", UiBtnStyle.Stone, 28, HideSubModal, true);
                }
                else
                {
                    string eqLbl = eqSlot == _selectedSkillSlotIdx ? $"已在槽{eqSlot + 1}" : $"装入槽{_selectedSkillSlotIdx + 1}";
                    UiTokens.MakeComicButton(body, "ModalEquipBtn", new Vector2(0.5f, 0f), new Vector2(-224f, 14f), new Vector2(428f, 84f),
                        eqLbl, eqSlot == _selectedSkillSlotIdx ? UiBtnStyle.Stone : UiBtnStyle.Gold, 28, () =>
                        {
                            if (_session.TryEquipHeroSkill(_selectedSkillSlotIdx, bookId, out string fb))
                            {
                                _martialFeedbackMsg = fb;
                                ProceduralSfx.I?.Play("equip", 0.80f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Martial);
                                OpenHeroSkillDetailModal(bookId);
                            }
                            else
                            {
                                _martialFeedbackMsg = fb;
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenHeroSkillDetailModal(bookId);
                            }
                        }, true);

                    bool canUp = lv < 20 && scrolls >= skCost;
                    string upLbl = lv >= 20 ? "已满级" : $"升级({skCost}卷)";
                    UiTokens.MakeComicButton(body, "UpSkill", new Vector2(0.5f, 0f), new Vector2(224f, 14f), new Vector2(428f, 84f),
                        upLbl, canUp ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                        {
                            if (lv >= 20)
                            {
                                _martialFeedbackMsg = "已达满级 Lv.20";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenHeroSkillDetailModal(bookId);
                                return;
                            }
                            int pBefore = _session.Battle.Stats.TotalPower;
                            if (_session.TryUpgradeHeroSkill(bookId))
                            {
                                int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                                _martialFeedbackMsg = pGain > 0 ? $"升至 Lv.{lv + 1} · 战力 +{UiTokens.FormatCompactNum(pGain)}" : $"升至 Lv.{lv + 1}";
                                ProceduralSfx.I?.Play("levelup", 0.78f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Martial);
                                OpenHeroSkillDetailModal(bookId);
                            }
                            else
                            {
                                _martialFeedbackMsg = $"残卷不足（需 {skCost} 卷，当前 {scrolls}）";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenHeroSkillDetailModal(bookId);
                            }
                        }, true);
                }
            });
        }

        // ==================== 页签 1：流派心法（顶部严丝合缝 0 重叠 + 纯被动星图 + 经脉弹窗） ====================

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

            // 1. 顶部 3 枚流派页签
            for (int s = 0; s < 3; s++)
            {
                int spec = s;
                bool isViewed = spec == viewSpec;
                bool isActive = spec == activeSpec;
                var tabRt = UiTokens.MakeRect($"SpecBanner_{s}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-252f + s * 252f, -8f), new Vector2(236f, 64f));
                UiTokens.AddImage(tabRt, UiTokens.UiSprite(isViewed ? "ui_btn_gold" : "ui_res_ribbon"),
                    isViewed ? Color.white : new Color(0.30f, 0.23f, 0.17f, 0.96f), true);
                string tabLbl = isViewed && !isActive ? $"{SkillAndTalentConfig.SpecNames[s]}·看" : SkillAndTalentConfig.SpecNames[s];
                UiTokens.AddText(tabRt, tabLbl, 28,
                    isViewed ? UiTokens.TextDark : ArtLib.Hex("FFF3D6"), TextAnchor.MiddleCenter, !isViewed, true);

                if (isActive)
                {
                    var tag = UiTokens.MakeColoredPill(tabRt, "OnTag", new Vector2(0f, 1f), new Vector2(4f, 10f), new Vector2(82f, 34f),
                        ArtLib.Hex("2CA850"), "生效", 26);
                    tag.pivot = new Vector2(0f, 1f);
                }
                tabRt.gameObject.AddComponent<UiPressScale>();
                tabRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _viewingSpecIndex = spec;
                    _selectedTalentLocalIdx = 0;
                    _martialFeedbackMsg = spec == activeSpec ? "" : $"预览【{SkillAndTalentConfig.SpecNames[spec]}】中 · 点左下启用";
                    ProceduralSfx.I?.Play("click", 0.50f);
                    RebuildContent(DrawerKind.Martial);
                });
            }

            // 2. 流派精简信息卡（左：-502..+162）+ 经脉/属性/方案三章（右：+171..+501，严丝合缝 0 重叠！）
            var mechCard = UiTokens.MakeRect("SpecMechCard", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-170f, -80f), new Vector2(664f, 104f));
            Color cardTint = viewSpec == 0 ? new Color(0.28f, 0.14f, 0.08f, 0.94f)
                           : viewSpec == 1 ? new Color(0.08f, 0.22f, 0.27f, 0.94f)
                           : new Color(0.24f, 0.19f, 0.08f, 0.94f);
            UiTokens.AddImage(mechCard, UiTokens.UiSprite("ui_res_ribbon"), cardTint);

            var mechTitleRt = UiTokens.MakeRect("MechTitle", mechCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -8f), new Vector2(448f, 44f));
            mechTitleRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(mechTitleRt, SkillAndTalentConfig.SpecMechanicTitles[viewSpec], 27,
                viewSpec == 1 ? ArtLib.Hex("86F8FF") : ArtLib.Hex("FFE282"), TextAnchor.MiddleLeft, true, true);

            var counterPill = UiTokens.MakeRect("CounterTag", mechCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -8f), new Vector2(174f, 40f));
            counterPill.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(counterPill, UiTokens.UiSprite("ui_bar_frame"),
                viewSpec == 0 ? ArtLib.Hex("9E3219") : (viewSpec == 1 ? ArtLib.Hex("196A7A") : ArtLib.Hex("8A6618")));
            UiTokens.AddText(counterPill, SkillAndTalentConfig.SpecCounterTags[viewSpec], 26, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            var mechDescRt = UiTokens.MakeRect("MechDesc", mechCard, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 8f), new Vector2(-28f, 44f));
            mechDescRt.pivot = new Vector2(0f, 0f);
            UiTokens.AddText(mechDescRt, SkillAndTalentConfig.SpecFeelLines[viewSpec], 26, ArtLib.Hex("FFF6E0"), TextAnchor.MiddleLeft, false, true);

            int freeBless = _session.GetFreeBlessingPoints();
            var blessToolRt = BuildTalentTopToolBtn("MeridianBlessBtn", 224f, -80f, "ic_stat_0", "经脉", OpenMeridianBlessingModal);
            if (freeBless >= 3)
                UiTokens.MakeRedDot(blessToolRt, new Vector2(-4f, -4f), 20f, startActive: true);
            BuildTalentTopToolBtn("TotalStatsBtn", 336f, -80f, "ui_round_stats_btn", "属性", OpenTotalStatsModal);
            BuildTalentTopToolBtn("PresetBtn", 448f, -80f, "ui_round_preset_btn", "方案", OpenBuildPresetModal);

            // 2.5 单行精简规则条 + 右侧一键配技（56px 合规触控热区！）
            bool hasFb = !string.IsNullOrEmpty(_martialFeedbackMsg);
            var ruleBar = UiTokens.MakeRect("TalentRuleBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(1004f, 64f));
            UiTokens.AddImage(ruleBar, UiTokens.UiSprite("ui_res_ribbon"),
                hasFb ? new Color(0.32f, 0.16f, 0.06f, 0.94f)
                      : (viewingActive ? new Color(0.11f, 0.09f, 0.06f, 0.90f) : new Color(0.14f, 0.24f, 0.30f, 0.94f)));
            string ruleText = hasFb
                ? $"★ {_martialFeedbackMsg}"
                : (viewingActive ? "主修 100% 生效 · 另两系 20% 常驻" : $"预览【{SkillAndTalentConfig.SpecNames[viewSpec]}】· 点左下启用");
            var ruleTxtRt = UiTokens.MakeRect("T", ruleBar, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(16f, 0f), new Vector2(-224f, 48f));
            ruleTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(ruleTxtRt, ruleText, 26,
                hasFb ? ArtLib.Hex("FFE680") : (viewingActive ? ArtLib.Hex("EFE5CE") : ArtLib.Hex("B8F5FF")),
                TextAnchor.MiddleLeft, true, true);

            UiTokens.MakeComicButton(ruleBar, "ApplyBestBuildBtn", new Vector2(1f, 0.5f), new Vector2(-6f, 0f), new Vector2(194f, 56f),
                "一键配技", UiBtnStyle.Jade, 26, () =>
                {
                    if (_session.Profile.ActiveSpecIndex != viewSpec)
                        _session.SwitchActiveSpec(viewSpec);
                    _session.ApplyBestBuildForSpec(viewSpec, out int sc, out int rc);
                    _martialFeedbackMsg = $"已启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】并配齐神技({sc})与符文({rc})";
                    ProceduralSfx.I?.Play("levelup", 0.80f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                }, true);

            // 3. 12 节点纯被动心法星图
            var graphRoot = UiTokens.MakeStretch("TalentGraph", _fullBody, 16f, 244f, 16f, 258f);
            UiTokens.AddImage(UiTokens.MakeStretch("StageShade", graphRoot), UiTokens.UiSprite("ui_res_ribbon"), new Color(0.08f, 0.06f, 0.04f, 0.42f));

            Vector2[] pos =
            {
                new Vector2(-264f,  364f),
                new Vector2( 264f,  364f),
                new Vector2(-184f,  186f),
                new Vector2(   0f,  364f),
                new Vector2( 184f,  186f),
                new Vector2(-264f,    8f),
                new Vector2( 264f,    8f),
                new Vector2(   0f,    8f),
                new Vector2(-264f, -170f),
                new Vector2(   0f, -338f),
                new Vector2( 264f, -170f),
                new Vector2(   0f, -170f),
            };

            string[] tierLabels = { "一重\n根基", "二重\n淬炼", "三重\n觉醒", "四重\n宗师" };
            float[] tierYs = { 364f, 186f, 8f, -170f };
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
                        || _session.Profile.TalentNodeLevels[baseIdx + edges[e, 1]] > 0;
                DrawTreeEdge(graphRoot, pos[edges[e, 0]], pos[edges[e, 1]], lit);
            }

            string[] keystoneTags = { "核心", "高阶", "终极" };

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
                    var nodeRt = UiTokens.MakeRect($"KeyNode_{i}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(124f, 124f));

                    if (selected)
                    {
                        var selRing = UiTokens.MakeRect("SelRing", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(148f, 148f));
                        UiTokens.AddImage(selRing, ArtLib.CircleRing, ArtLib.Hex("FFE26A"), false, Image.Type.Simple);
                    }
                    if (learned || can)
                    {
                        var gRt = UiTokens.MakeRect("Glow", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(154f, 154f));
                        UiTokens.AddImage(gRt, ArtLib.CircleSoft,
                            learned ? new Color(1f, 0.78f, 0.26f, 0.44f) : new Color(0.45f, 0.92f, 0.52f, 0.24f), false, Image.Type.Simple);
                    }
                    UiTokens.AddImage(UiTokens.MakeStretch("Socket", nodeRt), UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);
                    UiTokens.AddIcon(nodeRt, "Art", UiTokens.UiSprite($"talent_ic_{icIdx}"), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(74f, 74f),
                        learned ? Color.white : new Color(0.80f, 0.76f, 0.70f, 0.94f));

                    UiTokens.AddText(UiTokens.MakeRect("KTag", nodeRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 16f), new Vector2(140f, 34f)),
                        keystoneTags[kOrder], 26, ArtLib.Hex("FFE692"), TextAnchor.MiddleCenter, true, true);

                    var lvPill = UiTokens.MakeRect("LvPill", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(106f, 34f));
                    UiTokens.AddImage(lvPill, UiTokens.UiSprite("ui_bar_frame"), learned ? ArtLib.Hex("704614") : new Color(0.14f, 0.10f, 0.07f, 0.94f));
                    UiTokens.AddText(lvPill, max ? "满级" : $"{lv}/{def.MaxLevel}", 26, learned ? ArtLib.Hex("FFE98A") : ArtLib.Hex("EFE6D2"), TextAnchor.MiddleCenter, true, true);

                    UiTokens.AddText(UiTokens.MakeRect("Name", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -40f), new Vector2(188f, 34f)),
                        cleanName, 26, selected ? ArtLib.Hex("FFE97A") : ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnClickTalentNode(localIdx, gIdx));
                }
                else
                {
                    var nodeRt = UiTokens.MakeRect($"HexNode_{i}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(106f, 112f));
                    if (selected)
                    {
                        var selRing = UiTokens.MakeRect("SelRing", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130f, 130f));
                        UiTokens.AddImage(selRing, ArtLib.CircleRing, ArtLib.Hex("FFE26A"), false, Image.Type.Simple);
                    }
                    UiTokens.AddImage(UiTokens.MakeStretch("Hex", nodeRt),
                        UiTokens.UiSprite(learned ? "ui_talent_hex_on" : "ui_talent_hex_off"), Color.white, true, Image.Type.Simple);
                    UiTokens.AddIcon(nodeRt, "Art", UiTokens.UiSprite($"talent_ic_{icIdx}"), new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(62f, 62f),
                        learned ? Color.white : new Color(0.84f, 0.80f, 0.74f, 0.96f));

                    var lvPill = UiTokens.MakeRect("LvPill", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -2f), new Vector2(98f, 34f));
                    UiTokens.AddImage(lvPill, UiTokens.UiSprite("ui_bar_frame"), learned ? ArtLib.Hex("6B4416") : new Color(0.14f, 0.10f, 0.07f, 0.94f));
                    UiTokens.AddText(lvPill, max ? "满级" : $"{lv}/{def.MaxLevel}", 26, learned ? ArtLib.Hex("FFE98A") : ArtLib.Hex("EFE6D2"), TextAnchor.MiddleCenter, true, true);

                    UiTokens.AddText(UiTokens.MakeRect("Name", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -36f), new Vector2(174f, 34f)),
                        cleanName, 26, selected ? ArtLib.Hex("FFE97A") : ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnClickTalentNode(localIdx, gIdx));
                }
            }

            // 4. 选中节点属性条
            int selGlobal = baseIdx + selLocal;
            var selDef = SkillAndTalentConfig.TalentNodes[selGlobal];
            int selLv = _session.Profile.TalentNodeLevels[selGlobal];
            int selCost = SkillAndTalentConfig.GetTalentNodeScrollCost(selDef, selLv);
            bool selMax = selLv >= selDef.MaxLevel;
            bool selCan = !selMax && scrolls >= selCost;
            string selName = selDef.Name.TrimStart('★');

            var inspectBar = UiTokens.MakeRect("TalentInspectBar", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 112f), new Vector2(1004f, 118f));
            UiTokens.AddImage(inspectBar, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            var insTxtRt = UiTokens.MakeRect("InsTxt", inspectBar, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 0f), new Vector2(-276f, 102f));
            insTxtRt.pivot = new Vector2(0f, 0.5f);
            string curBonusStr = FormatTalentTotalBonus(selDef, selLv);
            string subDesc = selMax ? $"当前：{curBonusStr}（已满级）" : $"当前：{curBonusStr}  ·  每级 {selDef.Desc}";
            UiTokens.AddText(insTxtRt, $"【{selName}】Lv.{selLv}/{selDef.MaxLevel}\n<size=26><color=#5B452F>{subDesc}</color></size>",
                27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.15f;

            string selBtnLbl = selMax ? "已满级" : $"升级({selCost}卷)";
            UiTokens.MakeComicButton(inspectBar, "UpgradeSelNodeBtn", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(236f, 80f),
                selBtnLbl, selCan ? UiBtnStyle.Gold : UiBtnStyle.Stone, 27, () => TryUpgradeNodeAndRefresh(selGlobal), true);

            // 5. 底部双主控钮
            if (!viewingActive)
            {
                int swDelta = _session.PreviewSpecSwitchPowerDelta(viewSpec);
                string enableLbl = swDelta > 0
                    ? $"启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】(+{UiTokens.FormatCompactNum(swDelta)})"
                    : $"启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】";
                UiTokens.MakeComicButton(_fullBody, "EnableSpecBtn", new Vector2(0.5f, 0f), new Vector2(-222f, 12f), new Vector2(414f, 90f),
                    enableLbl, UiBtnStyle.Gold, 28, () =>
                    {
                        if (_session.SwitchActiveSpec(viewSpec))
                        {
                            _martialFeedbackMsg = $"已启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】流派";
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                        }
                    }, true);
            }
            else
            {
                UiTokens.MakeComicButton(_fullBody, "SpecStateBtn", new Vector2(0.5f, 0f), new Vector2(-222f, 12f), new Vector2(414f, 90f),
                    $"生效中 · {SkillAndTalentConfig.SpecNames[activeSpec]}", UiBtnStyle.Jade, 28, () =>
                    {
                        _martialFeedbackMsg = $"【{SkillAndTalentConfig.SpecNames[activeSpec]}】生效中";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                    }, true);
            }

            bool canAnyInView = _session.CanUpgradeAnyNodeInSpec(viewSpec, out int cheapestCost, out bool allMaxed);
            string oneKeyLbl = allMaxed ? "本系已满" : (canAnyInView ? $"一键升级 ({scrolls}卷)" : $"需 {cheapestCost} 残卷");
            var oneKeyBtn = UiTokens.MakeComicButton(_fullBody, "OneKeyUpgrade", new Vector2(0.5f, 0f), new Vector2(222f, 12f), new Vector2(414f, 90f),
                oneKeyLbl, canAnyInView ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                {
                    if (allMaxed)
                    {
                        _martialFeedbackMsg = "本系心法已满级";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                        return;
                    }
                    int pBefore = _session.Battle.Stats.TotalPower;
                    int cnt = _session.OneKeyUpgradeSpec(viewSpec);
                    if (cnt > 0)
                    {
                        int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                        _martialFeedbackMsg = $"心法 +{cnt} 级" + (pGain > 0 ? $" · 战力 +{UiTokens.FormatCompactNum(pGain)}" : "");
                        ProceduralSfx.I?.Play("levelup", 0.80f);
                        ShadowForge.Platform.Haptics.Medium();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                    }
                    else
                    {
                        _martialFeedbackMsg = $"残卷不足（最低需 {cheapestCost} 卷 · 无尽剑塔获取）";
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
                _martialFeedbackMsg = $"【{cleanName}】Lv.{lv}/{def.MaxLevel} · {def.Desc}";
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
                _martialFeedbackMsg = $"【{cleanName}】已满级";
                ProceduralSfx.I?.Play("click", 0.45f);
                RebuildContent(DrawerKind.Martial);
                return;
            }
            int cost = SkillAndTalentConfig.GetTalentNodeScrollCost(def, lv);
            int curScrolls = _session.GetCurrency(CurrencyType.TalentScroll);
            if (curScrolls < cost)
            {
                _martialFeedbackMsg = $"残卷不足（需 {cost} 卷 · 当前 {curScrolls}）";
                ProceduralSfx.I?.Play("click", 0.45f);
                RebuildContent(DrawerKind.Martial);
                return;
            }
            int pBefore = _session.Battle.Stats.TotalPower;
            if (_session.TryUpgradeTalentNode(gIdx))
            {
                int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                _martialFeedbackMsg = $"【{cleanName}】Lv.{lv + 1}" + (pGain > 0 ? $" · 战力+{UiTokens.FormatCompactNum(pGain)}" : "");
                ProceduralSfx.I?.PlayCombo("upgrade", 0.78f);
                ShadowForge.Platform.Haptics.Light();
                _onChanged?.Invoke();
                RebuildContent(DrawerKind.Martial);
            }
        }

        static string FormatTalentTotalBonus(TalentNodeDef def, int level)
        {
            if (def == null) return "";
            if (level <= 0) return "未习得";
            float val = def.PerLevelValue * level;
            switch (def.StatKind)
            {
                case TalentStatKind.AttackFlat: return $"攻+{val:0}";
                case TalentStatKind.MaxHpFlat: return $"血+{val:0}";
                case TalentStatKind.DefenseFlat: return $"防+{val:0}";
                case TalentStatKind.CritRate: return $"暴击+{val * 100f:0.#}%";
                case TalentStatKind.CritDamage: return $"暴伤+{val * 100f:0.#}%";
                case TalentStatKind.Lifesteal: return $"吸血+{val * 100f:0.#}%";
                case TalentStatKind.AttackSpeed: return $"攻速+{val * 100f:0.#}%";
                case TalentStatKind.SkillDamage: return $"技伤+{val * 100f:0.#}%";
                default: return $"王伤+{val * 100f:0.#}%";
            }
        }

        RectTransform BuildTalentTopToolBtn(string name, float x, float y, string iconKey, string label, Action onClick)
        {
            var rt = UiTokens.MakeRect(name, _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(106f, 104f));
            UiTokens.AddImage(rt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.18f, 0.13f, 0.08f, 0.90f), true);
            UiTokens.AddIcon(rt, "Ic", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(52f, 52f));
            var lblRt = UiTokens.MakeRect("L", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(102f, 34f));
            lblRt.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddText(lblRt, label, 26, ArtLib.Hex("F5E6C4"), TextAnchor.MiddleCenter, true, true);
            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                onClick?.Invoke();
            });
            return rt;
        }

        // ==================== 页签 2：藏经阁（清爽视觉画廊抽卡台 · 零文字墙 · 零重叠！） ====================

        void BuildMartialTomePavilionTab(int scrolls, int jade)
        {
            int freeLeft = _session.Profile.DailyFreeEngravingLeft;
            int epicPityLeft = Math.Max(1, 10 - _session.Profile.SkillGachaPityEpic);
            int legPityLeft = Math.Max(1, 30 - _session.Profile.SkillGachaPityLeg);
            _session.GetHeroSkillCodexTotals(out int ownedCnt, out int codexAtk, out int codexHp, out _);
            int totalRuneLv = 0;
            for (int r = 0; r < 15; r++) totalRuneLv += Math.Max(1, _session.Profile.RuneLevels[r]) - 1;

            // 1. 自适应主视觉舞台（底部严格留出 214px 给跳过框与双大钮，任意屏幕比例 0 重叠！）
            var stage = UiTokens.MakeStretch("TomeStage", _fullBody, 12f, 214f, 12f, 8f);
            UiTokens.AddImage(stage, UiTokens.UiSprite("ui_slot_frame"), Color.white);
            var bgClip = UiTokens.MakeStretch("BgClip", stage, 6f, 6f, 6f, 6f);
            bgClip.gameObject.AddComponent<RectMask2D>();
            var bgRt = UiTokens.MakeRect("Bg", bgClip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1020f, 1660f));
            UiTokens.AddImage(bgRt, UiTokens.UiSprite("ui_engraving_altar_bg"), new Color(0.86f, 0.82f, 0.76f, 1f), false, Image.Type.Simple);

            // 顶部极简保底条（单行 56px，绝不写段落！）
            var pityBar = UiTokens.MakeRect("PavilionBanner", stage, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(920f, 56f));
            UiTokens.AddImage(pityBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.08f, 0.06f, 0.90f));
            UiTokens.AddText(pityBar, $"史诗保底 {epicPityLeft} 抽   ·   传说/神话保底 {legPityLeft} 抽", 26, ArtLib.Hex("FFE98A"), TextAnchor.MiddleCenter, true, true);

            // 中央双神话绝学视觉展台（大圆章 + 威能效果 + 轻触查看符文详情，零奇怪试招钮！）
            int[] featuredIds = { 14, 13 };
            for (int f = 0; f < 2; f++)
            {
                int fBookId = featuredIds[f];
                var fDef = SkillAndTalentConfig.GetHeroSkill(fBookId);
                bool fOwned = _session.IsHeroSkillOwned(fBookId);
                int fStar = _session.GetHeroSkillStar(fBookId);
                float fx = f == 0 ? -236f : 236f;

                var fCard = UiTokens.MakeRect($"MythicShowcase_{fBookId}", stage, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), new Vector2(fx, 0f), new Vector2(444f, 466f));
                UiTokens.AddImage(fCard, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.07f, 0.88f), true);
                fCard.gameObject.AddComponent<UiPressScale>();
                fCard.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.50f);
                    OpenHeroSkillDetailModal(fBookId);
                });

                var tag = UiTokens.MakeColoredPill(fCard, "MythTag", new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(204f, 38f),
                    ArtLib.Hex("B82028"), fOwned ? $"神话 · {FormatStars(fStar)}" : "神话绝学", 26);
                tag.pivot = new Vector2(0.5f, 1f);

                var glow = UiTokens.MakeRect("Halo", fCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(204f, 204f));
                UiTokens.AddImage(glow, ArtLib.CircleSoft, new Color(1f, 0.72f, 0.24f, 0.46f), false, Image.Type.Simple);
                var sp = ArtLib.Load(fDef.IconKey);
                if (sp != null)
                    UiTokens.AddIcon(fCard, "Medallion", sp, new Vector2(0.5f, 1f), new Vector2(0f, -72f), new Vector2(164f, 164f)).preserveAspect = true;

                UiTokens.AddText(UiTokens.MakeRect("Nm", fCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -246f), new Vector2(414f, 44f)),
                    fDef.Name, 32, ArtLib.Hex("FFE678"), TextAnchor.MiddleCenter, true, true);

                UiTokens.AddText(UiTokens.MakeRect("Stat", fCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -294f), new Vector2(414f, 38f)),
                    $"{fDef.Cooldown:0.#}秒 · {fDef.DamageMult * 100f:0}% 威能", 26, ArtLib.Hex("FFD896"), TextAnchor.MiddleCenter, true, false);

                UiTokens.AddText(UiTokens.MakeRect("Eff", fCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -342f), new Vector2(424f, 48f)),
                    fDef.FeelLine, 26, ArtLib.Hex("FFF6E0"), TextAnchor.MiddleCenter, true, false);

                var tapHint = UiTokens.MakeColoredPill(fCard, "TapHint", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(276f, 40f),
                    new Color(0.24f, 0.18f, 0.12f, 0.92f), "轻触查看符文详情", 26);
                tapHint.pivot = new Vector2(0.5f, 0f);
            }

            // 舞台底缘单行图鉴/主线指引/抽卡回执条（58px，清爽不占空间！）
            var curQ = _session.CurrentQuest;
            bool questNeedsDraw = curQ != null && curQ.GoalType == QuestGoalType.UpgradeRuneTotal && !_session.CanClaimCurrentQuest();
            var codexStrip = UiTokens.MakeRect("TomeCodexStrip", stage, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(920f, 58f));
            UiTokens.AddImage(codexStrip, UiTokens.UiSprite("ui_res_ribbon"),
                (!string.IsNullOrEmpty(_martialFeedbackMsg) || questNeedsDraw) ? new Color(0.11f, 0.30f, 0.17f, 0.94f) : new Color(0.12f, 0.09f, 0.07f, 0.88f));
            string stripText = !string.IsNullOrEmpty(_martialFeedbackMsg)
                ? $"★ {_martialFeedbackMsg}"
                : (questNeedsDraw
                    ? "主线指引：点击下方【免费参悟】即可获取新神技"
                    : $"图鉴 {ownedCnt}/{SkillAndTalentConfig.TotalHeroSkills}   ·   永久 攻+{codexAtk + totalRuneLv * 18}  血+{codexHp + totalRuneLv * 105}");
            UiTokens.AddText(UiTokens.MakeStretch("T", codexStrip, 16f, 2f, 16f, 2f), stripText, 26,
                (!string.IsNullOrEmpty(_martialFeedbackMsg) || questNeedsDraw) ? ArtLib.Hex("B8FFD0") : ArtLib.Hex("FFF3D6"),
                TextAnchor.MiddleCenter, true, true);

            // 2. 跳过结算复选框（严格锚定在舞台下方，0 重叠，显式 raycast=true！）
            var skipRow = UiTokens.MakeRect("SkipRow", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 134f), new Vector2(360f, 58f));
            UiTokens.AddImage(skipRow, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.07f, 0.92f), true);
            UiTokens.AddIcon(skipRow, "Cb", UiTokens.UiSprite(_session.Profile.SkipEngravingAnim ? "ui_checkbox_on" : "ui_checkbox_off"),
                new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(40f, 40f));
            var skipTxt = UiTokens.AddText(UiTokens.MakeRect("T", skipRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(70f, 0f), new Vector2(-76f, 44f)),
                "跳过结算（极速）", 26, ArtLib.Hex("FFF3D6"), TextAnchor.MiddleLeft, true, true);
            skipTxt.rectTransform.pivot = new Vector2(0f, 0.5f);
            skipRow.gameObject.AddComponent<UiPressScale>();
            skipRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _session.Profile.SkipEngravingAnim = !_session.Profile.SkipEngravingAnim;
                _session.SaveDirty = true;
                ProceduralSfx.I?.Play("click", 0.45f);
                RebuildContent(DrawerKind.Martial);
            });

            // 3. 底部双参悟大钮（极简大字，零换行拥挤！）
            bool canOne = freeLeft > 0 || scrolls >= 2 || jade >= 30;
            string oneLbl = freeLeft > 0 ? $"免费参悟 ({freeLeft}/2)" : (scrolls >= 2 ? "参悟1次 · 2卷" : "参悟1次 · 30玉");
            var oneBtn = UiTokens.MakeComicButton(_fullBody, "TomeDraw1", new Vector2(0.5f, 0f), new Vector2(-248f, 16f), new Vector2(474f, 102f),
                oneLbl, canOne ? (freeLeft > 0 ? UiBtnStyle.Gold : UiBtnStyle.Jade) : UiBtnStyle.Stone, 28,
                () => ExecuteSkillTomeDraw(tenPull: false, useFree: freeLeft > 0), true);
            if (freeLeft > 0)
                UiTokens.MakeRedDot(oneBtn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 26f, startActive: true);

            bool canTen = scrolls >= 18 || jade >= 260;
            string tenLbl = scrolls >= 18 ? "十连参悟 · 18卷" : "十连参悟 · 260玉";
            var tenBtn = UiTokens.MakeComicButton(_fullBody, "TomeDraw10", new Vector2(0.5f, 0f), new Vector2(248f, 16f), new Vector2(474f, 102f),
                tenLbl, canTen ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 28,
                () => ExecuteSkillTomeDraw(tenPull: true, useFree: false), true);
            var tenTag = UiTokens.MakeColoredPill(tenBtn.GetComponent<RectTransform>(), "PityTag", new Vector2(1f, 1f), new Vector2(-6f, 10f), new Vector2(148f, 34f),
                ArtLib.Hex("C86812"), "必出史诗+", 26);
            tenTag.pivot = new Vector2(1f, 1f);
        }

        void ExecuteSkillTomeDraw(bool tenPull, bool useFree)
        {
            if (_session.TryDrawSkillTomes(tenPull, useFree, out var drops, out int newUnlocks, out int starsGained, out int runeLvs, out int pwDelta))
            {
                _lastSkillTomeDrops = drops;
                ProceduralSfx.I?.Play(tenPull || newUnlocks > 0 || starsGained > 0 ? "levelup" : "loot", 0.88f);
                ShadowForge.Platform.Haptics.Medium();
                _onChanged?.Invoke();

                var parts = new List<string>();
                if (newUnlocks > 0) parts.Add($"新技×{newUnlocks}");
                if (starsGained > 0) parts.Add($"升星+{starsGained}");
                if (runeLvs > 0) parts.Add($"符文+{runeLvs}");
                if (pwDelta > 0) parts.Add($"战力+{UiTokens.FormatCompactNum(pwDelta)}");
                _martialFeedbackMsg = parts.Count > 0 ? string.Join(" · ", parts) : $"获得残页 ×{drops.Count}";

                RebuildContent(DrawerKind.Martial);
                if (_session.Profile.SkipEngravingAnim)
                    return;
                OpenSkillTomeResultModal(drops, newUnlocks, starsGained, runeLvs, pwDelta);
            }
            else
            {
                _martialFeedbackMsg = tenPull ? "需 18 残卷或 260 灵玉" : "需 2 残卷或 30 灵玉";
                ProceduralSfx.I?.Play("click", 0.45f);
                RebuildContent(DrawerKind.Martial);
            }
        }

        void OpenSkillTomeResultModal(List<SkillTomeDrop> drops, int newUnlocks, int starsGained, int runeLvs, int powerDelta)
        {
            if (drops == null || drops.Count == 0) return;

            int bestBookId = drops[0].SkillBookId;
            for (int i = 1; i < drops.Count; i++)
            {
                if (drops[i].DropRarity > SkillAndTalentConfig.GetHeroSkill(bestBookId).Rarity || drops[i].IsNewUnlock)
                    bestBookId = drops[i].SkillBookId;
            }
            var bestDef = SkillAndTalentConfig.GetHeroSkill(bestBookId);

            ShowSubModal("参悟结算", 964f, drops.Count > 1 ? 1040f : 650f, body =>
            {
                var sumBar = UiTokens.MakeRect("TomeResultSum", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(892f, 62f));
                UiTokens.AddImage(sumBar, UiTokens.UiSprite("ui_res_ribbon"),
                    powerDelta > 0 ? new Color(0.11f, 0.30f, 0.17f, 0.96f) : new Color(0.18f, 0.13f, 0.08f, 0.95f));
                string sumText = powerDelta > 0
                    ? $"新招 {newUnlocks}  ·  升星 +{starsGained}  ·  战力 +{UiTokens.FormatCompactNum(powerDelta)}"
                    : "残页已入库 · 集满自动升星";
                UiTokens.AddText(sumBar, sumText, 26,
                    powerDelta > 0 ? ArtLib.Hex("B8FFD0") : ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

                int cols = drops.Count == 1 ? 1 : 4;
                float cellW = 212f, cellH = 226f, gapX = 12f, gapY = 12f;
                for (int i = 0; i < drops.Count; i++)
                {
                    var d = drops[i];
                    var sDef = SkillAndTalentConfig.GetHeroSkill(d.SkillBookId);
                    int rIdx = Mathf.Clamp((int)d.DropRarity, 0, UiTokens.RaritySlotColors.Length - 1);
                    int col = i % cols;
                    int row = i / cols;
                    int rowItems = Math.Min(cols, drops.Count - row * cols);
                    float totalRowW = rowItems * cellW + (rowItems - 1) * gapX;
                    float x = -totalRowW * 0.5f + cellW * 0.5f + col * (cellW + gapX);
                    float y = -82f - row * (cellH + gapY);

                    var card = UiTokens.MakeRect($"TomeDrop_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(cellW, cellH));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), (d.IsNewUnlock || d.StarsGained > 0) ? ArtLib.Hex("FFF2C8") : Color.white, true);
                    int capturedId = d.SkillBookId;
                    card.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        ProceduralSfx.I?.Play("click", 0.5f);
                        OpenHeroSkillDetailModal(capturedId);
                    });

                    var box = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(104f, 104f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), ArtLib.CircleSoft, UiTokens.RaritySlotColors[rIdx], false, Image.Type.Simple);
                    var sp = ArtLib.Load(sDef.IconKey);
                    if (sp != null) UiTokens.AddIcon(box, "Sp", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f)).preserveAspect = true;

                    if (d.IsNewUnlock)
                    {
                        var b = UiTokens.MakeColoredPill(card, "NewTag", new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(80f, 34f),
                            ArtLib.Hex("B82028"), "新招", 26);
                        b.pivot = new Vector2(1f, 1f);
                    }
                    else if (d.StarsGained > 0)
                    {
                        var b = UiTokens.MakeColoredPill(card, "StarTag", new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(88f, 34f),
                            ArtLib.Hex("1D8E46"), $"↑{d.NewStar}★", 26);
                        b.pivot = new Vector2(1f, 1f);
                    }

                    UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(200f, 42f)),
                        sDef.Name, 26, UiTokens.RarityTextOnPaper[rIdx], TextAnchor.MiddleCenter, false, true);
                    string amtStr = d.IsNewUnlock ? "解锁" : $"残页×{d.ShardsGained}";
                    UiTokens.AddText(UiTokens.MakeRect("Amt", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(200f, 36f)),
                        amtStr, 26, (d.IsNewUnlock || d.StarsGained > 0) ? ArtLib.Hex("145C2B") : UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                }

                UiTokens.MakeComicButton(body, "GoEquipBtn", new Vector2(0.5f, 0f), new Vector2(-224f, 16f), new Vector2(424f, 86f),
                    "去神技装配", UiBtnStyle.Gold, 28, () =>
                    {
                        HideSubModal();
                        _selectedHeroSkillId = bestBookId;
                        _martialTab = 0;
                        RebuildContent(DrawerKind.Martial);
                    }, true);

                UiTokens.MakeComicButton(body, "OkBtn", new Vector2(0.5f, 0f), new Vector2(224f, 16f), new Vector2(424f, 86f),
                    "确定", UiBtnStyle.Crimson, 28, HideSubModal, true);
            });
        }

        // ==================== 经脉赐福独立弹窗 ====================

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

        void OpenMeridianBlessingModal()
        {
            int freeTotal = _session.GetFreeBlessingPoints();
            int pendingSum = SumPendingBless();
            int remain = Math.Max(0, freeTotal - pendingSum);
            int activeSpec = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
            string specName = SkillAndTalentConfig.SpecNames[activeSpec];

            ShowSubModal($"经脉赐福 · 剩余 {remain} 点", 968f, 1140f, body =>
            {
                var hdr = UiTokens.MakeRect("BlessHdr", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(900f, 82f));
                UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                var hTxt = UiTokens.MakeRect("Txt", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(640f, 68f));
                hTxt.pivot = new Vector2(0f, 0.5f);
                string subLine = !string.IsNullOrEmpty(_martialFeedbackMsg)
                    ? $"<color=#145C2B>★ {_martialFeedbackMsg}</color>"
                    : $"总点数 {_session.GetTotalBlessingPoints()} · 0 耗重置";
                UiTokens.AddText(hTxt, subLine, 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                bool canReset = _session.GetSpentBlessingPoints() > 0 || pendingSum > 0;
                UiTokens.MakeComicButton(hdr, "ResetBtn", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(198f, 64f),
                    "免费重置", canReset ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 26, () =>
                    {
                        if (!canReset)
                        {
                            _martialFeedbackMsg = "尚未加点";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenMeridianBlessingModal();
                            return;
                        }
                        ClearPendingBless();
                        _session.TryResetBlessingPoints();
                        _martialFeedbackMsg = "已返还全部赐福点";
                        ProceduralSfx.I?.Play("click", 0.6f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Martial);
                        OpenMeridianBlessingModal();
                    }, true);

                for (int i = 0; i < 8; i++)
                {
                    int idx = i;
                    int cur = _session.Profile.BlessingPoints[i];
                    int add = _pendingBless[i];
                    float y = -98f - i * 96f;

                    var row = UiTokens.MakeRect($"BlessRow_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(900f, 88f));
                    UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), add > 0 ? ArtLib.Hex("FFF1C6") : Color.white);
                    var icBox = UiTokens.MakeRect("IcBox", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(68f, 68f));
                    icBox.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[i % 5 + 1]);
                    UiTokens.AddIcon(icBox, "Ic", UiTokens.UiSprite($"ic_stat_{i}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                    var nRt = UiTokens.MakeRect("Nm", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(448f, 76f));
                    nRt.pivot = new Vector2(0f, 0.5f);
                    string addSuffix = add > 0 ? $" <color=#1E8838>(+{add})</color>" : "";
                    UiTokens.AddText(nRt, $"{GameSession.BlessingNames[i]} Lv.{cur}{addSuffix}  <color=#5B452F>{GameSession.BlessingPerPointLabels[i]}</color>",
                        26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                    UiTokens.MakeComicButton(row, "Minus", new Vector2(1f, 0.5f), new Vector2(-264f, 0f), new Vector2(72f, 64f),
                        "−", UiBtnStyle.Stone, 30, () =>
                        {
                            if (_pendingBless[idx] > 0)
                            {
                                _pendingBless[idx]--;
                                ProceduralSfx.I?.Play("click", 0.4f);
                                OpenMeridianBlessingModal();
                            }
                        }, add > 0);

                    UiTokens.AddText(UiTokens.MakeRect("Val", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-188f, 0f), new Vector2(82f, 50f)),
                        $"{cur + add}", 27, add > 0 ? ArtLib.Hex("1D7E38") : UiTokens.TextDark, TextAnchor.MiddleCenter, false, true, true);

                    UiTokens.MakeComicButton(row, "Plus5", new Vector2(1f, 0.5f), new Vector2(-104f, 0f), new Vector2(74f, 64f),
                        "+5", remain > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                        {
                            if (remain <= 0)
                            {
                                _martialFeedbackMsg = "剩余点数为 0";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenMeridianBlessingModal();
                                return;
                            }
                            _pendingBless[idx] += Math.Min(5, remain);
                            ProceduralSfx.I?.Play("click", 0.5f);
                            OpenMeridianBlessingModal();
                        }, true);

                    UiTokens.MakeComicButton(row, "Plus", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(74f, 64f),
                        "+", remain > 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 30, () =>
                        {
                            if (remain <= 0)
                            {
                                _martialFeedbackMsg = "剩余点数为 0";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenMeridianBlessingModal();
                                return;
                            }
                            _pendingBless[idx]++;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenMeridianBlessingModal();
                        }, true);
                }

                UiTokens.MakeComicButton(body, "AutoBless", new Vector2(0.5f, 0f), new Vector2(-224f, 16f), new Vector2(428f, 86f),
                    remain > 0 ? $"一键【{specName}】(+{remain})" : "已分配完", remain > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 27, () =>
                    {
                        if (remain <= 0)
                        {
                            _martialFeedbackMsg = "暂无剩余赐福点";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenMeridianBlessingModal();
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
                            _martialFeedbackMsg = $"分配 +{totalApply} 点 · 战力 +{UiTokens.FormatCompactNum(pGain)}";
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenMeridianBlessingModal();
                        }
                    }, true);

                int previewPwDelta = pendingSum > 0 ? _session.PreviewBlessingAllocationPowerDelta(_pendingBless) : 0;
                string confirmLbl = pendingSum > 0
                    ? (previewPwDelta > 0 ? $"确认(+{pendingSum} · +{UiTokens.FormatCompactNum(previewPwDelta)})" : $"确认 (+{pendingSum})")
                    : "选点后确认";
                UiTokens.MakeComicButton(body, "ConfirmBless", new Vector2(0.5f, 0f), new Vector2(224f, 16f), new Vector2(428f, 86f),
                    confirmLbl, pendingSum > 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 26, () =>
                    {
                        if (pendingSum <= 0)
                        {
                            _martialFeedbackMsg = remain > 0 ? "请先点 + 选属性" : "暂无剩余赐福点";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenMeridianBlessingModal();
                            return;
                        }
                        int pBefore = _session.Battle.Stats.TotalPower;
                        int applied = pendingSum;
                        if (_session.TryApplyBlessingAllocation(_pendingBless))
                        {
                            ClearPendingBless();
                            int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                            _martialFeedbackMsg = $"赐福 +{applied} 点 · 战力 +{UiTokens.FormatCompactNum(pGain)}";
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenMeridianBlessingModal();
                        }
                    }, true);
            });
        }

        // ==================== 总属性 / 方案 / 兼容接口 ====================

        void OpenTotalStatsModal()
        {
            var st = _session.Battle.Stats;
            ShowSubModal("侠客总属性", 920f, 790f, body =>
            {
                string[] rows =
                {
                    $"综合战力：{st.TotalPower:N0}",
                    $"攻击力：{st.Attack:N0}      防御力：{st.Defense:N0}",
                    $"最大气血：{st.MaxHp:N0}      攻速倍率：{st.AttackSpeed:0.00}×",
                    $"暴击率：{st.CritRate * 100f:0.0}%      暴击伤害：{st.CritMult * 100f:0}%",
                    $"生命偷取：{st.Lifesteal * 100f:0.0}%      技能增伤：+{st.SkillDamageBonus * 100f:0}%",
                    $"妖王增伤：+{st.BossDamageBonus * 100f:0}%      境界：{_session.CurrentRealm.Name}"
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
            ShowSubModal("流派方案", 948f, 810f, body =>
            {
                string[] titles = { "方案一 · 狂刃", "方案二 · 墨风", "方案三 · 霸体" };
                string[] roleHints = { "破盾暴击 · 克护盾王", "真伤连技 · 克金身王", "金盾反伤 · 克狂暴王" };
                int cur = Mathf.Clamp(_session.Profile.ActivePresetIndex, 0, 2);
                for (int p = 0; p < 3; p++)
                {
                    int idx = p;
                    bool active = idx == cur;
                    int spec = Mathf.Clamp(_session.Profile.PresetSpecs[idx], 0, 2);
                    var card = UiTokens.MakeRect($"Preset_{p}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f - p * 214f), new Vector2(876f, 198f));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), active ? ArtLib.Hex("FFF4D2") : Color.white);

                    string skSummary = "";
                    for (int s = 0; s < 5; s++)
                    {
                        int bid = Mathf.Clamp(_session.Profile.PresetSkillIds[idx * 5 + s], 0, SkillAndTalentConfig.TotalHeroSkills - 1);
                        skSummary += SkillAndTalentConfig.GetHeroSkill(bid).Name + (s < 4 ? " · " : "");
                    }
                    var tRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(600f, 174f));
                    tRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(tRt, $"{titles[p]}（{roleHints[spec]}）\n{skSummary}", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                    UiTokens.MakeComicButton(card, "Use", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(216f, 86f),
                        active ? "生效中" : "启用", active ? UiBtnStyle.Jade : UiBtnStyle.Gold, 30, () =>
                        {
                            _session.SwitchBuildPreset(idx);
                            _viewingSpecIndex = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
                            _martialFeedbackMsg = $"已启用{titles[idx]}";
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

        void OpenRuneEngravingModal()
        {
            HideSubModal();
            _martialTab = 2;
            RebuildContent(DrawerKind.Martial);
        }

        void OpenEngravingResultModal(List<EngravingDrop> drops, int totalLevelsGained = 0, int powerDelta = 0)
        {
            if (drops == null || drops.Count == 0) return;
            ShowSubModal("藏经阁参悟 · 神技印记", 956f, 580f, body =>
            {
                var sumBar = UiTokens.MakeRect("EngResultSum", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(880f, 72f));
                UiTokens.AddImage(sumBar, UiTokens.UiSprite("ui_res_ribbon"),
                    totalLevelsGained > 0 ? new Color(0.11f, 0.30f, 0.17f, 0.95f) : new Color(0.18f, 0.13f, 0.08f, 0.94f));
                string sumText = totalLevelsGained > 0
                    ? $"神技印记精进 +{totalLevelsGained} 级 · 战力 +{UiTokens.FormatCompactNum(powerDelta)}"
                    : $"本次共参悟 {drops.Count} 枚神技残页，已自动入库";
                UiTokens.AddText(sumBar, sumText, 26,
                    totalLevelsGained > 0 ? ArtLib.Hex("B8FFD0") : ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

                int showCnt = Mathf.Min(drops.Count, 5);
                float cellW = 158f;
                float gap = 14f;
                float totalW = showCnt * cellW + (showCnt - 1) * gap;
                float startX = -totalW * 0.5f + cellW * 0.5f;
                for (int i = 0; i < showCnt; i++)
                {
                    var d = drops[i];
                    int sIdx = Mathf.Clamp((int)d.Skill, 0, SkillAndTalentConfig.TotalHeroSkills - 1);
                    var skDef = SkillAndTalentConfig.GetHeroSkill(sIdx);
                    int rTier = Mathf.Clamp((int)d.DropRarity, 2, 6);
                    var cell = UiTokens.MakeRect($"EngDrop_{i}", body, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                        new Vector2(startX + i * (cellW + gap), 16f), new Vector2(cellW, 206f));
                    UiTokens.AddImage(cell, UiTokens.UiSprite($"ui_slot_tier_{rTier}", UiTokens.UiSprite("ui_slot_equipped")), Color.white, false, Image.Type.Sliced);
                    var skSp = ArtLib.Load(skDef.IconKey) ?? UiTokens.UiSprite("ic_book");
                    var skIc = UiTokens.AddIcon(cell, "Ic", skSp, new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(96f, 96f));
                    skIc.preserveAspect = true;
                    UiTokens.AddText(UiTokens.MakeRect("Nm", cell, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(146f, 34f)),
                        skDef.Name, 26, Color.white, TextAnchor.MiddleCenter, true, true);
                    UiTokens.AddText(UiTokens.MakeRect("Sh", cell, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(146f, 32f)),
                        $"+{Mathf.Max(1, d.Shards)} 残页", 26, ArtLib.Hex("FFE97D"), TextAnchor.MiddleCenter, true, true);
                }

                UiTokens.MakeComicButton(body, "OkBtn", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(420f, 88f),
                    "收 下 印 记", UiBtnStyle.Gold, 30, HideSubModal, true);
            });
        }

        // ==================== 独立全屏：神兵锻造 · 12 槽位无损强化 ====================

        void BuildMartialEnhanceTab(int gold, int stones, DrawerKind rebuildDrawer = DrawerKind.SlotEnhance)
        {
            int recSlot = _session.GetRecommendedEnhanceSlot();
            bool anyCanEnh = recSlot >= 0;
            int minLv = int.MaxValue;
            for (int k = 0; k < 12; k++)
                if (_session.Profile.SlotEnhanceLevels[k] < minLv) minLv = _session.Profile.SlotEnhanceLevels[k];
            if (minLv == int.MaxValue) minLv = 0;
            int nextRes = ((minLv / 10) + 1) * 10;

            _session.GetOneKeyEnhancePreview(5, out int okSteps, out int okGold, out _);
            var hdrRow = UiTokens.MakeRect("EnhTopBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1004f, 112f));
            UiTokens.AddImage(hdrRow, UiTokens.UiSprite("ui_parchment_panel"), anyCanEnh ? ArtLib.Hex("FFF6DC") : Color.white, true);

            var titleRt = UiTokens.MakeRect("EnhTitle", hdrRow, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -12f), new Vector2(648f, 42f));
            titleRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(titleRt, $"12 槽共鸣 {minLv}/{nextRes} · 换装继承", 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            var hintRt = UiTokens.MakeRect("EnhHint", hdrRow, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 12f), new Vector2(648f, 40f));
            hintRt.pivot = new Vector2(0f, 0f);
            string recLine = !string.IsNullOrEmpty(_martialFeedbackMsg)
                ? $"★ {_martialFeedbackMsg}"
                : (recSlot >= 0 ? $"推荐【{SimBalance.SlotNames[recSlot]}】 · {okGold} 铜" : "红晶矿洞 / 妖王悬赏获取材料");
            UiTokens.AddText(hintRt, recLine, 26,
                !string.IsNullOrEmpty(_martialFeedbackMsg) ? ArtLib.Hex("9E2E14") : (recSlot >= 0 ? ArtLib.Hex("145C2B") : UiTokens.TextSub),
                TextAnchor.MiddleLeft, false, true);

            var oneKeyEnh = UiTokens.MakeComicButton(hdrRow, "OneKeyEnhance", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(300f, 84f),
                anyCanEnh ? $"一键强化 (+{Math.Max(1, okSteps)})" : "材料不足", anyCanEnh ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                {
                    int pBefore = _session.Battle.Stats.TotalPower;
                    int done = _session.TryOneKeyEnhanceSlots(5);
                    if (done > 0)
                    {
                        int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                        _martialFeedbackMsg = $"强化 +{done} 级 · 战力 +{UiTokens.FormatCompactNum(pGain)}";
                        ProceduralSfx.I?.Play("levelup", 0.80f);
                        ShadowForge.Platform.Haptics.Medium();
                        _onChanged?.Invoke();
                        RebuildContent(rebuildDrawer);
                    }
                    else
                    {
                        _martialFeedbackMsg = "铜钱或精铁不足";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(rebuildDrawer);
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
                float y = -132f - row * 314f;
                var card = UiTokens.MakeRect($"EnhCard_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(326f, 298f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), isRec ? ArtLib.Hex("FFF2C8") : Color.white);

                if (isRec)
                {
                    var recTag = UiTokens.MakeColoredPill(card, "RecTag", new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(92f, 36f),
                        ArtLib.Hex("1D8E46"), "推荐", 26);
                    recTag.pivot = new Vector2(1f, 1f);
                }

                var eq = _session.Battle.Equipped[i];
                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(92f, 92f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite(eq != null ? "ui_slot_equipped" : "ui_slot_empty"),
                    eq != null ? UiTokens.RaritySlotColors[Mathf.Clamp((int)eq.Rarity, 0, 6)] : Color.white);
                Sprite icSp = eq != null ? ArtLib.Load(eq.ArtKey) : UiTokens.UiSprite($"ui_sil_{i}");
                if (icSp != null) UiTokens.AddIcon(icBox, "Sp", icSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 76f));
                if (eq != null) UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(304f, 38f)),
                    $"{SimBalance.SlotNames[i]}  +{lv}", 28, isRec ? ArtLib.Hex("7D3B04") : UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                float pctBonus = Mathf.Min(120f, lv * 3.0f);
                int slotPwDelta = _session.PreviewSlotEnhancePowerDelta(slot);
                string subStr = slotPwDelta > 0 ? $"战力 +{slotPwDelta:N0}" : $"增幅 +{pctBonus:0.#}%";
                UiTokens.AddText(UiTokens.MakeRect("Sub", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(304f, 36f)),
                    subStr, 26, slotPwDelta > 0 ? ArtLib.Hex("1D6A30") : ArtLib.Hex("6B5237"), TextAnchor.MiddleCenter, false, true);

                string costStr = sCost > 0 ? $"{gCost}铜+{sCost}铁" : $"{gCost}铜";
                UiBtnStyle btnStyle = !can ? UiBtnStyle.Stone : (isRec ? UiBtnStyle.Gold : UiBtnStyle.Jade);
                UiTokens.MakeComicButton(card, "EnhBtn", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(288f, 80f),
                    $"强化({costStr})", btnStyle, 26, () =>
                    {
                        if (!can)
                        {
                            _martialFeedbackMsg = stones < sCost ? $"精铁不足（需 {sCost}）" : $"铜钱不足（需 {gCost}）";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(rebuildDrawer);
                            return;
                        }
                        if (_session.TryEnhanceSlot(slot))
                        {
                            _martialFeedbackMsg = "";
                            ProceduralSfx.I?.PlayCombo("upgrade", 0.76f);
                            ShadowForge.Platform.Haptics.Light();
                            _onChanged?.Invoke();
                            RebuildContent(rebuildDrawer);
                        }
                    }, true);
            }
        }
    }
}
