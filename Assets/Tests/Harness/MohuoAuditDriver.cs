#if STUDIO_TEST_HARNESS
using System.Collections;
using System.Collections.Generic;
using ShadowForge;
using ShadowForge.Platform;
using ShadowForge.Sim;
using ShadowForge.UI;
using Studio.TestHarness;
using UnityEngine;
using UnityEngine.UI;

namespace Mohuo.TestHarness
{
    /// <summary>
    /// 《刷宝大侠》（code_4 / mohuo）行业顶级 v2.2 全维度审美 + 体验 + 角色纸娃娃一致性 + 交互流闭环 TDD 体检驱动：
    /// - 仅在命令行携带 `-studio-audit <outDir>` 且编译宏 `STUDIO_TEST_HARNESS` 开启时挂载；
    /// - 正式包 / 微信小游戏包 0 字节污染；
    /// - 42 项 100% 全界面/全子页签/全弹窗/全头盔 T1~T5 贴合/极端词缀压力/武学引导点击穿透闭环体检！
    /// </summary>
    public sealed class MohuoAuditDriver : IAestheticAuditDriver
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachIfAuditMode()
        {
            if (!DualResAuditRunner.HasCliAuditFlag(out string outDir, out string profile, out bool capsule))
                return;
            DualResAuditRunner.StartAudit(new MohuoAuditDriver(), outDir, profile, capsule);
        }

        public string ProjectName => "刷宝大侠 (code_4)";
        public float DesignWidth => PortraitViewport.DesignW;
        public float DesignHeight => PortraitViewport.DesignH;

        public ArtStyleProfile GetArtStyleProfile() => new ArtStyleProfile
        {
            styleName = "ink_wash_wuxia_parchment",
            description = "东方水墨武侠 × 古木羊皮卷质感：远山青岚微灰、前景墨火冷暖撞色、禁止大面积纯白刺眼块或霓虹荧光过曝。",
            maxPureWhiteRatio = 0.14f,
            maxNeonGlareRatio = 0.08f,
            minStageLuminanceSpan = 0.36f,
            minStageFigureGroundSep = 0.06f,
            enforceTextContrast = true,
            minReadableFontDesignPx = 26f,
        };

        public IEnumerator WaitUntilGameReady()
        {
            int guard = 0;
            while ((GameApp.I == null || GameApp.I.AuditSession == null || GameApp.I.AuditHud == null || PortraitViewport.PhoneRoot == null) && guard < 180)
            {
                guard++;
                yield return null;
            }
            for (int i = 0; i < 6; i++) yield return null;
        }

        public RectTransform ResolvePhoneRoot() => PortraitViewport.PhoneRoot;

        public void ConfigureResolutionProfile(string profileName, bool simulateCapsule, float simulatedCapsuleBottomPx)
        {
            float bottomSafePx = simulateCapsule ? Screen.height * 0.028f : 0f;
            PortraitViewport.SetSimulatedSafeInsets(simulateCapsule ? simulatedCapsuleBottomPx : 0f, bottomSafePx);
        }

        private GameSession Session => GameApp.I.AuditSession;
        private BattleSim Sim => GameApp.I.AuditSim;
        private BattleHudView Hud => GameApp.I.AuditHud;
        private BattleStageView Stage => GameApp.I.AuditStage;
        private LoadingOverlayView Loading => GameApp.I.AuditLoading;
        private Camera WorldCam => GameApp.I.AuditCam;

        private bool _martialGuideWasVisibleBeforeClick;
        private string _martialGuideTipBeforeClick = "";

        private void ClearLootPopups()
        {
            if (Sim == null) return;
            while (Sim.ActiveModalLoot != null) Sim.ConfirmSalvageActive();
            Sim.PendingLoot.Clear();
        }

        private List<RigAttachmentSpec> BuildHelmetRigCheck(int tier)
        {
            var list = new List<RigAttachmentSpec>();
            if (Stage == null || Stage.Hero == null || WorldCam == null) return list;
            string kind = tier == 1 ? "headband" : (tier >= 4 ? "helmet_full" : "hat");
            list.Add(new RigAttachmentSpec
            {
                Name = $"hero_helmet_t{tier}",
                AttachmentKind = kind,
                HostRenderer = Stage.Hero.AuditHeadSr,
                PartRenderer = Stage.Hero.AuditHelmetSr,
                WorldCamera = WorldCam,
                MaxHorizCenterOffsetRatio = tier == 1 ? 0.34f : 0.24f,
                MaxFrontOverhangRatio = tier == 3 ? 0.44f : 0.16f,
                CheckNoHairClip = tier >= 3,
                CheckNoWhiteArtifact = true,
            });
            return list;
        }

        private void PrepareMidgameUnlockedState()
        {
            Session.UnlockAllFeaturesForInspect();
            Session.Profile.CurrentQuestIndex = 10;
            Sim.AutoEquipBetter = true;
            Sim.AutoSalvageWorse = true;
            Sim.DebugEquipFullSet(4);
            for (int i = 0; i < 12; i++)
                Session.Profile.SlotEnhanceLevels[i] = i == 0 ? 15 : (4 + i);
            Session.AddCurrency(CurrencyType.Gold, 6500);
            Session.AddCurrency(CurrencyType.ArcaneDust, 1800);
            Session.AddCurrency(CurrencyType.SoulStone, 28);
            Session.AddCurrency(CurrencyType.Jade, 680);
            Session.AddCurrency(CurrencyType.TalentScroll, 45);
            Session.AddCurrency(CurrencyType.EnhanceStone, 24);
            Session.AddCurrency(CurrencyType.SummonTicket, 10);
            Session.TrySummonSpirit(true, out _);
            Session.OneKeyUpgradeActiveSpec();
            Session.TryEngraveRunes(true, false, out _);
            Session.TryExploreCavern(true, out _, out _);
            Session.TryRefillCavernStamina(true);
            Session.TryPolishCrystal(0, true, out _, out _);
            Session.TryPolishCrystal(1, true, out _, out _);
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Hud.RefreshAll(true);
        }

        public IReadOnlyList<AuditScenario> BuildScenarios() => new List<AuditScenario>
        {
            // 00. 独立唯一启动 Loading 界面（严格校验无重叠、48字忠告、CADPA 12+、底部进度条清晰）
            new AuditScenario
            {
                Id = "00_loading_screen",
                Label = "启动加载界面（唯一封面）",
                IsLoadingScreen = true,
                SettleFrames = 6,
                ExtraWaitSec = 0.08f,
                EnterRoutine = () => EnterLoadingScreen(),
                ExitRoutine = () => ExitLoadingScreen(),
            },
            // 01. 新手首屏（严格检查首 3 秒视觉洁净度、红点克制、魂晶已纳入顶部主资源组、点击魂晶零弹窗、战斗舞台动态活力与层次）
            new AuditScenario
            {
                Id = "01_ftue_start",
                Label = "新手首屏（0秒进场）",
                IsGameplayStage = true,
                IsFtueStart = true,
                CheckMotionVitality = true,
                SettleFrames = 10,
                ExtraWaitSec = 0.22f,
                EnterRoutine = () => ResetHudToCleanMain(),
                VerifyFlowContract = () => VerifyMainHudSoulCrystalContract(),
            },
            // 02a~02e. 全 5 阶头盔/帽子穿戴纸娃娃一致性全覆盖体检（T1红抹额 / T2白羽冠 / T3玄竹斗笠 / T4炎龙盔 / T5紫金翼盔）
            new AuditScenario
            {
                Id = "02a_hero_helm_t1",
                Label = "角色换装·T1红抹额贴合",
                IsGameplayStage = true,
                SettleFrames = 8,
                ExtraWaitSec = 0.12f,
                EnterRoutine = () => EnterHeroTierShowcase(1),
                ResolveRigChecks = () => BuildHelmetRigCheck(1),
            },
            new AuditScenario
            {
                Id = "02b_hero_helm_t2",
                Label = "角色换装·T2银甲白羽冠贴合",
                IsGameplayStage = true,
                SettleFrames = 8,
                ExtraWaitSec = 0.12f,
                EnterRoutine = () => EnterHeroTierShowcase(2),
                ResolveRigChecks = () => BuildHelmetRigCheck(2),
            },
            new AuditScenario
            {
                Id = "02c_hero_helm_t3",
                Label = "角色换装·T3玄竹黑斗笠贴合",
                IsGameplayStage = true,
                SettleFrames = 8,
                ExtraWaitSec = 0.12f,
                EnterRoutine = () => EnterHeroTierShowcase(3),
                ResolveRigChecks = () => BuildHelmetRigCheck(3),
            },
            new AuditScenario
            {
                Id = "02d_hero_helm_t4",
                Label = "角色换装·T4赤焰炎龙盔与攻击跟脚贴合",
                IsGameplayStage = true,
                CheckMotionVitality = true,
                SettleFrames = 10,
                ExtraWaitSec = 0.25f,
                EnterRoutine = () => EnterMainBattleWithLiveOps(4),
                ResolveRigChecks = () => BuildHelmetRigCheck(4),
                VerifyFlowContract = () => VerifyHeroBootsCoaxialInAttack(),
            },
            new AuditScenario
            {
                Id = "02e_hero_helm_t5",
                Label = "角色换装·T5太古紫金翼盔贴合",
                IsGameplayStage = true,
                SettleFrames = 8,
                ExtraWaitSec = 0.12f,
                EnterRoutine = () => EnterHeroTierShowcase(5),
                ResolveRigChecks = () => BuildHelmetRigCheck(5),
            },
            // 03. 战力飙升横幅 + 顶部大数货币（万/亿）中文单位完整展示防撞压力测试
            new AuditScenario
            {
                Id = "03_power_surge_banner",
                Label = "战力飙升与顶部大数单位防撞体检",
                IsGameplayStage = true,
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterPowerSurgeBannerTest(),
                VerifyFlowContract = () => VerifyBigCurrencyUnitsContract(),
                ExitRoutine = () => ExitPowerSurgeBannerTest(),
            },
            // 03b. 微创新 #1【墨火奇遇】主界面浮章 + 满能剑意大招同屏防撞验收
            new AuditScenario
            {
                Id = "03b_ink_encounter_hud",
                Label = "墨火奇遇浮章与剑意大招同屏防撞",
                IsGameplayStage = true,
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterInkEncounterHudPreview(),
                ExitRoutine = () => ExitInkEncounterPreview(),
            },
            // 03c. 微创新 #1【墨火奇遇】招财金猪 5 连拍交互弹窗验收
            new AuditScenario
            {
                Id = "03c_ink_encounter_modal",
                Label = "墨火奇遇·招财金猪互动弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterInkEncounterModalPreview(),
                ExitRoutine = () => ExitInkEncounterPreview(),
            },
            // 04. 左右双卡装备对比极端文案压力弹窗（停靠下半屏装备操作区，100% 不遮挡上方实时战场！）
            new AuditScenario
            {
                Id = "04_dual_loot_compare",
                Label = "双卡装备对比弹窗（下半屏停靠+满词缀压力）",
                SettleFrames = 8,
                ExtraWaitSec = 0.12f,
                EnterRoutine = () => EnterDualLootModalStress(),
                VerifyFlowContract = () => VerifyLowerZoneLootContract(),
                ExitRoutine = () => ExitDualLootModal(),
            },
            // 05. 已穿槽位详情与洗炼弹窗（满 4 词缀 + +15 强化 + 高数值压力）
            new AuditScenario
            {
                Id = "05_slot_inspect",
                Label = "装备槽位详情与洗炼弹窗（满词缀压力）",
                SettleFrames = 8,
                ExtraWaitSec = 0.12f,
                EnterRoutine = () => EnterSlotInspectStress(),
                ExitRoutine = () => CloseAllDrawers(),
            },
            // 06. 世界之树爆率升级弹窗
            new AuditScenario
            {
                Id = "06_worldtree_modal",
                Label = "世界之树爆率弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenDrawer(DrawerKind.WorldTree),
                ExitRoutine = () => CloseAllDrawers(),
            },
            // 06b. 资源点击获取途径引导弹窗（红晶/铜钱/魂晶点击不再错跳世界之树！）
            new AuditScenario
            {
                Id = "06b_currency_guide_modal",
                Label = "红晶获取途径引导弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterCurrencyGuideModal(),
                ExitRoutine = () => CloseAllDrawers(),
            },
            // 07. 自动战斗与倍速设置弹窗
            new AuditScenario
            {
                Id = "07_auto_settings",
                Label = "自动战斗设置弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterAutoSettings(),
                ExitRoutine = () => CloseAllDrawers(),
            },
            // 07b. 极简《补充魂晶》轻弹窗（0 魂晶时点击底栏大球或暗态技能槽弹出：一句话说明 + 免费领+100 + 打妖王/坊市/调倍数）
            new AuditScenario
            {
                Id = "07b_soul_altar_modal",
                Label = "补充魂晶轻弹窗（0魂晶方案A1态）",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterSoulAltarModal(),
                VerifyFlowContract = () => VerifySoulAltarExperienceContract(),
                ExitRoutine = () => ExitSoulAltarModal(),
            },
            // 08. 关卡首领挑战预览弹窗
            new AuditScenario
            {
                Id = "08_boss_preview",
                Label = "首领机制与流派推荐弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenDrawer(DrawerKind.BossPreview),
                ExitRoutine = () => CloseAllDrawers(),
            },
            // 09a. 【核心体验闭环】武学引导点击穿透测试（模拟真实玩家跟随「前往武学殿强化装备槽！」点击底栏武学按钮）
            new AuditScenario
            {
                Id = "09a_guide_martial_clickthrough",
                Label = "武学强化引导点击穿透闭环",
                SettleFrames = 10,
                ExtraWaitSec = 0.14f,
                EnterRoutine = () => EnterMartialGuideClickthrough(),
                VerifyFlowContract = () => VerifyMartialGuideContract(),
                ExitRoutine = () => RestoreAfterGuideClickthrough(),
            },
            // 09~12. 武学殿全部 3 页签 + 详情/经脉/总属性/方案 + 独立神兵锻造（全屏截图防文字墙与布局碰撞！）
            new AuditScenario
            {
                Id = "09_martial_skills",
                Label = "武学殿·神技装配(4列纯净图标网格+底部详情卡)",
                SettleFrames = 10,
                ExtraWaitSec = 0.25f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Martial, 0, false),
            },
            new AuditScenario
            {
                Id = "09b_martial_talent_preview",
                Label = "武学殿·流派心法(预览未启用态)",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenMartialSpecPreview(1),
            },
            new AuditScenario
            {
                Id = "10_martial_skill_modal",
                Label = "武学殿·神技详情弹窗(3形态符文)",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Martial, 0, true),
                ExitRoutine = () => HideSubModalOnly(),
            },
            new AuditScenario
            {
                Id = "10b_martial_talent",
                Label = "武学殿·流派心法(生效中)",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Martial, 1, false),
            },
            new AuditScenario
            {
                Id = "10c_martial_total_stats",
                Label = "武学殿·总属性弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenMartialTotalStats(),
                ExitRoutine = () => HideSubModalOnly(),
            },
            new AuditScenario
            {
                Id = "10d_martial_presets",
                Label = "武学殿·流派预设弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenMartialPresets(),
                ExitRoutine = () => HideSubModalOnly(),
            },
            new AuditScenario
            {
                Id = "11_martial_pavilion",
                Label = "武学殿·藏经阁(神话展台+参悟)",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Martial, 2, false),
            },
            new AuditScenario
            {
                Id = "11b_martial_engraving_result",
                Label = "武学殿·符文结算窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenMartialEngravingResultPreview(),
                ExitRoutine = () => HideSubModalOnly(),
            },
            new AuditScenario
            {
                Id = "12_martial_blessing",
                Label = "武学殿·经脉赐福弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenMartialBlessingWithPreview(),
                ExitRoutine = () => HideSubModalOnly(),
            },
            new AuditScenario
            {
                Id = "12b_slot_enhance",
                Label = "神兵锻造·12槽位全身强化",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.SlotEnhance, 0, false),
            },
            new AuditScenario
            {
                Id = "12c_wings_hall",
                Label = "灵翼神兵阁·活动羽翼与限定光武",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterWingsHallPreview(),
            },
            // 13~14. 剑灵阁全部 4 个子页签（5★传说极限压力验证 + 培养强感知战力飙升验证 + 九霄唤灵 + 图鉴）
            new AuditScenario
            {
                Id = "13_spirit_hall",
                Label = "剑灵阁·5星传说上阵展示",
                CheckMotionVitality = true,
                SettleFrames = 6,
                ExtraWaitSec = 0.12f,
                EnterRoutine = () => EnterSpiritMaxStarHall(0),
            },
            new AuditScenario
            {
                Id = "14_spirit_cultivate",
                Label = "剑灵阁·培养战力强感知",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterSpiritMaxStarHall(1),
                VerifyFlowContract = () => VerifyInDrawerPowerSurgeContract(),
                ExitRoutine = () => HidePowerBannerRoutine(),
            },
            new AuditScenario
            {
                Id = "14b_spirit_summon",
                Label = "剑灵阁·九霄唤灵台",
                CheckMotionVitality = true,
                SettleFrames = 6,
                ExtraWaitSec = 0.12f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Spirit, 2, false),
            },
            new AuditScenario
            {
                Id = "14c_spirit_codex",
                Label = "剑灵阁·剑灵图鉴",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Spirit, 3, false),
            },
            new AuditScenario
            {
                Id = "14d_gacha_result",
                Label = "剑灵阁·十连庆典品阶结算",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterGachaResultSummary(),
                ExitRoutine = () => ExitGachaCeremony(),
            },
            new AuditScenario
            {
                Id = "14e_gacha_spotlight",
                Label = "剑灵阁·神话剑灵全屏特写",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => EnterGachaSpotlight(),
                ExitRoutine = () => ExitGachaCeremony(),
            },
            // 15~16. 妖窟秘境全链路 8 屏实拍验收（大厅 + 备战选层 + 开场仪式 + 四大专属实景战 + 胜利结算大弹窗）+ 灵脉洞穴 3 页签
            new AuditScenario
            {
                Id = "15_dungeon_banners",
                Label = "秘境·副本大厅",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenDungeonHallForAudit(),
            },
            new AuditScenario
            {
                Id = "15b_dungeon_detail",
                Label = "秘境·战前备战选层弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenDungeonDetail(),
                ExitRoutine = () => HideSubModalOnly(),
            },
            new AuditScenario
            {
                Id = "15d_dungeon_intro",
                Label = "秘境·赤晶矿渊开场仪式",
                SettleFrames = 6,
                ExtraWaitSec = 0.08f,
                EnterRoutine = () => EnterDungeonIntroPreview(),
                ExitRoutine = () => ExitCrystalMineCombat(),
            },
            new AuditScenario
            {
                Id = "15c_crystal_mine_combat",
                Label = "秘境·红晶矿洞实景破矿战",
                IsGameplayStage = true,
                CheckMotionVitality = true,
                SettleFrames = 10,
                ExtraWaitSec = 0.30f,
                EnterRoutine = () => EnterCrystalMineCombat(),
                ExitRoutine = () => ExitCrystalMineCombat(),
            },
            new AuditScenario
            {
                Id = "15e_bounty_boss_combat",
                Label = "秘境·妖王悬赏首领降临战",
                IsGameplayStage = true,
                CheckMotionVitality = true,
                SettleFrames = 10,
                ExtraWaitSec = 0.30f,
                EnterRoutine = () => EnterBountyBossCombat(),
                ExitRoutine = () => ExitCrystalMineCombat(),
            },
            new AuditScenario
            {
                Id = "15f_tower_combat",
                Label = "秘境·无尽剑塔云端实景战",
                IsGameplayStage = true,
                CheckMotionVitality = true,
                SettleFrames = 10,
                ExtraWaitSec = 0.30f,
                EnterRoutine = () => EnterEndlessTowerCombat(),
                ExitRoutine = () => ExitCrystalMineCombat(),
            },
            new AuditScenario
            {
                Id = "15g_arena_duel_combat",
                Label = "秘境·演武剑台玄影剑宗决斗",
                IsGameplayStage = true,
                CheckMotionVitality = true,
                SettleFrames = 10,
                ExtraWaitSec = 0.30f,
                EnterRoutine = () => EnterMartialArenaCombat(),
                ExitRoutine = () => ExitCrystalMineCombat(),
            },
            new AuditScenario
            {
                Id = "15h_dungeon_result",
                Label = "秘境·胜利结算大弹窗",
                SettleFrames = 8,
                ExtraWaitSec = 0.12f,
                EnterRoutine = () => EnterDungeonResultPreview(),
                ExitRoutine = () => ExitCrystalMineCombat(),
            },
            new AuditScenario
            {
                Id = "16_cavern_explore",
                Label = "秘境·灵脉洞穴探矿",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Dungeon, 1, false),
            },
            new AuditScenario
            {
                Id = "16b_cavern_polish",
                Label = "秘境·灵晶打磨",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Dungeon, 2, false),
            },
            new AuditScenario
            {
                Id = "16c_cavern_resonance",
                Label = "秘境·灵阵共鸣",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Dungeon, 3, false),
            },
            // 17. 宗门仙山 + 17b. 神兵衣柜 · 外观自由幻化
            new AuditScenario
            {
                Id = "17_sect_courtyard",
                Label = "宗门仙山",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Sect, 0, false),
            },
            new AuditScenario
            {
                Id = "17b_transmog_wardrobe",
                Label = "神兵衣柜·外观幻化",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenTransmogWardrobePreview(),
                ExitRoutine = () => CloseTransmogWardrobePreview(),
            },
            // 18. 江湖坊市全部 4 个子页签
            new AuditScenario
            {
                Id = "18_shop_market",
                Label = "江湖坊市·每日福利",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Shop, 0, false),
            },
            new AuditScenario
            {
                Id = "18b_shop_milestone",
                Label = "江湖坊市·特惠礼遇",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Shop, 1, false),
            },
            new AuditScenario
            {
                Id = "18c_shop_coins",
                Label = "江湖坊市·铜钱灵玉坊",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Shop, 2, false),
            },
            new AuditScenario
            {
                Id = "18d_shop_privilege",
                Label = "江湖坊市·14日墨韵战令(IAA)",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenShopBattlePassPreview(),
            },
            new AuditScenario
            {
                Id = "18e_shop_ad_privilege",
                Label = "江湖坊市·观影特权卡",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenShopAdPrivilegePreview(),
            },
            // 19. 镇魔试炼（原假仙盟 30s 魔尊已并入妖窟秘境）+ 宗门聚灵宝殿签到前后态双检
            new AuditScenario
            {
                Id = "19_demon_trial_detail",
                Label = "妖窟秘境·镇魔试炼备战",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenDemonTrialDetail(),
                ExitRoutine = () => HideSubModalOnly(),
            },
            new AuditScenario
            {
                Id = "19b_sect_signin_ready",
                Label = "宗门·聚灵宝殿待签到",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenSectSignInPreview(claimed: false),
                ExitRoutine = () => HideSubModalOnly(),
            },
            new AuditScenario
            {
                Id = "19c_sect_signin_done",
                Label = "宗门·聚灵宝殿已签到",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenSectSignInPreview(claimed: true),
                ExitRoutine = () => HideSubModalOnly(),
            },
            // 20. 演武场全部 3 个子页签（竞技排行 / 云端全服Top30天榜 / 荣誉宝阁）+ 境界渡劫 + 江湖传音
            new AuditScenario
            {
                Id = "20_arena_hall",
                Label = "演武场·竞技排行",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenArenaHallForAudit(),
            },
            new AuditScenario
            {
                Id = "20e_arena_leaderboard",
                Label = "演武场·全服Top30天榜与周末镇魔杯",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenArenaLeaderboardForAudit(),
            },
            new AuditScenario
            {
                Id = "20b_arena_shop",
                Label = "演武场·荣誉宝阁",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.Arena, 2, false),
            },
            new AuditScenario
            {
                Id = "20c_realm_modal",
                Label = "境界渡劫弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenDrawer(DrawerKind.Realm),
                ExitRoutine = () => CloseAllDrawers(),
            },
            new AuditScenario
            {
                Id = "20d_chronicle_modal",
                Label = "江湖传音记录弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.None, 2, true),
                ExitRoutine = () => CloseAllDrawers(),
            },
            // 21a. 远程活服限时活动弹窗 + 21b. 侠客档案·设置与账号诊断弹窗
            new AuditScenario
            {
                Id = "21a_liveops_modal",
                Label = "远程活服·限时活动弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenLiveOpsModal(),
                ExitRoutine = () => CloseLiveOpsModal(),
            },
            new AuditScenario
            {
                Id = "21b_settings_account",
                Label = "侠客档案·设置与账号弹窗",
                SettleFrames = 6,
                ExtraWaitSec = 0.10f,
                EnterRoutine = () => OpenInspectTab(DrawerKind.None, 3, true),
                ExitRoutine = () => CloseAllDrawers(),
            },
            // 22. 首领激战屏（炎魔牛王 20 管血 Boss + 狂刃流派 + 双帧动画活力）
            new AuditScenario
            {
                Id = "22_boss_battle",
                Label = "首领战（炎魔牛王护盾）",
                IsGameplayStage = true,
                CheckMotionVitality = true,
                SettleFrames = 12,
                ExtraWaitSec = 0.35f,
                EnterRoutine = () => EnterBossFight(1, 0),
            },
        };

        private IEnumerator EnterLoadingScreen()
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Loading?.SetProgressForInspect(0.68f, "正在加载水墨江湖与神兵图集...", "小贴士：装备槽位强化等级 100% 继承，放心换装无需重复投入");
            yield return null;
        }

        private IEnumerator ExitLoadingScreen()
        {
            Loading?.HideImmediate();
            yield return null;
        }

        private IEnumerator ResetHudToCleanMain()
        {
            Loading?.HideImmediate();
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterHeroTierShowcase(int tier)
        {
            Loading?.HideImmediate();
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.AutoEquipBetter = true;
            Sim.AutoSalvageWorse = true;
            Sim.DebugEquipFullSet(tier);
            Stage?.Hero?.SyncAllEquipment(Sim.Equipped);
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterMainBattleWithLiveOps(int tier)
        {
            PrepareMidgameUnlockedState();
            Sim.DebugEquipFullSet(tier);
            Stage?.Hero?.SyncAllEquipment(Sim.Equipped);
            var cfg = new LiveOpsConfigPayload
            {
                schemaVersion = 1,
                configVersion = "2026.12.05.1",
                timezone = "Asia/Shanghai",
                killSwitch = false,
                events = new[]
                {
                    new LiveOpsEventDef
                    {
                        id = "evt_launch_double_soul_202612",
                        type = "double_soul_drop",
                        title = "墨火初开 · 双倍魂晶",
                        subtitle = "活动期间击败精英与首领产出魂晶 ×2，离线聚灵额外 +25%！",
                        badge = "双倍魂晶",
                        minClientVersion = "1.0.0",
                        startAt = "2026-12-01T00:00:00+08:00",
                        endAt = "2026-12-31T23:59:59+08:00",
                        soulBonusMult = 2.0f,
                        offlineBonusMult = 1.25f,
                        rewards = new[]
                        {
                            new LiveOpsRewardItem { itemId = "soul_stone", qty = 12 },
                            new LiveOpsRewardItem { itemId = "jade", qty = 100 }
                        }
                    }
                }
            };
            LiveOpsClient.ApplyOverrideForTest(cfg);
            Session.ApplyLiveOpsConfig(cfg, LiveOpsClient.ServerNowUtcSec, "1.0.0");
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Hud.RefreshAll(true);
            yield return null;
        }

        int _savedDustForBigHud = -1;
        int _savedGoldForBigHud = -1;
        int _savedSoulForBigHud = -1;

        private IEnumerator EnterPowerSurgeBannerTest()
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            // 注入中后期典型大额货币（15.6万红晶 / 1.28亿铜钱 / 1.25万魂晶），实机验证顶部栏中文单位「万/亿」清晰可读、0缺字、0截断！
            _savedDustForBigHud = Session.GetCurrency(CurrencyType.ArcaneDust);
            _savedGoldForBigHud = Session.GetCurrency(CurrencyType.Gold);
            _savedSoulForBigHud = Session.GetCurrency(CurrencyType.SoulStone);
            Session.AddCurrency(CurrencyType.ArcaneDust, 156_800 - _savedDustForBigHud);
            Session.AddCurrency(CurrencyType.Gold, 128_450_000 - _savedGoldForBigHud);
            Session.AddCurrency(CurrencyType.SoulStone, 12_500 - _savedSoulForBigHud);
            Hud.RefreshAll(true);
            Hud.AuditForcePowerBanner(2_856_420, 428_500);
            yield return null;
        }

        private IEnumerator ExitPowerSurgeBannerTest()
        {
            if (_savedDustForBigHud >= 0)
            {
                Session.AddCurrency(CurrencyType.ArcaneDust, _savedDustForBigHud - Session.GetCurrency(CurrencyType.ArcaneDust));
                Session.AddCurrency(CurrencyType.Gold, _savedGoldForBigHud - Session.GetCurrency(CurrencyType.Gold));
                Session.AddCurrency(CurrencyType.SoulStone, _savedSoulForBigHud - Session.GetCurrency(CurrencyType.SoulStone));
                _savedDustForBigHud = _savedGoldForBigHud = _savedSoulForBigHud = -1;
            }
            Hud.AuditHidePowerBanner();
            Hud.RefreshAll(true);
            yield return null;
        }

        private List<AuditIssue> VerifyBigCurrencyUnitsContract()
        {
            var issues = new List<AuditIssue>();
            var phoneRoot = PortraitViewport.PhoneRoot;
            if (phoneRoot == null) return issues;

            (string path, string expectedUnit)[] checks =
            {
                ("ResBar/DustRes/Val", "万"),
                ("ResBar/GoldRes/Val", "亿"),
                ("ResBar/SoulRes/Val", "万"),
            };

            foreach (var (path, unit) in checks)
            {
                var tr = phoneRoot.Find(path);
                var txt = tr != null ? tr.GetComponent<Text>() : null;
                if (txt == null)
                {
                    issues.Add(new AuditIssue
                    {
                        severity = "P0",
                        code = "BIG_CURRENCY_NODE_MISSING",
                        category = "experience",
                        message = $"未找到顶部货币文本节点 {path}",
                        nodePath = path,
                    });
                    continue;
                }
                if (string.IsNullOrEmpty(txt.text) || !txt.text.Contains(unit))
                {
                    issues.Add(new AuditIssue
                    {
                        severity = "P0",
                        code = "BIG_CURRENCY_UNIT_MISSING",
                        category = "experience",
                        message = $"顶部货币 {path} 文本「{txt.text}」缺少中文大数单位「{unit}」！",
                        nodePath = path,
                    });
                }
                if (txt.font == null || !txt.font.HasCharacter(unit[0]))
                {
                    issues.Add(new AuditIssue
                    {
                        severity = "P0",
                        code = "BIG_CURRENCY_FONT_MISSING_GLYPH",
                        category = "typography",
                        message = $"顶部货币 {path} 使用的字体 {(txt.font != null ? txt.font.name : "null")} 缺少「{unit}」字形，真机将丢失单位！",
                        nodePath = path,
                    });
                }
            }
            return issues;
        }

        private List<AuditIssue> VerifySoulAltarExperienceContract()
        {
            var issues = new List<AuditIssue>();
            var phoneRoot = PortraitViewport.PhoneRoot;
            var modal = phoneRoot != null ? phoneRoot.Find("CenterModalDim/ParchmentModal") : null;
            if (modal == null || !modal.gameObject.activeInHierarchy)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "SOUL_ALTAR_MODAL_MISSING",
                    category = "experience",
                    message = "魂晶聚灵台弹窗未成功打开",
                    nodePath = "CenterModalDim/ParchmentModal",
                });
                return issues;
            }

            string[] forbidden = { "耗M", "1+M", "选1", "泄洪", "垃圾窗", "催化倍率" };
            var texts = modal.GetComponentsInChildren<Text>(false);
            foreach (var t in texts)
            {
                if (t == null || string.IsNullOrEmpty(t.text)) continue;
                foreach (string bad in forbidden)
                {
                    if (t.text.Contains(bad))
                    {
                        issues.Add(new AuditIssue
                        {
                            severity = "P0",
                            code = "SOUL_ALTAR_MATH_FORMULA_LEAK",
                            category = "experience",
                            message = $"《魂晶聚灵台》节点 {t.name} 出现晦涩数学公式或黑话「{bad}」：{t.text}",
                            nodePath = t.name,
                        });
                    }
                }
            }
            return issues;
        }

        private IEnumerator EnterDualLootModalStress()
        {
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.AutoEquipBetter = false;
            Sim.AutoSalvageWorse = false;
            // 强制构造最坏情况：太古传说武器 + 暴击/吸血/攻速 + 2条词缀 + 套装标签 + 5位数值，严防文案撞底行！
            var stressItem = new EquipItem
            {
                Id = 999001,
                Slot = EquipSlot.Weapon,
                Rarity = Rarity.Ancient,
                Level = 128,
                VisualTier = 5,
                Name = "太古墨火焚天巨剑",
                ArtKey = "Equip/wp_t5",
                Attack = 18420,
                Defense = 4680,
                MaxHp = 52800,
                CritRate = 0.085f,
                Lifesteal = 0.045f,
                AttackSpeed = 0.12f,
                SetId = EquipSetId.ChiyanBurst,
                AncientPerkId = (int)AncientPerkId.GodSlayer,
                Affixes = new List<EquipAffix>
                {
                    new EquipAffix { Type = AffixType.SkillDamage, Value = 0.165f },
                    new EquipAffix { Type = AffixType.BossDamage, Value = 0.220f },
                },
            };
            Sim.AuditForceActiveModalLoot(stressItem);
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator ExitDualLootModal()
        {
            Sim.AutoEquipBetter = true;
            Sim.AutoSalvageWorse = true;
            ClearLootPopups();
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterSlotInspectStress()
        {
            ClearLootPopups();
            var eq = Sim.Equipped[(int)EquipSlot.Weapon];
            if (eq != null)
            {
                eq.Name = "太古墨火焚天巨剑";
                eq.Level = 128;
                eq.Attack = 18420;
                eq.Defense = 4680;
                eq.MaxHp = 52800;
                eq.SetId = EquipSetId.ChiyanBurst;
                eq.Affixes = new List<EquipAffix>
                {
                    new EquipAffix { Type = AffixType.CritRate, Value = 0.085f },
                    new EquipAffix { Type = AffixType.CritDamage, Value = 0.28f },
                    new EquipAffix { Type = AffixType.SkillDamage, Value = 0.165f },
                    new EquipAffix { Type = AffixType.BossDamage, Value = 0.22f },
                };
            }
            Session.Profile.SlotEnhanceLevels[0] = 15;
            Hud.InspectDrawerTab(DrawerKind.None, 1, true);
            yield return null;
        }

        private IEnumerator EnterCurrencyGuideModal()
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Hud.AuditDrawerHost?.AuditOpenCurrencyGuideModal(CurrencyType.ArcaneDust);
            yield return null;
        }

        private IEnumerator EnterSpiritMaxStarHall(int subTab)
        {
            ClearLootPopups();
            // 专门构造 5★ 传说剑灵「赤霄火灵 Lv.35」(id=4) + 搭档「镇岳金鳌」(id=5) 激活【双灵合击·赤霄镇岳】与 4★ 神话「太古剑魂」(id=7) 进行极限星级与合击羁绊验收！
            EnsureSpiritAuditState(4, level: 35, star: 5, shards: 0);
            EnsureSpiritAuditState(5, level: 22, star: 3, shards: 15);
            EnsureSpiritAuditState(7, level: 18, star: 4, shards: 45);
            Session.EquipSpirit(0, 4);
            Session.EquipSpirit(1, 5);
            Session.AddCurrency(CurrencyType.ArcaneDust, 3500);
            Session.AddCurrency(CurrencyType.Gold, 15000);
            Hud.AuditDrawerHost?.AuditSelectSpirit(subTab == 1 ? 7 : 4);
            Hud.InspectDrawerTab(DrawerKind.Spirit, subTab, false);
            Hud.RefreshAll(true);
            Hud.AuditHidePowerBanner();
            yield return null;
            if (subTab == 1)
            {
                // 实战点击升级 1 次，直接验证全界面置顶 PowerSurgeBanner + 舞台局部飘字在剑灵阁内 100% 可见！
                int before = Sim.Stats.TotalPower;
                if (Session.TryLevelUpSpirit(7))
                {
                    int after = Sim.Stats.TotalPower;
                    Hud.RefreshAll(true);
                    if (after > before)
                        Hud.AuditForcePowerBanner(after, after - before);
                }
                yield return null;
            }
        }

        private void EnsureSpiritAuditState(int sid, int level, int star, int shards)
        {
            var p = Session.Profile;
            int idx = p.OwnedSpiritIds.IndexOf(sid);
            if (idx < 0)
            {
                p.OwnedSpiritIds.Add(sid);
                p.OwnedSpiritStars.Add(star);
                p.OwnedSpiritShards.Add(shards);
                p.OwnedSpiritLevels.Add(level);
            }
            else
            {
                while (p.OwnedSpiritStars.Count <= idx) p.OwnedSpiritStars.Add(1);
                while (p.OwnedSpiritShards.Count <= idx) p.OwnedSpiritShards.Add(0);
                while (p.OwnedSpiritLevels.Count <= idx) p.OwnedSpiritLevels.Add(1);
                p.OwnedSpiritStars[idx] = Mathf.Max(p.OwnedSpiritStars[idx], star);
                p.OwnedSpiritShards[idx] = Mathf.Max(p.OwnedSpiritShards[idx], shards);
                p.OwnedSpiritLevels[idx] = Mathf.Max(p.OwnedSpiritLevels[idx], level);
            }
            Sim.RecalcStats(false);
        }

        private List<AuditIssue> VerifyInDrawerPowerSurgeContract()
        {
            var issues = new List<AuditIssue>();
            var phoneRoot = PortraitViewport.PhoneRoot;
            var bannerTr = phoneRoot != null ? phoneRoot.Find("PowerSurgeBanner") : null;
            var cg = bannerTr != null ? bannerTr.GetComponent<CanvasGroup>() : null;
            if (bannerTr == null || !bannerTr.gameObject.activeInHierarchy || (cg != null && cg.alpha < 0.5f))
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "POWER_SURGE_HIDDEN_IN_DRAWER",
                    category = "experience",
                    message = "在剑灵阁等系统殿堂内升级后，全局战力飙升横幅(PowerSurgeBanner)被错误隐藏，玩家无法强感知战力增长！",
                    nodePath = "PhoneRoot/PowerSurgeBanner",
                });
            }
            return issues;
        }

        private IEnumerator HidePowerBannerRoutine()
        {
            Hud.AuditHidePowerBanner();
            yield return null;
        }

        private IEnumerator EnterGachaResultSummary()
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Spirit, 2, false);
            var demoPulls = new List<GameSession.SpiritPullRecord>
            {
                new GameSession.SpiritPullRecord(7, true, 0),
                new GameSession.SpiritPullRecord(4, true, 0),
                new GameSession.SpiritPullRecord(6, false, 10),
                new GameSession.SpiritPullRecord(2, true, 0),
                new GameSession.SpiritPullRecord(3, false, 10),
                new GameSession.SpiritPullRecord(5, false, 10),
                new GameSession.SpiritPullRecord(0, false, 10),
                new GameSession.SpiritPullRecord(1, false, 10),
                new GameSession.SpiritPullRecord(0, false, 10),
                new GameSession.SpiritPullRecord(2, false, 10),
            };
            Hud.AuditDrawerHost?.AuditOpenGachaResultSummary(demoPulls);
            yield return null;
        }

        private IEnumerator EnterGachaSpotlight()
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Spirit, 2, false);
            Hud.AuditDrawerHost?.AuditOpenGachaSpotlight(7, true);
            yield return null;
        }

        private IEnumerator ExitGachaCeremony()
        {
            Hud.AuditDrawerHost?.AuditCloseGachaCeremony();
            yield return null;
        }

        private IEnumerator EnterMartialGuideClickthrough()
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            // 复现真实玩家刚解锁武学殿、接到第 8 个主线任务「强化任意装备槽 2 次」(index=7) 的完整状态
            Session.Profile.CurrentQuestIndex = 7;
            Session.Profile.CurrentQuestProgress = 0;
            Session.Profile.SlotEnhanceLevels[0] = 0;
            Session.AddCurrency(CurrencyType.Gold, 1500);
            Hud.RefreshAll(true);
            for (int f = 0; f < 4; f++) yield return null;

            _martialGuideWasVisibleBeforeClick = Hud.AuditFtueGuideRoot != null && Hud.AuditFtueGuideRoot.gameObject.activeInHierarchy;
            var pillTr = Hud.AuditFtueGuideRoot != null ? Hud.AuditFtueGuideRoot.Find("TipPill/Label") : null;
            var tipTxt = pillTr != null ? pillTr.GetComponent<Text>() : null;
            _martialGuideTipBeforeClick = tipTxt != null ? tipTxt.text : "";

            // 真实点击装备区「全身强化」入口按钮（完全模拟玩家沿着指引点击）
            var btn = Hud.AuditSlotForgeBtnRt != null ? Hud.AuditSlotForgeBtnRt.GetComponent<Button>() : null;
            if (btn != null) btn.onClick.Invoke();
            for (int f = 0; f < 6; f++) yield return null;
        }

        private List<AuditIssue> VerifyMartialGuideContract()
        {
            var issues = new List<AuditIssue>();
            var router = Hud.AuditRouter;
            var host = Hud.AuditDrawerHost;
            if (!_martialGuideWasVisibleBeforeClick)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P1",
                    code = "GUIDE_TRIGGER_MISSING",
                    category = "experience",
                    message = "主线任务「强化任意装备槽」期间装备区「全身强化」引导未触发",
                    nodePath = "BattleHud/GearArea/SlotForgeQuickBtn",
                });
            }
            if (router == null || router.CurrentDrawer != DrawerKind.SlotEnhance)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "GUIDE_DEAD_END",
                    category = "experience",
                    message = "点击全身强化引导入口后未能打开神兵锻造界面",
                    nodePath = "BattleHud/GearArea/SlotForgeQuickBtn",
                });
                return issues;
            }
            bool hasClickableEnhBtn = false;
            bool hasOneKeyFocalRedDot = false;
            int activeBodyRedDots = 0;
            int recSlot = Session.GetRecommendedEnhanceSlot();
            bool hasRecTag = false;
            if (host != null && host.AuditFullBody != null)
            {
                var btns = host.AuditFullBody.GetComponentsInChildren<Button>(false);
                for (int i = 0; i < btns.Length; i++)
                {
                    if (btns[i].name == "EnhBtn" && btns[i].interactable && btns[i].gameObject.activeInHierarchy)
                        hasClickableEnhBtn = true;
                    if (btns[i].name == "OneKeyEnhance" && btns[i].interactable && btns[i].gameObject.activeInHierarchy)
                    {
                        var dot = btns[i].transform.Find("RedDot");
                        if (dot != null && dot.gameObject.activeInHierarchy)
                            hasOneKeyFocalRedDot = true;
                    }
                }
                var allTrs = host.AuditFullBody.GetComponentsInChildren<Transform>(false);
                for (int i = 0; i < allTrs.Length; i++)
                {
                    if (allTrs[i].name == "RedDot" && allTrs[i].gameObject.activeInHierarchy)
                        activeBodyRedDots++;
                }
                if (recSlot >= 0)
                {
                    var recCard = host.AuditFullBody.Find($"EnhCard_{recSlot}");
                    if (recCard != null && recCard.Find("RecTag") != null && recCard.Find("RecTag").gameObject.activeInHierarchy)
                        hasRecTag = true;
                }
            }
            if (!hasClickableEnhBtn)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "GUIDE_TARGET_ACTION_MISSING",
                    category = "experience",
                    message = "沿武学强化指引进入界面后，当前视图内没有任何可点击的「强化」操作按钮（进去之后什么都没有）",
                    nodePath = "MetaDrawerHost/FullSystemPanel/FullBody",
                    detail = "引导落点必须直接呈现至少一个可交互的目标按钮",
                });
            }
            if (hasClickableEnhBtn && !hasOneKeyFocalRedDot)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "ENHANCE_FOCAL_REDDOT_MISSING",
                    category = "experience",
                    message = "点进【强化】界面后，顶部核心行动主钮【一键强化】缺少唯一焦点红点！",
                    nodePath = "MetaDrawerHost/FullSystemPanel/FullBody/EnhTopBar/OneKeyEnhance",
                    detail = "业界顶配红点克制原则：顶部主CTA挂唯一焦点红点，配合下方单格【推荐】标，避免迷失或红点轰炸",
                });
            }
            if (activeBodyRedDots > 2)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "ENHANCE_REDDOT_SPAM",
                    category = "aesthetic",
                    message = $"【强化】页面主体同时亮起 {activeBodyRedDots} 枚红点（红点过载轰炸），违背单焦点红点克制标准（≤ 2 枚）！",
                    nodePath = "MetaDrawerHost/FullSystemPanel/FullBody",
                    detail = "禁止在 12 张装备强化卡上同时贴满红点，仅保留顶部【一键强化】1 枚焦点红点 + 最低阶槽位【推荐】标签",
                });
            }
            if (recSlot >= 0 && !hasRecTag)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P1",
                    code = "ENHANCE_RECOMMENDED_TAG_MISSING",
                    category = "experience",
                    message = $"最低阶可强化槽位 EnhCard_{recSlot} 缺少【推荐】标签高亮，玩家缺少单焦点指引",
                    nodePath = $"MetaDrawerHost/FullSystemPanel/FullBody/EnhCard_{recSlot}",
                });
            }
            // 子殿堂底栏中央必须已切换为内嵌【返回战斗】钮，严禁露出被腰斩的魂晶大球！
            if (Hud.AuditSoulOrbRt != null && Hud.AuditSoulOrbRt.gameObject.activeInHierarchy)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "SOUL_ORB_LEAKED_IN_DRAWER",
                    category = "layout",
                    message = "进入武学殿等全屏子殿堂后，底部中央魂晶大球未被切换为【返回战斗】，导致被子页签腰斩且易误触抽装！",
                    nodePath = "BattleHud/BottomPanel/BottomDock/SoulCrystalAltar",
                });
            }
            if (Hud.AuditReturnBattleRt == null || !Hud.AuditReturnBattleRt.gameObject.activeInHierarchy)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P1",
                    code = "RETURN_BATTLE_BTN_MISSING_IN_DRAWER",
                    category = "experience",
                    message = "进入子殿堂后底栏中央缺少【返回战斗】按钮",
                    nodePath = "BattleHud/BottomPanel/BottomDock/ReturnBattleDockBtn",
                });
            }
            bool guideContinuedInside = Hud.AuditFtueGuideRoot != null && Hud.AuditFtueGuideRoot.gameObject.activeInHierarchy;
            if (!guideContinuedInside)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P1",
                    code = "GUIDE_VANISHED_INSIDE_PANEL",
                    category = "experience",
                    message = "点击武学引导进入殿堂后，界面内引导光圈与提示完全消失，缺少第二步指向具体操作按钮的连续引导",
                    nodePath = "BattleHud/FtueGuideLayer",
                    detail = "多步引导进入子系统后应把光圈平滑衔接至面板内的目标强化按钮",
                });
            }
            return issues;
        }

        private List<AuditIssue> VerifyLowerZoneLootContract()
        {
            var issues = new List<AuditIssue>();
            var lootRt = Hud.AuditLootModalRt;
            if (lootRt == null || !lootRt.gameObject.activeInHierarchy)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "LOOT_MODAL_NOT_VISIBLE",
                    category = "experience",
                    message = "装备对比弹窗未展示",
                    nodePath = "PhoneRoot/LootModalRoot",
                });
                return issues;
            }
            // 装备对比卡必须停靠下半屏装备区（底缘 y < 300 且顶缘 <= 900），绝不遮挡上方实时水墨战斗区！
            float topEdge = lootRt.anchoredPosition.y + lootRt.sizeDelta.y;
            if (lootRt.anchoredPosition.y >= 300f || topEdge > 900f)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "LOOT_MODAL_BLOCKING_BATTLEFIELD",
                    category = "layout",
                    message = $"装备对比弹窗位于 y={lootRt.anchoredPosition.y:0}..{topEdge:0}，越界遮挡了上方实时战斗舞台！",
                    nodePath = "PhoneRoot/LootModalRoot",
                    detail = "业界顶配体验：装备对比面板必须停靠下半屏装备区（y=162..826），保持上方战场 100% 透亮实时可见",
                });
            }
            return issues;
        }

        private List<AuditIssue> VerifyMainHudSoulCrystalContract()
        {
            var issues = new List<AuditIssue>();
            var phoneRoot = PortraitViewport.PhoneRoot;
            var soulRes = phoneRoot != null ? phoneRoot.Find("ResBar/SoulRes") : null;
            if (soulRes == null || !soulRes.gameObject.activeInHierarchy)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "SOUL_CRYSTAL_MISSING_IN_MAIN_RESBAR",
                    category = "layout",
                    message = "主界面顶部资源组(ResBar)缺少【魂晶】资源显示，未与红晶/铜钱统一纳入主UI资源栏",
                    nodePath = "PhoneRoot/ResBar/SoulRes",
                });
            }
            // 校验主界面底部中央【魂晶】核心契约（对标《无尽宝藏》《英雄没有闪》）：
            // 装备 100% 来自战斗击杀掉落，主界面点击魂晶球绝不凭空出装、绝不扣魂晶、绝不弹出分解/装备窗！
            int soulBefore = Session.GetCurrency(CurrencyType.SoulStone);
            int dustBefore = Session.GetCurrency(CurrencyType.ArcaneDust);
            if (soulBefore > 0)
            {
                bool prevAutoEq = Sim.AutoEquipBetter;
                Sim.AutoEquipBetter = false;
                ClearLootPopups();
                // 1:1《无尽宝藏》合约：有魂晶时点底部中央大球应直接放技能（不弹装备对比窗、不弹大弹窗打断战斗）
                Hud.AuditClickSoulOrb();
                if (Sim.ActiveModalLoot != null || Session.GetCurrency(CurrencyType.ArcaneDust) != dustBefore)
                {
                    issues.Add(new AuditIssue
                    {
                        severity = "P0",
                        code = "SOUL_CLICK_MUST_NOT_SPAWN_MODAL_LOOT",
                        category = "experience",
                        message = "主界面有魂晶时点击底部大球不得凭空弹装备对比窗或分解红晶！",
                        nodePath = "PhoneRoot/BottomPanel/BottomDock/SoulCrystalAltar",
                    });
                    ClearLootPopups();
                }
                if (Hud.AuditRouter != null && Hud.AuditRouter.CurrentDrawer != DrawerKind.None)
                {
                    issues.Add(new AuditIssue
                    {
                        severity = "P0",
                        code = "SOUL_ORB_CLICK_WITH_STOCK_MUST_NOT_POPUP",
                        category = "experience",
                        message = "有魂晶时点击底部大球应直接挥剑放技能，严禁弹出大弹窗打断战斗！",
                        nodePath = "PhoneRoot/BottomPanel/BottomDock/SoulCrystalAltar",
                    });
                    Hud.OpenDrawerForInspect(DrawerKind.None);
                }

                // 方案 A1 合约：0 魂晶时点底部大球必须弹出极简《补充魂晶》窗！
                int curS = Session.GetCurrency(CurrencyType.SoulStone);
                if (curS > 0) Session.SpendCurrency(CurrencyType.SoulStone, curS);
                Hud.AuditClickSoulOrb();
                if (Hud.AuditRouter == null || Hud.AuditRouter.CurrentDrawer != DrawerKind.SoulAltar)
                {
                    issues.Add(new AuditIssue
                    {
                        severity = "P0",
                        code = "SOUL_ORB_ZERO_MUST_OPEN_REFILL",
                        category = "experience",
                        message = "0 魂晶时点击底部大球必须弹出《补充魂晶》窗引导一键免费领魂晶！",
                        nodePath = "PhoneRoot/BottomPanel/BottomDock/SoulCrystalAltar",
                    });
                }
                Hud.OpenDrawerForInspect(DrawerKind.None);
                Session.AddCurrency(CurrencyType.SoulStone, soulBefore - Session.GetCurrency(CurrencyType.SoulStone));
                Sim.AutoEquipBetter = prevAutoEq;
                Hud.RefreshAll(true);
            }
            // 校验第 1 关新手开局前置主线未完成时，严禁越级挑战首领！
            if (Session.Profile.CurrentQuestIndex < 6 && Session.CanChallengeCurrentStageBoss(out _))
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "BOSS_CHALLENGE_BYPASSED_MAIN_QUEST",
                    category = "experience",
                    message = "前置主线任务尚未完成即允许直接挑战关底首领！",
                    nodePath = "PhoneRoot/StagePanel/BossDot",
                });
            }
            // 校验自动战斗双轨旋转光圈已持续亮起（让玩家一眼识别正在自动战斗！）
            var autoRing = phoneRoot != null ? phoneRoot.Find("BottomPanel/SkillRow/AutoBattleWheel/AutoOrbitRingA") : null;
            if (autoRing == null || !autoRing.gameObject.activeInHierarchy)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "AUTO_BATTLE_SPIN_RING_MISSING",
                    category = "experience",
                    message = "自动战斗按钮缺少持续旋转运转光圈（AutoOrbitRingA），玩家无法直观识别当前处于自动战斗状态！",
                    nodePath = "PhoneRoot/BottomPanel/SkillRow/AutoBattleWheel",
                });
            }
            return issues;
        }

        private List<AuditIssue> VerifyHeroBootsCoaxialInAttack()
        {
            var issues = new List<AuditIssue>();
            var hero = Stage?.Hero;
            if (hero == null || !hero.AuditHasBoots) return issues;

            HeroAnimState[] probeStates =
            {
                HeroAnimState.Run,
                HeroAnimState.Attack1,
                HeroAnimState.Attack2,
                HeroAnimState.Attack3,
                HeroAnimState.EarthCleave,
            };
            float worstDelta = 0f;
            HeroAnimState worstState = HeroAnimState.Idle;
            for (int s = 0; s < probeStates.Length; s++)
            {
                hero.PlayAnim(probeStates[s]);
                for (int step = 0; step < 12; step++)
                {
                    hero.TickVisual(0.032f, probeStates[s] == HeroAnimState.Run, probeStates[s] == HeroAnimState.Run ? 2.6f : 0f);
                    float d = hero.GetMaxBootShinAngleDeltaDeg();
                    if (d > worstDelta)
                    {
                        worstDelta = d;
                        worstState = probeStates[s];
                    }
                }
            }
            if (worstDelta > 6.5f)
            {
                issues.Add(new AuditIssue
                {
                    severity = "P0",
                    code = "RIG_BOOT_SHIN_DETACHED",
                    category = "aesthetic",
                    message = $"角色穿战靴在 {worstState} 动作帧中靴筒与小腿轴线偏离达 {worstDelta:0.1}°（>6.5°），存在“鞋子立正未跟脚/裸腿穿出”穿帮！",
                    nodePath = "BattleStage/HeroRig/BodyPivot/BootNodeNear",
                });
            }
            // 定格在第三式弓步斩击峰值帧，便于 rig_closeup 截图直观目检高筒战靴跟脚效果！
            hero.PlayAnim(HeroAnimState.Attack3);
            for (int step = 0; step < 6; step++)
                hero.TickVisual(0.030f, false, 0f);
            return issues;
        }

        private IEnumerator RestoreAfterGuideClickthrough()
        {
            Session.Profile.CurrentQuestIndex = 10;
            Session.Profile.SlotEnhanceLevels[0] = 15;
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator OpenMartialSpecPreview(int specIdx)
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Martial, 1, false);
            yield return null;
            Hud.AuditDrawerHost?.AuditPreviewSpec(specIdx);
            yield return null;
        }

        private IEnumerator OpenMartialEngravingResultPreview()
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Martial, 2, false);
            yield return null;
            Session.AddCurrency(CurrencyType.Jade, 300);
            if (Session.TryEngraveRunes(true, false, out var drops, out int lvGain, out int pwDelta))
                Hud.AuditDrawerHost?.AuditOpenEngravingResultModal(drops, lvGain, pwDelta);
            yield return null;
        }

        private IEnumerator OpenMartialBlessingWithPreview()
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Martial, 1, false);
            yield return null;
            if (Session.GetFreeBlessingPoints() >= 5)
                Hud.AuditDrawerHost?.AuditStageBlessingPreview(3, 5);
            yield return null;
        }

        private IEnumerator OpenMartialTotalStats()
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Martial, 1, false);
            yield return null;
            Hud.AuditDrawerHost?.AuditOpenTotalStatsModal();
            yield return null;
        }

        private IEnumerator OpenMartialPresets()
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Martial, 1, false);
            yield return null;
            Hud.AuditDrawerHost?.AuditOpenBuildPresetModal();
            yield return null;
        }

        private IEnumerator HideSubModalOnly()
        {
            Hud.AuditDrawerHost?.HideSubModal();
            yield return null;
        }

        private IEnumerator OpenDungeonDetail()
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Dungeon, 0, false);
            yield return null;
            Hud.AuditDrawerHost?.OpenDungeonDetailModal(0);
            yield return null;
        }

        private IEnumerator OpenDemonTrialDetail()
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Dungeon, 0, false);
            yield return null;
            Hud.AuditDrawerHost?.OpenDungeonDetailModal(4);
            yield return null;
        }

        private IEnumerator OpenSectSignInPreview(bool claimed)
        {
            ClearLootPopups();
            Session.Profile.SignedInToday = false;
            Session.Profile.SignInDaysClaimed = 0;
            Session.NotifyWeChatLaunchScene(1104);
            if (claimed)
                Session.TryClaimDailySignIn();
            Hud.InspectDrawerTab(DrawerKind.Sect, 0, true);
            yield return null;
        }

        private IEnumerator EnterInkEncounterHudPreview()
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.DebugSetSwordIntent(BattleSim.SwordIntentMax);
            Session.DebugTriggerEncounter(InkEncounterKind.GoldenLootPig);
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterInkEncounterModalPreview()
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Session.DebugTriggerEncounter(InkEncounterKind.GoldenLootPig);
            Session.TryTapEncounterPig(out _, out _, out _, out _);
            Session.TryTapEncounterPig(out _, out _, out _, out _);
            Hud.RefreshAll(true);
            Hud.AuditDrawerHost?.AuditOpenInkEncounterModal();
            yield return null;
        }

        private IEnumerator ExitInkEncounterPreview()
        {
            Session.DismissActiveEncounter();
            Hud.AuditDrawerHost?.HideSubModal();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator OpenShopBattlePassPreview()
        {
            ClearLootPopups();
            if (Session.BattlePassXp < 350)
                Session.AddBattlePassXp(350 - Session.BattlePassXp);
            if (Session.BattlePassPremiumAdCount == 0)
                Session.TryWatchBattlePassPremiumAd(out _);
            Hud.InspectDrawerTab(DrawerKind.Shop, 3, false);
            Hud.AuditDrawerHost?.AuditSetShopPrivilegeSubTab(0);
            yield return null;
        }

        private IEnumerator OpenShopAdPrivilegePreview()
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(DrawerKind.Shop, 3, false);
            Hud.AuditDrawerHost?.AuditSetShopPrivilegeSubTab(1);
            yield return null;
        }

        private IEnumerator OpenArenaLeaderboardForAudit()
        {
            ClearLootPopups();
            int myPwr = System.Math.Max(1200, Sim.Stats.TotalPower);
            if (Session.Profile.GuildBossBestDamage < 185000)
                Session.Profile.GuildBossBestDamage = 185000;
            Session.SetCloudLeaderboard(0, new System.Collections.Generic.List<LeaderboardEntry>
            {
                new LeaderboardEntry { Rank = 1, Name = "玄霄客·6525", Title = "筑基后期 · 狂刃", Power = System.Math.Max(837297, (int)(myPwr * 1.45f)), Stage = 12, DemonDamage = 420000, IsRealPlayer = true, IsSelf = false },
                new LeaderboardEntry { Rank = 2, Name = "沧澜剑·039F", Title = "筑基中期 · 墨风", Power = System.Math.Max(12000, (int)(myPwr * 1.12f)), Stage = 8, DemonDamage = 260000, IsRealPlayer = true, IsSelf = false },
            }, 0, isWeekendCup: true);
            Hud.InspectDrawerTab(DrawerKind.Arena, 1, false);
            Hud.AuditDrawerHost?.AuditSetLeaderboardSubTab(0);
            yield return null;
        }

        private IEnumerator OpenTransmogWardrobePreview()
        {
            ClearLootPopups();
            for (int t = 0; t <= 4; t++)
            {
                string key = GameSession.FormatVisualCodexKey(EquipSlot.Weapon, t);
                if (!Session.Profile.UnlockedCodexKeys.Contains(key))
                    Session.Profile.UnlockedCodexKeys.Add(key);
            }
            Session.TrySetTransmogTier(EquipSlot.Weapon, 4, out _);
            Hud.OpenDrawerForInspect(DrawerKind.Sect);
            Hud.AuditDrawerHost?.OpenTransmogWardrobe(EquipSlot.Weapon);
            yield return null;
        }

        private IEnumerator CloseTransmogWardrobePreview()
        {
            Session.TrySetTransmogTier(EquipSlot.Weapon, -1, out _);
            Hud.AuditDrawerHost?.HideSubModal();
            yield return null;
        }

        private IEnumerator EnterDungeonIntroPreview()
        {
            ClearLootPopups();
            Hud.HideDungeonResultModal();
            Hud.AuditDrawerHost?.HideSubModal();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.DebugEquipFullSet(2);
            Sim.EnterDungeon(BattleMode.DungeonDustMine, 1);
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterCrystalMineCombat()
        {
            ClearLootPopups();
            Hud.HideDungeonResultModal();
            Hud.AuditDrawerHost?.HideSubModal();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.DebugEquipFullSet(2);
            Sim.EnterDungeon(BattleMode.DungeonDustMine, 1);
            // 先平滑度过 1.15s 入场仪式，演示实机破矿激战态（已破 1 阶亮金宝箱 + 巨矿实景！）
            for (int i = 0; i < 24; i++) Sim.Tick(0.05f);
            if (Sim.Enemies.Count > 0)
            {
                long demoHp = System.Math.Max(Sim.Enemies[0].MaxHp, System.Math.Max(220_000L, Sim.Stats.Attack * 140L));
                Sim.Enemies[0].MaxHp = demoHp;
                Sim.Enemies[0].Hp = (long)(demoHp * 0.62);
                Sim.Enemies[0].CrystalStageGatesLeft = 2;
            }
            Sim.Skills[(int)SkillId.IronShield].CooldownLeft = 0f;
            Sim.TryCastSkill(SkillId.IronShield, true);
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterBountyBossCombat()
        {
            ClearLootPopups();
            Hud.HideDungeonResultModal();
            Hud.AuditDrawerHost?.HideSubModal();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.DebugEquipFullSet(2);
            Sim.EnterDungeon(BattleMode.DungeonBossBounty, 1);
            // 推进至悬赏第 2 阶段大妖王降临态
            for (int i = 0; i < 24; i++) Sim.Tick(0.05f);
            for (int k = 0; k < Sim.Enemies.Count; k++) Sim.Enemies[k].Hp = 0;
            Sim.Tick(0.05f);
            for (int i = 0; i < 15; i++) Sim.Tick(0.05f);
            if (Sim.Enemies.Count > 0)
            {
                long demoHp = System.Math.Max(Sim.Enemies[0].MaxHp, System.Math.Max(380_000L, Sim.Stats.Attack * 200L));
                Sim.Enemies[0].MaxHp = demoHp;
                Sim.Enemies[0].Hp = (long)(demoHp * 0.84);
            }
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterEndlessTowerCombat()
        {
            ClearLootPopups();
            Hud.HideDungeonResultModal();
            Hud.AuditDrawerHost?.HideSubModal();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.DebugEquipFullSet(2);
            Sim.EnterDungeon(BattleMode.DungeonEndlessTower, 1);
            for (int i = 0; i < 24; i++) Sim.Tick(0.05f);
            for (int k = 0; k < Sim.Enemies.Count; k++)
            {
                long demoHp = System.Math.Max(Sim.Enemies[k].MaxHp, System.Math.Max(140_000L, Sim.Stats.Attack * 90L));
                Sim.Enemies[k].MaxHp = demoHp;
                Sim.Enemies[k].Hp = (long)(demoHp * 0.86);
            }
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator OpenDungeonHallForAudit()
        {
            // 预设红晶矿洞首通，使 15_dungeon_banners 同屏验收【4 座无重复秘境 + 顶栏一键全扫 + 观影补令】零重叠布局！
            if (Session.Profile.DungeonClearedTier[0] <= 0) Session.Profile.DungeonClearedTier[0] = 1;
            if (Session.Profile.DailyDungeonLeft[0] <= 0) Session.Profile.DailyDungeonLeft[0] = 2;
            yield return OpenInspectTab(DrawerKind.Dungeon, 0, false);
        }

        private IEnumerator OpenArenaHallForAudit()
        {
            // 注入 1 位真实云端镜像样例 + 2 位【宗师幻影】，验收真假分离双标签与【实机切磋】按钮排版
            int myPwr = System.Math.Max(1200, Sim.Stats.TotalPower);
            Session.SetCloudArenaRivals(new System.Collections.Generic.List<GameSession.ArenaRivalDef>
            {
                new GameSession.ArenaRivalDef
                {
                    MirrorId = "audit_real_1",
                    Name = "沧澜剑·039F",
                    Title = "筑基初阶 · 狂刃",
                    Power = (int)(myPwr * 0.84f),
                    Rank = System.Math.Max(1, Session.Profile.ArenaRank - 6),
                    SpecIndex = 0,
                    IsRealPlayer = true,
                },
            });
            yield return OpenInspectTab(DrawerKind.Arena, 0, false);
        }

        private IEnumerator EnterMartialArenaCombat()
        {
            ClearLootPopups();
            Hud.HideDungeonResultModal();
            Hud.AuditDrawerHost?.HideSubModal();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.DebugEquipFullSet(2);
            Sim.EnterArenaDuel("沧澜剑·039F", System.Math.Max(1200, (int)(Sim.Stats.TotalPower * 0.85f)), 0, true, 18);
            for (int i = 0; i < 24; i++) Sim.Tick(0.05f);
            if (Sim.Enemies.Count > 0)
            {
                long demoHp = System.Math.Max(Sim.Enemies[0].MaxHp, System.Math.Max(320_000L, Sim.Stats.Attack * 180L));
                Sim.Enemies[0].MaxHp = demoHp;
                Sim.Enemies[0].Hp = (long)(demoHp * 0.68);
                Sim.Enemies[0].ShieldMax = (long)(demoHp * 0.22);
                Sim.Enemies[0].Shield = (long)(demoHp * 0.18);
            }
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterDungeonResultPreview()
        {
            ClearLootPopups();
            Hud.HideDungeonResultModal();
            Hud.AuditDrawerHost?.HideSubModal();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.DebugEquipFullSet(3);
            Session.Profile.DailyDungeonLeft[0] = 2;
            Session.TryEnterDungeon(0, out _, 1);
            for (int i = 0; i < 260 && Sim.Phase != BattlePhase.DungeonResult; i++)
                Session.Tick(0.05f);
            for (int i = 0; i < 20; i++)
                Session.Tick(0.05f);
            if (Session.LastDungeonSettlement != null)
                Hud.ShowDungeonResultModal(Session.LastDungeonSettlement);
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator ExitCrystalMineCombat()
        {
            Hud.HideDungeonResultModal();
            if (Sim.Mode != BattleMode.MainCampaign)
                Sim.ReturnFromDungeonResult();
            ClearLootPopups();
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterBossFight(int stage, int spec)
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Sim.DebugEquipFullSet(2);
            Sim.DebugStartBossStageForInspect(stage, spec, 0.08f);
            // 巡检前置场景已把槽位强化拉高，此处抬高首领演示血量避免 0.35s 结算前被一刀秒杀，完整展示 10 管血条+金盾+妖纹预警阵！
            if (Sim.Enemies.Count > 0)
            {
                long demoHp = System.Math.Max(Sim.Enemies[0].MaxHp, System.Math.Max(500_000L, Sim.Stats.Attack * 260L));
                Sim.Enemies[0].MaxHp = demoHp;
                Sim.Enemies[0].Hp = demoHp;
            }
            // 同步激活主角 5 层立体金钟护盾 + 满能【墨火剑意 · 斩天!】大招章（双分辨率同屏验收无重叠！）
            if (spec == 0)
            {
                Sim.Skills[(int)SkillId.IronShield].CooldownLeft = 0f;
                Sim.TryCastSkill(SkillId.IronShield, true);
                Sim.DebugSetSwordIntent(BattleSim.SwordIntentMax);
            }
            Hud.SyncStageIndexSilently();
            Hud.RefreshAll(true);
            yield return null;
        }

        private IEnumerator EnterAutoSettings()
        {
            ClearLootPopups();
            Session.ApplyAutoSettings(s => s.SoulCrystalMultiplier = 3);
            Hud.OpenDrawerForInspect(DrawerKind.AutoSettings);
            yield return null;
        }

        int _savedForgeLvForAltar = -1;
        int _savedSoulForAltar = -1;

        private IEnumerator EnterSoulAltarModal()
        {
            ClearLootPopups();
            _savedForgeLvForAltar = Session.Profile.ForgeLevel;
            _savedSoulForAltar = Session.GetCurrency(CurrencyType.SoulStone);
            Session.Profile.ForgeLevel = System.Math.Max(Session.Profile.ForgeLevel, 8);
            Session.Battle.SetForgeLevel(Session.Profile.ForgeLevel);
            Session.TrySetSoulCatalystMultiplier(3, out _);
            // 模拟主线魂晶耗尽归 0（方案 A1：背后技能槽置暗显「需晶」，点大球弹出极简《补充魂晶》窗！）
            if (_savedSoulForAltar > 0)
                Session.SpendCurrency(CurrencyType.SoulStone, _savedSoulForAltar);
            Hud.RefreshAll(true);
            Hud.OpenDrawerForInspect(DrawerKind.SoulAltar);
            yield return null;
        }

        private IEnumerator ExitSoulAltarModal()
        {
            if (_savedForgeLvForAltar > 0)
            {
                Session.Profile.ForgeLevel = _savedForgeLvForAltar;
                Session.Battle.SetForgeLevel(_savedForgeLvForAltar);
                _savedForgeLvForAltar = -1;
            }
            if (_savedSoulForAltar >= 0)
            {
                int diff = _savedSoulForAltar - Session.GetCurrency(CurrencyType.SoulStone);
                if (diff != 0) Session.AddCurrency(CurrencyType.SoulStone, diff);
                _savedSoulForAltar = -1;
            }
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            yield return null;
        }

        private IEnumerator OpenDrawer(DrawerKind kind)
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(kind);
            yield return null;
        }

        private IEnumerator OpenInspectTab(DrawerKind kind, int tab, bool openModal)
        {
            ClearLootPopups();
            Hud.InspectDrawerTab(kind, tab, openModal);
            yield return null;
        }

        private IEnumerator EnterWingsHallPreview()
        {
            ClearLootPopups();
            Session.MigrateLegacyEquippedWingIfNeeded();
            Hud.InspectDrawerTab(DrawerKind.Wings, 0, false);
            // 若旧羽翼迁移恰好触发了顶部战力浮标，静候 2.0s 让瞬态提示淡出以检验无遮挡主标题栏
            yield return new WaitForSeconds(2.0f);
        }

        private IEnumerator OpenLiveOpsModal()
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            Hud.RefreshAll(true);
            yield return null;
            Hud.OpenLiveOpsModalForInspect();
            yield return null;
        }

        private IEnumerator CloseLiveOpsModal()
        {
            Hud.CloseLiveOpsModalForInspect();
            yield return null;
        }

        private IEnumerator CloseAllDrawers()
        {
            ClearLootPopups();
            Hud.OpenDrawerForInspect(DrawerKind.None);
            yield return null;
        }
    }
}
#endif
