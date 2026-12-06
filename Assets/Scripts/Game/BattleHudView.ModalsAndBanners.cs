using System;
using ShadowForge.Sim;
using ShadowForge.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge
{
    public sealed partial class BattleHudView
    {
        public void TriggerFeatureUnlockBanner(FeatureId id)
        {
            if (_unlockBannerRt == null) return;
            // 若玩家正在查看装备对比卡，绝不把装备弹窗凭空顶掉！先入队，等玩家点完穿戴/化红晶再顺滑弹出新功能展示！
            bool lootModalVisible = (_lootModalRoot != null && _lootModalRoot.activeSelf)
                || (_sim != null && _sim.ActiveModalLoot != null && (_router == null || _router.CurrentDrawer == DrawerKind.None));
            if (lootModalVisible || (_unlockBannerTimer > 0f && _unlockBannerRt.gameObject.activeSelf))
            {
                if (!_pendingUnlockQueue.Contains(id))
                    _pendingUnlockQueue.Enqueue(id);
                return;
            }
            ShowFeatureUnlockBannerNow(id);
        }

        void ShowFeatureUnlockBannerNow(FeatureId id)
        {
            if (_unlockBannerRt == null) return;
            GameSession.GetFeatureDetailInfo(id, out string nm, out _, out string iconKey, out string b1, out string b2, out int drawerId);
            _txtUnlockTitle.text = $"新功能解锁 · {nm}";
            _txtUnlockDesc.text = $"· {b1}";
            if (_txtUnlockBullet2 != null) _txtUnlockBullet2.text = $"· {b2}";
            if (_unlockIcon != null) _unlockIcon.sprite = UiTokens.UiSprite(iconKey);
            _unlockTargetDrawer = (DrawerKind)drawerId;
            // 充裕停留 18 秒且不被掉落装备抢断，确保玩家看清后再点击前往体验（亦可随时手动点按钮关闭）
            _unlockBannerTimer = 18.0f;
            _unlockBannerRt.gameObject.SetActive(true);
            _unlockBannerRt.SetAsLastSibling();
            _unlockBannerRt.localScale = Vector3.one * 1.10f;
            _unlockBannerCg.alpha = 1f;
            RefreshLootModal();
            ProceduralSfx.I?.Play("unlock", 0.88f);
        }

        void CreateEquipSlotBox(RectTransform parent, EquipSlot slot, Vector2 topLeftPos, Vector2 size)
        {
            int idx = (int)slot;
            // 采用居中枢轴，换装脉冲缩放向四周均匀展开且绝不越出手机右边界！
            var centerPos = new Vector2(topLeftPos.x + size.x * 0.5f, topLeftPos.y - size.y * 0.5f);
            var rt = UiTokens.MakeRect($"Slot_{slot}", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), centerPos, size);
            rt.pivot = new Vector2(0.5f, 0.5f);
            _slotRts[idx] = rt;

            // 层 1：空槽凹印羊皮纸底 + 手绘单色装备剪影（可点击查看已穿装备详情与一键强化！）
            _slotEmptyBgs[idx] = UiTokens.AddImage(UiTokens.MakeStretch("EmptyBg", rt), UiTokens.UiSprite("ui_slot_empty"), Color.white, true);
            rt.gameObject.AddComponent<UiPressScale>();
            rt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_sim.Equipped[idx] != null)
                {
                    ProceduralSfx.I?.Play("click", 0.5f);
                    _drawerHost?.OpenEquippedSlotInspect(slot);
                }
            });
            bool isWeapon = slot == EquipSlot.Weapon;
            bool isWide = slot == EquipSlot.Charm;
            var silSize = isWeapon ? new Vector2(size.x * 0.60f, size.y * 0.62f) : (isWide ? new Vector2(size.x * 0.66f, size.y * 0.56f) : new Vector2(size.x * 0.58f, size.y * 0.56f));
            _slotSils[idx] = UiTokens.AddIcon(rt, "Silhouette", UiTokens.UiSprite($"ui_sil_{idx}"), new Vector2(0.5f, 0.50f), Vector2.zero, silSize, new Color(1f, 1f, 1f, 0.92f));

            // 层 2：已穿戴时的水彩晕光品阶底 + 粗焦墨高光外框
            _slotEquipBgs[idx] = UiTokens.AddImage(UiTokens.MakeStretch("EquipBg", rt), UiTokens.UiSprite("ui_slot_equipped"), Color.white);
            _slotEquipBgs[idx].enabled = false;

            // 层 3：装备高清美术图标（严格避让顶部 +N 强化带 34px 与底部 N级 带 34px，零字图碰撞！）
            var iconRt = isWeapon
                ? UiTokens.MakeRect("Icon", rt, new Vector2(0.5f, 0.50f), new Vector2(0.5f, 0.50f), Vector2.zero, new Vector2(size.x * 0.84f, size.y - 84f))
                : UiTokens.MakeRect("Icon", rt, new Vector2(0.5f, 0.50f), new Vector2(0.5f, 0.50f), Vector2.zero, new Vector2(size.x - 26f, size.y - 72f));
            if (isWeapon)
                iconRt.localRotation = Quaternion.Euler(0f, 0f, -16f);
            var ic = UiTokens.AddImage(iconRt, null, Color.white, false, Image.Type.Simple);
            ic.preserveAspect = true;
            ic.enabled = false;
            _slotIcons[idx] = ic;

            // 层 4：永久锐利的焦墨描边外框（盖在图标边缘，绝不脏边）
            _slotFrames[idx] = UiTokens.AddImage(UiTokens.MakeStretch("InkFrame", rt), UiTokens.UiSprite("ui_slot_frame"), Color.white);
            _slotFrames[idx].enabled = false;

            // 层 5：净角描边等级字（放大至 24px 手机端一眼读清，零碰撞！）
            var lvRt = UiTokens.MakeRect("Lv", rt, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-7f, 4f), new Vector2(size.x - 12f, 28f));
            lvRt.pivot = new Vector2(1f, 0f);
            _slotLvs[idx] = UiTokens.AddText(lvRt, "", 24, Color.white, TextAnchor.LowerRight, true, true);

            // 右上强化徽标（放大至 24px 粗体鎏金！）
            var enhRt = UiTokens.MakeRect("Enh", rt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-7f, -4f), new Vector2(size.x - 12f, 28f));
            enhRt.pivot = new Vector2(1f, 1f);
            _slotEnhs[idx] = UiTokens.AddText(enhRt, "", 24, ArtLib.Hex("FFE97D"), TextAnchor.UpperRight, true, true, true);
        }

        void UpdateNavHighlight(DrawerKind active)
        {
            DrawerKind[] navKinds = { DrawerKind.Sect, DrawerKind.Spirit, DrawerKind.Martial, DrawerKind.Dungeon, DrawerKind.Guild, DrawerKind.Shop };
            for (int i = 0; i < 6; i++)
            {
                bool on = navKinds[i] == active;
                if (_navGlows[i] != null)
                    _navGlows[i].color = on ? new Color(1f, 0.80f, 0.25f, 0.56f) : new Color(1f, 0.80f, 0.25f, 0f);
                if (_navIcons[i] != null)
                    _navIcons[i].rectTransform.localScale = Vector3.one * (on ? 1.12f : 1.0f);
                if (_navLabels[i] != null)
                    _navLabels[i].color = on ? ArtLib.Hex("FFE26A") : ArtLib.Hex("F5E8CE");
            }
            // 主战斗态显示完整雕龙【魂晶】大球；进入任意子殿堂时切换为完全内嵌于底栏的【战斗】返回钮（零裁切零误触）
            bool onMainBattle = active == DrawerKind.None;
            if (_soulOrbRt != null) _soulOrbRt.gameObject.SetActive(onMainBattle);
            if (_returnBattleRt != null) _returnBattleRt.gameObject.SetActive(!onMainBattle);
        }

        public Vector3 GetSlotScreenPos(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx < 0 || idx >= _slotRts.Length || _slotRts[idx] == null) return Vector3.zero;
            return _slotRts[idx].TransformPoint(_slotRts[idx].rect.center);
        }

        public void TriggerSlotPulse(EquipSlot slot)
        {
            int idx = (int)slot;
            if (idx >= 0 && idx < _slotPulseTimers.Length)
                _slotPulseTimers[idx] = 0.34f;
        }

        // ==================== 4. 独立左右双页撕边羊皮纸装备对比面板（停靠下半屏装备操作区，100% 不遮挡上方实时战斗！） ====================

        void BuildLootModal(RectTransform root)
        {
            // 精准停靠下半屏装备操作区（y=174..828，全面屏亦 <=893 < 900），顶部来源条 22px + 卡内属性大字聚焦！
            var container = UiTokens.MakeRect("LootModalRoot", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 174f), new Vector2(1054f, 654f));
            container.pivot = new Vector2(0.5f, 0f);
            _lootModalContainerRt = container;
            _lootModalRoot = container.gameObject;

            var lowerScrim = UiTokens.MakeRect("LowerFocusScrim", container, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1080f, 14f));
            UiTokens.AddImage(lowerScrim, ArtLib.WhiteRect, new Color(0.12f, 0.09f, 0.06f, 0.98f), true);
            var scrimTopGold = UiTokens.MakeRect("TopGoldLine", lowerScrim, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 4f));
            scrimTopGold.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(scrimTopGold, ArtLib.WhiteRect, ArtLib.Hex("C89B42"));

            // 顶部来源与循环指引横带
            var srcBar = UiTokens.MakeRect("LootSourceBar", container, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1030f, 34f));
            srcBar.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(srcBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.18f, 0.13f, 0.08f, 0.96f));
            _txtLootSource = UiTokens.AddText(srcBar, "★ 战斗斩妖爆装 · 强装穿戴，余装化红晶升世界之树", 22, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);

            // 左页：当前已穿戴装备独立羊皮纸卷（宽 496 × 高 540，大字号可读性拉满！）
            _oldCardRt = UiTokens.MakeRect("OldParchment", container, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -70f), new Vector2(496f, 540f));
            _oldCardRt.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", _oldCardRt), UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            _oldName = UiTokens.AddText(UiTokens.MakeRect("Name", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -24f), new Vector2(318f, 44f)),
                "", 30, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            _oldName.rectTransform.pivot = new Vector2(0f, 1f);

            _oldRarity = UiTokens.AddText(UiTokens.MakeRect("Rarity", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -70f), new Vector2(296f, 36f)),
                "", 24, UiTokens.TextSub, TextAnchor.MiddleLeft, false, true);
            _oldRarity.rectTransform.pivot = new Vector2(0f, 1f);

            _oldSlotLv = UiTokens.AddText(UiTokens.MakeRect("SlotLv", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -108f), new Vector2(296f, 62f)),
                "", 22, UiTokens.TextDark, TextAnchor.UpperLeft, false, false);
            _oldSlotLv.rectTransform.pivot = new Vector2(0f, 1f);

            var oldIcSlot = UiTokens.MakeRect("OldIc", _oldCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(124f, 124f));
            oldIcSlot.pivot = new Vector2(1f, 1f);
            _oldIconGlow = UiTokens.AddImage(UiTokens.MakeStretch("Glow", oldIcSlot), ArtLib.CircleSoft, new Color(0.5f, 0.5f, 0.5f, 0.34f), false, Image.Type.Simple);
            _oldIcon = UiTokens.AddIcon(oldIcSlot, "Icon", null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(106f, 106f));

            var oldBar = UiTokens.MakeRect("OldStrip", _oldCardRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(444f, 46f));
            oldBar.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(oldBar, UiTokens.UiSprite("ui_parchment_card"), new Color(0.86f, 0.80f, 0.68f, 0.94f));
            UiTokens.AddText(oldBar, "当前装备", 25, ArtLib.Hex("3D2F22"), TextAnchor.MiddleCenter, false, true);

            _oldStatNames = UiTokens.AddText(UiTokens.MakeRect("SN", _oldCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -238f), new Vector2(200f, 172f)),
                "", 27, ArtLib.Hex("4A3826"), TextAnchor.UpperLeft, false, false);
            _oldStatNames.rectTransform.pivot = new Vector2(0f, 1f);
            _oldStatNames.lineSpacing = 1.28f;

            _oldStatVals = UiTokens.AddText(UiTokens.MakeRect("SV", _oldCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -238f), new Vector2(220f, 172f)),
                "", 27, UiTokens.TextDark, TextAnchor.UpperRight, false, true);
            _oldStatVals.rectTransform.pivot = new Vector2(1f, 1f);
            _oldStatVals.lineSpacing = 1.28f;

            var oldFoot = UiTokens.MakeRect("InheritNote", _oldCardRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(444f, 48f));
            oldFoot.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(oldFoot, UiTokens.UiSprite("ui_parchment_card"), new Color(0.92f, 0.87f, 0.76f, 0.94f));
            UiTokens.AddText(oldFoot, "槽位强化等级 100% 无损继承", 22, ArtLib.Hex("4B3826"), TextAnchor.MiddleCenter, false, true);

            // 右页：新获神装独立羊皮纸卷（宽 532 × 高 608，30/32px 聚焦大字 + 88px 巨型拇指钮！）
            _newCardRt = UiTokens.MakeRect("NewParchment", container, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-6f, -40f), new Vector2(532f, 608f));
            _newCardRt.pivot = new Vector2(1f, 1f);
            var auraRt = UiTokens.MakeStretch("RarityAura", _newCardRt, -10f, -10f, -10f, -10f);
            _newCardRarityAura = UiTokens.AddImage(auraRt, ArtLib.RoundedBox, new Color(0.5f, 0.3f, 1f, 0.45f));
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", _newCardRt), UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            _newName = UiTokens.AddText(UiTokens.MakeRect("Name", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -24f), new Vector2(344f, 44f)),
                "", 30, ArtLib.Hex("1F5EA8"), TextAnchor.MiddleLeft, false, true);
            _newName.rectTransform.pivot = new Vector2(0f, 1f);

            _newRarity = UiTokens.AddText(UiTokens.MakeRect("Rarity", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -70f), new Vector2(316f, 36f)),
                "", 24, UiTokens.TextSub, TextAnchor.MiddleLeft, false, true);
            _newRarity.rectTransform.pivot = new Vector2(0f, 1f);

            _newSlotLv = UiTokens.AddText(UiTokens.MakeRect("SlotLv", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(26f, -106f), new Vector2(316f, 62f)),
                "", 22, UiTokens.TextDark, TextAnchor.UpperLeft, false, false);
            _newSlotLv.rectTransform.pivot = new Vector2(0f, 1f);

            var newIcSlot = UiTokens.MakeRect("NewIc", _newCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -22f), new Vector2(128f, 128f));
            newIcSlot.pivot = new Vector2(1f, 1f);
            _newIconGlow = UiTokens.AddImage(UiTokens.MakeStretch("Glow", newIcSlot), ArtLib.CircleSoft, new Color(0.3f, 0.7f, 1f, 0.44f), false, Image.Type.Simple);
            _newIcon = UiTokens.AddIcon(newIcSlot, "Icon", null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(110f, 110f));

            // 战力增减横带（32px 粗体视觉锚点，一眼看出升/降！）
            var deltaStrip = UiTokens.MakeRect("DeltaStrip", _newCardRt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -162f), new Vector2(478f, 46f));
            deltaStrip.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(deltaStrip, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.92f, 0.84f, 0.98f));
            _newPowerDelta = UiTokens.AddText(deltaStrip, "战力 +0", 32, ArtLib.Hex("12632A"), TextAnchor.MiddleCenter, false, true);

            // 左右两栏基础属性 + 独立升降箭头（27px 大号清晰数字，与下方 4 词条留足清晰呼吸间隙！）
            _newStatNames = UiTokens.AddText(UiTokens.MakeRect("SN", _newCardRt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -214f), new Vector2(180f, 112f)),
                "攻击\n防御\n生命", 27, ArtLib.Hex("4A3826"), TextAnchor.UpperLeft, false, false);
            _newStatNames.rectTransform.pivot = new Vector2(0f, 1f);
            _newStatNames.lineSpacing = 1.12f;

            _newStatVals = UiTokens.AddText(UiTokens.MakeRect("SV", _newCardRt, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-76f, -214f), new Vector2(216f, 112f)),
                "", 27, UiTokens.TextDark, TextAnchor.UpperRight, false, true);
            _newStatVals.rectTransform.pivot = new Vector2(1f, 1f);
            _newStatVals.lineSpacing = 1.12f;

            for (int i = 0; i < 3; i++)
            {
                var ar = UiTokens.AddIcon(_newCardRt, $"Arrow_{i}", UiTokens.UiSprite("ui_arrow_up"),
                    new Vector2(1f, 1f), new Vector2(-46f, -230f - i * 35f), new Vector2(30f, 30f));
                ar.enabled = false;
                _statArrows[i] = ar;
            }

            // 副词条 / 套装标签区（22px 统一字阶，104px 高度零截断且稳居勾选行上方！）
            _newAffixTxt = UiTokens.AddText(UiTokens.MakeRect("Affix", _newCardRt, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -338f), new Vector2(-64f, 102f)),
                "", 22, ArtLib.Hex("5B228A"), TextAnchor.UpperLeft, false, true);
            _newAffixTxt.rectTransform.pivot = new Vector2(0f, 1f);
            _newAffixTxt.lineSpacing = 1.12f;
            _newAffixTxt.verticalOverflow = VerticalWrapMode.Truncate;

            // 勾选框：弱装自动分解化红晶（高 56px 达标热区停在 y=106..162，上下各留 6px 呼吸间距）
            var chkRow = UiTokens.MakeRect("AutoSalvRow", _newCardRt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 106f), new Vector2(488f, 56f));
            chkRow.pivot = new Vector2(0.5f, 0f);
            UiTokens.AddImage(chkRow, ArtLib.WhiteRect, new Color(0f, 0f, 0f, 0f), true);
            _autoSalvCheckImg = UiTokens.AddIcon(chkRow, "Box", UiTokens.UiSprite("ui_checkbox_off"), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(38f, 38f));
            var chkTxtRt = UiTokens.MakeRect("Txt", chkRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(60f, 0f), new Vector2(-66f, 44f));
            chkTxtRt.pivot = new Vector2(0f, 0.5f);
            UiTokens.AddText(chkTxtRt, "低战装备自动分解", 22, ArtLib.Hex("443629"), TextAnchor.MiddleLeft, false, true);
            chkRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _sim.AutoSalvageWorse = !_sim.AutoSalvageWorse;
                if (_session != null) _session.ApplyAutoSettings(a => a.AutoSalvageWorse = _sim.AutoSalvageWorse);
                RefreshLootModal();
            });

            // 底部双漫画切痕巨型拇指按钮（234×86，28/30px 大字！）
            var btnSalv = UiTokens.MakeComicButton(_newCardRt, "SalvageBtn", new Vector2(0.5f, 0f), new Vector2(-124f, 14f), new Vector2(234f, 86f),
                "化红晶", UiBtnStyle.Jade, 28, () =>
                {
                    _sim.ConfirmSalvageActive();
                    RefreshAll(false);
                });
            _modalSalvageGo = btnSalv.gameObject;
            _modalSalvageBg = btnSalv.GetComponent<Image>();
            _modalSalvageTxt = btnSalv.GetComponentInChildren<Text>();

            var btnEquip = UiTokens.MakeComicButton(_newCardRt, "EquipBtn", new Vector2(0.5f, 0f), new Vector2(124f, 14f), new Vector2(234f, 86f),
                "穿 戴", UiBtnStyle.Gold, 30, () =>
                {
                    _sim.ConfirmEquipActive();
                    RefreshAll(false);
                });
            _modalEquipRt = btnEquip.GetComponent<RectTransform>();
            _modalEquipBg = btnEquip.GetComponent<Image>();
            _modalEquipTxt = btnEquip.GetComponentInChildren<Text>();

            _lootModalRoot.SetActive(false);
        }

        // ==================== 5. 商业级三大动效横幅（战力飙升 / 战斗胜利 / 恭喜获得） ====================

        void BuildAnimatedBanners(RectTransform root)
        {
            // (1) 全界面置顶战力飙升滚字横幅（绝不堆叠乱飘字，殿堂内升级/强化/渡劫同样 0ms 强感知！）
            _powerBannerRt = UiTokens.MakeRect("PowerSurgeBanner", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -296f), new Vector2(740f, 84f));
            _powerBannerCg = _powerBannerRt.gameObject.AddComponent<CanvasGroup>();
            _powerBannerCg.blocksRaycasts = false;

            UiTokens.AddImage(UiTokens.MakeRect("Streak", _powerBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(704f, 68f)),
                UiTokens.UiSprite("ui_power_streak"), new Color(1f, 1f, 1f, 0.96f), false, Image.Type.Sliced);
            UiTokens.AddIcon(_powerBannerRt, "Swords", UiTokens.UiSprite("ic_power_swords"), new Vector2(0.5f, 0.5f), new Vector2(-286f, 2f), new Vector2(78f, 78f));

            _txtBannerPower = UiTokens.AddText(
                UiTokens.MakeRect("CurPw", _powerBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-104f, 0f), new Vector2(268f, 58f)),
                "45,451", 36, ArtLib.Hex("FFE24E"), TextAnchor.MiddleRight, true, true, true);

            _txtBannerDelta = UiTokens.AddText(
                UiTokens.MakeRect("DeltaPw", _powerBannerRt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(198f, 0f), new Vector2(316f, 54f)),
                "+1,419 (+3.1%)", 28, ArtLib.Hex("62FF7A"), TextAnchor.MiddleLeft, true, true, true);
            _powerBannerRt.gameObject.SetActive(false);

            // (2) 战斗胜利龙冠双号角横幅（100% 复刻 ref_00_01_44.png！）
            _victoryOverlayRt = UiTokens.MakeStretch("VictoryOverlay", root);
            _victoryCg = _victoryOverlayRt.gameObject.AddComponent<CanvasGroup>();
            var dimBg = UiTokens.AddImage(_victoryOverlayRt, ArtLib.WhiteRect, new Color(0.06f, 0.04f, 0.02f, 0.62f), true);
            _victoryOverlayRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _victoryTimer = 0f;
                _victoryOverlayRt.gameObject.SetActive(false);
            });

            var vicCenter = UiTokens.MakeRect("VicCenter", _victoryOverlayRt, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), Vector2.zero, new Vector2(960f, 540f));
            _victoryRaysRt = UiTokens.MakeRect("Rays", vicCenter, new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.66f), Vector2.zero, new Vector2(560f, 560f));
            UiTokens.AddImage(_victoryRaysRt, UiTokens.UiSprite("ui_rayburst"), new Color(1f, 0.88f, 0.42f, 0.82f), false, Image.Type.Simple);

            // 全宽丝带金边横幅带（左右无缝贯通全屏，零生硬切边！）
            var ribbonBand = UiTokens.MakeRect("RibbonBand", _victoryOverlayRt, new Vector2(0f, 0.51f), new Vector2(1f, 0.51f), Vector2.zero, new Vector2(0f, 268f));
            UiTokens.AddImage(ribbonBand, ArtLib.WhiteRect, new Color(0.14f, 0.10f, 0.05f, 0.74f));
            var rTop = UiTokens.MakeRect("RTop", ribbonBand, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(0f, 3f));
            UiTokens.AddImage(rTop, ArtLib.WhiteRect, new Color(0.95f, 0.78f, 0.32f, 0.65f));
            var rBot = UiTokens.MakeRect("RBot", ribbonBand, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 3f));
            UiTokens.AddImage(rBot, ArtLib.WhiteRect, new Color(0.95f, 0.78f, 0.32f, 0.65f));
            vicCenter.SetAsLastSibling();

            // 龙冠双号角装饰纹章
            UiTokens.AddIcon(vicCenter, "VictoryCrest", UiTokens.UiSprite("ui_victory_crest"), new Vector2(0.5f, 0.76f), Vector2.zero, new Vector2(680f, 300f));

            var vicTitle = UiTokens.AddText(
                UiTokens.MakeRect("VicTitle", vicCenter, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), Vector2.zero, new Vector2(520f, 92f)),
                "战斗胜利", 64, ArtLib.Hex("FFF4B8"), TextAnchor.MiddleCenter, true, true);
            vicTitle.font = ArtLib.FontBrush;

            _txtVictorySub = UiTokens.AddText(
                UiTokens.MakeRect("VicSub", vicCenter, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(620f, 36f)),
                "斩落关底妖王 · 踏入下一境", 22, ArtLib.Hex("FFE6A0"), TextAnchor.MiddleCenter, true, true);

            // 两枚品阶描边奖励卡
            BuildRewardCard(vicCenter, "VicCard0", new Vector2(-96f, -124f), ArtLib.Hex("E89A3E"), out _vicIcon0, out _txtVicAmt0);
            BuildRewardCard(vicCenter, "VicCard1", new Vector2(96f, -124f), ArtLib.Hex("E05A5A"), out _vicIcon1, out _txtVicAmt1);

            UiTokens.AddText(
                UiTokens.MakeRect("CloseHint", vicCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(360f, 36f)),
                "点击任意处关闭", 22, ArtLib.Hex("EADBC0"), TextAnchor.MiddleCenter, true, false);
            _victoryOverlayRt.gameObject.SetActive(false);

            // (3) 恭喜获得轻弹窗（100% 复刻 ref_00_00_13.png！）
            _rewardToastRt = UiTokens.MakeRect("RewardToast", root, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(960f, 340f));
            _rewardToastCg = _rewardToastRt.gameObject.AddComponent<CanvasGroup>();
            _rewardToastCg.blocksRaycasts = false;
            UiTokens.AddImage(UiTokens.MakeRect("ToastBand", _rewardToastRt, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f), Vector2.zero, new Vector2(980f, 240f)),
                ArtLib.WhiteRect, new Color(0.14f, 0.10f, 0.05f, 0.78f));

            _rewardRaysRt = UiTokens.MakeRect("Rays", _rewardToastRt, new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.74f), Vector2.zero, new Vector2(360f, 360f));
            UiTokens.AddImage(_rewardRaysRt, UiTokens.UiSprite("ui_rayburst"), new Color(1f, 0.86f, 0.36f, 0.78f), false, Image.Type.Simple);

            var rwTitle = UiTokens.AddText(
                UiTokens.MakeRect("Title", _rewardToastRt, new Vector2(0.5f, 0.82f), new Vector2(0.5f, 0.82f), Vector2.zero, new Vector2(420f, 68f)),
                "恭喜获得", 42, ArtLib.Hex("FFF0A8"), TextAnchor.MiddleCenter, true, true);
            rwTitle.font = ArtLib.FontBrush;

            BuildRewardCard(_rewardToastRt, "RwCard", new Vector2(0f, -24f), ArtLib.Hex("E89A3E"), out _rewardIcon, out _txtRewardAmt);
            _txtRewardName = UiTokens.AddText(
                UiTokens.MakeRect("Nm", _rewardToastRt, new Vector2(0.5f, 0.06f), new Vector2(0.5f, 0.06f), Vector2.zero, new Vector2(360f, 36f)),
                "灵火", 22, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleCenter, true, true);
            _rewardToastRt.gameObject.SetActive(false);

            // (4) 魂晶炼装 / 自动分解轻量反馈横条（悬停下区上缘，绝不阻挡操作与战斗视野）
            _forgeFeedRt = UiTokens.MakeRect("ForgeFeedStrip", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 862f), new Vector2(960f, 52f));
            _forgeFeedRt.pivot = new Vector2(0.5f, 0f);
            _forgeFeedCg = _forgeFeedRt.gameObject.AddComponent<CanvasGroup>();
            _forgeFeedCg.blocksRaycasts = false;
            UiTokens.AddImage(_forgeFeedRt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.12f, 0.09f, 0.06f, 0.94f));
            _txtForgeFeed = UiTokens.AddText(UiTokens.MakeStretch("Txt", _forgeFeedRt, 20f, 4f, 20f, 4f),
                "", 22, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleCenter, true, true);
            _forgeFeedRt.gameObject.SetActive(false);

            // (5) 战斗暂停状态浮标（居中战场上方，轻盈醒目且点击即可恢复战斗）
            var pauseBanner = UiTokens.MakeRect("PauseOverlayBanner", root, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), Vector2.zero, new Vector2(490f, 76f));
            UiTokens.AddImage(pauseBanner, UiTokens.UiSprite("ui_wood_header"), new Color(0.95f, 0.88f, 0.74f, 0.96f), true);
            UiTokens.AddText(pauseBanner, "战斗已暂停 · 点击继续", 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
            pauseBanner.gameObject.AddComponent<UiPressScale>();
            pauseBanner.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (_session == null) return;
                _session.SetBattlePaused(false);
                ProceduralSfx.I?.Play("click", 0.5f);
                RefreshAll(false);
            });
            _pauseOverlayBanner = pauseBanner.gameObject;
            _pauseOverlayBanner.SetActive(false);
        }

        void TriggerForgeFeed(string msg)
        {
            if (_forgeFeedRt == null || string.IsNullOrEmpty(msg)) return;
            _txtForgeFeed.text = msg;
            _forgeFeedTimer = 2.6f;
            _forgeFeedCg.alpha = 1f;
            _forgeFeedRt.gameObject.SetActive(true);
            _forgeFeedRt.SetAsLastSibling();
        }

        void BuildRewardCard(RectTransform parent, string name, Vector2 pos, Color rarityTint, out Image outIcon, out Text outAmt)
        {
            var card = UiTokens.MakeRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(138f, 138f));
            UiTokens.AddImage(UiTokens.MakeStretch("Bg", card), UiTokens.UiSprite("ui_slot_equipped"), rarityTint);
            outIcon = UiTokens.AddIcon(card, "Icon", UiTokens.UiSprite("ic_soul"), new Vector2(0.5f, 0.54f), Vector2.zero, new Vector2(96f, 96f));
            UiTokens.AddImage(UiTokens.MakeStretch("Frame", card), UiTokens.UiSprite("ui_slot_frame"), Color.white);
            outAmt = UiTokens.AddText(
                UiTokens.MakeRect("Amt", card, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 6f), new Vector2(116f, 32f)),
                "50", 24, Color.white, TextAnchor.LowerRight, true, true, true);
            outAmt.rectTransform.pivot = new Vector2(1f, 0f);
        }

        public void TriggerPowerSurgeBanner(int newPower, int delta)
        {
            if (delta <= 0 || _powerBannerRt == null) return;
            if (_powerBannerTimer > 0f)
            {
                _powerBannerAccDelta += delta;
                _powerBannerRollStart = Mathf.RoundToInt(_powerBannerDisplayPower);
                _powerBannerTargetPower = newPower;
                _powerBannerRollElapsed = 0f;
                _powerBannerRt.localScale = Vector3.one * 1.16f;
            }
            else
            {
                _powerBannerBase = Mathf.Max(0, newPower - delta);
                _powerBannerDisplayPower = _powerBannerBase;
                _powerBannerRollStart = _powerBannerBase;
                _powerBannerTargetPower = newPower;
                _powerBannerAccDelta = delta;
                _powerBannerRollElapsed = 0f;
                _powerBannerRt.localScale = Vector3.one * 1.24f;
            }
            _powerBannerTimer = 2.05f;
            _powerBannerRt.gameObject.SetActive(true);
            _powerBannerRt.SetAsLastSibling();
            _powerBannerCg.alpha = 1f;

            float pctGain = _powerBannerBase > 0 ? (_powerBannerAccDelta * 100f / _powerBannerBase) : 0f;
            _txtBannerPower.text = Mathf.RoundToInt(_powerBannerDisplayPower).ToString("N0");
            _txtBannerDelta.text = pctGain >= 0.5f
                ? $"+{_powerBannerAccDelta:N0} (+{pctGain:0.#}%)"
                : $"+{_powerBannerAccDelta:N0}";
        }

        public void TriggerVictoryBanner(string subtitle, CurrencyType c0, int a0, CurrencyType c1, int a1)
        {
            if (_victoryOverlayRt == null) return;
            _txtVictorySub.text = subtitle;
            _vicIcon0.sprite = UiTokens.UiSprite(UiTokens.CurrencyIconKey(c0));
            _txtVicAmt0.text = a0.ToString();
            _vicIcon1.sprite = UiTokens.UiSprite(UiTokens.CurrencyIconKey(c1));
            _txtVicAmt1.text = a1.ToString();
            _victoryTimer = 2.6f;
            _victoryOverlayRt.gameObject.SetActive(true);
            _victoryCg.alpha = 1f;
            ProceduralSfx.I?.Play("victory", 0.90f);
        }

        public void TriggerRewardToast(CurrencyType c, int amount, string label)
        {
            if (_rewardToastRt == null) return;
            _rewardIcon.sprite = UiTokens.UiSprite(UiTokens.CurrencyIconKey(c));
            _txtRewardAmt.text = amount.ToString();
            _txtRewardName.text = label;
            _rewardToastTimer = 1.6f;
            _rewardToastRt.gameObject.SetActive(true);
            _rewardToastRt.localScale = Vector3.one * 1.15f;
            _rewardToastCg.alpha = 1f;
        }


        void SetLowerDeckVisible(bool visible)
        {
            if (_expBandGo != null) _expBandGo.SetActive(visible);
            if (_skillRowGo != null) _skillRowGo.SetActive(visible);
            if (_gearAreaGo != null) _gearAreaGo.SetActive(visible);
            if (_questStripRt != null) _questStripRt.gameObject.SetActive(visible);
        }

        void RefreshLootModal()
        {
            _lastModalItem = _sim.ActiveModalLoot;
            bool blockedByDrawer = _router != null && _router.CurrentDrawer != DrawerKind.None;
            bool blockedByUnlock = _unlockBannerRt != null && _unlockBannerRt.gameObject.activeSelf;
            if (_lastModalItem == null || blockedByDrawer || blockedByUnlock)
            {
                _lootModalRoot.SetActive(false);
                SetLowerDeckVisible(true);
                if (_soulOrbRt != null && !blockedByDrawer) _soulOrbRt.gameObject.SetActive(true);
                if (PortraitViewport.FloatLayer != null) PortraitViewport.FloatLayer.gameObject.SetActive(true);
                return;
            }
            _lootModalRoot.SetActive(true);
            // 对比面板优雅替代下半屏装备操作区：隐藏下层槽位与技能带杜绝穿透与杂影，保留底栏与上方 100% 实时水墨战场！
            SetLowerDeckVisible(false);
            if (_soulOrbRt != null) _soulOrbRt.gameObject.SetActive(false);
            if (PortraitViewport.FloatLayer != null) PortraitViewport.FloatLayer.gameObject.SetActive(true);
            var it = _lastModalItem;
            var cur = _sim.Equipped[(int)it.Slot];
            int delta = _sim.PreviewEquipPowerDelta(it);

            bool hasOld = cur != null;
            bool isUpgrade = !hasOld || delta > 0;
            if (_txtLootSource != null)
            {
                string origin = _sim.ActiveModalLootFromSoulCrystal
                    ? $"魂晶爆装 · 树 Lv.{_sim.ForgeLevel}"
                    : (_sim.ActiveModalLootFromBoss ? "妖王战利品" : "斩妖掉落");
                if (!hasOld)
                    _txtLootSource.text = $"{origin} · 新部位装备";
                else if (isUpgrade)
                    _txtLootSource.text = $"{origin} · 战力飙升";
                else
                    _txtLootSource.text = $"{origin} · 稀有词条装备";
            }
            _oldCardRt.gameObject.SetActive(hasOld);
            if (!hasOld)
            {
                _newCardRt.anchorMin = _newCardRt.anchorMax = new Vector2(0.5f, 1f);
                _newCardRt.pivot = new Vector2(0.5f, 1f);
                _newCardRt.anchoredPosition = new Vector2(0f, -40f);
            }
            else
            {
                _newCardRt.anchorMin = _newCardRt.anchorMax = new Vector2(1f, 1f);
                _newCardRt.pivot = new Vector2(1f, 1f);
                _newCardRt.anchoredPosition = new Vector2(-8f, -40f);

                int orIdx = Mathf.Clamp((int)cur.Rarity, 0, UiTokens.RarityTextOnPaper.Length - 1);
                _oldName.text = cur.Name;
                _oldName.color = UiTokens.RarityTextOnPaper[orIdx];
                _oldRarity.text = $"[{SimBalance.RarityNames[orIdx]}]";
                _oldRarity.color = UiTokens.RarityTextOnPaper[orIdx];
                _oldSlotLv.text = $"{SimBalance.SlotNames[(int)cur.Slot]}\n{cur.Level} 装备等级";
                _oldIconGlow.color = new Color(UiTokens.RaritySlotColors[orIdx].r, UiTokens.RaritySlotColors[orIdx].g, UiTokens.RaritySlotColors[orIdx].b, 0.36f);
                var oldSp = ArtLib.Load(cur.ArtKey);
                _oldIcon.sprite = oldSp;
                _oldIcon.enabled = oldSp != null;
                _oldStatNames.text = "攻击\n防御\n生命";
                _oldStatVals.text = $"{cur.Attack}\n{cur.Defense}\n{cur.MaxHp}";
            }

            // 右页新装备
            int nrIdx = Mathf.Clamp((int)it.Rarity, 0, UiTokens.RarityTextOnPaper.Length - 1);
            if (_newCardRarityAura != null)
            {
                var rc = UiTokens.RaritySlotColors[nrIdx];
                _newCardRarityAura.color = nrIdx >= 2 ? new Color(rc.r, rc.g, rc.b, 0.58f) : new Color(0f, 0f, 0f, 0f);
            }
            _newName.text = it.Name;
            _newName.color = UiTokens.RarityTextOnPaper[nrIdx];
            _newRarity.text = $"[{SimBalance.RarityNames[nrIdx]}]";
            _newRarity.color = UiTokens.RarityTextOnPaper[nrIdx];
            bool hasVisual = (int)it.Slot <= (int)EquipSlot.Wing;
            _newSlotLv.text = $"{SimBalance.SlotNames[(int)it.Slot]}{(hasVisual ? " · 实时换装" : "")}\n{it.Level} 装备等级";
            _newIconGlow.color = new Color(UiTokens.RaritySlotColors[nrIdx].r, UiTokens.RaritySlotColors[nrIdx].g, UiTokens.RaritySlotColors[nrIdx].b, 0.45f);
            var sp = ArtLib.Load(it.ArtKey);
            _newIcon.sprite = sp;
            _newIcon.enabled = sp != null;

            _newPowerDelta.text = delta >= 0 ? $"战力 +{delta:N0}" : $"战力 {delta:N0}";
            _newPowerDelta.color = delta >= 0 ? ArtLib.Hex("0E5A24") : ArtLib.Hex("8A1212");
            _newStatVals.text = $"{it.Attack}\n{it.Defense}\n{it.MaxHp}";

            // 对比箭头（绿升 / 红降）
            int[] diffs =
            {
                it.Attack - (cur?.Attack ?? 0),
                it.Defense - (cur?.Defense ?? 0),
                it.MaxHp - (cur?.MaxHp ?? 0)
            };
            for (int i = 0; i < 3; i++)
            {
                if (!hasOld || diffs[i] == 0)
                {
                    _statArrows[i].enabled = false;
                }
                else
                {
                    _statArrows[i].enabled = true;
                    _statArrows[i].sprite = UiTokens.UiSprite(diffs[i] > 0 ? "ui_arrow_up" : "ui_arrow_down");
                }
            }

            _newAffixTxt.text = FormatAffixLine(it);
            int dustPreview = SimBalance.SalvageDustByRarity[(int)it.Rarity] + Math.Min(45, it.Level / 2);
            if (_modalSalvageGo != null) _modalSalvageGo.SetActive(hasOld);
            if (_modalEquipRt != null)
            {
                _modalEquipRt.anchoredPosition = hasOld ? new Vector2(120f, 18f) : new Vector2(0f, 18f);
                _modalEquipRt.sizeDelta = hasOld ? new Vector2(228f, 86f) : new Vector2(380f, 86f);
            }
            if (_modalSalvageTxt != null) _modalSalvageTxt.text = $"化红晶 +{dustPreview}";
            if (_modalEquipTxt != null) _modalEquipTxt.text = hasOld ? "替 换" : "穿戴新装备";
            // 主次视觉聚焦：空槽/提升装高亮鎏金「穿戴/替换」，稀有弱装高亮翡翠「化红晶」，一眼零思考防误点！
            if (_modalEquipBg != null) _modalEquipBg.sprite = UiTokens.UiSprite(isUpgrade ? "ui_btn_gold" : "ui_btn_stone");
            if (_modalEquipTxt != null) _modalEquipTxt.color = isUpgrade ? UiTokens.TextDark : ArtLib.Hex("FFF4DC");
            if (_modalSalvageBg != null) _modalSalvageBg.sprite = UiTokens.UiSprite(isUpgrade ? "ui_btn_stone" : "ui_btn_jade");
            if (_modalSalvageTxt != null) _modalSalvageTxt.color = Color.white;
            if (_autoSalvCheckImg != null)
                _autoSalvCheckImg.sprite = UiTokens.UiSprite(_sim.AutoSalvageWorse ? "ui_checkbox_on" : "ui_checkbox_off");
        }

        static Image MakeGlossFillBar(RectTransform parent, string name, Color col)
        {
            var rt = UiTokens.MakeStretch(name, parent);
            var img = UiTokens.AddImage(rt, UiTokens.UiSprite("ui_bar_fill", ArtLib.WhiteRect), col, false, Image.Type.Filled);
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = 0;
            img.fillAmount = 1f;
            return img;
        }

        // ==================== 6. 首领惜败「破壁指津」弹窗（宗师护佑 + Top-2 提战诊断） ====================

        void BuildBossRescueModal(RectTransform root)
        {
            var dim = UiTokens.MakeStretch("BossRescueModal", root);
            UiTokens.AddImage(dim, ArtLib.WhiteRect, new Color(0.05f, 0.03f, 0.02f, 0.72f), true);
            _bossRescueModal = dim.gameObject;

            var card = UiTokens.MakeRect("Card", dim, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(886f, 756f));
            UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            var hdr = UiTokens.MakeRect("WoodHeader", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -6f), new Vector2(-16f, 82f));
            hdr.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_wood_header"), Color.white);
            UiTokens.AddText(hdr, "惜败妖王 · 破壁指津", 30, ArtLib.Hex("FFF4CF"), TextAnchor.MiddleCenter, true, true);

            UiTokens.MakeCloseSeal(card, new Vector2(1f, 1f), new Vector2(-44f, -46f), 64f, () =>
            {
                ProceduralSfx.I?.Play("click", 0.5f);
                _bossRescueModal.SetActive(false);
            });

            _txtBossRescueSub = UiTokens.AddText(
                UiTokens.MakeRect("Sub", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(36f, -100f), new Vector2(-72f, 58f)),
                "仅差一线即可斩王！优先补强以下两条捷径，或借宗师护佑立刻再战：", 22, ArtLib.Hex("4A3624"), TextAnchor.MiddleCenter, false, true);
            _txtBossRescueSub.rectTransform.pivot = new Vector2(0f, 1f);
            _txtBossRescueSub.lineSpacing = 1.2f;

            _bossRescueBody = UiTokens.MakeRect("Body", card, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -166f), new Vector2(-60f, 558f));
            _bossRescueBody.pivot = new Vector2(0f, 1f);

            _bossRescueModal.SetActive(false);
        }

        void ShowBossRescueModal(bool timedOut)
        {
            if (_bossRescueModal == null || _bossRescueBody == null || _session == null) return;
            for (int i = _bossRescueBody.childCount - 1; i >= 0; i--)
                Destroy(_bossRescueBody.GetChild(i).gameObject);

            if (_txtBossRescueSub != null)
            {
                _txtBossRescueSub.text = timedOut
                    ? "激战超时仅差临门一脚！补强战力或请【宗师护佑 +25% 攻血】即刻斩王："
                    : "妖王攻势猛烈！优先强化以下两条捷径，或请【宗师护佑 +25% 攻血】破壁再战：";
            }

            var recs = _session.GetStrengthenRecommendations(2);
            float y = -6f;
            for (int i = 0; i < recs.Count; i++)
            {
                var r = recs[i];
                var row = UiTokens.MakeRect($"Rec_{i}", _bossRescueBody, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y), new Vector2(0f, 122f));
                row.pivot = new Vector2(0.5f, 1f);
                UiTokens.AddImage(row, UiTokens.UiSprite("ui_parchment_card"), new Color(0.95f, 0.90f, 0.80f, 0.97f));

                var tRt = UiTokens.MakeRect("T", row, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -16f), new Vector2(-212f, 40f));
                tRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(tRt, $"捷径 {i + 1} · {r.Title}", 25, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                var dRt = UiTokens.MakeRect("D", row, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(22f, 18f), new Vector2(-212f, 42f));
                dRt.pivot = new Vector2(0f, 0f);
                UiTokens.AddText(dRt, r.Reason, 22, UiTokens.TextSub, TextAnchor.MiddleLeft, false, false);

                UiTokens.MakeComicButton(row, "Go", new Vector2(1f, 0.5f), new Vector2(-102f, 0f), new Vector2(168f, 68f),
                    "前 往", UiBtnStyle.Jade, 24, () =>
                    {
                        ProceduralSfx.I?.Play("click", 0.55f);
                        _bossRescueModal.SetActive(false);
                        var dk = (DrawerKind)r.DrawerId;
                        _drawerHost?.PrepareExactTabForDrawer(dk, r.SubTab);
                        _router?.OpenDrawer(dk);
                    });

                y -= 136f;
            }

            // 宗师护佑专属激励卡（零强制，高性价比破壁锚点！）
            var blessCard = UiTokens.MakeRect("BlessCard", _bossRescueBody, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y - 6f), new Vector2(0f, 174f));
            blessCard.pivot = new Vector2(0.5f, 1f);
            UiTokens.AddImage(blessCard, UiTokens.UiSprite("ui_parchment_card"), new Color(0.99f, 0.94f, 0.82f, 0.98f));

            long leftSec = _session.GetBossBlessingLeftSec();
            bool hasBless = leftSec > 0;
            var bTitle = UiTokens.MakeRect("BT", blessCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -14f), new Vector2(-44f, 40f));
            bTitle.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(bTitle, hasBless ? $"★ 宗师护佑生效中（余 {Mathf.CeilToInt(leftSec / 60f)} 分钟）" : "★ 宗师护佑 · 破壁秘法（免费激励）",
                25, ArtLib.Hex("8A2018"), TextAnchor.MiddleCenter, false, true);

            var bDesc = UiTokens.MakeRect("BD", blessCard, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -56f), new Vector2(-44f, 34f));
            bDesc.pivot = new Vector2(0f, 1f);
            UiTokens.AddText(bDesc, "10 分钟内全攻击 +25%、全气血 +25%，并立即满血再战当前妖王！", 22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, false);

            UiTokens.MakeComicButton(blessCard, "BlessRvBtn", new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(650f, 70f),
                hasBless ? "▶ 观影续时 +10分 · 立刻再战妖王" : "▶ 观影激活 · 宗师护佑（10分 攻血+25% 再战）", UiBtnStyle.Gold, 24, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    RewardGate.RequestReward("boss_blessing", () =>
                    {
                        _session.ActivateBossBlessingByAd();
                        _bossRescueModal.SetActive(false);
                        ProceduralSfx.I?.Play("levelup", 0.88f);
                        TriggerForgeFeed("★ 宗师护佑已降临：10 分钟全攻血 +25%，剑指妖王！");
                        if (_session.CanChallengeCurrentStageBoss(out _))
                            _sim.TriggerBossFight();
                        RefreshAll(true);
                    });
                });

            UiTokens.MakeComicButton(_bossRescueBody, "LaterBtn", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(340f, 68f),
                "先挂机刷装 · 稍后再战", UiBtnStyle.Stone, 23, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    _bossRescueModal.SetActive(false);
                });

            _bossRescueModal.transform.SetAsLastSibling();
            _bossRescueModal.SetActive(true);
        }
    }
}
