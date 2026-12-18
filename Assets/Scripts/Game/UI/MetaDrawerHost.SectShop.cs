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
        EquipSlot _wardrobeSlot = EquipSlot.Weapon;
        string _wardrobeNotice = "";
        string _shopNotice = "";
        string _dailyAssistNotice = "";
        string _mailNotice = "";

        public void OpenTransmogWardrobe(EquipSlot slot)
        {
            if (GameSession.IsVisualTransmogSlot(slot))
                _wardrobeSlot = slot;
            _codexModalTab = 1;
            _wardrobeNotice = "";
            OpenSectLandmarkModal(3);
        }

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
            AddSectLandmarkPlaque("神兵妖魔图鉴", $"神兵{codex} · 妖魔{bestiary}/18", new Vector2(0.76f, 0.52f), false, () => OpenSectLandmarkModal(3));
            AddSectLandmarkPlaque("活跃 · 七日行", $"活跃 {_session.GetDailyActivityPoints()}/100 · 七日冲刺", new Vector2(0.24f, 0.22f), rdSeven, () => OpenSectLandmarkModal(2));
            AddSectLandmarkPlaque("境界渡劫台", $"当前：{_session.CurrentRealm.Name}", new Vector2(0.76f, 0.25f), rdRealm, () =>
            {
                _router.OpenDrawer(DrawerKind.Realm);
            });

            // 右上天空安全带：飞鸽传书（云端系统邮件箱，承接开服贺礼/维护补偿/节日福利）
            int unreadMails = _session.GetUnclaimedSystemMailCount();
            string mailLbl = unreadMails > 0 ? $"飞鸽传书({unreadMails})" : "飞鸽传书";
            var mailBtn = UiTokens.MakeComicButton(_fullBody, "SectMailboxBtn", new Vector2(1f, 1f), new Vector2(-24f, -18f), new Vector2(246f, 76f),
                mailLbl, unreadMails > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                {
                    _mailNotice = "";
                    OpenMailboxModal();
                }, true);
            if (unreadMails > 0)
                UiTokens.AddIcon(mailBtn.transform as RectTransform, "MailDot", UiTokens.UiSprite("ui_red_dot"), new Vector2(1f, 1f), new Vector2(-6f, -6f), new Vector2(26f, 26f));
        }

        void OpenMailboxModal()
        {
            ShowSubModal("飞鸽传书 · 宗门邮件箱", 940f, 1020f, body =>
            {
                var mails = _session.GetActiveSystemMails();
                int unclaimed = _session.GetUnclaimedSystemMailCount();

                var hdr = UiTokens.MakeRect("MailHdr", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(864f, 64f));
                UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.16f, 0.11f, 0.07f, 0.92f));
                string hdrTxt = !string.IsNullOrEmpty(_mailNotice)
                    ? $"★ {_mailNotice}"
                    : (unclaimed > 0 ? $"待领取邮件 {unclaimed} 封 · 开服礼与维护补偿均由此派发" : "系统邮件已全部查收，暂无未领附件");
                UiTokens.AddText(hdr, hdrTxt, 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

                var content = MakeVerticalScrollContent(body, "MailScroll", 86f, 118f, Mathf.Max(260f, 16f + mails.Count * 244f));
                for (int i = 0; i < mails.Count; i++)
                {
                    var m = mails[i];
                    string mailId = m.id;
                    bool claimed = _session.IsSystemMailClaimed(mailId);
                    var card = UiTokens.MakeRect($"MailCard_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f - i * 244f), new Vector2(856f, 230f));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), claimed ? new Color(0.88f, 0.85f, 0.78f, 0.90f) : Color.white);

                    var titleRt = UiTokens.MakeRect("Title", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -14f), new Vector2(-240f, 40f));
                    titleRt.pivot = new Vector2(0f, 1f);
                    UiTokens.AddText(titleRt, $"{m.title}  <color=#7A5E42>({m.sender})</color>", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                    var bodyRt = UiTokens.MakeRect("Desc", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -60f), new Vector2(-240f, 84f));
                    bodyRt.pivot = new Vector2(0f, 1f);
                    UiTokens.AddText(bodyRt, m.body ?? "", 26, UiTokens.TextSub, TextAnchor.UpperLeft, false, true).lineSpacing = 1.12f;

                    // 附件奖励摘要行
                    var rewParts = new System.Collections.Generic.List<string>(4);
                    if (m.rewards != null)
                    {
                        for (int r = 0; r < m.rewards.Length; r++)
                        {
                            var ri = m.rewards[r];
                            if (ri != null && ri.qty > 0 && LiveOpsEvaluator.TryMapItemIdToCurrency(ri.itemId, out var cur))
                                rewParts.Add($"{ShopCurrencyName(cur)}×{ri.qty:N0}");
                        }
                    }
                    var rewRt = UiTokens.MakeRect("Rew", card, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(22f, 16f), new Vector2(-240f, 42f));
                    rewRt.pivot = new Vector2(0f, 0f);
                    UiTokens.AddText(rewRt, rewParts.Count > 0 ? $"附件：{string.Join(" · ", rewParts)}" : "系统通知信函", 26, ArtLib.Hex("8B2810"), TextAnchor.MiddleLeft, false, true);

                    UiTokens.MakeComicButton(card, "ClaimMailBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(194f, 82f),
                        claimed ? "已领取" : "领 附 件", claimed ? UiBtnStyle.Stone : UiBtnStyle.Gold, 28, () =>
                        {
                            if (_session.TryClaimSystemMail(mailId, out string msg))
                            {
                                _mailNotice = msg;
                                ProceduralSfx.I?.Play("loot", 0.86f);
                                ShadowForge.Platform.Haptics.Light();
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Sect);
                                OpenMailboxModal();
                            }
                        }, !claimed);
                }

                UiTokens.MakeComicButton(body, "ClaimAllMailsBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(460f, 88f),
                    unclaimed > 0 ? $"一键全领 ({unclaimed} 封)" : "全部邮件已领取", unclaimed > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                    {
                        if (_session.TryClaimAllSystemMails(out _, out string msg))
                        {
                            _mailNotice = msg;
                            ProceduralSfx.I?.Play("levelup", 0.88f);
                            ShadowForge.Platform.Haptics.Medium();
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Sect);
                            OpenMailboxModal();
                        }
                    }, unclaimed > 0);
            });
        }

        void AddSectLandmarkPlaque(string title, string sub, Vector2 anchor, bool hasRedDot, Action onClick)
        {
            var rt = UiTokens.MakeRect("Landmark_" + title, _fullBody, anchor, anchor, Vector2.zero, new Vector2(376f, 128f));
            rt.pivot = new Vector2(0.5f, 0.5f);
            UiTokens.AddImage(rt, UiTokens.UiSprite("ui_plaque_wood"), Color.white, true);
            UiTokens.AddText(UiTokens.MakeRect("T", rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(342f, 44f)),
                title, 30, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
            UiTokens.AddText(UiTokens.MakeRect("S", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(342f, 38f)),
                sub, 26, ArtLib.Hex("EFE6D6"), TextAnchor.MiddleCenter, true, false);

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
            if (kind == 0) // 聚灵宝殿（签到 + 离线收益 + 微信「我的小程序」每日回访礼）
            {
                ShowSubModal("聚灵宝殿 · 宗门俸禄", 940f, 940f, body =>
                {
                    int codex = _session.Profile.UnlockedCodexKeys.Count;
                    int totalDays = MetaConfig.SignInRewards.Length;
                    bool signed = _session.Profile.SignedInToday;
                    int todayIdx = signed
                        ? (Math.Max(0, _session.Profile.SignInDaysClaimed - 1) % totalDays)
                        : (_session.Profile.SignInDaysClaimed % totalDays);
                    int nextIdx = _session.Profile.SignInDaysClaimed % totalDays;
                    var todayReward = MetaConfig.SignInRewards[todayIdx];
                    var nextReward = MetaConfig.SignInRewards[nextIdx];
                    int todayScaled = _session.ScaleDailyCurrencyIfNeeded(todayReward.Cur, todayReward.Amount);
                    int nextScaled = _session.ScaleDailyCurrencyIfNeeded(nextReward.Cur, nextReward.Amount);
                    string todayDesc = $"{ShopCurrencyName(todayReward.Cur)} ×{todayScaled:N0}";
                    string nextDesc = $"{ShopCurrencyName(nextReward.Cur)} ×{nextScaled:N0}";

                    var card = UiTokens.MakeRect("Info", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(864f, 404f));
                    UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                    UiTokens.AddIcon(card, "Gate", UiTokens.UiSprite("nav_sect"), new Vector2(0f, 0.5f), new Vector2(32f, 0f), new Vector2(154f, 154f));

                    OfflineRewardCalc.CalculateHourlyRates(_session.Profile, out int gPerHr, out int dPerHr, out int sPerHr, out _);
                    string signLine = signed
                        ? $"<color=#145C2B>✓ 今日第 {todayIdx + 1} 日签到已完成（{todayDesc}）</color>\n明日第 {nextIdx + 1} 日预告：{nextDesc}"
                        : $"今日第 {todayIdx + 1} 日签到：{todayDesc}";
                    string info =
                        $"离线聚灵产率（实时含境界加成）：\n  铜钱 +{UiTokens.FormatCompactNum(gPerHr)}/时 · 红晶 +{UiTokens.FormatCompactNum(dPerHr)}/时 · 魂晶 +{sPerHr}/时\n\n" +
                        $"神兵图鉴：已收录 {codex} 件（全属性 +{Mathf.Min(50f, codex * 1.5f):0.#}%）\n" +
                        signLine;
                    var txtRt = UiTokens.MakeRect("Txt", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(204f, 0f), new Vector2(-222f, 360f));
                    txtRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(txtRt, info, 27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.22f;

                    // 微信「我的小程序」每日回访礼卡（100% 纯 IAA 复访钩子！）
                    bool revisitClaimed = _session.IsWeChatRevisitClaimedToday;
                    bool canRevisit = _session.CanClaimWeChatRevisitBonus;
                    var revCard = UiTokens.MakeRect("WxRevisitCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -428f), new Vector2(864f, 128f));
                    UiTokens.AddImage(revCard, UiTokens.UiSprite("ui_parchment_card"), canRevisit ? ArtLib.Hex("FAF0D2") : Color.white);
                    UiTokens.AddIcon(revCard, "RevIc", UiTokens.UiSprite("ic_soul"), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(74f, 74f));
                    var revTxtRt = UiTokens.MakeRect("RevTxt", revCard, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(106f, 0f), new Vector2(-346f, 104f));
                    revTxtRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(revTxtRt,
                        "【我的小程序】每日回访礼\n<color=#5A4736>下拉微信进入立领 魂晶+50 · 灵玉+40</color>",
                        26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.15f;
                    UiTokens.MakeComicButton(revCard, "ClaimRevisitBtn", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(214f, 78f),
                        revisitClaimed ? "今日已领" : (canRevisit ? "立 领 豪 礼" : "如何领取"),
                        canRevisit ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                        {
                            if (_session.TryClaimWeChatRevisitBonus(out string revMsg))
                            {
                                _signInNotice = $"★ {revMsg}";
                                ProceduralSfx.I?.Play("levelup", 0.85f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Sect);
                            }
                            else
                            {
                                _signInNotice = revMsg;
                                ProceduralSfx.I?.Play("click", 0.45f);
                            }
                            OpenSectLandmarkModal(0);
                        }, true);

                    // 签到回执横幅（签完立即明确展示获得与主线任务达成状态，绝不静音无感！）
                    string bannerMsg = !string.IsNullOrEmpty(_signInNotice)
                        ? _signInNotice
                        : (signed
                            ? "✓ 今日宗门俸禄已入囊，明日零点刷新下一日豪礼"
                            : "点击下方【立即签到】，每日领取宗门俸禄与主线进度");
                    var noticeBar = UiTokens.MakeRect("SignNotice", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 146f), new Vector2(864f, 76f));
                    UiTokens.AddImage(noticeBar, UiTokens.UiSprite("ui_res_ribbon"),
                        signed ? new Color(0.11f, 0.30f, 0.18f, 0.94f) : new Color(0.16f, 0.11f, 0.08f, 0.90f));
                    UiTokens.AddText(noticeBar, bannerMsg, 26,
                        signed ? ArtLib.Hex("B8FFD0") : ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

                    bool canSign = !signed;
                    UiTokens.MakeComicButton(body, "SignBtn", new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(540f, 100f),
                        canSign ? "立 即 签 到" : "今日已签 ✓",
                        canSign ? UiBtnStyle.Gold : UiBtnStyle.Stone, 36, () =>
                        {
                            if (!canSign)
                            {
                                _signInNotice = $"今日第 {todayIdx + 1} 日俸禄已领取，明日零点再来领第 {nextIdx + 1} 日豪礼！";
                                ProceduralSfx.I?.Play("click", 0.45f);
                                OpenSectLandmarkModal(0);
                                return;
                            }
                            if (_session.TryClaimDailySignIn())
                            {
                                GameApp.I?.SaveNow();
                                var curQ = _session.CurrentQuest;
                                bool questDone = curQ != null && curQ.GoalType == QuestGoalType.SectSignIn && _session.CanClaimCurrentQuest();
                                _signInNotice = questDone
                                    ? $"★ 签到成功！得 {todayDesc} · 主线任务已达成可领奖！"
                                    : $"★ 签到成功！已领取 {todayDesc}";
                                ProceduralSfx.I?.Play("loot", 0.8f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Sect);
                                OpenSectLandmarkModal(0);
                            }
                        }, true);
                });
            }
            else if (kind == 1) // 演武成就殿（16 项阶梯长线成就 · 可滚动防溢出）
            {
                ShowSubModal("演武成就殿 · 长线伟业", 948f, 990f, body =>
                {
                    int total = SkillAndTalentConfig.Achievements.Length;
                    var order = new System.Collections.Generic.List<int>(total);
                    for (int i = 0; i < total; i++) if (_session.CanClaimAchievement(i)) order.Add(i);
                    for (int i = 0; i < total; i++) if (!_session.CanClaimAchievement(i) && !_session.IsAchievementClaimed(i)) order.Add(i);
                    for (int i = 0; i < total; i++) if (_session.IsAchievementClaimed(i)) order.Add(i);

                    var content = MakeVerticalScrollContent(body, "AchScroll", 8f, 12f, 16f + order.Count * 134f);
                    for (int rowIdx = 0; rowIdx < order.Count; rowIdx++)
                    {
                        int aid = order[rowIdx];
                        var a = SkillAndTalentConfig.Achievements[aid];
                        int prog = Mathf.Min(_session.GetAchievementProgress(aid), a.Target);
                        bool claimed = _session.IsAchievementClaimed(aid);
                        bool can = _session.CanClaimAchievement(aid);

                        var row = UiTokens.MakeRect($"Ach_{aid}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f - rowIdx * 134f), new Vector2(872f, 122f));
                        UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                        UiTokens.AddIcon(row, "Ic", UiTokens.UiSprite("ic_jade"), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(64f, 64f));
                        var tRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(548f, 102f));
                        tRt.pivot = new Vector2(0f, 0.5f);
                        UiTokens.AddText(tRt, $"{a.Title}\n进度 {prog:N0}/{a.Target:N0}  ·  灵玉 +{a.RewardJade}", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                        UiTokens.MakeComicButton(row, "Claim", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(194f, 78f),
                            claimed ? "已领取" : (can ? "领 取" : "进行中"), can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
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
                ShowSubModal("每日活跃 · 七日豪礼", 956f, 1050f, body =>
                {
                    int actPts = _session.GetDailyActivityPoints();
                    UiTokens.MakeComicButton(body, "TabDaily", new Vector2(0.5f, 1f), new Vector2(-222f, -8f), new Vector2(424f, 72f),
                        $"每日活跃 ({actPts}/100)", _dailySevenTab == 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                        {
                            _dailySevenTab = 0;
                            OpenSectLandmarkModal(2);
                        });
                    int curAgeDay = Math.Min(7, _session.GetAccountAgeDay());
                    UiTokens.MakeComicButton(body, "TabSeven", new Vector2(0.5f, 1f), new Vector2(222f, -8f), new Vector2(424f, 72f),
                        $"七日冲刺 (第{curAgeDay}/7日)", _dailySevenTab == 1 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                        {
                            _dailySevenTab = 1;
                            OpenSectLandmarkModal(2);
                        });

                    if (_dailySevenTab == 0)
                    {
                        var chestBar = UiTokens.MakeRect("ChestBar", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(880f, 152f));
                        UiTokens.AddImage(chestBar, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FAF0D7"));
                        var cHdrRt = UiTokens.MakeRect("CHdr", chestBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -8f), new Vector2(460f, 44f));
                        cHdrRt.pivot = new Vector2(0f, 1f);
                        UiTokens.AddText(cHdrRt,
                            !string.IsNullOrEmpty(_dailyAssistNotice) ? _dailyAssistNotice : $"今日活跃：{actPts}/100 · 每日零点重置",
                            26, !string.IsNullOrEmpty(_dailyAssistNotice) ? ArtLib.Hex("145E2A") : UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                        int pendingAssist = _session.CountPendingOneKeyDailyActions();
                        UiTokens.MakeComicButton(chestBar, "OneKeyDailyBtn", new Vector2(1f, 1f), new Vector2(-14f, -6f), new Vector2(364f, 56f),
                            pendingAssist > 0 ? $"江湖助手一键清({pendingAssist})" : "今日常规日常已清",
                            pendingAssist > 0 ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 26, () =>
                            {
                                if (_session.TryOneKeyClearDailyRoutine(out _, out string assistMsg))
                                {
                                    ProceduralSfx.I?.Play("levelup", 0.90f);
                                    ShadowForge.Platform.Haptics.Medium();
                                    _dailyAssistNotice = assistMsg;
                                    _onChanged?.Invoke();
                                    RebuildContent(DrawerKind.Sect);
                                    OpenSectLandmarkModal(2);
                                }
                                else
                                {
                                    _dailyAssistNotice = assistMsg;
                                    ProceduralSfx.I?.Play("click", 0.45f);
                                    OpenSectLandmarkModal(2);
                                }
                            }, true);

                        for (int c = 0; c < GameSession.DailyActivityChests.Length; c++)
                        {
                            int cid = c;
                            var ch = GameSession.DailyActivityChests[c];
                            bool claimed = _session.IsDailyActivityChestClaimed(cid);
                            bool can = _session.CanClaimDailyActivityChest(cid);
                            float cx = -340f + c * 170f;
                            string cLbl = claimed ? $"{ch.ReqPoints}✓" : (can ? $"领{ch.ReqPoints}" : $"{ch.ReqPoints}分");
                            UiTokens.MakeComicButton(chestBar, $"Chest_{c}", new Vector2(0.5f, 0f), new Vector2(cx, 16f), new Vector2(158f, 80f),
                                cLbl, claimed ? UiBtnStyle.Stone : (can ? UiBtnStyle.Gold : UiBtnStyle.Jade), 26, () =>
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
                        var content = MakeVerticalScrollContent(body, "DailyActScroll", 254f, 12f, 16f + tasks.Length * 126f);
                        for (int i = 0; i < tasks.Length; i++)
                        {
                            int tid = i;
                            var t = tasks[i];
                            int prog = Mathf.Min(_session.GetDailyActivityTaskProgress(tid), t.Target);
                            bool claimed = _session.IsDailyActivityTaskClaimed(tid);
                            bool can = _session.CanClaimDailyActivityTask(tid);

                            var row = UiTokens.MakeRect($"DAct_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f - i * 126f), new Vector2(876f, 116f));
                            UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                            UiTokens.AddIcon(row, "Ic", UiTokens.UiSprite(UiTokens.CurrencyIconKey(t.RewardCur)), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(60f, 60f));
                            var tRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(564f, 96f));
                            tRt.pivot = new Vector2(0f, 0.5f);
                            UiTokens.AddText(tRt, $"{t.Title} (+{t.ActivityPoints}活)\n进度 {prog}/{t.Target} · {ShopCurrencyName(t.RewardCur)}×{t.RewardAmt}",
                                26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                            bool canGo = !claimed && !can && t.TargetDrawerId > 0;
                            string btnTxt = claimed ? "已领取" : (can ? "领 取" : (canGo ? "前 往" : "进行中"));
                            UiTokens.MakeComicButton(row, "ActBtn", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(190f, 76f),
                                btnTxt, can ? UiBtnStyle.Gold : (canGo ? UiBtnStyle.Jade : UiBtnStyle.Stone), 30, () =>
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
                        var content = MakeVerticalScrollContent(body, "SevenScroll", 92f, 12f, 16f + total * 134f);
                        for (int i = 0; i < total; i++)
                        {
                            int gid = i;
                            var g = SkillAndTalentConfig.SevenDayTasks[i];
                            int prog = Mathf.Min(_session.GetSevenDayProgress(gid), g.Target);
                            bool dayUnlocked = _session.IsSevenDayDayUnlocked(gid);
                            bool claimed = _session.IsSevenDayClaimed(gid);
                            bool can = _session.CanClaimSevenDay(gid);

                            var row = UiTokens.MakeRect($"Goal_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f - i * 134f), new Vector2(876f, 122f));
                            UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                            UiTokens.AddIcon(row, "Ic", UiTokens.UiSprite(UiTokens.CurrencyIconKey(g.RewardCur)), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(64f, 64f));
                            var tRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(94f, 0f), new Vector2(556f, 100f));
                            tRt.pivot = new Vector2(0f, 0.5f);
                            UiTokens.AddText(tRt, $"{g.Title}\n进度 {prog:N0}/{g.Target:N0} · {ShopCurrencyName(g.RewardCur)}×{g.RewardAmt}",
                                26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                            string btnLabel = claimed ? "已领取" : (!dayUnlocked ? $"第{g.Day}日开" : (can ? "领 取" : "未达成"));
                            UiTokens.MakeComicButton(row, "Claim", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(190f, 76f),
                                btnLabel, can ? UiBtnStyle.Jade : UiBtnStyle.Stone, 30, () =>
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
                ShowSubModal("神兵妖魔图鉴塔", 956f, 1110f, body =>
                {
                    int bCnt = _session.UnlockedBestiaryCount;
                    int eqCnt = _session.Profile.UnlockedCodexKeys.Count;

                    UiTokens.MakeComicButton(body, "TabBestiary", new Vector2(0.5f, 1f), new Vector2(-222f, -8f), new Vector2(424f, 72f),
                        $"妖魔图鉴 ({bCnt}/18)", _codexModalTab == 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                        {
                            _codexModalTab = 0;
                            OpenSectLandmarkModal(3);
                        });
                    _session.GetVisualWardrobeProgress(out int wUnlocked, out int wTotal);
                    UiTokens.MakeComicButton(body, "TabEquipCodex", new Vector2(0.5f, 1f), new Vector2(222f, -8f), new Vector2(424f, 72f),
                        $"神兵衣柜 ({wUnlocked}/{wTotal})", _codexModalTab == 1 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                        {
                            _codexModalTab = 1;
                            OpenSectLandmarkModal(3);
                        });

                    if (_codexModalTab == 0)
                    {
                        float bPct = _session.GetBestiaryBonusPct() * 100f;
                        var sumBar = UiTokens.MakeRect("BestiarySum", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(880f, 50f));
                        UiTokens.AddImage(sumBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.06f, 0.90f));
                        UiTokens.AddText(sumBar, $"已斩获 {bCnt}/18 · 全属性 +{bPct:0.#}% (上限25%) · 首杀赠灵玉", 26, ArtLib.Hex("FFE9A0"), TextAnchor.MiddleCenter, true, true);

                        // 3 列 × 6 行一屏完整展示全部 12 小怪 + 6 独立章节首领（26px 硬底线清晰字体！）
                        for (int i = 0; i < EnemyCatalog.Templates.Length; i++)
                        {
                            var def = EnemyCatalog.Templates[i];
                            bool unlocked = _session.IsBestiaryUnlocked(def.Type);
                            int col = i % 3;
                            int row = i / 3;
                            float cx = -296f + col * 296f;
                            float cy = -148f - row * 136f;

                            var card = UiTokens.MakeRect($"Best_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(cx, cy), new Vector2(286f, 126f));
                            card.pivot = new Vector2(0.5f, 1f);
                            Color cardBg = def.IsBoss
                                ? (unlocked ? ArtLib.Hex("FAE8C8") : ArtLib.Hex("E2D5BE"))
                                : (unlocked ? Color.white : ArtLib.Hex("E6DDD0"));
                            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), cardBg);

                            var thumb = UiTokens.MakeRect("Thumb", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(92f, 92f));
                            thumb.pivot = new Vector2(0f, 0.5f);
                            UiTokens.AddImage(UiTokens.MakeStretch("Bg", thumb), UiTokens.UiSprite("ui_slot_equipped"),
                                def.IsBoss ? UiTokens.RaritySlotColors[4] : (def.IsElite ? UiTokens.RaritySlotColors[3] : UiTokens.RaritySlotColors[1]));
                            var sp = ArtLib.Load(def.ArtKey);
                            UiTokens.AddIcon(thumb, "Art", sp ?? ArtLib.CircleSoft, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 80f),
                                unlocked ? Color.white : new Color(0.16f, 0.14f, 0.12f, 0.78f));
                            UiTokens.AddImage(UiTokens.MakeStretch("Fr", thumb), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                            var txtRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(108f, 0f), new Vector2(-114f, 106f));
                            txtRt.pivot = new Vector2(0f, 0.5f);
                            string subCol = unlocked ? (def.IsBoss ? "#9E2218" : "#1D6B32") : "#6E5D4B";
                            string subTxt = unlocked ? $"{def.RoleLabel}" : $"未遭遇";
                            UiTokens.AddText(txtRt, $"{def.Name}\n<color={subCol}>{subTxt}</color>", 26,
                                unlocked ? UiTokens.TextDark : UiTokens.TextSub, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.14f;
                        }
                    }
                    else
                    {
                        BuildTransmogWardrobeTab(body, eqCnt);
                    }
                });
            }
        }

        /// <summary>微创新 #2B：【神兵衣柜 · 外观自由幻化】7 大可视部位 × 全 36 款手绘国潮神兵自由幻化，0 战力损失！</summary>
        void BuildTransmogWardrobeTab(RectTransform body, int eqCnt)
        {
            // 顶部总加成与幻化即时回执横幅（零静默反馈！）
            float codexPct = Mathf.Min(50f, eqCnt * 1.5f);
            int curTm = _session.GetTransmogTier(_wardrobeSlot);
            string slotCn = SimBalance.SlotNames[(int)_wardrobeSlot];
            string defaultHint = curTm >= 0
                ? $"【{slotCn}】幻化中：{GameSession.GetVisualStyleName(_wardrobeSlot, curTm)} · 换高战装不丢造型"
                : $"已收录神兵 {eqCnt} 件 (全属性 +{codexPct:0.#}%) · 0 成本自由幻化，不降战力";
            string bannerTxt = !string.IsNullOrEmpty(_wardrobeNotice) ? $"★ {_wardrobeNotice}" : defaultHint;

            var sumBar = UiTokens.MakeRect("WardrobeSum", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -88f), new Vector2(880f, 52f));
            UiTokens.AddImage(sumBar, UiTokens.UiSprite("ui_res_ribbon"),
                !string.IsNullOrEmpty(_wardrobeNotice) ? new Color(0.11f, 0.30f, 0.18f, 0.94f) : new Color(0.15f, 0.10f, 0.07f, 0.92f));
            UiTokens.AddText(UiTokens.MakeStretch("T", sumBar, 12f, 2f, 12f, 2f), bannerTxt, 26,
                !string.IsNullOrEmpty(_wardrobeNotice) ? ArtLib.Hex("B8FFD0") : ArtLib.Hex("FFE9A0"), TextAnchor.MiddleCenter, true, true);

            // 7 大可视部位快切栏（7 × 118 + 6 × 8 = 874px，精准无重叠、58px 达标热区！）
            EquipSlot[] visSlots =
            {
                EquipSlot.Weapon, EquipSlot.Helmet, EquipSlot.Chest,
                EquipSlot.Shoulder, EquipSlot.Gloves, EquipSlot.Boots, EquipSlot.Wing
            };
            string[] shortSlotNames = { "重剑", "头盔", "胸甲", "护肩", "护手", "战靴", "羽翼" };
            for (int s = 0; s < visSlots.Length; s++)
            {
                var sl = visSlots[s];
                bool sel = sl == _wardrobeSlot;
                bool hasTm = _session.GetTransmogTier(sl) >= 0;
                float sx = -378f + s * 126f;
                UiTokens.MakeComicButton(body, $"WSlot_{s}", new Vector2(0.5f, 1f), new Vector2(sx, -148f), new Vector2(118f, 58f),
                    shortSlotNames[s], sel ? UiBtnStyle.Gold : (hasTm ? UiBtnStyle.Jade : UiBtnStyle.Stone), 26, () =>
                    {
                        _wardrobeSlot = sl;
                        _wardrobeNotice = "";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        OpenSectLandmarkModal(3);
                    });
            }

            // 3 列 × 2 行手绘外观展示卡（每格 280 × 322，全览当前部位 T0~T5 造型 + 一键幻化/恢复原装！）
            GameSession.GetVisualTierRange(_wardrobeSlot, out int minT, out int maxT);
            int cardIdx = 0;
            for (int t = minT; t <= maxT; t++)
            {
                int tier = t;
                bool unlocked = _session.IsVisualStyleUnlocked(_wardrobeSlot, tier);
                bool activeTm = curTm == tier;
                var eq = _session.Battle.Equipped[(int)_wardrobeSlot];
                bool isEquippedNatural = eq != null && eq.VisualTier == tier && curTm < 0;
                string styleName = GameSession.GetVisualStyleName(_wardrobeSlot, tier);
                int rColorIdx = Mathf.Clamp(tier, 0, UiTokens.RaritySlotColors.Length - 1);

                int col = cardIdx % 3;
                int row = cardIdx / 3;
                cardIdx++;
                float cx = -294f + col * 294f;
                float cy = -218f - row * 336f;

                var card = UiTokens.MakeRect($"WStyle_{tier}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(cx, cy), new Vector2(280f, 322f));
                card.pivot = new Vector2(0.5f, 1f);
                Color bgTint = activeTm ? ArtLib.Hex("FAF0CE") : (unlocked ? Color.white : ArtLib.Hex("E5DDD0"));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), bgTint);

                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(126f, 126f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"),
                    unlocked ? UiTokens.RaritySlotColors[rColorIdx] : new Color(0.45f, 0.42f, 0.38f, 0.88f));
                var artSp = ArtLib.Load(SimBalance.GetArtKey(_wardrobeSlot, tier));
                if (artSp != null)
                {
                    var artImg = UiTokens.AddIcon(icBox, "Art", artSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(102f, 102f),
                        unlocked ? Color.white : new Color(0.22f, 0.20f, 0.18f, 0.80f));
                    artImg.preserveAspect = true;
                }
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                string stateLine = activeTm ? "<color=#145C2B>★ 幻化生效中</color>"
                    : (isEquippedNatural ? "<color=#8B5A12>当前原装</color>"
                    : (unlocked ? "<color=#2D5C88>已收集 · 可幻化</color>" : "<color=#6E5D4B>穿戴一次解锁</color>"));
                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(262f, 78f)),
                    $"{styleName}\n{stateLine}", 26, unlocked ? UiTokens.TextDark : UiTokens.TextSub, TextAnchor.MiddleCenter, false, true).lineSpacing = 1.15f;

                string btnLbl = activeTm ? "恢复原装" : (unlocked ? "幻化穿戴" : "未收集");
                UiBtnStyle btnStyle = activeTm ? UiBtnStyle.Crimson : (unlocked ? UiBtnStyle.Gold : UiBtnStyle.Stone);
                UiTokens.MakeComicButton(card, "ApplyTm", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(236f, 68f),
                    btnLbl, btnStyle, 28, () =>
                    {
                        if (!unlocked)
                        {
                            _wardrobeNotice = $"穿戴一次【{styleName}】即可永久解锁并赠 +20 灵玉！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            OpenSectLandmarkModal(3);
                            return;
                        }
                        int targetTier = activeTm ? -1 : tier;
                        if (_session.TrySetTransmogTier(_wardrobeSlot, targetTier, out string msg))
                        {
                            _wardrobeNotice = msg;
                            ProceduralSfx.I?.Play(activeTm ? "click" : "equip", 0.78f);
                            _onChanged?.Invoke();
                            OpenSectLandmarkModal(3);
                        }
                    }, true);
            }

            // 底部一键恢复原装条（当本部位已幻化时快捷复位）
            if (curTm >= 0)
            {
                UiTokens.MakeComicButton(body, "ResetSlotTm", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(420f, 64f),
                    $"恢复【{slotCn}】原装外观", UiBtnStyle.Stone, 26, () =>
                    {
                        if (_session.TrySetTransmogTier(_wardrobeSlot, -1, out string msg))
                        {
                            _wardrobeNotice = msg;
                            ProceduralSfx.I?.Play("click", 0.55f);
                            _onChanged?.Invoke();
                            OpenSectLandmarkModal(3);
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
            SetFullHeader($"江湖坊市 · {tabs[_shopTab]}", "ic_jade", $"灵玉 {UiTokens.FormatCompactNum(jade)}  |  铜钱 {UiTokens.FormatCompactNum(gold)}  |  观影 {_session.Profile.TotalAdWatches}次", "ui_talent_bg", true);

            bool[] shopDots = { (_session.Profile.DailyFreeShopClaimedMask & 1) == 0, false, false, _session.HasAnyDailyAdMilestoneReward() || _session.HasAnyBattlePassReward() || _session.CanClaimAnyHonorVisualReward() };
            BuildBottomHexTabs(tabs, _shopTab, idx =>
            {
                _shopTab = idx;
                _shopNotice = "";
                RebuildContent(DrawerKind.Shop);
            }, shopDots);

            // 1. 顶部水墨白须掌柜 NPC 横幅（高 356px，完全对标视频 2 1:30 商店老板横幅！）
            var banner = UiTokens.MakeRect("ShopBanner", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1024f, 356f));
            UiTokens.AddImage(banner, UiTokens.UiSprite("ui_shopkeeper_banner"), Color.white, true, Image.Type.Simple);

            // 右侧掌柜招牌语录 / 零静默交互实时回执（差额与获取路径一眼清晰！）
            var bubble = UiTokens.MakeRect("Greeting", banner, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-22f, 24f), new Vector2(416f, 168f));
            UiTokens.AddImage(bubble, UiTokens.UiSprite("ui_plaque_wood"), Color.white);
            string bubbleText = !string.IsNullOrEmpty(_shopNotice)
                ? _shopNotice
                : "★ 大侠珍宝坊 ★\n江湖百宝 · 每日上新";
            UiTokens.AddText(UiTokens.MakeStretch("BT", bubble, 22f, 18f, 22f, 18f),
                bubbleText, 26, !string.IsNullOrEmpty(_shopNotice) ? ArtLib.Hex("FFF6C8") : ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true).lineSpacing = 1.18f;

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

            var rib = UiTokens.MakeRect("Rib", feat, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(194f, -14f), new Vector2(236f, 52f));
            UiTokens.AddImage(rib, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
            UiTokens.AddText(rib, mp.Tag, 26, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);

            var fTxt = UiTokens.MakeRect("FTxt", feat, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(196f, -22f), new Vector2(490f, 132f));
            fTxt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(fTxt, $"{mp.Title}\n内含：魂晶 ×{mp.Amount1} + 唤灵符 ×{mp.Amount2}", 28, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleLeft, true, true);

            UiTokens.MakeComicButton(feat, "ClaimMp", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(264f, 94f),
                mpClaimed ? "已领取" : "免费领取", mpCan ? UiBtnStyle.Gold : UiBtnStyle.Stone, 34, () =>
                {
                    if (mpClaimed)
                    {
                        _shopNotice = "此档通关特惠礼已领取！\n切【每日特惠】看更多高关秘宝";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Shop);
                        return;
                    }
                    if (!mpCan)
                    {
                        _shopNotice = $"需通关第 {mp.ReqStage} 关解锁！\n击败关底首领即可免费领取";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Shop);
                        return;
                    }
                    if (_session.TryClaimMilestonePack(0))
                    {
                        _shopNotice = $"★ 领取成功！得 魂晶×{mp.Amount1} + 唤灵符×{mp.Amount2}";
                        ProceduralSfx.I?.Play("levelup", 0.9f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Shop);
                    }
                }, true);

            // 下方 3×2 大号每日福利折扣货架（316×370，大图标 + 27px 名称 + 82px 高大钮，彻底消灭底部空白！）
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

                // 右上朱红超值丝带（26px 满足全游大字可读底线！）
                var tag = UiTokens.MakeRect("Tag", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(198f, 50f));
                tag.pivot = new Vector2(1f, 1f);
                UiTokens.AddImage(tag, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
                UiTokens.AddText(tag, gift.Tag, 26, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);

                UiTokens.AddIcon(card, "Ic", UiTokens.UiSprite(UiTokens.CurrencyIconKey(gift.Reward)), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(120f, 120f));
                int scaledGiftAmt = _session.GetScaledDailyFreeGiftAmount(gid);
                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(296f, 62f)),
                    $"{gift.Title} ×{scaledGiftAmt}", 27, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                UiTokens.MakeComicButton(card, "Claim", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(274f, 84f),
                    claimed ? "已领取" : (gift.RequireAd ? "▶ 免费领" : "免费领"),
                    claimed ? UiBtnStyle.Stone : (gift.RequireAd ? UiBtnStyle.Gold : UiBtnStyle.Jade), 30, () =>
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
            UiTokens.AddText(UiTokens.MakeRect("Hdr", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(960f, 46f)),
                "推关里程碑秘宝（第 1 关 → 第 30 关 · 8 档长线回馈）",
                28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            int cnt = GameSession.MilestonePacks.Length;
            var content = MakeVerticalScrollContent(deck, "MpScroll", 64f, 14f, 20f + cnt * 244f);
            for (int i = 0; i < cnt; i++)
            {
                int id = i;
                var mp = GameSession.MilestonePacks[i];
                bool claimed = _session.IsMilestonePackClaimed(id);
                bool can = _session.CanClaimMilestonePack(id);

                var card = UiTokens.MakeRect($"Mp_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f - i * 244f), new Vector2(960f, 228f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddIcon(card, "Chest", UiTokens.UiSprite("ic_chest_gold"), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(138f, 138f));

                var rib = UiTokens.MakeRect("Rib", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(180f, -12f), new Vector2(226f, 50f));
                UiTokens.AddImage(rib, UiTokens.UiSprite("ui_discount_ribbon"), Color.white, false, Image.Type.Simple);
                UiTokens.AddText(rib, mp.Tag, 26, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);

                var tRt = UiTokens.MakeRect("Info", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(184f, -20f), new Vector2(492f, 136f));
                tRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(tRt, $"{mp.Title}（第{mp.ReqStage}关）\n内含：{ShopCurrencyName(mp.Reward1)}×{mp.Amount1} + {ShopCurrencyName(mp.Reward2)}×{mp.Amount2}",
                    27, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.22f;

                string btnLbl = claimed ? "已领取" : (mp.JadeCost == 0 ? "免费领取" : $"{mp.JadeCost} 灵玉");
                UiTokens.MakeComicButton(card, "Buy", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(248f, 88f),
                    btnLbl, can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 30, () =>
                    {
                        if (claimed)
                        {
                            _shopNotice = $"【{mp.Title}】已领取！\n继续推关解锁下一档秘宝";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Shop);
                            return;
                        }
                        if (_session.Profile.HighestStageCleared < mp.ReqStage)
                        {
                            _shopNotice = $"需先通关第 {mp.ReqStage} 关！\n当前最高第 {_session.Profile.HighestStageCleared} 关";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Shop);
                            return;
                        }
                        if (mp.JadeCost > 0 && jade < mp.JadeCost)
                        {
                            _shopNotice = $"灵玉差 {mp.JadeCost - jade:N0}！\n去【无尽剑塔/成就】免费赚灵玉";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Shop);
                            return;
                        }
                        if (_session.TryClaimMilestonePack(id))
                        {
                            _shopNotice = $"★ 已兑换【{mp.Title}】！";
                            ProceduralSfx.I?.Play("levelup", 0.88f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Shop);
                        }
                    }, true);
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
                float y = -20f - row * 328f;
                string costName = offer.CostCur == CurrencyType.Gold ? "铜钱" : "灵玉";

                var card = UiTokens.MakeRect($"Offer_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(314f, 312f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddIcon(card, "Ic", UiTokens.UiSprite(UiTokens.CurrencyIconKey(offer.RewardCur)), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(106f, 106f));

                int scaledAmt = _session.GetScaledShopOfferRewardAmt(i);
                string offerTitle = (offer.RewardCur == CurrencyType.ArcaneDust || offer.RewardCur == CurrencyType.Gold)
                    ? $"{ShopCurrencyName(offer.RewardCur)}宝箱 ×{scaledAmt}"
                    : offer.Name;
                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -132f), new Vector2(298f, 76f)),
                    $"{offerTitle}\n限购 {bought}/{offer.DailyLimit}", 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                UiTokens.MakeComicButton(card, "Buy", new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(274f, 80f),
                    soldOut ? "已售罄" : $"{offer.CostAmt}{costName}",
                    canAfford ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                    {
                        if (soldOut)
                        {
                            _shopNotice = $"【{offerTitle}】今日已售罄！\n点下方刷新或明日零点补货";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Shop);
                            return;
                        }
                        if (!canAfford)
                        {
                            int diff = offer.CostAmt - _session.GetCurrency(offer.CostCur);
                            string src = offer.CostCur == CurrencyType.Gold ? "去【红晶矿洞/主线】立赚铜钱" : "去【无尽剑塔/活跃】免费赚灵玉";
                            _shopNotice = $"{costName}不足（差 {diff:N0}）！\n{src}";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Shop);
                            return;
                        }
                        if (_session.TryBuyShopOffer(slotIdx))
                        {
                            _shopNotice = $"★ 购入【{offerTitle}】成功！";
                            ProceduralSfx.I?.Play("loot", 0.72f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Shop);
                        }
                    }, true);
            }

            int refLeft = _session.Profile.DailyShopRefreshLeft;
            UiTokens.MakeComicButton(deck, "RefreshShop", new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(560f, 94f),
                refLeft > 0 ? $"▶ 免费刷新（剩 {refLeft} 次）" : "今日免费刷新已用尽",
                refLeft > 0 ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 32, () =>
                {
                    if (refLeft <= 0)
                    {
                        _shopNotice = "今日免费刷新已用尽\n明日零点自动重置全部货架！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Shop);
                        return;
                    }
                    RewardGate.RequestReward("shop_refresh", () =>
                    {
                        _session.TryRefreshShopByAd();
                        _shopNotice = "★ 坊市货架已焕新，速来选购！";
                        ProceduralSfx.I?.Play("levelup", 0.7f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Shop);
                    });
                }, true);
        }

        void BuildShopPrivilegeDeck(RectTransform deck)
        {
            // 顶部双子页签切换：【墨韵战令 · 14日循环】 vs 【观影特权 · 阶梯/终身】
            bool bpDot = _session.HasAnyBattlePassReward();
            bool adDot = _session.HasAnyDailyAdMilestoneReward() || _session.CanClaimAnyHonorVisualReward();
            UiTokens.MakeComicButton(deck, "SubTabBp", new Vector2(0.5f, 1f), new Vector2(-242f, -12f), new Vector2(468f, 68f),
                bpDot ? "★ 墨韵战令 (有奖!)" : $"墨韵战令 · Lv.{_session.BattlePassLevel}",
                _shopPrivilegeSubTab == 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                {
                    _shopPrivilegeSubTab = 0;
                    ProceduralSfx.I?.Play("click", 0.45f);
                    RebuildContent(DrawerKind.Shop);
                });
            UiTokens.MakeComicButton(deck, "SubTabAdPriv", new Vector2(0.5f, 1f), new Vector2(242f, -12f), new Vector2(468f, 68f),
                adDot ? "★ 观影特权 (有奖!)" : "观影阶梯 · 终身荣誉",
                _shopPrivilegeSubTab == 1 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                {
                    _shopPrivilegeSubTab = 1;
                    ProceduralSfx.I?.Play("click", 0.45f);
                    RebuildContent(DrawerKind.Shop);
                });

            if (_shopPrivilegeSubTab == 0)
            {
                BuildShopBattlePassDeck(deck);
                return;
            }

            var content = MakeVerticalScrollContent(deck, "PrivScroll", 90f, 22f, 434f + MetaConfig.AdPrivilegeTiers.Length * 112f);

            var dailyHdr = UiTokens.MakeRect("DailyAdHdr", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(964f, 56f));
            UiTokens.AddImage(dailyHdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.16f, 0.11f, 0.07f, 0.92f));
            UiTokens.AddText(dailyHdr, $"【今日观影阶梯礼】今日已观影 {_session.TodayAdWatches} 次 · 每日零点重置",
                26, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);

            for (int i = 0; i < MetaConfig.DailyAdMilestones.Length; i++)
            {
                int mid = i;
                var m = MetaConfig.DailyAdMilestones[i];
                bool claimed = _session.IsDailyAdMilestoneClaimed(mid);
                bool can = _session.CanClaimDailyAdMilestone(mid);
                int col = i % 2;
                int row = i / 2;
                float cx = col == 0 ? -244f : 244f;
                float cy = -72f - row * 138f;

                var card = UiTokens.MakeRect($"DailyAdMs_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(cx, cy), new Vector2(476f, 128f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), can ? ArtLib.Hex("FAF0D7") : Color.white);

                var tRt = UiTokens.MakeRect("T", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(286f, 108f));
                tRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(tRt, $"{m.Title} ({m.ReqTodayAds}次)\n<size=26><color=#5B4B39>{ShopCurrencyName(m.Cur1)}×{m.Amt1} + {ShopCurrencyName(m.Cur2)}×{m.Amt2}</color></size>",
                    26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.16f;

                UiTokens.MakeComicButton(card, "ClaimMs", new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(154f, 72f),
                    claimed ? "已领取" : (can ? "领 取" : $"{_session.TodayAdWatches}/{m.ReqTodayAds}"),
                    can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                    {
                        if (claimed)
                        {
                            _shopNotice = $"【{m.Title}】今日已领取！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Shop);
                            return;
                        }
                        if (!can)
                        {
                            int lack = Math.Max(1, m.ReqTodayAds - _session.TodayAdWatches);
                            _shopNotice = $"今日再观影 {lack} 次即可领【{m.Title}】\n免费领福利/补魂晶均计入！";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Shop);
                            return;
                        }
                        if (_session.TryClaimDailyAdMilestone(mid))
                        {
                            _shopNotice = $"★ 已领【{m.Title}】阶梯豪礼！";
                            ProceduralSfx.I?.Play("levelup", 0.82f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Shop);
                        }
                    }, true);
            }

            var hdr = UiTokens.MakeRect("PrivHdr", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -352f), new Vector2(964f, 56f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.16f, 0.11f, 0.07f, 0.92f));
            UiTokens.AddText(hdr, $"【侠客终身荣誉】累计已观影 {_session.Profile.TotalAdWatches} 次 · 永久生效",
                26, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);

            for (int i = 0; i < MetaConfig.AdPrivilegeTiers.Length; i++)
            {
                int tierIdx = i;
                var t = MetaConfig.AdPrivilegeTiers[i];
                bool reached = _session.Profile.TotalAdWatches >= t.ReqAds || (i == 0 && _session.GetAccountAgeDay() >= 3);
                bool claimed = _session.IsHonorMilestoneRewardClaimed(tierIdx);
                bool canClaim = reached && !claimed;
                var row = UiTokens.MakeRect($"Priv_{i}", content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -418f - i * 112f), new Vector2(964f, 102f));
                UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), canClaim ? ArtLib.Hex("FFF2C4") : (claimed ? ArtLib.Hex("FAF0D7") : Color.white));

                string btnLbl = claimed ? "✓ 已领激活" : (canClaim ? "领 取 大 奖" : $"{_session.Profile.TotalAdWatches}/{t.ReqAds} 次");
                UiBtnStyle btnStyle = canClaim ? UiBtnStyle.Gold : (claimed ? UiBtnStyle.Jade : UiBtnStyle.Stone);
                var claimBtn = UiTokens.MakeComicButton(row, "HonorClaimBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(210f, 68f),
                    btnLbl, btnStyle, 26, () =>
                    {
                        if (claimed)
                        {
                            _router?.OpenDrawer(DrawerKind.Wings);
                            return;
                        }
                        if (!canClaim)
                        {
                            int lack = Math.Max(1, t.ReqAds - _session.Profile.TotalAdWatches);
                            _shopNotice = $"再观影 {lack} 次即可领取【{t.Title}】";
                            ProceduralSfx.I?.Play("click", 0.45f);
                            RebuildContent(DrawerKind.Shop);
                            return;
                        }
                        if (_session.TryClaimHonorMilestoneReward(tierIdx, out string hMsg))
                        {
                            _shopNotice = $"★ {hMsg}";
                            ProceduralSfx.I?.Play("levelup", 0.90f);
                            ShadowForge.Platform.Haptics.Medium();
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Shop);
                        }
                    }, true);
                if (canClaim)
                    UiTokens.MakeRedDot(claimBtn.GetComponent<RectTransform>(), new Vector2(-6f, -6f), 20f, startActive: true);

                var txtRt = UiTokens.MakeRect("T", row, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(24f, 0f), new Vector2(-254f, 92f));
                txtRt.pivot = new Vector2(0f, 0.5f);
                string subNote = i == 0 ? "累计观影 3 次或登录第 3 天可领" : $"累计观影 {t.ReqAds} 次可领大奖并永久生效";
                UiTokens.AddText(txtRt,
                    $"{t.Title}\n<color=#6D5B47>{subNote}</color>",
                    26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.16f;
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
