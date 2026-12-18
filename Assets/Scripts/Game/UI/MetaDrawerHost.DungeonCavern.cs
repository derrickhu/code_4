using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 妖窟秘境 & 灵脉洞穴全高商业大厅（完全对标视频 2 0:00~0:31 & 1:22~1:26）：
    /// - 页签 0【秘境副本】：4 张宽幅手绘场景横幅大卡（dg_banner_0..3）+ 门票徽标 + 奖励预览图标 + 实机进本/一键扫荡！
    /// - 页签 1【灵脉探矿】：手绘幽碧灵脉溶洞场景（ui_cavern_bg）+ 探脉/打磨等级徽章 + 跳过动画 + 单探/一键探索！
    /// - 页签 2【灵晶打磨】：中央悬浮待打磨灵晶 + 0/40 打磨进度条 + 6 槽待磨队列 + 单磨/一键打磨共鸣！
    /// - 页签 3【灵阵共鸣】：5 座聚灵台位（青龙/玄武/白虎/朱雀/太极）+ 灵阵永久总属性汇总卡！
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        void BuildDungeonAndCavernHall()
        {
            var p = _session.Profile;
            string[] tabs = { "秘境副本", "灵脉探矿", "灵晶打磨", "灵阵共鸣" };
            string bgKey = _dungeonTab == 0 ? "ui_talent_bg" : "ui_cavern_bg";
            string resTxt = _dungeonTab == 0
                ? $"红晶 {UiTokens.FormatCompactNum(_session.GetCurrency(CurrencyType.ArcaneDust))} | 秘境令 {_session.GetCurrency(CurrencyType.DungeonTicket)} | 剑塔{p.EndlessTowerFloor + 1}层"
                : $"体力 {p.CavernStamina}/30 | 探脉Lv.{p.CavernLevel} | 打磨Lv.{p.PolishLevel}";
            SetFullHeader($"妖窟灵脉 · {tabs[_dungeonTab]}", _dungeonTab == 0 ? "badge_boss" : "ic_crystal_1", resTxt, bgKey, true);

            BuildBottomHexTabs(tabs, _dungeonTab, idx =>
            {
                _dungeonTab = idx;
                RebuildContent(DrawerKind.Dungeon);
            });

            switch (_dungeonTab)
            {
                case 0: BuildIllustratedDungeonBanners(); break;
                case 1: BuildCavernExploreTab(); break;
                case 2: BuildCavernPolishTab(); break;
                default: BuildCavernResonanceTab(); break;
            }
        }

        void UpdateDungeonLiveHeader()
        {
            if (_session == null || _txtFullRes == null) return;
            var p = _session.Profile;
            _txtFullRes.text = _dungeonTab == 0
                ? $"红晶 {UiTokens.FormatCompactNum(_session.GetCurrency(CurrencyType.ArcaneDust))} | 秘境令 {_session.GetCurrency(CurrencyType.DungeonTicket)} | 剑塔{p.EndlessTowerFloor + 1}层"
                : $"体力 {p.CavernStamina}/30 | 探脉Lv.{p.CavernLevel} | 打磨Lv.{p.PolishLevel}";
        }

        static Sprite GetDungeonBannerSprite(int idx)
        {
            return UiTokens.UiSprite($"dg_banner_{idx}");
        }

        // ==================== 页签 0：4 张宽幅手绘无重复 PVE 秘境横幅大卡 + 一键全扫减负！ ====================

        void BuildIllustratedDungeonBanners()
        {
            bool inDungeonNow = _session.Battle.Mode != BattleMode.MainCampaign && _session.Battle.Phase != BattlePhase.DungeonResult;
            int tickets = _session.GetCurrency(CurrencyType.DungeonTicket);
            int adTicketLeft = _session.GetDailyDungeonAdTicketLeft();
            int sweepableFree = _session.GetSweepableFreeDungeonCount();

            // 顶部清晰状态 + 一键全扫 + 纯 IAA 观影补令条（永不静默失败！高 72px，内嵌 58px 达标人体工学按钮）
            bool hasFeedback = !string.IsNullOrEmpty(_dungeonFeedbackMsg);
            var guideBar = UiTokens.MakeRect("DungGuideBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(1004f, 72f));
            UiTokens.AddImage(guideBar, UiTokens.UiSprite("ui_res_ribbon"),
                hasFeedback ? new Color(0.32f, 0.14f, 0.06f, 0.94f) : new Color(0.11f, 0.08f, 0.06f, 0.92f));

            float rightReserved = 24f;
            if (adTicketLeft > 0) rightReserved += 242f;
            if (sweepableFree > 0) rightReserved += 244f;

            string guideTxt = hasFeedback
                ? $"★ {_dungeonFeedbackMsg}"
                : (inDungeonNow
                    ? "★ 秘境激战中 · 点【返回战斗】继续"
                    : $"秘境令：{tickets} 枚 · 4 大秘境自由选层");
            var guideTxtRt = UiTokens.MakeRect("Txt", guideBar, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(20f, 0f), new Vector2(-(rightReserved + 20f), 54f));
            guideTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(guideTxtRt, guideTxt, 26,
                hasFeedback ? ArtLib.Hex("FFE680") : ArtLib.Hex("EFE6D5"), TextAnchor.MiddleLeft, true, true);

            if (sweepableFree > 0)
            {
                float sweepBtnX = adTicketLeft > 0 ? -256f : -12f;
                UiTokens.MakeComicButton(guideBar, "SweepAllFreeBtn", new Vector2(1f, 0.5f), new Vector2(sweepBtnX, 0f), new Vector2(234f, 58f),
                    $"一键全扫({sweepableFree})", UiBtnStyle.Gold, 26, () =>
                    {
                        if (_session.TrySweepAllClearedDungeons(out int cnt, out string msg))
                        {
                            _dungeonFeedbackMsg = msg;
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Dungeon);
                        }
                    }, true);
            }

            if (adTicketLeft > 0)
            {
                UiTokens.MakeComicButton(guideBar, "AdTicketBtn", new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(232f, 58f),
                    $"▶ 补秘境令({adTicketLeft})", UiBtnStyle.Jade, 26, () =>
                    {
                        RewardGate.RequestReward("dungeon_ticket", () =>
                        {
                            if (_session.TryClaimAdDungeonTicket())
                            {
                                _dungeonFeedbackMsg = "★ 观影礼成！获赠【秘境令 ×1】已入背包";
                                ProceduralSfx.I?.Play("loot", 0.80f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Dungeon);
                            }
                        });
                    }, true);
            }

            var pveList = GameSession.PveDungeonIndices;
            for (int row = 0; row < pveList.Length; row++)
            {
                int idx = pveList[row];
                var info = GameSession.GetDungeonDisplayInfo(idx);
                int clearedTier = _session.GetDungeonClearedTier(idx);
                int nextTier = _session.GetDungeonNextTier(idx);
                int leftCnt = _session.GetDungeonDailyFreeLeft(idx);
                bool canRun = _session.CanEnterOrSweepDungeon(idx, out bool useTicket);
                bool sweepUnlocked = info.SupportsSweep && clearedTier > 0;
                var previewItems = _session.GetDungeonPreviewRewardItems(idx, nextTier);
                float y = -90f - row * 284f;

                // 宽幅所见即所得实景横幅卡（1004×264 与 960×224 原图 1.12x 近原生零畸变，4 张清爽零重复，整卡可点进备战选层！）
                var card = UiTokens.MakeRect($"DungBanner_{idx}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1004f, 264f));
                UiTokens.AddImage(card, GetDungeonBannerSprite(idx), Color.white, true, Image.Type.Simple);
                card.gameObject.AddComponent<UiPressScale>();
                card.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _dungeonFeedbackMsg = "";
                    OpenDungeonDetailModal(idx, nextTier);
                });

                // 右侧柔和暗墨渐变遮罩，保障标题、产出与按钮 100% 锐利可读（raycastTarget=false！）
                var shade = UiTokens.MakeRect("RightShade", card, new Vector2(0.43f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
                UiTokens.AddImage(shade, ArtLib.WhiteRect, new Color(0.08f, 0.06f, 0.05f, 0.78f), false);

                // 左上次数/门票墨玉徽牌
                var ticketTag = UiTokens.MakeRect("TickTag", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -10f), new Vector2(288f, 44f));
                UiTokens.AddImage(ticketTag, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.07f, 0.05f, 0.90f), false);
                string tagText = leftCnt < 0 ? "★ 不限次数"
                    : (leftCnt > 0 ? $"今日免费余 {leftCnt} 次"
                    : (useTicket ? $"秘境令可入 (余{tickets})" : "今日余 0 次"));
                UiTokens.AddText(ticketTag, tagText, 26,
                    canRun ? (useTicket ? ArtLib.Hex("FFE98A") : ArtLib.Hex("8AFFA6")) : ArtLib.Hex("FF968A"), TextAnchor.MiddleCenter, true, true, false);

                // 左下「已通进度 / 最高伤害 / 选层详情 >」微章
                var detailHint = UiTokens.MakeRect("DetailHint", card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(14f, 10f), new Vector2(280f, 42f));
                UiTokens.AddImage(detailHint, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.08f, 0.06f, 0.05f, 0.84f), false);
                string clearedBadge = idx == 4
                    ? (_session.Profile.GuildBossBestDamage > 0
                        ? $"最高伤 {UiTokens.FormatCompactNum(_session.Profile.GuildBossBestDamage)} >"
                        : "30秒测伤 · 详情 >")
                    : (clearedTier > 0
                        ? $"已通{clearedTier}{info.TierUnit} · 选层 >"
                        : "备战详情 >");
                UiTokens.AddText(detailHint, clearedBadge, 26, ArtLib.Hex("FFF2CC"), TextAnchor.MiddleCenter, true, true, false);

                // 右上标题 + 1 行直白机制钩子
                string tierStr = info.Index == 1 ? $"难度{nextTier}" : $"第{nextTier}{info.TierUnit}";
                var tRt = UiTokens.MakeRect("Title", card, new Vector2(0.44f, 1f), new Vector2(1f, 1f), new Vector2(14f, -10f), new Vector2(-22f, 104f));
                tRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(tRt, $"{info.Name} · {tierStr}\n<size=26><color=#EFE6D5>{info.ShortDesc}</color></size>",
                    30, ArtLib.Hex("FFE99A"), TextAnchor.UpperLeft, true, true, false);

                // 中下图标 + 角标数量可视化掉落方格（最多展示 2 枚高清晰 68×68 奖励格，零哑巴图标、零挤按钮！）
                int maxIcons = Math.Min(previewItems.Count, sweepUnlocked ? 2 : 3);
                for (int r = 0; r < maxIcons; r++)
                {
                    var it = previewItems[r];
                    var rBox = UiTokens.MakeRect($"Rew_{r}", card, new Vector2(0.44f, 0f), new Vector2(0.44f, 0f), new Vector2(14f + r * 76f, 16f), new Vector2(68f, 68f));
                    rBox.pivot = new Vector2(0f, 0f);
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", rBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[Mathf.Clamp(it.RarityTier, 2, 5)], false);
                    UiTokens.AddIcon(rBox, "Ic", UiTokens.UiSprite(it.IconKey), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(44f, 44f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", rBox), UiTokens.UiSprite("ui_slot_frame"), Color.white, false);
                    var cntRt = UiTokens.MakeRect("Cnt", rBox, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 2f), new Vector2(-6f, 28f));
                    cntRt.pivot = new Vector2(0.5f, 0f);
                    UiTokens.AddText(cntRt, FormatCompactAmt(it.Amount), 26, Color.white, TextAnchor.LowerRight, true, true, false);
                }

                // 右下动作区：大号拇指直触按钮
                if (!sweepUnlocked)
                {
                    string enterLbl = inDungeonNow ? "返回战斗" : (useTicket ? "用令挑战" : (canRun ? "开始挑战" : "次数耗尽"));
                    UiBtnStyle enterStyle = (inDungeonNow || canRun) ? UiBtnStyle.Gold : UiBtnStyle.Stone;
                    UiTokens.MakeComicButton(card, "EnterBtn", new Vector2(1f, 0f), new Vector2(-14f, 14f), new Vector2(218f, 78f),
                        enterLbl, enterStyle, 30, () => ExecuteDungeonEnterFromUi(idx, nextTier), true);
                }
                else
                {
                    string enterLbl = inDungeonNow ? "返回战斗" : (useTicket ? "用令战" : "挑 战");
                    string sweepLbl = useTicket ? "用令扫" : "扫 荡";
                    UiBtnStyle enterStyle = (inDungeonNow || canRun) ? UiBtnStyle.Gold : UiBtnStyle.Stone;
                    UiBtnStyle sweepStyle = canRun ? UiBtnStyle.Jade : UiBtnStyle.Stone;

                    UiTokens.MakeComicButton(card, "EnterBtn", new Vector2(1f, 0f), new Vector2(-202f, 14f), new Vector2(178f, 78f),
                        enterLbl, enterStyle, 28, () => ExecuteDungeonEnterFromUi(idx, nextTier), true);

                    UiTokens.MakeComicButton(card, "SweepBtn", new Vector2(1f, 0f), new Vector2(-14f, 14f), new Vector2(178f, 78f),
                        sweepLbl, sweepStyle, 28, () => ExecuteDungeonSweepFromUi(idx, clearedTier), true);
                }
            }
        }

        static string FormatCompactAmt(int n) => UiTokens.FormatCompactNum(n);

        void ExecuteDungeonEnterFromUi(int idx, int targetTier = 0)
        {
            if (_session.Battle.Mode != BattleMode.MainCampaign && _session.Battle.Phase != BattlePhase.DungeonResult)
            {
                ProceduralSfx.I?.Play("click", 0.6f);
                _dungeonFeedbackMsg = "";
                HideSubModal();
                _router.CloseDrawer();
                return;
            }
            if (_session.TryEnterDungeon(idx, out string failReason, targetTier))
            {
                _dungeonFeedbackMsg = "";
                ProceduralSfx.I?.Play("slash", 0.72f);
                HideSubModal();
                _router.CloseDrawer();
                _onChanged?.Invoke();
            }
            else
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                _dungeonFeedbackMsg = string.IsNullOrEmpty(failReason) ? "当前暂不可挑战该秘境" : failReason;
                HideSubModal();
                RebuildContent(DrawerKind.Dungeon);
            }
        }

        void ExecuteDungeonSweepFromUi(int idx, int sweepTier = 0)
        {
            if (_session.TrySweepDungeon(idx, out string failReason, sweepTier))
            {
                var snap = _session.LastDungeonSettlement;
                _dungeonFeedbackMsg = snap != null ? snap.SummaryLine : "扫荡大获全胜，奖励已入囊中！";
                ProceduralSfx.I?.Play("loot", 0.78f);
                HideSubModal();
                _onChanged?.Invoke();
                RebuildContent(DrawerKind.Dungeon);
            }
            else
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                _dungeonFeedbackMsg = string.IsNullOrEmpty(failReason) ? "暂不满足扫荡条件" : failReason;
                HideSubModal();
                RebuildContent(DrawerKind.Dungeon);
            }
        }

        /// <summary>《无尽宝藏》《英雄没有闪》顶配秘境备战与自由选层弹窗（支持 < 第N层 > 切换、环境词缀微章、图标+数量掉落格与一键扫荡）。</summary>
        public void OpenDungeonDetailModal(int idx, int selectedTier = 0)
        {
            if (_session == null || idx < 0 || idx > 4) return;
            var info = GameSession.GetDungeonDisplayInfo(idx);
            int clearedTier = _session.GetDungeonClearedTier(idx);
            int maxSelectable = _session.GetDungeonNextTier(idx);
            int tier = selectedTier > 0 ? Math.Clamp(selectedTier, 1, maxSelectable) : maxSelectable;
            bool isNewTier = tier > clearedTier;

            int recPower = _session.GetDungeonRecommendedPower(idx, tier);
            int myPower = _session.Battle.Stats.TotalPower;
            bool inDungeonNow = _session.Battle.Mode != BattleMode.MainCampaign && _session.Battle.Phase != BattlePhase.DungeonResult;
            bool canRun = _session.CanEnterOrSweepDungeon(idx, out bool useTicket);
            bool sweepUnlocked = info.SupportsSweep && clearedTier > 0;
            int sweepTier = Math.Min(tier, Math.Max(1, clearedTier));
            int leftFree = _session.GetDungeonDailyFreeLeft(idx);
            int tickets = _session.GetCurrency(CurrencyType.DungeonTicket);
            string tierStr = info.Index == 1 ? $"难度 {tier}" : $"第 {tier} {info.TierUnit}";
            string clearedStr = idx == 4
                ? (_session.Profile.GuildBossBestDamage > 0 ? $"最高伤 {UiTokens.FormatCompactNum(_session.Profile.GuildBossBestDamage)}" : "尚未挑战")
                : (clearedTier > 0
                    ? (info.Index == 1 ? $"难度 {clearedTier}" : $"第 {clearedTier} {info.TierUnit}")
                    : "尚未首通");
            var rewardItems = _session.GetDungeonPreviewRewardItems(idx, tier);

            ShowSubModal($"{info.Name} · 战前备战", 952f, 1140f, body =>
            {
                // 1. 顶部秘境实景横幅 + 已通最高层角标
                var heroBanner = UiTokens.MakeRect("DetailBanner", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(880f, 198f));
                UiTokens.AddImage(heroBanner, GetDungeonBannerSprite(idx), Color.white, false, Image.Type.Simple);
                var botScrim = UiTokens.MakeRect("BotScrim", heroBanner, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 52f));
                botScrim.pivot = new Vector2(0.5f, 0f);
                UiTokens.AddImage(botScrim, ArtLib.WhiteRect, new Color(0.06f, 0.04f, 0.03f, 0.84f), false);
                UiTokens.AddText(botScrim, $"【{info.OutputTag}】   已通最高：{clearedStr}", 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true, false);

                // 2. 业界标配：自由层级/难度选择器（< 第 N 层 >）
                var tierBar = UiTokens.MakeRect("TierSelectBar", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(880f, 76f));
                UiTokens.AddImage(tierBar, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF6DC"), false);
                bool canPrev = tier > 1;
                bool canNext = tier < maxSelectable;
                UiTokens.MakeComicButton(tierBar, "PrevTierBtn", new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(118f, 60f),
                    "◀ 降层", canPrev ? UiBtnStyle.Stone : UiBtnStyle.Stone, 26,
                    () => OpenDungeonDetailModal(idx, tier - 1), canPrev);
                UiTokens.MakeComicButton(tierBar, "NextTierBtn", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(118f, 60f),
                    "升层 ▶", canNext ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26,
                    () => OpenDungeonDetailModal(idx, tier + 1), canNext);
                var tierLabelRt = UiTokens.MakeRect("TierLbl", tierBar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 58f));
                string tierMark = isNewTier ? "（新层冲刺）" : "（已通可扫）";
                UiTokens.AddText(tierLabelRt, $"挑战目标：{tierStr} {tierMark}", 28,
                    isNewTier ? ArtLib.Hex("9E3A08") : ArtLib.Hex("1A6636"), TextAnchor.MiddleCenter, false, true, false);

                // 3. 秘境机制与词缀微章行（3 枚直白胶囊 + 精简规则句，彻底告别孤行标点与说明书墙！）
                var ruleCard = UiTokens.MakeRect("RuleCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -302f), new Vector2(880f, 198f));
                UiTokens.AddImage(ruleCard, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF6DC"), false);
                if (info.AffixTags != null)
                {
                    int tagCount = Math.Min(3, info.AffixTags.Length);
                    float pillW = 260f;
                    float gap = 20f;
                    float startX = -((tagCount * pillW + (tagCount - 1) * gap) * 0.5f) + pillW * 0.5f;
                    for (int t = 0; t < tagCount; t++)
                    {
                        var pill = UiTokens.MakeRect($"Affix_{t}", ruleCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(startX + t * (pillW + gap), -14f), new Vector2(pillW, 46f));
                        UiTokens.AddImage(pill, UiTokens.UiSprite("ui_res_ribbon"),
                            t == 0 ? new Color(0.42f, 0.16f, 0.10f, 0.94f) : (t == 1 ? new Color(0.14f, 0.28f, 0.34f, 0.94f) : new Color(0.26f, 0.20f, 0.10f, 0.94f)), false);
                        UiTokens.AddText(pill, $"★ {info.AffixTags[t]}", 26, ArtLib.Hex("FFF2CC"), TextAnchor.MiddleCenter, true, true, false);
                    }
                }
                var ruleBody = UiTokens.MakeStretch("RuleBody", ruleCard, 24f, 14f, 24f, 70f);
                UiTokens.AddText(ruleBody, info.RuleDetail, 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true, false).lineSpacing = 1.24f;

                // 4. 推荐战力 vs 我方战力评估条
                var pwrBar = UiTokens.MakeRect("PwrBar", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -512f), new Vector2(880f, 78f));
                UiTokens.AddImage(pwrBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.08f, 0.92f), false);
                var pwrTxtRt = UiTokens.MakeRect("PwrTxt", pwrBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(630f, 60f));
                pwrTxtRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(pwrTxtRt, $"推荐战力：{recPower:N0}   ·   我方：{myPower:N0}", 26, ArtLib.Hex("FFF2CC"), TextAnchor.MiddleLeft, true, true, false);
                bool easy = myPower >= recPower;
                bool fair = myPower >= recPower * 0.72f;
                var judgeTag = UiTokens.MakeRect("JudgeTag", pwrBar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(176f, 48f));
                judgeTag.pivot = new Vector2(1f, 0.5f);
                UiTokens.AddImage(judgeTag, UiTokens.UiSprite(easy ? "ui_btn_jade" : (fair ? "ui_btn_gold" : "ui_btn_crimson")), Color.white, false);
                UiTokens.AddText(judgeTag, easy ? "战力充足" : (fair ? "势均力敌" : "颇具挑战"), 26,
                    fair && !easy ? UiTokens.TextDark : Color.white, TextAnchor.MiddleCenter, !(fair && !easy), true, false);

                // 5. 纯图标+角标数值动态奖励展示卡（0 纯文字奖励墙！）
                var rewCard = UiTokens.MakeRect("RewCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -602f), new Vector2(880f, 224f));
                UiTokens.AddImage(rewCard, UiTokens.UiSprite("ui_parchment_card"), Color.white, false);
                var rewHead = UiTokens.MakeRect("RewHead", rewCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -12f), new Vector2(-48f, 38f));
                rewHead.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(rewHead, $"{tierStr} 实景通关战利品预览", 28, ArtLib.Hex("7A4212"), TextAnchor.MiddleCenter, false, true, false);

                int rc = Math.Min(4, rewardItems.Count);
                float slotW = 136f;
                float slotGap = 34f;
                float rStartX = -((rc * slotW + (rc - 1) * slotGap) * 0.5f) + slotW * 0.5f;
                for (int r = 0; r < rc; r++)
                {
                    var it = rewardItems[r];
                    var cell = UiTokens.MakeRect($"DRewCell_{r}", rewCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(rStartX + r * (slotW + slotGap), 16f), new Vector2(slotW, 154f));
                    cell.pivot = new Vector2(0.5f, 0f);

                    var box = UiTokens.MakeRect("Box", cell, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(108f, 108f));
                    box.pivot = new Vector2(0.5f, 1f);
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[Mathf.Clamp(it.RarityTier, 2, 5)], false);
                    UiTokens.AddIcon(box, "Ic", UiTokens.UiSprite(it.IconKey), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(68f, 68f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white, false);
                    var amtRt = UiTokens.MakeRect("Amt", box, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 4f), new Vector2(-10f, 32f));
                    amtRt.pivot = new Vector2(0.5f, 0f);
                    UiTokens.AddText(amtRt, $"×{FormatCompactAmt(it.Amount)}", 26, ArtLib.Hex("FFF8D6"), TextAnchor.LowerRight, true, true, false);

                    var lblRt = UiTokens.MakeRect("Lbl", cell, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(138f, 36f));
                    lblRt.pivot = new Vector2(0.5f, 0f);
                    UiTokens.AddText(lblRt, it.Label, 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true, false);
                }

                // 6. 次数与扫荡规则状态提示条
                var statusRt = UiTokens.MakeRect("StatusLine", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -838f), new Vector2(880f, 46f));
                string entryInfo = leftFree < 0
                    ? "不限次数 · 通关后可直接在结算页一键连冲下一层"
                    : $"今日免费余 {leftFree} 次  ·  秘境令 {tickets} 枚"
                      + (info.SupportsSweep && clearedTier <= 0 ? "  ·  首通后解锁扫荡" : "");
                UiTokens.AddText(statusRt, entryInfo, 26, ArtLib.Hex("5B4938"), TextAnchor.MiddleCenter, false, true, false);

                // 7. 底部大按钮区
                if (info.SupportsSweep)
                {
                    string enterBtnTxt = inDungeonNow ? "返回当前战斗" : (useTicket ? $"用令挑战 ({tierStr})" : $"进入秘境 ({tierStr})");
                    UiTokens.MakeComicButton(body, "DetailEnterBtn", new Vector2(0.5f, 0f), new Vector2(-220f, 18f), new Vector2(416f, 94f),
                        enterBtnTxt, (inDungeonNow || canRun) ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28,
                        () => ExecuteDungeonEnterFromUi(idx, tier), true);

                    string sweepTierLabel = info.Index == 1 ? $"难度{sweepTier}" : $"第{sweepTier}{info.TierUnit}";
                    string sweepBtnTxt = !sweepUnlocked
                        ? (idx == 4 ? "首战留档解扫" : "首通第1层解扫")
                        : (useTicket ? $"用令扫荡 ({sweepTierLabel})" : $"一键扫荡 ({sweepTierLabel})");
                    UiTokens.MakeComicButton(body, "DetailSweepBtn", new Vector2(0.5f, 0f), new Vector2(220f, 18f), new Vector2(416f, 94f),
                        sweepBtnTxt, (sweepUnlocked && canRun) ? UiBtnStyle.Jade : UiBtnStyle.Stone, 28,
                        () => ExecuteDungeonSweepFromUi(idx, sweepTier), true);
                }
                else
                {
                    string enterBtnTxt = inDungeonNow ? "返回当前战斗" : $"进入无尽剑塔 ({tierStr})";
                    UiTokens.MakeComicButton(body, "DetailEnterBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(540f, 94f),
                        enterBtnTxt, UiBtnStyle.Gold, 30,
                        () => ExecuteDungeonEnterFromUi(idx, tier), true);
                }
            });
        }

        // ==================== 页签 1：灵脉探矿（对标视频 2 0:00~0:15！） ====================

        void BuildCavernExploreTab()
        {
            var p = _session.Profile;

            // 顶部一句通功能标 + 体力补给按钮
            var topCard = UiTokens.MakeRect("CavTop", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1004f, 116f));
            UiTokens.AddImage(topCard, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.14f, 0.16f, 0.90f));
            var tInfo = UiTokens.MakeRect("Info", topCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(704f, 96f));
            tInfo.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(tInfo, $"探脉 Lv.{p.CavernLevel}（{p.CavernExp}/{_session.GetCavernExpNeed()}）\n<size=26><color=#D8FBFF>体力 {p.CavernStamina}/30 · 掘出原晶供打磨</color></size>",
                28, ArtLib.Hex("FFE99A"), TextAnchor.MiddleLeft, true, true);

            bool canAdRefill = p.DailyCavernRefillLeft > 0;
            UiTokens.MakeComicButton(topCard, "RefillSta", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(246f, 78f),
                canAdRefill ? $"▶ 补体力({p.DailyCavernRefillLeft})" : "30玉补体",
                canAdRefill ? UiBtnStyle.Jade : UiBtnStyle.Gold, 28, () =>
                {
                    if (canAdRefill)
                    {
                        RewardGate.RequestReward("cavern_stamina", () =>
                        {
                            _session.TryRefillCavernStamina(true);
                            ProceduralSfx.I?.Play("loot", 0.72f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Dungeon);
                        });
                    }
                    else if (_session.TryRefillCavernStamina(false))
                    {
                        ProceduralSfx.I?.Play("loot", 0.72f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                });

            // 中央聚灵石台上展示最近采得/最高品阶灵晶 + 发现提示
            int bestQ = 0;
            int queuedCount = 0;
            for (int i = 0; i < 6; i++)
            {
                if (p.CrystalQueueRarity[i] > 0)
                {
                    queuedCount++;
                    if (p.CrystalQueueRarity[i] > bestQ) bestQ = p.CrystalQueueRarity[i];
                }
            }
            var cryGlow = UiTokens.MakeRect("StageCryGlow", _fullBody, new Vector2(0.5f, 0.57f), new Vector2(0.5f, 0.57f), Vector2.zero, new Vector2(300f, 300f));
            UiTokens.AddImage(cryGlow, ArtLib.CircleSoft, new Color(0.28f, 0.90f, 0.95f, 0.34f), false, Image.Type.Simple);
            UiTokens.AddIcon(_fullBody, "StageCrystal", UiTokens.UiSprite($"ic_crystal_{Mathf.Clamp(bestQ > 0 ? bestQ : 1, 1, 5)}"),
                new Vector2(0.5f, 0.57f), Vector2.zero, new Vector2(216f, 216f));

            var noticeBar = UiTokens.MakeRect("Notice", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 290f), new Vector2(980f, 88f));
            UiTokens.AddImage(noticeBar, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddText(noticeBar, string.IsNullOrEmpty(_cavernNotice)
                ? $"待打磨灵晶：{queuedCount} / 6"
                : _cavernNotice, 28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            // 6 槽紧凑预览条
            for (int s = 0; s < 6; s++)
            {
                int rar = p.CrystalQueueRarity[s];
                var box = UiTokens.MakeRect($"QPrev_{s}", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-325f + s * 130f, 182f), new Vector2(106f, 94f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite(rar > 0 ? "ui_slot_equipped" : "ui_slot_empty"),
                    rar > 0 ? UiTokens.RaritySlotColors[Mathf.Clamp(rar + 1, 1, 6)] : Color.white);
                if (rar > 0)
                    UiTokens.AddIcon(box, "Cr", UiTokens.UiSprite($"ic_crystal_{rar}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);
            }

            // 底部双漫画大钮：左侧单次探脉 + 右侧主推轻度减负【一键掘磨共鸣】（零静默：体力不足/满槽明确提示！）
            bool canExplore = p.CavernStamina >= 5 && queuedCount < 6;
            bool canOneKeyHarvest = p.CavernStamina >= 5 || (queuedCount > 0 && p.CavernStamina >= 3);
            UiTokens.MakeComicButton(_fullBody, "Explore1", new Vector2(0.5f, 0f), new Vector2(-334f, 38f), new Vector2(312f, 102f),
                queuedCount >= 6 ? "队列已满" : "单次探脉 (-5)",
                canExplore ? UiBtnStyle.Jade : UiBtnStyle.Stone, 28, () =>
                {
                    if (queuedCount >= 6)
                    {
                        _cavernNotice = "6 槽已满 · 点右侧「一键掘磨共鸣」或去「灵晶打磨」腾位！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Dungeon);
                        return;
                    }
                    if (_session.TryExploreCavern(false, out int rar, out int dust))
                    {
                        _cavernNotice = $"★ 探脉有喜！掘得【{GameSession.CrystalNames[rar]}】并获红晶 +{dust}！";
                        ProceduralSfx.I?.PlayCombo("loot", 0.82f);
                        ShadowForge.Platform.Haptics.Light();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                    else
                    {
                        _cavernNotice = $"体力不足（需 5，当前 {p.CavernStamina}）· 点右上角「补体」免费回满！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, true);

            UiTokens.MakeComicButton(_fullBody, "OneKeyHarvestAll", new Vector2(0.5f, 0f), new Vector2(166f, 38f), new Vector2(648f, 102f),
                canOneKeyHarvest ? "★ 一键掘磨共鸣（自动涨战）" : "体力不足（点右上补体）",
                canOneKeyHarvest ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                {
                    if (_session.TryOneKeyCavernHarvest(out int expCnt, out int polCnt, out int upCnt, out int dustAdd, out int goldAdd, out int pwrDelta))
                    {
                        string pwrStr = pwrDelta > 0 ? $" · 战力 +{UiTokens.FormatCompactNum(pwrDelta)}" : "";
                        _cavernNotice = $"★ 探矿{expCnt}次 · 精磨{polCnt}晶 · 灵阵跃升{upCnt}处 · 红晶+{dustAdd}{pwrStr}";
                        ProceduralSfx.I?.Play("levelup", 0.88f);
                        ShadowForge.Platform.Haptics.Medium();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                    else
                    {
                        _cavernNotice = $"当前体力 {p.CavernStamina} 不足 · 点右上「补体」立即回体！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, true);
        }

        // ==================== 页签 2：灵晶打磨（对标视频 2 0:16~0:26！） ====================

        void BuildCavernPolishTab()
        {
            var p = _session.Profile;
            // 自动定位到第一颗待打磨灵晶
            if (p.CrystalQueueRarity[_selectedCrystalSlot] <= 0)
            {
                for (int i = 0; i < 6; i++)
                    if (p.CrystalQueueRarity[i] > 0) { _selectedCrystalSlot = i; break; }
            }

            int rar = p.CrystalQueueRarity[_selectedCrystalSlot];
            int prog = p.CrystalQueueProgress[_selectedCrystalSlot];

            // 顶部一句通信息牌（实时播报打磨进度/共鸣跃升/体力不足提示！）
            var hdr = UiTokens.MakeRect("PolHdr", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(990f, 86f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.14f, 0.16f, 0.90f));
            string polHdrTxt = string.IsNullOrEmpty(_cavernNotice)
                ? $"灵晶打磨 Lv.{p.PolishLevel} · 满 40 自动共鸣"
                : _cavernNotice;
            UiTokens.AddText(UiTokens.MakeStretch("T", hdr, 18f, 4f, 18f, 4f), polHdrTxt,
                26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            // 中央巨型待打磨灵晶 + 进度条
            if (rar > 0)
            {
                var pGlow = UiTokens.MakeRect("ActiveCrGlow", _fullBody, new Vector2(0.5f, 0.61f), new Vector2(0.5f, 0.61f), Vector2.zero, new Vector2(310f, 310f));
                UiTokens.AddImage(pGlow, ArtLib.CircleSoft, new Color(0.32f, 0.92f, 0.85f, 0.36f), false, Image.Type.Simple);
                UiTokens.AddIcon(_fullBody, "ActiveCr", UiTokens.UiSprite($"ic_crystal_{rar}"), new Vector2(0.5f, 0.61f), Vector2.zero, new Vector2(222f, 222f));
                UiTokens.AddText(UiTokens.MakeRect("CrName", _fullBody, new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(520f, 48f)),
                    $"{GameSession.CrystalNames[rar]}（槽位 {_selectedCrystalSlot + 1}）", 30, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

                var bar = UiTokens.MakeRect("PolProg", _fullBody, new Vector2(0.5f, 0.39f), new Vector2(0.5f, 0.39f), Vector2.zero, new Vector2(600f, 46f));
                UiTokens.AddImage(bar, UiTokens.UiSprite("ui_bar_frame"), Color.white);
                var inner = UiTokens.MakeStretch("In", bar, 4f, 4f, 4f, 4f);
                UiTokens.AddImage(inner, ArtLib.WhiteRect, ArtLib.Hex("2B3438"));
                var fill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", inner), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("38E2C8"), false, Image.Type.Filled);
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillAmount = Mathf.Clamp01(prog / 40f);
                UiTokens.AddText(bar, $"打磨进度：{prog} / 40", 26, Color.white, TextAnchor.MiddleCenter, true, true, false);
            }
            else
            {
                UiTokens.AddText(UiTokens.MakeRect("Empty", _fullBody, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(760f, 128f)),
                    "当前无待打磨原晶\n请先前往【灵脉探矿】挖掘稀有灵晶！", 28, ArtLib.Hex("D8FBFF"), TextAnchor.MiddleCenter, true, true);
            }

            // 下方 6 个可点击队列槽
            var deck = UiTokens.MakeRect("QueueDeck", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1004f, 344f));
            UiTokens.AddImage(deck, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            for (int s = 0; s < 6; s++)
            {
                int slotIdx = s;
                int sRar = p.CrystalQueueRarity[s];
                int sProg = p.CrystalQueueProgress[s];
                bool sel = s == _selectedCrystalSlot;

                var box = UiTokens.MakeRect($"QSlot_{s}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-362f + s * 145f, -24f), new Vector2(130f, 140f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite(sRar > 0 ? "ui_slot_equipped" : "ui_slot_empty"),
                    sel ? ArtLib.Hex("FFE26A") : (sRar > 0 ? UiTokens.RaritySlotColors[Mathf.Clamp(sRar + 1, 1, 6)] : Color.white), true);
                if (sRar > 0)
                {
                    UiTokens.AddIcon(box, "Cr", UiTokens.UiSprite($"ic_crystal_{sRar}"), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(76f, 76f));
                    UiTokens.AddText(UiTokens.MakeRect("P", box, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(126f, 34f)),
                        $"{sProg}/40", 26, Color.white, TextAnchor.MiddleCenter, true, true, true);
                }
                else
                {
                    UiTokens.AddText(box, "空槽", 26, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false);
                }
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);
                box.gameObject.AddComponent<UiPressScale>();
                box.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedCrystalSlot = slotIdx;
                    ProceduralSfx.I?.Play("click", 0.45f);
                    RebuildContent(DrawerKind.Dungeon);
                });
            }

            bool canPolish = rar > 0 && p.CavernStamina >= 3;
            UiTokens.MakeComicButton(deck, "Polish1", new Vector2(0.5f, 0f), new Vector2(-224f, 28f), new Vector2(414f, 100f),
                rar <= 0 ? "前往探矿" : "精细打磨 (-3体)", canPolish || rar <= 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 32, () =>
                {
                    if (rar <= 0)
                    {
                        _dungeonTab = 1;
                        RebuildContent(DrawerKind.Dungeon);
                    }
                    else if (_session.TryPolishCrystal(_selectedCrystalSlot, false, out bool done, out int pwr))
                    {
                        _cavernNotice = done ? $"★ 打磨完成！灵晶共鸣入阵（灵力 {pwr}）战力飙升！" : "打磨进度 +10/40！";
                        ProceduralSfx.I?.PlayCombo(done ? "levelup" : "upgrade", 0.82f);
                        if (done) ShadowForge.Platform.Haptics.Medium(); else ShadowForge.Platform.Haptics.Light();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                    else
                    {
                        _cavernNotice = $"体力不足（需 3，当前 {p.CavernStamina}）· 切回「灵脉探矿」点右上角补体！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, true);

            UiTokens.MakeComicButton(deck, "PolishAll", new Vector2(0.5f, 0f), new Vector2(224f, 28f), new Vector2(414f, 100f),
                "一 键 打 磨", canPolish ? UiBtnStyle.Gold : UiBtnStyle.Stone, 34, () =>
                {
                    if (rar <= 0)
                    {
                        _dungeonTab = 1;
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Dungeon);
                    }
                    else if (_session.TryPolishCrystal(_selectedCrystalSlot, true, out bool done, out int pwr))
                    {
                        _cavernNotice = done ? $"★ 一键打磨大成！已入灵阵共鸣（灵力 {pwr}）！" : "体力不足，已打磨至当前上限";
                        ProceduralSfx.I?.Play("levelup", 0.90f);
                        ShadowForge.Platform.Haptics.Medium();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                    else
                    {
                        _cavernNotice = $"体力不足（需 3，当前 {p.CavernStamina}）· 切回「灵脉探矿」点右上角补体！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, true);
        }

        // ==================== 页签 3：5 座聚灵阵共鸣（对标视频 2 0:27~0:31！） ====================

        void BuildCavernResonanceTab()
        {
            var p = _session.Profile;
            string[] statTypes = { "攻击灵脉", "气血灵脉", "防御灵脉", "暴击灵脉", "剑意灵脉" };
            Vector2[] altarPos =
            {
                new Vector2(   0f,  230f),
                new Vector2(-300f,   55f),
                new Vector2( 300f,   55f),
                new Vector2(-210f, -155f),
                new Vector2( 210f, -155f),
            };

            var stage = UiTokens.MakeRect("ResStage", _fullBody, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(960f, 680f));
            for (int a = 0; a < 5; a++)
            {
                int tier = p.ResonatedCrystalTier[a];
                int pwr = p.ResonatedCrystalPower[a];
                bool lit = tier > 0 && pwr > 0;

                var node = UiTokens.MakeRect($"Altar_{a}", stage, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), altarPos[a], new Vector2(262f, 208f));
                int nodeTier = lit ? Mathf.Clamp(tier + 1, 2, 6) : 0;
                UiTokens.AddImage(node, UiTokens.UiSprite($"ui_slot_tier_{nodeTier}", UiTokens.UiSprite("ui_parchment_card")), Color.white, false, Image.Type.Sliced);
                if (lit)
                {
                    UiTokens.AddIcon(node, "Cr", UiTokens.UiSprite($"ic_crystal_{Mathf.Clamp(tier, 1, 5)}"), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(88f, 88f));
                }
                else
                {
                    UiTokens.AddIcon(node, "Empty", UiTokens.UiSprite("ui_skill_socket"), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(78f, 78f));
                }
                UiTokens.AddText(UiTokens.MakeRect("Nm", node, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 50f), new Vector2(242f, 40f)),
                    GameSession.CavernAltarNames[a], 28, lit ? ArtLib.Hex("FFF4D2") : ArtLib.Hex("E5DEC8"), TextAnchor.MiddleCenter, true, true);
                UiTokens.AddText(UiTokens.MakeRect("Val", node, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(242f, 36f)),
                    lit ? $"灵力 {pwr}" : "待共鸣", 26, lit ? ArtLib.Hex("98FFB2") : ArtLib.Hex("C8C0B2"), TextAnchor.MiddleCenter, true, true);
            }

            // 底部总属性汇总羊皮纸卡
            _session.GetCavernResonanceSummary(out int atk, out int hp, out int def, out float critPct, out float skillPct);
            var sumCard = UiTokens.MakeRect("SumCard", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(996f, 228f));
            UiTokens.AddImage(sumCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);
            UiTokens.AddText(sumCard,
                $"★ 灵阵共鸣永久总加成 ★\n攻击 +{atk}   气血 +{hp}   防御 +{def}\n暴击 +{critPct:0.0}%   技能伤害 +{skillPct:0.0}%",
                28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true).lineSpacing = 1.28f;
        }
    }
}
