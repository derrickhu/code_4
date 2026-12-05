using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 商业顶级全系统局外 UI 宿主（严格对标视频 1 & 2 顶级商业标准 × 东方水墨武侠灵魂 × 全 IAA 无版号合规）：
    /// - 全高沉浸殿堂壳（停靠在底部 158px 6+1 导航栏之上）：武学殿 / 剑灵阁 / 妖窟灵脉 / 宗门庭院 / 江湖坊市；
    /// - 居中撕边羊皮纸弹窗壳：八卦炼魂炉 / 自动战斗设置 / 境界渡劫；
    /// - 二级叠加弹窗壳（SubModal）：技能符文详情 / 总属性面板 / 流派预设 / 十连刻印爆发 / 宗门建筑详情；
    /// - 拆分为 5 个清晰 partial 文件（Core / Martial / Spirit / DungeonCavern / SectShop），高内聚易维护。
    /// </summary>
    public sealed partial class MetaDrawerHost : MonoBehaviour
    {
        GameSession _session;
        PageRouter _router;
        Action _onChanged;

        // 1. 居中撕边羊皮纸弹窗（八卦炼魂炉 / 自动设置 / 境界渡劫）
        GameObject _modalDimRoot;
        RectTransform _modalCard;
        Text _txtModalTitle;
        RectTransform _modalBody;

        // 2. 全高沉浸殿堂壳（武学殿 / 剑灵阁 / 妖窟灵脉 / 宗门庭院 / 江湖坊市）
        RectTransform _fullPanel;
        Image _imgFullBg;
        RectTransform _fullTopBar;
        Text _txtFullTitle;
        Image _imgFullResIcon;
        Text _txtFullRes;
        RectTransform _fullBody;
        RectTransform _fullSubTabs;

        // 3. 二级叠加羊皮纸弹窗（技能符文详情 / 刻印十连结果 / 宗门建筑功能 / 总属性 / 流派预设）
        GameObject _subModalDim;
        RectTransform _subModalCard;
        Text _txtSubModalTitle;
        RectTransform _subModalBody;

        // 4. 离线聚灵阵弹窗
        GameObject _offlineModal;
        Text _txtOfflineBody;

        float _refreshTimer;

        // 各系统子页签与交互状态
        int _martialTab = 0;         // 0心法 1符文 2刻印 3赐福 4强化
        int _spiritTab = 0;          // 0上阵 1培养 2招募 3图鉴
        int _selectedSpiritId = 0;
        int _dungeonTab = 0;         // 0秘境副本 1灵脉探矿 2灵晶打磨 3灵阵共鸣
        int _selectedCrystalSlot = 0;
        int _shopTab = 0;            // 0每日福利 1每日特惠 2铜钱灵玉坊 3侠客特权
        int _guildTab = 0;           // 0仙盟大殿 1仙盟科技 2讨伐魔尊 3仙盟宝阁
        int _arenaTab = 0;           // 0演武排行 1荣誉宝阁
        string _spiritNotice = "";
        string _cavernNotice = "";
        string _guildNotice = "";
        string _arenaNotice = "";
        readonly int[] _pendingBless = new int[8];
        List<EngravingDrop> _lastEngravingDrops;
        List<int> _lastSpiritPulls;

        public void Init(GameSession session, PageRouter router, RectTransform uiRoot, Action onChanged)
        {
            _session = session;
            _router = router;
            _onChanged = onChanged;

            BuildFullShell(uiRoot);
            BuildModalShell(uiRoot);
            BuildSubModalShell(uiRoot);
            BuildOfflineModal(uiRoot);

            _router.OnDrawerChanged += HandleDrawerChanged;

            if (_session.PendingOfflineReward != null && _session.PendingOfflineReward.HasReward)
                ShowOfflineModal();
        }

        void OnDestroy()
        {
            if (_router != null) _router.OnDrawerChanged -= HandleDrawerChanged;
        }

        // ==================== 自动化截图检视专用钩子 ====================

        public void SetInspectState(DrawerKind kind, int subTab, bool openSubOverlay = false)
        {
            if (kind == DrawerKind.Martial) _martialTab = subTab;
            else if (kind == DrawerKind.Spirit) _spiritTab = subTab;
            else if (kind == DrawerKind.Dungeon) _dungeonTab = subTab;
            else if (kind == DrawerKind.Shop) _shopTab = subTab;
            else if (kind == DrawerKind.Guild) _guildTab = subTab;
            else if (kind == DrawerKind.Arena) _arenaTab = subTab;

            HideSubModal();
            _router.OpenDrawer(kind);
            RebuildContent(kind);

            if (openSubOverlay)
            {
                if (kind == DrawerKind.Martial && subTab == 0)
                    OpenSkillRuneDetailModal(SkillId.HeavySlash);
                else if (kind == DrawerKind.Martial && subTab == 2 && _lastEngravingDrops != null && _lastEngravingDrops.Count > 0)
                    OpenEngravingResultModal(_lastEngravingDrops);
                else if (kind == DrawerKind.Sect)
                    OpenSectLandmarkModal(subTab);
                else if (kind == DrawerKind.None && subTab == 1)
                    OpenEquippedSlotInspect(EquipSlot.Weapon);
                else if (kind == DrawerKind.None && subTab == 2)
                    OpenChronicleLogModal();
                else if (kind == DrawerKind.None && subTab == 3)
                    OpenSettingsModal();
            }
        }

        // ==================== 壳体构建 ====================

        void BuildFullShell(RectTransform uiRoot)
        {
            // 全高停靠在底部 158px 6+1 导航栏正上方，确保主导航永驻可切换！
            _fullPanel = UiTokens.MakeStretch("FullSystemPanel", uiRoot, 0f, 158f, 0f, 0f);
            _imgFullBg = UiTokens.AddImage(_fullPanel, UiTokens.UiSprite("ui_talent_bg"), Color.white, true, Image.Type.Simple);

            // 顶部安全区标题与资源栏（下移避开状态栏与右上微信胶囊）
            _fullTopBar = UiTokens.MakeRect("FullTopBar", _fullPanel, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -84f), new Vector2(0f, 64f));
            _fullTopBar.pivot = new Vector2(0.5f, 1f);

            var titleBg = UiTokens.MakeRect("TitleRibbon", _fullTopBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(310f, 56f));
            titleBg.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(titleBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.09f, 0.06f, 0.92f));
            _txtFullTitle = UiTokens.AddText(
                UiTokens.MakeRect("T", titleBg, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(22f, 0f), new Vector2(-28f, 44f)),
                "系统殿堂", 26, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleLeft, true, true);
            _txtFullTitle.rectTransform.pivot = new Vector2(0f, 0.5f);

            var resBg = UiTokens.MakeRect("ResRibbon", _fullTopBar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(336f, 0f), new Vector2(560f, 48f));
            resBg.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(resBg, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.09f, 0.06f, 0.86f));
            _imgFullResIcon = UiTokens.AddIcon(resBg, "Ic", UiTokens.UiSprite("ic_jade"), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(40f, 40f));
            _txtFullRes = UiTokens.AddText(
                UiTokens.MakeRect("Val", resBg, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(64f, 0f), new Vector2(-72f, 40f)),
                "", 20, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleLeft, true, true);
            _txtFullRes.rectTransform.pivot = new Vector2(0f, 0.5f);

            UiTokens.MakeCloseSeal(_fullTopBar, new Vector2(1f, 0.5f), new Vector2(-48f, 0f), 60f, () =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                HideSubModal();
                _router.CloseDrawer();
            });

            _fullBody = UiTokens.MakeStretch("FullBody", _fullPanel, 18f, 90f, 18f, 152f);

            // 底部六角切角子页签栏（对标视频 2 底部 4~5 枚六角页签！）
            _fullSubTabs = UiTokens.MakeRect("FullSubTabs", _fullPanel, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(0f, 74f));
            _fullSubTabs.pivot = new Vector2(0.5f, 0f);

            _fullPanel.gameObject.SetActive(false);
        }

        void BuildModalShell(RectTransform uiRoot)
        {
            var dim = UiTokens.MakeStretch("CenterModalDim", uiRoot);
            UiTokens.AddImage(dim, ArtLib.WhiteRect, new Color(0.05f, 0.03f, 0.02f, 0.64f), true);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.4f);
                _router.CloseDrawer();
            });
            _modalDimRoot = dim.gameObject;

            _modalCard = UiTokens.MakeRect("ParchmentModal", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 42f), new Vector2(886f, 1020f));
            UiTokens.AddImage(_modalCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var header = UiTokens.MakeRect("WoodHeader", _modalCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 82f));
            header.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(header, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtModalTitle = UiTokens.AddText(header, "八卦炼魂炉", 31, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            UiTokens.MakeCloseSeal(_modalCard, new Vector2(1f, 1f), new Vector2(-18f, -18f), 74f, () =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                _router.CloseDrawer();
            });

            _modalBody = UiTokens.MakeStretch("ModalBody", _modalCard, 34f, 28f, 34f, 102f);
            _modalDimRoot.SetActive(false);
        }

        void BuildSubModalShell(RectTransform uiRoot)
        {
            var dim = UiTokens.MakeStretch("SubModalDim", uiRoot);
            UiTokens.AddImage(dim, ArtLib.WhiteRect, new Color(0.04f, 0.02f, 0.02f, 0.72f), true);
            dim.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.4f);
                HideSubModal();
            });
            _subModalDim = dim.gameObject;

            _subModalCard = UiTokens.MakeRect("SubParchmentCard", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 36f), new Vector2(920f, 1080f));
            UiTokens.AddImage(_subModalCard, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var header = UiTokens.MakeRect("WoodHeader", _subModalCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 80f));
            header.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(header, UiTokens.UiSprite("ui_wood_header"), Color.white);
            _txtSubModalTitle = UiTokens.AddText(header, "详情", 30, ArtLib.Hex("FFF6DC"), TextAnchor.MiddleCenter, true, true);

            UiTokens.MakeCloseSeal(_subModalCard, new Vector2(1f, 1f), new Vector2(-18f, -18f), 72f, () =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                HideSubModal();
            });

            _subModalBody = UiTokens.MakeStretch("SubBody", _subModalCard, 32f, 26f, 32f, 98f);
            _subModalDim.SetActive(false);
        }

        void ShowSubModal(string title, float width, float height, Action<RectTransform> buildBody)
        {
            _subModalCard.sizeDelta = new Vector2(width, height);
            _txtSubModalTitle.text = title;
            ClearChildren(_subModalBody);
            buildBody?.Invoke(_subModalBody);
            _subModalDim.SetActive(true);
            _subModalDim.transform.SetAsLastSibling();
        }

        public void HideSubModal()
        {
            if (_subModalDim != null) _subModalDim.SetActive(false);
        }

        void BuildOfflineModal(RectTransform uiRoot)
        {
            var dim = UiTokens.MakeStretch("OfflineModal", uiRoot);
            UiTokens.AddImage(dim, ArtLib.WhiteRect, new Color(0.05f, 0.03f, 0.02f, 0.68f), true);
            _offlineModal = dim.gameObject;

            var card = UiTokens.MakeRect("Card", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(840f, 560f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var header = UiTokens.MakeRect("WoodHeader", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 80f));
            header.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(header, UiTokens.UiSprite("ui_wood_header"), Color.white);
            UiTokens.AddText(header, "宗门聚灵阵 · 离线闭关收益", 28, ArtLib.Hex("FFF4CF"), TextAnchor.MiddleCenter, true, true);

            _txtOfflineBody = UiTokens.AddText(
                UiTokens.MakeRect("Body", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), new Vector2(740f, 240f)),
                "", 24, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
            _txtOfflineBody.lineSpacing = 1.35f;

            UiTokens.MakeComicButton(card, "Claim1x", new Vector2(0.5f, 0f), new Vector2(-178f, 78f), new Vector2(310f, 82f),
                "普通领取", UiBtnStyle.Jade, 24, () =>
                {
                    ProceduralSfx.I?.Play("loot", 0.7f);
                    _session.ClaimOfflineReward(false);
                    HideOfflineModal();
                });

            UiTokens.MakeComicButton(card, "Claim2x", new Vector2(0.5f, 0f), new Vector2(178f, 78f), new Vector2(330f, 82f),
                "▶ 双倍领取", UiBtnStyle.Gold, 25, () =>
                {
                    RewardGate.RequestReward("offline_double", () =>
                    {
                        _session.RecordAdWatched("offline_double");
                        _session.ClaimOfflineReward(true);
                        ProceduralSfx.I?.Play("levelup", 0.8f);
                        HideOfflineModal();
                    });
                });

            _offlineModal.SetActive(false);
        }

        public void ShowOfflineModal()
        {
            var r = _session.PendingOfflineReward;
            if (r == null || !r.HasReward) return;
            long mins = r.ClampedSeconds / 60;
            _txtOfflineBody.text =
                $"侠客闭关离线 {mins / 60} 小时 {mins % 60} 分钟\n\n" +
                $"铜钱 +{r.Gold}    红晶 +{r.ArcaneDust}\n" +
                $"魂晶 +{r.SoulStone}    历练经验 +{r.HeroExp}";
            _router.HasBlockingModal = true;
            _offlineModal.SetActive(true);
        }

        void HideOfflineModal()
        {
            _offlineModal.SetActive(false);
            _router.HasBlockingModal = false;
            _onChanged?.Invoke();
        }

        public void TickDrawer(float dt)
        {
            if (_router.CurrentDrawer == DrawerKind.None) return;
            if (_subModalDim != null && _subModalDim.activeSelf) return; // 二级弹窗打开时不打断交互
            // 赐福待加点时不自动清空预览
            if (_router.CurrentDrawer == DrawerKind.Martial && _martialTab == 3 && SumPendingBless() > 0) return;

            _refreshTimer += dt;
            if (_refreshTimer >= 0.75f)
            {
                _refreshTimer = 0f;
                RebuildContent(_router.CurrentDrawer);
            }
        }

        static bool IsCenterModal(DrawerKind kind) =>
            kind == DrawerKind.Furnace || kind == DrawerKind.WorldTree || kind == DrawerKind.AutoSettings
            || kind == DrawerKind.Realm || kind == DrawerKind.BossPreview;

        void HandleDrawerChanged(DrawerKind kind)
        {
            HideSubModal();
            _modalDimRoot.SetActive(false);
            _fullPanel.gameObject.SetActive(false);

            if (kind == DrawerKind.None) return;

            if (IsCenterModal(kind))
                _modalDimRoot.SetActive(true);
            else
                _fullPanel.gameObject.SetActive(true);

            RebuildContent(kind);
        }

        static void ClearChildren(RectTransform rt)
        {
            for (int i = rt.childCount - 1; i >= 0; i--)
                Destroy(rt.GetChild(i).gameObject);
        }

        void SetFullHeader(string title, string resIconKey, string resText, string bgSpriteKey, bool showSubTabs = true)
        {
            _txtFullTitle.text = title;
            _imgFullResIcon.sprite = UiTokens.UiSprite(resIconKey);
            _txtFullRes.text = resText;
            var bg = UiTokens.UiSprite(bgSpriteKey);
            if (bg != null) _imgFullBg.sprite = bg;
            _imgFullBg.color = Color.white;
            _fullSubTabs.gameObject.SetActive(showSubTabs);
            _fullBody.offsetMin = new Vector2(18f, showSubTabs ? 90f : 18f);
            _fullBody.offsetMax = new Vector2(-18f, -152f);
        }

        void BuildBottomHexTabs(string[] labels, int activeIdx, Action<int> onPick)
        {
            ClearChildren(_fullSubTabs);
            int n = labels.Length;
            float gap = n >= 5 ? 10f : 16f;
            float totalW = 1024f;
            float w = (totalW - gap * (n - 1)) / n;
            float startX = -totalW * 0.5f + w * 0.5f;

            for (int i = 0; i < n; i++)
            {
                int idx = i;
                bool on = idx == activeIdx;
                var rt = UiTokens.MakeRect($"HexTab_{i}", _fullSubTabs, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(startX + i * (w + gap), 0f), new Vector2(w, 66f));
                UiTokens.AddImage(rt, UiTokens.UiSprite(on ? "ui_tab_hex_on" : "ui_tab_hex_off"), Color.white, true);
                UiTokens.AddText(rt, labels[i], n >= 5 ? 21 : 23, on ? UiTokens.TextDark : ArtLib.Hex("F2E9D8"), TextAnchor.MiddleCenter, !on, true);
                rt.gameObject.AddComponent<UiPressScale>();
                rt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    onPick(idx);
                });
            }
        }

        void RebuildContent(DrawerKind kind)
        {
            if (IsCenterModal(kind))
            {
                ClearChildren(_modalBody);
                if (kind == DrawerKind.Furnace || kind == DrawerKind.WorldTree) BuildWorldTreeModal();
                else if (kind == DrawerKind.AutoSettings) BuildAutoSettingsModal();
                else if (kind == DrawerKind.BossPreview) BuildBossPreviewModal();
                else BuildRealmModal();
                return;
            }

            ClearChildren(_fullBody);
            ClearChildren(_fullSubTabs);
            switch (kind)
            {
                case DrawerKind.Martial: BuildMartialTemple(); break;
                case DrawerKind.Spirit: BuildSpiritHall(); break;
                case DrawerKind.Dungeon: BuildDungeonAndCavernHall(); break;
                case DrawerKind.Sect: BuildSectCourtyardMap(); break;
                case DrawerKind.Guild: BuildGuildHall(); break;
                case DrawerKind.Arena: BuildArenaHall(); break;
                case DrawerKind.Shop: BuildShopkeeperMarket(); break;
            }
        }

        // ==================== 1. 世界之树弹窗（严格对齐《无尽宝藏》装备掉落概率升级体系！） ====================

        void BuildWorldTreeModal()
        {
            int lv = _session.Profile.ForgeLevel;
            int nextLv = Mathf.Min(lv + 1, MetaConfig.MaxForgeLevel);
            int dust = _session.GetCurrency(CurrencyType.ArcaneDust);
            int speedups = _session.GetCurrency(CurrencyType.SpeedupTicket);
            int cost = MetaConfig.GetForgeUpgradeCost(lv);
            long cd = _session.GetForgeCountdownLeftSec();

            _modalCard.sizeDelta = new Vector2(886f, 1024f);
            _txtModalTitle.text = "世界之树";

            UiTokens.AddText(
                UiTokens.MakeRect("Hint", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(780f, 34f)),
                $"满级 20 阶  ·  防非酋保底：史诗 {_session.Battle.ForgeEpicPity}/10  传说 {_session.Battle.ForgeLegPity}/28", 20, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            var hdrRow = UiTokens.MakeRect("LvHdr", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(768f, 52f));
            var hdrL = UiTokens.MakeRect("L", hdrRow, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-4f, 0f), new Vector2(-10f, 48f));
            UiTokens.AddImage(hdrL, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("C8B696"));
            UiTokens.AddText(hdrL, $"当前等级：{lv}", 24, ArtLib.Hex("FFF9EC"), TextAnchor.MiddleCenter, true, true);

            var hdrR = UiTokens.MakeRect("R", hdrRow, new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(4f, 0f), new Vector2(-10f, 48f));
            UiTokens.AddImage(hdrR, UiTokens.UiSprite("ui_wood_header"), ArtLib.Hex("8C7055"));
            UiTokens.AddText(hdrR, $"下一等级：{nextLv}", 24, ArtLib.Hex("FFF9EC"), TextAnchor.MiddleCenter, true, true);

            int maxRow = SimBalance.ForgeDropTable.GetLength(0) - 1;
            int rowCur = Mathf.Clamp(lv - 1, 0, maxRow);
            int rowNext = Mathf.Clamp(lv, 0, maxRow);
            for (int r = 0; r < 7; r++)
            {
                float curP = SimBalance.ForgeDropTable[rowCur, r];
                float nxtP = SimBalance.ForgeDropTable[rowNext, r];
                float y = -114f - r * 58f;

                var bar = UiTokens.MakeRect($"RateRow_{r}", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(768f, 50f));
                Color c = UiTokens.RarityBarColors[r];
                UiTokens.AddImage(bar, UiTokens.UiSprite("ui_bar_frame"), Color.white);
                var fillRt = UiTokens.MakeStretch("ColorFill", bar, 4f, 4f, 4f, 4f);
                UiTokens.AddImage(fillRt, UiTokens.UiSprite("ui_bar_fill", ArtLib.WhiteRect), c, false, Image.Type.Simple);

                var rightTint = UiTokens.MakeRect("RTint", fillRt, new Vector2(0.56f, 0f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
                UiTokens.AddImage(rightTint, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0.16f));

                var lblName = UiTokens.MakeRect("Nm", bar, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(130f, 40f));
                lblName.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(lblName, SimBalance.RarityNames[r], 22, ArtLib.Hex("FFFDF2"), TextAnchor.MiddleLeft, true, true);

                UiTokens.AddText(UiTokens.MakeRect("Cur", bar, new Vector2(0.35f, 0.5f), new Vector2(0.35f, 0.5f), Vector2.zero, new Vector2(170f, 40f)),
                    $"{curP:0.#}%", 23, Color.white, TextAnchor.MiddleCenter, true, true, true);

                UiTokens.AddText(UiTokens.MakeRect("Nxt", bar, new Vector2(0.78f, 0.5f), new Vector2(0.78f, 0.5f), Vector2.zero, new Vector2(170f, 40f)),
                    $"{nxtP:0.#}%", 23, nxtP > curP ? ArtLib.Hex("FFF399") : Color.white, TextAnchor.MiddleCenter, true, true, true);
            }

            string timeLabel = cd > 0
                ? $"升阶中：{cd / 60}分{cd % 60}秒"
                : (MetaConfig.GetForgeUpgradeDurationSec(lv) > 0
                    ? $"升级时间：{MetaConfig.GetForgeUpgradeDurationSec(lv) / 60}分钟0秒"
                    : "当前等级：瞬时升阶");
            UiTokens.AddText(
                UiTokens.MakeRect("TimeTxt", _modalBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 208f), new Vector2(640f, 36f)),
                timeLabel, 23, ArtLib.Hex("D68416"), TextAnchor.MiddleCenter, true, true);

            var progTrack = UiTokens.MakeRect("DustProg", _modalBody, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(16f, 150f), new Vector2(620f, 36f));
            UiTokens.AddImage(progTrack, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var progIn = UiTokens.MakeStretch("In", progTrack, 4f, 4f, 4f, 4f);
            UiTokens.AddImage(progIn, ArtLib.WhiteRect, ArtLib.Hex("594E43"));
            var progFill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", progIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("F2A824"), false, Image.Type.Filled);
            progFill.fillMethod = Image.FillMethod.Horizontal;
            progFill.fillAmount = cost > 0 ? Mathf.Clamp01((float)dust / cost) : 1f;
            UiTokens.AddIcon(progTrack, "DustIc", UiTokens.UiSprite("ic_dust"), new Vector2(0f, 0.5f), new Vector2(-14f, 2f), new Vector2(54f, 54f));
            UiTokens.AddText(progTrack, cost > 0 ? $"{dust}/{cost}" : "已达满级", 21, Color.white, TextAnchor.MiddleCenter, true, true, true);

            if (cd > 0)
            {
                UiTokens.MakeComicButton(_modalBody, "AdSpeedBtn", new Vector2(0.5f, 0f), new Vector2(-194f, 26f), new Vector2(362f, 88f),
                    "▶ 减少时间 (-30分)", UiBtnStyle.Jade, 23, () =>
                    {
                        RewardGate.RequestReward("worldtree_speedup", () =>
                        {
                            _session.RecordAdWatched("worldtree_speedup");
                            _session.TrySpeedupForge(false, 1800);
                            ProceduralSfx.I?.Play("levelup", 0.8f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.WorldTree);
                        });
                    });

                UiTokens.MakeComicButton(_modalBody, "TicketSpeedBtn", new Vector2(0.5f, 0f), new Vector2(194f, 26f), new Vector2(362f, 88f),
                    speedups > 0 ? $"加速符加速 (余{speedups})" : "加速符不足",
                    speedups > 0 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 23, () =>
                    {
                        if (_session.TrySpeedupForge(true, 1800))
                        {
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.WorldTree);
                        }
                    }, speedups > 0);
            }
            else
            {
                bool canUp = cost > 0 && dust >= cost;
                UiTokens.MakeComicButton(_modalBody, "UpgradeBtn", new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(416f, 90f),
                    cost > 0 ? "提  升" : "已 满 级",
                    canUp ? UiBtnStyle.Gold : UiBtnStyle.Stone, 28, () =>
                    {
                        if (_session.TryUpgradeForge())
                        {
                            ProceduralSfx.I?.Play("levelup", 0.85f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.WorldTree);
                        }
                    }, canUp);
            }
        }

        // ==================== 2. 自动战斗设置弹窗（含魂晶消耗倍数 1×/2×/3× 与战斗倍速！） ====================

        void BuildAutoSettingsModal()
        {
            var a = _session.Profile.AutoSettings;
            int mult = Mathf.Clamp(a.SoulCrystalMultiplier, 1, 3);
            _modalCard.sizeDelta = new Vector2(868f, 1068f);
            _txtModalTitle.text = "自动战斗";

            // 1. 魂晶消耗倍数步进卡（100% 复刻《无尽宝藏》自动设置顶部魂石倍数！）
            var multCard = UiTokens.MakeRect("SoulMultCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(768f, 98f));
            UiTokens.AddImage(multCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddIcon(multCard, "SoulIc", UiTokens.UiSprite("ic_soul"), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(64f, 64f));
            UiTokens.AddText(
                UiTokens.MakeRect("MInfo", multCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(360f, 76f)),
                "魂晶消耗倍数\n<size=17><color=#6D5B47>多倍直召择优留最高战力 · 其余自动分解</color></size>",
                22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).rectTransform.pivot = new Vector2(0f, 0.5f);

            UiTokens.MakeComicButton(multCard, "MMinus", new Vector2(1f, 0.5f), new Vector2(-216f, 0f), new Vector2(64f, 58f),
                "−", mult > 1 ? UiBtnStyle.Stone : UiBtnStyle.Stone, 26, () =>
                {
                    if (mult > 1)
                    {
                        _session.ApplyAutoSettings(s => s.SoulCrystalMultiplier = Math.Max(1, s.SoulCrystalMultiplier - 1));
                        ProceduralSfx.I?.Play("click", 0.45f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.AutoSettings);
                    }
                }, mult > 1);

            UiTokens.AddText(UiTokens.MakeRect("MVal", multCard, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-132f, 0f), new Vector2(96f, 48f)),
                $"{mult}倍", 25, ArtLib.Hex("1F5EA8"), TextAnchor.MiddleCenter, false, true, true);

            UiTokens.MakeComicButton(multCard, "MPlus", new Vector2(1f, 0.5f), new Vector2(-46f, 0f), new Vector2(64f, 58f),
                "+", mult < 3 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                {
                    if (mult < 3)
                    {
                        _session.ApplyAutoSettings(s => s.SoulCrystalMultiplier = Math.Min(3, s.SoulCrystalMultiplier + 1));
                        ProceduralSfx.I?.Play("click", 0.5f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.AutoSettings);
                    }
                }, mult < 3);

            // 2. 战斗速度倍率卡
            var topCard = UiTokens.MakeRect("RateCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(768f, 94f));
            UiTokens.AddImage(topCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddIcon(topCard, "AutoIc", UiTokens.UiSprite("badge_auto"), new Vector2(0f, 0.5f), new Vector2(20f, 0f), new Vector2(64f, 64f));
            bool is2x = a.SpeedScale >= 1.9f;
            UiTokens.AddText(
                UiTokens.MakeRect("Info", topCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 0f), new Vector2(360f, 74f)),
                $"战斗速度倍率：{(is2x ? "2.0×" : "1.0×")}\n<size=17><color=#6D5B47>全 IAA 免费解锁减负特权</color></size>", 22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true)
                .rectTransform.pivot = new Vector2(0f, 0.5f);

            UiTokens.MakeComicButton(topCard, "Toggle2x", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(216f, 60f),
                _session.HasSpeed2xPrivilege ? (is2x ? "切换 1.0×" : "开启 2.0×") : "▶ 解锁 2.0×",
                is2x ? UiBtnStyle.Jade : UiBtnStyle.Gold, 21, () =>
                {
                    if (_session.HasSpeed2xPrivilege)
                    {
                        _session.ApplyAutoSettings(s => s.SpeedScale = s.SpeedScale >= 1.9f ? 1.0f : 2.0f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.AutoSettings);
                    }
                    else
                    {
                        RewardGate.RequestReward("auto_privilege", () =>
                        {
                            _session.RecordAdWatched("auto_privilege");
                            _session.ApplyAutoSettings(s => s.SpeedScale = 2.0f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.AutoSettings);
                        });
                    }
                });

            AddSectionHeader(_modalBody, -228f, "任务与推关设置");
            AddModalToggleRow(-274f, "首领关卡自动挑战（攒满 5 波自动进战）", a.AutoChallengeBoss, () => _session.ApplyAutoSettings(s => s.AutoChallengeBoss = !s.AutoChallengeBoss));
            AddModalToggleRow(-348f, "主线任务达成自动领奖", a.AutoClaimQuest, () => _session.ApplyAutoSettings(s => s.AutoClaimQuest = !s.AutoClaimQuest));

            AddSectionHeader(_modalBody, -432f, "装备与魂晶设置");
            AddModalToggleRow(-478f, "高战力装备自动穿戴", a.AutoEquipBetter, () => _session.ApplyAutoSettings(s => s.AutoEquipBetter = !s.AutoEquipBetter));
            AddModalToggleRow(-552f, "低战力装备自动分解（按下方品阶保护）", a.AutoSalvageWorse, () => _session.ApplyAutoSettings(s => s.AutoSalvageWorse = !s.AutoSalvageWorse));
            AddModalToggleRow(-626f, "自动消耗魂晶连续召唤神装", a.AutoCraftFurnace, () => _session.ApplyAutoSettings(s => s.AutoCraftFurnace = !s.AutoCraftFurnace));

            // 保护品阶阈值选择器（稀有蓝 / 史诗紫 / 传说橙 / 神话红）
            int keepR = Mathf.Clamp(a.MinKeepRarity, 2, 5);
            var keepRow = UiTokens.MakeRect("KeepRarityRow", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -700f), new Vector2(752f, 64f));
            UiTokens.AddImage(keepRow, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.85f));
            var kLbl = UiTokens.MakeRect("Lbl", keepRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(460f, 44f));
            kLbl.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(kLbl, $"自动分解保护品阶：{SimBalance.RarityNames[keepR]}及以上保留", 20, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            UiTokens.MakeComicButton(keepRow, "CycleKeep", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(188f, 50f),
                $"切换 ({SimBalance.RarityNames[keepR]})", UiBtnStyle.Jade, 19, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    int next = keepR >= 5 ? 2 : keepR + 1;
                    _session.ApplyAutoSettings(s => s.MinKeepRarity = next);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.AutoSettings);
                });

            bool anyAuto = a.AutoEquipBetter && a.AutoSalvageWorse;
            UiTokens.MakeComicButton(_modalBody, "AllAutoBtn", new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(400f, 86f),
                anyAuto ? "保 存 设 置" : "一 键 开 启 挂 机", UiBtnStyle.Gold, 26, () =>
                {
                    ProceduralSfx.I?.Play("levelup", 0.65f);
                    if (!anyAuto)
                    {
                        _session.ApplyAutoSettings(s =>
                        {
                            s.AutoEquipBetter = true;
                            s.AutoSalvageWorse = true;
                            s.AutoClaimQuest = true;
                        });
                    }
                    _onChanged?.Invoke();
                    _router.CloseDrawer();
                });
        }

        void AddSectionHeader(RectTransform parent, float y, string title)
        {
            var row = UiTokens.MakeRect("SecHdr_" + title, parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(760f, 36f));
            var lLine = UiTokens.MakeRect("LL", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(210f, 3f));
            lLine.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddImage(lLine, ArtLib.WhiteRect, new Color(0.45f, 0.36f, 0.25f, 0.45f));
            var rLine = UiTokens.MakeRect("RL", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(210f, 3f));
            rLine.pivot = new Vector2(1f, 0.5f);
            UiTokens.AddImage(rLine, ArtLib.WhiteRect, new Color(0.45f, 0.36f, 0.25f, 0.45f));
            UiTokens.AddText(row, title, 23, ArtLib.Hex("3B2C1E"), TextAnchor.MiddleCenter, false, true);
        }

        void AddModalToggleRow(float y, string label, bool isOn, Action onToggle)
        {
            var row = UiTokens.MakeRect("TRow", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(752f, 64f));
            UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.85f));
            var tRt = UiTokens.MakeRect("Lbl", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(560f, 44f));
            tRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(tRt, label, 21, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

            UiTokens.MakeToggleSwitch(row, "Switch", new Vector2(1f, 0.5f), new Vector2(-78f, 0f), isOn, () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                onToggle();
                _onChanged?.Invoke();
                RebuildContent(DrawerKind.AutoSettings);
            });
        }

        // ==================== 3. 境界渡劫弹窗 ====================

        void BuildRealmModal()
        {
            var cur = _session.CurrentRealm;
            var nxt = _session.NextRealm;
            _modalCard.sizeDelta = new Vector2(860f, 760f);
            _txtModalTitle.text = $"境界渡劫 · {cur.Name}";

            var card = UiTokens.MakeRect("RealmCard", _modalBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(760f, 430f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddIcon(card, "Crest", UiTokens.UiSprite("badge_realm"), new Vector2(0f, 0.5f), new Vector2(36f, 0f), new Vector2(168f, 168f));

            string info = nxt == null
                ? $"已臻【{cur.Name}】大圆满！\n全属性永久增幅：×{cur.StatMultiplier:0.00}"
                : $"当前境界：{cur.Name}（全属性 ×{cur.StatMultiplier:0.00}）\n" +
                  $"下一境界：{nxt.Name}（全属性 ×{nxt.StatMultiplier:0.00}）\n\n" +
                  $"通关条件：第 {nxt.ReqStage} 关（当前 {_session.Profile.HighestStageCleared}）\n" +
                  $"战力要求：{nxt.ReqPower}（当前 {_session.Battle.Stats.TotalPower}）\n" +
                  $"额外福利：每次渡劫永久赠送 +5 经脉赐福点！" +
                  (string.IsNullOrEmpty(nxt.UnlockHint) ? "" : $"\n渡劫解锁：{nxt.UnlockHint}");

            var txtRt = UiTokens.MakeRect("Txt", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(226f, 0f), new Vector2(-246f, 360f));
            txtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(txtRt, info, 22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.28f;

            bool can = _session.CanRealmBreakthrough();
            UiTokens.MakeComicButton(_modalBody, "PromoteBtn", new Vector2(0.5f, 0f), new Vector2(0f, 42f), new Vector2(520f, 92f),
                nxt == null ? "已证道剑仙" : (can ? $"渡 劫 晋 升 · {nxt.Name}" : "尚未满足渡劫条件"),
                can ? UiBtnStyle.Gold : UiBtnStyle.Stone, 26, () =>
                {
                    if (_session.TryRealmBreakthrough())
                    {
                        ProceduralSfx.I?.Play("levelup", 0.9f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Realm);
                    }
                }, can);
        }
    }
}
