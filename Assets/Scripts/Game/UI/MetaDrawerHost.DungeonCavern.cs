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
                ? $"红晶 {_session.GetCurrency(CurrencyType.ArcaneDust)} | 秘境令 {_session.GetCurrency(CurrencyType.DungeonTicket)} | 剑塔{p.EndlessTowerFloor + 1}层"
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

        // ==================== 页签 0：4 张宽幅手绘秘境横幅大卡（对标视频 2 1:22~1:26！） ====================

        void BuildIllustratedDungeonBanners()
        {
            var left = _session.Profile.DailyDungeonLeft;
            string[] titles = { "灵尘矿脉", "妖王悬赏", $"无尽剑塔 · 第 {_session.Profile.EndlessTowerFloor + 1} 层", "侠客演武场" };
            string[] descs =
            {
                "狂殴灵柱 · 赢海量红晶与铜钱",
                "限时斩妖王 · 必掉强化精铁",
                "逐层破剑塔 · 首通狂送残卷灵玉",
                "单挑剑客镜像 · 赢灵玉与唤灵符"
            };
            string[][] rewardIcons =
            {
                new[] { "ic_dust", "ic_gold" },
                new[] { "ic_soul", "ic_jade" },
                new[] { "ic_scroll", "ic_jade" },
                new[] { "ic_jade", "ic_gold" }
            };
            bool[] allowSweep = { true, true, false, true };

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                int leftCnt = i == 2 ? -1 : left[i];
                bool canRun = _session.CanEnterOrSweepDungeon(idx, out bool useTicket);
                float y = -18f - i * 286f;

                // 宽幅场景横幅卡（1004×264，内含完整手绘 dg_banner_0..3 插画！）
                var card = UiTokens.MakeRect($"DungBanner_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1004f, 264f));
                UiTokens.AddImage(card, UiTokens.UiSprite($"dg_banner_{i}"), Color.white, true, Image.Type.Simple);

                // 右侧柔和暗墨半透渐变遮罩，保证按钮与奖励区读数 100% 锐利！
                var shade = UiTokens.MakeRect("RightShade", card, new Vector2(0.46f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
                UiTokens.AddImage(shade, ArtLib.WhiteRect, new Color(0.08f, 0.06f, 0.05f, 0.62f));

                // 左上次数/门票墨玉徽牌（免费次数用尽且持有秘境令时清晰显示可消耗秘境令！）
                var ticketTag = UiTokens.MakeRect("TickTag", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -16f), new Vector2(268f, 44f));
                UiTokens.AddImage(ticketTag, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.07f, 0.05f, 0.90f));
                string tagText = leftCnt < 0 ? "★ 不限次数"
                    : (leftCnt > 0 ? $"今日余 {leftCnt} 次"
                    : (useTicket ? $"秘境令入场 (余{_session.GetCurrency(CurrencyType.DungeonTicket)})" : "今日余 0 次"));
                UiTokens.AddText(ticketTag, tagText, 22,
                    canRun ? (useTicket ? ArtLib.Hex("FFE98A") : ArtLib.Hex("8AFFA6")) : ArtLib.Hex("FF968A"), TextAnchor.MiddleCenter, true, true);

                // 右上标题与副标题（28px 大题 + 23px 精简一句通收益！）
                var tRt = UiTokens.MakeRect("Title", card, new Vector2(0.48f, 1f), new Vector2(1f, 1f), new Vector2(12f, -16f), new Vector2(-24f, 102f));
                tRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(tRt, $"{titles[i]}\n<size=23><color=#EFE6D5>{descs[i]}</color></size>",
                    28, ArtLib.Hex("FFE99A"), TextAnchor.UpperLeft, true, true);

                // 中下奖励预览方框图标
                for (int r = 0; r < rewardIcons[i].Length; r++)
                {
                    var rBox = UiTokens.MakeRect($"Rew_{r}", card, new Vector2(0.48f, 0f), new Vector2(0.48f, 0f), new Vector2(16f + r * 72f, 22f), new Vector2(62f, 62f));
                    rBox.pivot = new Vector2(0f, 0f);
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", rBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[r == 0 ? 3 : 4]);
                    UiTokens.AddIcon(rBox, "Ic", UiTokens.UiSprite(rewardIcons[i][r]), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46f, 46f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", rBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);
                }

                // 右下双漫画大钮：进本挑战 + 一键扫荡
                UiTokens.MakeComicButton(card, "EnterBtn", new Vector2(1f, 0f), new Vector2(allowSweep[i] ? -194f : -20f, 18f), new Vector2(174f, 76f),
                    useTicket ? "秘境令进" : "进本挑战", canRun ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                    {
                        if (_session.TryEnterDungeon(idx))
                        {
                            ProceduralSfx.I?.Play("slash", 0.72f);
                            _router.CloseDrawer();
                            _onChanged?.Invoke();
                        }
                    }, canRun);

                if (allowSweep[i])
                {
                    UiTokens.MakeComicButton(card, "SweepBtn", new Vector2(1f, 0f), new Vector2(-16f, 18f), new Vector2(166f, 76f),
                        useTicket ? "秘境令扫" : "一键扫荡", canRun ? UiBtnStyle.Jade : UiBtnStyle.Stone, 24, () =>
                        {
                            if (_session.TrySweepDungeon(idx))
                            {
                                ProceduralSfx.I?.Play("loot", 0.78f);
                                _onChanged?.Invoke();
                                RebuildContent(DrawerKind.Dungeon);
                            }
                        }, canRun);
                }
            }
        }

        // ==================== 页签 1：灵脉探矿（对标视频 2 0:00~0:15！） ====================

        void BuildCavernExploreTab()
        {
            var p = _session.Profile;

            // 顶部一句通功能标 + 体力补给按钮
            var topCard = UiTokens.MakeRect("CavTop", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(996f, 108f));
            UiTokens.AddImage(topCard, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.14f, 0.16f, 0.90f));
            var tInfo = UiTokens.MakeRect("Info", topCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(704f, 88f));
            tInfo.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(tInfo, $"探脉 Lv.{p.CavernLevel}（{p.CavernExp}/{_session.GetCavernExpNeed()}）\n<size=23><color=#D8FBFF>灵脉体力 {p.CavernStamina}/30 · 掘出原晶供打磨入阵</color></size>",
                25, ArtLib.Hex("FFE99A"), TextAnchor.MiddleLeft, true, true);

            bool canAdRefill = p.DailyCavernRefillLeft > 0;
            UiTokens.MakeComicButton(topCard, "RefillSta", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(236f, 72f),
                canAdRefill ? $"▶ 补体力 ({p.DailyCavernRefillLeft})" : "30玉补体力",
                canAdRefill ? UiBtnStyle.Jade : UiBtnStyle.Gold, 23, () =>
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

            var noticeBar = UiTokens.MakeRect("Notice", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 286f), new Vector2(960f, 84f));
            UiTokens.AddImage(noticeBar, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddText(noticeBar, string.IsNullOrEmpty(_cavernNotice)
                ? $"待打磨灵晶：{queuedCount} / 6"
                : _cavernNotice, 24, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            // 6 槽紧凑预览条
            for (int s = 0; s < 6; s++)
            {
                int rar = p.CrystalQueueRarity[s];
                var box = UiTokens.MakeRect($"QPrev_{s}", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-325f + s * 130f, 178f), new Vector2(106f, 94f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite(rar > 0 ? "ui_slot_equipped" : "ui_slot_empty"),
                    rar > 0 ? UiTokens.RaritySlotColors[Mathf.Clamp(rar + 1, 1, 6)] : Color.white);
                if (rar > 0)
                    UiTokens.AddIcon(box, "Cr", UiTokens.UiSprite($"ic_crystal_{rar}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);
            }

            // 底部双漫画大钮：单次探索 / 一键探索
            bool canExplore = p.CavernStamina >= 5 && queuedCount < 6;
            UiTokens.MakeComicButton(_fullBody, "Explore1", new Vector2(0.5f, 0f), new Vector2(-216f, 44f), new Vector2(390f, 96f),
                queuedCount >= 6 ? "打磨队列已满" : "探 索 灵 脉 (-5体)",
                canExplore ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                {
                    if (_session.TryExploreCavern(false, out int rar, out int dust))
                    {
                        _cavernNotice = $"★ 探脉有喜！掘得【{GameSession.CrystalNames[rar]}】并获灵尘 +{dust}！";
                        ProceduralSfx.I?.Play("loot", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, canExplore);

            UiTokens.MakeComicButton(_fullBody, "ExploreAll", new Vector2(0.5f, 0f), new Vector2(216f, 44f), new Vector2(390f, 96f),
                queuedCount >= 6 ? "前往灵晶打磨 →" : "一 键 探 索",
                queuedCount >= 6 ? UiBtnStyle.Jade : (canExplore ? UiBtnStyle.Jade : UiBtnStyle.Stone), 24, () =>
                {
                    if (queuedCount >= 6)
                    {
                        _dungeonTab = 2;
                        RebuildContent(DrawerKind.Dungeon);
                    }
                    else if (_session.TryExploreCavern(true, out int rar, out int dust))
                    {
                        _cavernNotice = $"★ 一键探脉满载而归！最高得【{GameSession.CrystalNames[rar]}】 · 灵尘 +{dust}";
                        ProceduralSfx.I?.Play("levelup", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, canExplore || queuedCount >= 6);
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

            // 顶部一句通信息牌
            var hdr = UiTokens.MakeRect("PolHdr", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(980f, 82f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.14f, 0.16f, 0.90f));
            UiTokens.AddText(hdr, $"灵晶打磨 Lv.{p.PolishLevel} · 满 40 自动共鸣",
                25, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            // 中央巨型待打磨灵晶 + 进度条
            if (rar > 0)
            {
                var pGlow = UiTokens.MakeRect("ActiveCrGlow", _fullBody, new Vector2(0.5f, 0.61f), new Vector2(0.5f, 0.61f), Vector2.zero, new Vector2(310f, 310f));
                UiTokens.AddImage(pGlow, ArtLib.CircleSoft, new Color(0.32f, 0.92f, 0.85f, 0.36f), false, Image.Type.Simple);
                UiTokens.AddIcon(_fullBody, "ActiveCr", UiTokens.UiSprite($"ic_crystal_{rar}"), new Vector2(0.5f, 0.61f), Vector2.zero, new Vector2(222f, 222f));
                UiTokens.AddText(UiTokens.MakeRect("CrName", _fullBody, new Vector2(0.5f, 0.45f), new Vector2(0.5f, 0.45f), Vector2.zero, new Vector2(460f, 44f)),
                    $"{GameSession.CrystalNames[rar]}（槽位 {_selectedCrystalSlot + 1}）", 27, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

                var bar = UiTokens.MakeRect("PolProg", _fullBody, new Vector2(0.5f, 0.39f), new Vector2(0.5f, 0.39f), Vector2.zero, new Vector2(560f, 40f));
                UiTokens.AddImage(bar, UiTokens.UiSprite("ui_bar_frame"), Color.white);
                var inner = UiTokens.MakeStretch("In", bar, 4f, 4f, 4f, 4f);
                UiTokens.AddImage(inner, ArtLib.WhiteRect, ArtLib.Hex("2B3438"));
                var fill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", inner), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("38E2C8"), false, Image.Type.Filled);
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillAmount = Mathf.Clamp01(prog / 40f);
                UiTokens.AddText(bar, $"打磨进度：{prog} / 40", 24, Color.white, TextAnchor.MiddleCenter, true, true, false);
            }
            else
            {
                UiTokens.AddText(UiTokens.MakeRect("Empty", _fullBody, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(720f, 120f)),
                    "当前无待打磨原晶\n请先前往【灵脉探矿】挖掘稀有灵晶！", 25, ArtLib.Hex("D8FBFF"), TextAnchor.MiddleCenter, true, true);
            }

            // 下方 6 个可点击队列槽
            var deck = UiTokens.MakeRect("QueueDeck", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(1004f, 340f));
            UiTokens.AddImage(deck, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            for (int s = 0; s < 6; s++)
            {
                int slotIdx = s;
                int sRar = p.CrystalQueueRarity[s];
                int sProg = p.CrystalQueueProgress[s];
                bool sel = s == _selectedCrystalSlot;

                var box = UiTokens.MakeRect($"QSlot_{s}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-362f + s * 145f, -26f), new Vector2(130f, 138f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite(sRar > 0 ? "ui_slot_equipped" : "ui_slot_empty"),
                    sel ? ArtLib.Hex("FFE26A") : (sRar > 0 ? UiTokens.RaritySlotColors[Mathf.Clamp(sRar + 1, 1, 6)] : Color.white));
                if (sRar > 0)
                {
                    UiTokens.AddIcon(box, "Cr", UiTokens.UiSprite($"ic_crystal_{sRar}"), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(78f, 78f));
                    UiTokens.AddText(UiTokens.MakeRect("P", box, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(124f, 30f)),
                        $"{sProg}/40", 22, Color.white, TextAnchor.MiddleCenter, true, true, true);
                }
                else
                {
                    UiTokens.AddText(box, "空槽", 23, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false);
                }
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);
                box.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedCrystalSlot = slotIdx;
                    ProceduralSfx.I?.Play("click", 0.45f);
                    RebuildContent(DrawerKind.Dungeon);
                });
            }

            bool canPolish = rar > 0 && p.CavernStamina >= 3;
            UiTokens.MakeComicButton(deck, "Polish1", new Vector2(0.5f, 0f), new Vector2(-216f, 34f), new Vector2(380f, 92f),
                rar <= 0 ? "前往探矿" : "精细打磨 (-3体)", canPolish || rar <= 0 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 24, () =>
                {
                    if (rar <= 0)
                    {
                        _dungeonTab = 1;
                        RebuildContent(DrawerKind.Dungeon);
                    }
                    else if (_session.TryPolishCrystal(_selectedCrystalSlot, false, out bool done, out int pwr))
                    {
                        _cavernNotice = done ? $"★ 打磨完成！灵晶共鸣入阵（灵力 {pwr}）战力飙升！" : "打磨进度 +10/40！";
                        ProceduralSfx.I?.Play(done ? "levelup" : "click", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, canPolish || rar <= 0);

            UiTokens.MakeComicButton(deck, "PolishAll", new Vector2(0.5f, 0f), new Vector2(216f, 34f), new Vector2(380f, 92f),
                "一 键 打 磨 共 鸣", canPolish ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                {
                    if (_session.TryPolishCrystal(_selectedCrystalSlot, true, out bool done, out int pwr))
                    {
                        _cavernNotice = done ? $"★ 一键打磨大成！已入灵阵共鸣（灵力 {pwr}）！" : "体力不足，已打磨至当前上限";
                        ProceduralSfx.I?.Play("levelup", 0.90f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, canPolish);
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

                var node = UiTokens.MakeRect($"Altar_{a}", stage, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), altarPos[a], new Vector2(246f, 200f));
                UiTokens.AddImage(node, UiTokens.UiSprite("ui_parchment_card"), lit ? ArtLib.Hex("FFF2CC") : new Color(0.84f, 0.85f, 0.86f, 0.94f));
                if (lit)
                {
                    UiTokens.AddIcon(node, "Cr", UiTokens.UiSprite($"ic_crystal_{Mathf.Clamp(tier, 1, 5)}"), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(88f, 88f));
                }
                else
                {
                    UiTokens.AddIcon(node, "Empty", UiTokens.UiSprite("ui_skill_socket"), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(78f, 78f));
                }
                UiTokens.AddText(UiTokens.MakeRect("Nm", node, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 44f), new Vector2(232f, 36f)),
                    GameSession.CavernAltarNames[a], 24, ArtLib.Hex("231B14"), TextAnchor.MiddleCenter, false, true);
                UiTokens.AddText(UiTokens.MakeRect("Val", node, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(232f, 32f)),
                    lit ? $"灵力 {pwr}" : "待共鸣", 22, lit ? ArtLib.Hex("145E2A") : ArtLib.Hex("38312A"), TextAnchor.MiddleCenter, false, true);
            }

            // 底部总属性汇总羊皮纸卡
            _session.GetCavernResonanceSummary(out int atk, out int hp, out int def, out float critPct, out float skillPct);
            var sumCard = UiTokens.MakeRect("SumCard", _fullBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(990f, 224f));
            UiTokens.AddImage(sumCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);
            UiTokens.AddText(sumCard,
                $"★ 灵阵共鸣永久总加成 ★\n攻击 +{atk}   气血 +{hp}   防御 +{def}\n暴击 +{critPct:0.0}%   技能伤害 +{skillPct:0.0}%",
                26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true).lineSpacing = 1.28f;
        }
    }
}
