using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 宗门圣殿场景化地图 & 江湖坊市掌柜商店（完全对标视频 2 1:27~1:35）：
    /// - 宗门圣殿：整幅东方水墨仙山庭院（ui_sect_courtyard）+ 5 座交互古木浮空建筑牌匾（聚灵宝殿/演武成就殿/神兵图鉴塔/七日侠客行/境界渡劫台），点击弹羊皮纸详情弹窗！
    /// - 江湖坊市：顶部水墨白须掌柜 NPC 横幅（ui_shopkeeper_banner）+ 通关特惠宝箱横幅（超值2000%，全IAA零RMB！）+ 3×2 折扣羊皮纸货架（朱红超值丝带）+ 底部 4 六角页签！
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        int _codexModalTab = 0;

        // ==================== 1. 宗门山门：手绘水墨仙山建筑地图（对标视频 2 1:27~1:29！） ====================

        void BuildSectCourtyardMap()
        {
            int codex = _session.Profile.UnlockedCodexKeys.Count;
            float codexPct = Mathf.Min(50f, codex * 1.5f);
            int bestiary = _session.UnlockedBestiaryCount;
            float bestiaryPct = _session.GetBestiaryBonusPct() * 100f;
            SetFullHeader("宗门山门 · 仙山福地", "ic_jade", $"神兵 {codex}件(+{codexPct:0.#}%) · 妖魔 {bestiary}/18(+{bestiaryPct:0.#}%)", "ui_sect_courtyard", false);

            // 5 座建筑互动古木牌匾（精准对齐 ui_sect_courtyard.png 五大建筑地标！）
            bool rdSign = !_session.Profile.SignedInToday || (_session.PendingOfflineReward != null && _session.PendingOfflineReward.HasReward);
            bool rdAch = false;
            for (int a = 0; a < SkillAndTalentConfig.Achievements.Length; a++)
                if (_session.CanClaimAchievement(a)) { rdAch = true; break; }
            bool rdSeven = false;
            for (int g = 0; g < SkillAndTalentConfig.SevenDayTasks.Length; g++)
                if (_session.CanClaimSevenDay(g)) { rdSeven = true; break; }
            bool rdRealm = _session.CanRealmBreakthrough();

            AddSectLandmarkPlaque("聚灵宝殿", "每日签到 · 离线聚灵", new Vector2(0.50f, 0.72f), rdSign, () => OpenSectLandmarkModal(0));
            AddSectLandmarkPlaque("演武成就殿", "江湖伟业 · 领灵玉", new Vector2(0.24f, 0.49f), rdAch, () => OpenSectLandmarkModal(1));
            AddSectLandmarkPlaque("神兵妖魔图鉴", $"神兵{codex} · 妖魔{bestiary}/18", new Vector2(0.78f, 0.51f), false, () => OpenSectLandmarkModal(3));
            AddSectLandmarkPlaque("七日侠客行", "七日豪礼冲刺", new Vector2(0.24f, 0.22f), rdSeven, () => OpenSectLandmarkModal(2));
            AddSectLandmarkPlaque("境界渡劫台", $"当前：{_session.CurrentRealm.Name}", new Vector2(0.76f, 0.24f), rdRealm, () =>
            {
                _router.OpenDrawer(DrawerKind.Realm);
            });
        }

        void AddSectLandmarkPlaque(string title, string sub, Vector2 anchor, bool hasRedDot, Action onClick)
        {
            var rt = UiTokens.MakeRect("Landmark_" + title, _fullBody, anchor, anchor, Vector2.zero, new Vector2(348f, 118f));
            UiTokens.AddImage(rt, UiTokens.UiSprite("ui_plaque_wood"), Color.white, true);
            UiTokens.AddText(UiTokens.MakeRect("T", rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(310f, 40f)),
                title, 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
            UiTokens.AddText(UiTokens.MakeRect("S", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(310f, 34f)),
                sub, 22, ArtLib.Hex("EFE6D6"), TextAnchor.MiddleCenter, true, false);

            if (hasRedDot)
                UiTokens.AddIcon(rt, "Dot", UiTokens.UiSprite("ui_red_dot"), new Vector2(1f, 1f), new Vector2(-12f, -10f), new Vector2(30f, 30f));

            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                onClick?.Invoke();
            });
        }

        void OpenSectLandmarkModal(int kind)
        {
            if (kind == 0) // 聚灵宝殿（签到 + 离线收益）
            {
                ShowSubModal("聚灵宝殿 · 宗门俸禄", 880f, 760f, body =>
                {
                    int codex = _session.Profile.UnlockedCodexKeys.Count;
                    int dayIdx = _session.Profile.SignInDaysClaimed % MetaConfig.SignInRewards.Length;
                    var todayReward = MetaConfig.SignInRewards[dayIdx];

                    var card = UiTokens.MakeRect("Info", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(800f, 430f));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                    UiTokens.AddIcon(card, "Gate", UiTokens.UiSprite("nav_sect"), new Vector2(0f, 0.5f), new Vector2(34f, 0f), new Vector2(154f, 154f));

                    string info =
                        $"离线聚灵产率：\n  铜钱 +{Mathf.RoundToInt(390 * (1f + (_session.Profile.StageIndex - 1) * 0.32f))}/小时\n  红晶 +{Mathf.RoundToInt(390 * (1f + (_session.Profile.StageIndex - 1) * 0.32f))}/小时\n\n" +
                        $"神兵图鉴：已收录 {codex} 件（全属性 +{Mathf.Min(60f, codex * 1.5f):0.#}%）\n" +
                        $"第 {dayIdx + 1} 日签到：{todayReward.Label}";
                    var txtRt = UiTokens.MakeRect("Txt", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(210f, 0f), new Vector2(-228f, 370f));
                    txtRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(txtRt, info, 24, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.28f;

                    bool canSign = !_session.Profile.SignedInToday;
                    UiTokens.MakeComicButton(body, "SignBtn", new Vector2(0.5f, 0f), new Vector2(0f, 38f), new Vector2(540f, 94f),
                        canSign ? $"领取今日签到 · {todayReward.Label}" : "今日已签到，明日再来",
                        canSign ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                        {
                            if (_session.TryClaimDailySignIn())
                            {
                                ProceduralSfx.I?.Play("loot", 0.8f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Sect);
                                OpenSectLandmarkModal(0);
                            }
                        }, canSign);
                });
            }
            else if (kind == 1) // 演武成就殿
            {
                ShowSubModal("演武成就殿 · 江湖伟业", 900f, 940f, body =>
                {
                    for (int i = 0; i < SkillAndTalentConfig.Achievements.Length; i++)
                    {
                        int aid = i;
                        var a = SkillAndTalentConfig.Achievements[i];
                        int prog = Mathf.Min(_session.GetAchievementProgress(aid), a.Target);
                        bool claimed = _session.IsAchievementClaimed(aid);
                        bool can = _session.CanClaimAchievement(aid);

                        var row = UiTokens.MakeRect($"Ach_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f - i * 124f), new Vector2(820f, 112f));
                        UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                        UiTokens.AddIcon(row, "Ic", UiTokens.UiSprite("ic_jade"), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(62f, 62f));
                        var tRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(510f, 92f));
                        tRt.pivot = new Vector2(0f, 0.5f);
                        UiTokens.AddText(tRt, $"{a.Title}\n进度 {prog}/{a.Target}  ·  灵玉 +{a.RewardJade}", 23, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                        UiTokens.MakeComicButton(row, "Claim", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(180f, 70f),
                            claimed ? "已领取" : (can ? "领 取" : "进行中"), can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 23, () =>
                            {
                                if (_session.TryClaimAchievement(aid))
                                {
                                    ProceduralSfx.I?.Play("levelup", 0.78f);
                                    _onChanged?.Invoke();
                                    RebuildContent(DrawerKind.Sect);
                                    OpenSectLandmarkModal(1);
                                }
                            }, can);
                    }
                });
            }
            else if (kind == 2) // 七日侠客行
            {
                ShowSubModal("七日侠客行 · 冲刺豪礼", 900f, 980f, body =>
                {
                    for (int i = 0; i < 6 && i < SkillAndTalentConfig.SevenDayTasks.Length; i++)
                    {
                        int gid = i;
                        var g = SkillAndTalentConfig.SevenDayTasks[i];
                        int prog = Mathf.Min(_session.GetSevenDayProgress(gid), g.Target);
                        bool claimed = _session.IsSevenDayClaimed(gid);
                        bool can = _session.CanClaimSevenDay(gid);

                        var row = UiTokens.MakeRect($"Goal_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f - i * 130f), new Vector2(820f, 118f));
                        UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                        UiTokens.AddIcon(row, "Ic", UiTokens.UiSprite(UiTokens.CurrencyIconKey(g.RewardCur)), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(64f, 64f));
                        var tRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(98f, 0f), new Vector2(510f, 92f));
                        tRt.pivot = new Vector2(0f, 0.5f);
                        UiTokens.AddText(tRt, $"{g.Title}\n进度 {prog}/{g.Target}  ·  奖励 ×{g.RewardAmt}", 23, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                        UiTokens.MakeComicButton(row, "Claim", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(180f, 70f),
                            claimed ? "已领取" : (can ? "领 取" : "未达成"), can ? UiBtnStyle.Jade : UiBtnStyle.Stone, 23, () =>
                            {
                                if (_session.TryClaimSevenDay(gid))
                                {
                                    ProceduralSfx.I?.Play("levelup", 0.78f);
                                    _onChanged?.Invoke();
                                    RebuildContent(DrawerKind.Sect);
                                    OpenSectLandmarkModal(2);
                                }
                            }, can);
                    }
                });
            }
            else // 神兵妖魔双页签图鉴塔（18 席水墨妖魔/首领图鉴 + 神兵图鉴）
            {
                ShowSubModal("神兵妖魔图鉴塔", 920f, 1080f, body =>
                {
                    int bCnt = _session.UnlockedBestiaryCount;
                    int eqCnt = _session.Profile.UnlockedCodexKeys.Count;

                    UiTokens.MakeComicButton(body, "TabBestiary", new Vector2(0.5f, 1f), new Vector2(-212f, -10f), new Vector2(400f, 64f),
                        $"妖魔图鉴 ({bCnt}/18)", _codexModalTab == 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                        {
                            _codexModalTab = 0;
                            OpenSectLandmarkModal(3);
                        });
                    UiTokens.MakeComicButton(body, "TabEquipCodex", new Vector2(0.5f, 1f), new Vector2(212f, -10f), new Vector2(400f, 64f),
                        $"神兵图鉴 ({eqCnt}件)", _codexModalTab == 1 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                        {
                            _codexModalTab = 1;
                            OpenSectLandmarkModal(3);
                        });

                    if (_codexModalTab == 0)
                    {
                        float bPct = _session.GetBestiaryBonusPct() * 100f;
                        var sumBar = UiTokens.MakeRect("BestiarySum", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -84f), new Vector2(842f, 46f));
                        UiTokens.AddImage(sumBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.06f, 0.90f));
                        UiTokens.AddText(sumBar, $"已斩获 {bCnt}/18 席 · 永久全属性 +{bPct:0.#}% (上限25%) · 首杀赠灵玉", 22, ArtLib.Hex("FFE9A0"), TextAnchor.MiddleCenter, true, true);

                        // 3 列 × 6 行一屏完整展示全部 12 小怪 + 6 独立章节首领（零截断、零重叠、>=22px 清晰字体！）
                        for (int i = 0; i < EnemyCatalog.Templates.Length; i++)
                        {
                            var def = EnemyCatalog.Templates[i];
                            bool unlocked = _session.IsBestiaryUnlocked(def.Type);
                            int col = i % 3;
                            int row = i / 3;
                            float cx = -284f + col * 284f;
                            float cy = -142f - row * 134f;

                            var card = UiTokens.MakeRect($"Best_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(cx, cy), new Vector2(272f, 124f));
                            card.pivot = new Vector2(0.5f, 1f);
                            Color cardBg = def.IsBoss
                                ? (unlocked ? ArtLib.Hex("FAE8C8") : ArtLib.Hex("E2D5BE"))
                                : (unlocked ? Color.white : ArtLib.Hex("E6DDD0"));
                            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), cardBg);

                            var thumb = UiTokens.MakeRect("Thumb", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(96f, 96f));
                            thumb.pivot = new Vector2(0f, 0.5f);
                            UiTokens.AddImage(UiTokens.MakeStretch("Bg", thumb), UiTokens.UiSprite("ui_slot_equipped"),
                                def.IsBoss ? UiTokens.RaritySlotColors[4] : (def.IsElite ? UiTokens.RaritySlotColors[3] : UiTokens.RaritySlotColors[1]));
                            var sp = ArtLib.Load(def.ArtKey);
                            UiTokens.AddIcon(thumb, "Art", sp ?? ArtLib.CircleSoft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84f, 84f),
                                unlocked ? Color.white : new Color(0.16f, 0.14f, 0.12f, 0.78f));
                            UiTokens.AddImage(UiTokens.MakeStretch("Fr", thumb), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                            var txtRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(114f, 0f), new Vector2(-120f, 102f));
                            txtRt.pivot = new Vector2(0f, 0.5f);
                            string subCol = unlocked ? (def.IsBoss ? "#9E2218" : "#1D6B32") : "#6E5D4B";
                            string subTxt = unlocked ? $"{def.RoleLabel}" : $"未遭遇";
                            UiTokens.AddText(txtRt, $"{def.Name}\n<color={subCol}>{subTxt}</color>", 22,
                                unlocked ? UiTokens.TextDark : UiTokens.TextSub, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.18f;
                        }
                    }
                    else
                    {
                        var box = UiTokens.MakeRect("CodexBox", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(840f, 840f));
                        UiTokens.AddImage(box, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                        string listTxt = $"★ 已点亮神兵图鉴：{eqCnt} 条（全属性 +{Mathf.Min(50f, eqCnt * 1.5f):0.#}%，上限 50%）\n首次穿戴新阶装备自动点亮并赠 +20 灵玉\n\n已收录条目：\n";
                        for (int i = 0; i < Math.Min(28, eqCnt); i++)
                            listTxt += (i % 4 == 0 ? "\n  " : "  ·  ") + _session.Profile.UnlockedCodexKeys[i];
                        UiTokens.AddText(UiTokens.MakeStretch("T", box, 30f, 24f, 30f, 24f), listTxt, 24, UiTokens.TextDark, TextAnchor.UpperLeft, false, true).lineSpacing = 1.28f;
                    }
                });
            }
        }

        // ==================== 2. 江湖坊市：掌柜横幅 + 4页签 + 100% IAA 折扣货架（对标视频 2 1:30~1:35！） ====================

        void BuildShopkeeperMarket()
        {
            int jade = _session.GetCurrency(CurrencyType.Jade);
            int gold = _session.GetCurrency(CurrencyType.Gold);
            string[] tabs = { "每日福利", "每日特惠", "铜钱坊", "侠客特权" };
            SetFullHeader($"江湖坊市 · {tabs[_shopTab]}", "ic_jade", $"灵玉 {jade}  |  铜钱 {gold}  |  观影 {_session.Profile.TotalAdWatches}次", "ui_talent_bg", true);

            BuildBottomHexTabs(tabs, _shopTab, idx =>
            {
                _shopTab = idx;
                RebuildContent(DrawerKind.Shop);
            });

            // 1. 顶部水墨白须掌柜 NPC 横幅（高 356px，完全对标视频 2 1:30 商店老板横幅！）
            var banner = UiTokens.MakeRect("ShopBanner", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1024f, 356f));
            UiTokens.AddImage(banner, UiTokens.UiSprite("ui_shopkeeper_banner"), Color.white, true, Image.Type.Simple);

            // 右侧掌柜招牌语录（纯武侠味，去 AI 自夸词！）
            var bubble = UiTokens.MakeRect("Greeting", banner, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 24f), new Vector2(360f, 148f));
            UiTokens.AddImage(bubble, UiTokens.UiSprite("ui_plaque_wood"), Color.white);
            UiTokens.AddText(bubble, "★ 大侠珍宝坊 ★\n江湖百宝 · 每日上新", 24, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true).lineSpacing = 1.28f;

            // 2. 下半宣纸陈列区
            var deck = UiTokens.MakeStretch("ShopDeck", _fullBody, 0f, 0f, 0f, 368f);
            UiTokens.AddImage(deck, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            switch (_shopTab)
            {
                case 0: BuildShopDailyWelfareDeck(deck); break;
                case 1: BuildShopMilestoneDeck(deck, jade); break;
                case 2: BuildShopCoinOffersDeck(deck); break;
                default: BuildShopPrivilegeDeck(deck); break;
            }
        }

        void BuildShopDailyWelfareDeck(RectTransform deck)
        {
            // 顶部主打通关特惠宝箱横幅（对标视频 2 1:31 顶部「通关特惠礼 · 超值2000%」—— 严格全 IAA 免费/灵玉，绝无 RMB！）
            var mp = GameSession.MilestonePacks[0];
            bool mpClaimed = _session.IsMilestonePackClaimed(0);
            bool mpCan = _session.CanClaimMilestonePack(0);

            var feat = UiTokens.MakeRect("FeaturedPack", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(976f, 226f));
            UiTokens.AddImage(feat, UiTokens.UiSprite("ui_wood_header"), Color.white);
            UiTokens.AddIcon(feat, "Chest", UiTokens.UiSprite("ic_chest_gold"), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(160f, 160f));

            var rib = UiTokens.MakeRect("Rib", feat, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(194f, -14f), new Vector2(216f, 50f));
            UiTokens.AddImage(rib, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
            UiTokens.AddText(rib, mp.Tag, 22, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);

            var fTxt = UiTokens.MakeRect("FTxt", feat, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(198f, -22f), new Vector2(490f, 128f));
            fTxt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(fTxt, $"{mp.Title}\n内含：魂晶 ×{mp.Amount1} + 唤灵符 ×{mp.Amount2}", 25, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleLeft, true, true);

            UiTokens.MakeComicButton(feat, "ClaimMp", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(256f, 90f),
                mpClaimed ? "已领取" : "免 费 领 取", mpCan ? UiBtnStyle.Gold : UiBtnStyle.Stone, 27, () =>
                {
                    if (_session.TryClaimMilestonePack(0))
                    {
                        ProceduralSfx.I?.Play("levelup", 0.9f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Shop);
                    }
                }, mpCan);

            // 下方 3×2 大号每日福利折扣货架（316×370，大图标 + 24px 名称 + 76px 高大钮，彻底消灭底部空白！）
            for (int i = 0; i < GameSession.DailyFreeGifts.Length; i++)
            {
                int gid = i;
                var gift = GameSession.DailyFreeGifts[i];
                bool claimed = _session.IsDailyFreeGiftClaimed(gid);
                int col = i % 3;
                int row = i / 3;
                float x = -328f + col * 328f;
                float y = -260f - row * 388f;

                var card = UiTokens.MakeRect($"Gift_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(316f, 370f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                // 右上朱红超值丝带（放大至 22px 满足全游大字可读底线！）
                var tag = UiTokens.MakeRect("Tag", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, -10f), new Vector2(182f, 46f));
                tag.pivot = new Vector2(1f, 1f);
                UiTokens.AddImage(tag, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
                UiTokens.AddText(tag, gift.Tag, 22, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);

                UiTokens.AddIcon(card, "Ic", UiTokens.UiSprite(UiTokens.CurrencyIconKey(gift.Reward)), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(124f, 124f));
                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(294f, 56f)),
                    $"{gift.Title} ×{gift.Amount}", 24, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                UiTokens.MakeComicButton(card, "Claim", new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(262f, 76f),
                    claimed ? "今日已领" : (gift.RequireAd ? "▶ 免费领取" : "免费领取"),
                    claimed ? UiBtnStyle.Stone : (gift.RequireAd ? UiBtnStyle.Gold : UiBtnStyle.Jade), 25, () =>
                    {
                        if (claimed) return;
                        if (gift.RequireAd)
                        {
                            RewardGate.RequestReward("shop_gift_" + gid, () =>
                            {
                                _session.TryClaimDailyFreeGift(gid);
                                ProceduralSfx.I?.Play("loot", 0.8f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Shop);
                            });
                        }
                        else if (_session.TryClaimDailyFreeGift(gid))
                        {
                            ProceduralSfx.I?.Play("loot", 0.8f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Shop);
                        }
                    }, !claimed);
            }
        }

        void BuildShopMilestoneDeck(RectTransform deck, int jade)
        {
            UiTokens.AddText(UiTokens.MakeRect("Hdr", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(920f, 42f)),
                "推关里程碑秘宝",
                25, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            for (int i = 0; i < GameSession.MilestonePacks.Length; i++)
            {
                int id = i;
                var mp = GameSession.MilestonePacks[i];
                bool claimed = _session.IsMilestonePackClaimed(id);
                bool can = _session.CanClaimMilestonePack(id);

                var card = UiTokens.MakeRect($"Mp_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -76f - i * 282f), new Vector2(956f, 260f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddIcon(card, "Chest", UiTokens.UiSprite("ic_chest_gold"), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(150f, 150f));

                var rib = UiTokens.MakeRect("Rib", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(194f, -20f), new Vector2(204f, 48f));
                UiTokens.AddImage(rib, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
                UiTokens.AddText(rib, mp.Tag, 22, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);

                var tRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(198f, -24f), new Vector2(476f, 138f));
                tRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(tRt, $"{mp.Title}（第{mp.ReqStage}关）\n内含：{ShopCurrencyName(mp.Reward1)}×{mp.Amount1} + {ShopCurrencyName(mp.Reward2)}×{mp.Amount2}",
                    25, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.24f;

                string btnLbl = claimed ? "已领取" : (mp.JadeCost == 0 ? "免费领取" : $"{mp.JadeCost} 灵玉");
                UiTokens.MakeComicButton(card, "Buy", new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(246f, 88f),
                    btnLbl, can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 25, () =>
                    {
                        if (_session.TryClaimMilestonePack(id))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.88f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Shop);
                        }
                    }, can);
            }
        }

        void BuildShopCoinOffersDeck(RectTransform deck)
        {
            for (int i = 0; i < SkillAndTalentConfig.DailyShopOffers.Length; i++)
            {
                int slotIdx = i;
                var offer = SkillAndTalentConfig.DailyShopOffers[i];
                int bought = _session.Profile.DailyShopBought[i];
                bool soldOut = bought >= offer.DailyLimit;
                bool canAfford = !soldOut && _session.GetCurrency(offer.CostCur) >= offer.CostAmt;
                int col = i % 3;
                int row = i / 3;
                float x = -326f + col * 326f;
                float y = -22f - row * 324f;
                string costName = offer.CostCur == CurrencyType.Gold ? "铜钱" : "灵玉";

                var card = UiTokens.MakeRect($"Offer_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(314f, 306f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddIcon(card, "Ic", UiTokens.UiSprite(UiTokens.CurrencyIconKey(offer.RewardCur)), new Vector2(0.5f, 1f), new Vector2(0f, -22f), new Vector2(110f, 110f));

                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -142f), new Vector2(292f, 70f)),
                    $"{offer.Name}\n限购 {bought}/{offer.DailyLimit}", 22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                UiTokens.MakeComicButton(card, "Buy", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(264f, 72f),
                    soldOut ? "已售罄" : $"{offer.CostAmt}{costName}",
                    canAfford ? UiBtnStyle.Gold : UiBtnStyle.Stone, 23, () =>
                    {
                        if (_session.TryBuyShopOffer(slotIdx))
                        {
                            ProceduralSfx.I?.Play("loot", 0.72f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Shop);
                        }
                    }, canAfford);
            }

            int refLeft = _session.Profile.DailyShopRefreshLeft;
            UiTokens.MakeComicButton(deck, "RefreshShop", new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(540f, 86f),
                refLeft > 0 ? $"▶ 免费刷新货架（剩 {refLeft} 次）" : "今日免费刷新已用尽",
                refLeft > 0 ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 25, () =>
                {
                    if (refLeft <= 0) return;
                    RewardGate.RequestReward("shop_refresh", () =>
                    {
                        _session.TryRefreshShopByAd();
                        ProceduralSfx.I?.Play("levelup", 0.7f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Shop);
                    });
                }, refLeft > 0);
        }

        void BuildShopPrivilegeDeck(RectTransform deck)
        {
            var hdr = UiTokens.MakeRect("PrivHdr", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(952f, 64f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.16f, 0.11f, 0.07f, 0.92f));
            UiTokens.AddText(hdr, $"【侠客特权】观影永久解锁 · 已累计 {_session.Profile.TotalAdWatches} 次",
                24, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);

            for (int i = 0; i < MetaConfig.AdPrivilegeTiers.Length; i++)
            {
                var t = MetaConfig.AdPrivilegeTiers[i];
                bool ok = _session.Profile.TotalAdWatches >= t.ReqAds;
                var row = UiTokens.MakeRect($"Priv_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f - i * 168f), new Vector2(952f, 150f));
                UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), ok ? ArtLib.Hex("FAF0D7") : Color.white);

                var badge = UiTokens.MakeRect("Badge", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(196f, 64f));
                badge.pivot = new Vector2(1f, 0.5f);
                UiTokens.AddImage(badge, UiTokens.UiSprite(ok ? "ui_btn_jade" : "ui_btn_stone"), Color.white);
                UiTokens.AddText(badge, ok ? "✓ 已激活" : $"{_session.Profile.TotalAdWatches}/{t.ReqAds} 次",
                    24, Color.white, TextAnchor.MiddleCenter, true, true);

                var txtRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(30f, 0f), new Vector2(-254f, 118f));
                txtRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(txtRt,
                    $"{t.Title}\n<color=#6D5B47>累计观影 {t.ReqAds} 次永久生效</color>",
                    24, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.24f;
            }
        }

        static string ShopCurrencyName(CurrencyType c) => c switch
        {
            CurrencyType.SoulStone => "魂晶",
            CurrencyType.ArcaneDust => "红晶",
            CurrencyType.Gold => "铜钱",
            CurrencyType.Jade => "灵玉",
            CurrencyType.TalentScroll => "残卷",
            CurrencyType.EnhanceStone => "精铁",
            CurrencyType.SummonTicket => "唤灵符",
            CurrencyType.SpeedupTicket => "加速符",
            CurrencyType.DungeonTicket => "秘境令",
            _ => "珍材"
        };
    }
}
