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
        int _dailySevenTab = 0; // 0=每日活跃宝箱 1=七日侠客行

        static RectTransform MakeVerticalScrollContent(RectTransform parent, string name, float topInset, float bottomInset, float contentHeight)
        {
            var vp = UiTokens.MakeStretch(name + "_VP", parent, 0f, bottomInset, 0f, topInset);
            vp.gameObject.AddComponent<RectMask2D>();
            UiTokens.AddImage(vp, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);

            var content = UiTokens.MakeRect(name + "_Content", vp, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, contentHeight));
            content.pivot = new Vector2(0.5f, 1f);

            var sr = vp.gameObject.AddComponent<ScrollRect>();
            sr.viewport = vp;
            sr.content = content;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;
            return content;
        }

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
            bool rdSeven = _session.HasAnyDailyActivityReward();
            if (!rdSeven)
            {
                for (int g = 0; g < SkillAndTalentConfig.SevenDayTasks.Length; g++)
                    if (_session.CanClaimSevenDay(g)) { rdSeven = true; break; }
            }
            bool rdRealm = _session.CanRealmBreakthrough();

            AddSectLandmarkPlaque("聚灵宝殿", "每日签到 · 离线聚灵", new Vector2(0.50f, 0.72f), rdSign, () => OpenSectLandmarkModal(0));
            AddSectLandmarkPlaque("演武成就殿", "16 项长线伟业 · 领灵玉", new Vector2(0.24f, 0.49f), rdAch, () => OpenSectLandmarkModal(1));
            AddSectLandmarkPlaque("神兵妖魔图鉴", $"神兵{codex} · 妖魔{bestiary}/18", new Vector2(0.78f, 0.51f), false, () => OpenSectLandmarkModal(3));
            AddSectLandmarkPlaque("活跃 · 七日行", $"活跃 {_session.GetDailyActivityPoints()}/100 · 七日冲刺", new Vector2(0.24f, 0.22f), rdSeven, () => OpenSectLandmarkModal(2));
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
            else if (kind == 1) // 演武成就殿（16 项阶梯长线成就 · 可滚动防溢出）
            {
                ShowSubModal("演武成就殿 · 长线伟业", 900f, 960f, body =>
                {
                    int total = SkillAndTalentConfig.Achievements.Length;
                    var order = new System.Collections.Generic.List<int>(total);
                    for (int i = 0; i < total; i++) if (_session.CanClaimAchievement(i)) order.Add(i);
                    for (int i = 0; i < total; i++) if (!_session.CanClaimAchievement(i) && !_session.IsAchievementClaimed(i)) order.Add(i);
                    for (int i = 0; i < total; i++) if (_session.IsAchievementClaimed(i)) order.Add(i);

                    var content = MakeVerticalScrollContent(body, "AchScroll", 8f, 12f, 16f + order.Count * 124f);
                    for (int rowIdx = 0; rowIdx < order.Count; rowIdx++)
                    {
                        int aid = order[rowIdx];
                        var a = SkillAndTalentConfig.Achievements[aid];
                        int prog = Mathf.Min(_session.GetAchievementProgress(aid), a.Target);
                        bool claimed = _session.IsAchievementClaimed(aid);
                        bool can = _session.CanClaimAchievement(aid);

                        var row = UiTokens.MakeRect($"Ach_{aid}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f - rowIdx * 124f), new Vector2(820f, 112f));
                        UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                        UiTokens.AddIcon(row, "Ic", UiTokens.UiSprite("ic_jade"), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(62f, 62f));
                        var tRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(510f, 92f));
                        tRt.pivot = new Vector2(0f, 0.5f);
                        UiTokens.AddText(tRt, $"{a.Title}\n进度 {prog:N0}/{a.Target:N0}  ·  灵玉 +{a.RewardJade}", 22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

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
            else if (kind == 2) // 每日活跃宝箱 + 真 7 日侠客行（双页签可滚动）
            {
                ShowSubModal("每日活跃 · 七日豪礼", 920f, 1020f, body =>
                {
                    int actPts = _session.GetDailyActivityPoints();
                    UiTokens.MakeComicButton(body, "TabDaily", new Vector2(0.5f, 1f), new Vector2(-212f, -10f), new Vector2(400f, 64f),
                        $"每日活跃 ({actPts}/100)", _dailySevenTab == 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                        {
                            _dailySevenTab = 0;
                            OpenSectLandmarkModal(2);
                        });
                    UiTokens.MakeComicButton(body, "TabSeven", new Vector2(0.5f, 1f), new Vector2(212f, -10f), new Vector2(400f, 64f),
                        "七日冲刺 (14项)", _dailySevenTab == 1 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                        {
                            _dailySevenTab = 1;
                            OpenSectLandmarkModal(2);
                        });

                    if (_dailySevenTab == 0)
                    {
                        var chestBar = UiTokens.MakeRect("ChestBar", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(836f, 142f));
                        UiTokens.AddImage(chestBar, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FAF0D7"));
                        UiTokens.AddText(UiTokens.MakeRect("CHdr", chestBar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(780f, 34f)),
                            $"今日活跃度：{actPts}/100 · 每日零点重置（点击达成宝箱领奖）", 22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                        for (int c = 0; c < GameSession.DailyActivityChests.Length; c++)
                        {
                            int cid = c;
                            var ch = GameSession.DailyActivityChests[c];
                            bool claimed = _session.IsDailyActivityChestClaimed(cid);
                            bool can = _session.CanClaimDailyActivityChest(cid);
                            float cx = -324f + c * 162f;
                            string cLbl = claimed ? $"{ch.ReqPoints}✓" : (can ? $"领{ch.ReqPoints}" : $"{ch.ReqPoints}分");
                            UiTokens.MakeComicButton(chestBar, $"Chest_{c}", new Vector2(0.5f, 0f), new Vector2(cx, 16f), new Vector2(146f, 76f),
                                cLbl, claimed ? UiBtnStyle.Stone : (can ? UiBtnStyle.Gold : UiBtnStyle.Jade), 22, () =>
                                {
                                    if (_session.TryClaimDailyActivityChest(cid))
                                    {
                                        ProceduralSfx.I?.Play("levelup", 0.85f);
                                        _onChanged?.Invoke();
                                        RebuildContent(DrawerKind.Sect);
                                        OpenSectLandmarkModal(2);
                                    }
                                }, can);
                        }

                        var tasks = GameSession.DailyActivityTasks;
                        var content = MakeVerticalScrollContent(body, "DailyActScroll", 238f, 12f, 16f + tasks.Length * 116f);
                        for (int i = 0; i < tasks.Length; i++)
                        {
                            int tid = i;
                            var t = tasks[i];
                            int prog = Mathf.Min(_session.GetDailyActivityTaskProgress(tid), t.Target);
                            bool claimed = _session.IsDailyActivityTaskClaimed(tid);
                            bool can = _session.CanClaimDailyActivityTask(tid);

                            var row = UiTokens.MakeRect($"DAct_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - i * 116f), new Vector2(828f, 106f));
                            UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                            UiTokens.AddIcon(row, "Ic", UiTokens.UiSprite(UiTokens.CurrencyIconKey(t.RewardCur)), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(58f, 58f));
                            var tRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(520f, 88f));
                            tRt.pivot = new Vector2(0f, 0.5f);
                            UiTokens.AddText(tRt, $"{t.Title}（+{t.ActivityPoints}活跃）\n进度 {prog}/{t.Target} · {ShopCurrencyName(t.RewardCur)}×{t.RewardAmt}",
                                22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                            bool canGo = !claimed && !can && t.TargetDrawerId > 0;
                            string btnTxt = claimed ? "已领取" : (can ? "领 取" : (canGo ? "前 往" : "进行中"));
                            UiTokens.MakeComicButton(row, "ActBtn", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(174f, 68f),
                                btnTxt, can ? UiBtnStyle.Gold : (canGo ? UiBtnStyle.Jade : UiBtnStyle.Stone), 23, () =>
                                {
                                    if (can && _session.TryClaimDailyActivityTask(tid))
                                    {
                                        ProceduralSfx.I?.Play("levelup", 0.78f);
                                        _onChanged?.Invoke();
                                        RebuildContent(DrawerKind.Sect);
                                        OpenSectLandmarkModal(2);
                                    }
                                    else if (canGo)
                                    {
                                        HideSubModal();
                                        var dk = (DrawerKind)t.TargetDrawerId;
                                        PrepareExactTabForDrawer(dk, t.TargetSubTab);
                                        _router.OpenDrawer(dk);
                                    }
                                }, can || canGo);
                        }
                    }
                    else
                    {
                        int total = SkillAndTalentConfig.SevenDayTasks.Length;
                        var content = MakeVerticalScrollContent(body, "SevenScroll", 86f, 12f, 16f + total * 124f);
                        for (int i = 0; i < total; i++)
                        {
                            int gid = i;
                            var g = SkillAndTalentConfig.SevenDayTasks[i];
                            int prog = Mathf.Min(_session.GetSevenDayProgress(gid), g.Target);
                            bool claimed = _session.IsSevenDayClaimed(gid);
                            bool can = _session.CanClaimSevenDay(gid);

                            var row = UiTokens.MakeRect($"Goal_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f - i * 124f), new Vector2(828f, 114f));
                            UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                            UiTokens.AddIcon(row, "Ic", UiTokens.UiSprite(UiTokens.CurrencyIconKey(g.RewardCur)), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(62f, 62f));
                            var tRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(516f, 92f));
                            tRt.pivot = new Vector2(0f, 0.5f);
                            UiTokens.AddText(tRt, $"{g.Title}\n进度 {prog:N0}/{g.Target:N0} · {ShopCurrencyName(g.RewardCur)}×{g.RewardAmt}",
                                22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                            UiTokens.MakeComicButton(row, "Claim", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(178f, 70f),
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

            bool[] shopDots = { (_session.Profile.DailyFreeShopClaimedMask & 1) == 0, false, false, _session.HasAnyDailyAdMilestoneReward() };
            BuildBottomHexTabs(tabs, _shopTab, idx =>
            {
                _shopTab = idx;
                RebuildContent(DrawerKind.Shop);
            }, shopDots);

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
                int scaledGiftAmt = _session.GetScaledDailyFreeGiftAmount(gid);
                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(294f, 56f)),
                    $"{gift.Title} ×{scaledGiftAmt}", 24, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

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
            UiTokens.AddText(UiTokens.MakeRect("Hdr", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(920f, 42f)),
                "推关里程碑秘宝（第 1 关 → 第 30 关 · 8 档长线回馈）",
                24, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            int cnt = GameSession.MilestonePacks.Length;
            var content = MakeVerticalScrollContent(deck, "MpScroll", 62f, 14f, 20f + cnt * 238f);
            for (int i = 0; i < cnt; i++)
            {
                int id = i;
                var mp = GameSession.MilestonePacks[i];
                bool claimed = _session.IsMilestonePackClaimed(id);
                bool can = _session.CanClaimMilestonePack(id);

                var card = UiTokens.MakeRect($"Mp_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f - i * 238f), new Vector2(952f, 222f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddIcon(card, "Chest", UiTokens.UiSprite("ic_chest_gold"), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(138f, 138f));

                var rib = UiTokens.MakeRect("Rib", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(182f, -14f), new Vector2(204f, 46f));
                UiTokens.AddImage(rib, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
                UiTokens.AddText(rib, mp.Tag, 22, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);

                var tRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(186f, -20f), new Vector2(490f, 128f));
                tRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(tRt, $"{mp.Title}（第{mp.ReqStage}关）\n内含：{ShopCurrencyName(mp.Reward1)}×{mp.Amount1} + {ShopCurrencyName(mp.Reward2)}×{mp.Amount2}",
                    24, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.22f;

                string btnLbl = claimed ? "已领取" : (mp.JadeCost == 0 ? "免费领取" : $"{mp.JadeCost} 灵玉");
                UiTokens.MakeComicButton(card, "Buy", new Vector2(1f, 0.5f), new Vector2(-22f, 0f), new Vector2(236f, 82f),
                    btnLbl, can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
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

                int scaledAmt = _session.GetScaledShopOfferRewardAmt(i);
                string offerTitle = (offer.RewardCur == CurrencyType.ArcaneDust || offer.RewardCur == CurrencyType.Gold)
                    ? $"{ShopCurrencyName(offer.RewardCur)}宝箱 ×{scaledAmt}"
                    : offer.Name;
                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -142f), new Vector2(292f, 70f)),
                    $"{offerTitle}\n限购 {bought}/{offer.DailyLimit}", 22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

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
            var dailyHdr = UiTokens.MakeRect("DailyAdHdr", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(952f, 54f));
            UiTokens.AddImage(dailyHdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.16f, 0.11f, 0.07f, 0.92f));
            UiTokens.AddText(dailyHdr, $"【今日观影阶梯礼】今日已观影 {_session.TodayAdWatches} 次 · 每日零点重置",
                23, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);

            for (int i = 0; i < MetaConfig.DailyAdMilestones.Length; i++)
            {
                int mid = i;
                var m = MetaConfig.DailyAdMilestones[i];
                bool claimed = _session.IsDailyAdMilestoneClaimed(mid);
                bool can = _session.CanClaimDailyAdMilestone(mid);
                int col = i % 2;
                int row = i / 2;
                float cx = col == 0 ? -242f : 242f;
                float cy = -80f - row * 136f;

                var card = UiTokens.MakeRect($"DailyAdMs_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(cx, cy), new Vector2(468f, 124f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), can ? ArtLib.Hex("FAF0D7") : Color.white);

                var tRt = UiTokens.MakeRect("T", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(282f, 100f));
                tRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(tRt, $"{m.Title}（{m.ReqTodayAds}次）\n<size=22><color=#5B4B39>{ShopCurrencyName(m.Cur1)}×{m.Amt1} + {ShopCurrencyName(m.Cur2)}×{m.Amt2}</color></size>",
                    22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.18f;

                UiTokens.MakeComicButton(card, "ClaimMs", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(142f, 64f),
                    claimed ? "已领取" : (can ? "领 取" : $"{_session.TodayAdWatches}/{m.ReqTodayAds}"),
                    can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 22, () =>
                    {
                        if (_session.TryClaimDailyAdMilestone(mid))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.82f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Shop);
                        }
                    }, can);
            }

            var hdr = UiTokens.MakeRect("PrivHdr", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -356f), new Vector2(952f, 54f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.16f, 0.11f, 0.07f, 0.92f));
            UiTokens.AddText(hdr, $"【侠客终身荣誉】累计已观影 {_session.Profile.TotalAdWatches} 次 · 永久生效",
                23, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);

            for (int i = 0; i < MetaConfig.AdPrivilegeTiers.Length; i++)
            {
                var t = MetaConfig.AdPrivilegeTiers[i];
                bool ok = _session.Profile.TotalAdWatches >= t.ReqAds;
                var row = UiTokens.MakeRect($"Priv_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -422f - i * 114f), new Vector2(952f, 104f));
                UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), ok ? ArtLib.Hex("FAF0D7") : Color.white);

                var badge = UiTokens.MakeRect("Badge", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(184f, 58f));
                badge.pivot = new Vector2(1f, 0.5f);
                UiTokens.AddImage(badge, UiTokens.UiSprite(ok ? "ui_btn_jade" : "ui_btn_stone"), Color.white);
                UiTokens.AddText(badge, ok ? "✓ 已激活" : $"{_session.Profile.TotalAdWatches}/{t.ReqAds} 次",
                    22, Color.white, TextAnchor.MiddleCenter, true, true);

                var txtRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(26f, 0f), new Vector2(-236f, 88f));
                txtRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(txtRt,
                    $"{t.Title}\n<color=#6D5B47>累计观影 {t.ReqAds} 次永久生效</color>",
                    22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.18f;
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
