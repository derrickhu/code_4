using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 《魂晶聚灵台》居中羊皮纸控制台（点击底栏中央 236×236 雕龙魂晶大球直达）：
    /// 1. 实时展示魂晶余量、今日已消耗与清晰价值公式（0 魂晶照常永动挂机，耗 M 魂晶 = (1+M) 选 1 择优 + 余装全化红晶 + 高品幸运）；
    /// 2. 6 档战斗催化倍率快切（省石 0× / 1× / 2× / 3× / 5× / 10×），与《自动战斗》共享唯一真相源；
    /// 3. 主动「聚魂爆发」（×1 / ×5 / ×10）：囤晶一键泄洪冲世界之树与极品神装，弱装自动静默化红晶绝不弹垃圾分解窗；
    /// 4. 纯 IAA 魂晶补给闭环：每日 3 次观影 +25 魂晶 + 一键直达妖王/坊市/仙盟。
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        string _soulAltarNotice = "";

        void BuildSoulAltarModal()
        {
            if (_session == null) return;
            _modalCard.sizeDelta = new Vector2(956f, 1210f);
            _txtModalTitle.text = "魂晶聚灵台";

            int soul = _session.GetCurrency(CurrencyType.SoulStone);
            int activeMult = _session.GetActiveSoulCatalystMultiplier();
            int maxMult = _session.GetMaxSoulCrystalMultiplier();
            int todaySpent = _session.TodaySoulSpent;
            float activeLuck = SimBalance.GetSoulCatalystLuckBonus(activeMult);

            // ==================== 1. 顶部魂晶能量总览卡 ====================
            var headCard = UiTokens.MakeRect("SoulHeadCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(876f, 180f));
            UiTokens.AddImage(headCard, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF6DC"), false);

            var orbBox = UiTokens.MakeRect("OrbShowcase", headCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(116f, 116f));
            orbBox.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", orbBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[2], false);
            UiTokens.AddIcon(orbBox, "OrbIc", UiTokens.UiSprite("ui_soul_crystal_orb"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f));
            UiTokens.AddImage(UiTokens.MakeStretch("Fr", orbBox), UiTokens.UiSprite("ui_slot_frame"), Color.white, false);

            var titleRt = UiTokens.MakeRect("StockTitle", headCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(154f, -16f), new Vector2(476f, 44f));
            titleRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(titleRt, $"魂晶余量：<color=#15488A>{soul:N0}</color>", 34, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true, false);

            string statusTxt = soul <= 0 ? "库存耗尽" : (activeMult <= 0 ? "省石囤晶" : $"催化中 ×{activeMult}");
            string statusBtnKey = soul <= 0 ? "ui_btn_crimson" : (activeMult <= 0 ? "ui_btn_gold" : "ui_btn_jade");
            var statusPill = UiTokens.MakeRect("StatusPill", headCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -16f), new Vector2(196f, 46f));
            statusPill.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(statusPill, UiTokens.UiSprite(statusBtnKey), Color.white, false);
            UiTokens.AddText(statusPill, statusTxt, 26,
                (soul > 0 && activeMult <= 0) ? UiTokens.TextDark : Color.white,
                TextAnchor.MiddleCenter, !(soul > 0 && activeMult <= 0), true, false);

            var subRt = UiTokens.MakeRect("StockSub", headCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(154f, -68f), new Vector2(-176f, 38f));
            subRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(subRt, $"今日已消耗：{todaySpent:N0} 枚 · 0魂晶照常挂机不断档", 26, UiTokens.TextSub, TextAnchor.MiddleLeft, false, true, false);

            var ruleRt = UiTokens.MakeRect("RuleFormula", headCard, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(154f, 14f), new Vector2(-176f, 40f));
            ruleRt.pivot = new Vector2(0f, 0f);
            UiTokens.AddText(ruleRt, "耗M魂晶 = (1+M)选1择优 + 必化M件红晶 + 高品幸运", 26, ArtLib.Hex("9E4808"), TextAnchor.MiddleLeft, false, true, false);

            // ==================== 2. 6 档战斗催化倍率快切卡 ====================
            var multCard = UiTokens.MakeRect("CatalystCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -198f), new Vector2(876f, 256f));
            UiTokens.AddImage(multCard, UiTokens.UiSprite("ui_parchment_card"), Color.white, false);

            var mHdr = UiTokens.MakeRect("MHdr", multCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -14f), new Vector2(-44f, 38f));
            mHdr.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(mHdr, $"战斗爆装催化倍率（当前上限 {maxMult}× · 随世界之树解锁）", 26, ArtLib.Hex("7A4212"), TextAnchor.MiddleLeft, false, true, false);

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

                string lbl = t == 0 ? "省石" : (unlocked ? $"{t}×" : $"{t}×锁");
                UiBtnStyle style = selected
                    ? UiBtnStyle.Gold
                    : (unlocked ? (t == 0 ? UiBtnStyle.Stone : UiBtnStyle.Jade) : UiBtnStyle.Stone);

                UiTokens.MakeComicButton(multCard, $"TierBtn_{t}", new Vector2(0.5f, 1f), new Vector2(x, -64f), new Vector2(btnW, 92f),
                    lbl, style, 28, () =>
                    {
                        if (_session.TrySetSoulCatalystMultiplier(t, out string err))
                        {
                            ProceduralSfx.I?.Play("click", 0.58f);
                            _soulAltarNotice = t == 0
                                ? "已切换【省石囤晶】模式：挂机不扣魂晶，留着等世界之树升阶再高倍泄洪！"
                                : $"已开启【{t}×魂晶催化】：每次掉装 {1 + t} 选 1 择优 · 高品 +{Mathf.RoundToInt(SimBalance.GetSoulCatalystLuckBonus(t) * 100)}%！";
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.SoulAltar);
                        }
                        else
                        {
                            ProceduralSfx.I?.Play("click", 0.40f);
                            _soulAltarNotice = string.IsNullOrEmpty(err) ? $"需{lockHint}解锁" : err;
                            RebuildContent(DrawerKind.SoulAltar);
                        }
                    }, true);
            }

            var detailRibbon = UiTokens.MakeRect("TierDetail", multCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(832f, 68f));
            UiTokens.AddImage(detailRibbon, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.08f, 0.92f), false);
            string detailTxt = activeMult <= 0
                ? "省石囤晶中：不扣魂晶照常爆基础装，等世界之树升阶再高倍泄洪！"
                : $"当前{activeMult}×：掉装耗{activeMult}晶 → {1 + activeMult}选1择优 · 高品+{Mathf.RoundToInt(activeLuck * 100)}% · 余{activeMult}装化红晶";
            UiTokens.AddText(detailRibbon, detailTxt, 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true, false);

            // ==================== 3. 主动「聚魂爆发」一键泄洪卡 ====================
            var burstCard = UiTokens.MakeRect("BurstCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -468f), new Vector2(876f, 278f));
            UiTokens.AddImage(burstCard, UiTokens.UiSprite("ui_parchment_card"), Color.white, false);

            var bHdr = UiTokens.MakeRect("BHdr", burstCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -14f), new Vector2(-44f, 38f));
            bHdr.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(bHdr, "主动聚魂爆发（囤晶一键泄洪 · 弱装自动化红晶不弹垃圾窗）", 26, ArtLib.Hex("7A4212"), TextAnchor.MiddleLeft, false, true, false);

            int[] bursts = { 1, 5, 10 };
            float[] bx = { -278f, 0f, 278f };
            for (int i = 0; i < bursts.Length; i++)
            {
                int cnt = bursts[i];
                bool enough = soul >= cnt;
                UiBtnStyle st = enough ? (cnt >= 10 ? UiBtnStyle.Crimson : UiBtnStyle.Gold) : UiBtnStyle.Stone;
                string label = cnt == 1 ? "聚魂 ×1" : (cnt == 5 ? "聚魂 ×5" : "聚魂 ×10");
                UiTokens.MakeComicButton(burstCard, $"BurstBtn_{cnt}", new Vector2(0.5f, 1f), new Vector2(bx[i], -64f), new Vector2(262f, 94f),
                    label, st, 32, () => ExecuteSoulBurstFromAltar(cnt), true);
            }

            var noticeBox = UiTokens.MakeRect("BurstNotice", burstCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(832f, 84f));
            UiTokens.AddImage(noticeBox, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FAF0D7"), false);
            string noticeTxt = string.IsNullOrEmpty(_soulAltarNotice)
                ? "囤了魂晶或差红晶升树？点上方【聚魂】即刻高品爆装！"
                : _soulAltarNotice;
            UiTokens.AddText(UiTokens.MakeStretch("T", noticeBox, 18f, 8f, 18f, 8f),
                noticeTxt, 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true, false);

            // ==================== 4. 纯 IAA 魂晶补给与快捷获取卡 ====================
            var supCard = UiTokens.MakeRect("SupplyCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -760f), new Vector2(876f, 296f));
            UiTokens.AddImage(supCard, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF6DC"), false);

            var sHdr = UiTokens.MakeRect("SHdr", supCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -14f), new Vector2(-44f, 38f));
            sHdr.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(sHdr, "魂晶补给与获取（每日观影补给 + 妖王/坊市/仙盟）", 26, ArtLib.Hex("7A4212"), TextAnchor.MiddleLeft, false, true, false);

            int adLeft = _session.DailySoulAdSupplyLeft;
            bool canAd = adLeft > 0;
            int supplyAmt = Mathf.Max(GameSession.SoulAdSupplyBaseAmount,
                Mathf.RoundToInt(GameSession.SoulAdSupplyBaseAmount * _session.LiveOpsSoulGainMult));
            string adLabel = canAd
                ? $"▶ 观影补给魂晶 +{supplyAmt}（今日余 {adLeft}/{GameSession.DailySoulAdSupplyMax}）"
                : "今日观影魂晶补给已领完（明日零点刷新）";

            UiTokens.MakeComicButton(supCard, "SoulAdSupplyBtn", new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(828f, 94f),
                adLabel, canAd ? UiBtnStyle.Jade : UiBtnStyle.Stone, 30, () =>
                {
                    if (!canAd)
                    {
                        ProceduralSfx.I?.Play("click", 0.40f);
                        _soulAltarNotice = "今日 3 次观影魂晶补给已领完，可前往挑战妖王或坊市兑换！";
                        RebuildContent(DrawerKind.SoulAltar);
                        return;
                    }
                    RewardGate.RequestReward("soul_supply", () =>
                    {
                        if (_session.TryClaimSoulAdSupply(out int gained))
                        {
                            ProceduralSfx.I?.Play("loot", 0.85f);
                            _soulAltarNotice = $"★ 魂晶补给到账！获得 魂晶 +{gained}，立即开高倍爽爆神装！";
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.SoulAltar);
                        }
                    });
                }, true);

            UiTokens.MakeComicButton(supCard, "GoBossBtn", new Vector2(0.5f, 0f), new Vector2(-278f, 18f), new Vector2(262f, 88f),
                "挑战妖王 +晶", UiBtnStyle.Gold, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _router.OpenDrawer(DrawerKind.BossPreview);
                }, true);

            UiTokens.MakeComicButton(supCard, "GoShopBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(262f, 88f),
                "江湖坊市换晶", UiBtnStyle.Gold, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    if (_session.IsFeatureUnlocked(FeatureId.Shop))
                    {
                        _shopTab = 2;
                        _router.OpenDrawer(DrawerKind.Shop);
                    }
                    else
                    {
                        _soulAltarNotice = "江湖坊市需完成前置主线解锁，先推主线赚魂晶！";
                        RebuildContent(DrawerKind.SoulAltar);
                    }
                }, true);

            UiTokens.MakeComicButton(supCard, "GoGuildBtn", new Vector2(0.5f, 0f), new Vector2(278f, 18f), new Vector2(262f, 88f),
                "仙盟讨伐魔尊", UiBtnStyle.Gold, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    if (_session.IsFeatureUnlocked(FeatureId.Guild))
                    {
                        _guildTab = 2;
                        _router.OpenDrawer(DrawerKind.Guild);
                    }
                    else
                    {
                        _soulAltarNotice = "仙盟将在通关第 6 关解锁，届时每日讨伐魔尊狂领魂晶！";
                        RebuildContent(DrawerKind.SoulAltar);
                    }
                }, true);
        }

        void ExecuteSoulBurstFromAltar(int burstCount)
        {
            int avail = _session.GetCurrency(CurrencyType.SoulStone);
            if (avail <= 0)
            {
                ProceduralSfx.I?.Play("click", 0.42f);
                _soulAltarNotice = "魂晶库存不足！点击下方【▶ 观影补给魂晶】立即补满 25 枚！";
                RebuildContent(DrawerKind.SoulAltar);
                return;
            }
            if (_session.SummonFromSoulCrystalBurst(burstCount, out var best, out int used, out bool wasEq, out int dustGained, out bool openedModal))
            {
                ProceduralSfx.I?.PlayCombo("soul_summon", 0.88f);
                string rName = best != null ? SimBalance.RarityNames[(int)best.Rarity] : "";
                if (openedModal)
                {
                    _soulAltarNotice = $"★ 聚魂×{used} 炼出 [{rName}] {best.Name}（余装化红晶 +{dustGained:N0}）！";
                    _router.CloseDrawer();
                    _onChanged?.Invoke();
                    return;
                }
                _soulAltarNotice = wasEq && best != null
                    ? $"★ 聚魂×{used} 极品直穿！换上 [{rName}]{best.Name} · 余装化红晶 +{dustGained:N0}"
                    : $"★ 聚魂×{used} 圆满！余装自动转化红晶 +{dustGained:N0}，速去升阶世界之树！";
                _onChanged?.Invoke();
                RebuildContent(DrawerKind.SoulAltar);
            }
        }
    }
}
