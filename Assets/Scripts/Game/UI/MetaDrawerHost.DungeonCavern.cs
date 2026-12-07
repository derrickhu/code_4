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

        // ==================== 页签 0：4 张宽幅手绘秘境横幅大卡（对标《无尽宝藏》：点卡看详情与掉落 · 首通第1层解扫 · 零生硬简称） ====================

        void BuildIllustratedDungeonBanners()
        {
            var left = _session.Profile.DailyDungeonLeft;
            bool inDungeonNow = _session.Battle.Mode != BattleMode.MainCampaign;
            int tickets = _session.GetCurrency(CurrencyType.DungeonTicket);

            // 顶部清晰引导与实时反馈条（永远不再静默失败！）
            bool hasFeedback = !string.IsNullOrEmpty(_dungeonFeedbackMsg);
            var guideBar = UiTokens.MakeRect("DungGuideBar", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(1004f, 54f));
            UiTokens.AddImage(guideBar, UiTokens.UiSprite("ui_res_ribbon"),
                hasFeedback ? new Color(0.32f, 0.14f, 0.06f, 0.94f) : new Color(0.11f, 0.08f, 0.06f, 0.90f));
            string guideTxt = hasFeedback
                ? $"★ {_dungeonFeedbackMsg}"
                : (inDungeonNow
                    ? "★ 正在秘境激战中 · 点【返回战斗】继续，点卡片可查玩法"
                    : "★ 点击任意秘境查看玩法与掉落 · 首通第 1 层后解锁一键扫荡");
            UiTokens.AddText(guideBar, guideTxt, 26,
                hasFeedback ? ArtLib.Hex("FFE680") : ArtLib.Hex("EFE6D5"), TextAnchor.MiddleCenter, true, true);

            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                var info = GameSession.GetDungeonDisplayInfo(idx);
                int clearedTier = _session.GetDungeonClearedTier(idx);
                int nextTier = _session.GetDungeonNextTier(idx);
                int leftCnt = idx == 2 ? -1 : left[idx];
                bool canRun = _session.CanEnterOrSweepDungeon(idx, out bool useTicket);
                bool sweepUnlocked = info.SupportsSweep && clearedTier > 0;
                float y = -74f - i * 274f;

                // 宽幅场景横幅卡（1004×258，整张卡片可点击打开《无尽宝藏》式秘境详情与掉落预览！）
                var card = UiTokens.MakeRect($"DungBanner_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1004f, 258f));
                UiTokens.AddImage(card, UiTokens.UiSprite($"dg_banner_{i}"), Color.white, true, Image.Type.Simple);
                card.gameObject.AddComponent<UiPressScale>();
                card.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    _dungeonFeedbackMsg = "";
                    OpenDungeonDetailModal(idx);
                });

                // 右侧柔和暗墨遮罩，保证标题/说明/按钮读数 100% 锐利（raycastTarget=false 避免阻挡卡片点击！）
                var shade = UiTokens.MakeRect("RightShade", card, new Vector2(0.45f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
                UiTokens.AddImage(shade, ArtLib.WhiteRect, new Color(0.08f, 0.06f, 0.05f, 0.72f), false);

                // 左上次数/门票墨玉徽牌
                var ticketTag = UiTokens.MakeRect("TickTag", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(304f, 44f));
                UiTokens.AddImage(ticketTag, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.07f, 0.05f, 0.90f), false);
                string tagText = leftCnt < 0 ? "★ 不限次数"
                    : (leftCnt > 0 ? $"今日免费余 {leftCnt} 次"
                    : (useTicket ? $"可用秘境令 (余{tickets})" : "今日余 0 次"));
                UiTokens.AddText(ticketTag, tagText, 26,
                    canRun ? (useTicket ? ArtLib.Hex("FFE98A") : ArtLib.Hex("8AFFA6")) : ArtLib.Hex("FF968A"), TextAnchor.MiddleCenter, true, true, false);

                // 左下「查看详情 >」醒目微章，一眼告知整卡可点击查规则与掉落！
                var detailHint = UiTokens.MakeRect("DetailHint", card, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 14f), new Vector2(182f, 40f));
                UiTokens.AddImage(detailHint, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.08f, 0.06f, 0.05f, 0.80f), false);
                UiTokens.AddText(detailHint, "玩法详情 >", 26, ArtLib.Hex("FFF2CC"), TextAnchor.MiddleCenter, true, true, false);

                // 右上标题（含清晰分层进度）+ 一句话直白产出说明
                string tierStr = info.Index == 1 ? $"难度{nextTier}" : $"第{nextTier}{info.TierUnit}";
                var tRt = UiTokens.MakeRect("Title", card, new Vector2(0.45f, 1f), new Vector2(1f, 1f), new Vector2(14f, -12f), new Vector2(-24f, 118f));
                tRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(tRt, $"{info.Name} · {tierStr}\n<size=26><color=#EFE6D5>{info.ShortDesc}</color></size>",
                    30, ArtLib.Hex("FFE99A"), TextAnchor.UpperLeft, true, true, false);

                // 中下奖励预览方框图标（紧凑 56×56 留足右侧按钮呼吸净空）
                for (int r = 0; r < info.RewardIconKeys.Length; r++)
                {
                    var rBox = UiTokens.MakeRect($"Rew_{r}", card, new Vector2(0.45f, 0f), new Vector2(0.45f, 0f), new Vector2(14f + r * 64f, 22f), new Vector2(56f, 56f));
                    rBox.pivot = new Vector2(0f, 0f);
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", rBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[r == 0 ? 3 : 4], false);
                    UiTokens.AddIcon(rBox, "Ic", UiTokens.UiSprite(info.RewardIconKeys[r]), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42f, 42f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", rBox), UiTokens.UiSprite("ui_slot_frame"), Color.white, false);
                }

                // 右下动作区：严格贯彻「首通第1层解锁扫荡」与自然中文大字（彻底删除令人困惑的“令进/令扫”！）
                if (!sweepUnlocked)
                {
                    if (info.SupportsSweep)
                    {
                        var lockTag = UiTokens.MakeRect("LockSweepTag", card, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-242f, 34f), new Vector2(150f, 44f));
                        UiTokens.AddImage(lockTag, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.22f, 0.18f, 0.88f), false);
                        UiTokens.AddText(lockTag, "首通解扫", 26, ArtLib.Hex("B5F0D2"), TextAnchor.MiddleCenter, true, true, false);
                    }

                    string enterLbl = inDungeonNow ? "返回战斗" : (useTicket ? "用令挑战" : (canRun ? "开始挑战" : "次数耗尽"));
                    UiBtnStyle enterStyle = (inDungeonNow || canRun) ? UiBtnStyle.Gold : UiBtnStyle.Stone;
                    UiTokens.MakeComicButton(card, "EnterBtn", new Vector2(1f, 0f), new Vector2(-14f, 16f), new Vector2(216f, 82f),
                        enterLbl, enterStyle, 30, () => ExecuteDungeonEnterFromUi(idx), true);
                }
                else
                {
                    string enterLbl = inDungeonNow ? "返回战斗" : (useTicket ? "用令挑战" : "挑 战");
                    string sweepLbl = useTicket ? "用令扫荡" : "扫 荡";
                    UiBtnStyle enterStyle = (inDungeonNow || canRun) ? UiBtnStyle.Gold : UiBtnStyle.Stone;
                    UiBtnStyle sweepStyle = canRun ? UiBtnStyle.Jade : UiBtnStyle.Stone;

                    UiTokens.MakeComicButton(card, "EnterBtn", new Vector2(1f, 0f), new Vector2(-202f, 16f), new Vector2(178f, 82f),
                        enterLbl, enterStyle, 28, () => ExecuteDungeonEnterFromUi(idx), true);

                    UiTokens.MakeComicButton(card, "SweepBtn", new Vector2(1f, 0f), new Vector2(-14f, 16f), new Vector2(178f, 82f),
                        sweepLbl, sweepStyle, 28, () => ExecuteDungeonSweepFromUi(idx), true);
                }
            }
        }

        void ExecuteDungeonEnterFromUi(int idx)
        {
            if (_session.Battle.Mode != BattleMode.MainCampaign)
            {
                ProceduralSfx.I?.Play("click", 0.6f);
                _dungeonFeedbackMsg = "";
                HideSubModal();
                _router.CloseDrawer();
                return;
            }
            if (_session.TryEnterDungeon(idx, out string failReason))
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

        void ExecuteDungeonSweepFromUi(int idx)
        {
            if (_session.TrySweepDungeon(idx, out string failReason))
            {
                var info = GameSession.GetDungeonDisplayInfo(idx);
                int tier = Math.Max(1, _session.GetDungeonClearedTier(idx));
                _dungeonFeedbackMsg = $"扫荡【{info.Name}·第{tier}{info.TierUnit}】大获全胜，奖励已入囊中！";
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

        /// <summary>《无尽宝藏》同款秘境详情与掉落预览弹窗（点任意秘境卡片直接打开，100% 透明交代玩法、战力评估与分层奖励）。</summary>
        public void OpenDungeonDetailModal(int idx)
        {
            if (_session == null || idx < 0 || idx > 3) return;
            var info = GameSession.GetDungeonDisplayInfo(idx);
            int clearedTier = _session.GetDungeonClearedTier(idx);
            int nextTier = _session.GetDungeonNextTier(idx);
            int recPower = _session.GetDungeonRecommendedPower(idx, nextTier);
            int myPower = _session.Battle.Stats.TotalPower;
            bool inDungeonNow = _session.Battle.Mode != BattleMode.MainCampaign;
            bool canRun = _session.CanEnterOrSweepDungeon(idx, out bool useTicket);
            bool sweepUnlocked = info.SupportsSweep && clearedTier > 0;
            int leftFree = idx == 2 ? -1 : _session.Profile.DailyDungeonLeft[idx];
            int tickets = _session.GetCurrency(CurrencyType.DungeonTicket);
            string tierStr = info.Index == 1 ? $"难度 {nextTier}" : $"第 {nextTier} {info.TierUnit}";
            string clearedStr = clearedTier > 0
                ? (info.Index == 1 ? $"难度 {clearedTier}" : $"第 {clearedTier} {info.TierUnit}")
                : "尚未首通";
            _session.GetDungeonPreviewRewards(idx, nextTier, out string primaryRew, out string secondaryRew);

            ShowSubModal($"{info.Name} · 玩法详情", 940f, 1060f, body =>
            {
                // 1. 顶部秘境实景横幅 + 进度条
                var heroBanner = UiTokens.MakeRect("DetailBanner", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(868f, 204f));
                UiTokens.AddImage(heroBanner, UiTokens.UiSprite($"dg_banner_{idx}"), Color.white, false, Image.Type.Simple);
                var botScrim = UiTokens.MakeRect("BotScrim", heroBanner, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(0f, 54f));
                botScrim.pivot = new Vector2(0.5f, 0f);
                UiTokens.AddImage(botScrim, ArtLib.WhiteRect, new Color(0.06f, 0.04f, 0.03f, 0.80f), false);
                UiTokens.AddText(botScrim, $"当前目标：{tierStr}   |   已通最高：{clearedStr}", 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true, false);

                // 2. 玩法规则与产出说明卡
                var ruleCard = UiTokens.MakeRect("RuleCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -224f), new Vector2(868f, 206f));
                UiTokens.AddImage(ruleCard, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("FFF6DC"), false);
                var ruleHead = UiTokens.MakeRect("RuleHead", ruleCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -14f), new Vector2(-48f, 40f));
                ruleHead.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(ruleHead, $"【核心产出】{info.OutputTag}", 28, ArtLib.Hex("9E4808"), TextAnchor.MiddleLeft, false, true, false);
                var ruleBody = UiTokens.MakeStretch("RuleBody", ruleCard, 24f, 16f, 24f, 56f);
                UiTokens.AddText(ruleBody, info.RuleDetail, 26, UiTokens.TextDark, TextAnchor.UpperLeft, false, true, false).lineSpacing = 1.28f;

                // 3. 推荐战力 vs 我方战力评估条
                var pwrBar = UiTokens.MakeRect("PwrBar", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -444f), new Vector2(868f, 84f));
                UiTokens.AddImage(pwrBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.10f, 0.08f, 0.92f), false);
                var pwrTxtRt = UiTokens.MakeRect("PwrTxt", pwrBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(620f, 64f));
                pwrTxtRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(pwrTxtRt, $"推荐战力：{recPower:N0}   ·   我方战力：{myPower:N0}", 26, ArtLib.Hex("FFF2CC"), TextAnchor.MiddleLeft, true, true, false);
                bool easy = myPower >= recPower;
                bool fair = myPower >= recPower * 0.72f;
                var judgeTag = UiTokens.MakeRect("JudgeTag", pwrBar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(180f, 48f));
                judgeTag.pivot = new Vector2(1f, 0.5f);
                UiTokens.AddImage(judgeTag, UiTokens.UiSprite(easy ? "ui_btn_jade" : (fair ? "ui_btn_gold" : "ui_btn_crimson")), Color.white, false);
                UiTokens.AddText(judgeTag, easy ? "战力充足" : (fair ? "势均力敌" : "颇具挑战"), 26,
                    fair && !easy ? UiTokens.TextDark : Color.white, TextAnchor.MiddleCenter, !(fair && !easy), true, false);

                // 4. 动态分层通关奖励预览卡
                var rewCard = UiTokens.MakeRect("RewCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -542f), new Vector2(868f, 164f));
                UiTokens.AddImage(rewCard, UiTokens.UiSprite("ui_parchment_card"), Color.white, false);
                var rewHead = UiTokens.MakeRect("RewHead", rewCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -12f), new Vector2(-48f, 38f));
                rewHead.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(rewHead, $"{tierStr} 通关必得奖励（层数越高收益越丰厚）", 26, ArtLib.Hex("7A4212"), TextAnchor.MiddleLeft, false, true, false);

                for (int r = 0; r < info.RewardIconKeys.Length; r++)
                {
                    var rBox = UiTokens.MakeRect($"DRew_{r}", rewCard, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f + r * 86f, 22f), new Vector2(74f, 74f));
                    rBox.pivot = new Vector2(0f, 0f);
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", rBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[r == 0 ? 3 : 4], false);
                    UiTokens.AddIcon(rBox, "Ic", UiTokens.UiSprite(info.RewardIconKeys[r]), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(54f, 54f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", rBox), UiTokens.UiSprite("ui_slot_frame"), Color.white, false);
                }
                var rewDescRt = UiTokens.MakeRect("RewDesc", rewCard, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(212f, 20f), new Vector2(-232f, 84f));
                rewDescRt.pivot = new Vector2(0f, 0f);
                UiTokens.AddText(rewDescRt, $"<color=#9E4808>{primaryRew}</color>\n{secondaryRew}", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true, false).lineSpacing = 1.25f;

                // 5. 次数与扫荡规则状态提示条
                var statusRt = UiTokens.MakeRect("StatusLine", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -720f), new Vector2(868f, 52f));
                string entryInfo = leftFree < 0
                    ? "不限挑战次数 · 随时检验战力极限"
                    : $"今日免费剩余 {leftFree} 次  ·  秘境令持有 {tickets} 枚"
                      + (info.SupportsSweep && clearedTier <= 0 ? "  ·  首通后解锁扫荡" : "");
                UiTokens.AddText(statusRt, entryInfo, 26, ArtLib.Hex("5B4938"), TextAnchor.MiddleCenter, false, true, false);

                // 6. 底部大按钮区
                if (info.SupportsSweep)
                {
                    string enterBtnTxt = inDungeonNow ? "返回当前战斗" : (useTicket ? "用秘境令挑战" : $"开始挑战 ({tierStr})");
                    UiTokens.MakeComicButton(body, "DetailEnterBtn", new Vector2(0.5f, 0f), new Vector2(-216f, 22f), new Vector2(412f, 92f),
                        enterBtnTxt, (inDungeonNow || canRun) ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28,
                        () => ExecuteDungeonEnterFromUi(idx), true);

                    string sweepBtnTxt = !sweepUnlocked
                        ? "首通第1层解扫"
                        : (useTicket ? "用秘境令扫荡" : $"一键扫荡 ({clearedStr})");
                    UiTokens.MakeComicButton(body, "DetailSweepBtn", new Vector2(0.5f, 0f), new Vector2(216f, 22f), new Vector2(412f, 92f),
                        sweepBtnTxt, (sweepUnlocked && canRun) ? UiBtnStyle.Jade : UiBtnStyle.Stone, 28,
                        () => ExecuteDungeonSweepFromUi(idx), true);
                }
                else
                {
                    string enterBtnTxt = inDungeonNow ? "返回当前战斗" : $"挑战无尽剑塔 ({tierStr})";
                    UiTokens.MakeComicButton(body, "DetailEnterBtn", new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(520f, 92f),
                        enterBtnTxt, UiBtnStyle.Gold, 30,
                        () => ExecuteDungeonEnterFromUi(idx), true);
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

            // 底部双漫画大钮：单次探索 / 一键探索
            bool canExplore = p.CavernStamina >= 5 && queuedCount < 6;
            UiTokens.MakeComicButton(_fullBody, "Explore1", new Vector2(0.5f, 0f), new Vector2(-228f, 38f), new Vector2(424f, 102f),
                queuedCount >= 6 ? "队列已满" : "探索灵脉 (-5体)",
                canExplore ? UiBtnStyle.Gold : UiBtnStyle.Stone, 32, () =>
                {
                    if (_session.TryExploreCavern(false, out int rar, out int dust))
                    {
                        _cavernNotice = $"★ 探脉有喜！掘得【{GameSession.CrystalNames[rar]}】并获灵尘 +{dust}！";
                        ProceduralSfx.I?.Play("loot", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, canExplore);

            UiTokens.MakeComicButton(_fullBody, "ExploreAll", new Vector2(0.5f, 0f), new Vector2(228f, 38f), new Vector2(424f, 102f),
                queuedCount >= 6 ? "前往打磨 →" : "一 键 探 索",
                queuedCount >= 6 ? UiBtnStyle.Jade : (canExplore ? UiBtnStyle.Jade : UiBtnStyle.Stone), 34, () =>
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
            var hdr = UiTokens.MakeRect("PolHdr", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(990f, 86f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.14f, 0.16f, 0.90f));
            UiTokens.AddText(hdr, $"灵晶打磨 Lv.{p.PolishLevel} · 满 40 自动共鸣",
                28, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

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
                    sel ? ArtLib.Hex("FFE26A") : (sRar > 0 ? UiTokens.RaritySlotColors[Mathf.Clamp(sRar + 1, 1, 6)] : Color.white));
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
                        ProceduralSfx.I?.Play(done ? "levelup" : "click", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Dungeon);
                    }
                }, canPolish || rar <= 0);

            UiTokens.MakeComicButton(deck, "PolishAll", new Vector2(0.5f, 0f), new Vector2(224f, 28f), new Vector2(414f, 100f),
                "一 键 打 磨", canPolish ? UiBtnStyle.Gold : UiBtnStyle.Stone, 34, () =>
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

                var node = UiTokens.MakeRect($"Altar_{a}", stage, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), altarPos[a], new Vector2(262f, 208f));
                UiTokens.AddImage(node, UiTokens.UiSprite("ui_parchment_card"), lit ? ArtLib.Hex("FFF2CC") : new Color(0.84f, 0.85f, 0.86f, 0.94f));
                if (lit)
                {
                    UiTokens.AddIcon(node, "Cr", UiTokens.UiSprite($"ic_crystal_{Mathf.Clamp(tier, 1, 5)}"), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(88f, 88f));
                }
                else
                {
                    UiTokens.AddIcon(node, "Empty", UiTokens.UiSprite("ui_skill_socket"), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(78f, 78f));
                }
                UiTokens.AddText(UiTokens.MakeRect("Nm", node, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 48f), new Vector2(246f, 40f)),
                    GameSession.CavernAltarNames[a], 28, ArtLib.Hex("231B14"), TextAnchor.MiddleCenter, false, true);
                UiTokens.AddText(UiTokens.MakeRect("Val", node, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(246f, 36f)),
                    lit ? $"灵力 {pwr}" : "待共鸣", 26, lit ? ArtLib.Hex("145E2A") : ArtLib.Hex("38312A"), TextAnchor.MiddleCenter, false, true);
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
