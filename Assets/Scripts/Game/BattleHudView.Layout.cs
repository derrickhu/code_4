using System;
using ShadowForge.Sim;
using ShadowForge.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge
{
    public sealed partial class BattleHudView
    {
        // ==================== 1. 顶部通透浮空 HUD ====================

        void BuildTopHud(RectTransform root)
        {
            // 左上：放大头像与战力焦点字号，让手机屏幕一眼聚焦！
            var topLeft = UiTokens.MakeRect("TopLeft", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -86f), new Vector2(416f, 148f));
            topLeft.pivot = new Vector2(0f, 1f);
            _topLeftRt = topLeft;

            // 头像（118×118，叠放手绘鎏金方框；点击打开【侠客档案 · 设置与账号】弹窗）
            var avRoot = UiTokens.MakeRect("AvatarRoot", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(118f, 118f));
            avRoot.pivot = new Vector2(0f, 1f);
            var avInner = UiTokens.MakeStretch("AvMask", avRoot, 8f, 8f, 8f, 8f);
            UiTokens.AddImage(avInner, ArtLib.Load("Icons/hero_avatar") ?? ArtLib.WhiteRect, Color.white, false, Image.Type.Simple);
            UiTokens.AddImage(UiTokens.MakeStretch("AvFrame", avRoot), UiTokens.UiSprite("ui_avatar_frame"), Color.white, true, Image.Type.Simple);
            avRoot.gameObject.AddComponent<UiPressScale>();
            avRoot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenSettingsModal();
            });

            // 头像下缘称号铭牌（26px 清晰大字）
            var titlePlate = UiTokens.MakeRect("TitlePlate", avRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -10f), new Vector2(134f, 40f));
            UiTokens.AddImage(titlePlate, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("594A3D"));
            _txtHeroTitle = UiTokens.AddText(titlePlate, "凡胎初阶", 26, ArtLib.Hex("FFF4D6"), TextAnchor.MiddleCenter, true, true);

            // 右侧信息柱（x = 122）
            var nameRibbon = UiTokens.MakeRect("NameRibbon", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -2f), new Vector2(296f, 42f));
            nameRibbon.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(nameRibbon, UiTokens.UiSprite("ui_res_ribbon"), Color.white);
            var nameTxtRt = UiTokens.MakeRect("NameTxt", nameRibbon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(188f, 40f));
            nameTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(nameTxtRt, "墨羽侠客", 28, ArtLib.Hex("FFF9EC"), TextAnchor.MiddleLeft, true, true);

            var lvRt = UiTokens.MakeRect("LvTxt", nameRibbon, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(96f, 38f));
            lvRt.pivot = new Vector2(1f, 0.5f);
            _txtHeroLv = UiTokens.AddText(lvRt, "Lv.1", 26, ArtLib.Hex("FFE27A"), TextAnchor.MiddleRight, true, true);

            // 粗墨血条（100% 纯正赤红血条 + 白金延迟扣血条，严禁任何蓝条叠压遮挡血量！）
            var hpFrame = UiTokens.MakeRect("HpFrame", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -44f), new Vector2(286f, 24f));
            hpFrame.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(hpFrame, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var hpInner = UiTokens.MakeStretch("HpIn", hpFrame, 4f, 4f, 4f, 4f);
            _heroHpDelayFill = MakeGlossFillBar(hpInner, "HpDelay", ArtLib.Hex("FFE8A0"));
            _heroHpFill = MakeGlossFillBar(hpInner, "HpFill", ArtLib.Hex("E5353B"));

            // 独立下置 8px 鎏金护盾槽（与主角身上鎏金护体罡气及首领金盾条 100% 视觉统一；无盾自动隐藏，永不遮盖红血条！）
            var heroShieldTrack = UiTokens.MakeRect("HeroShieldTrack", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -70f), new Vector2(286f, 8f));
            heroShieldTrack.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(heroShieldTrack, ArtLib.WhiteRect, new Color(0.14f, 0.09f, 0.04f, 0.92f));
            var heroShieldInner = UiTokens.MakeStretch("ShIn", heroShieldTrack, 2f, 1f, 2f, 1f);
            _heroShieldFill = UiTokens.AddImage(heroShieldInner, UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("FFE26A"), false, Image.Type.Filled);
            _heroShieldFill.fillMethod = Image.FillMethod.Horizontal;
            _heroShieldFill.fillAmount = 0f;
            _heroShieldTrackGo = heroShieldTrack.gameObject;
            _heroShieldTrackGo.SetActive(false);

            // 粗墨怒气条
            var rageFrame = UiTokens.MakeRect("RageFrame", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -80f), new Vector2(286f, 14f));
            rageFrame.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(rageFrame, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var rageInner = UiTokens.MakeStretch("RageIn", rageFrame, 3f, 3f, 3f, 3f);
            _heroRageFill = MakeGlossFillBar(rageInner, "RageFill", ArtLib.Hex("F7B924"));

            // 战力行：朱红刷墨底 + 交叉烈焰双剑图标 + 38px 粗黑描边金橙大数字（顶部第一视觉焦点！）
            var pwRow = UiTokens.MakeRect("PowerRow", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(122f, -96f), new Vector2(292f, 52f));
            pwRow.pivot = new Vector2(0f, 1f);
            var pwStreak = UiTokens.MakeRect("Streak", pwRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(262f, 44f));
            pwStreak.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(pwStreak, UiTokens.UiSprite("ui_power_streak"), new Color(1f, 1f, 1f, 0.92f), false, Image.Type.Sliced);

            UiTokens.AddIcon(pwRow, "PwIcon", UiTokens.UiSprite("ic_power_swords"), new Vector2(0f, 0.5f), new Vector2(16f, 2f), new Vector2(54f, 54f));
            var pwTxtRt = UiTokens.MakeRect("PwTxt", pwRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(74f, 0f), new Vector2(218f, 48f));
            pwTxtRt.pivot = new Vector2(0f, 0.5f);
            // 必须使用 FontHeavy（含「万/亿」中文单位字形），杜绝中后期战力上十万/千万时单位消失或 8 位数溢框！
            _txtPower = UiTokens.AddText(pwTxtRt, "0", 36, ArtLib.Hex("FFCE48"), TextAnchor.MiddleLeft, true, true, false);

            // 左上战力下方紧凑流派蓄能微章（26px 硬底线清晰可读）
            var specPill = UiTokens.MakeRect("SpecGaugePill", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -152f), new Vector2(308f, 42f));
            specPill.pivot = new Vector2(0f, 1f);
            _specStatusBg = UiTokens.AddImage(specPill, UiTokens.UiSprite("ui_bar_frame"), new Color(0.28f, 0.14f, 0.08f, 0.92f));
            _txtSpecStatus = UiTokens.AddText(specPill, "狂刃 · 炽印 0/4", 26, ArtLib.Hex("FFE5A0"), TextAnchor.MiddleCenter, true, true);
            _specStatusPill = specPill.gameObject;
            _specStatusPill.SetActive(false);

            // 左上限时活服活动徽牌（高 58px 达标热区、26px 清晰大字！）
            var loPill = UiTokens.MakeRect("LiveOpsEventPill", topLeft, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -200f), new Vector2(286f, 58f));
            loPill.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(loPill, UiTokens.UiSprite("ui_btn_crimson"), Color.white, true);
            _txtLiveOpsPill = UiTokens.AddText(loPill, "★ 双倍魂晶 ×2", 26, ArtLib.Hex("FFE99C"), TextAnchor.MiddleCenter, true, true);
            var loDotRt = UiTokens.MakeRect("Dot", loPill, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(20f, 20f));
            _liveOpsPillDot = UiTokens.AddImage(loDotRt, ArtLib.CircleSoft, ArtLib.Hex("FF3B30"), false, Image.Type.Simple);
            loPill.gameObject.AddComponent<UiPressScale>();
            loPill.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                OpenLiveOpsModal();
            });
            _liveOpsPill = loPill.gameObject;
            _liveOpsPill.SetActive(false);

            // 顶部中偏右统一三大局内核心资源胶囊组：红晶 | 铜钱 | 魂晶（点击一律弹简洁「用途 + 获取途径 + 一键前往」引导卡！）
            var resBar = UiTokens.MakeRect("ResBar", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(444f, -86f), new Vector2(620f, 62f));
            resBar.pivot = new Vector2(0f, 1f);
            _resBarRt = resBar;
            _txtDust = BuildCurrencyRibbon(resBar, "DustRes", new Vector2(0f, 0f), 200f, "ic_dust", ArtLib.Hex("FFE6EE"), () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenCurrencyGuideModal(CurrencyType.ArcaneDust);
            });
            _txtGold = BuildCurrencyRibbon(resBar, "GoldRes", new Vector2(210f, 0f), 200f, "ic_gold", ArtLib.Hex("FFF6D2"), () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenCurrencyGuideModal(CurrencyType.Gold);
            });
            _txtTopSoul = BuildCurrencyRibbon(resBar, "SoulRes", new Vector2(420f, 0f), 200f, "ic_soul", ArtLib.Hex("B8F4FF"), () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenCurrencyGuideModal(CurrencyType.SoulStone);
            });

            // 关卡名 + 5 节点妖王进度条（29px 大字 + 96px 炎魔牛王挑战圆章，留足 48px 安全间距零碰撞！）
            var stagePanel = UiTokens.MakeRect("StagePanel", root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(444f, -168f), new Vector2(468f, 106f));
            stagePanel.pivot = new Vector2(0f, 1f);
            _stagePanelRt = stagePanel;

            var stNameRt = UiTokens.MakeRect("StageTitle", stagePanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-46f, -2f), new Vector2(374f, 44f));
            stNameRt.pivot = new Vector2(0.5f, 1f);
            _txtStageName = UiTokens.AddText(stNameRt, "[墨韵竹林] 第 1 关", 32, ArtLib.Hex("FFF5CC"), TextAnchor.MiddleCenter, true, true);

            // 5 节点紧凑暗墨横轨（24px 波次点）+ 右端 Tier 1.5 放大炎魔牛王挑战圆章（96×96！）
            var track = UiTokens.MakeRect("WaveTrack", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-48f, 30f), new Vector2(256f, 12f));
            UiTokens.AddImage(track, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("231913"));

            _waveDots = new Image[BattleSim.WavesPerStage];
            for (int i = 0; i < BattleSim.WavesPerStage; i++)
            {
                float x = -168f + i * 56f;
                var dot = UiTokens.MakeRect($"Dot_{i}", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(x, 30f), new Vector2(24f, 24f));
                dot.pivot = new Vector2(0.5f, 0.5f);
                _waveDots[i] = UiTokens.AddImage(dot, UiTokens.UiSprite("ui_wave_dot", ArtLib.CircleSoft), ArtLib.Hex("6B5C4B"), false, Image.Type.Simple);
            }

            var bDot = UiTokens.MakeRect("BossDot", stagePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(152f, 30f), new Vector2(96f, 96f));
            _bossDotRt = bDot;
            _waveBossRing = UiTokens.AddImage(bDot, ArtLib.CircleRing, ArtLib.Hex("F04238"), true, Image.Type.Simple);
            var bSp = ArtLib.Load("Icons/boss_bull_icon");
            if (bSp != null)
                UiTokens.AddIcon(bDot, "BossDotIcon", bSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(80f, 80f));
            else
                UiTokens.AddText(bDot, "王", 28, Color.white, TextAnchor.MiddleCenter, true, true);

            bDot.gameObject.AddComponent<UiPressScale>();
            bDot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _router?.ToggleDrawer(DrawerKind.BossPreview);
            });

            var pctRt = UiTokens.MakeRect("BossPct", bDot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -22f), new Vector2(156f, 42f));
            _bossPctBg = UiTokens.AddImage(pctRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.18f, 0.12f, 0.09f, 0.94f));
            _txtBossPct = UiTokens.AddText(pctRt, "0%", 26, ArtLib.Hex("FFE69C"), TextAnchor.MiddleCenter, true, true, false);

            // 右上授权 GM 快捷入口（放大至 114×58 达标热区、28px 大字，避开微信胶囊，仅 Gm.Allowed 时显现）
            var gmBtn = UiTokens.MakeRect("GmQuickPill", root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -174f), new Vector2(114f, 58f));
            gmBtn.pivot = new Vector2(1f, 1f);
            _gmQuickBtnRt = gmBtn;
            UiTokens.AddImage(gmBtn, UiTokens.UiSprite("ui_btn_crimson"), Color.white, true);
            UiTokens.AddText(gmBtn, "GM", 28, ArtLib.Hex("FFE89E"), TextAnchor.MiddleCenter, true, true);
            gmBtn.gameObject.AddComponent<UiPressScale>();
            gmBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _drawerHost?.OpenGmWorkshopModal();
            });
            _gmQuickBtnGo = gmBtn.gameObject;
            _gmQuickBtnGo.SetActive(false);
        }

        Text BuildCurrencyRibbon(RectTransform parent, string name, Vector2 pos, float width, string iconKey, Color numCol, Action onClick = null)
        {
            // 实心温润胡桃鎏金资源胶囊：高 62px，42px 图标稳嵌框内，使用含完整中文单位（万/亿/兆）的 FontHeavy 粗体数字！
            // 严禁使用纯 ASCII 的 FontNumber，否则超过 1 万时「万/亿」单位会隐身！
            var box = UiTokens.MakeRect(name, parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), pos, new Vector2(width, 62f));
            box.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(UiTokens.MakeStretch("Frame", box), UiTokens.UiSprite("ui_bar_frame"), new Color(0.32f, 0.23f, 0.16f, 0.96f), onClick != null);
            UiTokens.AddImage(UiTokens.MakeStretch("Inner", box, 4f, 4f, 4f, 4f), ArtLib.WhiteRect, new Color(0.15f, 0.11f, 0.08f, 0.92f));
            UiTokens.AddIcon(box, "Icon", UiTokens.UiSprite(iconKey), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(40f, 40f));
            var txtRt = UiTokens.MakeRect("Val", box, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(23f, 0f), new Vector2(-58f, 46f));
            if (onClick != null)
            {
                box.gameObject.AddComponent<UiPressScale>();
                box.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick());
            }
            return UiTokens.AddText(txtRt, "0", 28, numCol, TextAnchor.MiddleCenter, true, true, false);
        }

        // ==================== 2. Boss 20 管分层血条 & 秘境顶栏 ====================

        void BuildBossBar(RectTransform root)
        {
            // 修长精致分层彩血条（单管纯粹实色逐条顺滑退去 + 暖白伤害尾迹 + 底部独立纤细金盾条，彻底杜绝多色重叠！）
            var panel = UiTokens.MakeRect("BossBarPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -242f), new Vector2(780f, 128f));
            panel.pivot = new Vector2(0.5f, 1f);
            _bossBarRt = panel;
            _bossBarPanel = panel.gameObject;

            var frame = UiTokens.MakeRect("BarFrame", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-18f, -12f), new Vector2(624f, 34f));
            frame.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(frame, UiTokens.UiSprite("ui_bar_frame"), Color.white);

            var inner = UiTokens.MakeStretch("BarInner", frame, 5f, 5f, 5f, 5f);
            // 底层：深墨槽底（微透下一管暗色提示，绝不与当前主血条争抢或叠色）
            _bossHpBack = UiTokens.AddImage(inner, ArtLib.WhiteRect, ArtLib.Hex("1D1412"), false, Image.Type.Simple);
            // 中层：暖白金受击尾迹（严格限定在当前单管内顺滑收拢）
            var trailRt = UiTokens.MakeStretch("Trail", inner);
            _bossHpTrail = UiTokens.AddImage(trailRt, ArtLib.WhiteRect, ArtLib.Hex("FFF2B8"), false, Image.Type.Filled);
            _bossHpTrail.fillMethod = Image.FillMethod.Horizontal;
            _bossHpTrail.fillOrigin = 0;
            _bossHpTrail.fillAmount = 1f;
            // 顶层：100% 不透明当前血条实色主条 + 顶部纤细高光边
            var frontRt = UiTokens.MakeStretch("Front", inner);
            _bossHpFront = UiTokens.AddImage(frontRt, ArtLib.WhiteRect, BossBarPalette[0], false, Image.Type.Filled);
            _bossHpFront.fillMethod = Image.FillMethod.Horizontal;
            _bossHpFront.fillOrigin = 0;
            _bossHpFront.fillAmount = 1f;
            var glossRt = UiTokens.MakeRect("TopGloss", inner, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 5f));
            glossRt.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(glossRt, ArtLib.WhiteRect, new Color(1f, 1f, 1f, 0.24f), false, Image.Type.Simple);

            // 独立 Boss 护盾金条（完全位于血条框正下方，绝不叠盖在血条内部造成红黄紫叠色！）
            var shieldTrack = UiTokens.MakeRect("BossShieldTrack", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-18f, -49f), new Vector2(620f, 11f));
            shieldTrack.pivot = new Vector2(0.5f, 1f);
            _bossShieldTrackGo = shieldTrack.gameObject;
            UiTokens.AddImage(shieldTrack, ArtLib.WhiteRect, new Color(0.14f, 0.10f, 0.07f, 0.94f), false, Image.Type.Simple);
            var shIn = UiTokens.MakeStretch("ShieldIn", shieldTrack, 2f, 2f, 2f, 2f);
            _bossShieldFill = UiTokens.AddImage(shIn, ArtLib.WhiteRect, ArtLib.Hex("FFD84A"), false, Image.Type.Filled);
            _bossShieldFill.fillMethod = Image.FillMethod.Horizontal;
            _bossShieldFill.fillOrigin = 0;
            _bossShieldFill.fillAmount = 0f;
            _bossShieldTrackGo.SetActive(false);

            // 左端嵌入式 ×10 鎏金数字
            var barsRt = UiTokens.MakeRect("BarsTxt", frame, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(102f, 34f));
            barsRt.pivot = new Vector2(0f, 0.5f);
            _txtBossBars = UiTokens.AddText(barsRt, "×10", 26, ArtLib.Hex("FFE98C"), TextAnchor.MiddleLeft, true, true, true);

            // 右端骑跨牛王徽章 + 下方斜切黑底名牌
            var bullBadge = UiTokens.MakeRect("BullBadge", frame, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(12f, 4f), new Vector2(88f, 88f));
            var bullSp = ArtLib.Load("Icons/boss_bull_icon");
            if (bullSp != null)
                UiTokens.AddIcon(bullBadge, "Img", bullSp, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f));

            var namePlaque = UiTokens.MakeRect("NamePlaque", bullBadge, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -18f), new Vector2(252f, 44f));
            UiTokens.AddImage(namePlaque, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.09f, 0.07f, 0.94f));
            _txtBossName = UiTokens.AddText(namePlaque, "炎魔牛王", 26, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);
            _txtBossName.verticalOverflow = VerticalWrapMode.Truncate;

            // 左下 Boss 实时机制与异常状态徽章（留足与上方护盾金条的 14px 呼吸净空！）
            var mechPill = UiTokens.MakeRect("BossMechPill", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-132f, 10f), new Vector2(420f, 46f));
            _bossMechBg = UiTokens.AddImage(mechPill, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.24f, 0.13f, 0.09f, 0.92f));
            _txtBossMech = UiTokens.AddText(mechPill, "炎魔护盾 · 狂刃克制", 26, ArtLib.Hex("FFE9B2"), TextAnchor.MiddleCenter, true, true);

            // 中右沙漏倒计时（ic_hourglass + 粗墨大号数字）
            var timerBox = UiTokens.MakeRect("BossTimerBox", panel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(118f, 8f), new Vector2(138f, 46f));
            UiTokens.AddIcon(timerBox, "Hourglass", UiTokens.UiSprite("ic_hourglass"), new Vector2(0.5f, 0.5f), new Vector2(-34f, 0f), new Vector2(36f, 36f));
            _txtBossTimer = UiTokens.AddText(
                UiTokens.MakeRect("Sec", timerBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(20f, 0f), new Vector2(86f, 42f)),
                "40", 30, ArtLib.Hex("FFF9E6"), TextAnchor.MiddleLeft, true, true, true);

            _bossBarPanel.SetActive(false);

            // 妖窟秘境专属战中顶栏（古木双行横匾：秘境名+阶段进度/四阶宝箱轨+大号沙漏倒计时+58px人体工学退出钮，完全替代主线波次条！）
            var dPanel = UiTokens.MakeRect("DungeonBarPanel", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -196f), new Vector2(1004f, 134f));
            dPanel.pivot = new Vector2(0.5f, 1f);
            _dungeonBarRt = dPanel;
            UiTokens.AddImage(dPanel, UiTokens.UiSprite("ui_wood_header"), Color.white);

            // 顶行：秘境名与当前阶段 + 沙漏大号倒计时 + 58px 退出秘境钮
            _txtDungeonInfo = UiTokens.AddText(
                UiTokens.MakeRect("DInfo", dPanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -12f), new Vector2(616f, 52f)),
                "红晶矿洞 · 第1层", 28, ArtLib.Hex("FFE99A"), TextAnchor.MiddleLeft, true, true);
            _txtDungeonInfo.rectTransform.pivot = new Vector2(0f, 1f);

            var dTimerBox = UiTokens.MakeRect("DTimerBox", dPanel, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-194f, -12f), new Vector2(166f, 52f));
            dTimerBox.pivot = new Vector2(1f, 1f);
            UiTokens.AddIcon(dTimerBox, "Hg", UiTokens.UiSprite("ic_hourglass"), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(32f, 32f));
            _txtDungeonTimer = UiTokens.AddText(
                UiTokens.MakeRect("Sec", dTimerBox, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(48f, 0f), new Vector2(-50f, 44f)),
                "25s", 28, ArtLib.Hex("FFF9E6"), TextAnchor.MiddleLeft, true, true, true);
            _txtDungeonTimer.rectTransform.pivot = new Vector2(0f, 0.5f);

            UiTokens.MakeComicButton(dPanel, "ExitDungeon", new Vector2(1f, 1f), new Vector2(-18f, -10f), new Vector2(166f, 58f),
                "退 出", UiBtnStyle.Crimson, 26, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    HideDungeonResultModal();
                    _sim.ExitDungeonToCampaign();
                    RefreshAll(false);
                });

            // 底行：专属动态进度条（红晶矿渊 4 阶宝箱里程碑 / 妖王悬赏妖潮充能 / 无尽剑塔波次进度 / 演武决斗进度）
            var progTrack = UiTokens.MakeRect("DProgTrack", dPanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(952f, 44f));
            progTrack.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(progTrack, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var progIn = UiTokens.MakeStretch("In", progTrack, 5f, 5f, 5f, 5f);
            UiTokens.AddImage(progIn, ArtLib.WhiteRect, new Color(0.14f, 0.09f, 0.08f, 0.94f));
            _dungeonProgFill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", progIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("FF5478"), false, Image.Type.Filled);
            _dungeonProgFill.fillMethod = Image.FillMethod.Horizontal;
            _dungeonProgFill.fillAmount = 0f;
            _txtDungeonProgLabel = UiTokens.AddText(progTrack, "矿脉破晶进度 0%", 26, Color.white, TextAnchor.MiddleCenter, true, true, false);

            // 红晶矿洞专属 4 阶晶箱节点徽标（25% / 50% / 75% / 100%，每击破一阶亮金！）
            var mRoot = UiTokens.MakeRect("DMilestones", progTrack, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 44f));
            _dungeonMilestoneRoot = mRoot.gameObject;
            float[] mAnchors = { 0.25f, 0.50f, 0.75f, 0.985f };
            for (int m = 0; m < 4; m++)
            {
                var dot = UiTokens.MakeRect($"M_{m}", mRoot, new Vector2(mAnchors[m], 0.5f), new Vector2(mAnchors[m], 0.5f), Vector2.zero, new Vector2(40f, 40f));
                _dungeonMilestoneDots[m] = UiTokens.AddImage(dot, UiTokens.UiSprite("ui_slot_equipped"), new Color(0.28f, 0.22f, 0.20f, 0.96f), false);
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", dot), UiTokens.UiSprite("ui_slot_frame"), Color.white, false);
                _dungeonMilestoneLbls[m] = UiTokens.AddText(dot, $"{m + 1}", 26, ArtLib.Hex("CFC2B0"), TextAnchor.MiddleCenter, true, true, false);
            }
            _dungeonMilestoneRoot.SetActive(false);

            _dungeonBarPanel = dPanel.gameObject;
            _dungeonBarPanel.SetActive(false);
        }

        // ==================== 3. 下半屏商业级操作区（石砖经验带 + 暖革技能带 + 宣纸12格 + 任务徽章带 + 6+1祭坛底栏） ====================

        void BuildBottomPanel(RectTransform root)
        {
            const float totalH = 872f;
            var bottom = UiTokens.MakeRect("BottomPanel", root, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, totalH));
            bottom.pivot = new Vector2(0.5f, 0f);
            _bottomPanelRt = bottom;
            UiTokens.AddImage(bottom, ArtLib.WhiteRect, UiTokens.InkDark);

            // ----- A. 顶部雕刻石砖经验分隔带（高 70px，清晰 26px 等级与 23px 工具芯片） -----
            var expBand = UiTokens.MakeRect("ExpBand", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 70f));
            expBand.pivot = new Vector2(0.5f, 1f);
            _expBandGo = expBand.gameObject;
            UiTokens.AddImage(expBand, ArtLib.WhiteRect, ArtLib.Hex("231B15"));

            // 雕刻青石砖底边饰条
            var topStone = UiTokens.MakeStoneTrim(expBand, "TopStoneTrim", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), 12f);
            topStone.rectTransform.pivot = new Vector2(0.5f, 0f);

            // 左侧方章等级牌（64×46，28px 粗体数字）
            var expLvBox = UiTokens.MakeRect("ExpLv", expBand, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -6f), new Vector2(64f, 46f));
            expLvBox.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(expLvBox, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("749C42"));
            _txtExpLv = UiTokens.AddText(expLvBox, "1", 28, ArtLib.Hex("FFFDE6"), TextAnchor.MiddleCenter, true, true, true);

            // 中段粗墨光泽绿色经验条（高 36px，26px 读数，右侧留给 暂停 + 倍速 + 流派快切）
            var expFrame = UiTokens.MakeRect("ExpFrame", expBand, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -10f), new Vector2(0f, 36f));
            expFrame.pivot = new Vector2(0.5f, 1f);
            expFrame.offsetMin = new Vector2(84f, expFrame.offsetMin.y);
            expFrame.offsetMax = new Vector2(-446f, expFrame.offsetMax.y);
            UiTokens.AddImage(expFrame, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var expIn = UiTokens.MakeStretch("ExpIn", expFrame, 3f, 3f, 3f, 3f);
            _expFill = MakeGlossFillBar(expIn, "ExpFill", ArtLib.Hex("6AD945"));
            _txtExpVal = UiTokens.AddText(expFrame, "0/105", 26, Color.white, TextAnchor.MiddleCenter, true, true, false);

            // 右端工具芯片：暂停/继续 + 倍速 ×1/×2 + 流派快切（58px 达标拇指热区 + 26px 大字，底缘齐平石砖饰条之上）
            var pauseRt = UiTokens.MakeRect("PauseChip", expBand, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-328f, -1f), new Vector2(110f, 58f));
            pauseRt.pivot = new Vector2(1f, 1f);
            _imgPauseBg = UiTokens.AddImage(pauseRt, UiTokens.UiSprite("ui_btn_stone"), Color.white, true);
            _txtPauseBtn = UiTokens.AddText(pauseRt, "暂 停", 26, Color.white, TextAnchor.MiddleCenter, true, true);
            pauseRt.gameObject.AddComponent<UiPressScale>();
            pauseRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_session == null) return;
                bool nowPaused = _session.ToggleBattlePaused();
                ProceduralSfx.I?.Play("click", 0.5f);
                TriggerForgeFeed(nowPaused ? "战斗已暂停，可从容调整技能与装备" : "战斗已继续！");
                RefreshAll(false);
            });

            var spdRt = UiTokens.MakeRect("SpeedChip", expBand, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-188f, -1f), new Vector2(132f, 58f));
            spdRt.pivot = new Vector2(1f, 1f);
            _imgSpeedBg = UiTokens.AddImage(spdRt, UiTokens.UiSprite("ui_btn_jade"), Color.white, true);
            _txtSpeedBtn = UiTokens.AddText(spdRt, "×1 速", 26, Color.white, TextAnchor.MiddleCenter, true, true);
            spdRt.gameObject.AddComponent<UiPressScale>();
            spdRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_session == null) return;
                if (_session.TryToggleBattleSpeed2x(out bool needsPriv))
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    RefreshAll(false);
                }
                else if (needsPriv)
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    RewardGate.RequestReward("auto_privilege", () =>
                    {
                        _session.RecordAdWatched("auto_privilege");
                        float targetSpd = _session.MaxUnlockedBattleSpeed;
                        _session.ApplyAutoSettings(s => s.SpeedScale = targetSpd);
                        ProceduralSfx.I?.Play("levelup", 0.72f);
                        bool allDay = _session.GetSpeed2xPrivilegeLeftSec() < 0;
                        TriggerForgeFeed(allDay
                            ? $"今日已解锁全天 {targetSpd:0.#}× 极速挂机！"
                            : $"已激活 20 分钟 {targetSpd:0.#}× 战斗倍速！（今日再看 1 次升今日全天）");
                        RefreshAll(false);
                    });
                }
            });

            var preRt = UiTokens.MakeRect("PresetChip", expBand, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-12f, -1f), new Vector2(168f, 58f));
            preRt.pivot = new Vector2(1f, 1f);
            _imgPresetBg = UiTokens.AddImage(preRt, UiTokens.UiSprite("ui_btn_crimson"), Color.white, true);
            _txtPresetBtn = UiTokens.AddText(preRt, "狂刃流派", 26, ArtLib.Hex("FFF6D8"), TextAnchor.MiddleCenter, true, true);
            preRt.gameObject.AddComponent<UiPressScale>();
            preRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("upgrade", 0.68f);
                ShadowForge.Platform.Haptics.Light();
                if (_session != null)
                {
                    int next = (_session.Profile.ActiveSpecIndex + 1) % 3;
                    _session.SwitchActiveSpec(next);
                    TriggerForgeFeed($"已切至【{SkillAndTalentConfig.SpecNames[next]}流派】· {SkillAndTalentConfig.SpecMechanicTitles[next]}");
                }
                RefreshAll(true);
            });

            // ----- B. 1:1 对标《无尽宝藏》极简大圆章技能带（移除嘈杂 22px 技能小字，放大技能圆章 + 36px 冷却大数字！） -----
            var skillRow = UiTokens.MakeRect("SkillRow", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -70f), new Vector2(0f, 152f));
            skillRow.pivot = new Vector2(0.5f, 1f);
            _skillRowGo = skillRow.gameObject;
            UiTokens.AddImage(skillRow, UiTokens.UiSprite("ui_skill_belt_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Sliced);

            // 贯穿 5 枚古铜技能座的暗铜连链（垂直居中对齐大圆章）
            var chain = UiTokens.MakeRect("SkillChain", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(72f, 0f), new Vector2(686f, 10f));
            chain.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(chain, UiTokens.UiSprite("ui_bar_frame"), ArtLib.Hex("594430"));

            int skCount = _sim.Skills.Count;
            _skillCdOverlays = new Image[skCount];
            _skillCdTexts = new Text[skCount];
            _skillGlowRings = new Image[skCount];
            _skillIcons = new Image[skCount];
            _renderedSkillBookIds = new int[skCount];
            for (int k = 0; k < skCount; k++) _renderedSkillBookIds[k] = -1;
            _skillLocks = new GameObject[skCount];
            _skillNames = new Text[skCount];

            for (int i = 0; i < skCount; i++)
            {
                int idx = i;
                var sk = _sim.Skills[i];
                float cx = 86f + i * 166f;

                var slot = UiTokens.MakeRect($"Skill_{i}", skillRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(cx, 0f), new Vector2(148f, 148f));
                slot.pivot = new Vector2(0.5f, 0.5f);

                // 就绪动态鎏金外晕（垂直居中大气铺满！）
                var glowRt = UiTokens.MakeRect("Glow", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(146f, 146f));
                _skillGlowRings[i] = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.82f, 0.25f, 0f), false, Image.Type.Simple);

                // 四向尖饰古铜圆章底座（放大至 134×134 垂直居中，视觉辨识度媲美《无尽宝藏》！）
                var sockRt = UiTokens.MakeRect("Socket", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(134f, 134f));
                UiTokens.AddImage(sockRt, UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);

                // 内嵌圆形遮罩 + 5 枚全手绘国潮回纹技能圆章
                var maskRt = UiTokens.MakeRect("IconMask", slot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(108f, 108f));
                UiTokens.AddImage(maskRt, ArtLib.CircleSoft, Color.white, false, Image.Type.Simple);
                maskRt.gameObject.AddComponent<Mask>().showMaskGraphic = false;

                var iconSp = ArtLib.Load(sk.IconKey);
                if (iconSp != null)
                {
                    var icRt = UiTokens.MakeRect("Icon", maskRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(114f, 114f));
                    var imgIc = UiTokens.AddImage(icRt, iconSp, Color.white, false, Image.Type.Simple);
                    imgIc.preserveAspect = true;
                    _skillIcons[i] = imgIc;
                    _renderedSkillBookIds[i] = sk.SkillBookId;
                }
                else
                {
                    var icRt = UiTokens.MakeStretch("IconFallback", maskRt);
                    _skillIcons[i] = UiTokens.AddImage(icRt, ArtLib.WhiteRect, ArtLib.Hex("3B2D22"));
                    UiTokens.AddText(icRt, sk.Name.Substring(0, 1), 38, ArtLib.Hex("FFE696"), TextAnchor.MiddleCenter, true, true);
                }

                // 冷却暗影遮罩 + 36px 大号清晰冷却秒数读数！
                var cdRt = UiTokens.MakeStretch("CdMask", maskRt);
                var cdImg = UiTokens.AddImage(cdRt, ArtLib.WhiteRect, new Color(0.06f, 0.04f, 0.02f, 0.72f), false, Image.Type.Filled);
                cdImg.fillMethod = Image.FillMethod.Vertical;
                cdImg.fillOrigin = 0;
                cdImg.fillAmount = 0f;
                _skillCdOverlays[i] = cdImg;
                _skillCdTexts[i] = UiTokens.AddText(maskRt, "", 36, ArtLib.Hex("FFF6CC"), TextAnchor.MiddleCenter, true, true, false);
                _skillCdTexts[i].enabled = false;

                // 技能渐进解锁标（26px 大字居中，未解锁时一目了然！）
                GameSession.GetSkillUnlockRequirement(sk.Id, out _, out _, out string skLockTag);
                _skillLocks[i] = BuildLockPill(slot, string.IsNullOrEmpty(skLockTag) ? "锁定" : skLockTag, Vector2.zero);

                slot.gameObject.AddComponent<UiPressScale>();
                slot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (!_sim.Skills[idx].Unlocked)
                    {
                        ProceduralSfx.I?.Play("click", 0.45f);
                        GameSession.GetSkillUnlockRequirement((SkillId)idx, out int reqLv, out int reqSt, out _);
                        string cond = reqSt > 0 ? $"升至 {reqLv} 级或通关第 {reqSt} 关" : $"升至 {reqLv} 级";
                        TriggerForgeFeed($"{cond}解锁技能【{_sim.Skills[idx].Name}】");
                        return;
                    }
                    if (_sim.IsSkillStarvedOfSoul)
                    {
                        ProceduralSfx.I?.Play("click", 0.50f);
                        ShadowForge.Platform.Haptics.Light();
                        _router?.OpenDrawer(DrawerKind.SoulAltar);
                        return;
                    }
                    if (_sim.TryCastSkill((SkillId)idx, true))
                    {
                        ShadowForge.Platform.Haptics.Light();
                        RefreshAll(true);
                    }
                    else
                    {
                        var curSk = _sim.Skills[idx];
                        ProceduralSfx.I?.Play("click", 0.44f);
                        ShadowForge.Platform.Haptics.Light();
                        if (curSk.CooldownLeft > 0.1f)
                            TriggerForgeFeed($"【{curSk.Name}】调息中 · 剩余 {Mathf.CeilToInt(curSk.CooldownLeft)} 秒");
                        else
                            TriggerForgeFeed($"妖魔靠近即可释放【{curSk.Name}】！");
                    }
                });
            }

            // 技能带最右侧：138×148 自动战斗圆章 + 双轨持续旋转流光圈与彗星光点（任意 0~360° 旋转角均与 26px 下标 0 碰撞！）
            var autoSocket = UiTokens.MakeRect("AutoBattleWheel", skillRow, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-84f, 0f), new Vector2(138f, 148f));
            autoSocket.pivot = new Vector2(0.5f, 0.5f);
            var autoCenterOffset = new Vector2(0f, 20f);
            var autoGlowRt = UiTokens.MakeRect("AutoGlow", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(120f, 120f));
            _autoWheelGlow = UiTokens.AddImage(autoGlowRt, ArtLib.CircleSoft, new Color(0.35f, 1f, 0.62f, 0.42f), false, Image.Type.Simple);

            // 底圈与图标底座（78×78），外围套 84×84 / 76×76 双轨旋转光环（45° 旋转外包圆仍严格 > AutoLbl 顶缘！）
            var autoBgRt = UiTokens.MakeRect("AutoBg", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(78f, 78f));
            UiTokens.AddImage(autoBgRt, UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);

            // 外轨主旋转光环（径向 360° 68% 弧段高速顺时针旋转！）
            _autoOrbitRingARt = UiTokens.MakeRect("AutoOrbitRingA", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(84f, 84f));
            _autoOrbitRingA = UiTokens.AddImage(_autoOrbitRingARt, ArtLib.CircleRing, ArtLib.Hex("5EFFA8"), false, Image.Type.Filled);
            _autoOrbitRingA.fillMethod = Image.FillMethod.Radial360;
            _autoOrbitRingA.fillOrigin = (int)Image.Origin360.Top;
            _autoOrbitRingA.fillClockwise = true;
            _autoOrbitRingA.fillAmount = 0.68f;

            // 内轨反向高亮弧（36% 亮金白弧逆时针交错流转！）
            _autoOrbitRingBRt = UiTokens.MakeRect("AutoOrbitRingB", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(76f, 76f));
            _autoOrbitRingB = UiTokens.AddImage(_autoOrbitRingBRt, ArtLib.CircleRing, new Color(1f, 0.96f, 0.72f, 0.92f), false, Image.Type.Filled);
            _autoOrbitRingB.fillMethod = Image.FillMethod.Radial360;
            _autoOrbitRingB.fillOrigin = (int)Image.Origin360.Bottom;
            _autoOrbitRingB.fillClockwise = false;
            _autoOrbitRingB.fillAmount = 0.36f;

            // 绕环追逐的高亮彗星光点（内嵌于 84px 环顶缘，360° 全程清晰且零碰撞！）
            _autoOrbitSparkRt = UiTokens.MakeRect("AutoOrbitSparkHolder", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(84f, 84f));
            var sparkDotRt = UiTokens.MakeRect("AutoOrbitSpark", _autoOrbitSparkRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -5f), new Vector2(14f, 14f));
            _autoOrbitSpark = UiTokens.AddImage(sparkDotRt, ArtLib.CircleSoft, Color.white, false, Image.Type.Simple);

            _autoWheelRt = UiTokens.MakeRect("GearIcon", autoSocket, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), autoCenterOffset, new Vector2(52f, 52f));
            _autoWheelIcon = UiTokens.AddImage(_autoWheelRt, UiTokens.UiSprite("badge_auto"), Color.white, false, Image.Type.Simple);
            _autoWheelIcon.preserveAspect = true;
            _autoWheelDot = UiTokens.MakeRedDot(autoSocket, new Vector2(-6f, -6f), 22f);
            _autoLock = BuildLockPill(autoSocket, "2关", autoCenterOffset);
            var autoLblRt = UiTokens.MakeRect("AutoLbl", autoSocket, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(138f, 32f));
            autoLblRt.pivot = new Vector2(0.5f, 0f);
            _txtAutoWheel = UiTokens.AddText(autoLblRt, "自动中", 26, ArtLib.Hex("7CFFB2"), TextAnchor.MiddleCenter, true, true);
            autoSocket.gameObject.AddComponent<UiPressScale>();
            autoSocket.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.55f);
                _router?.ToggleDrawer(DrawerKind.AutoSettings);
            });

            // ----- C. 宣纸纹理 12 格全幅装备面板（高 360px，左右边距仅 14/6px 紧贴排布消除空档！） -----
            var gearArea = UiTokens.MakeRect("GearArea", bottom, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -222f), new Vector2(0f, 360f));
            gearArea.pivot = new Vector2(0.5f, 1f);
            _gearAreaGo = gearArea.gameObject;
            UiTokens.AddImage(gearArea, UiTokens.UiSprite("ui_parchment_gear_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Sliced);

            // 左侧大重剑纵槽（182 × 336，左右对称 16px/18px 留白，换装脉冲峰值 100% 不越界！）
            CreateEquipSlotBox(gearArea, EquipSlot.Weapon, new Vector2(16f, -12f), new Vector2(182f, 336f));

            EquipSlot[] row1 = { EquipSlot.Helmet, EquipSlot.Chest, EquipSlot.Shoulder, EquipSlot.Gloves, EquipSlot.Boots, EquipSlot.Wing };
            EquipSlot[] row2 = { EquipSlot.Belt, EquipSlot.Necklace, EquipSlot.Ring, EquipSlot.Earring, EquipSlot.Charm };

            float startX = 206f;
            float cellW = 136f;
            float gap = 8f;
            for (int i = 0; i < row1.Length; i++)
                CreateEquipSlotBox(gearArea, row1[i], new Vector2(startX + i * (cellW + gap), -12f), new Vector2(cellW, 164f));
            for (int i = 0; i < row2.Length; i++)
                CreateEquipSlotBox(gearArea, row2[i], new Vector2(startX + i * (cellW + gap), -184f), new Vector2(cellW, 164f));

            // 第二行第 6 格（136×164 严丝合缝对称）：神兵锻造 · 全身强化直达卡（从武学殿剥离归位装备区，一眼就懂！）
            var forgeRt = UiTokens.MakeRect("SlotForgeQuickBtn", gearArea, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(startX + 5 * (cellW + gap), -184f), new Vector2(cellW, 164f));
            forgeRt.pivot = new Vector2(0f, 1f);
            _slotForgeBtnRt = forgeRt;
            UiTokens.AddImage(forgeRt, UiTokens.UiSprite("ui_slot_equipped"), new Color(0.95f, 0.72f, 0.28f, 0.96f), true);
            UiTokens.AddImage(UiTokens.MakeStretch("ForgeInkRim", forgeRt), UiTokens.UiSprite("ui_slot_frame"), Color.white, false);
            var forgeIc = UiTokens.AddIcon(forgeRt, "ForgeIcon", UiTokens.UiSprite("ic_enhance_iron"), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(56f, 56f));
            forgeIc.preserveAspect = true;
            var forgeLblRt = UiTokens.MakeRect("ForgeLbl", forgeRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 46f), new Vector2(-8f, 38f));
            forgeLblRt.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddText(forgeLblRt, "全身强化", 26, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);
            var resRt = UiTokens.MakeRect("ForgeRes", forgeRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 4f), new Vector2(-8f, 34f));
            resRt.pivot = new Vector2(0.5f, 0f);
            _txtSlotForgeResonance = UiTokens.AddText(resRt, "12槽继承", 26, ArtLib.Hex("FFE678"), TextAnchor.MiddleCenter, true, true);
            _slotForgeBtnDot = UiTokens.MakeRedDot(forgeRt, new Vector2(-4f, -4f), 22f);
            _slotForgeLock = null;
            forgeRt.gameObject.AddComponent<UiPressScale>();
            forgeRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (!CheckFeatureUnlockedOrToast(FeatureId.MartialHall)) return;
                ProceduralSfx.I?.Play("click", 0.55f);
                ShadowForge.Platform.Haptics.Light();
                _router?.ToggleDrawer(DrawerKind.SlotEnhance);
            });

            // ----- D. 主线宣纸任务带（满宽紧排零空档：左 52px 战报 + 350×106 大号主线卡 | 中央魂晶核心 | 右侧 120×104 演武场/境界 + 142×110 世界之树！） -----
            var questStrip = UiTokens.MakeRect("QuestStrip", bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 172f), new Vector2(0f, 118f));
            questStrip.pivot = new Vector2(0.5f, 0f);
            _questStripRt = questStrip;
            UiTokens.AddImage(questStrip, UiTokens.UiSprite("ui_quest_strip_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Sliced);

            // 左侧 Tier 1：加宽加高主线任务羊皮卷行动卡（x=66..418、高 108px，270px 文本净宽 + 单行自适应防溢，绝不顶框！）
            var questRimRt = UiTokens.MakeRect("MainQuestFocusRim", questStrip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(63f, 1f), new Vector2(357f, 114f));
            questRimRt.pivot = new Vector2(0f, 0.5f);
            _questFocusRim = UiTokens.AddImage(questRimRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.58f, 0.44f, 0.24f, 0.72f));

            var questBtnRt = UiTokens.MakeRect("MainQuestBar", questStrip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(66f, 1f), new Vector2(352f, 108f));
            questBtnRt.pivot = new Vector2(0f, 0.5f);
            _questBtnRt = questBtnRt;
            _questBarBg = UiTokens.AddImage(questBtnRt, UiTokens.UiSprite("ui_quest_ribbon"), Color.white, true);

            // 任务左侧奖励图标小格
            var qIcBox = UiTokens.MakeRect("QRewardBox", questBtnRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(66f, 70f));
            qIcBox.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(qIcBox, UiTokens.UiSprite("ui_slot_empty"), Color.white);
            _questRewardIcon = UiTokens.AddIcon(qIcBox, "QIcon", UiTokens.UiSprite("ic_soul"), new Vector2(0.5f, 1f), new Vector2(0f, -3f), new Vector2(38f, 38f));
            _txtQuestRewardAmt = UiTokens.AddText(
                UiTokens.MakeRect("QAmt", qIcBox, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-3f, 1f), new Vector2(62f, 30f)),
                "4", 26, Color.white, TextAnchor.LowerRight, true, true, false);
            _txtQuestRewardAmt.rectTransform.pivot = new Vector2(1f, 0f);

            _txtQuestTitle = UiTokens.AddText(
                UiTokens.MakeRect("QTitle", questBtnRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(76f, -8f), new Vector2(-82f, 46f)),
                "主线任务加载中...", 26, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            _txtQuestTitle.rectTransform.pivot = new Vector2(0f, 1f);
            _txtQuestTitle.verticalOverflow = VerticalWrapMode.Truncate;

            _txtQuestProg = UiTokens.AddText(
                UiTokens.MakeRect("QProg", questBtnRt, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(76f, 8f), new Vector2(-82f, 42f)),
                "(0/5)", 26, ArtLib.Hex("8B1B15"), TextAnchor.MiddleLeft, false, true);
            _txtQuestProg.rectTransform.pivot = new Vector2(0f, 0f);
            _txtQuestProg.verticalOverflow = VerticalWrapMode.Truncate;
            _questRedDot = UiTokens.MakeRedDot(questBtnRt, new Vector2(-4f, -4f), 26f);

            questBtnRt.gameObject.AddComponent<UiPressScale>();
            questBtnRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_session != null && _session.CanClaimCurrentQuest())
                {
                    var q = _session.CurrentQuest;
                    if (_session.ClaimCurrentQuest())
                    {
                        GameApp.I?.SaveNow();
                        ProceduralSfx.I?.PlayCombo("levelup", 0.78f);
                        ShadowForge.Platform.Haptics.Light();
                        if (q != null) TriggerRewardToast(q.RewardCurrency, q.RewardAmount, CurrencyShortName(q.RewardCurrency));
                        RefreshAll(true);
                    }
                }
                else
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    var q = _session?.CurrentQuest;
                    if (q == null) return;
                    if (q.GoalType == QuestGoalType.ClearStage)
                    {
                        if (_session.CanChallengeCurrentStageBoss(out string reason))
                            _router?.OpenDrawer(DrawerKind.BossPreview);
                        else
                            TriggerForgeFeed(reason);
                    }
                    else if (GameSession.GetQuestTargetRoute(q, out int reqFeat, out int drawerId, out int subTab))
                    {
                        if (reqFeat < 0 || CheckFeatureUnlockedOrToast((FeatureId)reqFeat))
                        {
                            var kind = (DrawerKind)drawerId;
                            _drawerHost?.PrepareExactTabForDrawer(kind, subTab);
                            _router?.OpenDrawer(kind);
                        }
                    }
                    else
                    {
                        TriggerForgeFeed($"当前主线：{q.Title}（自动战斗推进中）");
                    }
                }
            });

            // 最左侧紧凑战报气泡章（56×56 达标热区，x=5..61 留安全缝距主线框）
            var chatBtn = UiTokens.MakeRect("ChatBubbleBtn", questStrip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5f, 1f), new Vector2(56f, 56f));
            chatBtn.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(chatBtn, UiTokens.UiSprite("ui_chat_btn"), Color.white, true, Image.Type.Simple).preserveAspect = true;
            chatBtn.gameObject.AddComponent<UiPressScale>();
            chatBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.OpenChronicleLogModal();
            });

            // 右侧 2 枚舒展成长纹章（演武场已迁入底栏第 5 格，右侧仅留头衔境界 + 世界之树，疏朗不拥挤！）
            BuildHeraldicBadge(questStrip, "RealmBadge", 766f, 156f, 108f, 62f, false, "badge_realm", "头衔", FeatureRegistry.GetShortLockTag(FeatureId.Realm), out _txtRealmBadge, out _realmCrest, out _realmBadgeDot, out _, out _realmLock, out _, () =>
            {
                if (!CheckFeatureUnlockedOrToast(FeatureId.Realm)) return;
                ProceduralSfx.I?.Play("click", 0.5f);
                _router?.ToggleDrawer(DrawerKind.Realm);
            });

            BuildHeraldicBadge(questStrip, "WorldTreeBadge", 960f, 168f, 112f, 68f, true, "badge_worldtree", "树 Lv.1", FeatureRegistry.GetShortLockTag(FeatureId.Furnace), out _txtTreeLvBadge, out _treeCrest, out _treeBadgeDot, out _treeBadgeGlow, out _treeLock, out _worldTreeBadgeRt, () =>
            {
                if (!CheckFeatureUnlockedOrToast(FeatureId.Furnace)) return;
                ProceduralSfx.I?.Play("click", 0.55f);
                _router?.ToggleDrawer(DrawerKind.WorldTree);
            });
            if (_txtTreeLvBadge != null)
            {
                _txtTreeLvBadge.color = ArtLib.Hex("FFE97A");
                _txtTreeLvBadge.fontSize = 26;
            }

            // ----- E. 雕刻古木石砖 6+1 满宽底部主导航栏（高 172px：6 大殿堂卡 136×150 图标 88px 28px 大字 + 中央魂晶能量核心，彻底消除底栏空隙！） -----
            var dock = UiTokens.MakeRect("BottomDock", bottom, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 172f));
            dock.pivot = new Vector2(0.5f, 0f);
            _bottomDockRt = dock;
            UiTokens.AddImage(dock, UiTokens.UiSprite("ui_dock_bg", ArtLib.WhiteRect), Color.white, false, Image.Type.Sliced);

            // 顶缘雕刻石砖分隔带
            var dockStone = UiTokens.MakeStoneTrim(dock, "DockStoneTrim", new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, 16f);
            dockStone.rectTransform.pivot = new Vector2(0.5f, 1f);

            // 6 枚大号满宽主殿堂导航卡（已移除纯单机假仙盟，演武场对称补位第 5 格，全部 6 格均为真实玩法殿堂！）
            string[] navNames = { "宗门", "剑灵", "武学", "秘境", "演武", "坊市" };
            string[] navIconKeys = { "nav_sect", "nav_spirit", "nav_martial", "nav_dungeon", "badge_arena", "nav_shop" };
            FeatureId[] navFeatures = { FeatureId.SectHall, FeatureId.SpiritCabinet, FeatureId.MartialHall, FeatureId.Dungeon, FeatureId.Arena, FeatureId.Shop };
            DrawerKind[] navKinds = { DrawerKind.Sect, DrawerKind.Spirit, DrawerKind.Martial, DrawerKind.Dungeon, DrawerKind.Arena, DrawerKind.Shop };
            float[] navXs = { 74f, 214f, 354f, 726f, 866f, 1006f };

            for (int i = 0; i < 6; i++)
            {
                var kind = navKinds[i];
                var feat = navFeatures[i];
                var btnRt = UiTokens.MakeRect($"Nav_{navNames[i]}", dock, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(navXs[i], 82f), new Vector2(136f, 150f));
                btnRt.pivot = new Vector2(0.5f, 0.5f);
                _navBtnRts[i] = btnRt;
                if (i == 2) _martialNavRt = btnRt;
                UiTokens.AddImage(btnRt, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);

                // 古铜微浮雕独立按钮槽底：清晰界定大号可交互热区
                var tileRt = UiTokens.MakeStretch("TileBg", btnRt, 2f, 4f, 2f, 6f);
                _navTileBgs[i] = UiTokens.AddImage(tileRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.28f, 0.21f, 0.15f, 0.84f));

                var glowRt = UiTokens.MakeRect("ActiveGlow", btnRt, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(136f, 136f));
                _navGlows[i] = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.78f, 0.25f, 0f), false, Image.Type.Simple);

                _navIcons[i] = UiTokens.AddIcon(btnRt, "Icon", UiTokens.UiSprite(navIconKeys[i]), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(84f, 84f));
                _navLabels[i] = UiTokens.AddText(
                    UiTokens.MakeRect("Label", btnRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(132f, 40f)),
                    navNames[i], 30, ArtLib.Hex("FFF3D6"), TextAnchor.MiddleCenter, true, true);
                _navDots[i] = UiTokens.MakeRedDot(btnRt, new Vector2(-8f, -10f), 24f);
                _navLocks[i] = BuildLockPill(btnRt, FeatureRegistry.GetShortLockTag(feat), new Vector2(0f, 18f));

                btnRt.gameObject.AddComponent<UiPressScale>();
                btnRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    if (!CheckFeatureUnlockedOrToast(feat)) return;
                    ProceduralSfx.I?.Play("click", 0.5f);
                    if (_router != null && _router.CurrentDrawer != kind)
                        _drawerHost?.PrepareSmartTabForDrawer(kind);
                    _router?.ToggleDrawer(kind);
                });
            }

            // 中央核心锚点：【魂晶】战斗爆装能量核心（236×236 与两侧大钮严密对齐零重叠，27px 清晰魂晶读数！）
            var altarRoot = UiTokens.MakeRect("SoulCrystalAltar", dock, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 140f), new Vector2(236f, 236f));
            altarRoot.pivot = new Vector2(0.5f, 0.5f);
            _soulOrbRt = altarRoot;

            var glowOrb = UiTokens.MakeRect("SoulGlow", altarRoot, new Vector2(0.5f, 0.495f), new Vector2(0.5f, 0.495f), Vector2.zero, new Vector2(166f, 166f));
            _soulGlowImg = UiTokens.AddImage(glowOrb, ArtLib.CircleSoft, new Color(0.42f, 0.56f, 1f, 0.55f), false, Image.Type.Simple);

            var burstRt = UiTokens.MakeRect("SoulBurstRing", altarRoot, new Vector2(0.5f, 0.495f), new Vector2(0.5f, 0.495f), Vector2.zero, new Vector2(126f, 126f));
            _soulOrbBurstRing = UiTokens.AddImage(burstRt, ArtLib.CircleRing, new Color(0.62f, 0.90f, 1f, 0f), false, Image.Type.Simple);

            var orbMask = UiTokens.MakeRect("SoulOrbMask", altarRoot, new Vector2(0.5f, 0.495f), new Vector2(0.5f, 0.495f), Vector2.zero, new Vector2(114f, 114f));
            UiTokens.AddImage(orbMask, ArtLib.CircleSoft, Color.white, false, Image.Type.Simple);
            orbMask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            var orbSpin = UiTokens.MakeRect("SoulOrbSpin", orbMask, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f));
            _soulOrbSpinRt = orbSpin;
            UiTokens.AddIcon(orbSpin, "Orb", UiTokens.UiSprite("ui_soul_crystal_orb"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120f, 120f));

            // 雕龙云纹石金底座框叠加在球外缘（中央镂空金环完美框住魂晶球！）
            UiTokens.AddImage(UiTokens.MakeStretch("Pedestal", altarRoot), UiTokens.UiSprite("ui_furnace_pedestal"), Color.white, true, Image.Type.Simple).preserveAspect = true;
            _soulNavDot = UiTokens.MakeRedDot(altarRoot, new Vector2(-28f, -24f), 26f);

            // 底座正下方魂晶能量铭牌（216×54、28px 清晰显示「N · ×M / 省石 / 补给」，严守与两侧导航零重叠与 >=26px 底线！）
            var cntPill = UiTokens.MakeRect("SoulCountPill", altarRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, -2f), new Vector2(216f, 54f));
            cntPill.pivot = new Vector2(0.5f, 0f);
            _soulPillBg = UiTokens.AddImage(cntPill, UiTokens.UiSprite("ui_bar_frame"), new Color(0.24f, 0.17f, 0.12f, 0.96f));
            UiTokens.AddIcon(cntPill, "PillSoulIc", UiTokens.UiSprite("ic_soul"), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(32f, 32f));
            var cntTxtRt = UiTokens.MakeRect("SoulCount", cntPill, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(21f, 0f), new Vector2(-46f, 42f));
            _txtSoulCount = UiTokens.AddText(
                cntTxtRt,
                "8 · ×1", 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true, false);
            _soulCountOutline = _txtSoulCount.GetComponent<Outline>();

            altarRoot.gameObject.AddComponent<UiPressScale>();
            altarRoot.gameObject.AddComponent<Button>().onClick.AddListener(OnClickSoulCrystalOrb);

            // 子殿堂态中央返回按钮：【返回战斗】（186×150、28px 大字！）
            var retBtn = UiTokens.MakeRect("ReturnBattleDockBtn", dock, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 82f), new Vector2(186f, 150f));
            retBtn.pivot = new Vector2(0.5f, 0.5f);
            _returnBattleRt = retBtn;
            UiTokens.AddImage(retBtn, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);
            var retGlow = UiTokens.MakeRect("RetGlow", retBtn, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(126f, 126f));
            UiTokens.AddImage(retGlow, ArtLib.CircleSoft, new Color(1f, 0.78f, 0.28f, 0.48f), false, Image.Type.Simple);
            var retSock = UiTokens.MakeRect("RetSocket", retBtn, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(98f, 98f));
            UiTokens.AddImage(retSock, UiTokens.UiSprite("ui_skill_socket"), Color.white, false, Image.Type.Simple);
            UiTokens.AddIcon(retSock, "Swd", UiTokens.UiSprite("ic_power_swords"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            UiTokens.AddText(
                UiTokens.MakeRect("Label", retBtn, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(174f, 40f)),
                "返回战斗", 28, ArtLib.Hex("FFE67C"), TextAnchor.MiddleCenter, true, true);
            retBtn.gameObject.AddComponent<UiPressScale>();
            retBtn.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.HideSubModal();
                _router?.CloseDrawer();
            });
            retBtn.gameObject.SetActive(false);
        }

        // ==================== 3.5 微创新 #2A：墨火剑意 · 一指斩天悬空大招章 ====================

        void BuildSwordIntentWidget(RectTransform root)
        {
            var rt = UiTokens.MakeRect("SwordIntentBtn", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 1212f), new Vector2(142f, 166f));
            rt.pivot = new Vector2(1f, 0f);
            _swordIntentRt = rt;

            var glowRt = UiTokens.MakeRect("IntentGlow", rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -59f), new Vector2(142f, 142f));
            glowRt.pivot = new Vector2(0.5f, 0.5f);
            _swordIntentGlow = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.56f, 0.14f, 0f), false, Image.Type.Simple);

            var sockRt = UiTokens.MakeRect("IntentSocket", rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(114f, 114f));
            sockRt.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(sockRt, UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);

            // 径向 360° 墨火剑意蓄能光环
            var fillRt = UiTokens.MakeRect("IntentFill", sockRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(106f, 106f));
            _swordIntentFill = UiTokens.AddImage(fillRt, ArtLib.CircleRing, ArtLib.Hex("FF9E2C"), false, Image.Type.Filled);
            _swordIntentFill.fillMethod = Image.FillMethod.Radial360;
            _swordIntentFill.fillOrigin = (int)Image.Origin360.Top;
            _swordIntentFill.fillClockwise = true;
            _swordIntentFill.fillAmount = 0f;

            _swordIntentIcon = UiTokens.AddIcon(sockRt, "IntentIcon", UiTokens.UiSprite("ic_power_swords"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));

            var pillRt = UiTokens.MakeRect("IntentPill", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(142f, 40f));
            pillRt.pivot = new Vector2(0.5f, 0f);
            _swordIntentPillBg = UiTokens.AddImage(pillRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.22f, 0.14f, 0.10f, 0.94f), true);
            _txtSwordIntent = UiTokens.AddText(pillRt, "剑意 0%", 26, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);

            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(OnClickSwordIntentUltimate);
            rt.gameObject.SetActive(false);
        }

        void BuildLiveSkillTrialBanner(RectTransform root)
        {
            var bar = UiTokens.MakeRect("LiveSkillTrialBanner", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(1012f, 88f));
            bar.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(bar, UiTokens.UiSprite("ui_bar_frame"), new Color(0.14f, 0.10f, 0.08f, 0.96f), true);
            UiTokens.AddImage(UiTokens.MakeStretch("Inner", bar, 4f, 4f, 4f, 4f), ArtLib.WhiteRect, new Color(0.24f, 0.16f, 0.09f, 0.92f), false);

            var ic = UiTokens.AddIcon(bar, "TrialIc", ArtLib.Load("Icons/ic_skill_trial") ?? UiTokens.UiSprite("nav_martial"),
                new Vector2(0f, 0.5f), new Vector2(46f, 0f), new Vector2(64f, 64f));
            ic.preserveAspect = true;

            var txtRt = UiTokens.MakeRect("TrialTxt", bar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(520f, 62f));
            txtRt.pivot = new Vector2(0f, 0.5f);
            _txtTrialBanner = UiTokens.AddText(txtRt, "实机试招中...", 28, ArtLib.Hex("FFE98A"), TextAnchor.MiddleLeft, true, true);
            _txtTrialBanner.verticalOverflow = VerticalWrapMode.Truncate;

            // 「再放一次」按钮（显式 raycast=true，0 消耗无限爽放！）
            var replayRt = UiTokens.MakeRect("TrialReplayBtn", bar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-216f, 0f), new Vector2(168f, 62f));
            replayRt.pivot = new Vector2(1f, 0.5f);
            UiTokens.AddImage(replayRt, UiTokens.UiSprite("ui_btn_jade"), Color.white, true);
            UiTokens.AddText(replayRt, "再放一次", 26, Color.white, TextAnchor.MiddleCenter, true, true);
            replayRt.gameObject.AddComponent<UiPressScale>();
            replayRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_trialBookId >= 0)
                    StartLiveSkillTrial(_trialBookId, _trialRuneIdx, _trialReturnTab);
            });

            // 「返回武学殿」按钮（显式 raycast=true）
            var backRt = UiTokens.MakeRect("TrialBackBtn", bar, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(186f, 62f));
            backRt.pivot = new Vector2(1f, 0.5f);
            UiTokens.AddImage(backRt, UiTokens.UiSprite("ui_btn_gold"), Color.white, true);
            UiTokens.AddText(backRt, "返回武学殿", 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
            backRt.gameObject.AddComponent<UiPressScale>();
            backRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.52f);
                ShadowForge.Platform.Haptics.Light();
                _trialBannerTimer = 0f;
                if (_trialBannerGo != null) _trialBannerGo.SetActive(false);
                _drawerHost?.PrepareExactTabForDrawer(DrawerKind.Martial, _trialReturnTab);
                _router?.OpenDrawer(DrawerKind.Martial);
            });

            _trialBannerGo = bar.gameObject;
            _trialBannerGo.SetActive(false);
        }

        void OnClickSwordIntentUltimate()
        {
            if (_sim == null) return;
            if (_sim.IsSwordIntentReady)
            {
                bool cast = _session != null
                    ? _session.TryCastSwordIntentUltimate(manualTap: true)
                    : _sim.TryCastSwordIntentUltimate(manualTap: true);
                if (cast)
                {
                    ShadowForge.Platform.Haptics.Medium();
                    RefreshAll(true);
                    return;
                }
                ProceduralSfx.I?.Play("click", 0.48f);
                TriggerForgeFeed("妖魔赶来瞬间即可释放【墨火斩天】！");
                return;
            }
            int pct = Mathf.FloorToInt(Mathf.Clamp01(_sim.SwordIntent / BattleSim.SwordIntentMax) * 100f);
            ProceduralSfx.I?.Play("click", 0.45f);
            TriggerForgeFeed($"墨火剑意蓄能 {pct}%（普攻/暴击/放技攒满，手点斩天享×1.25爆发！）");
        }

        // ==================== 3.6 微创新 #1：墨火奇遇悬空事件章 ====================

        void BuildEncounterWidget(RectTransform root)
        {
            var rt = UiTokens.MakeRect("EncounterBtn", root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 1394f), new Vector2(142f, 166f));
            rt.pivot = new Vector2(1f, 0f);
            _encounterRt = rt;

            var glowRt = UiTokens.MakeRect("EncGlow", rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -59f), new Vector2(144f, 144f));
            glowRt.pivot = new Vector2(0.5f, 0.5f);
            _encounterGlow = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.80f, 0.24f, 0.55f), false, Image.Type.Simple);

            var sockRt = UiTokens.MakeRect("EncSocket", rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(114f, 114f));
            sockRt.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(sockRt, UiTokens.UiSprite("ui_skill_socket"), Color.white, true, Image.Type.Simple);

            _encounterIcon = UiTokens.AddIcon(sockRt, "EncIcon", UiTokens.UiSprite("ic_encounter_pig") ?? UiTokens.UiSprite("ic_chest_gold"),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78f, 78f));

            var pillRt = UiTokens.MakeRect("EncPill", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(142f, 40f));
            pillRt.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(pillRt, UiTokens.UiSprite("ui_bar_frame"), new Color(0.68f, 0.20f, 0.08f, 0.96f), true);
            _txtEncounterLbl = UiTokens.AddText(pillRt, "金猪 35s", 26, ArtLib.Hex("FFF9C8"), TextAnchor.MiddleCenter, true, true);

            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("loot", 0.72f);
                ShadowForge.Platform.Haptics.Light();
                _drawerHost?.OpenInkEncounterModal();
            });
            rt.gameObject.SetActive(false);
        }

        void OnClickSoulCrystalOrb()
        {
            if (_session == null) return;
            // 若当前处于任意子殿堂/弹窗，点击底栏中央仅关闭页面返回主战斗！
            if (_router != null && _router.CurrentDrawer != DrawerKind.None)
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _drawerHost?.HideSubModal();
                _router.CloseDrawer();
                return;
            }
            // 1:1 复刻《无尽宝藏》：主界面点击底部中央【魂晶】大球 = 立刻消耗魂晶挥剑放技能！
            // 仅当主线刷怪魂晶归 0 时，点击大球弹出极简《补充魂晶》窗一键免费补 +100！
            if (_session.TryTriggerOrbSkill(out int spent, out bool outOfSoul, out bool noEnemy))
            {
                _soulOrbPunchTimer = 0.28f;
                _soulOrbBurstTimer = 0.28f;
                ShadowForge.Platform.Haptics.Light();
                RefreshAll(true);
                return;
            }
            if (outOfSoul)
            {
                ProceduralSfx.I?.Play("click", 0.52f);
                ShadowForge.Platform.Haptics.Light();
                _soulOrbPunchTimer = 0.20f;
                _router?.OpenDrawer(DrawerKind.SoulAltar);
                return;
            }
            if (noEnemy)
            {
                ProceduralSfx.I?.Play("click", 0.42f);
                ShadowForge.Platform.Haptics.Light();
                _soulOrbPunchTimer = 0.16f;
                TriggerForgeFeed("妖魔正在赶来，靠近即刻挥剑放技能！");
                return;
            }
            // 极速连点 0.24s 冷却间隔内依然给予轻触弹性脉冲与声效，绝不让拇指连点感像点在死按钮上！
            ProceduralSfx.I?.Play("click", 0.36f);
            _soulOrbPunchTimer = 0.14f;
            _soulOrbBurstTimer = 0.16f;
        }

        void BuildHeraldicBadge(RectTransform parent, string name, float x, float width, float height, float iconSize, bool highlightGoldRim,
            string iconKey, string label, string lockTag,
            out Text outLabel, out Image outCrest, out Image outDot, out Image outGlow, out GameObject outLock, out RectTransform outRt, Action onClick)
        {
            // 古铜立体浮雕按钮卡座（支持 Tier 2.5 世界之树 124×98 与 Tier 3 次级徽章 98×86 清晰尺寸分层！）
            var rt = UiTokens.MakeRect(name, parent, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(x, 1f), new Vector2(width, height));
            rt.pivot = new Vector2(0.5f, 0.5f);
            outRt = rt;
            Color frameCol = highlightGoldRim ? new Color(0.56f, 0.40f, 0.18f, 0.96f) : new Color(0.25f, 0.18f, 0.13f, 0.90f);
            UiTokens.AddImage(rt, UiTokens.UiSprite("ui_bar_frame"), frameCol, true);
            UiTokens.AddImage(UiTokens.MakeStretch("InBg", rt, 4f, 4f, 4f, 4f), ArtLib.WhiteRect, new Color(0.15f, 0.11f, 0.08f, 0.78f));

            var glowRt = UiTokens.MakeRect("Glow", rt, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(width * 0.90f, width * 0.90f));
            outGlow = UiTokens.AddImage(glowRt, ArtLib.CircleSoft, new Color(1f, 0.72f, 0.22f, 0f), false, Image.Type.Simple);

            outCrest = UiTokens.AddIcon(rt, "Crest", UiTokens.UiSprite(iconKey), new Vector2(0.5f, 1f), new Vector2(0f, -5f), new Vector2(iconSize - 2f, iconSize - 2f));
            outLabel = UiTokens.AddText(
                UiTokens.MakeRect("Lbl", rt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(width - 4f, 34f)),
                label, 26, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);
            outDot = UiTokens.MakeRedDot(rt, new Vector2(-4f, -4f), 22f);
            // 解锁条件标稳居上半图标区，绝不压盖底部名称！
            outLock = BuildLockPill(rt, lockTag, new Vector2(0f, 16f));

            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
        }

        static GameObject BuildLockPill(RectTransform parent, string hintText, Vector2 offset)
        {
            var pill = UiTokens.MakeRect("LockPill", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), offset, new Vector2(110f, 40f));
            UiTokens.AddImage(pill, UiTokens.UiSprite("ui_bar_frame"), new Color(0.10f, 0.08f, 0.06f, 0.94f));
            UiTokens.AddText(pill, hintText, 26, ArtLib.Hex("E8D5B0"), TextAnchor.MiddleCenter, true, true);
            pill.gameObject.SetActive(false);
            return pill.gameObject;
        }

        bool CheckFeatureUnlockedOrToast(FeatureId id)
        {
            if (_session != null && _session.IsFeatureDisabledRemotely(id))
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                var d = FeatureRegistry.Get(id);
                TriggerForgeFeed($"【{d.Name}】正在临时维护中，请稍后再试");
                return false;
            }
            if (_session == null || _session.IsFeatureUnlocked(id)) return true;
            ProceduralSfx.I?.Play("click", 0.45f);
            GameSession.GetFeatureDetailInfo(id, out string nm, out string hint, out _, out string b1, out _, out _);
            TriggerForgeFeed($"【{nm}】{hint}解锁：{b1}");
            return false;
        }

        void BuildFtueGuideOverlay(RectTransform root)
        {
            // 1. 非阻塞流光引导层（全屏零拦截；采用外沿四边镂空鎏金聚焦框，包裹目标外缘永不压盖按钮文字！）
            _ftueGuideRoot = UiTokens.MakeStretch("FtueGuide", root);
            var cg = _ftueGuideRoot.gameObject.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            _ftueRingRt = UiTokens.MakeRect("GuideFrame", _ftueGuideRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(128f, 128f));
            Color goldEdge = ArtLib.Hex("FFE252");
            var edgeT = UiTokens.MakeRect("EdgeTop", _ftueRingRt, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 5f));
            edgeT.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(edgeT, ArtLib.WhiteRect, goldEdge, false);
            var edgeB = UiTokens.MakeRect("EdgeBot", _ftueRingRt, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 5f));
            edgeB.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(edgeB, ArtLib.WhiteRect, goldEdge, false);
            var edgeL = UiTokens.MakeRect("EdgeLeft", _ftueRingRt, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(5f, 0f));
            edgeL.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(edgeL, ArtLib.WhiteRect, goldEdge, false);
            var edgeR = UiTokens.MakeRect("EdgeRight", _ftueRingRt, new Vector2(1f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(5f, 0f));
            edgeR.pivot = new Vector2(1f, 0.5f);
            UiTokens.AddImage(edgeR, ArtLib.WhiteRect, goldEdge, false);

            _ftueArrowRt = UiTokens.MakeRect("Arrow", _ftueGuideRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 32f));
            UiTokens.AddText(_ftueArrowRt, "▼", 26, goldEdge, TextAnchor.MiddleCenter, true, true);
            _ftueArrowRt.gameObject.SetActive(false);

            _ftuePillRt = UiTokens.MakeRect("TipPill", _ftueGuideRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 856f), new Vector2(780f, 64f));
            _ftuePillRt.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(_ftuePillRt, UiTokens.UiSprite("ui_wood_header"), new Color(0.18f, 0.12f, 0.08f, 0.96f));
            _ftueGuideTxt = UiTokens.AddText(UiTokens.MakeStretch("Txt", _ftuePillRt, 32f, 6f, 32f, 6f),
                "点击魂晶原地爆神装！", 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
            _ftueGuideTxt.verticalOverflow = VerticalWrapMode.Truncate;
            _ftueGuideRoot.gameObject.SetActive(false);

            // 2. 新功能解锁 · 能力展示卡（清晰交代“能干什么 + 有什么收益 + 一键前往体验”，自动收起不阻断挂机！）
            _unlockBannerRt = UiTokens.MakeRect("FeatureUnlockBanner", root, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(960f, 470f));
            _unlockBannerCg = _unlockBannerRt.gameObject.AddComponent<CanvasGroup>();
            _unlockBannerCg.blocksRaycasts = true;
            _unlockBannerCg.interactable = true;

            _unlockRaysRt = UiTokens.MakeRect("Rays", _unlockBannerRt, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(540f, 540f));
            UiTokens.AddImage(_unlockRaysRt, UiTokens.UiSprite("ui_rayburst"), new Color(1f, 0.86f, 0.36f, 0.46f), false, Image.Type.Simple);

            var card = UiTokens.MakeRect("Card", _unlockBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(944f, 436f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var hdr = UiTokens.MakeRect("UnlockHdr", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 84f));
            hdr.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtUnlockTitle = UiTokens.AddText(hdr, "★ 解锁新功能 · 世界之树 ★", 38, ArtLib.Hex("FFE98A"), TextAnchor.MiddleCenter, true, true);

            var icBox = UiTokens.MakeRect("IconBox", card, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -112f), new Vector2(124f, 124f));
            icBox.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(icBox, UiTokens.UiSprite("ui_slot_equipped"), ArtLib.Hex("F2C864"));
            _unlockIcon = UiTokens.AddIcon(icBox, "FeatIc", UiTokens.UiSprite("badge_worldtree"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));

            var b1Rt = UiTokens.MakeRect("Bullet1", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(180f, -104f), new Vector2(-210f, 78f));
            b1Rt.pivot = new Vector2(0f, 1f);
            _txtUnlockDesc = UiTokens.AddText(b1Rt, "· 升级世界之树，永久提升高阶神装掉率", 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            _txtUnlockDesc.lineSpacing = 1.18f;

            var b2Rt = UiTokens.MakeRect("Bullet2", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(180f, -190f), new Vector2(-210f, 78f));
            b2Rt.pivot = new Vector2(0f, 1f);
            _txtUnlockBullet2 = UiTokens.AddText(b2Rt, "· 升阶冷却可用加速符或免费视频缩短", 26, ArtLib.Hex("5B432C"), TextAnchor.MiddleLeft, false, false);
            _txtUnlockBullet2.lineSpacing = 1.18f;

            UiTokens.MakeComicButton(card, "DismissUnlockBtn", new Vector2(0.5f, 0f), new Vector2(-196f, 28f), new Vector2(336f, 88f),
                "稍 后 再 看", UiBtnStyle.Stone, 32, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    _unlockBannerTimer = 0f;
                    _unlockBannerRt.gameObject.SetActive(false);
                    RefreshLootModal();
                });

            UiTokens.MakeComicButton(card, "GoUnlockBtn", new Vector2(0.5f, 0f), new Vector2(196f, 28f), new Vector2(356f, 88f),
                "前 往 体 验", UiBtnStyle.Gold, 34, () =>
                {
                    ProceduralSfx.I?.Play("levelup", 0.65f);
                    var target = _unlockTargetDrawer;
                    _unlockBannerTimer = 0f;
                    _unlockBannerRt.gameObject.SetActive(false);
                    if (target != DrawerKind.None)
                    {
                        _drawerHost?.PrepareSmartTabForDrawer(target);
                        _router?.OpenDrawer(target);
                    }
                    else
                    {
                        RefreshLootModal();
                    }
                });
            _unlockBannerRt.gameObject.SetActive(false);
        }

    }
}
