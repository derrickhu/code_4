using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 《魂晶聚灵台》玩家直觉体验版控制台（点击底栏中央雕龙魂晶大球直达）：
    /// 一切以玩家 2 秒看懂、马上爽玩为核心，彻底杜绝数学公式与策划黑话：
    /// 1. 顶部总览卡：魂晶余量 + 一句大白话用途 + 3 枚直觉爽点标签（多爆装备只留最强 / 多余自动变成红晶 / 用完也能免费刷宝）；
    /// 2. 挂机多倍爆装：省晶 / 1倍 / 2倍 / 3倍 / 5倍 / 10倍 6 档一键切换 + 图文实感预览（点哪档立刻看清掉装会多爆几件、赚几份红晶、极品爆率档位）；
    /// 3. 立即开宝：开 1 次 / 连开 5 次 / 狂爆 10 次直接爆神装赚红晶，点击立现穿戴/红晶战果；
    /// 4. 免费领魂晶：每日看视频免费领 +25（活服双倍联动 +50）+ 一键直达打妖王/坊市/仙盟。
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        string _soulAltarNotice = "";

        static string GetSoulBoostTierLabel(int mult)
        {
            switch (mult)
            {
                case 1: return "★ 极品率小升";
                case 2: return "★ 极品率提升";
                case 3: return "★★ 极品大涨";
                case 5: return "★★ 极品狂飙";
                case 10: return "★★★ 爆率拉满";
                default: return "★ 极品率提升";
            }
        }

        void BuildSoulAltarModal()
        {
            if (_session == null) return;
            _modalCard.sizeDelta = new Vector2(956f, 1244f);
            _txtModalTitle.text = "魂晶聚灵台";

            int soul = _session.GetCurrency(CurrencyType.SoulStone);
            int activeMult = _session.GetActiveSoulCatalystMultiplier();
            int maxMult = _session.GetMaxSoulCrystalMultiplier();

            // ==================== 1. 顶部直观总览卡（一句人话 + 三大直觉爽点标签，零公式！） ====================
            var headCard = UiTokens.MakeRect("SoulHeadCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(876f, 210f));
            UiTokens.AddImage(headCard, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF6DC"), false);

            var orbBox = UiTokens.MakeRect("OrbShowcase", headCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -18f), new Vector2(102f, 102f));
            orbBox.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", orbBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[2], false);
            UiTokens.AddIcon(orbBox, "OrbIc", UiTokens.UiSprite("ui_soul_crystal_orb"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f));
            UiTokens.AddImage(UiTokens.MakeStretch("Fr", orbBox), UiTokens.UiSprite("ui_slot_frame"), Color.white, false);

            var titleRt = UiTokens.MakeRect("StockTitle", headCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(140f, -16f), new Vector2(490f, 46f));
            titleRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(titleRt, $"魂晶余量：<color=#15488A>{UiTokens.FormatCompactNum(soul)}</color>", 34, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true, false);

            string statusTxt = soul <= 0 ? "待补魂晶" : (activeMult <= 0 ? "省晶模式" : $"爆装 ×{activeMult}");
            string statusBtnKey = soul <= 0 ? "ui_btn_crimson" : (activeMult <= 0 ? "ui_btn_gold" : "ui_btn_jade");
            var statusPill = UiTokens.MakeRect("StatusPill", headCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -16f), new Vector2(196f, 46f));
            statusPill.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(statusPill, UiTokens.UiSprite(statusBtnKey), Color.white, false);
            UiTokens.AddText(statusPill, statusTxt, 26,
                (soul > 0 && activeMult <= 0) ? UiTokens.TextDark : Color.white,
                TextAnchor.MiddleCenter, !(soul > 0 && activeMult <= 0), true, false);

            var pitchRt = UiTokens.MakeRect("SoulPitch", headCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(140f, -68f), new Vector2(-162f, 46f));
            pitchRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(pitchRt, "开多倍爆装，出高品神装更快，多余全变红晶！", 26, ArtLib.Hex("8A3E08"), TextAnchor.MiddleLeft, false, true, false);

            // 底部 3 枚直觉爽点徽章（让玩家 0.5 秒看懂魂晶全部价值，彻底告别数学公式）
            string[] benefitTags = { "多爆装备只留最强", "多余自动变成红晶", "用完也能免费刷宝" };
            Color[] benefitCols = { ArtLib.Hex("1E497A"), ArtLib.Hex("88263A"), ArtLib.Hex("1F6748") };
            float tagW = 268f;
            float tagGap = 14f;
            float tagStartX = -((3 * tagW + 2 * tagGap) * 0.5f) + tagW * 0.5f;
            for (int i = 0; i < 3; i++)
            {
                var chip = UiTokens.MakeRect($"BenefitPill_{i}", headCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(tagStartX + i * (tagW + tagGap), 14f), new Vector2(tagW, 54f));
                chip.pivot = new Vector2(0.5f, 0f);
                UiTokens.AddImage(chip, UiTokens.UiSprite("ui_res_ribbon"), benefitCols[i], false);
                UiTokens.AddText(chip, benefitTags[i], 26, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true, false);
            }

            // ==================== 2. 挂机多倍爆装（6 档直觉快切 + 图文实感预览） ====================
            var multCard = UiTokens.MakeRect("CatalystCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -226f), new Vector2(876f, 304f));
            UiTokens.AddImage(multCard, UiTokens.UiSprite("ui_parchment_card"), Color.white, false);

            var mHdr = UiTokens.MakeRect("MHdr", multCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -14f), new Vector2(360f, 38f));
            mHdr.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(mHdr, "挂机多倍爆装", 28, ArtLib.Hex("6B360C"), TextAnchor.MiddleLeft, false, true, false);

            var mSub = UiTokens.MakeRect("MSub", multCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -14f), new Vector2(460f, 38f));
            mSub.pivot = new Vector2(1f, 1f);
            UiTokens.AddText(mSub, $"当前最高 {maxMult}倍 · 升世界之树解锁更高倍", 26, UiTokens.TextSub, TextAnchor.MiddleRight, false, true, false);

            var tiers = SimBalance.SoulCatalystTiers;
            float btnW = 130f;
            float btnGap = 10f;
            float startX = -((tiers.Length * btnW + (tiers.Length - 1) * btnGap) * 0.5f) + btnW * 0.5f;
            for (int i = 0; i < tiers.Length; i++)
            {
                int t = tiers[i];
                bool unlocked = _session.IsSoulCatalystTierUnlocked(t, out string lockHint);
                bool selected = activeMult == t;
                float x = startX + i * (btnW + btnGap);

                string lbl = t == 0 ? "省晶" : (unlocked ? $"{t}倍" : $"{t}倍锁");
                UiBtnStyle style = selected
                    ? UiBtnStyle.Gold
                    : (unlocked ? (t == 0 ? UiBtnStyle.Stone : UiBtnStyle.Jade) : UiBtnStyle.Stone);

                UiTokens.MakeComicButton(multCard, $"TierBtn_{t}", new Vector2(0.5f, 1f), new Vector2(x, -62f), new Vector2(btnW, 84f),
                    lbl, style, 28, () =>
                    {
                        if (_session.TrySetSoulCatalystMultiplier(t, out string err))
                        {
                            ProceduralSfx.I?.Play("click", 0.58f);
                            _soulAltarNotice = t == 0
                                ? "已切【省晶模式】：打怪照常免费掉装，魂晶先帮你存着！"
                                : $"已切【{t}倍爆装】：每次掉装多爆 {t} 件只留最强，并多赚 {t} 份红晶！";
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.SoulAltar);
                        }
                        else
                        {
                            ProceduralSfx.I?.Play("click", 0.40f);
                            _soulAltarNotice = string.IsNullOrEmpty(err)
                                ? $"{lockHint}解锁【{t}倍爆装】，快去升阶世界之树！"
                                : err;
                            RebuildContent(DrawerKind.SoulAltar);
                        }
                    }, true);
            }

            // 直观图文实感效果预览卡（绝不放数学公式，直接让玩家看到打怪爆装的真实变化！）
            var previewBox = UiTokens.MakeRect("TierPreview", multCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(836f, 128f));
            previewBox.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(previewBox, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.15f, 0.11f, 0.08f, 0.94f), false);

            var preTop = UiTokens.MakeRect("PreTitle", previewBox, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(800f, 40f));
            preTop.pivot = new Vector2(0.5f, 1f);
            if (activeMult <= 0)
            {
                UiTokens.AddText(preTop, "当前【省晶模式】：打怪不耗魂晶，照常免费掉装备", 27, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true, false);
                var preBot = UiTokens.MakeRect("PreHint", previewBox, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(800f, 46f));
                preBot.pivot = new Vector2(0.5f, 0f);
                UiTokens.AddText(preBot, "先把魂晶存起来，等世界之树升阶再开高倍，爆神装更爽！", 26, ArtLib.Hex("E8DAC0"), TextAnchor.MiddleCenter, true, true, false);
            }
            else
            {
                UiTokens.AddText(preTop, $"当前【{activeMult}倍爆装】：打怪每次掉装耗 {activeMult} 颗魂晶，立享 3 重爽感", 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true, false);

                float fxW = 264f;
                float fxGap = 10f;
                float fxStartX = -((3 * fxW + 2 * fxGap) * 0.5f) + fxW * 0.5f;

                BuildSoulPreviewChip(previewBox, "FxGear", fxStartX, fxW, "ic_power_swords", $"多爆{activeMult}件留最强", ArtLib.Hex("FFF4CC"), new Color(0.28f, 0.20f, 0.12f, 0.95f));
                BuildSoulPreviewChip(previewBox, "FxDust", fxStartX + (fxW + fxGap), fxW, "ic_dust", $"必赚{activeMult}份红晶", ArtLib.Hex("FFD4E2"), new Color(0.32f, 0.14f, 0.18f, 0.95f));
                BuildSoulPreviewChip(previewBox, "FxLuck", fxStartX + 2f * (fxW + fxGap), fxW, null, GetSoulBoostTierLabel(activeMult), ArtLib.Hex("7CF2FF"), new Color(0.11f, 0.24f, 0.36f, 0.95f));
            }

            // ==================== 3. 立即开宝（不靠打怪，直接用魂晶爆神装、赚红晶！） ====================
            var burstCard = UiTokens.MakeRect("BurstCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -542f), new Vector2(876f, 276f));
            UiTokens.AddImage(burstCard, UiTokens.UiSprite("ui_parchment_card"), Color.white, false);

            var bHdr = UiTokens.MakeRect("BHdr", burstCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -14f), new Vector2(220f, 38f));
            bHdr.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(bHdr, "立即开宝", 28, ArtLib.Hex("6B360C"), TextAnchor.MiddleLeft, false, true, false);

            var bSub = UiTokens.MakeRect("BSub", burstCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -14f), new Vector2(600f, 38f));
            bSub.pivot = new Vector2(1f, 1f);
            UiTokens.AddText(bSub, "直接花魂晶爆神装 · 弱装自动变红晶不打扰", 26, UiTokens.TextSub, TextAnchor.MiddleRight, false, true, false);

            int[] bursts = { 1, 5, 10 };
            float[] bx = { -278f, 0f, 278f };
            string[] bTitles = { "开 1 次", "连开 5 次", "狂爆 10 次" };
            for (int i = 0; i < bursts.Length; i++)
            {
                int cnt = bursts[i];
                bool enough = soul >= cnt;
                UiBtnStyle st = enough ? (cnt >= 10 ? UiBtnStyle.Crimson : UiBtnStyle.Gold) : UiBtnStyle.Stone;
                string label = $"{bTitles[i]}\n<size=26>耗 {cnt} 魂晶</size>";
                var bBtn = UiTokens.MakeComicButton(burstCard, $"BurstBtn_{cnt}", new Vector2(0.5f, 1f), new Vector2(bx[i], -58f), new Vector2(262f, 104f),
                    label, st, 28, () => ExecuteSoulBurstFromAltar(cnt), true);
                var bTxt = bBtn.GetComponentInChildren<Text>();
                if (bTxt != null)
                {
                    bTxt.lineSpacing = 0.96f;
                    var lrt = bTxt.rectTransform;
                    lrt.offsetMin = new Vector2(10f, 10f);
                    lrt.offsetMax = new Vector2(-10f, -6f);
                }
            }

            var noticeBox = UiTokens.MakeRect("BurstNotice", burstCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(836f, 80f));
            noticeBox.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(noticeBox, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FAF0D7"), false);
            string noticeTxt = string.IsNullOrEmpty(_soulAltarNotice)
                ? "魂晶多或差红晶升世界之树？点上方按钮即刻连爆神装！"
                : _soulAltarNotice;
            UiTokens.AddText(UiTokens.MakeStretch("T", noticeBox, 18f, 8f, 18f, 8f),
                noticeTxt, 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true, false);

            // ==================== 4. 免费领魂晶与快捷获取卡 ====================
            var supCard = UiTokens.MakeRect("SupplyCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -830f), new Vector2(876f, 274f));
            UiTokens.AddImage(supCard, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF6DC"), false);

            var sHdr = UiTokens.MakeRect("SHdr", supCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -14f), new Vector2(-44f, 38f));
            sHdr.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(sHdr, "免费领魂晶 · 更多获取途径", 28, ArtLib.Hex("6B360C"), TextAnchor.MiddleLeft, false, true, false);

            int adLeft = _session.DailySoulAdSupplyLeft;
            bool canAd = adLeft > 0;
            int supplyAmt = Mathf.Max(GameSession.SoulAdSupplyBaseAmount,
                Mathf.RoundToInt(GameSession.SoulAdSupplyBaseAmount * _session.LiveOpsSoulGainMult));
            string adLabel = canAd
                ? $"▶ 看视频免费领 +{supplyAmt} 魂晶（今日余 {adLeft}/{GameSession.DailySoulAdSupplyMax}）"
                : "今日免费魂晶已领完（明日零点刷新）";

            UiTokens.MakeComicButton(supCard, "SoulAdSupplyBtn", new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(836f, 90f),
                adLabel, canAd ? UiBtnStyle.Jade : UiBtnStyle.Stone, 29, () =>
                {
                    if (!canAd)
                    {
                        ProceduralSfx.I?.Play("click", 0.40f);
                        _soulAltarNotice = "今日 3 次免费魂晶已领完，去打妖王或江湖坊市也能赚！";
                        RebuildContent(DrawerKind.SoulAltar);
                        return;
                    }
                    RewardGate.RequestReward("soul_supply", () =>
                    {
                        if (_session.TryClaimSoulAdSupply(out int gained))
                        {
                            ProceduralSfx.I?.Play("loot", 0.85f);
                            _soulAltarNotice = $"★ 领取成功！获得 魂晶 +{gained}，快开高倍或连爆神装！";
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.SoulAltar);
                        }
                    });
                }, true);

            UiTokens.MakeComicButton(supCard, "GoBossBtn", new Vector2(0.5f, 0f), new Vector2(-278f, 16f), new Vector2(262f, 84f),
                "打妖王得晶", UiBtnStyle.Gold, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _router.OpenDrawer(DrawerKind.BossPreview);
                }, true);

            UiTokens.MakeComicButton(supCard, "GoShopBtn", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(262f, 84f),
                "坊市换魂晶", UiBtnStyle.Gold, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    if (_session.IsFeatureUnlocked(FeatureId.Shop))
                    {
                        _shopTab = 2;
                        _router.OpenDrawer(DrawerKind.Shop);
                    }
                    else
                    {
                        _soulAltarNotice = "江湖坊市完成前置主线解锁，先推主线赚魂晶！";
                        RebuildContent(DrawerKind.SoulAltar);
                    }
                }, true);

            UiTokens.MakeComicButton(supCard, "GoGuildBtn", new Vector2(0.5f, 0f), new Vector2(278f, 16f), new Vector2(262f, 84f),
                "仙盟领魂晶", UiBtnStyle.Gold, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    if (_session.IsFeatureUnlocked(FeatureId.Guild))
                    {
                        _guildTab = 2;
                        _router.OpenDrawer(DrawerKind.Guild);
                    }
                    else
                    {
                        _soulAltarNotice = "通关第 6 关解锁仙盟，每日讨伐魔尊领海量魂晶！";
                        RebuildContent(DrawerKind.SoulAltar);
                    }
                }, true);
        }

        static void BuildSoulPreviewChip(RectTransform parent, string name, float x, float width, string iconKey, string text, Color textCol, Color bgCol)
        {
            var chip = UiTokens.MakeRect(name, parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 14f), new Vector2(width, 54f));
            chip.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(chip, UiTokens.UiSprite("ui_bar_frame"), bgCol, false);
            if (!string.IsNullOrEmpty(iconKey))
            {
                UiTokens.AddIcon(chip, "Ic", UiTokens.UiSprite(iconKey), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(30f, 30f));
                var txtRt = UiTokens.MakeRect("Txt", chip, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(20f, 0f), new Vector2(-42f, 44f));
                UiTokens.AddText(txtRt, text, 26, textCol, TextAnchor.MiddleCenter, true, true, false);
            }
            else
            {
                UiTokens.AddText(chip, text, 26, textCol, TextAnchor.MiddleCenter, true, true, false);
            }
        }

        void ExecuteSoulBurstFromAltar(int burstCount)
        {
            int avail = _session.GetCurrency(CurrencyType.SoulStone);
            if (avail <= 0)
            {
                ProceduralSfx.I?.Play("click", 0.42f);
                _soulAltarNotice = "魂晶用完啦！点下方【▶ 看视频免费领】马上补满！";
                RebuildContent(DrawerKind.SoulAltar);
                return;
            }
            if (_session.SummonFromSoulCrystalBurst(burstCount, out var best, out int used, out bool wasEq, out int dustGained, out bool openedModal))
            {
                ProceduralSfx.I?.PlayCombo("soul_summon", 0.88f);
                string rName = best != null ? SimBalance.RarityNames[(int)best.Rarity] : "";
                string dustStr = UiTokens.FormatCompactNum(dustGained);
                if (openedModal)
                {
                    _soulAltarNotice = $"★ 开宝 {used} 次出 [{rName}] {best.Name}（多余变红晶 +{dustStr}）！";
                    _router.CloseDrawer();
                    _onChanged?.Invoke();
                    return;
                }
                _soulAltarNotice = wasEq && best != null
                    ? $"★ 太爽了！直接换上 [{rName}]{best.Name} · 其余变红晶 +{dustStr}"
                    : $"★ 连开 {used} 次完成！多余装备已全变红晶 +{dustStr}，快去升世界之树！";
                _onChanged?.Invoke();
                RebuildContent(DrawerKind.SoulAltar);
            }
        }
    }
}
