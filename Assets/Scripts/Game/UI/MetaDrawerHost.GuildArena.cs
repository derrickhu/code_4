using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 补齐《无尽宝藏》核心社交互动与推关体验系统（全 IAA 无版号合规 × 东方水墨商业顶级质感）：
    /// 1. 关卡首领挑战预览弹窗（BossPreview — 100% 复刻血月妖山首领卡 + 推荐战力 + 奖励预览 + 挑战钮 + 每日战利品上限解锁预告）；
    /// 2. 仙盟（Guild — 4 页签：仙盟大殿捐献 / 仙盟科技永久加成 / 讨伐魔尊 / 仙盟宝阁）；
    /// 3. 演武场（Arena — 2 页签：演武段位排行挑敌 / 荣誉宝阁）；
    /// 4. 主界面 12 槽位已穿装备详情与一键强化弹窗 + 左下江湖传音战报弹窗。
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        static readonly string[] BossZoneTitles = { "墨韵竹林", "银杏孤峰", "伏妖古刹", "赤焰妖窟" };

        // ==================== 1. 关卡首领挑战预览弹窗（对标 frame_023.jpg） ====================

        void BuildBossPreviewModal()
        {
            int st = Math.Max(1, _session.Battle.StageIndex);
            string zone = BossZoneTitles[(st - 1) % BossZoneTitles.Length];
            _session.GetStageBossPreview(out string bossName, out int recPower, out int rewSoul, out int rewJade);
            int myPower = _session.Battle.Stats.TotalPower;

            _modalCard.sizeDelta = new Vector2(876f, 1130f);
            _txtModalTitle.text = $"[{zone}] 第 {st} 关";

            // 1. 血月妖山 Boss 展示舞台（带边框阴影 + 顶部名牌 + 巨幅首领立绘 + 底部推荐战力！）
            var stageFrame = UiTokens.MakeRect("BossStage", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(794f, 434f));
            UiTokens.AddImage(stageFrame, UiTokens.UiSprite("ui_slot_frame"), Color.white);
            var stageBg = UiTokens.MakeStretch("Bg", stageFrame, 6f, 6f, 6f, 6f);
            UiTokens.AddImage(stageBg, UiTokens.UiSprite("ui_boss_preview_bg"), Color.white, false, Image.Type.Simple);

            // 首领名牌
            var nameTag = UiTokens.MakeRect("BossName", stageFrame, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(360f, 48f));
            UiTokens.AddImage(nameTag, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.05f, 0.06f, 0.88f));
            UiTokens.AddText(nameTag, bossName, 24, ArtLib.Hex("FFE6B0"), TextAnchor.MiddleCenter, true, true);

            // 血月微红氛围光 + 首领立绘
            var glow = UiTokens.MakeRect("Glow", stageFrame, new Vector2(0.5f, 0.46f), new Vector2(0.5f, 0.46f), Vector2.zero, new Vector2(310f, 310f));
            UiTokens.AddImage(glow, ArtLib.CircleSoft, new Color(0.95f, 0.22f, 0.18f, 0.34f), false, Image.Type.Simple);

            var bossSp = ArtLib.Load("Enemies/boss_treant");
            UiTokens.AddIcon(stageFrame, "BossArt", bossSp ?? ArtLib.CircleSoft, new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(276f, 276f));

            // 底部推荐战力（配手绘双剑图标 + 高可读鎏金/翠绿数值！）
            var pwrBar = UiTokens.MakeRect("RecPwr", stageFrame, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(520f, 50f));
            UiTokens.AddImage(pwrBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.05f, 0.05f, 0.86f));
            UiTokens.AddIcon(pwrBar, "SwdIc", UiTokens.UiSprite("ic_power_swords"), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(40f, 40f));
            bool ready = myPower >= recPower;
            UiTokens.AddText(UiTokens.MakeStretch("PwrTxt", pwrBar, 54f, 0f, 14f, 0f), $"推荐战力：{recPower:N0}   (我方 {myPower:N0})", 22,
                ready ? ArtLib.Hex("8AFFA6") : ArtLib.Hex("FFC25A"), TextAnchor.MiddleCenter, true, true, true);

            // 2. 关卡奖励区域
            AddSectionHeader(_modalBody, -456f, "关卡首通奖励");
            var rewTray = UiTokens.MakeRect("RewTray", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -504f), new Vector2(780f, 152f));
            UiTokens.AddImage(rewTray, UiTokens.UiSprite("ui_parchment_card"), new Color(0.90f, 0.85f, 0.74f, 0.94f));

            AddPreviewRewardBox(rewTray, -90f, "ic_soul", $"魂晶 ×{rewSoul}", 4);
            AddPreviewRewardBox(rewTray, 90f, "ic_jade", $"灵玉 ×{rewJade}", 5);

            // 3. 居中醒目金钮「挑 战」
            bool inBoss = _session.Battle.Phase == BattlePhase.BossFight || _session.Battle.Phase == BattlePhase.BossIntro;
            UiTokens.MakeComicButton(_modalBody, "FightBossBtn", new Vector2(0.5f, 1f), new Vector2(0f, -674f), new Vector2(400f, 88f),
                inBoss ? "正在激战首领中" : "挑  战  首  领", inBoss ? UiBtnStyle.Stone : UiBtnStyle.Gold, 28, () =>
                {
                    ProceduralSfx.I?.Play("slash", 0.85f);
                    _router.CloseDrawer();
                    _session.Battle.TriggerBossFight();
                    _onChanged?.Invoke();
                }, !inBoss);

            // 4. 下方子卡：通关提高每日掉落战利品上限（4 里程碑格，精准对标 frame_023.jpg 底部！）
            var subTray = UiTokens.MakeRect("MilestoneTray", _modalBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(790f, 224f));
            UiTokens.AddImage(subTray, UiTokens.UiSprite("ui_parchment_card"), new Color(0.92f, 0.87f, 0.77f, 0.96f));
            UiTokens.AddText(UiTokens.MakeRect("Hdr", subTray, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(740f, 34f)),
                "✦ 通关可永久提高挂机掉落与战利品上限 ✦", 20, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            int[] mileStages = { 2, 3, 5, 8 };
            string[] mileIcons = { "ic_soul", "ic_scroll", "ic_crystal_3", "ic_jade" };
            int highest = Math.Max(_session.Profile.HighestStageCleared, st - 1);
            for (int m = 0; m < 4; m++)
            {
                bool unlocked = highest >= mileStages[m];
                float x = -270f + m * 180f;
                var box = UiTokens.MakeRect($"Mile_{m}", subTray, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, -6f), new Vector2(104f, 104f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite("ui_slot_equipped"),
                    unlocked ? UiTokens.RaritySlotColors[m + 2] : new Color(0.45f, 0.42f, 0.38f, 0.90f));
                UiTokens.AddIcon(box, "Ic", UiTokens.UiSprite(mileIcons[m]), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f),
                    unlocked ? Color.white : new Color(0.55f, 0.55f, 0.58f, 0.82f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                UiTokens.AddText(UiTokens.MakeRect("Lbl", subTray, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 12f), new Vector2(164f, 28f)),
                    unlocked ? $"第{mileStages[m]}关 已解锁" : $"通关第 {mileStages[m]} 关",
                    17, unlocked ? ArtLib.Hex("1D8238") : ArtLib.Hex("A8421C"), TextAnchor.MiddleCenter, false, true);
            }
        }

        static void AddPreviewRewardBox(RectTransform parent, float x, string iconKey, string label, int rarityIdx)
        {
            var box = UiTokens.MakeRect("Rew_" + iconKey, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 10f), new Vector2(102f, 102f));
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rarityIdx]);
            UiTokens.AddIcon(box, "Ic", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 76f));
            UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);

            UiTokens.AddText(UiTokens.MakeRect("Txt", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 6f), new Vector2(168f, 30f)),
                label, 19, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
        }

        // ==================== 2. 仙盟（公会 Guild）4 页签商业殿堂 ====================

        void BuildGuildHall()
        {
            var p = _session.Profile;
            int gold = _session.GetCurrency(CurrencyType.Gold);
            int jade = _session.GetCurrency(CurrencyType.Jade);
            string[] tabs = { "仙盟大殿", "仙盟科技", "讨伐魔尊", "仙盟宝阁" };

            SetFullHeader($"仙盟 · {tabs[_guildTab]}", "nav_guild",
                $"盟贡 {p.GuildContrib}  |  铜钱 {gold}  |  灵玉 {jade}", "ui_guild_bg", true);

            BuildBottomHexTabs(tabs, _guildTab, idx =>
            {
                _guildTab = idx;
                RebuildContent(DrawerKind.Guild);
            });

            switch (_guildTab)
            {
                case 0: BuildGuildMainTab(); break;
                case 1: BuildGuildTechTab(); break;
                case 2: BuildGuildBossTab(); break;
                default: BuildGuildShopTab(); break;
            }
        }

        void BuildGuildMainTab()
        {
            var p = _session.Profile;
            int expNeed = _session.GetGuildExpNeed();

            // 顶部古木仙盟信息总牌
            var hdr = UiTokens.MakeRect("GuildHdr", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(990f, 198f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);
            UiTokens.AddIcon(hdr, "Crest", UiTokens.UiSprite("nav_guild"), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(128f, 128f));

            var infoRt = UiTokens.MakeRect("Info", hdr, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(182f, 22f), new Vector2(-210f, 118f));
            infoRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(infoRt,
                $"【{p.GuildName}】  Lv.{p.GuildLevel}    ·    活跃盟众 28/30\n我的仙盟贡献：{p.GuildContrib}    ·    今日剩余捐献：{p.DailyGuildDonateLeft}/3 次",
                22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.30f;

            // 仙盟经验条
            var bar = UiTokens.MakeRect("GuildExp", hdr, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(182f, 24f), new Vector2(-216f, 34f));
            bar.pivot = new Vector2(0f, 0f);
            UiTokens.AddImage(bar, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var barIn = UiTokens.MakeStretch("In", bar, 4f, 4f, 4f, 4f);
            UiTokens.AddImage(barIn, ArtLib.WhiteRect, ArtLib.Hex("4D4035"));
            var fill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", barIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("E8A228"), false, Image.Type.Filled);
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = Mathf.Clamp01((float)p.GuildExp / Math.Max(1, expNeed));
            UiTokens.AddText(bar, $"仙盟威望 {p.GuildExp} / {expNeed}", 19, Color.white, TextAnchor.MiddleCenter, true, true, true);

            // 中段：仙盟公告 & 实时动态提示条
            var notice = UiTokens.MakeRect("Notice", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(972f, 92f));
            UiTokens.AddImage(notice, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.08f, 0.06f, 0.88f));
            UiTokens.AddText(notice, string.IsNullOrEmpty(_guildNotice)
                ? "✦ 仙盟公告：每日捐献领盟贡，研习【仙盟科技】全属性永久涨战，齐心讨伐魔尊分海量魂晶！"
                : $"✦ {_guildNotice}", 20, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            // 下段：3 张祈福/捐献羊皮纸大卡
            string[] titles = { "免费香火祈福", "铜钱供奉大典", "灵玉太古献礼" };
            string[] subs = { "消耗：每日免费   ·   获 盟贡 +60 / 威望 +45", "消耗：200 铜钱   ·   获 盟贡 +100 / 威望 +80", "消耗：50 灵玉   ·   获 盟贡 +220 / 威望 +180" };
            string[] icKeys = { "ic_soul", "ic_gold", "ic_jade" };
            UiBtnStyle[] styles = { UiBtnStyle.Jade, UiBtnStyle.Gold, UiBtnStyle.Crimson };

            for (int m = 0; m < 3; m++)
            {
                int mode = m;
                bool can = p.DailyGuildDonateLeft > 0
                        && (mode == 0 || (mode == 1 && _session.GetCurrency(CurrencyType.Gold) >= 200) || (mode == 2 && _session.GetCurrency(CurrencyType.Jade) >= 50));

                var card = UiTokens.MakeRect($"Donate_{m}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -342f - m * 176f), new Vector2(976f, 158f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(104f, 104f));
                icBox.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[m + 2]);
                UiTokens.AddIcon(icBox, "Art", UiTokens.UiSprite(icKeys[m]), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76f, 76f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                var tRt = UiTokens.MakeRect("Txt", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(150f, 0f), new Vector2(-396f, 120f));
                tRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(tRt, $"{titles[m]}\n<size=19><color=#5B4938>{subs[m]}</color></size>", 24, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                UiTokens.MakeComicButton(card, "DoDonate", new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(214f, 78f),
                    p.DailyGuildDonateLeft <= 0 ? "今日已满" : "立即捐献", can ? styles[m] : UiBtnStyle.Stone, 22, () =>
                    {
                        if (_session.TryGuildDonate(mode, out int gain))
                        {
                            _guildNotice = $"{titles[mode]}大吉！仙盟贡献 +{gain}！";
                            ProceduralSfx.I?.Play("levelup", 0.78f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Guild);
                        }
                    }, can);
            }
        }

        void BuildGuildTechTab()
        {
            var p = _session.Profile;
            var hdr = UiTokens.MakeRect("TechHdr", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(972f, 74f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.08f, 0.06f, 0.88f));
            UiTokens.AddText(hdr, $"✦ 仙盟秘法科技（永久加成全属性 · 当前可用盟贡：{p.GuildContrib}）", 21, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            string[] techIcons = { "talent_ic_0", "talent_ic_4", "talent_ic_2", "talent_ic_11" };
            for (int i = 0; i < 4; i++)
            {
                int idx = i;
                int lv = p.GuildTechLevels[i];
                int cost = _session.GetGuildTechCost(i);
                bool can = lv < 20 && p.GuildContrib >= cost;

                var card = UiTokens.MakeRect($"Tech_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f - i * 214f), new Vector2(976f, 194f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(120f, 120f));
                icBox.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[i + 2]);
                UiTokens.AddIcon(icBox, "Art", UiTokens.UiSprite(techIcons[i]), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(94f, 94f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                string curBonus = i == 0 ? $"当前总加成：攻击 +{lv * 4}%"
                                : i == 1 ? $"当前总加成：气血 +{lv * 4}%"
                                : i == 2 ? $"当前总加成：暴击 +{lv * 1.2f:0.#}%"
                                         : $"当前总加成：炼炉高品运 +{lv * 3}%";

                var tRt = UiTokens.MakeRect("Txt", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(168f, 0f), new Vector2(-426f, 146f));
                tRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(tRt,
                    $"{GameSession.GuildTechNames[i]}   Lv.{lv}/20\n{GameSession.GuildTechDescs[i]}\n<color=#1D8238>{curBonus}</color>",
                    22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.24f;

                UiTokens.MakeComicButton(card, "UpTech", new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(236f, 82f),
                    lv >= 20 ? "已 满 级" : $"研习 ({cost}盟贡)", can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 21, () =>
                    {
                        if (_session.TryUpgradeGuildTech(idx))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Guild);
                        }
                    }, can);
            }
        }

        void BuildGuildBossTab()
        {
            var p = _session.Profile;
            bool canFight = p.DailyGuildBossLeft > 0;

            var stage = UiTokens.MakeRect("GuildBossStage", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(980f, 520f));
            UiTokens.AddImage(stage, UiTokens.UiSprite("ui_slot_frame"), Color.white);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", stage, 6f, 6f, 6f, 6f), UiTokens.UiSprite("ui_boss_preview_bg"), Color.white, false, Image.Type.Simple);

            var title = UiTokens.MakeRect("T", stage, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(520f, 54f));
            UiTokens.AddImage(title, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.04f, 0.05f, 0.88f));
            UiTokens.AddText(title, $"仙盟镇压魔尊 · 赤焰魔皇 (Lv.{p.GuildLevel * 10})", 24, ArtLib.Hex("FFD888"), TextAnchor.MiddleCenter, true, true);

            UiTokens.AddIcon(stage, "Art", ArtLib.Load("Enemies/boss_treant") ?? ArtLib.CircleSoft, new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(310f, 310f));

            var sub = UiTokens.MakeRect("Sub", stage, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(680f, 48f));
            UiTokens.AddImage(sub, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.04f, 0.05f, 0.86f));
            UiTokens.AddText(sub, $"今日可讨伐次数：{p.DailyGuildBossLeft}/2   ·   战力越高伤害分红越丰厚", 21,
                canFight ? ArtLib.Hex("8AFFA6") : ArtLib.Hex("FF968A"), TextAnchor.MiddleCenter, true, true);

            var card = UiTokens.MakeRect("RewCard", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -554f), new Vector2(972f, 340f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);
            UiTokens.AddText(UiTokens.MakeRect("H", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(880f, 40f)),
                $"✦ 每次讨伐必得：魂晶 ×{12 + p.GuildLevel * 3}  +  仙盟贡献 ×{90 + p.GuildLevel * 20}  +  红晶 ×{140 + p.GuildLevel * 30}",
                22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            if (!string.IsNullOrEmpty(_guildNotice))
            {
                UiTokens.AddText(UiTokens.MakeRect("N", card, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(880f, 52f)),
                    _guildNotice, 21, ArtLib.Hex("B8321A"), TextAnchor.MiddleCenter, false, true);
            }

            UiTokens.MakeComicButton(card, "FightGuildBoss", new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(460f, 96f),
                canFight ? "讨 伐 仙 盟 魔 尊" : "今日讨伐次数已尽", canFight ? UiBtnStyle.Crimson : UiBtnStyle.Stone, 27, () =>
                {
                    if (_session.TryChallengeGuildBoss(out int dmg, out int cg, out int sg))
                    {
                        _guildNotice = $"斩魔大胜！造成 {dmg:N0} 点伤害，获 魂晶+{sg}、盟贡+{cg}！";
                        ProceduralSfx.I?.Play("levelup", 0.90f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Guild);
                    }
                }, canFight);
        }

        void BuildGuildShopTab()
        {
            var p = _session.Profile;
            var hdr = UiTokens.MakeRect("ShopHdr", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(972f, 74f));
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.08f, 0.06f, 0.88f));
            UiTokens.AddText(hdr, $"✦ 仙盟宝阁（每日刷新 · 当前仙盟贡献：{p.GuildContrib}）", 22, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            for (int i = 0; i < GameSession.GuildShopOffers.Length; i++)
            {
                int idx = i;
                var of = GameSession.GuildShopOffers[i];
                int bought = p.DailyGuildShopBought[i];
                bool soldOut = bought >= of.Limit;
                bool can = !soldOut && p.GuildContrib >= of.Cost;

                int col = i % 2;
                int row = i / 2;
                var card = UiTokens.MakeRect($"GShop_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(col == 0 ? -246f : 246f, -116f - row * 344f), new Vector2(468f, 322f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(118f, 118f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[i + 2]);
                UiTokens.AddIcon(icBox, "Art", UiTokens.UiSprite(UiTokens.CurrencyIconKey(of.Cur)), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(420f, 58f)),
                    $"{of.Name}\n<size=18><color=#6D5B47>今日限购：{bought}/{of.Limit}</color></size>", 23, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                UiTokens.MakeComicButton(card, "Buy", new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(316f, 76f),
                    soldOut ? "今日已兑罄" : $"{of.Cost} 盟贡兑换", can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 22, () =>
                    {
                        if (_session.TryBuyGuildShopOffer(idx))
                        {
                            ProceduralSfx.I?.Play("loot", 0.80f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Guild);
                        }
                    }, can);
            }
        }

        // ==================== 3. 演武场（竞技场 Arena）段位排行与荣誉商店 ====================

        void BuildArenaHall()
        {
            var p = _session.Profile;
            string tier = _session.GetArenaTierName();
            string[] tabs = { "演武排行", "荣誉宝阁" };

            SetFullHeader($"演武场 · {tier}", "badge_arena",
                $"排名 第{p.ArenaRank}名  |  荣誉 {p.ArenaHonor}  |  挑战次数 {p.DailyDungeonLeft[3]}", "ui_talent_bg", true);

            BuildBottomHexTabs(tabs, _arenaTab, idx =>
            {
                _arenaTab = idx;
                RebuildContent(DrawerKind.Arena);
            });

            // 顶部个人段位与排名战牌
            var topCard = UiTokens.MakeRect("ArenaTop", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(986f, 192f));
            UiTokens.AddImage(topCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);
            UiTokens.AddIcon(topCard, "Crest", UiTokens.UiSprite("badge_arena"), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(130f, 130f));

            var tInfo = UiTokens.MakeRect("Info", topCard, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(186f, 0f), new Vector2(-210f, 148f));
            tInfo.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(tInfo,
                $"当前段位：【{tier}】   ·   江湖排名：第 {p.ArenaRank} 名\n演武积分：{p.ArenaScore}   ·   我的战力：{_session.Battle.Stats.TotalPower:N0}\n演武荣誉：{p.ArenaHonor}   ·   今日剩余切磋：{p.DailyDungeonLeft[3]} 次",
                21, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.28f;

            if (_arenaTab == 0) BuildArenaRivalsTab();
            else BuildArenaShopTab();
        }

        void BuildArenaRivalsTab()
        {
            var rivals = _session.GetArenaRivals();
            int myPwr = _session.Battle.Stats.TotalPower;
            int left = _session.Profile.DailyDungeonLeft[3];

            if (!string.IsNullOrEmpty(_arenaNotice))
            {
                var nBar = UiTokens.MakeRect("ANotice", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -218f), new Vector2(972f, 66f));
                UiTokens.AddImage(nBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.06f, 0.90f));
                UiTokens.AddText(nBar, $"✦ {_arenaNotice}", 21, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
            }

            string[] rivalIcons = { "spirit_0", "spirit_4", "spirit_7" };
            int[] rivalRarities = { 2, 4, 5 };
            float startY = string.IsNullOrEmpty(_arenaNotice) ? -230f : -302f;

            for (int i = 0; i < rivals.Length; i++)
            {
                int idx = i;
                var r = rivals[i];
                bool stronger = myPwr >= r.Power;

                var card = UiTokens.MakeRect($"Rival_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, startY - i * 224f), new Vector2(980f, 204f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

                var av = UiTokens.MakeRect("Av", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(126f, 126f));
                av.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", av), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rivalRarities[i]]);
                UiTokens.AddIcon(av, "Art", UiTokens.UiSprite(rivalIcons[i]), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(104f, 104f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", av), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                string pwrHex = stronger ? "#1D8238" : "#C44A18";
                var infoRt = UiTokens.MakeRect("Inf", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(174f, 0f), new Vector2(-410f, 158f));
                infoRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(infoRt,
                    $"{r.Name}（{r.Title}）  ·  第 {r.Rank} 名\n对手战力：<color={pwrHex}>{r.Power:N0}</color>\n胜场奖励：荣誉 +{r.RewardHonor} · 积分 +{r.RewardScore} · 魂晶 +5 · 灵玉 +25",
                    20, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.26f;

                UiTokens.MakeComicButton(card, "ChallengeBtn", new Vector2(1f, 0.5f), new Vector2(-24f, 0f), new Vector2(216f, 84f),
                    left > 0 ? "切 磋 挑 战" : "次数已尽", left > 0 ? (stronger ? UiBtnStyle.Gold : UiBtnStyle.Crimson) : UiBtnStyle.Stone, 22, () =>
                    {
                        if (_session.TryChallengeArenaRival(idx, out bool win, out int sc, out int hon))
                        {
                            _arenaNotice = win
                                ? $"演武大捷！击败【{r.Name}】，积分+{sc}、荣誉+{hon}、魂晶+5、灵玉+25！"
                                : $"惜败【{r.Name}】，获励志演武荣誉 +{hon}！强化武学后再来一战！";
                            ProceduralSfx.I?.Play(win ? "levelup" : "click", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Arena);
                        }
                    }, left > 0);
            }
        }

        void BuildArenaShopTab()
        {
            var p = _session.Profile;
            for (int i = 0; i < GameSession.ArenaShopOffers.Length; i++)
            {
                int idx = i;
                var of = GameSession.ArenaShopOffers[i];
                int bought = p.DailyArenaShopBought[i];
                bool soldOut = bought >= of.Limit;
                bool can = !soldOut && p.ArenaHonor >= of.HonorCost;

                int col = i % 2;
                int row = i / 2;
                var card = UiTokens.MakeRect($"AShop_{i}", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(col == 0 ? -246f : 246f, -228f - row * 346f), new Vector2(468f, 324f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(118f, 118f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[i + 2]);
                UiTokens.AddIcon(icBox, "Art", UiTokens.UiSprite(UiTokens.CurrencyIconKey(of.Cur)), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                UiTokens.AddText(UiTokens.MakeRect("Nm", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -166f), new Vector2(420f, 58f)),
                    $"{of.Name}\n<size=18><color=#6D5B47>今日限购：{bought}/{of.Limit}</color></size>", 23, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                UiTokens.MakeComicButton(card, "Buy", new Vector2(0.5f, 0f), new Vector2(0f, 28f), new Vector2(316f, 76f),
                    soldOut ? "今日已兑罄" : $"{of.HonorCost} 荣誉兑换", can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 22, () =>
                    {
                        if (_session.TryBuyArenaShopOffer(idx))
                        {
                            ProceduralSfx.I?.Play("loot", 0.80f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Arena);
                        }
                    }, can);
            }
        }

        // ==================== 4. 主界面 12 槽已穿装备详情 · 词缀洗炼 & 快捷强化弹窗 ====================

        int _reforgeLockMask = 0;
        EquipSlot _lastInspectedSlot = EquipSlot.Weapon;
        string _reforgeNotice = "";

        public void OpenEquippedSlotInspect(EquipSlot slot)
        {
            int idx = (int)slot;
            var it = _session.Battle.Equipped[idx];
            if (it == null) return;
            if (_lastInspectedSlot != slot)
            {
                _lastInspectedSlot = slot;
                _reforgeLockMask = 0;
                _reforgeNotice = "";
            }

            int rIdx = Mathf.Clamp((int)it.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
            int enhLv = _session.Profile.SlotEnhanceLevels[idx];
            int gCost = MetaConfig.GetSlotEnhanceGoldCost(enhLv);
            int sCost = MetaConfig.GetSlotEnhanceStoneCost(enhLv);
            bool canEnh = _session.GetCurrency(CurrencyType.Gold) >= gCost && _session.GetCurrency(CurrencyType.EnhanceStone) >= sCost;

            _session.GetActiveSetCounts(out int canglan, out int chiyan, out int xuanjia);
            string setLine = "";
            if (it.SetId == EquipSetId.CanglanWind)
                setLine = $"套装【沧澜疾风】({canglan}/6)：2件攻速+12% · 4件攻击+16% · 6件技伤+35%";
            else if (it.SetId == EquipSetId.ChiyanBurst)
                setLine = $"套装【赤炎破军】({chiyan}/6)：2件暴击+7% · 4件暴伤+40% · 6件妖王伤+40%";
            else if (it.SetId == EquipSetId.XuanjiaGuard)
                setLine = $"套装【玄甲镇岳】({xuanjia}/6)：2件气血+18% · 4件吸血+6% · 6件防+28%/血+22%";

            ShowSubModal($"神兵锻造 · {SimBalance.SlotNames[idx]}", 860f, 1020f, body =>
            {
                // 顶部装备基础名片
                var card = UiTokens.MakeRect("EqInfo", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(780f, 250f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                var icBox = UiTokens.MakeRect("Ic", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -24f), new Vector2(138f, 138f));
                icBox.pivot = new Vector2(0f, 1f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", icBox), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rIdx]);
                var sp = ArtLib.Load(it.ArtKey);
                if (sp != null) UiTokens.AddIcon(icBox, "Art", sp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 110f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", icBox), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                var hdrRt = UiTokens.MakeRect("Hdr", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(186f, -24f), new Vector2(-206f, 138f));
                hdrRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(hdrRt,
                    $"{it.Name}  +{enhLv}\n[{SimBalance.RarityNames[rIdx]}]  ·  Lv.{it.Level}  ·  装备战力 {it.Power:N0}\n基础属性：攻 +{it.Attack}   防 +{it.Defense}   血 +{it.MaxHp}",
                    22, UiTokens.RarityTextOnPaper[rIdx], TextAnchor.MiddleLeft, false, true).lineSpacing = 1.24f;

                var setBanner = UiTokens.MakeRect("SetLine", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(732f, 52f));
                UiTokens.AddImage(setBanner, UiTokens.UiSprite("ui_parchment_card"), new Color(0.90f, 0.84f, 0.72f, 0.94f));
                UiTokens.AddText(UiTokens.MakeStretch("T", setBanner, 16f, 4f, 16f, 4f),
                    string.IsNullOrEmpty(setLine) ? "当前品阶未附带套装羁绊（史诗紫装及以上自带 2/4/6 件套装！）" : $"✦ {setLine}",
                    17, string.IsNullOrEmpty(setLine) ? UiTokens.TextSub : ArtLib.Hex("8A2E14"), TextAnchor.MiddleLeft, false, true);

                // 中段：词缀洗炼工作台（对标《无尽宝藏》词缀洗炼 · 专属神装！）
                var rfPanel = UiTokens.MakeRect("ReforgePanel", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -278f), new Vector2(780f, 496f));
                UiTokens.AddImage(rfPanel, UiTokens.UiSprite("ui_parchment_card"), new Color(0.95f, 0.91f, 0.82f, 0.95f));
                UiTokens.AddText(UiTokens.MakeRect("RfHdr", rfPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(740f, 36f)),
                    $"✦ 词缀洗炼 · 锁极品追毕业（今日免费：{_session.Profile.DailyFreeReforgeLeft}/2 · 累计洗炼 {_session.Profile.TotalReforges}次）",
                    19, ArtLib.Hex("4B331E"), TextAnchor.MiddleCenter, false, true);

                int affixCnt = it.Affixes != null ? it.Affixes.Count : 0;
                if (affixCnt == 0)
                {
                    string hint = it.Rarity >= Rarity.Uncommon
                        ? "当前精良装备可消耗红晶灵尘直接洗炼开启 1 条极品附加词缀！"
                        : "普通白装无法洗炼，请穿戴精良/稀有/史诗及以上神兵开启词缀洗炼。";
                    UiTokens.AddText(UiTokens.MakeRect("EmptyAf", rfPanel, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(680f, 120f)),
                        hint, 21, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                }
                else
                {
                    for (int k = 0; k < affixCnt && k < 4; k++)
                    {
                        int afIdx = k;
                        var af = it.Affixes[k];
                        bool locked = (_reforgeLockMask & (1 << afIdx)) != 0;
                        string afName = af.Type switch
                        {
                            AffixType.CritRate => "暴击几率",
                            AffixType.CritDamage => "暴击伤害",
                            AffixType.Lifesteal => "攻击吸血",
                            AffixType.AttackSpeed => "攻击速度",
                            AffixType.SkillDamage => "技能增伤",
                            _ => "首领增伤"
                        };

                        var row = UiTokens.MakeRect($"AfRow_{k}", rfPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f - k * 66f), new Vector2(726f, 56f));
                        UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), locked ? ArtLib.Hex("F7E5B8") : Color.white);
                        var afTxtRt = UiTokens.MakeRect("Txt", row, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 0f), new Vector2(-190f, 44f));
                        afTxtRt.pivot = new Vector2(0f, 0.5f);
                        UiTokens.AddText(afTxtRt, $"词缀 {k + 1}：{afName}  +{(af.Value * 100f):0.#}%", 21,
                            locked ? ArtLib.Hex("A84214") : ArtLib.Hex("5A2D91"), TextAnchor.MiddleLeft, false, true);

                        UiTokens.MakeComicButton(row, "LockBtn", new Vector2(1f, 0.5f), new Vector2(-16f, 0f), new Vector2(142f, 44f),
                            locked ? "已锁定" : "锁词条", locked ? UiBtnStyle.Gold : UiBtnStyle.Stone, 18, () =>
                            {
                                ProceduralSfx.I?.Play("click", 0.45f);
                                _reforgeLockMask ^= (1 << afIdx);
                                OpenEquippedSlotInspect(slot);
                            });
                    }
                }

                if (!string.IsNullOrEmpty(_reforgeNotice))
                {
                    UiTokens.AddText(UiTokens.MakeRect("RfMsg", rfPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(720f, 34f)),
                        $"✦ {_reforgeNotice}", 19, ArtLib.Hex("1D8238"), TextAnchor.MiddleCenter, false, true);
                }

                bool canReforgeRarity = it.Rarity >= Rarity.Uncommon;
                int dustCost = _session.GetReforgeDustCost(it, _reforgeLockMask);
                int jadeLock = _session.GetReforgeJadeLockCost(_reforgeLockMask);
                bool canDust = canReforgeRarity && _session.GetCurrency(CurrencyType.ArcaneDust) >= dustCost && _session.GetCurrency(CurrencyType.Jade) >= jadeLock;
                string dustLbl = jadeLock > 0 ? $"洗炼 ({dustCost}尘+{jadeLock}玉)" : $"红晶洗炼 ({dustCost}灵尘)";

                UiTokens.MakeComicButton(rfPanel, "DustReforgeBtn", new Vector2(0.5f, 0f), new Vector2(-180f, 22f), new Vector2(334f, 74f),
                    dustLbl, canDust ? UiBtnStyle.Gold : UiBtnStyle.Stone, 20, () =>
                    {
                        if (_session.TryReforgeEquipAffixes(slot, _reforgeLockMask, false, out string msg))
                        {
                            _reforgeNotice = msg;
                            ProceduralSfx.I?.Play("upgrade", 0.80f);
                            _onChanged?.Invoke();
                            OpenEquippedSlotInspect(slot);
                        }
                        else
                        {
                            _reforgeNotice = msg;
                            OpenEquippedSlotInspect(slot);
                        }
                    }, canReforgeRarity);

                int freeLeft = _session.Profile.DailyFreeReforgeLeft;
                string freeLbl = freeLeft > 0 ? $"免费洗炼 (余{freeLeft})" : "▶ 观影洗炼";
                UiTokens.MakeComicButton(rfPanel, "FreeReforgeBtn", new Vector2(0.5f, 0f), new Vector2(180f, 22f), new Vector2(334f, 74f),
                    freeLbl, canReforgeRarity ? UiBtnStyle.Jade : UiBtnStyle.Stone, 20, () =>
                    {
                        if (!canReforgeRarity) return;
                        if (freeLeft > 0)
                        {
                            _session.TryReforgeEquipAffixes(slot, _reforgeLockMask, true, out string msg);
                            _reforgeNotice = msg;
                            ProceduralSfx.I?.Play("upgrade", 0.80f);
                            _onChanged?.Invoke();
                            OpenEquippedSlotInspect(slot);
                        }
                        else
                        {
                            RewardGate.RequestReward("equip_reforge", () =>
                            {
                                _session.TryReforgeEquipAffixes(slot, _reforgeLockMask, true, out string msg);
                                _reforgeNotice = msg;
                                ProceduralSfx.I?.Play("upgrade", 0.82f);
                                _onChanged?.Invoke();
                                OpenEquippedSlotInspect(slot);
                            });
                        }
                    }, canReforgeRarity);

                // 底部快捷槽位强化 + 全身强化跳转
                string costStr = sCost > 0 ? $"{gCost}铜+{sCost}铁" : $"{gCost}铜钱";
                UiTokens.MakeComicButton(body, "QuickEnh", new Vector2(0.5f, 0f), new Vector2(-186f, 22f), new Vector2(354f, 82f),
                    $"强化槽位 ({costStr})", canEnh ? UiBtnStyle.Gold : UiBtnStyle.Stone, 22, () =>
                    {
                        if (_session.TryEnhanceSlot(slot))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.75f);
                            _onChanged?.Invoke();
                            OpenEquippedSlotInspect(slot);
                        }
                    }, canEnh);

                UiTokens.MakeComicButton(body, "AllEnh", new Vector2(0.5f, 0f), new Vector2(186f, 22f), new Vector2(354f, 82f),
                    "前往武学全身强化", UiBtnStyle.Crimson, 22, () =>
                    {
                        HideSubModal();
                        _martialTab = 4;
                        _router.OpenDrawer(DrawerKind.Martial);
                    });
            });
        }

        // ==================== 5. 江湖传音 · 战报秘录弹窗 ====================

        public void OpenChronicleLogModal()
        {
            ShowSubModal("江湖传音 · 战报秘录", 840f, 820f, body =>
            {
                var logs = _session.RecentLogs;
                if (logs == null || logs.Count == 0)
                {
                    UiTokens.AddText(body, "江湖风平浪静，暂未有新的传音战报。", 23, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                    return;
                }

                int maxShow = Math.Min(8, logs.Count);
                for (int i = 0; i < maxShow; i++)
                {
                    string line = logs[logs.Count - 1 - i];
                    var row = UiTokens.MakeRect($"Log_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f - i * 82f), new Vector2(760f, 70f));
                    UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), i == 0 ? ArtLib.Hex("FFF2CC") : Color.white);
                    UiTokens.AddText(UiTokens.MakeStretch("T", row, 22f, 6f, 22f, 6f), $"✦ {line}", 20, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                }
            });
        }
    }
}
