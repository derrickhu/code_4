using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 独立全屏【灵翼神兵阁】（DrawerKind.Wings）：
    /// - 严格遵循「顶部全局总加成卡 + 中部 2 列纯净视觉展台网格（零卡内按钮）+ 底部选中详情/领取/穿戴/升星操作卡」清爽标准；
    /// - 展示 3 对阶梯化国潮灵翼（墨羽青翎翼 / 赤焰焚天翼 / 太古万剑翼）+ 1 把限定光武（青龙偃月重剑）；
    /// - 拥有即全局永久叠加攻/血/暴/王伤，支持 0 耗自由穿戴/幻化与清晰纯 IAA 获取路径一键直达！
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        int _selectedWingGalleryIdx = 0; // 0..2 = Wings[0..2], 3 = LimitedCosmetics[0]
        string _wingHallNotice = "";

        void BuildWingsAndCosmeticsHall()
        {
            _session.MigrateLegacyEquippedWingIfNeeded();
            GameSession.CalcTotalWingAndCosmeticBonuses(
                _session.Profile,
                out float atkPct, out float hpPct,
                out float crit, out float critDmg,
                out float bossDmg, out float skillDmg);

            int ownedWings = _session.GetOwnedWingCount();
            int ownedCos = _session.IsLimitedCosmeticOwned(0) ? 1 : 0;
            string resTxt = $"已收 {ownedWings + ownedCos}/4  |  全局攻 +{atkPct * 100f:0}%  血 +{hpPct * 100f:0}%";
            SetFullHeader("灵翼神兵阁 · 活动珍品", "ic_jade", resTxt, "ui_talent_bg", false);

            int totalItems = WingAndCosmeticConfig.Wings.Length + WingAndCosmeticConfig.LimitedCosmetics.Length;
            _selectedWingGalleryIdx = Mathf.Clamp(_selectedWingGalleryIdx, 0, totalItems - 1);

            // 1. 顶部全局加成汇总卡（h = 152，清晰展示「拥有即永久叠加，外观 0 耗自由换」）
            var sumCard = UiTokens.MakeRect("WingTotalCard", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(1012f, 152f));
            UiTokens.AddImage(sumCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white);

            int activeWingId = _session.GetActiveWingId();
            var prevBox = UiTokens.MakeRect("ActivePrev", sumCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(124f, 118f));
            prevBox.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", prevBox), UiTokens.UiSprite("ui_slot_equipped"),
                activeWingId >= 0 ? UiTokens.RaritySlotColors[Mathf.Clamp((int)WingAndCosmeticConfig.GetWing(activeWingId).Rarity, 0, 6)] : new Color(0.28f, 0.24f, 0.20f, 0.90f));
            var prevSp = ArtLib.Load(activeWingId >= 0 ? WingAndCosmeticConfig.GetWing(activeWingId).ArtKey : "Equip/wing_t1");
            if (prevSp != null)
                UiTokens.AddIcon(prevBox, "Art", prevSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(108f, 90f),
                    activeWingId >= 0 ? Color.white : new Color(0.60f, 0.58f, 0.55f, 0.72f)).preserveAspect = true;
            UiTokens.AddImage(UiTokens.MakeStretch("Fr", prevBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

            string activeLbl = activeWingId >= 0
                ? $"当前穿戴：{WingAndCosmeticConfig.GetWing(activeWingId).Name} ({_session.GetWingStar(activeWingId)}★)"
                : "当前未穿戴灵翼（拥有任意灵翼即永久加战）";
            string statLine = atkPct > 0.001f
                ? $"全局 攻+{atkPct * 100f:0}% · 血+{hpPct * 100f:0}% · 暴+{crit * 100f:0.#}% · 王伤+{bossDmg * 100f:0}%"
                : "收集多对灵翼属性永久叠加 · 外观 0 耗自由幻化";

            var hdrInfo = UiTokens.MakeRect("SumInfo", sumCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(158f, -14f), new Vector2(-384f, 44f));
            hdrInfo.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(hdrInfo, activeLbl, 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            var subInfo = UiTokens.MakeRect("SumStats", sumCard, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(158f, 18f), new Vector2(-384f, 46f));
            subInfo.pivot = new Vector2(0f, 0f);
            UiTokens.AddText(subInfo, statLine, 26, ArtLib.Hex("145C2B"), TextAnchor.MiddleLeft, false, true);

            UiTokens.MakeComicButton(sumCard, "OpenWardrobeBtn", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(204f, 76f),
                "神兵衣柜", UiBtnStyle.Jade, 27, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.50f);
                    OpenTransmogWardrobe(EquipSlot.Weapon);
                }, true);

            // 1.5 操作反馈单行条（仅在操作后显示）
            bool hasFb = !string.IsNullOrEmpty(_wingHallNotice);
            if (hasFb)
            {
                var fbBar = UiTokens.MakeRect("WingFbBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -168f), new Vector2(1012f, 50f));
                UiTokens.AddImage(fbBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.30f, 0.17f, 0.94f));
                UiTokens.AddText(UiTokens.MakeStretch("T", fbBar, 14f, 2f, 14f, 2f), $"★ {_wingHallNotice}", 26, ArtLib.Hex("FFE98A"), TextAnchor.MiddleCenter, true, true);
            }

            // 2. 中部 2 列 × 2 行纯净大图标展台网格（零卡内按钮，大展台陈列 + 单行核心属性 + 点击选中看底部详情与获取途径！）
            float gridTop = hasFb ? -226f : -174f;
            const float cardW = 496f;
            const float cardH = 342f;
            const float gapX = 20f;
            const float gapY = 18f;

            for (int i = 0; i < totalItems; i++)
            {
                int idx = i;
                bool isWing = i < WingAndCosmeticConfig.Wings.Length;
                bool sel = idx == _selectedWingGalleryIdx;
                string name;
                string tag;
                string artKey;
                string cardBonusSummary;
                Rarity rar;
                bool owned;
                bool activeNow;
                int star = 0;
                bool canClaimNow = false;

                if (isWing)
                {
                    var w = WingAndCosmeticConfig.Wings[i];
                    name = w.Name;
                    tag = w.ShortTag;
                    artKey = w.ArtKey;
                    rar = w.Rarity;
                    star = _session.GetWingStar(i);
                    owned = star > 0;
                    activeNow = activeWingId == i;
                    int previewStar = Math.Max(1, star);
                    WingAndCosmeticConfig.CalcSingleWingBonus(i, previewStar, out float ba, out float bh, out _, out _, out float bb, out _);
                    cardBonusSummary = bb > 0.001f
                        ? $"全局 攻+{ba * 100f:0}% · 血+{bh * 100f:0}% · 王伤+{bb * 100f:0}%"
                        : $"全局 攻+{ba * 100f:0}% · 血+{bh * 100f:0}%";
                    if (i == 0 && _session.CanClaimStarterWingByDay3()) canClaimNow = true;
                    if (i == 2 && !_session.IsHonorMilestoneRewardClaimed(3) && _session.Profile.TotalAdWatches >= 30) canClaimNow = true;
                }
                else
                {
                    int cosIdx = i - WingAndCosmeticConfig.Wings.Length;
                    var c = WingAndCosmeticConfig.LimitedCosmetics[cosIdx];
                    name = c.Name;
                    tag = c.ShortTag;
                    artKey = c.ArtKey;
                    rar = c.Rarity;
                    owned = _session.IsLimitedCosmeticOwned(cosIdx);
                    activeNow = _session.GetActiveWeaponCosmeticId() == cosIdx;
                    cardBonusSummary = $"全局 攻+{c.AtkPct * 100f:0}% · 暴伤+{c.CritDmgBonus * 100f:0}%";
                    if (cosIdx == 0 && !_session.IsHonorMilestoneRewardClaimed(2) && _session.Profile.TotalAdWatches >= 15) canClaimNow = true;
                }

                int rarIdx = Mathf.Clamp((int)rar, 0, UiTokens.RaritySlotColors.Length - 1);
                int col = i % 2;
                int row = i / 2;
                float cx = (col == 0 ? -0.5f : 0.5f) * (cardW + gapX);
                float cy = gridTop - row * (cardH + gapY);

                var card = UiTokens.MakeRect($"WingGallery_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(cx, cy), new Vector2(cardW, cardH));
                card.pivot = new Vector2(0.5f, 1f);
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"),
                    sel ? ArtLib.Hex("FFF2C4") : (owned ? Color.white : ArtLib.Hex("E8E0D2")), true);
                if (sel)
                {
                    var rim = UiTokens.MakeStretch("SelRim", card, 0f, 0f, 0f, 0f);
                    UiTokens.AddImage(rim, UiTokens.UiSprite("ui_slot_frame"), ArtLib.Hex("D88412"), false);
                }

                card.gameObject.AddComponent<UiPressScale>();
                card.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedWingGalleryIdx = idx;
                    _wingHallNotice = "";
                    ProceduralSfx.I?.Play("click", 0.48f);
                    RebuildContent(DrawerKind.Wings);
                });

                // 左上状态章
                string statusTxt = activeNow ? "穿戴中" : (owned ? (isWing ? $"{star}★" : "已激活") : (canClaimNow ? "可领取" : "未解锁"));
                Color statusCol = activeNow ? ArtLib.Hex("1E8640") : (canClaimNow ? ArtLib.Hex("C84812") : (owned ? ArtLib.Hex("9E5E10") : ArtLib.Hex("5E5448")));
                var stPill = UiTokens.MakeColoredPill(card, "StPill", new Vector2(0f, 1f), new Vector2(12f, -12f), new Vector2(104f, 36f), statusCol, statusTxt, 26);
                stPill.pivot = new Vector2(0f, 1f);

                // 右上品阶章
                var rPill = UiTokens.MakeColoredPill(card, "RPill", new Vector2(1f, 1f), new Vector2(-12f, -12f), new Vector2(96f, 36f), RarityBadgeColor(rar), SimBalance.RarityNames[rarIdx], 26);
                rPill.pivot = new Vector2(1f, 1f);

                // 中央手绘大展图
                var artGlow = UiTokens.MakeRect("Glow", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(210f, 184f));
                UiTokens.AddImage(artGlow, ArtLib.CircleSoft, new Color(UiTokens.RaritySlotColors[rarIdx].r, UiTokens.RaritySlotColors[rarIdx].g, UiTokens.RaritySlotColors[rarIdx].b, owned ? 0.45f : 0.24f), false, Image.Type.Simple);
                var sp = ArtLib.Load(artKey);
                if (sp != null)
                {
                    var img = UiTokens.AddIcon(card, "Art", sp, new Vector2(0.5f, 1f), new Vector2(0f, -54f), isWing ? new Vector2(304f, 184f) : new Vector2(186f, 186f),
                        owned ? Color.white : new Color(0.76f, 0.72f, 0.68f, 0.92f));
                    img.preserveAspect = true;
                }

                // 底部名称 + 永久全局属性单行预览
                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 52f), new Vector2(468f, 40f)),
                    $"{name}  ·  <color=#6A5640>{tag}</color>", 27, UiTokens.RarityTextOnPaper[rarIdx], TextAnchor.MiddleCenter, false, true);
                UiTokens.AddText(UiTokens.MakeRect("St", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(468f, 36f)),
                    cardBonusSummary, 26, ArtLib.Hex("145C2B"), TextAnchor.MiddleCenter, false, true);

                if (canClaimNow)
                    UiTokens.MakeRedDot(card, new Vector2(-8f, -8f), 22f, startActive: true);
            }

            // 2.5 纯 IAA 珍品免费获取进度概览带（3 条真实路径进度，点击可快速选中对应珍品！）
            float trackY = gridTop - (cardH * 2f + gapY) - 18f;
            var trackStrip = UiTokens.MakeRect("WingTrackStrip", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, trackY), new Vector2(1012f, 108f));
            trackStrip.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(trackStrip, UiTokens.UiSprite("ui_parchment_panel"), Color.white);
            string[] trackTitles = { "入门 · 墨羽翼", "战令 · 赤焰翼", "荣誉 · 万剑翼" };
            string[] trackVals =
            {
                _session.GetWingStar(0) > 0 ? $"已拥有 {_session.GetWingStar(0)}★" : $"观影 {_session.Profile.TotalAdWatches}/3",
                _session.GetWingStar(1) > 0 ? $"已拥有 {_session.GetWingStar(1)}★" : $"战令 {_session.BattlePassLevel}/14阶",
                _session.GetWingStar(2) > 0 ? $"已拥有 {_session.GetWingStar(2)}★" : $"观影 {_session.Profile.TotalAdWatches}/30"
            };
            for (int t = 0; t < 3; t++)
            {
                int targetW = t;
                float tx = (t - 1) * 326f;
                var pill = UiTokens.MakeRect($"Track_{t}", trackStrip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(tx, 0f), new Vector2(312f, 82f));
                bool ownedT = _session.GetWingStar(t) > 0;
                UiTokens.AddImage(pill, UiTokens.UiSprite("ui_parchment_card"), ownedT ? ArtLib.Hex("E9F7E4") : ArtLib.Hex("F4ECDC"), true);
                pill.gameObject.AddComponent<UiPressScale>();
                pill.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedWingGalleryIdx = targetW;
                    ProceduralSfx.I?.Play("click", 0.45f);
                    RebuildContent(DrawerKind.Wings);
                });
                UiTokens.AddText(UiTokens.MakeRect("T", pill, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(292f, 34f)),
                    trackTitles[t], 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
                UiTokens.AddText(UiTokens.MakeRect("V", pill, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(292f, 34f)),
                    trackVals[t], 26, ownedT ? ArtLib.Hex("145C2B") : ArtLib.Hex("8A450A"), TextAnchor.MiddleCenter, false, true);
            }

            // 3. 底部选中详情与操作卡（h = 312，固定停靠底缘，绝无重叠！）
            var insp = UiTokens.MakeRect("WingInspector", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(1012f, 312f));
            UiTokens.AddImage(insp, UiTokens.UiSprite("ui_parchment_panel"), Color.white);

            bool selIsWing = _selectedWingGalleryIdx < WingAndCosmeticConfig.Wings.Length;
            if (selIsWing)
            {
                int wId = _selectedWingGalleryIdx;
                var wDef = WingAndCosmeticConfig.Wings[wId];
                int star = _session.GetWingStar(wId);
                bool owned = star > 0;
                int dispStar = Math.Max(1, star);
                int shards = _session.GetWingShards(wId);
                int needShards = WingAndCosmeticConfig.GetWingStarUpNeed(dispStar);
                int rarIdx = Mathf.Clamp((int)wDef.Rarity, 0, 6);
                WingAndCosmeticConfig.CalcSingleWingBonus(wId, dispStar, out float wa, out float wh, out float wc, out float wcd, out float wb, out float ws);

                var sock = UiTokens.MakeRect("SelSock", insp, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -16f), new Vector2(138f, 118f));
                sock.pivot = new Vector2(0f, 1f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", sock), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rarIdx]);
                var wsp = ArtLib.Load(wDef.ArtKey);
                if (wsp != null) UiTokens.AddIcon(sock, "Ic", wsp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124f, 94f)).preserveAspect = true;
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", sock), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                string title = owned ? $"{wDef.Name} · {star}★" : $"{wDef.Name} · 未解锁";
                var nmRt = UiTokens.MakeRect("Nm", insp, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(174f, -14f), new Vector2(480f, 44f));
                nmRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(nmRt, title, 28, UiTokens.RarityTextOnPaper[rarIdx], TextAnchor.MiddleLeft, false, true);

                var tagRt = UiTokens.MakeRect("Tag", insp, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -14f), new Vector2(320f, 44f));
                tagRt.pivot = new Vector2(1f, 1f);
                UiTokens.AddText(tagRt, $"{SimBalance.RarityNames[rarIdx]} · {wDef.ShortTag}", 26, UiTokens.TextSub, TextAnchor.MiddleRight, false, true);

                string bonusStr = $"永久加成：全局攻+{wa * 100f:0.#}% · 血+{wh * 100f:0.#}%";
                if (wb > 0.001f) bonusStr += $" · 王伤+{wb * 100f:0}%";
                else if (wcd > 0.001f) bonusStr += $" · 暴伤+{wcd * 100f:0}%";
                else if (ws > 0.001f) bonusStr += $" · 技伤+{ws * 100f:0}%";
                var effRt = UiTokens.MakeRect("Eff", insp, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(174f, -66f), new Vector2(-192f, 44f));
                effRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(effRt, bonusStr, 26, ArtLib.Hex("145C2B"), TextAnchor.MiddleLeft, false, true);

                string srcStr;
                if (owned)
                    srcStr = star >= 5 ? "已达满星 5★ · 全属性拉满" : $"羽魂升星：{shards}/{needShards} · {wDef.AcquireHint}";
                else if (wId == 0)
                    srcStr = $"获取：{wDef.AcquireHint}（观影 {_session.Profile.TotalAdWatches}/3 · 登录第 {_session.GetAccountAgeDay()} 天）";
                else if (wId == 2)
                    srcStr = $"获取：{wDef.AcquireHint}（当前累计观影 {_session.Profile.TotalAdWatches}/30）";
                else
                    srcStr = $"获取：{wDef.AcquireHint}（当前战令 Lv.{_session.BattlePassLevel}/14）";

                var srcRt = UiTokens.MakeRect("Src", insp, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(174f, -118f), new Vector2(-192f, 46f));
                srcRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(srcRt, srcStr, 26, owned ? UiTokens.TextDark : ArtLib.Hex("8A450A"), TextAnchor.MiddleLeft, false, true);

                // 底部按钮行
                bool canClaimTier0 = wId == 0 && !owned && _session.CanClaimStarterWingByDay3();
                bool canClaimTier3 = wId == 2 && !owned && !_session.IsHonorMilestoneRewardClaimed(3) && _session.Profile.TotalAdWatches >= 30;

                if (canClaimTier0 || canClaimTier3)
                {
                    int honorIdx = wId == 0 ? 0 : 3;
                    UiTokens.MakeComicButton(insp, "ClaimWingBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(560f, 82f),
                        $"立即领取【{wDef.Name}】", UiBtnStyle.Gold, 28, () =>
                        {
                            if (_session.TryClaimHonorMilestoneReward(honorIdx, out string msg))
                            {
                                _wingHallNotice = msg;
                                ProceduralSfx.I?.Play("levelup", 0.90f);
                                ShadowForge.Platform.Haptics.Medium();
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Wings);
                            }
                        }, true);
                }
                else if (!owned)
                {
                    string goLbl = wId == 1 ? "前往【墨韵战令】获取" : "前往【观影荣誉】查看进度";
                    UiTokens.MakeComicButton(insp, "GoAcquireWingBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(560f, 82f),
                        goLbl, UiBtnStyle.Crimson, 28, () =>
                        {
                            _shopTab = 3;
                            _shopPrivilegeSubTab = wId == 1 ? 0 : 1;
                            ProceduralSfx.I?.Play("click", 0.55f);
                            _router?.OpenDrawer(DrawerKind.Shop);
                        }, true);
                }
                else
                {
                    bool wearing = activeWingId == wId;
                    UiTokens.MakeComicButton(insp, "WearWingBtn", new Vector2(0.5f, 0f), new Vector2(-236f, 18f), new Vector2(448f, 82f),
                        wearing ? "隐藏外观" : "穿戴外观", wearing ? UiBtnStyle.Stone : UiBtnStyle.Gold, 28, () =>
                        {
                            if (_session.TryEquipWing(wearing ? -1 : wId, out string msg))
                            {
                                _wingHallNotice = msg;
                                ProceduralSfx.I?.Play("equip", 0.78f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Wings);
                            }
                        }, true);

                    bool canStar = star < 5 && shards >= needShards;
                    string starLbl = star >= 5 ? "已满 5★" : (canStar ? $"羽魂升星 ({shards}/{needShards})" : $"羽魂 {shards}/{needShards}");
                    UiTokens.MakeComicButton(insp, "StarWingBtn", new Vector2(0.5f, 0f), new Vector2(236f, 18f), new Vector2(448f, 82f),
                        starLbl, canStar ? UiBtnStyle.Jade : UiBtnStyle.Stone, 28, () =>
                        {
                            if (_session.TryStarUpWing(wId, out string msg))
                            {
                                _wingHallNotice = msg;
                                ProceduralSfx.I?.Play("levelup", 0.85f);
                                ProceduralSfx.I?.PlayVoice("vo_wing_unlock", 0.90f, 3.5f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Wings);
                            }
                            else
                            {
                                _wingHallNotice = $"{msg} · 重复获取同名灵翼自动转羽魂";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                RebuildContent(DrawerKind.Wings);
                            }
                        }, true);
                }
            }
            else
            {
                int cosId = _selectedWingGalleryIdx - WingAndCosmeticConfig.Wings.Length;
                var cDef = WingAndCosmeticConfig.LimitedCosmetics[cosId];
                bool owned = _session.IsLimitedCosmeticOwned(cosId);
                bool wearing = _session.GetActiveWeaponCosmeticId() == cosId;
                int rarIdx = Mathf.Clamp((int)cDef.Rarity, 0, 6);

                var sock = UiTokens.MakeRect("SelSock", insp, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -16f), new Vector2(138f, 118f));
                sock.pivot = new Vector2(0f, 1f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", sock), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rarIdx]);
                var csp = ArtLib.Load(cDef.ArtKey);
                if (csp != null) UiTokens.AddIcon(sock, "Ic", csp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f)).preserveAspect = true;
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", sock), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                var nmRt = UiTokens.MakeRect("Nm", insp, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(174f, -14f), new Vector2(480f, 44f));
                nmRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(nmRt, owned ? $"{cDef.Name} · 已拥有" : $"{cDef.Name} · 未解锁", 28, UiTokens.RarityTextOnPaper[rarIdx], TextAnchor.MiddleLeft, false, true);

                var tagRt = UiTokens.MakeRect("Tag", insp, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -14f), new Vector2(320f, 44f));
                tagRt.pivot = new Vector2(1f, 1f);
                UiTokens.AddText(tagRt, $"{SimBalance.RarityNames[rarIdx]} · {cDef.ShortTag}", 26, UiTokens.TextSub, TextAnchor.MiddleRight, false, true);

                var effRt = UiTokens.MakeRect("Eff", insp, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(174f, -66f), new Vector2(-192f, 44f));
                effRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(effRt, $"永久加成：全局攻+{cDef.AtkPct * 100f:0}% · 血+{cDef.HpPct * 100f:0}% · 暴伤+{cDef.CritDmgBonus * 100f:0}%", 26, ArtLib.Hex("145C2B"), TextAnchor.MiddleLeft, false, true);

                var srcRt = UiTokens.MakeRect("Src", insp, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(174f, -118f), new Vector2(-192f, 46f));
                srcRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(srcRt, $"获取：{cDef.AcquireHint}（当前累计观影 {_session.Profile.TotalAdWatches}/15）", 26, owned ? UiTokens.TextDark : ArtLib.Hex("8A450A"), TextAnchor.MiddleLeft, false, true);

                bool canClaimCos = !owned && !_session.IsHonorMilestoneRewardClaimed(2) && _session.Profile.TotalAdWatches >= 15;
                if (canClaimCos)
                {
                    UiTokens.MakeComicButton(insp, "ClaimCosBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(560f, 82f),
                        $"立即领取【{cDef.Name}】", UiBtnStyle.Gold, 28, () =>
                        {
                            if (_session.TryClaimHonorMilestoneReward(2, out string msg))
                            {
                                _wingHallNotice = msg;
                                ProceduralSfx.I?.Play("levelup", 0.90f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Wings);
                            }
                        }, true);
                }
                else if (!owned)
                {
                    UiTokens.MakeComicButton(insp, "GoHonorCosBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(560f, 82f),
                        "前往【观影荣誉】查看进度", UiBtnStyle.Crimson, 28, () =>
                        {
                            _shopTab = 3;
                            _shopPrivilegeSubTab = 1;
                            ProceduralSfx.I?.Play("click", 0.55f);
                            _router?.OpenDrawer(DrawerKind.Shop);
                        }, true);
                }
                else
                {
                    UiTokens.MakeComicButton(insp, "WearCosBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(520f, 82f),
                        wearing ? "恢复重剑原装外观" : "幻化穿戴此光武", wearing ? UiBtnStyle.Stone : UiBtnStyle.Gold, 28, () =>
                        {
                            if (_session.TryEquipWeaponCosmetic(wearing ? -1 : cosId, out string msg))
                            {
                                _wingHallNotice = msg;
                                ProceduralSfx.I?.Play("equip", 0.78f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Wings);
                            }
                        }, true);
                }
            }
        }
    }
}
