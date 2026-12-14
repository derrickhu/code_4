using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 武学殿 · 业界顶级 3 页签直觉重构（15 招可收集国潮神技 + 45 枚视觉变身符文 + 实机试招 + 藏经阁参悟）：
    /// - 页签 0【神技装配】（默认进门页）：顶部 5 槽实装神技条 + 下方 15 招可收集秘籍库，每招直白写明「战斗体感」，
    ///   任意招式（含未习得神话绝学！）均可一键【⚔ 实机试招】立刻退隐抽屉放全屏特效，1 键装入指定槽位并实时同步主 HUD 图标！
    /// - 页签 1【流派心法】：3 大流派先预览再主动启用 + 战斗爽感横幅 + 一键配齐神技与符文 + 12 节点纯被动星图 + 右上【经脉赐福 / 总属性 / 方案】！
    /// - 页签 2【藏经阁】：15 招神技秘籍 + 符文双参悟（每日 2 次免费、10 抽史诗+、30 抽传说/神话保底、重复自动升星 1★→5★ 当场涨战力、可勾选极速连抽）！
    /// - 独立全屏【神兵锻造 · 12 槽全身强化】（DrawerKind.SlotEnhance）：从武学殿剥离归位主屏装备区，100% 换装继承！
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
                ? $"残卷 {UiTokens.FormatCompactNum(scrolls)}  |  灵玉 {UiTokens.FormatCompactNum(jade)}  |  免费参悟 {_session.Profile.DailyFreeEngravingLeft}"
                : $"已习得 {_session.GetOwnedHeroSkillCount()}/{SkillAndTalentConfig.TotalHeroSkills} 招  |  残卷 {UiTokens.FormatCompactNum(scrolls)}  |  赐福点 {_session.GetFreeBlessingPoints()}";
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
            string resTxt = $"铜钱 {UiTokens.FormatCompactNum(gold)}  |  强化精铁 {UiTokens.FormatCompactNum(stones)}  |  100% 换装继承";
            SetFullHeader("神兵锻造 · 全身强化", "ic_stone", resTxt, "ui_talent_bg", false);
            BuildMartialEnhanceTab(gold, stones, DrawerKind.SlotEnhance);
        }

        // ==================== 页签 0：神技装配（5 槽自由搭配 + 15 招秘籍库 + 一键实机试招！） ====================

        static string FormatStars(int star)
        {
            int s = Mathf.Clamp(star, 0, 5);
            if (s <= 0) return "未习得";
            return new string('★', s);
        }

        static Color RarityBadgeColor(Rarity r) => r switch
        {
            Rarity.Rare => ArtLib.Hex("236EA8"),
            Rarity.Epic => ArtLib.Hex("7C34B8"),
            Rarity.Legendary => ArtLib.Hex("C86812"),
            Rarity.Mythic => ArtLib.Hex("B82028"),
            _ => ArtLib.Hex("5C5248")
        };

        void BuildMartialHeroSkillsTab(int scrolls)
        {
            int activeSpec = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
            string activeSpecName = SkillAndTalentConfig.SpecNames[activeSpec];
            _session.SyncOwnedHeroSkillMilestones(false);

            // 1. 顶部 5 槽当前出战神技条（1012 × 226）
            var loadCard = UiTokens.MakeRect("Active5SlotsCard", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1012f, 226f));
            UiTokens.AddImage(loadCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white);

            var hdrTxt = UiTokens.MakeRect("LoadHdr", loadCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -10f), new Vector2(-280f, 44f));
            hdrTxt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(hdrTxt, $"出战神技 · 选中第 {_selectedSkillSlotIdx + 1} 槽可自由换招", 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            UiTokens.MakeComicButton(loadCard, "OneKeyBestSkills", new Vector2(1f, 1f), new Vector2(-16f, -8f), new Vector2(246f, 52f),
                $"配【{activeSpecName}】神技", UiBtnStyle.Gold, 26, () =>
                {
                    int changed = _session.ApplyBestBuildForSpec(activeSpec, out int skChg, out int rChg);
                    _martialFeedbackMsg = changed > 0
                        ? $"已一键配齐【{activeSpecName}】最强神技与符文（换招 {skChg} · 调符 {rChg}）！"
                        : $"当前出战神技与符文已是【{activeSpecName}】已拥有最佳搭配！";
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
                int lv = _session.GetHeroSkillLevel(bookId);
                int star = _session.GetHeroSkillStar(bookId);
                int rIdx = _session.GetHeroSkillRuneIndex(bookId);
                var rDef = SkillAndTalentConfig.GetHeroSkillRune(bookId, rIdx);
                bool sel = slotIdx == _selectedSkillSlotIdx;

                float cx = -396f + s * 198f;
                var cell = UiTokens.MakeRect($"EquipSlot_{s}", loadCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(cx, 12f), new Vector2(186f, 152f));
                UiTokens.AddImage(cell, UiTokens.UiSprite("ui_parchment_card"),
                    sel ? ArtLib.Hex("FFEFA8") : (unlocked ? Color.white : ArtLib.Hex("DDD4C4")), true);

                if (sel)
                {
                    var rim = UiTokens.MakeStretch("SelRim", cell, -2f, -2f, -2f, -2f);
                    UiTokens.AddImage(rim, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("FFB82E"), false);
                }

                // 图标圆章
                var icBox = UiTokens.MakeRect("IcBox", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(82f, 82f));
                int rarIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                UiTokens.AddImage(UiTokens.MakeStretch("RarBg", icBox), ArtLib.CircleSoft, UiTokens.RaritySlotColors[rarIdx], false, Image.Type.Simple);
                var sp = ArtLib.Load(def.IconKey);
                if (sp != null)
                {
                    var img = UiTokens.AddIcon(icBox, "Sp", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f),
                        unlocked ? Color.white : new Color(0.52f, 0.48f, 0.44f, 0.85f));
                    img.preserveAspect = true;
                }

                // 左上槽位序号章
                var idxPill = UiTokens.MakeColoredPill(cell, "Idx", new Vector2(0f, 1f), new Vector2(4f, -4f), new Vector2(48f, 30f),
                    sel ? ArtLib.Hex("C85812") : ArtLib.Hex("4D3B28"), $"槽{s + 1}", 26);
                idxPill.pivot = new Vector2(0f, 1f);

                if (!unlocked)
                {
                    GameSession.GetSkillUnlockRequirement((SkillId)slotIdx, out _, out _, out string lockTag);
                    UiTokens.AddText(UiTokens.MakeRect("Nm", cell, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(174f, 30f)),
                        $"{lockTag}解锁", 26, ArtLib.Hex("8A2C1E"), TextAnchor.MiddleCenter, false, true);
                    UiTokens.AddText(UiTokens.MakeRect("Sub", cell, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(174f, 26f)),
                        def.Name, 26, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false);
                }
                else
                {
                    UiTokens.AddText(UiTokens.MakeRect("Nm", cell, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(178f, 30f)),
                        def.Name, 26, UiTokens.RarityTextOnPaper[rarIdx], TextAnchor.MiddleCenter, false, true);
                    UiTokens.AddText(UiTokens.MakeRect("Sub", cell, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(178f, 26f)),
                        $"Lv.{lv} · {rDef.Name}", 26, ArtLib.Hex("5B432A"), TextAnchor.MiddleCenter, false, false);
                }

                cell.gameObject.AddComponent<UiPressScale>();
                cell.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (!unlocked)
                    {
                        GameSession.GetSkillUnlockRequirement((SkillId)slotIdx, out int reqLv, out int reqSt, out _);
                        _martialFeedbackMsg = reqSt > 0
                            ? $"第 {slotIdx + 1} 战斗槽需升至 {reqLv} 级或通关第 {reqSt} 关自动解锁！"
                            : $"第 {slotIdx + 1} 战斗槽需升至 {reqLv} 级自动解锁！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                        return;
                    }
                    if (_selectedSkillSlotIdx == slotIdx)
                    {
                        ProceduralSfx.I?.Play("click", 0.52f);
                        OpenHeroSkillDetailModal(bookId);
                    }
                    else
                    {
                        _selectedSkillSlotIdx = slotIdx;
                        _martialFeedbackMsg = $"已选中【第 {slotIdx + 1} 槽】· 点下方任意已习得神技一键替换，再点本槽看符文详情！";
                        ProceduralSfx.I?.Play("click", 0.48f);
                        RebuildContent(DrawerKind.Martial);
                    }
                });
            }

            // 2. 一句通引导 / 交互实时反馈条（1012 × 50）
            bool hasFb = !string.IsNullOrEmpty(_martialFeedbackMsg);
            var tipBar = UiTokens.MakeRect("HeroSkillRuleBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -238f), new Vector2(1012f, 50f));
            UiTokens.AddImage(tipBar, UiTokens.UiSprite("ui_res_ribbon"),
                hasFb ? new Color(0.32f, 0.15f, 0.06f, 0.95f) : new Color(0.11f, 0.09f, 0.07f, 0.92f));
            string tipTxt = hasFb
                ? $"★ {_martialFeedbackMsg}"
                : "点任意神技【实机试招】当场感受全屏特效 · 习得即永久加图鉴战力！";
            UiTokens.AddText(UiTokens.MakeStretch("T", tipBar, 14f, 2f, 14f, 2f), tipTxt, 26,
                hasFb ? ArtLib.Hex("FFE680") : ArtLib.Hex("F2E6CE"), TextAnchor.MiddleCenter, true, true);

            // 3. 15 招可收集神技可滚动列表（Viewport + ScrollRect，丝滑流畅绝不裁切！）
            _session.GetHeroSkillCodexTotals(out int ownedCnt, out int codexAtk, out int codexHp, out float codexSd);
            var scrollRt = UiTokens.MakeStretch("HeroSkillScroll", _fullBody, 6f, 6f, 6f, 294f);
            UiTokens.AddImage(scrollRt, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0.01f), true);
            var scroll = scrollRt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 36f;

            var viewport = UiTokens.MakeStretch("Viewport", scrollRt);
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport;

            // 排序：已上阵(按槽位) -> 已拥有未上阵(按品阶降序) -> 未习得(按品阶降序，神话绝学靠前吸引试招！)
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
                if (rarCmp != 0) return rarCmp;
                return a.CompareTo(b);
            });

            float headerH = 54f;
            float itemH = 180f;
            float gap = 12f;
            float contentH = headerH + ordered.Count * (itemH + gap) + 20f;
            var content = UiTokens.MakeRect("Content", viewport, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1004f, contentH));
            content.pivot = new Vector2(0.5f, 1f);
            scroll.content = content;

            // 图鉴总加成头栏
            var codexBar = UiTokens.MakeRect("CodexSummaryBar", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(996f, 44f));
            UiTokens.AddImage(codexBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.18f, 0.13f, 0.08f, 0.92f));
            UiTokens.AddText(codexBar,
                $"神技秘籍库 ({ownedCnt}/{SkillAndTalentConfig.TotalHeroSkills}) · 永久图鉴：攻 +{codexAtk} · 血 +{codexHp} · 技伤 +{codexSd * 100f:0.#}%",
                25, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            for (int rowIdx = 0; rowIdx < ordered.Count; rowIdx++)
            {
                int bookId = ordered[rowIdx];
                var def = SkillAndTalentConfig.GetHeroSkill(bookId);
                bool owned = _session.IsHeroSkillOwned(bookId);
                int star = _session.GetHeroSkillStar(bookId);
                int lv = _session.GetHeroSkillLevel(bookId);
                int runeIdx = _session.GetHeroSkillRuneIndex(bookId);
                var rDef = SkillAndTalentConfig.GetHeroSkillRune(bookId, runeIdx);
                int eqSlot = _session.FindEquippedSlotOfSkill(bookId);
                int rarIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                string rarName = SimBalance.RarityNames[rarIdx];
                SkillAndTalentConfig.CalcHeroSkillCodexBonus(bookId, Math.Max(1, star), out int cAtk, out int cHp, out _);

                float y = -headerH - rowIdx * (itemH + gap);
                var card = UiTokens.MakeRect($"HeroSkillCard_{bookId}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(996f, itemH));
                Color cardBg = eqSlot >= 0 ? ArtLib.Hex("FFF6DC") : (owned ? Color.white : ArtLib.Hex("EAE2D2"));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), cardBg, true);
                card.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.50f);
                    OpenHeroSkillDetailModal(bookId);
                });

                // 左侧大圆章图标（122×122）
                var icWrap = UiTokens.MakeRect("IconWrap", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 6f), new Vector2(122f, 122f));
                icWrap.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("RarGlow", icWrap), ArtLib.CircleSoft, UiTokens.RaritySlotColors[rarIdx], false, Image.Type.Simple);
                var sp = ArtLib.Load(def.IconKey);
                if (sp != null)
                {
                    var img = UiTokens.AddIcon(icWrap, "Icon", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(114f, 114f),
                        owned ? Color.white : new Color(0.68f, 0.64f, 0.60f, 0.92f));
                    img.preserveAspect = true;
                }
                UiTokens.AddText(UiTokens.MakeRect("Stars", card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 6f), new Vector2(134f, 30f)),
                    owned ? FormatStars(star) : "未习得", 26,
                    owned ? ArtLib.Hex("C87A08") : ArtLib.Hex("7A6A58"), TextAnchor.MiddleCenter, false, true).rectTransform.pivot = new Vector2(0f, 0f);

                // 中段信息区：品阶+名+定位+上阵标 / 一句话战斗体感 / 符文视觉形态+图鉴永久加成
                var titleRt = UiTokens.MakeRect("TitleRow", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(154f, -12f), new Vector2(548f, 40f));
                titleRt.pivot = new Vector2(0f, 1f);
                string eqTag = eqSlot >= 0 ? $"  <color=#157A36>【出战·槽{eqSlot + 1}】</color>" : (owned ? $"  <color=#5E462E>Lv.{lv}</color>" : (def.MilestoneStage > 0 ? $"  <color=#8C3814>通{def.MilestoneStage}关赠</color>" : "  <color=#8C3814>藏经阁领悟</color>"));
                UiTokens.AddText(titleRt, $"【{rarName}】{def.Name}{eqTag}", 27, UiTokens.RarityTextOnPaper[rarIdx], TextAnchor.MiddleLeft, false, true);

                // 醒目大白话「战斗体感」横带
                var feelBox = UiTokens.MakeRect("FeelBox", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(154f, -2f), new Vector2(548f, 62f));
                feelBox.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(feelBox, ArtLib.WhiteRect, new Color(0.92f, 0.86f, 0.72f, 0.65f), false);
                UiTokens.AddText(UiTokens.MakeStretch("FeelTxt", feelBox, 10f, 4f, 10f, 4f),
                    $"<color=#8A3810>【{def.RoleTag}】</color>{def.FeelLine}", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.12f;

                var metaRt = UiTokens.MakeRect("MetaRow", card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(154f, 10f), new Vector2(548f, 34f));
                metaRt.pivot = new Vector2(0f, 0f);
                string metaLine = owned
                    ? $"符文：{rDef.Name}（{rDef.VisualTag}） · 图鉴 攻+{cAtk} 血+{cHp}"
                    : $"习得即永久 攻+{cAtk} 血+{cHp} · 可先点右侧免费试招！";
                UiTokens.AddText(metaRt, metaLine, 26, ArtLib.Hex("5A4632"), TextAnchor.MiddleLeft, false, false);

                // 右侧双按钮：上「⚔ 实机试招」（15 招全开放！）+ 下「装入第N槽 / 详 情 / 去藏经阁」
                UiTokens.MakeComicButton(card, $"TrialBtn_{bookId}", new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(256f, 68f),
                    "实机试招", UiBtnStyle.Jade, 27, () =>
                    {
                        ProceduralSfx.I?.Play("slash_heavy", 0.72f);
                        OnRequestLiveSkillTrial?.Invoke(bookId, runeIdx, 0);
                    }, true);

                if (!owned)
                {
                    UiTokens.MakeComicButton(card, $"GoDraw_{bookId}", new Vector2(1f, 0f), new Vector2(-16f, 14f), new Vector2(256f, 68f),
                        "藏经阁参悟", UiBtnStyle.Crimson, 26, () =>
                        {
                            _martialTab = 2;
                            _martialFeedbackMsg = $"在藏经阁参悟可领悟【{def.Name}】（{def.FeelLine}）";
                            ProceduralSfx.I?.Play("click", 0.55f);
                            RebuildContent(DrawerKind.Martial);
                        }, true);
                }
                else if (eqSlot == _selectedSkillSlotIdx)
                {
                    UiTokens.MakeComicButton(card, $"DetailBtn_{bookId}", new Vector2(1f, 0f), new Vector2(-16f, 14f), new Vector2(256f, 68f),
                        "符文 / 升级", UiBtnStyle.Gold, 26, () =>
                        {
                            ProceduralSfx.I?.Play("click", 0.50f);
                            OpenHeroSkillDetailModal(bookId);
                        }, true);
                }
                else
                {
                    string equipLbl = eqSlot >= 0 ? $"换至第{_selectedSkillSlotIdx + 1}槽" : $"装入第{_selectedSkillSlotIdx + 1}槽";
                    UiTokens.MakeComicButton(card, $"EquipBtn_{bookId}", new Vector2(1f, 0f), new Vector2(-16f, 14f), new Vector2(256f, 68f),
                        equipLbl, UiBtnStyle.Gold, 26, () =>
                        {
                            if (_session.TryEquipHeroSkill(_selectedSkillSlotIdx, bookId, out string fb))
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
                }
            }
        }

        // ==================== 神技详情 + 3 枚视觉变身符文 + 升级 + 实机试招弹窗 ====================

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
            SkillAndTalentConfig.CalcHeroSkillCodexBonus(bookId, Math.Max(1, star), out int cAtk, out int cHp, out float cSd);

            string titleStr = owned
                ? $"{def.Name} · Lv.{lv} {FormatStars(star)}"
                : $"{def.Name} · 【{SimBalance.RarityNames[rarIdx]}】未习得";

            ShowSubModal(titleStr, 964f, 1080f, body =>
            {
                // 顶部神技详情卡
                var top = UiTokens.MakeRect("TopSk", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(892f, 212f));
                UiTokens.AddImage(top, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                var sock = UiTokens.MakeRect("Sock", top, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(138f, 138f));
                sock.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", sock), ArtLib.CircleSoft, UiTokens.RaritySlotColors[rarIdx], false, Image.Type.Simple);
                var sp = ArtLib.Load(def.IconKey);
                if (sp != null) UiTokens.AddIcon(sock, "Ic", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128f, 128f)).preserveAspect = true;

                var rolePill = UiTokens.MakeColoredPill(top, "RolePill", new Vector2(0f, 1f), new Vector2(178f, -14f), new Vector2(210f, 40f),
                    RarityBadgeColor(def.Rarity), $"{SimBalance.RarityNames[rarIdx]} · {def.RoleTag}", 26);
                rolePill.pivot = new Vector2(0f, 1f);

                int skPwDelta = owned ? _session.PreviewHeroSkillUpgradePowerDelta(bookId) : 0;
                float multPct = def.DamageMult * (1f + (lv - 1) * 0.14f) * (1f + (Math.Max(1, star) - 1) * 0.18f) * 100f;
                string feelSummary = $"<color=#8A320C>体感：{def.FeelLine}</color>";
                string statLine = $"冷却 {def.Cooldown:0.#}秒 · 威能 {multPct:0}% · 图鉴永久 攻+{cAtk} 血+{cHp} 技+{cSd * 100f:0.#}%";
                string nextLine = !owned
                    ? "尚未习得（点下方【实机试招】即可抢先体验全屏特效！）"
                    : (lv >= 20
                        ? "已满级 Lv.20 · 藏经阁重复秘籍继续自动升星"
                        : (skPwDelta > 0
                            ? $"升至 Lv.{lv + 1}（耗 {skCost} 卷）：威能+14% · 预计战力 <color=#147A38>+{skPwDelta:N0}</color>"
                            : $"升至 Lv.{lv + 1}（耗 {skCost} 卷）：威能+14%"));
                var tRt = UiTokens.MakeRect("Txt", top, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(178f, 12f), new Vector2(-194f, 142f));
                tRt.pivot = new Vector2(0f, 0f);
                UiTokens.AddText(tRt, $"{feelSummary}\n{statLine}\n<color=#5C4730>{nextLine}</color>", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.18f;

                if (!string.IsNullOrEmpty(_martialFeedbackMsg))
                {
                    var tipRt = UiTokens.MakeRect("DetailFeedback", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(892f, 48f));
                    UiTokens.AddImage(tipRt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.06f, 0.94f));
                    UiTokens.AddText(UiTokens.MakeStretch("T", tipRt, 14f, 2f, 14f, 2f), $"★ {_martialFeedbackMsg}", 26, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
                }

                AddSectionHeader(body, -234f, "三枚视觉变身符文（0 消耗自由切换 · 战场特效同步变色/增段！）");
                for (int r = 0; r < 3; r++)
                {
                    int rIdx = r;
                    var rDef = SkillAndTalentConfig.GetHeroSkillRune(bookId, r);
                    bool eq = curRune == r;
                    string specTag = SkillAndTalentConfig.SpecNames[Mathf.Clamp(rDef.RecommendedSpec, 0, 2)];

                    var rCard = UiTokens.MakeRect($"RCard_{r}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(-298f + r * 298f, -282f), new Vector2(286f, 452f));
                    UiTokens.AddImage(rCard, UiTokens.UiSprite("ui_parchment_card"), eq ? ArtLib.Hex("FFF1C4") : Color.white);

                    UiTokens.AddIcon(rCard, "Cr", UiTokens.UiSprite($"ic_crystal_{r + 1}"), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(76f, 76f));
                    UiTokens.AddText(UiTokens.MakeRect("Nm", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -94f), new Vector2(268f, 40f)),
                        rDef.Name, 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                    // 视觉形态色条（用符文真实色渲染！）
                    var visPill = UiTokens.MakeColoredPill(rCard, "VisTag", new Vector2(0.5f, 1f), new Vector2(0f, -138f), new Vector2(252f, 38f),
                        Color.Lerp(ArtLib.Hex(rDef.TintHex), new Color(0.14f, 0.10f, 0.08f), 0.45f), rDef.VisualTag, 26);
                    visPill.pivot = new Vector2(0.5f, 1f);

                    UiTokens.AddText(UiTokens.MakeRect("Ds", rCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -184f), new Vector2(266f, 108f)),
                        $"{rDef.Desc}\n<color=#1D7A36>推荐配【{specTag}】</color>", 26, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true).lineSpacing = 1.18f;

                    UiTokens.MakeComicButton(rCard, "UseBtn", new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(248f, 62f),
                        !owned ? "未习得" : (eq ? "✓ 使用中" : "0耗切换"),
                        (!owned || eq) ? UiBtnStyle.Stone : UiBtnStyle.Jade, 26, () =>
                        {
                            if (!owned)
                            {
                                _martialFeedbackMsg = $"尚未习得【{def.Name}】，但可直接点下方【试招此形态】看实战特效！";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenHeroSkillDetailModal(bookId);
                                return;
                            }
                            if (eq) return;
                            if (_session.SetHeroSkillRune(bookId, rIdx))
                            {
                                _martialFeedbackMsg = $"已切换【{rDef.Name}】（{rDef.VisualTag} · {rDef.Desc}）！";
                                ProceduralSfx.I?.Play("equip", 0.65f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Martial);
                                OpenHeroSkillDetailModal(bookId);
                            }
                        }, true);

                    UiTokens.MakeComicButton(rCard, "TryRuneBtn", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(248f, 60f),
                        "试招此形态", UiBtnStyle.Gold, 26, () =>
                        {
                            ProceduralSfx.I?.Play("slash_heavy", 0.72f);
                            OnRequestLiveSkillTrial?.Invoke(bookId, rIdx, 0);
                        }, true);
                }

                // 底部三键：左「实机试招」 / 中「装入第N槽 or 去藏经阁」 / 右「升级技能 (+战力)」
                UiTokens.MakeComicButton(body, "ModalTrialBtn", new Vector2(0.5f, 0f), new Vector2(-302f, 16f), new Vector2(280f, 88f),
                    "实机试招", UiBtnStyle.Jade, 28, () =>
                    {
                        ProceduralSfx.I?.Play("slash_heavy", 0.78f);
                        OnRequestLiveSkillTrial?.Invoke(bookId, curRune, 0);
                    }, true);

                if (!owned)
                {
                    UiTokens.MakeComicButton(body, "ModalGoDrawBtn", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(288f, 88f),
                        "去藏经阁参悟", UiBtnStyle.Crimson, 28, () =>
                        {
                            HideSubModal();
                            _martialTab = 2;
                            RebuildContent(DrawerKind.Martial);
                        }, true);
                }
                else
                {
                    string eqLbl = eqSlot == _selectedSkillSlotIdx ? $"✓ 已在槽{eqSlot + 1}" : $"装入第{_selectedSkillSlotIdx + 1}槽";
                    UiTokens.MakeComicButton(body, "ModalEquipBtn", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(288f, 88f),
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
                }

                bool canUp = owned && lv < 20 && scrolls >= skCost;
                string upLbl = !owned ? "待习得" : (lv >= 20 ? "已满级" : $"升级 ({skCost}卷)");
                UiTokens.MakeComicButton(body, "UpSkill", new Vector2(0.5f, 0f), new Vector2(302f, 16f), new Vector2(280f, 88f),
                    upLbl, canUp ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                    {
                        if (!owned)
                        {
                            _martialFeedbackMsg = $"请先在【藏经阁】领悟【{def.Name}】后再升级！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenHeroSkillDetailModal(bookId);
                            return;
                        }
                        if (lv >= 20)
                        {
                            _martialFeedbackMsg = $"【{def.Name}】已满级 Lv.20！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenHeroSkillDetailModal(bookId);
                            return;
                        }
                        int pBefore = _session.Battle.Stats.TotalPower;
                        if (_session.TryUpgradeHeroSkill(bookId))
                        {
                            int pGain = Math.Max(0, _session.Battle.Stats.TotalPower - pBefore);
                            _martialFeedbackMsg = pGain > 0
                                ? $"【{def.Name}】升至 Lv.{lv + 1} · 战力 +{UiTokens.FormatCompactNum(pGain)}！"
                                : $"【{def.Name}】升至 Lv.{lv + 1}！战斗技能威能 +14%";
                            ProceduralSfx.I?.Play("levelup", 0.78f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenHeroSkillDetailModal(bookId);
                        }
                        else
                        {
                            _martialFeedbackMsg = $"残卷不足（需 {skCost} 卷，当前 {scrolls}）· 无尽剑塔与主线可获！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenHeroSkillDetailModal(bookId);
                        }
                    }, true);
            });
        }

        // ==================== 页签 1：流派心法（战斗爽感横幅 + 一键配齐神技 + 纯被动树 + 经脉赐福弹窗） ====================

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

            // 1. 顶部 3 枚流派浏览页签（点击仅预览，绝不偷切流派！）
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
                        : $"正在预览【{SkillAndTalentConfig.SpecNames[spec]}】（{SkillAndTalentConfig.SpecFeelLines[spec]}）· 点左下【启用】生效";
                    ProceduralSfx.I?.Play("click", 0.50f);
                    RebuildContent(DrawerKind.Martial);
                });
            }

            // 2. 流派「战斗爽感」说明卡（左）+ 整齐并排「经脉赐福 / 总属性 / 方案」3 枚工具章（右）
            var mechCard = UiTokens.MakeRect("SpecMechCard", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-156f, -82f), new Vector2(686f, 104f));
            Color cardTint = viewSpec == 0 ? new Color(0.28f, 0.14f, 0.08f, 0.94f)
                           : viewSpec == 1 ? new Color(0.08f, 0.22f, 0.27f, 0.94f)
                           : new Color(0.24f, 0.19f, 0.08f, 0.94f);
            UiTokens.AddImage(mechCard, UiTokens.UiSprite("ui_res_ribbon"), cardTint);

            var mechTitleRt = UiTokens.MakeRect("MechTitle", mechCard, new Vector2(0f, 1f), new Vector2(0.56f, 1f), new Vector2(14f, -8f), new Vector2(-6f, 36f));
            mechTitleRt.pivot = new Vector2(0f, 1f);
            string statePrefix = viewingActive ? "★ " : "☆ 预览·";
            UiTokens.AddText(mechTitleRt, $"{statePrefix}{SkillAndTalentConfig.SpecMechanicTitles[viewSpec]}", 26,
                viewSpec == 1 ? ArtLib.Hex("86F8FF") : ArtLib.Hex("FFE282"), TextAnchor.MiddleLeft, true, true);

            var counterPill = UiTokens.MakeRect("CounterTag", mechCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -6f), new Vector2(268f, 36f));
            counterPill.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(counterPill, UiTokens.UiSprite("ui_bar_frame"),
                viewSpec == 0 ? ArtLib.Hex("9E3219") : (viewSpec == 1 ? ArtLib.Hex("196A7A") : ArtLib.Hex("8A6618")));
            UiTokens.AddText(counterPill, SkillAndTalentConfig.SpecCounterTags[viewSpec], 26, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            var mechDescRt = UiTokens.MakeRect("MechDesc", mechCard, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 8f), new Vector2(-24f, 46f));
            mechDescRt.pivot = new Vector2(0f, 0f);
            UiTokens.AddText(mechDescRt, SkillAndTalentConfig.SpecFeelLines[viewSpec], 26, ArtLib.Hex("FFF6E0"), TextAnchor.MiddleLeft, false, true);

            int freeBless = _session.GetFreeBlessingPoints();
            var blessToolRt = BuildTalentTopToolBtn("MeridianBlessBtn", 242f, -82f, "ic_stat_0", freeBless > 0 ? $"赐福+{freeBless}" : "经脉", OpenMeridianBlessingModal);
            if (freeBless >= 3)
                UiTokens.MakeRedDot(blessToolRt, new Vector2(-4f, -4f), 20f, startActive: true);
            BuildTalentTopToolBtn("TotalStatsBtn", 344f, -82f, "ui_round_stats_btn", "总属性", OpenTotalStatsModal);
            BuildTalentTopToolBtn("PresetBtn", 446f, -82f, "ui_round_preset_btn", "方案", OpenBuildPresetModal);

            // 2.5 规则一句通 + 右侧【一键配齐神技+符文】快捷钮
            bool hasFb = !string.IsNullOrEmpty(_martialFeedbackMsg);
            var ruleBar = UiTokens.MakeRect("TalentRuleBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -191f), new Vector2(996f, 52f));
            UiTokens.AddImage(ruleBar, UiTokens.UiSprite("ui_res_ribbon"),
                hasFb ? new Color(0.32f, 0.16f, 0.06f, 0.94f)
                      : (viewingActive ? new Color(0.11f, 0.09f, 0.06f, 0.90f) : new Color(0.14f, 0.24f, 0.30f, 0.94f)));
            string ruleText = hasFb
                ? $"★ {_martialFeedbackMsg}"
                : (viewingActive
                    ? "主修 100% 生效 · 另两系 20% 永久常驻"
                    : $"预览【{SkillAndTalentConfig.SpecNames[viewSpec]}】中 · 点左下【启用】生效");
            var ruleTxtRt = UiTokens.MakeRect("T", ruleBar, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(16f, 0f), new Vector2(-262f, 44f));
            ruleTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(ruleTxtRt, ruleText, 26,
                hasFb ? ArtLib.Hex("FFE680") : (viewingActive ? ArtLib.Hex("EFE5CE") : ArtLib.Hex("B8F5FF")),
                TextAnchor.MiddleLeft, true, true);

            UiTokens.MakeComicButton(ruleBar, "ApplyBestBuildBtn", new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(236f, 42f),
                $"配齐【{SkillAndTalentConfig.SpecNames[viewSpec]}】技", UiBtnStyle.Jade, 26, () =>
                {
                    if (_session.Profile.ActiveSpecIndex != viewSpec)
                        _session.SwitchActiveSpec(viewSpec);
                    _session.ApplyBestBuildForSpec(viewSpec, out int sc, out int rc);
                    _martialFeedbackMsg = $"已启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】并配齐推荐神技({sc}招)+符文({rc}枚)！";
                    ProceduralSfx.I?.Play("levelup", 0.80f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Martial);
                }, true);

            // 3. 100% 纯粹被动心法星图
            var graphRoot = UiTokens.MakeStretch("TalentGraph", _fullBody, 16f, 248f, 16f, 248f);
            var stageBg = UiTokens.MakeStretch("StageShade", graphRoot, 0f, 0f, 0f, 0f);
            UiTokens.AddImage(stageBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.08f, 0.06f, 0.04f, 0.42f));

            Vector2[] pos =
            {
                new Vector2(-264f,  372f),
                new Vector2( 264f,  372f),
                new Vector2(-184f,  190f),
                new Vector2(   0f,  372f),
                new Vector2( 184f,  190f),
                new Vector2(-264f,    8f),
                new Vector2( 264f,    8f),
                new Vector2(   0f,    8f),
                new Vector2(-264f, -174f),
                new Vector2(   0f, -346f),
                new Vector2( 264f, -174f),
                new Vector2(   0f, -174f),
            };

            string[] tierLabels = { "一重\n根基", "二重\n淬炼", "三重\n觉醒", "四重\n宗师" };
            float[] tierYs = { 372f, 190f, 8f, -174f };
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
                        keystoneTags[kOrder], 26, ArtLib.Hex("FFE692"), TextAnchor.MiddleCenter, true, true);

                    var lvPill = UiTokens.MakeRect("LvPill", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -6f), new Vector2(106f, 34f));
                    UiTokens.AddImage(lvPill, UiTokens.UiSprite("ui_bar_frame"), learned ? ArtLib.Hex("704614") : new Color(0.14f, 0.10f, 0.07f, 0.94f));
                    UiTokens.AddText(lvPill, max ? "满级" : $"{lv}/{def.MaxLevel}", 26, learned ? ArtLib.Hex("FFE98A") : ArtLib.Hex("EFE6D2"), TextAnchor.MiddleCenter, true, true);

                    UiTokens.AddText(UiTokens.MakeRect("Name", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -38f), new Vector2(180f, 32f)),
                        cleanName, 26, selected ? ArtLib.Hex("FFE97A") : ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnClickTalentNode(localIdx, gIdx));
                }
                else
                {
                    var nodeRt = UiTokens.MakeRect($"HexNode_{i}", graphRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos[i], new Vector2(108f, 114f));
                    if (selected)
                    {
                        var selRing = UiTokens.MakeRect("SelRing", nodeRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(132f, 132f));
                        UiTokens.AddImage(selRing, ArtLib.CircleRing, ArtLib.Hex("FFE26A"), false, Image.Type.Simple);
                    }
                    UiTokens.AddImage(UiTokens.MakeStretch("Hex", nodeRt),
                        UiTokens.UiSprite(learned ? "ui_talent_hex_on" : "ui_talent_hex_off"), Color.white, true, Image.Type.Simple);
                    UiTokens.AddIcon(nodeRt, "Art", UiTokens.UiSprite($"talent_ic_{icIdx}"), new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(64f, 64f),
                        learned ? Color.white : new Color(0.84f, 0.80f, 0.74f, 0.96f));

                    var lvPill = UiTokens.MakeRect("LvPill", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -2f), new Vector2(96f, 34f));
                    UiTokens.AddImage(lvPill, UiTokens.UiSprite("ui_bar_frame"), learned ? ArtLib.Hex("6B4416") : new Color(0.14f, 0.10f, 0.07f, 0.94f));
                    UiTokens.AddText(lvPill, max ? "满级" : $"{lv}/{def.MaxLevel}", 26, learned ? ArtLib.Hex("FFE98A") : ArtLib.Hex("EFE6D2"), TextAnchor.MiddleCenter, true, true);

                    UiTokens.AddText(UiTokens.MakeRect("Name", nodeRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -34f), new Vector2(168f, 30f)),
                        cleanName, 26, selected ? ArtLib.Hex("FFE97A") : ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

                    nodeRt.gameObject.AddComponent<UiPressScale>();
                    nodeRt.gameObject.AddComponent<Button>().onClick.AddListener(() => OnClickTalentNode(localIdx, gIdx));
                }
            }

            // 4. 选中节点实时属性洞察条
            int selGlobal = baseIdx + selLocal;
            var selDef = SkillAndTalentConfig.TalentNodes[selGlobal];
            int selLv = _session.Profile.TalentNodeLevels[selGlobal];
            int selCost = SkillAndTalentConfig.GetTalentNodeScrollCost(selDef, selLv);
            bool selMax = selLv >= selDef.MaxLevel;
            bool selCan = !selMax && scrolls >= selCost;
            string selName = selDef.Name.TrimStart('★');

            var inspectBar = UiTokens.MakeRect("TalentInspectBar", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 114f), new Vector2(996f, 122f));
            UiTokens.AddImage(inspectBar, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            var insTxtRt = UiTokens.MakeRect("InsTxt", inspectBar, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 0f), new Vector2(-282f, 108f));
            insTxtRt.pivot = new Vector2(0f, 0.5f);
            string curBonusStr = FormatTalentTotalBonus(selDef, selLv);
            string scopeHint = viewingActive ? "主修 100% 生效" : "未启用系 20% 常驻";
            string subDesc = selMax
                ? $"当前：{curBonusStr}（已满级 · {scopeHint}）"
                : $"当前：{curBonusStr}  ·  每级 {selDef.Desc}（{scopeHint}）";
            UiTokens.AddText(insTxtRt, $"【{selName}】Lv.{selLv}/{selDef.MaxLevel}\n<size=26><color=#5B452F>{subDesc}</color></size>",
                27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.18f;

            string selBtnLbl = selMax ? "已满级" : $"升级 ({selCost}卷)";
            UiTokens.MakeComicButton(inspectBar, "UpgradeSelNodeBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(236f, 82f),
                selBtnLbl, selCan ? UiBtnStyle.Gold : UiBtnStyle.Stone, 27, () => TryUpgradeNodeAndRefresh(selGlobal), true);

            // 5. 底部双主控钮：左「启用【XX】流派」+ 右「一键升级本系」
            if (!viewingActive)
            {
                int swDelta = _session.PreviewSpecSwitchPowerDelta(viewSpec);
                string enableLbl = swDelta > 0
                    ? $"启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】(+{UiTokens.FormatCompactNum(swDelta)})"
                    : $"启用【{SkillAndTalentConfig.SpecNames[viewSpec]}】流派";
                UiTokens.MakeComicButton(_fullBody, "EnableSpecBtn", new Vector2(0.5f, 0f), new Vector2(-222f, 12f), new Vector2(414f, 92f),
                    enableLbl, UiBtnStyle.Gold, 28, () =>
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
                    $"✓ 当前生效 · {SkillAndTalentConfig.SpecNames[activeSpec]}", UiBtnStyle.Jade, 28, () =>
                    {
                        _martialFeedbackMsg = $"【{SkillAndTalentConfig.SpecNames[activeSpec]}】正在战斗中生效 · 点顶部另两系可预览后启用";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Martial);
                    }, true);
            }

            bool canAnyInView = _session.CanUpgradeAnyNodeInSpec(viewSpec, out int cheapestCost, out bool allMaxed);
            string oneKeyLbl = allMaxed ? "本系已满级" : (canAnyInView ? $"一键升级 ({scrolls}卷)" : $"残卷不足 (需{cheapestCost}卷)");
            var oneKeyBtn = UiTokens.MakeComicButton(_fullBody, "OneKeyUpgrade", new Vector2(0.5f, 0f), new Vector2(222f, 12f), new Vector2(414f, 92f),
                oneKeyLbl, canAnyInView ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                {
                    if (allMaxed)
                    {
                        _martialFeedbackMsg = $"【{SkillAndTalentConfig.SpecNames[viewSpec]}】12 项心法已圆满！可切另两系修习 20% 常驻加成";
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

        RectTransform BuildTalentTopToolBtn(string name, float x, float y, string iconKey, string label, Action onClick)
        {
            var rt = UiTokens.MakeRect(name, _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(96f, 104f));
            UiTokens.AddImage(rt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.18f, 0.13f, 0.08f, 0.90f), true);
            UiTokens.AddIcon(rt, "Ic", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(54f, 54f));
            var lblRt = UiTokens.MakeRect("L", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(94f, 34f));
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

        // ==================== 页签 2：藏经阁（15 招神技秘籍参悟 + 符文突破 + 神话绝学免费试招！） ====================

        void BuildMartialTomePavilionTab(int scrolls, int jade)
        {
            int freeLeft = _session.Profile.DailyFreeEngravingLeft;
            int epicPityLeft = Math.Max(1, 10 - _session.Profile.SkillGachaPityEpic);
            int legPityLeft = Math.Max(1, 30 - _session.Profile.SkillGachaPityLeg);
            _session.GetHeroSkillCodexTotals(out int ownedCnt, out int codexAtk, out int codexHp, out float codexSd);

            // 1. 顶部藏经阁神话绝学主视觉舞台（1012 × 540，内嵌 2 尊神话神技圆章 + 1 键实机试招！）
            var stage = UiTokens.MakeRect("TomeStage", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(1012f, 540f));
            UiTokens.AddImage(stage, UiTokens.UiSprite("ui_slot_frame"), Color.white);
            var bgClip = UiTokens.MakeStretch("BgClip", stage, 6f, 6f, 6f, 6f);
            bgClip.gameObject.AddComponent<RectMask2D>();
            var bgRt = UiTokens.MakeRect("Bg", bgClip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(1000f, 1630f));
            UiTokens.AddImage(bgRt, UiTokens.UiSprite("ui_engraving_altar_bg"), new Color(0.88f, 0.84f, 0.78f, 1f), false, Image.Type.Simple);

            var topBanner = UiTokens.MakeRect("PavilionBanner", stage, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(960f, 88f));
            UiTokens.AddImage(topBanner, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.08f, 0.06f, 0.92f));
            UiTokens.AddText(UiTokens.MakeRect("T1", topBanner, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(920f, 40f)),
                "藏经阁参悟 · 领悟 15 招稀世神技，重复自动升星(1★→5★)当场涨战力！", 26, ArtLib.Hex("FFE98A"), TextAnchor.MiddleCenter, true, true);
            UiTokens.AddText(UiTokens.MakeRect("T2", topBanner, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(920f, 36f)),
                $"再抽 {epicPityLeft} 次必出【史诗+神技】   ·   再抽 {legPityLeft} 次必出【传说/神话绝学】", 26, ArtLib.Hex("8CEFFF"), TextAnchor.MiddleCenter, true, true);

            // 左右双神话绝学展台卡：诛仙太古剑 (14) & 焚天陨星坠 (13)
            int[] featuredIds = { 14, 13 };
            for (int f = 0; f < 2; f++)
            {
                int fBookId = featuredIds[f];
                var fDef = SkillAndTalentConfig.GetHeroSkill(fBookId);
                bool fOwned = _session.IsHeroSkillOwned(fBookId);
                int fStar = _session.GetHeroSkillStar(fBookId);
                float fx = f == 0 ? -242f : 242f;

                var fCard = UiTokens.MakeRect($"MythicShowcase_{fBookId}", stage, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(fx, 18f), new Vector2(462f, 406f));
                UiTokens.AddImage(fCard, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.07f, 0.88f), true);

                var tag = UiTokens.MakeColoredPill(fCard, "MythTag", new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(214f, 36f),
                    ArtLib.Hex("B82028"), fOwned ? $"神话绝学 · {FormatStars(fStar)}" : "神话绝学 · 抢先试招", 26);
                tag.pivot = new Vector2(0.5f, 1f);

                var glow = UiTokens.MakeRect("Halo", fCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(182f, 182f));
                UiTokens.AddImage(glow, ArtLib.CircleSoft, new Color(1f, 0.72f, 0.24f, 0.42f), false, Image.Type.Simple);
                var sp = ArtLib.Load(fDef.IconKey);
                if (sp != null)
                    UiTokens.AddIcon(fCard, "Medallion", sp, new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(148f, 148f)).preserveAspect = true;

                UiTokens.AddText(UiTokens.MakeRect("Nm", fCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 142f), new Vector2(436f, 40f)),
                    fDef.Name, 30, ArtLib.Hex("FFE678"), TextAnchor.MiddleCenter, true, true);
                UiTokens.AddText(UiTokens.MakeRect("Feel", fCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(424f, 56f)),
                    fDef.FeelLine, 26, ArtLib.Hex("F5EBDC"), TextAnchor.MiddleCenter, true, false).lineSpacing = 1.12f;

                UiTokens.MakeComicButton(fCard, $"TryMythic_{fBookId}", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(320f, 62f),
                    $"实机试招 · {fDef.Name}", UiBtnStyle.Gold, 26, () =>
                    {
                        ProceduralSfx.I?.Play("cleave", 0.85f);
                        OnRequestLiveSkillTrial?.Invoke(fBookId, 0, 2);
                    }, true);
            }

            // 2. 中段图鉴收集收益 + 实时抽卡回执卡（1012 × 214）
            var statCard = UiTokens.MakeRect("TomeCodexCard", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -562f), new Vector2(1012f, 214f));
            UiTokens.AddImage(statCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);

            int totalRuneLv = 0;
            for (int r = 0; r < 15; r++) totalRuneLv += Math.Max(1, _session.Profile.RuneLevels[r]) - 1;

            string fbLine = !string.IsNullOrEmpty(_martialFeedbackMsg)
                ? $"<color=#146830>★ {_martialFeedbackMsg}</color>"
                : "<color=#7A4212>每次参悟必得神技秘籍/残页 + 附赠符文修为，集齐立即永久涨战！</color>";
            string codexLine = $"神技图鉴进度：{ownedCnt} / {SkillAndTalentConfig.TotalHeroSkills} 招（已累计参悟 {_session.Profile.TotalSkillDraws} 次）";
            string bonusLine = $"全图鉴永久加成：攻击 +{codexAtk + totalRuneLv * 18}   ·   气血 +{codexHp + totalRuneLv * 105}   ·   技能增伤 +{(codexSd * 100f + totalRuneLv * 0.9f):0.#}%";
            UiTokens.AddText(UiTokens.MakeStretch("Txt", statCard, 24f, 14f, 24f, 14f),
                $"{fbLine}\n\n{codexLine}\n<color=#5A442E>{bonusLine}</color>",
                26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true).lineSpacing = 1.24f;

            // 3. 跳过结算弹窗（极速连抽）复选行（显式 raycast=true 底图，0 死点！）
            var skipRow = UiTokens.MakeRect("SkipRow", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 134f), new Vector2(440f, 64f));
            UiTokens.AddImage(skipRow, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.07f, 0.92f), true);
            UiTokens.AddIcon(skipRow, "Cb", UiTokens.UiSprite(_session.Profile.SkipEngravingAnim ? "ui_checkbox_on" : "ui_checkbox_off"),
                new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(44f, 44f));
            var skipTxt = UiTokens.AddText(UiTokens.MakeRect("T", skipRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(74f, 0f), new Vector2(-80f, 48f)),
                "跳过结算弹窗（极速连抽）", 26, ArtLib.Hex("FFF3D6"), TextAnchor.MiddleLeft, true, true);
            skipTxt.rectTransform.pivot = new Vector2(0f, 0.5f);
            skipRow.gameObject.AddComponent<UiPressScale>();
            skipRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _session.Profile.SkipEngravingAnim = !_session.Profile.SkipEngravingAnim;
                _session.SaveDirty = true;
                ProceduralSfx.I?.Play("click", 0.45f);
                RebuildContent(DrawerKind.Martial);
            });

            // 4. 底部双参悟大钮（单次免费/2卷30玉 + 十连必出史诗+）
            bool canOne = freeLeft > 0 || scrolls >= 2 || jade >= 30;
            string oneLbl = freeLeft > 0 ? $"免费参悟 ({freeLeft}/2)" : (scrolls >= 2 ? "参悟 1 次 (2残卷)" : "参悟 1 次 (30灵玉)");
            var oneBtn = UiTokens.MakeComicButton(_fullBody, "TomeDraw1", new Vector2(0.5f, 0f), new Vector2(-248f, 16f), new Vector2(474f, 102f),
                oneLbl, canOne ? (freeLeft > 0 ? UiBtnStyle.Gold : UiBtnStyle.Jade) : UiBtnStyle.Stone, 28,
                () => ExecuteSkillTomeDraw(tenPull: false, useFree: freeLeft > 0), true);
            if (freeLeft > 0)
                UiTokens.MakeRedDot(oneBtn.GetComponent<RectTransform>(), new Vector2(-10f, -10f), 26f, startActive: true);

            bool canTen = scrolls >= 18 || jade >= 260;
            string tenLbl = scrolls >= 18 ? "十连参悟 (18残卷·必出史诗+)" : "十连参悟 (260灵玉·必出史诗+)";
            UiTokens.MakeComicButton(_fullBody, "TomeDraw10", new Vector2(0.5f, 0f), new Vector2(248f, 16f), new Vector2(474f, 102f),
                tenLbl, canTen ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 26,
                () => ExecuteSkillTomeDraw(tenPull: true, useFree: false), true);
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
                if (newUnlocks > 0) parts.Add($"新领悟 {newUnlocks} 招神技");
                if (starsGained > 0) parts.Add($"自动升星 +{starsGained}★");
                if (runeLvs > 0) parts.Add($"符文 +{runeLvs}级");
                if (pwDelta > 0) parts.Add($"战力 +{UiTokens.FormatCompactNum(pwDelta)}");
                _martialFeedbackMsg = parts.Count > 0 ? string.Join(" · ", parts) + "！" : $"参悟 {drops.Count} 本神技残页已入库！";

                RebuildContent(DrawerKind.Martial);
                if (_session.Profile.SkipEngravingAnim)
                    return;
                OpenSkillTomeResultModal(drops, newUnlocks, starsGained, runeLvs, pwDelta);
            }
            else
            {
                _martialFeedbackMsg = tenPull
                    ? "十连参悟需 18 心法残卷或 260 灵玉 · 每日免费 2 次参悟别错过！"
                    : "参悟需 2 心法残卷或 30 灵玉 · 推关、签到与无尽剑塔均可海量获取！";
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

            ShowSubModal("藏经阁参悟 · 神技秘籍结算", 964f, drops.Count > 1 ? 1080f : 690f, body =>
            {
                var sumBar = UiTokens.MakeRect("TomeResultSum", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(892f, 68f));
                UiTokens.AddImage(sumBar, UiTokens.UiSprite("ui_res_ribbon"),
                    powerDelta > 0 ? new Color(0.11f, 0.30f, 0.17f, 0.96f) : new Color(0.18f, 0.13f, 0.08f, 0.95f));
                string sumText = powerDelta > 0
                    ? $"★ 新习得 {newUnlocks} 招 · 升星 +{starsGained}★ · 符文 +{runeLvs}级 · 战力实涨 +{UiTokens.FormatCompactNum(powerDelta)}！"
                    : "★ 神技残页已累计入库 · 集满残页自动升星暴涨战力！";
                UiTokens.AddText(sumBar, sumText, 26,
                    powerDelta > 0 ? ArtLib.Hex("B8FFD0") : ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

                int cols = drops.Count == 1 ? 1 : 4;
                float cellW = 212f, cellH = 236f, gapX = 12f, gapY = 12f;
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
                    float y = -88f - row * (cellH + gapY);

                    var card = UiTokens.MakeRect($"TomeDrop_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(cellW, cellH));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), (d.IsNewUnlock || d.StarsGained > 0) ? ArtLib.Hex("FFF2C8") : Color.white, true);
                    int capturedId = d.SkillBookId;
                    card.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        ProceduralSfx.I?.Play("click", 0.5f);
                        OpenHeroSkillDetailModal(capturedId);
                    });

                    var box = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(106f, 106f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), ArtLib.CircleSoft, UiTokens.RaritySlotColors[rIdx], false, Image.Type.Simple);
                    var sp = ArtLib.Load(sDef.IconKey);
                    if (sp != null) UiTokens.AddIcon(box, "Sp", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(98f, 98f)).preserveAspect = true;

                    if (d.IsNewUnlock)
                    {
                        var b = UiTokens.MakeColoredPill(card, "NewTag", new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(100f, 34f),
                            ArtLib.Hex("B82028"), "★新招", 26);
                        b.pivot = new Vector2(1f, 1f);
                    }
                    else if (d.StarsGained > 0)
                    {
                        var b = UiTokens.MakeColoredPill(card, "StarTag", new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(104f, 34f),
                            ArtLib.Hex("1D8E46"), $"↑{d.NewStar}★", 26);
                        b.pivot = new Vector2(1f, 1f);
                    }

                    UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(200f, 38f)),
                        sDef.Name, 26, UiTokens.RarityTextOnPaper[rIdx], TextAnchor.MiddleCenter, false, true);
                    string amtStr = d.IsNewUnlock ? $"【{SimBalance.RarityNames[rIdx]}】解锁！" : (d.StarsGained > 0 ? $"残页×{d.ShardsGained} 升星" : $"残页 ×{d.ShardsGained}");
                    UiTokens.AddText(UiTokens.MakeRect("Amt", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(200f, 38f)),
                        amtStr, 26, (d.IsNewUnlock || d.StarsGained > 0) ? ArtLib.Hex("145C2B") : UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                }

                // 底部三钮：左「实机试招最佳神技」 / 中「去装配上阵」 / 右「收入囊中」
                UiTokens.MakeComicButton(body, "TryBestDropBtn", new Vector2(0.5f, 0f), new Vector2(-302f, 18f), new Vector2(284f, 88f),
                    $"试招·{bestDef.Name}", UiBtnStyle.Jade, 26, () =>
                    {
                        ProceduralSfx.I?.Play("slash_heavy", 0.80f);
                        OnRequestLiveSkillTrial?.Invoke(bestBookId, _session.GetHeroSkillRuneIndex(bestBookId), 0);
                    }, true);

                UiTokens.MakeComicButton(body, "GoEquipBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(284f, 88f),
                    "去神技装配", UiBtnStyle.Gold, 28, () =>
                    {
                        HideSubModal();
                        _martialTab = 0;
                        RebuildContent(DrawerKind.Martial);
                    }, true);

                UiTokens.MakeComicButton(body, "OkBtn", new Vector2(0.5f, 0f), new Vector2(302f, 18f), new Vector2(284f, 88f),
                    "收 入 囊 中", UiBtnStyle.Crimson, 28, HideSubModal, true);
            });
        }

        // ==================== 经脉赐福独立弹窗（收纳入流派心法右上，保持全功能零缩水！） ====================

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

            ShowSubModal($"经脉赐福 · 剩余 {remain} 点（0 耗随时重置）", 968f, 1140f, body =>
            {
                var hdr = UiTokens.MakeRect("BlessHdr", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(900f, 86f));
                UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                var hTxt = UiTokens.MakeRect("Txt", hdr, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(640f, 72f));
                hTxt.pivot = new Vector2(0f, 0.5f);
                string subLine = !string.IsNullOrEmpty(_martialFeedbackMsg)
                    ? $"<color=#145C2B>★ {_martialFeedbackMsg}</color>"
                    : "<color=#624A32>升级 +3 · 渡劫 +5 · 可按流派一键配点</color>";
                UiTokens.AddText(hTxt, $"总赐福点 {_session.GetTotalBlessingPoints()} · 剩余 {remain}\n<size=26>{subLine}</size>",
                    26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                bool canReset = _session.GetSpentBlessingPoints() > 0 || pendingSum > 0;
                UiTokens.MakeComicButton(hdr, "ResetBtn", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(198f, 66f),
                    "免费重置", canReset ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 26, () =>
                    {
                        if (!canReset)
                        {
                            _martialFeedbackMsg = "尚未分配任何赐福点，无需重置";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenMeridianBlessingModal();
                            return;
                        }
                        ClearPendingBless();
                        _session.TryResetBlessingPoints();
                        _martialFeedbackMsg = "已免费返还全部经脉赐福点！";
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
                    float y = -102f - i * 96f;

                    var row = UiTokens.MakeRect($"BlessRow_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(900f, 88f));
                    UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), add > 0 ? ArtLib.Hex("FFF1C6") : Color.white);
                    var icBox = UiTokens.MakeRect("IcBox", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(68f, 68f));
                    icBox.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[i % 5 + 1]);
                    UiTokens.AddIcon(icBox, "Ic", UiTokens.UiSprite($"ic_stat_{i}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                    var nRt = UiTokens.MakeRect("Nm", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(438f, 76f));
                    nRt.pivot = new Vector2(0f, 0.5f);
                    string addSuffix = add > 0 ? $" <color=#1E8838>(+{add})</color>" : "";
                    UiTokens.AddText(nRt, $"{GameSession.BlessingNames[i]} Lv.{cur}{addSuffix}  <size=26><color=#5B452F>({GameSession.BlessingPerPointLabels[i]}/点)</color></size>",
                        25, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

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
                                _martialFeedbackMsg = "剩余点数为 0 · 主角升级(+3)或境界渡劫(+5)获取";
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
                                _martialFeedbackMsg = "剩余点数为 0 · 主角升级(+3)或境界渡劫(+5)获取";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenMeridianBlessingModal();
                                return;
                            }
                            _pendingBless[idx]++;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenMeridianBlessingModal();
                        }, true);
                }

                // 底部双大钮
                UiTokens.MakeComicButton(body, "AutoBless", new Vector2(0.5f, 0f), new Vector2(-224f, 16f), new Vector2(428f, 88f),
                    remain > 0 ? $"一键【{specName}】加点 (+{remain})" : "已全部分配", remain > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 27, () =>
                    {
                        if (remain <= 0)
                        {
                            _martialFeedbackMsg = "暂无可用赐福点 · 主角升级(+3)或境界渡劫(+5)获取";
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
                            _martialFeedbackMsg = $"已按【{specName}】分配 +{totalApply} 点 · 战力 +{UiTokens.FormatCompactNum(pGain)}！";
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenMeridianBlessingModal();
                        }
                    }, true);

                int previewPwDelta = pendingSum > 0 ? _session.PreviewBlessingAllocationPowerDelta(_pendingBless) : 0;
                string confirmLbl = pendingSum > 0
                    ? (previewPwDelta > 0 ? $"确认 (+{pendingSum} · 战+{UiTokens.FormatCompactNum(previewPwDelta)})" : $"确认加点 (+{pendingSum})")
                    : "点上方 + 选点确认";
                UiTokens.MakeComicButton(body, "ConfirmBless", new Vector2(0.5f, 0f), new Vector2(224f, 16f), new Vector2(428f, 88f),
                    confirmLbl, pendingSum > 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 26, () =>
                    {
                        if (pendingSum <= 0)
                        {
                            _martialFeedbackMsg = remain > 0
                                ? "请先点上方【+ / +5】选属性，或直接点左侧【一键加点】"
                                : "暂无可用赐福点 · 主角升级(+3)或境界渡劫(+5)获取";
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
                            _martialFeedbackMsg = $"经脉赐福 +{applied} 点生效 · 战力 +{UiTokens.FormatCompactNum(pGain)}！";
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Martial);
                            OpenMeridianBlessingModal();
                        }
                    }, true);
            });
        }

        // ==================== 总属性面板 & 流派方案弹窗 & 兼容刻印入口 ====================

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
            ShowSubModal("武学流派方案（一键切心法+神技+符文）", 948f, 810f, body =>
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

                    string skSummary = "";
                    for (int s = 0; s < 5; s++)
                    {
                        int bid = Mathf.Clamp(_session.Profile.PresetSkillIds[idx * 5 + s], 0, SkillAndTalentConfig.TotalHeroSkills - 1);
                        skSummary += SkillAndTalentConfig.GetHeroSkill(bid).Name + (s < 4 ? " · " : "");
                    }
                    var tRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(600f, 174f));
                    tRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(tRt, $"{titles[p]}\n主修流派：【{SkillAndTalentConfig.SpecNames[spec]}】\n神技：{skSummary}", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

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

        // 兼容 STUDIO_TEST_HARNESS 旧接口：平滑桥接至藏经阁与符文结果窗
        void OpenRuneEngravingModal()
        {
            HideSubModal();
            _martialTab = 2;
            RebuildContent(DrawerKind.Martial);
        }

        void OpenEngravingResultModal(List<EngravingDrop> drops, int totalLevelsGained = 0, int powerDelta = 0)
        {
            if (drops == null || drops.Count == 0) return;
            ShowSubModal("符文突破结算", 956f, drops.Count > 1 ? 1020f : 640f, body =>
            {
                var sumBar = UiTokens.MakeRect("EngResultSum", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(880f, 68f));
                UiTokens.AddImage(sumBar, UiTokens.UiSprite("ui_res_ribbon"),
                    totalLevelsGained > 0 ? new Color(0.11f, 0.30f, 0.17f, 0.95f) : new Color(0.18f, 0.13f, 0.08f, 0.94f));
                string sumText = totalLevelsGained > 0
                    ? $"★ 自动突破 +{totalLevelsGained} 级符文 · 战力实涨 +{UiTokens.FormatCompactNum(powerDelta)}！（已永久生效）"
                    : "★ 符文碎片已入库 · 集满升级门槛将立即自动突破涨战力！";
                UiTokens.AddText(sumBar, sumText, 26,
                    totalLevelsGained > 0 ? ArtLib.Hex("B8FFD0") : ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

                UiTokens.MakeComicButton(body, "OkBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(420f, 90f),
                    "收 入 囊 中", UiBtnStyle.Gold, 32, HideSubModal, true);
            });
        }

        // ==================== 独立全屏：神兵锻造 · 12 槽位无损强化 ====================

        void BuildMartialEnhanceTab(int gold, int stones, DrawerKind rebuildDrawer = DrawerKind.SlotEnhance)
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
            UiTokens.AddText(titleRt, $"全身 12 槽强化 · 共鸣 {minLv}/{nextRes}（换装 100% 继承）", 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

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
                        RebuildContent(rebuildDrawer);
                    }
                    else
                    {
                        _martialFeedbackMsg = "铜钱或强化精铁不足 · 去【红晶矿洞/妖王悬赏】获取";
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
                float y = -138f - row * 324f;
                var card = UiTokens.MakeRect($"EnhCard_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(326f, 308f));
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
