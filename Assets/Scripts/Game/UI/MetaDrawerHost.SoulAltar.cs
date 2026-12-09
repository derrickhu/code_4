using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 极简《补充魂晶》轻弹窗（1:1 对齐《无尽宝藏》「花魂晶放技能」直觉循环）：
    /// - 正常有魂晶时点底栏中央大球直接挥剑放技能，绝不弹此窗打断战斗；
    /// - 仅在主线魂晶归 0 点击大球/暗态技能槽，或点击顶部魂晶获取途径时打开；
    /// - 1 屏清爽展示：一句话说明（放技耗晶、用完照常普攻、首领/秘境免费）+ 每日看视频免费领 +100 + 打妖王/坊市/调倍数直达。
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        string _soulAltarNotice = "";

        void BuildSoulAltarModal()
        {
            if (_session == null) return;
            _modalCard.sizeDelta = new Vector2(944f, 760f);
            _txtModalTitle.text = "补充魂晶";

            int soul = _session.GetCurrency(CurrencyType.SoulStone);
            int activeMult = _session.GetActiveSoulCatalystMultiplier();

            // ==================== 1. 顶部极简说明卡（一句人话，零公式！） ====================
            var headCard = UiTokens.MakeRect("SoulHeadCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(864f, 188f));
            UiTokens.AddImage(headCard, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF6DC"), false);

            var orbBox = UiTokens.MakeRect("OrbShowcase", headCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(104f, 104f));
            orbBox.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", orbBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[2], false);
            UiTokens.AddIcon(orbBox, "OrbIc", UiTokens.UiSprite("ui_soul_crystal_orb"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
            UiTokens.AddImage(UiTokens.MakeStretch("Fr", orbBox), UiTokens.UiSprite("ui_slot_frame"), Color.white, false);

            var titleRt = UiTokens.MakeRect("StockTitle", headCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(142f, -16f), new Vector2(490f, 46f));
            titleRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(titleRt, $"魂晶余量：<color=#15488A>{UiTokens.FormatCompactNum(soul)}</color>", 34, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true, false);

            string statusTxt = soul <= 0 ? "已耗尽" : $"消耗 {activeMult}倍";
            string statusBtnKey = soul <= 0 ? "ui_btn_crimson" : "ui_btn_jade";
            var statusPill = UiTokens.MakeRect("StatusPill", headCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -16f), new Vector2(188f, 46f));
            statusPill.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(statusPill, UiTokens.UiSprite(statusBtnKey), Color.white, false);
            UiTokens.AddText(statusPill, statusTxt, 26, Color.white, TextAnchor.MiddleCenter, true, true, false);

            var descRt = UiTokens.MakeRect("SoulDesc", headCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(142f, -72f), new Vector2(-162f, 102f));
            descRt.pivot = new Vector2(0f, 1f);
            var descTxt = UiTokens.AddText(descRt,
                "主线放技能消耗魂晶，掉落与经验同步翻倍。\n魂晶用完照常普攻不卡关，打妖王与秘境放技免费！",
                26, ArtLib.Hex("5A3614"), TextAnchor.UpperLeft, false, true, false);
            descTxt.lineSpacing = 1.24f;

            // ==================== 2. 每日看视频免费领魂晶（+100 × 3） ====================
            var supCard = UiTokens.MakeRect("SupplyCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -208f), new Vector2(864f, 224f));
            UiTokens.AddImage(supCard, UiTokens.UiSprite("ui_parchment_card"), Color.white, false);

            var sHdr = UiTokens.MakeRect("SHdr", supCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -14f), new Vector2(280f, 38f));
            sHdr.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(sHdr, "免费领魂晶", 28, ArtLib.Hex("6B360C"), TextAnchor.MiddleLeft, false, true, false);

            var sSub = UiTokens.MakeRect("SSub", supCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -14f), new Vector2(520f, 38f));
            sSub.pivot = new Vector2(1f, 1f);
            UiTokens.AddText(sSub, "补满魂晶立刻恢复自动狂放技能", 26, UiTokens.TextSub, TextAnchor.MiddleRight, false, true, false);

            int adLeft = _session.DailySoulAdSupplyLeft;
            bool canAd = adLeft > 0;
            int supplyAmt = Mathf.Max(GameSession.SoulAdSupplyBaseAmount,
                Mathf.RoundToInt(GameSession.SoulAdSupplyBaseAmount * _session.LiveOpsSoulGainMult));
            string adLabel = canAd
                ? $"▶ 看视频免费领 +{supplyAmt} 魂晶（今日余 {adLeft}/{GameSession.DailySoulAdSupplyMax}）"
                : "今日免费魂晶已领完（明日零点刷新）";

            UiTokens.MakeComicButton(supCard, "SoulAdSupplyBtn", new Vector2(0.5f, 1f), new Vector2(0f, -62f), new Vector2(820f, 92f),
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
                            _soulAltarNotice = $"★ 已补充 魂晶 +{gained}！返回战斗立刻狂放技能！";
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.SoulAltar);
                        }
                    });
                }, true);

            var noticeRt = UiTokens.MakeRect("RefillNotice", supCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(820f, 44f));
            noticeRt.pivot = new Vector2(0.5f, 0f);
            string noticeTxt = string.IsNullOrEmpty(_soulAltarNotice)
                ? $"每次补充 +{supplyAmt} 魂晶，立刻恢复全技能狂放与高倍掉落！"
                : _soulAltarNotice;
            UiTokens.AddText(noticeRt, noticeTxt, 26, ArtLib.Hex("8A3E08"), TextAnchor.MiddleCenter, false, true, false);

            // ==================== 3. 更多获取途径 & 倍数快捷入口 ====================
            var pathCard = UiTokens.MakeRect("QuickPathCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -446f), new Vector2(864f, 166f));
            UiTokens.AddImage(pathCard, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FAF0D7"), false);

            var pHdr = UiTokens.MakeRect("PHdr", pathCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -14f), new Vector2(-44f, 38f));
            pHdr.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(pHdr, "更多获取 & 消耗倍数设置", 28, ArtLib.Hex("6B360C"), TextAnchor.MiddleLeft, false, true, false);

            UiTokens.MakeComicButton(pathCard, "GoBossBtn", new Vector2(0.5f, 0f), new Vector2(-274f, 18f), new Vector2(260f, 88f),
                "打妖王 +50晶", UiBtnStyle.Gold, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _router.OpenDrawer(DrawerKind.BossPreview);
                }, true);

            UiTokens.MakeComicButton(pathCard, "GoShopBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(260f, 88f),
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
                        _soulAltarNotice = "江湖坊市需完成前置主线解锁，先打妖王赢魂晶！";
                        RebuildContent(DrawerKind.SoulAltar);
                    }
                }, true);

            UiTokens.MakeComicButton(pathCard, "GoAutoBtn", new Vector2(0.5f, 0f), new Vector2(274f, 18f), new Vector2(260f, 88f),
                "调消耗倍数", UiBtnStyle.Jade, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _router.OpenDrawer(DrawerKind.AutoSettings);
                }, true);
        }
    }
}
