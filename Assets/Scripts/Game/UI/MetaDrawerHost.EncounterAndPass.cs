using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// Sprint 2 + Sprint 3 专属高质感 UI 模块（MetaDrawerHost.EncounterAndPass）：
    /// 1. 微创新 #1【墨火奇遇】3 大交互事件弹窗（招财金猪5连拍 / 剑仙传功3选1+观影全收 / 上古剑冢3连拔剑）；
    /// 2. 14 日循环【IAA 侠客战令 · 墨韵令】双轨全高货架（免费线 + 观影3次激活本季全14阶3×尊享线 + 一键全领）；
    /// 3. 全服 Top-30 天榜（战力天榜 / 推关天榜 / 周末镇魔杯）实机云端排行榜页签。
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        int _shopPrivilegeSubTab = 0; // 0=墨韵战令(14日循环) 1=观影特权(今日/终身)
        int _leaderboardSubTab = 0;   // 0=战力天榜 1=推关天榜 2=镇魔杯榜

        // ==================== 1. 微创新 #1：墨火奇遇交互弹窗 ====================

        public void OpenInkEncounterModal()
        {
            var enc = _session?.ActiveEncounter;
            if (enc == null || !enc.Active) return;

            string title = $"墨火奇遇 · {GameSession.GetEncounterTitle(enc.Kind)}";
            ShowSubModal(title, 956f, 1020f, body =>
            {
                // 顶部剩余停留倒计时 + 今日剩余奇遇次数横幅
                var topBar = UiTokens.MakeRect("EncTop", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(880f, 54f));
                UiTokens.AddImage(topBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.16f, 0.10f, 0.06f, 0.94f));
                UiTokens.AddText(topBar,
                    $"★ 江湖奇遇现世 · 今日余 {_session.DailyEncountersRemaining}/{GameSession.DailyEncounterCap} 次 · 纯免费零内购",
                    26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

                if (enc.Kind == InkEncounterKind.GoldenLootPig)
                    BuildEncounterPigBody(body, enc);
                else if (enc.Kind == InkEncounterKind.SwordImmortal)
                    BuildEncounterImmortalBody(body, enc);
                else if (enc.Kind == InkEncounterKind.AncientSwordTomb)
                    BuildEncounterTombBody(body, enc);
                else if (enc.Kind == InkEncounterKind.DemonWager)
                    BuildEncounterWagerBody(body, enc);
                else if (enc.Kind == InkEncounterKind.MasterBlacksmith)
                    BuildEncounterBlacksmithBody(body, enc);
                else
                    BuildEncounterFrenzyBody(body, enc);
            });
        }

        void BuildEncounterPigBody(RectTransform body, InkEncounterState enc)
        {
            // 中央金猪舞台卡片
            var stage = UiTokens.MakeRect("PigStage", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -74f), new Vector2(876f, 420f));
            UiTokens.AddImage(stage, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FAF0D7"));

            var glow = UiTokens.MakeRect("Glow", stage, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(268f, 268f));
            UiTokens.AddImage(glow, ArtLib.CircleSoft, new Color(1f, 0.78f, 0.22f, 0.42f), false, Image.Type.Simple);

            var pigSp = UiTokens.UiSprite("ic_encounter_pig") ?? UiTokens.UiSprite("ic_chest_gold");
            var pigImg = UiTokens.AddIcon(stage, "PigArt", pigSp, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(216f, 216f));
            pigImg.preserveAspect = true;

            // 5 拍进度条
            var tr = UiTokens.MakeRect("PigTrack", stage, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 74f), new Vector2(740f, 44f));
            UiTokens.AddImage(tr, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var trIn = UiTokens.MakeStretch("In", tr, 4f, 4f, 4f, 4f);
            UiTokens.AddImage(trIn, ArtLib.WhiteRect, ArtLib.Hex("3B2D22"));
            var fill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", trIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("F5B82E"), false, Image.Type.Filled);
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = Mathf.Clamp01(enc.PigTaps / 5f);
            UiTokens.AddText(tr, enc.PigBaseClaimed ? "★ 金猪破仓 5/5 · 已获魂晶 +15！" : $"连拍进度：{enc.PigTaps}/5（每拍爆铜钱+红晶，5拍爆魂晶！）",
                26, Color.white, TextAnchor.MiddleCenter, true, true);

            string summary = !string.IsNullOrEmpty(enc.LastResultMsg)
                ? enc.LastResultMsg
                : "猛拍招财金猪 5 下爆出海量铜钱、红晶与 +15 魂晶！";
            UiTokens.AddText(UiTokens.MakeRect("PigMsg", stage, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(836f, 46f)),
                summary, 26, ArtLib.Hex("8A3010"), TextAnchor.MiddleCenter, false, true);

            // 底部双大钮：猛拍金猪 + 观影双倍全收
            if (!enc.PigBaseClaimed)
            {
                UiTokens.MakeComicButton(body, "TapPigBtn", new Vector2(0.5f, 0f), new Vector2(0f, 224f), new Vector2(680f, 114f),
                    $"猛 拍 金 猪 爆 财 ({enc.PigTaps}/5)", UiBtnStyle.Gold, 36, () =>
                    {
                        if (_session.TryTapEncounterPig(out _, out _, out _, out bool done))
                        {
                            ProceduralSfx.I?.PlayCombo(done ? "levelup" : "loot", 0.85f);
                            if (done) ShadowForge.Platform.Haptics.Medium(); else ShadowForge.Platform.Haptics.Light();
                            _onChanged?.Invoke();
                            OpenInkEncounterModal();
                        }
                    });
            }

            string adLbl = enc.PigAdDoubled ? "✓ 双倍豪礼已收" : "▶ 观影双倍全收 (再送+20魂晶)";
            UiTokens.MakeComicButton(body, "PigDoubleAdBtn", new Vector2(0.5f, 0f), new Vector2(0f, 100f), new Vector2(680f, 96f),
                adLbl, enc.PigAdDoubled ? UiBtnStyle.Stone : UiBtnStyle.Jade, 30, () =>
                {
                    if (enc.PigAdDoubled)
                    {
                        ProceduralSfx.I?.Play("click", 0.45f);
                        return;
                    }
                    RewardGate.RequestReward("encounter_pig_2x", () =>
                    {
                        if (_session.TryClaimPigDoubleByAd(out _, out _, out _))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.90f);
                            _onChanged?.Invoke();
                            OpenInkEncounterModal();
                        }
                    });
                }, true);

            if (enc.PigBaseClaimed)
            {
                UiTokens.MakeComicButton(body, "CloseEncBtn", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(360f, 70f),
                    "满 载 而 归", UiBtnStyle.Crimson, 28, () =>
                    {
                        _session.DismissActiveEncounter();
                        HideSubModal();
                        _onChanged?.Invoke();
                    });
            }
        }

        void BuildEncounterImmortalBody(RectTransform body, InkEncounterState enc)
        {
            float scale = MetaConfig.GetStageEconomyScale(Math.Max(_session.Battle.StageIndex, _session.Profile.HighestStageCleared + 1));
            int dustGift = Math.Max(180, (int)Math.Round(240 * scale));

            var picks = new[]
            {
                (Title: "聚灵灌顶", Sub: "立得 魂晶 ×25（刷怪放技立刻爆神装！）", Icon: "ic_soul", Rarity: 4),
                (Title: "剑意淬体", Sub: "攻击 +20%（持续 10 分钟 · 实时暴涨战力！）", Icon: "ic_power_swords", Rarity: 5),
                (Title: "仙玉馈赠", Sub: $"立得 灵玉 ×60 + 红晶 ×{dustGift:N0}", Icon: "ic_jade", Rarity: 3),
            };

            for (int i = 0; i < 3; i++)
            {
                int pickIdx = i;
                var pk = picks[i];
                var row = UiTokens.MakeRect($"ImmPick_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f - i * 184f), new Vector2(876f, 168f));
                UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                var icBox = UiTokens.MakeRect("Ic", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(114f, 114f));
                icBox.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[pk.Rarity]);
                UiTokens.AddIcon(icBox, "Art", UiTokens.UiSprite(pk.Icon), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                var tRt = UiTokens.MakeRect("Txt", row, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(150f, 0f), new Vector2(-396f, 134f));
                tRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(tRt, $"【{pk.Title}】\n<color=#5A4736>{pk.Sub}</color>", 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.22f;

                UiTokens.MakeComicButton(row, "PickBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(214f, 84f),
                    enc.ImmortalResolved ? "已结缘" : "免费选此项",
                    enc.ImmortalResolved ? UiBtnStyle.Stone : UiBtnStyle.Gold, 28, () =>
                    {
                        if (enc.ImmortalResolved) { ProceduralSfx.I?.Play("click", 0.45f); return; }
                        if (_session.TryClaimImmortalPick(pickIdx, out _))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            OpenInkEncounterModal();
                        }
                    }, true);
            }

            if (!string.IsNullOrEmpty(enc.LastResultMsg))
            {
                var msgBar = UiTokens.MakeRect("ImmMsg", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 132f), new Vector2(876f, 64f));
                UiTokens.AddImage(msgBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.30f, 0.18f, 0.94f));
                UiTokens.AddText(msgBar, enc.LastResultMsg, 26, ArtLib.Hex("B8FFD0"), TextAnchor.MiddleCenter, true, true);
            }

            if (!enc.ImmortalResolved)
            {
                UiTokens.MakeComicButton(body, "ImmAllAdBtn", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(720f, 96f),
                    "▶ 观 影 三 项 全 收（全 部 拿 走！）", UiBtnStyle.Crimson, 32, () =>
                    {
                        RewardGate.RequestReward("encounter_immortal_all", () =>
                        {
                            if (_session.TryClaimImmortalAllByAd(out _))
                            {
                                ProceduralSfx.I?.Play("levelup", 0.92f);
                                _onChanged?.Invoke();
                                OpenInkEncounterModal();
                            }
                        });
                    });
            }
            else
            {
                UiTokens.MakeComicButton(body, "CloseImmBtn", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(460f, 88f),
                    "拜 谢 剑 仙 · 返 回", UiBtnStyle.Gold, 32, () =>
                    {
                        _session.DismissActiveEncounter();
                        HideSubModal();
                        _onChanged?.Invoke();
                    });
            }
        }

        void BuildEncounterTombBody(RectTransform body, InkEncounterState enc)
        {
            var pulls = new[]
            {
                (Title: "第一剑 · 青铜古剑", Desc: "保底史诗以上神兵\n魂晶+15 · 灵玉+20", CostLbl: "免费拔剑", Style: UiBtnStyle.Jade, Rarity: 3),
                (Title: "第二剑 · 玄铁重剑", Desc: "高概率传说神兵\n魂晶+20 · 灵玉+40", CostLbl: $"{GameSession.TombSecondPullDustCost}红晶拔剑", Style: UiBtnStyle.Gold, Rarity: 4),
                (Title: "第三剑 · 太古圣剑", Desc: "极高概率神话神兵\n魂晶+30·玉+60·符+1", CostLbl: "▶ 观影拔圣剑", Style: UiBtnStyle.Crimson, Rarity: 5),
            };

            for (int i = 0; i < 3; i++)
            {
                int pullIdx = i;
                var p = pulls[i];
                bool pulled = enc.TombPullsUsed > i;
                bool isNext = enc.TombPullsUsed == i;
                float cx = -296f + i * 296f;

                var card = UiTokens.MakeRect($"TombCard_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(cx, -88f), new Vector2(282f, 520f));
                card.pivot = new Vector2(0.5f, 1f);
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), isNext ? ArtLib.Hex("FAF0D2") : Color.white);

                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(150f, 150f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[p.Rarity]);
                var wpSp = ArtLib.Load($"Equip/wp_t{i + 3}") ?? UiTokens.UiSprite("ic_power_swords");
                UiTokens.AddIcon(icBox, "Art", wpSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(118f, 118f),
                    pulled ? new Color(0.5f, 0.5f, 0.5f, 0.75f) : Color.white);
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                UiTokens.AddText(UiTokens.MakeRect("Title", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -184f), new Vector2(264f, 44f)),
                    p.Title, 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                UiTokens.AddText(UiTokens.MakeRect("Desc", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -238f), new Vector2(264f, 134f)),
                    p.Desc, 26, ArtLib.Hex("5A4736"), TextAnchor.MiddleCenter, false, true).lineSpacing = 1.24f;

                string btnLbl = pulled ? "已拔出 ✓" : (isNext ? p.CostLbl : "待解锁");
                UiTokens.MakeComicButton(card, "PullBtn", new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(246f, 84f),
                    btnLbl, isNext ? p.Style : UiBtnStyle.Stone, 26, () =>
                    {
                        if (!isNext)
                        {
                            enc.LastResultMsg = pulled ? "此柄古剑已收入囊中！" : "请先拔出左侧前一柄古剑解锁！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenInkEncounterModal();
                            return;
                        }
                        if (pullIdx == 2)
                        {
                            RewardGate.RequestReward("encounter_tomb_pull3", () =>
                            {
                                if (_session.TryPullAncientTombSword(2, out _, out _))
                                {
                                    ProceduralSfx.I?.Play("levelup", 0.92f);
                                    _onChanged?.Invoke();
                                    OpenInkEncounterModal();
                                }
                            });
                        }
                        else if (_session.TryPullAncientTombSword(pullIdx, out _, out string resMsg))
                        {
                            ProceduralSfx.I?.Play("equip", 0.85f);
                            _onChanged?.Invoke();
                            OpenInkEncounterModal();
                        }
                        else
                        {
                            enc.LastResultMsg = resMsg;
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenInkEncounterModal();
                        }
                    }, true);
            }

            if (!string.IsNullOrEmpty(enc.LastResultMsg))
            {
                var msgBar = UiTokens.MakeRect("TombMsg", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 126f), new Vector2(876f, 70f));
                UiTokens.AddImage(msgBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.30f, 0.18f, 0.94f));
                UiTokens.AddText(UiTokens.MakeStretch("T", msgBar, 14f, 4f, 14f, 4f), enc.LastResultMsg, 26, ArtLib.Hex("B8FFD0"), TextAnchor.MiddleCenter, true, true);
            }

            if (enc.TombPullsUsed >= 1)
            {
                UiTokens.MakeComicButton(body, "LeaveTombBtn", new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(460f, 84f),
                    enc.TombPullsUsed >= 3 ? "神剑尽收 · 返回战斗" : "暂且收剑 · 返回", UiBtnStyle.Gold, 30, () =>
                    {
                        if (enc.TombPullsUsed >= 3) _session.DismissActiveEncounter();
                        HideSubModal();
                        _onChanged?.Invoke();
                    });
            }
        }

        void BuildEncounterWagerBody(RectTransform body, InkEncounterState enc)
        {
            float scale = MetaConfig.GetStageEconomyScale(Math.Max(_session.Battle.StageIndex, _session.Profile.HighestStageCleared + 1));
            int baseDust = Math.Max(220, (int)Math.Round(280 * scale));
            int winPct = Mathf.RoundToInt(Mathf.Clamp(0.68f + _session.Battle.Stats.CritRate * 0.45f, 0.68f, 0.94f) * 100f);

            var banner = UiTokens.MakeRect("WagerHero", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(876f, 240f));
            UiTokens.AddImage(banner, UiTokens.UiSprite("ui_slot_tier_5", UiTokens.UiSprite("ui_parchment_card")), Color.white, false, Image.Type.Sliced);
            UiTokens.AddIcon(banner, "Ic", UiTokens.UiSprite("ic_power_swords"), new Vector2(0f, 0.5f), new Vector2(84f, 0f), new Vector2(118f, 118f));
            var txtRt = UiTokens.MakeRect("Txt", banner, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(168f, 0f), new Vector2(-196f, 196f));
            txtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(txtRt,
                $"【剑魔残影现身赌约】\n稳收灵礼，或赌战剑魔赢取 3 倍稀缺珍材！\n<color=#FFE680>当前暴击加成预计胜率：{winPct}%（失利亦送慰问礼）</color>",
                26, Color.white, TextAnchor.MiddleLeft, true, true).lineSpacing = 1.28f;

            if (!string.IsNullOrEmpty(enc.LastResultMsg))
            {
                var msgBar = UiTokens.MakeRect("WagerMsg", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -342f), new Vector2(876f, 92f));
                UiTokens.AddImage(msgBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.30f, 0.18f, 0.95f));
                UiTokens.AddText(msgBar, enc.LastResultMsg, 26, ArtLib.Hex("B8FFD0"), TextAnchor.MiddleCenter, true, true);
            }

            if (!enc.TacticalResolved)
            {
                UiTokens.MakeComicButton(body, "WagerSafeBtn", new Vector2(0.5f, 0f), new Vector2(-224f, 174f), new Vector2(420f, 96f),
                    $"稳收(玉+65·红晶+{baseDust})", UiBtnStyle.Jade, 26, () =>
                    {
                        if (_session.TryResolveDemonWager(0, out _))
                        {
                            ProceduralSfx.I?.Play("loot", 0.82f);
                            _onChanged?.Invoke();
                            OpenInkEncounterModal();
                        }
                    });
                UiTokens.MakeComicButton(body, "WagerRiskBtn", new Vector2(0.5f, 0f), new Vector2(224f, 174f), new Vector2(420f, 96f),
                    $"力战剑魔 ({winPct}%赢3×)", UiBtnStyle.Gold, 28, () =>
                    {
                        if (_session.TryResolveDemonWager(1, out _))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.88f);
                            ShadowForge.Platform.Haptics.Medium();
                            _onChanged?.Invoke();
                            OpenInkEncounterModal();
                        }
                    });
                UiTokens.MakeComicButton(body, "WagerAdBtn", new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(720f, 96f),
                    "▶ 观影必胜全收（秘境令+2·精铁+15·唤灵符+1）", UiBtnStyle.Crimson, 28, () =>
                    {
                        RewardGate.RequestReward("encounter_wager_win", () =>
                        {
                            if (_session.TryResolveDemonWager(2, out _))
                            {
                                ProceduralSfx.I?.Play("levelup", 0.92f);
                                _onChanged?.Invoke();
                                OpenInkEncounterModal();
                            }
                        });
                    });
            }
            else
            {
                UiTokens.MakeComicButton(body, "CloseWagerBtn", new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(460f, 88f),
                    "收 礼 归 战", UiBtnStyle.Gold, 32, () =>
                    {
                        _session.DismissActiveEncounter();
                        HideSubModal();
                        _onChanged?.Invoke();
                    });
            }
        }

        void BuildEncounterBlacksmithBody(RectTransform body, InkEncounterState enc)
        {
            var banner = UiTokens.MakeRect("SmithHero", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(876f, 250f));
            UiTokens.AddImage(banner, UiTokens.UiSprite("ui_slot_tier_4", UiTokens.UiSprite("ui_parchment_card")), Color.white, false, Image.Type.Sliced);
            UiTokens.AddIcon(banner, "Ic", UiTokens.UiSprite("ic_enhance_stone") ?? UiTokens.UiSprite("nav_martial"), new Vector2(0f, 0.5f), new Vector2(84f, 0f), new Vector2(118f, 118f));
            var txtRt = UiTokens.MakeRect("Txt", banner, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(168f, 0f), new Vector2(-196f, 200f));
            txtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(txtRt,
                "【天工神匠云游至此】\n免耗铜钱与精铁，直接为当前最弱装备槽位免费淬炼升阶！\n<color=#FFE680>100% 换装无损继承 · 实时暴涨基础攻血</color>",
                26, Color.white, TextAnchor.MiddleLeft, true, true).lineSpacing = 1.28f;

            if (!string.IsNullOrEmpty(enc.LastResultMsg))
            {
                var msgBar = UiTokens.MakeRect("SmithMsg", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -352f), new Vector2(876f, 92f));
                UiTokens.AddImage(msgBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.30f, 0.18f, 0.95f));
                UiTokens.AddText(msgBar, enc.LastResultMsg, 26, ArtLib.Hex("B8FFD0"), TextAnchor.MiddleCenter, true, true);
            }

            if (!enc.TacticalResolved)
            {
                UiTokens.MakeComicButton(body, "SmithFreeBtn", new Vector2(0.5f, 0f), new Vector2(0f, 174f), new Vector2(700f, 102f),
                    "免 费 锻 造 +1 级（赠精铁×8）", UiBtnStyle.Gold, 32, () =>
                    {
                        if (_session.TryResolveMasterBlacksmith(false, out _, out _))
                        {
                            ProceduralSfx.I?.Play("upgrade", 0.88f);
                            ShadowForge.Platform.Haptics.Medium();
                            _onChanged?.Invoke();
                            OpenInkEncounterModal();
                        }
                    });
                UiTokens.MakeComicButton(body, "SmithAdBtn", new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(700f, 96f),
                    "▶ 观影大师连铸 +3 级（再赠红晶+灵玉）", UiBtnStyle.Crimson, 30, () =>
                    {
                        RewardGate.RequestReward("encounter_blacksmith_3x", () =>
                        {
                            if (_session.TryResolveMasterBlacksmith(true, out _, out _))
                            {
                                ProceduralSfx.I?.Play("levelup", 0.92f);
                                _onChanged?.Invoke();
                                OpenInkEncounterModal();
                            }
                        });
                    });
            }
            else
            {
                UiTokens.MakeComicButton(body, "CloseSmithBtn", new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(460f, 88f),
                    "拜 谢 神 匠 · 返 回", UiBtnStyle.Gold, 32, () =>
                    {
                        _session.DismissActiveEncounter();
                        HideSubModal();
                        _onChanged?.Invoke();
                    });
            }
        }

        void BuildEncounterFrenzyBody(RectTransform body, InkEncounterState enc)
        {
            var banner = UiTokens.MakeRect("FrenzyHero", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -80f), new Vector2(876f, 250f));
            UiTokens.AddImage(banner, UiTokens.UiSprite("ui_slot_tier_6", UiTokens.UiSprite("ui_parchment_card")), Color.white, false, Image.Type.Sliced);
            UiTokens.AddIcon(banner, "Ic", UiTokens.UiSprite("ic_soul"), new Vector2(0f, 0.5f), new Vector2(84f, 0f), new Vector2(118f, 118f));
            var txtRt = UiTokens.MakeRect("Txt", banner, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(168f, 0f), new Vector2(-196f, 200f));
            txtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(txtRt,
                "【墨火狂潮 · 战意沸腾】\n立刻引爆天地灵脉：攻速 +25% · 瞬充 50% 墨火剑意！\n<color=#FFE680>附赠海量魂晶，即刻享受疾风连斩清屏快感</color>",
                26, Color.white, TextAnchor.MiddleLeft, true, true).lineSpacing = 1.28f;

            if (!string.IsNullOrEmpty(enc.LastResultMsg))
            {
                var msgBar = UiTokens.MakeRect("FrenzyMsg", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -352f), new Vector2(876f, 92f));
                UiTokens.AddImage(msgBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.30f, 0.18f, 0.95f));
                UiTokens.AddText(msgBar, enc.LastResultMsg, 26, ArtLib.Hex("B8FFD0"), TextAnchor.MiddleCenter, true, true);
            }

            if (!enc.TacticalResolved)
            {
                UiTokens.MakeComicButton(body, "FrenzyFreeBtn", new Vector2(0.5f, 0f), new Vector2(0f, 174f), new Vector2(700f, 102f),
                    "免费开启 30秒狂潮（魂晶+30）", UiBtnStyle.Jade, 32, () =>
                    {
                        if (_session.TryActivateLootFrenzy(false, out _))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.88f);
                            ProceduralSfx.I?.PlayVoice("vo_skill_burst", 0.90f, 4.0f);
                            _onChanged?.Invoke();
                            OpenInkEncounterModal();
                        }
                    });
                UiTokens.MakeComicButton(body, "FrenzyAdBtn", new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(700f, 96f),
                    "▶ 观影极速狂潮 90秒（魂晶+60·灵玉+60）", UiBtnStyle.Crimson, 30, () =>
                    {
                        RewardGate.RequestReward("encounter_frenzy_90s", () =>
                        {
                            if (_session.TryActivateLootFrenzy(true, out _))
                            {
                                ProceduralSfx.I?.Play("levelup", 0.92f);
                                ProceduralSfx.I?.PlayVoice("vo_skill_burst", 0.90f, 4.0f);
                                _onChanged?.Invoke();
                                OpenInkEncounterModal();
                            }
                        });
                    });
            }
            else
            {
                UiTokens.MakeComicButton(body, "CloseFrenzyBtn", new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(460f, 88f),
                    "投 身 狂 潮 · 返 回", UiBtnStyle.Gold, 32, () =>
                    {
                        _session.DismissActiveEncounter();
                        HideSubModal();
                        _onChanged?.Invoke();
                    });
            }
        }

        // ==================== 2. 14 日循环 IAA 侠客战令（墨韵令） ====================

        void BuildShopBattlePassDeck(RectTransform deck)
        {
            _session.EnsureBattlePassSeasonSynced();
            int season = _session.BattlePassSeasonIndex;
            int bpLv = _session.BattlePassLevel;
            int bpXp = _session.BattlePassXp;
            int daysLeft = _session.BattlePassDaysLeft;
            int premAds = _session.BattlePassPremiumAdCount;
            bool premUnlocked = _session.IsBattlePassPremiumUnlocked;
            bool hasClaimable = _session.HasAnyBattlePassReward();

            // 顶部战令身份卡（158px 高，展示墨韵玉印 + 季数/等级/经验条 + 观影3次激活3×线/一键全领）
            var hdr = UiTokens.MakeRect("BpHeroCard", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(968f, 162f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_wood_header"), Color.white);

            var sealSp = UiTokens.UiSprite("ic_battlepass_seal") ?? UiTokens.UiSprite("ic_chest_gold");
            UiTokens.AddIcon(hdr, "Seal", sealSp, new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(114f, 114f));

            var infoRt = UiTokens.MakeRect("BpInfo", hdr, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(146f, -14f), new Vector2(510f, 80f));
            infoRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(infoRt,
                $"墨韵侠客令 · 第{season}季  <color=#8AFFA6>Lv.{bpLv}/14</color>\n<color=#FFE26A>满阶必得【赤焰焚天翼】 · 余{daysLeft}天</color>",
                26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleLeft, true, true).lineSpacing = 1.15f;

            // 经验条
            var xpTrack = UiTokens.MakeRect("BpXpTrack", hdr, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(146f, 16f), new Vector2(494f, 40f));
            xpTrack.pivot = new Vector2(0f, 0f);
            UiTokens.AddImage(xpTrack, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var xpIn = UiTokens.MakeStretch("In", xpTrack, 4f, 4f, 4f, 4f);
            UiTokens.AddImage(xpIn, ArtLib.WhiteRect, ArtLib.Hex("261D17"));
            var xpFill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", xpIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("5BE27A"), false, Image.Type.Filled);
            xpFill.fillMethod = Image.FillMethod.Horizontal;
            int curMod = bpLv >= GameSession.BattlePassTiers.Length ? GameSession.BattlePassXpPerLevel : (bpXp % GameSession.BattlePassXpPerLevel);
            xpFill.fillAmount = Mathf.Clamp01((float)curMod / GameSession.BattlePassXpPerLevel);
            UiTokens.AddText(xpTrack, bpLv >= 14 ? "已满 14 阶" : $"战令经验 {curMod}/{GameSession.BattlePassXpPerLevel}",
                26, Color.white, TextAnchor.MiddleCenter, true, true);

            // 右侧操作大钮：未激活尊享线优先【▶ 观影解锁3×线(X/3)】，有奖时一键全领！
            if (hasClaimable)
            {
                UiTokens.MakeComicButton(hdr, "BpClaimAll", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(284f, 94f),
                    "一 键 全 领", UiBtnStyle.Gold, 32, () =>
                    {
                        if (_session.TryClaimAllBattlePassRewards(out int cnt))
                        {
                            _shopNotice = $"★ 一键领取 {cnt} 项墨韵战令豪礼！";
                            ProceduralSfx.I?.Play("levelup", 0.92f);
                            ShadowForge.Platform.Haptics.Medium();
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Shop);
                        }
                    });
            }
            else if (!premUnlocked)
            {
                UiTokens.MakeComicButton(hdr, "BpUnlockPrem", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(292f, 94f),
                    $"▶ 激活3×线({premAds}/3)", UiBtnStyle.Crimson, 27, () =>
                    {
                        RewardGate.RequestReward("battlepass_premium", () =>
                        {
                            if (_session.TryWatchBattlePassPremiumAd(out bool done))
                            {
                                _shopNotice = done
                                    ? "★ 3× 墨韵尊享线已全季激活！速领 14 阶豪礼！"
                                    : $"尊享激活进度 {_session.BattlePassPremiumAdCount}/3（再送 +30 战令经验）";
                                ProceduralSfx.I?.Play("levelup", 0.88f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Shop);
                            }
                        });
                    });
            }
            else
            {
                var badge = UiTokens.MakeRect("PremOk", hdr, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(268f, 76f));
                badge.pivot = new Vector2(1f, 0.5f);
                UiTokens.AddImage(badge, UiTokens.UiSprite("ui_btn_jade"), Color.white);
                UiTokens.AddText(badge, "✓ 3×尊享已开", 26, Color.white, TextAnchor.MiddleCenter, true, true);
            }

            // 表头提示栏（与下方 LvBox / FreeCell / PremCell 三列像素级严格垂直对齐，单行零折行零碰撞！）
            var colBar = UiTokens.MakeRect("BpCols", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -264f), new Vector2(968f, 46f));
            UiTokens.AddImage(colBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.07f, 0.92f));
            var c0 = UiTokens.MakeRect("C0", colBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(96f, 40f));
            c0.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(c0, "阶位", 26, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
            var c1 = UiTokens.MakeRect("C1", colBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(118f, 0f), new Vector2(404f, 40f));
            c1.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(c1, "侠客免费线", 26, ArtLib.Hex("B8FFD0"), TextAnchor.MiddleCenter, true, true);
            var c2 = UiTokens.MakeRect("C2", colBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(534f, 0f), new Vector2(414f, 40f));
            c2.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(c2,
                premUnlocked ? "★ 墨韵3×尊享线(已启)" : $"★ 墨韵3×尊享(观影{premAds}/3)",
                26, ArtLib.Hex("FFE26A"), TextAnchor.MiddleCenter, true, true);

            // 可滚动 14 阶双轨列表
            var tiers = GameSession.BattlePassTiers;
            var content = MakeVerticalScrollContent(deck, "BpScroll", 316f, 12f, 16f + tiers.Length * 124f);
            for (int i = 0; i < tiers.Length; i++)
            {
                var td = tiers[i];
                int lv = td.Level;
                bool reached = bpLv >= lv;
                bool freeClaimed = _session.IsBattlePassTierClaimed(lv, false);
                bool canFree = _session.CanClaimBattlePassTier(lv, false);
                bool premClaimed = _session.IsBattlePassTierClaimed(lv, true);
                bool canPrem = _session.CanClaimBattlePassTier(lv, true);

                var row = UiTokens.MakeRect($"BpRow_{lv}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - i * 124f), new Vector2(960f, 114f));
                UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), reached ? ArtLib.Hex("FAF2DD") : Color.white);

                // 左侧阶位方章
                var lvBox = UiTokens.MakeRect("LvBox", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(92f, 76f));
                lvBox.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(lvBox, UiTokens.UiSprite("ui_bar_frame"), reached ? ArtLib.Hex("C88A22") : ArtLib.Hex("5A4D41"));
                UiTokens.AddText(lvBox, $"Lv.{lv}", 26, Color.white, TextAnchor.MiddleCenter, true, true);

                // 中左：免费线
                int freeScaled = _session.ScaleDailyCurrencyIfNeeded(td.FreeCur, td.FreeAmt);
                BuildBpRewardCell(row, 118f, 404f, td.FreeCur, freeScaled, freeClaimed, canFree, reached, false, premUnlocked, () =>
                {
                    if (freeClaimed) { _shopNotice = $"Lv.{lv} 免费线奖励已领取！"; ProceduralSfx.I?.Play("click", 0.45f); RebuildContent(DrawerKind.Shop); return; }
                    if (!reached) { _shopNotice = $"还差 {Math.Max(1, td.ReqXp - bpXp)} 战令经验达成 Lv.{lv}\n打秘境/签到/奇遇均涨经验！"; ProceduralSfx.I?.Play("click", 0.45f); RebuildContent(DrawerKind.Shop); return; }
                    if (_session.TryClaimBattlePassTier(lv, false))
                    {
                        _shopNotice = $"★ 已领 Lv.{lv} 免费礼：{ShopCurrencyName(td.FreeCur)}×{freeScaled:N0}";
                        ProceduralSfx.I?.Play("loot", 0.80f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Shop);
                    }
                });

                // 中右：3× 尊享线（Lv.14 终极大奖显眼展示【赤焰焚天翼】！）
                int premScaled = _session.ScaleDailyCurrencyIfNeeded(td.PremCur, td.PremAmt);
                BuildBpRewardCell(row, 534f, 414f, td.PremCur, premScaled, premClaimed, canPrem, reached, true, premUnlocked, () =>
                {
                    if (premClaimed) { _shopNotice = $"Lv.{lv} 尊享豪礼已领取！"; ProceduralSfx.I?.Play("click", 0.45f); RebuildContent(DrawerKind.Shop); return; }
                    if (!premUnlocked)
                    {
                        RewardGate.RequestReward("battlepass_premium", () =>
                        {
                            if (_session.TryWatchBattlePassPremiumAd(out bool done))
                            {
                                _shopNotice = done
                                    ? "★ 3× 墨韵尊享线已全季激活！满阶稳拿【赤焰焚天翼】！"
                                    : $"观影激活进度 {_session.BattlePassPremiumAdCount}/3（再送 +30 战令经验）";
                                ProceduralSfx.I?.Play("levelup", 0.88f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Shop);
                            }
                        });
                        return;
                    }
                    if (!reached) { _shopNotice = $"还差 {Math.Max(1, td.ReqXp - bpXp)} 战令经验解锁 Lv.{lv} 尊享礼！"; ProceduralSfx.I?.Play("click", 0.45f); RebuildContent(DrawerKind.Shop); return; }
                    if (_session.TryClaimBattlePassTier(lv, true))
                    {
                        _shopNotice = lv == 14
                            ? $"★ 获赠传说仙翼【赤焰焚天翼】+ {ShopCurrencyName(td.PremCur)}×{premScaled:N0}！"
                            : $"★ 已领 Lv.{lv} 尊享豪礼：{ShopCurrencyName(td.PremCur)}×{premScaled:N0}";
                        ProceduralSfx.I?.Play("levelup", 0.86f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Shop);
                    }
                }, isWingGrandPrize: lv == 14);
            }
        }

        void BuildBpRewardCell(RectTransform row, float x, float width, CurrencyType cur, int amt,
            bool claimed, bool canClaim, bool reached, bool isPrem, bool premUnlocked, Action onClick, bool isWingGrandPrize = false)
        {
            var cell = UiTokens.MakeRect(isPrem ? "PremCell" : "FreeCell", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 0f), new Vector2(width, 94f));
            cell.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(cell, UiTokens.UiSprite("ui_parchment_card"), isWingGrandPrize ? ArtLib.Hex("FFE9B2") : (isPrem ? ArtLib.Hex("F8E9C4") : Color.white));

            var iconSp = isWingGrandPrize ? (ArtLib.Load("Equip/wing_t4") ?? UiTokens.UiSprite(UiTokens.CurrencyIconKey(cur))) : UiTokens.UiSprite(UiTokens.CurrencyIconKey(cur));
            var icImg = UiTokens.AddIcon(cell, "Ic", iconSp, new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(58f, 58f));
            icImg.preserveAspect = true;
            var txtRt = UiTokens.MakeRect("T", cell, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(76f, 0f), new Vector2(-216f, 76f));
            txtRt.pivot = new Vector2(0f, 0.5f);
            string rewardLabel = isWingGrandPrize
                ? $"<color=#A82210>赤焰焚天翼</color>\n+{ShopCurrencyName(cur)}×{UiTokens.FormatCompactNum(amt)}"
                : $"{ShopCurrencyName(cur)}\n×{UiTokens.FormatCompactNum(amt)}";
            UiTokens.AddText(txtRt, rewardLabel, 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.08f;

            string btnLbl = claimed ? "已领" : (canClaim ? "领 取" : (isPrem && !premUnlocked ? "▶激活" : "未达"));
            UiBtnStyle st = canClaim ? (isPrem ? UiBtnStyle.Gold : UiBtnStyle.Jade)
                : (isPrem && !premUnlocked && !claimed ? UiBtnStyle.Crimson : UiBtnStyle.Stone);
            UiTokens.MakeComicButton(cell, "Btn", new Vector2(1f, 0.5f), new Vector2(-10f, 0f), new Vector2(130f, 68f),
                btnLbl, st, 26, onClick, true);
        }

        // ==================== 3. 全服 Top-30 天榜 & 周末镇魔杯 ====================

        void BuildGlobalLeaderboardTab()
        {
            GameApp.I?.RefreshCloudLeaderboardAsync(_leaderboardSubTab, () =>
            {
                if (_router != null && _router.CurrentDrawer == DrawerKind.Arena && _arenaTab == 1)
                    RebuildContent(DrawerKind.Arena);
            });

            // 顶部 3 榜切换条：战力天榜 | 推关天榜 | 镇魔杯榜
            string[] boardNames = { "战力天榜", "推关天榜", "镇魔杯榜" };
            for (int b = 0; b < 3; b++)
            {
                int bIdx = b;
                float bx = -326f + b * 326f;
                UiTokens.MakeComicButton(_fullBody, $"LbTab_{b}", new Vector2(0.5f, 1f), new Vector2(bx, -214f), new Vector2(310f, 66f),
                    boardNames[b], _leaderboardSubTab == b ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                    {
                        _leaderboardSubTab = bIdx;
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Arena);
                    });
            }

            // 周末镇魔杯状态与 20 人分组阶梯领奖横幅
            bool wkActive = _session.IsWeekendDemonCupActive;
            bool wkCan = _session.CanClaimWeekendCupReward;
            bool wkClaimed = _session.IsWeekendCupRewardClaimed;
            var entries = _session.GetLeaderboardEntries(_leaderboardSubTab, out int myRank, out int realCnt);
            _session.GetLeaderboardEntries(2, out int cupRank, out _);
            GameSession.GetWeekendCupTierInfo(cupRank, out string cupTier, out int cupShards, out int cupTk, out int cupJade, out _, out _);

            var cupBar = UiTokens.MakeRect("CupBanner", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(986f, 92f));
            UiTokens.AddImage(cupBar, UiTokens.UiSprite("ui_res_ribbon"),
                wkActive ? new Color(0.32f, 0.14f, 0.08f, 0.96f) : new Color(0.14f, 0.09f, 0.06f, 0.92f));

            string cupInfo = !string.IsNullOrEmpty(_arenaNotice)
                ? $"★ {_arenaNotice}"
                : (wkActive
                    ? $"★ 20人周末杯·第{cupRank}名【{cupTier}】\n可领 羽魂×{cupShards} · 唤灵符×{cupTk} · 灵玉×{cupJade}"
                    : $"20人分组赛 · 我方#{myRank}（真人{realCnt}位）\n周六/日按段位名次发羽魂×{cupShards}+唤灵符×{cupTk}");
            var cupTxtRt = UiTokens.MakeRect("CupT", cupBar, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(18f, 0f), new Vector2(wkActive ? -258f : -36f, 76f));
            cupTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(cupTxtRt, cupInfo, 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleLeft, true, true).lineSpacing = 1.06f;

            if (wkActive)
            {
                UiTokens.MakeComicButton(cupBar, "ClaimCupBtn", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(228f, 68f),
                    wkClaimed ? "本周已领" : (wkCan ? "领阶梯奖" : "去打镇魔"),
                    wkCan ? UiBtnStyle.Gold : (wkClaimed ? UiBtnStyle.Stone : UiBtnStyle.Crimson), 26, () =>
                    {
                        if (wkClaimed)
                        {
                            _arenaNotice = "本周末镇魔杯豪礼已领取，下周末再战！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Arena);
                            return;
                        }
                        if (!wkCan)
                        {
                            _dungeonTab = 0;
                            _router.OpenDrawer(DrawerKind.Dungeon);
                            return;
                        }
                        if (_session.TryClaimWeekendCupReward(out string msg))
                        {
                            _arenaNotice = msg;
                            ProceduralSfx.I?.Play("levelup", 0.90f);
                            ProceduralSfx.I?.PlayVoice("vo_victory", 0.88f, 4.0f);
                            ShadowForge.Platform.Haptics.Medium();
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Arena);
                        }
                    }, true);
            }

            // 江湖互助 · 借榜上豪侠剑灵助战条（异步轻社交，20 分钟全局攻血+12% · 王伤+15%）
            bool assistActive = _session.HasFriendAssistBuff;
            int assistLeft = _session.DailyFriendAssistLeft;
            long assistSec = _session.FriendAssistLeftSec;
            string topHelper = "太虚剑圣";
            for (int hi = 0; hi < entries.Count; hi++)
            {
                if (!entries[hi].IsSelf && !string.IsNullOrEmpty(entries[hi].Name))
                {
                    topHelper = entries[hi].Name;
                    break;
                }
            }
            var assistBar = UiTokens.MakeRect("FriendAssistBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -392f), new Vector2(986f, 102f));
            UiTokens.AddImage(assistBar, UiTokens.UiSprite("ui_parchment_card"), assistActive ? ArtLib.Hex("E8F7E8") : ArtLib.Hex("FAF1DD"));
            var assistTxtRt = UiTokens.MakeRect("AssistT", assistBar, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 0f), new Vector2(-276f, 68f));
            assistTxtRt.pivot = new Vector2(0f, 0.5f);
            string assistText = assistActive
                ? $"<color=#146B2E>★ 借【{_session.FriendAssistHelperName}】助战（余{assistSec / 60:00}:{assistSec % 60:00}）</color>\n攻血+12%·王伤+15% · 余 {assistLeft}/3 次"
                : $"借【{topHelper}】剑灵助战 · 余{assistLeft}/3次\n20分攻血+12%·王伤+15% + 魂晶×20";
            UiTokens.AddText(assistTxtRt, assistText, 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.05f;

            UiTokens.MakeComicButton(assistBar, "FriendAssistBtn", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(232f, 66f),
                assistLeft <= 0 ? "今日已满" : (assistActive ? $"续借({assistLeft}/3)" : "借灵助战"),
                assistLeft > 0 ? (assistActive ? UiBtnStyle.Jade : UiBtnStyle.Gold) : UiBtnStyle.Stone, 26, () =>
                {
                    if (_session.TryActivateFriendSpiritAssist(topHelper, false, out string msg))
                    {
                        _arenaNotice = msg;
                        ProceduralSfx.I?.Play("levelup", 0.88f);
                        ProceduralSfx.I?.PlayVoice("vo_skill_burst", 0.86f, 4.0f);
                        ShadowForge.Platform.Haptics.Medium();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Arena);
                    }
                    else
                    {
                        _arenaNotice = msg;
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Arena);
                    }
                }, true);

            // 可滚动 20人分组 / Top-30 排行榜单
            var content = MakeVerticalScrollContent(_fullBody, "LbScroll", 502f, 12f, 16f + entries.Count * 102f);
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var row = UiTokens.MakeRect($"LbRow_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - i * 102f), new Vector2(972f, 94f));
                Color rowBg = e.IsSelf ? ArtLib.Hex("FAF0C8") : (i < 3 ? ArtLib.Hex("F7EFE0") : Color.white);
                UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), rowBg);

                Color rkCol = i == 0 ? ArtLib.Hex("D89212") : (i == 1 ? ArtLib.Hex("7C8794") : (i == 2 ? ArtLib.Hex("A86332") : ArtLib.Hex("4D3E32")));
                var rkBox = UiTokens.MakeRect("Rk", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(82f, 64f));
                rkBox.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(rkBox, UiTokens.UiSprite("ui_bar_frame"), rkCol);
                UiTokens.AddText(rkBox, $"#{e.Rank}", 26, Color.white, TextAnchor.MiddleCenter, true, true);

                string badge = e.IsSelf ? "<color=#9E2218>【我】</color>"
                    : (e.IsRealPlayer ? "<color=#145C2B>【真人】</color>" : "<color=#6B4E32>【幻影】</color>");
                var nmRt = UiTokens.MakeRect("Nm", row, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(110f, 0f), new Vector2(-366f, 78f));
                nmRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(nmRt, $"{badge}{e.Name}\n<color=#6B5644>{e.Title}</color>", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.10f;

                string valTxt = _leaderboardSubTab == 0
                    ? $"战力 {UiTokens.FormatPowerNum(e.Power)}"
                    : (_leaderboardSubTab == 1 ? $"第 {e.Stage} 关" : $"伤害 {UiTokens.FormatCompactNum(e.DemonDamage)}");
                var valRt = UiTokens.MakeRect("Val", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(236f, 64f));
                valRt.pivot = new Vector2(1f, 0.5f);
                UiTokens.AddText(valRt, valTxt, 26, ArtLib.Hex("8B2810"), TextAnchor.MiddleRight, false, true);
            }
        }
    }
}
