using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 剑灵阁全高商业页面（2.5D 立体雕刻剑灵 × 《无尽宝藏》主战伴飞/助战护法标杆 × 业界顶级五幕唤灵仪式）：
    /// - 剑灵主阵（Tab 0）：高留白 2.5D 光学八卦莲台大舞台 + 4×2 浮雕品阶大卡（亮金【主】伴飞 / 翠玉【助】护法）+ 一站式底栏；
    /// - 剑灵培养（Tab 1）：长按连续升级 + 原地无重建秒刷（零卡顿、不重置舞台动画）+ 星级突破进度条；
    /// - 九霄唤灵（Tab 2）：全高暗场水墨「九霄唤灵台」活态神坛（双旋八卦阵 + 12 星尘灵粒 + 2.5D 神话主推轮播 + 双保底舱 + 卡池概率弹窗 + 五幕召唤仪式全屏演出）；
    /// - 剑灵图鉴（Tab 3）：全 8 大 2.5D 剑灵品阶画框画册。
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        UiSpiritStageAnimator _spiritStageAnim;
        bool _triggerSpiritCastOnNextBuild;

        // 剑灵培养页原地刷新句柄（点按/长按升级零销毁重建、零动画复位！）
        int _cultBindSpiritId = -1;
        Text _cultStageNameTxt;
        Text _cultLvHdrTxt;
        Text _cultPwPreviewTxt;
        Text _cultDiffTxt;
        Image _cultDustFill;
        Text _cultDustTxt;
        Text _cultLvBtnTxt;
        Image _cultLvBtnImg;
        Button _cultLvBtn;
        Text _cultBonusPillTxt;

        void UpdateSpiritLiveHeader()
        {
            if (_session == null || _txtFullRes == null) return;
            int tickets = _session.GetCurrency(CurrencyType.SummonTicket);
            int jade = _session.GetCurrency(CurrencyType.Jade);
            int gold = _session.GetCurrency(CurrencyType.Gold);
            int dust = _session.GetCurrency(CurrencyType.ArcaneDust);
            _txtFullRes.text = _spiritTab == 1
                ? $"红晶 {UiTokens.FormatCompactNum(dust)}  |  铜钱 {UiTokens.FormatCompactNum(gold)}  |  唤灵符 {UiTokens.FormatCompactNum(tickets)}"
                : $"唤灵符 {UiTokens.FormatCompactNum(tickets)}  |  灵玉 {UiTokens.FormatCompactNum(jade)}  |  保底 {_session.Profile.SpiritPityCounter}/30";
        }

        bool HasAnySpiritReadyToStarUp()
        {
            var p = _session.Profile;
            for (int i = 0; i < p.OwnedSpiritIds.Count; i++)
            {
                int st = p.OwnedSpiritStars[i];
                if (st < 5 && p.OwnedSpiritShards[i] >= _session.GetSpiritStarUpNeed(st))
                    return true;
            }
            return false;
        }

        void ClearCultivateLiveHandles()
        {
            _cultBindSpiritId = -1;
            _cultStageNameTxt = null;
            _cultLvHdrTxt = null;
            _cultPwPreviewTxt = null;
            _cultDiffTxt = null;
            _cultDustFill = null;
            _cultDustTxt = null;
            _cultLvBtnTxt = null;
            _cultLvBtnImg = null;
            _cultLvBtn = null;
            _cultBonusPillTxt = null;
        }

        void BuildSpiritHall()
        {
            ClearCultivateLiveHandles();
            if (_altarFeaturedMat != null) { Destroy(_altarFeaturedMat); _altarFeaturedMat = null; }

            // 若已解锁但尚未领取首发剑灵，打开界面瞬间自动补发，确保绝不出现“空壳剑灵阁”！
            _session.GrantStarterSpiritGiftIfEligible(true);

            int jade = _session.GetCurrency(CurrencyType.Jade);
            int tickets = _session.GetCurrency(CurrencyType.SummonTicket);
            int gold = _session.GetCurrency(CurrencyType.Gold);
            int dust = _session.GetCurrency(CurrencyType.ArcaneDust);

            if (_session.Profile.OwnedSpiritIds.Count > 0 && _session.GetSpiritStar(_selectedSpiritId) <= 0 && _spiritTab == 1)
                _selectedSpiritId = _session.Profile.EquippedSpiritIds[0] >= 0
                    ? _session.Profile.EquippedSpiritIds[0]
                    : _session.Profile.OwnedSpiritIds[0];
            _selectedSpiritId = Mathf.Clamp(_selectedSpiritId, 0, SkillAndTalentConfig.Spirits.Length - 1);

            string[] tabs = { "剑灵", "培养", "唤灵", "图鉴" };
            bool[] tabDots = { false, HasAnySpiritReadyToStarUp(), tickets >= 1, false };
            string resTxt = _spiritTab == 1
                ? $"红晶 {UiTokens.FormatCompactNum(dust)}  |  铜钱 {UiTokens.FormatCompactNum(gold)}  |  唤灵符 {UiTokens.FormatCompactNum(tickets)}"
                : $"唤灵符 {UiTokens.FormatCompactNum(tickets)}  |  灵玉 {UiTokens.FormatCompactNum(jade)}  |  保底 {_session.Profile.SpiritPityCounter}/30";
            SetFullHeader($"剑灵阁 · {tabs[_spiritTab]}", "ic_jade", resTxt, "ui_talent_bg", true);

            BuildBottomHexTabs(tabs, _spiritTab, idx =>
            {
                _spiritTab = idx;
                if (idx != 2) _spiritNotice = "";
                RebuildContent(DrawerKind.Spirit);
            }, tabDots);

            // Tab 2（九霄唤灵）独享全高沉浸活态神坛，彻底告别旧版重复 4×2 网格！
            if (_spiritTab == 2)
            {
                BuildLivingSummonAltarPage(tickets, jade);
                return;
            }

            // 其余页签：上半区 2.5D 仙山莲台大舞台 + 下半区清爽宣纸底座
            BuildSpiritShowcaseStage(_selectedSpiritId);

            var deck = UiTokens.MakeStretch("SpiritDeck", _fullBody, 0f, 0f, 0f, 514f);
            UiTokens.AddImage(deck, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            switch (_spiritTab)
            {
                case 0: BuildSpiritLineupDeck(deck, gold, dust, tickets); break;
                case 1: BuildSpiritCultivateDeck(deck, gold, dust); break;
                default: BuildSpiritCodexDeck(deck); break;
            }
        }

        void BuildSpiritShowcaseStage(int sid)
        {
            var def = SkillAndTalentConfig.Spirits[sid];
            int star = _session.GetSpiritStar(sid);
            int lv = Math.Max(1, _session.GetSpiritLevel(sid));
            bool owned = star > 0;
            bool eq0 = _session.Profile.EquippedSpiritIds[0] == sid;
            bool eq1 = _session.Profile.EquippedSpiritIds[1] == sid;
            int rIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
            Color elemCol = ArtLib.Hex(def.ColorHex);
            var spec = SpiritMotionSpec.Get(sid);

            var stage = UiTokens.MakeRect("SpiritStage", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1036f, 504f));
            UiTokens.AddImage(stage, UiTokens.UiSprite("ui_spirit_stage_bg"), Color.white, true, Image.Type.Simple);

            // 莲台投影 + 双层光学八卦剑阵（纯黑底提取，加法透光！）+ 柔和元素气晕
            var shadowRt = UiTokens.MakeRect("StageShadow", stage, new Vector2(0.5f, 0.23f), new Vector2(0.5f, 0.23f), new Vector2(0f, 2f), new Vector2(210f, 40f));
            var shadowImg = UiTokens.AddImage(shadowRt, ArtLib.CircleSoft, new Color(0.05f, 0.07f, 0.10f, 0.46f), false, Image.Type.Simple);

            var mandalaSpr = UiTokens.UiSprite("fx_gacha_mandala") ?? ArtLib.CircleRing;
            var ringOuterRt = UiTokens.MakeRect("StageRingOuter", stage, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(364f, 364f));
            var ringOuterImg = UiTokens.AddImage(ringOuterRt, mandalaSpr, new Color(elemCol.r, elemCol.g, elemCol.b, owned ? 0.46f : 0.16f), false, Image.Type.Simple);
            ringOuterImg.material = ArtLib.OpticalGlowSoftMat;

            var ringInnerRt = UiTokens.MakeRect("StageRingInner", stage, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(256f, 256f));
            var ringInnerImg = UiTokens.AddImage(ringInnerRt, ArtLib.CircleRing, new Color(spec.SecondaryColor.r, spec.SecondaryColor.g, spec.SecondaryColor.b, owned ? 0.44f : 0.14f), false, Image.Type.Simple);
            ringInnerImg.material = ArtLib.OpticalGlowSoftMat;

            var auraRt = UiTokens.MakeRect("StageAura", stage, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(340f, 340f));
            var auraImg = UiTokens.AddImage(auraRt, ArtLib.CircleSoft, new Color(elemCol.r, elemCol.g, elemCol.b, owned ? 0.36f : 0.14f), false, Image.Type.Simple);
            auraImg.material = ArtLib.OpticalGlowSoftMat;

            // 中央绝对主角：316×316 高清 2.5D 雕刻剑灵，赋能 Spirit25D 边缘光扫光 + 点触试演绝技！
            var bodyRt = UiTokens.MakeRect("HeroSpirit", stage, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(316f, 316f));
            var bodyImg = UiTokens.AddImage(bodyRt, UiTokens.UiSprite($"spirit_{sid}"),
                owned ? Color.white : new Color(0.52f, 0.55f, 0.62f, 0.86f), true, Image.Type.Simple);
            bodyImg.preserveAspect = true;

            _spiritStageAnim = stage.gameObject.AddComponent<UiSpiritStageAnimator>();
            _spiritStageAnim.Init(sid, owned, stage, bodyRt, shadowRt, shadowImg, ringOuterRt, ringInnerRt, auraImg);
            if (_triggerSpiritCastOnNextBuild)
            {
                _triggerSpiritCastOnNextBuild = false;
                _spiritStageAnim.TriggerShowcaseCast(false);
            }

            bodyRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                _spiritStageAnim?.TriggerShowcaseCast(true);
            });

            // 左上木纹名牌（严格遵守 ui_plaque_wood 18px 内金框净空，28/26px 清晰大字！）
            var nameTag = UiTokens.MakeRect("NamePlaque", stage, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(16f, -14f), new Vector2(360f, 134f));
            UiTokens.AddImage(nameTag, UiTokens.UiSprite("ui_plaque_wood"), Color.white);
            _cultStageNameTxt = UiTokens.AddText(UiTokens.MakeRect("T1", nameTag, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(314f, 42f)),
                owned ? $"{def.Name}  Lv.{lv}" : $"{def.Name}  未得", 28, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

            string starsTxt = owned ? new string('★', star) : "未契约";
            string rarityHex = ColorUtility.ToHtmlStringRGB(UiTokens.RaritySlotColors[rIdx]);
            string starLine = owned
                ? $"<color=#{rarityHex}>{SimBalance.RarityNames[rIdx]}</color>  <color=#FFD84A>{starsTxt}</color>"
                : $"<color=#{rarityHex}>{SimBalance.RarityNames[rIdx]}</color> · 未契约";
            UiTokens.AddText(UiTokens.MakeRect("T2", nameTag, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(314f, 40f)),
                starLine, 26, Color.white, TextAnchor.MiddleCenter, true, true);

            // 右上极简绝技微牌
            var skCard = UiTokens.MakeRect("SkCard", stage, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -14f), new Vector2(356f, 124f));
            UiTokens.AddImage(skCard, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.08f, 0.06f, 0.84f));
            UiTokens.AddText(UiTokens.MakeRect("SkT", skCard, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(326f, 96f)),
                $"<color=#{def.ColorHex}>{def.SkillName}</color>\n{def.SkillDesc}", 26, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleCenter, true, true).lineSpacing = 1.16f;

            // 左下状态微标（明确区分 主战伴飞 / 助战护法 + 双灵合击羁绊激活提示！）
            var activeBond = _session.ActiveSpiritBond;
            var myBond = GameSession.FindBondForSpirit(sid, out int partnerId);
            bool isMyBondActive = activeBond != null && myBond != null && activeBond.Id == myBond.Id;

            var statePill = UiTokens.MakeRect("StatePill", stage, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 12f), new Vector2(316f, 48f));
            Color pillBg = isMyBondActive ? new Color(0.58f, 0.24f, 0.08f, 0.94f)
                : (eq0 ? new Color(0.56f, 0.36f, 0.06f, 0.90f)
                : (eq1 ? new Color(0.10f, 0.44f, 0.38f, 0.90f) : new Color(0.10f, 0.08f, 0.06f, 0.78f)));
            UiTokens.AddImage(statePill, UiTokens.UiSprite("ui_res_ribbon"), pillBg);
            string stateTxt = isMyBondActive ? $"★ 合击【{activeBond.Name}】已启"
                : (eq0 ? "主战 · 伴飞出战" : (eq1 ? "助战 · 护法秘技" : "点剑灵试绝技"));
            UiTokens.AddText(statePill, stateTxt, 26, isMyBondActive ? ArtLib.Hex("FFE97A") : (eq0 ? ArtLib.Hex("FFE99A") : (eq1 ? ArtLib.Hex("A8FFE8") : ArtLib.Hex("E8DFC8"))),
                TextAnchor.MiddleCenter, true, true);

            // 右下全灵总加成微标（激活双灵合击时直接标出合击技名与属性，直观强感知！）
            _session.GetSpiritTotalBonusSummary(out int totAtk, out int totHp, out float totAura, out int ownedCnt);
            var sumPill = UiTokens.MakeRect("BonusPill", stage, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-16f, 12f), new Vector2(666f, 48f));
            UiTokens.AddImage(sumPill, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.08f, 0.06f, 0.86f));
            string sumText = activeBond != null
                ? $"★ 双灵合击【{activeBond.ComboName}】({activeBond.PassiveDesc})"
                : (myBond != null && partnerId >= 0
                    ? $"搭档【{SkillAndTalentConfig.Spirits[partnerId].Name}】同阵激活【{myBond.Name}】合击"
                    : $"全灵 攻+{totAtk:N0} · 血+{totHp:N0} · 光环+{totAura * 100f:0.#}%");
            _cultBonusPillTxt = UiTokens.AddText(UiTokens.MakeStretch("Txt", sumPill, 12f, 2f, 12f, 2f),
                sumText, 26, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
        }

        // ==================== 子页签 0：剑灵主阵（4×2 浮雕品阶大卡 + 一站式操作条） ====================

        void BuildSpiritLineupDeck(RectTransform deck, int gold, int dust, int tickets)
        {
            for (int i = 0; i < SkillAndTalentConfig.Spirits.Length; i++)
            {
                int sid = i;
                var def = SkillAndTalentConfig.Spirits[i];
                int star = _session.GetSpiritStar(sid);
                int lv = Math.Max(1, _session.GetSpiritLevel(sid));
                int shards = _session.GetSpiritShards(sid);
                bool owned = star > 0;
                bool sel = sid == _selectedSpiritId;
                bool eq0 = _session.Profile.EquippedSpiritIds[0] == sid;
                bool eq1 = _session.Profile.EquippedSpiritIds[1] == sid;
                bool canStar = owned && star < 5 && shards >= _session.GetSpiritStarUpNeed(star);

                int col = i % 4;
                int row = i / 4;
                float x = -369f + col * 246f;
                float y = -20f - row * 348f;

                var tile = UiTokens.MakeRect($"SpCard_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(236f, 332f));

                if (sel)
                {
                    var selRim = UiTokens.MakeStretch("SelRim", tile, -5f, -5f, -5f, -5f);
                    UiTokens.AddImage(selRim, ArtLib.RoundedBox, ArtLib.Hex("FFD84A"));
                }

                // 使用全新 4 阶浮雕鎏金品阶画框底板，整页卡片瞬间脱离平淡塑料感！
                var tierFrameSpr = UiTokens.UiSprite(SpiritGachaCeremonyView.TierFrameKey(def.Rarity)) ?? UiTokens.UiSprite("ui_slot_equipped");
                var bgImg = UiTokens.AddImage(UiTokens.MakeStretch("Bg", tile), tierFrameSpr,
                    owned ? Color.white : new Color(0.52f, 0.52f, 0.56f, 0.92f), true, Image.Type.Simple);
                bgImg.preserveAspect = false;

                var artRt = UiTokens.MakeRect("Art", tile, new Vector2(0.5f, 0.60f), new Vector2(0.5f, 0.60f), Vector2.zero, new Vector2(170f, 170f));
                var artImg = UiTokens.AddImage(artRt, UiTokens.UiSprite($"spirit_{i}"),
                    owned ? Color.white : new Color(0.38f, 0.40f, 0.46f, 0.85f), false, Image.Type.Simple);
                artImg.preserveAspect = true;
                if (sel && owned)
                    artRt.gameObject.AddComponent<UiCardIdlePulse>().Init(3.2f, 0.036f, i * 0.7f);

                // 严格内嵌于浮雕品阶框暗场窗内（左右各让出 18px、底让出 15px，26px 硬底线清晰可读！）
                var foot = UiTokens.MakeRect("Foot", tile, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 15f), new Vector2(-36f, 72f));
                foot.pivot = new Vector2(0.5f, 0f);
                UiTokens.AddImage(foot, ArtLib.RoundedBox, new Color(0.05f, 0.06f, 0.10f, 0.88f));

                if (owned)
                {
                    UiTokens.AddText(UiTokens.MakeRect("Stars", foot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(194f, 32f)),
                        new string('★', star), 26, ArtLib.Hex("FFD84A"), TextAnchor.MiddleCenter, true, true);
                }
                UiTokens.AddText(UiTokens.MakeRect("Nm", foot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(194f, 36f)),
                    def.Name, 26, owned ? Color.white : ArtLib.Hex("C8C0B4"), TextAnchor.MiddleCenter, true, true);

                // 左上高对比圆角角标（内缩避开浮雕四角：主 = 亮金底深墨字，助 = 翠玉底亮白字）
                if (eq0 || eq1)
                {
                    var badge = UiTokens.MakeRect("SlotTag", tile, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -18f), new Vector2(48f, 38f));
                    badge.pivot = new Vector2(0f, 1f);
                    UiTokens.AddImage(badge, ArtLib.RoundedBox, ArtLib.Hex("1A120A"));
                    var badgeIn = UiTokens.MakeStretch("In", badge, 2.5f, 2.5f, 2.5f, 2.5f);
                    UiTokens.AddImage(badgeIn, ArtLib.RoundedBox, eq0 ? ArtLib.Hex("F5C238") : ArtLib.Hex("1F9C84"));
                    UiTokens.AddText(badgeIn, eq0 ? "主" : "助", 26, eq0 ? UiTokens.TextDark : Color.white, TextAnchor.MiddleCenter, !eq0, true);
                }

                // 右上等级墨金微胶囊（自带深底高对比，绝不压糊传说亮金角雕！）
                var lvRt = UiTokens.MakeRect("LvTag", tile, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(canStar ? -36f : -18f, -18f), new Vector2(96f, 36f));
                lvRt.pivot = new Vector2(1f, 1f);
                UiTokens.AddImage(lvRt, ArtLib.RoundedBox, new Color(0.05f, 0.06f, 0.11f, 0.86f));
                UiTokens.AddText(UiTokens.MakeStretch("T", lvRt, 4f, 0f, 4f, 0f),
                    owned ? $"Lv.{lv}" : "未得", 26, owned ? ArtLib.Hex("FFF6D2") : ArtLib.Hex("C8C0B4"), TextAnchor.MiddleCenter, true, true);

                if (canStar)
                    UiTokens.MakeRedDot(tile, new Vector2(-14f, -14f), 18f, startActive: true);

                tile.gameObject.AddComponent<UiPressScale>();
                tile.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    bool changed = _selectedSpiritId != sid;
                    _selectedSpiritId = sid;
                    _spiritNotice = "";
                    if (changed)
                    {
                        _triggerSpiritCastOnNextBuild = owned;
                        ProceduralSfx.I?.Play("click", 0.48f);
                        RebuildContent(DrawerKind.Spirit);
                    }
                    else
                    {
                        _spiritStageAnim?.TriggerShowcaseCast(true);
                    }
                });
            }

            BuildSpiritUnifiedActionBar(deck, gold, dust, tickets);
        }

        void BuildSpiritUnifiedActionBar(RectTransform deck, int gold, int dust, int tickets)
        {
            int sid = _selectedSpiritId;
            var def = SkillAndTalentConfig.Spirits[sid];
            int star = _session.GetSpiritStar(sid);
            int lv = Math.Max(1, _session.GetSpiritLevel(sid));
            int shards = _session.GetSpiritShards(sid);
            bool owned = star > 0;
            bool eq0 = _session.Profile.EquippedSpiritIds[0] == sid;
            bool eq1 = _session.Profile.EquippedSpiritIds[1] == sid;
            bool isEq = eq0 || eq1;

            var bar = UiTokens.MakeRect("ActionBar", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -720f), new Vector2(996f, 188f));
            UiTokens.AddImage(bar, UiTokens.UiSprite("ui_parchment_card"), ArtLib.Hex("F8EED8"));

            StatAggregator.CalcSpiritContribution(sid, lv, Math.Max(1, star), isEq, out int curAtk, out int curHp, out float curAura, out _);
            string roleTag = def.Role == SpiritRole.Burst ? "爆发" : (def.Role == SpiritRole.Heal ? "治愈" : "护盾");

            var sumTxt = UiTokens.AddText(UiTokens.MakeRect("Summary", bar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(968f, 44f)),
                !string.IsNullOrEmpty(_spiritNotice)
                    ? $"★ {_spiritNotice}"
                    : (owned
                        ? $"{def.Name} · {roleTag} · 攻+{curAtk:N0} · 血+{curHp:N0} · 光环+{curAura * 100f:0.#}%"
                        : $"{def.Name} · {roleTag} · 基础 攻+{def.BaseAtk} · 血+{def.BaseHp} · 全队光环"),
                26, !string.IsNullOrEmpty(_spiritNotice) ? ArtLib.Hex("A83A10") : UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            if (!owned)
            {
                string goTxt = tickets > 0 ? $"前往唤灵 (符 ×{tickets})" : "前往九霄唤灵";
                UiTokens.MakeComicButton(bar, "GoSummonBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(520f, 96f),
                    goTxt, UiBtnStyle.Gold, 34, () =>
                    {
                        _spiritTab = 2;
                        ProceduralSfx.I?.Play("click", 0.55f);
                        RebuildContent(DrawerKind.Spirit);
                    });
                return;
            }

            // 按钮 1：设为主战 / 设为护法 / 卸下（支持一键换主战，彻底直观！）
            string eqLabel = eq0 ? "卸下主战" : (eq1 ? "转为主战" : (_session.Profile.EquippedSpiritIds[0] < 0 ? "主战出战" : (_session.Profile.EquippedSpiritIds[1] < 0 ? "护法助战" : "替换护法")));
            UiTokens.MakeComicButton(bar, "DeployBtn", new Vector2(0.5f, 0f), new Vector2(-326f, 18f), new Vector2(292f, 98f),
                eqLabel, eq0 ? UiBtnStyle.Stone : UiBtnStyle.Gold, 32, () =>
                {
                    if (eq0) _session.EquipSpirit(0, -1);
                    else if (eq1) _session.EquipSpirit(0, sid); // 护法直接升任主战（原主战顺滑换至护法位）
                    else _session.EquipSpirit(_session.Profile.EquippedSpiritIds[0] < 0 ? 0 : 1, sid);
                    _triggerSpiritCastOnNextBuild = !eq0;
                    ProceduralSfx.I?.Play("equip", 0.65f);
                    _onChanged?.Invoke();
                    RebuildContent(DrawerKind.Spirit);
                });

            // 按钮 2：一键升级（按钮内直接预览预计战力增量，点击前就有强感知预期！）
            int gCost = _session.GetSpiritLevelUpGoldCost(sid);
            int dCost = _session.GetSpiritLevelUpDustCost(sid);
            bool canLv = lv < 60 && gold >= gCost && dust >= dCost;
            int lvPwDelta = lv < 60 ? _session.PreviewSpiritLevelUpPowerDelta(sid) : 0;
            string lvLabel = lv >= 60
                ? "已满级"
                : (lvPwDelta > 0 ? $"升级 ({dCost}晶)\n<size=26>+{lvPwDelta:N0}</size>" : $"升级 ({dCost}晶)");
            var qLvBtn = UiTokens.MakeComicButton(bar, "QuickLvBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(326f, 98f),
                lvLabel, canLv ? UiBtnStyle.Gold : UiBtnStyle.Stone, 29, () =>
                {
                    if (lv >= 60)
                    {
                        _spiritNotice = $"【{def.Name}】已达满级 Lv.60！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Spirit);
                        return;
                    }
                    if (!canLv)
                    {
                        _spiritNotice = dust < dCost
                            ? $"红晶差 {dCost - dust:N0} · 去【红晶矿洞/分解装备】立赚！"
                            : $"铜钱差 {gCost - gold:N0} · 去【红晶矿洞/主线刷怪】立赚！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Spirit);
                        return;
                    }
                    _spiritNotice = "";
                    int pwBefore = _session.Battle.Stats.TotalPower;
                    if (_session.TryLevelUpSpirit(sid))
                    {
                        _triggerSpiritCastOnNextBuild = true;
                        ProceduralSfx.I?.PlayCombo("upgrade", 0.80f);
                        ShadowForge.Platform.Haptics.Light();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Spirit);
                        int pwGain = _session.Battle.Stats.TotalPower - pwBefore;
                        StatAggregator.CalcSpiritContribution(sid, Math.Min(60, lv + 1), star, isEq, out int nAtk, out int nHp, out _, out _);
                        _spiritStageAnim?.ShowPowerGainPop(pwGain, nAtk - curAtk, nHp - curHp);
                    }
                }, true);
            var qLvT = qLvBtn.GetComponentInChildren<Text>();
            if (qLvT != null) qLvT.lineSpacing = 1.04f;

            // 按钮 3：升星突破（可突破时直显预期暴涨战力；碎片不足时零静默提示差额！）
            int needShards = _session.GetSpiritStarUpNeed(star);
            bool canStar = star < 5 && shards >= needShards;
            int starPwDelta = star < 5 ? _session.PreviewSpiritStarUpPowerDelta(sid) : 0;
            string starLabel = star >= 5
                ? "已满5星"
                : (canStar && starPwDelta > 0 ? $"升星突破\n<size=26>+{starPwDelta:N0}</size>" : $"升星 {shards}/{needShards}");
            var qStBtn = UiTokens.MakeComicButton(bar, "QuickStarBtn", new Vector2(0.5f, 0f), new Vector2(326f, 18f), new Vector2(292f, 98f),
                starLabel, canStar ? UiBtnStyle.Jade : UiBtnStyle.Stone, 29, () =>
                {
                    if (star >= 5)
                    {
                        _spiritNotice = $"【{def.Name}】已满 5 星圆满！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Spirit);
                        return;
                    }
                    if (!canStar)
                    {
                        _spiritNotice = $"同名碎片还差 {needShards - shards} 片 · 切【唤灵】页获取重复剑灵转化！";
                        ProceduralSfx.I?.Play("click", 0.45f);
                        RebuildContent(DrawerKind.Spirit);
                        return;
                    }
                    _spiritNotice = "";
                    int pwBefore = _session.Battle.Stats.TotalPower;
                    if (_session.TryStarUpSpirit(sid))
                    {
                        _triggerSpiritCastOnNextBuild = true;
                        ProceduralSfx.I?.Play("levelup", 0.92f);
                        ShadowForge.Platform.Haptics.Medium();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Spirit);
                        int pwGain = _session.Battle.Stats.TotalPower - pwBefore;
                        StatAggregator.CalcSpiritContribution(sid, lv, Math.Min(5, star + 1), isEq, out int nAtk, out int nHp, out _, out _);
                        _spiritStageAnim?.ShowPowerGainPop(pwGain, nAtk - curAtk, nHp - curHp);
                    }
                }, true);
            var qStT = qStBtn.GetComponentInChildren<Text>();
            if (qStT != null) qStT.lineSpacing = 1.04f;
        }

        // ==================== 子页签 1：剑灵精修培养（原地无闪烁连升 + 升星突破） ====================

        void BuildSpiritCultivateDeck(RectTransform deck, int gold, int dust)
        {
            int sid = _selectedSpiritId;
            var def = SkillAndTalentConfig.Spirits[sid];
            int star = _session.GetSpiritStar(sid);
            int lv = _session.GetSpiritLevel(sid);
            int shards = _session.GetSpiritShards(sid);
            bool owned = star > 0;

            for (int i = 0; i < 8; i++)
            {
                int id = i;
                bool has = _session.GetSpiritStar(i) > 0;
                bool sel = i == sid;
                bool eq0 = _session.Profile.EquippedSpiritIds[0] == i;
                bool eq1 = _session.Profile.EquippedSpiritIds[1] == i;
                var av = UiTokens.MakeRect($"Pick_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-413f + i * 118f, -24f), new Vector2(106f, 106f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", av), UiTokens.UiSprite("ui_slot_equipped"),
                    sel ? ArtLib.Hex("FFD84A") : (has ? UiTokens.RaritySlotColors[Mathf.Clamp((int)SkillAndTalentConfig.Spirits[i].Rarity, 0, 6)] : ArtLib.Hex("6E6860")), true);
                UiTokens.AddIcon(av, "Art", UiTokens.UiSprite($"spirit_{i}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f),
                    has ? Color.white : new Color(0.45f, 0.43f, 0.40f, 0.85f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", av), UiTokens.UiSprite("ui_slot_frame"), Color.white);
                if (eq0 || eq1)
                {
                    var mini = UiTokens.MakeRect("M", av, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -4f), new Vector2(38f, 36f));
                    mini.pivot = new Vector2(0f, 1f);
                    UiTokens.AddImage(mini, ArtLib.WhiteRect, eq0 ? ArtLib.Hex("F5C238") : ArtLib.Hex("1F9C84"));
                    UiTokens.AddText(mini, eq0 ? "主" : "助", 26, eq0 ? UiTokens.TextDark : Color.white, TextAnchor.MiddleCenter, !eq0, true);
                }
                av.gameObject.AddComponent<UiPressScale>();
                av.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedSpiritId = id;
                    _triggerSpiritCastOnNextBuild = has;
                    ProceduralSfx.I?.Play("click", 0.45f);
                    RebuildContent(DrawerKind.Spirit);
                });
            }

            if (!owned)
            {
                var emptyCard = UiTokens.MakeRect("EmptyCult", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(944f, 296f));
                UiTokens.AddImage(emptyCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddText(UiTokens.MakeRect("T", emptyCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(860f, 68f)),
                    $"尚未结契【{def.Name}】", 34, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
                UiTokens.MakeComicButton(emptyCard, "GoSummon", new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(440f, 96f),
                    "前往九霄唤灵", UiBtnStyle.Gold, 34, () =>
                    {
                        _spiritTab = 2;
                        ProceduralSfx.I?.Play("click", 0.5f);
                        RebuildContent(DrawerKind.Spirit);
                    });
                return;
            }

            // 卡片 1：等级进阶（操作前精准预览战力增量 + 原地秒刷零闪屏 + 长按连升双层战力飙升反馈！）
            _cultBindSpiritId = sid;
            var lvCard = UiTokens.MakeRect("LvCard", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -144f), new Vector2(968f, 360f));
            UiTokens.AddImage(lvCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            _cultLvHdrTxt = UiTokens.AddText(UiTokens.MakeRect("Hdr", lvCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(912f, 44f)),
                "", 30, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            // 高亮预计战力飙升胶囊（操作前即强感知本次升级的精确总战力增益！）
            var pwPill = UiTokens.MakeRect("PwPreviewPill", lvCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -68f), new Vector2(672f, 48f));
            UiTokens.AddImage(pwPill, ArtLib.RoundedBox, new Color(0.16f, 0.11f, 0.06f, 0.90f));
            _cultPwPreviewTxt = UiTokens.AddText(UiTokens.MakeStretch("T", pwPill, 14f, 2f, 14f, 2f),
                "", 26, ArtLib.Hex("FFE67C"), TextAnchor.MiddleCenter, true, true);

            _cultDiffTxt = UiTokens.AddText(UiTokens.MakeRect("Diff", lvCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -124f), new Vector2(936f, 44f)),
                "", 26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            var track = UiTokens.MakeRect("DustTrack", lvCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 128f), new Vector2(844f, 48f));
            UiTokens.AddImage(track, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var trIn = UiTokens.MakeStretch("In", track, 4f, 4f, 4f, 4f);
            UiTokens.AddImage(trIn, ArtLib.WhiteRect, ArtLib.Hex("594E43"));
            _cultDustFill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", trIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("F2A824"), false, Image.Type.Filled);
            _cultDustFill.fillMethod = Image.FillMethod.Horizontal;
            _cultDustTxt = UiTokens.AddText(track, "", 26, Color.white, TextAnchor.MiddleCenter, true, true, false);

            var btn = UiTokens.MakeComicButton(lvCard, "LvUpBtn", new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(490f, 94f),
                "升级 (长按连升)", UiBtnStyle.Gold, 32, null, true);
            _cultLvBtn = btn;
            _cultLvBtnImg = btn.GetComponent<Image>();
            _cultLvBtnTxt = btn.GetComponentInChildren<Text>();

            var hold = btn.gameObject.AddComponent<UiHoldRepeatButton>();
            hold.Bind(
                onStep: () =>
                {
                    int beforePw = _session.Battle.Stats.TotalPower;
                    int bLv = Math.Max(1, _session.GetSpiritLevel(sid));
                    int bStar = Math.Max(1, _session.GetSpiritStar(sid));
                    bool bEq = _session.Profile.EquippedSpiritIds[0] == sid || _session.Profile.EquippedSpiritIds[1] == sid;
                    StatAggregator.CalcSpiritContribution(sid, bLv, bStar, bEq, out int bAtk, out int bHp, out _, out _);
                    if (_session.TryLevelUpSpirit(sid))
                    {
                        int afterPw = _session.Battle.Stats.TotalPower;
                        StatAggregator.CalcSpiritContribution(sid, bLv + 1, bStar, bEq, out int aAtk, out int aHp, out _, out _);
                        ProceduralSfx.I?.PlayCombo("upgrade", 0.80f);
                        ShadowForge.Platform.Haptics.Light();
                        _spiritStageAnim?.TriggerShowcaseCast(false);
                        _spiritStageAnim?.ShowPowerGainPop(afterPw - beforePw, aAtk - bAtk, aHp - bHp);
                        _onChanged?.Invoke();
                        RefreshSpiritCultivateInPlace();
                    }
                },
                canContinue: () =>
                {
                    int cLv = _session.GetSpiritLevel(sid);
                    return cLv < 60
                        && _session.GetCurrency(CurrencyType.Gold) >= _session.GetSpiritLevelUpGoldCost(sid)
                        && _session.GetCurrency(CurrencyType.ArcaneDust) >= _session.GetSpiritLevelUpDustCost(sid);
                },
                onBlocked: () =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    int cLv = _session.GetSpiritLevel(sid);
                    if (_cultPwPreviewTxt == null) return;
                    if (cLv >= 60)
                    {
                        _cultPwPreviewTxt.text = "已达满级 Lv.60 · 可继续碎片升星突破！";
                        return;
                    }
                    int dMiss = Math.Max(0, _session.GetSpiritLevelUpDustCost(sid) - _session.GetCurrency(CurrencyType.ArcaneDust));
                    int gMiss = Math.Max(0, _session.GetSpiritLevelUpGoldCost(sid) - _session.GetCurrency(CurrencyType.Gold));
                    _cultPwPreviewTxt.text = dMiss > 0
                        ? $"<color=#FFB278>红晶不足（差 {dMiss:N0} · 去红晶矿洞/分解装备）</color>"
                        : $"<color=#FFB278>铜钱不足（差 {gMiss:N0} · 斩妖/红晶矿洞立赚）</color>";
                });

            RefreshSpiritCultivateInPlace();

            // 卡片 2：星级突破（精修 4★→5★ 布局防出框 + 突破战力增量预览，竖向均衡填满宣纸底板）
            int needShards = _session.GetSpiritStarUpNeed(star);
            bool canStar = star < 5 && shards >= needShards;
            int starPwDelta = star < 5 ? _session.PreviewSpiritStarUpPowerDelta(sid) : 0;
            bool isEqSp = _session.Profile.EquippedSpiritIds[0] == sid || _session.Profile.EquippedSpiritIds[1] == sid;

            var starCard = UiTokens.MakeRect("StarCard", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -520f), new Vector2(968f, 304f));
            UiTokens.AddImage(starCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);

            string starHdrTxt = star >= 5
                ? "星级突破：已满 5星  <color=#C47A00>★★★★★</color>"
                : $"星级突破：{star}星 → {star + 1}星  <color=#C47A00>{new string('★', star + 1)}</color>";
            var sHdrT = UiTokens.AddText(UiTokens.MakeRect("SHdr", starCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(586f, 46f)),
                starHdrTxt, 28, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
            sHdrT.rectTransform.pivot = new Vector2(0f, 1f);

            var sDescT = UiTokens.AddText(UiTokens.MakeRect("SDesc", starCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -72f), new Vector2(586f, 40f)),
                "属性 +42% · 光环跃升 · 冷却 -0.2秒", 26, ArtLib.Hex("1E7838"), TextAnchor.MiddleLeft, false, true);
            sDescT.rectTransform.pivot = new Vector2(0f, 1f);

            var starPwPill = UiTokens.MakeRect("StarPwPill", starCard, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -124f), new Vector2(548f, 46f));
            starPwPill.pivot = new Vector2(0f, 1f);
            UiTokens.AddImage(starPwPill, ArtLib.RoundedBox, new Color(0.16f, 0.11f, 0.06f, 0.88f));
            UiTokens.AddText(UiTokens.MakeStretch("T", starPwPill, 14f, 2f, 14f, 2f),
                star >= 5 ? "满星圆满 · 羁绊光环全开" : $"突破预计战力  <color=#62FF7A>+{starPwDelta:N0}</color>",
                26, ArtLib.Hex("FFE67C"), TextAnchor.MiddleLeft, true, true);

            var shTrack = UiTokens.MakeRect("ShardTrack", starCard, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 28f), new Vector2(556f, 46f));
            shTrack.pivot = new Vector2(0f, 0f);
            UiTokens.AddImage(shTrack, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var shIn = UiTokens.MakeStretch("In", shTrack, 4f, 4f, 4f, 4f);
            UiTokens.AddImage(shIn, ArtLib.WhiteRect, ArtLib.Hex("594E43"));
            var shFill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", shIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("46C67E"), false, Image.Type.Filled);
            shFill.fillMethod = Image.FillMethod.Horizontal;
            shFill.fillAmount = star >= 5 ? 1f : Mathf.Clamp01((float)shards / Math.Max(1, needShards));
            UiTokens.AddText(shTrack, star >= 5 ? "已满 5 星" : $"同名碎片 {shards}/{needShards}", 26, Color.white, TextAnchor.MiddleCenter, true, true, false);

            UiTokens.MakeComicButton(starCard, "StarBtn", new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(314f, 102f),
                star >= 5 ? "已满5星" : (canStar ? $"突破 {star + 1}★" : "去唤灵凑片"),
                canStar ? UiBtnStyle.Jade : (star >= 5 ? UiBtnStyle.Stone : UiBtnStyle.Gold), 30, () =>
                {
                    if (star >= 5)
                    {
                        ProceduralSfx.I?.Play("click", 0.45f);
                        return;
                    }
                    if (!canStar)
                    {
                        _spiritTab = 2;
                        _spiritNotice = $"同名碎片还差 {needShards - shards} 片，抽到重复【{def.Name}】自动转碎片！";
                        ProceduralSfx.I?.Play("click", 0.52f);
                        RebuildContent(DrawerKind.Spirit);
                        return;
                    }
                    int beforePw = _session.Battle.Stats.TotalPower;
                    StatAggregator.CalcSpiritContribution(sid, lv, star, isEqSp, out int bAtk, out int bHp, out _, out _);
                    if (_session.TryStarUpSpirit(sid))
                    {
                        int afterPw = _session.Battle.Stats.TotalPower;
                        StatAggregator.CalcSpiritContribution(sid, lv, Math.Min(5, star + 1), isEqSp, out int aAtk, out int aHp, out _, out _);
                        _triggerSpiritCastOnNextBuild = true;
                        ProceduralSfx.I?.Play("levelup", 0.92f);
                        ShadowForge.Platform.Haptics.Medium();
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Spirit);
                        _spiritStageAnim?.ShowPowerGainPop(afterPw - beforePw, aAtk - bAtk, aHp - bHp);
                    }
                }, true);
        }

        void RefreshSpiritCultivateInPlace()
        {
            if (_cultBindSpiritId < 0 || _session == null) return;
            int sid = _cultBindSpiritId;
            var def = SkillAndTalentConfig.Spirits[sid];
            int star = Math.Max(1, _session.GetSpiritStar(sid));
            int lv = Math.Max(1, _session.GetSpiritLevel(sid));
            bool isEq = _session.Profile.EquippedSpiritIds[0] == sid || _session.Profile.EquippedSpiritIds[1] == sid;
            int gold = _session.GetCurrency(CurrencyType.Gold);
            int dust = _session.GetCurrency(CurrencyType.ArcaneDust);
            int gCost = _session.GetSpiritLevelUpGoldCost(sid);
            int dCost = _session.GetSpiritLevelUpDustCost(sid);
            bool canLvUp = lv < 60 && gold >= gCost && dust >= dCost;

            StatAggregator.CalcSpiritContribution(sid, lv, star, isEq, out int curAtk, out int curHp, out float curAura, out _);
            StatAggregator.CalcSpiritContribution(sid, Math.Min(60, lv + 1), star, isEq, out int nxtAtk, out int nxtHp, out float nxtAura, out _);
            int pwDelta = lv < 60 ? _session.PreviewSpiritLevelUpPowerDelta(sid) : 0;
            int curTotalPw = Math.Max(1, _session.Battle.Stats.TotalPower);
            float pctGain = pwDelta * 100f / curTotalPw;

            if (_cultStageNameTxt != null) _cultStageNameTxt.text = $"{def.Name}  Lv.{lv}";
            if (_cultLvHdrTxt != null)
                _cultLvHdrTxt.text = lv >= 60 ? $"{def.Name}   Lv.60（已满级）" : $"{def.Name}   Lv.{lv} → Lv.{lv + 1}";
            if (_cultPwPreviewTxt != null)
            {
                if (lv >= 60)
                    _cultPwPreviewTxt.text = "已臻满级 · 灵力鼎盛";
                else if (pctGain >= 0.5f)
                    _cultPwPreviewTxt.text = $"升 1 级预计战力  <color=#62FF7A>+{pwDelta:N0} (+{pctGain:0.#}%)</color>";
                else
                    _cultPwPreviewTxt.text = $"升 1 级预计战力  <color=#62FF7A>+{pwDelta:N0}</color>";
            }
            if (_cultDiffTxt != null)
                _cultDiffTxt.text = $"攻 {curAtk:N0}→<color=#1E8838>{nxtAtk:N0}</color>  ·  血 {curHp:N0}→<color=#1E8838>{nxtHp:N0}</color>  ·  光环 +{curAura * 100f:0.#}%→<color=#1E8838>+{nxtAura * 100f:0.#}%</color>";
            if (_cultDustFill != null) _cultDustFill.fillAmount = Mathf.Clamp01((float)dust / Math.Max(1, dCost));
            if (_cultDustTxt != null) _cultDustTxt.text = $"红晶 {dust:N0}/{dCost:N0}  ·  铜钱 {gold:N0}/{gCost:N0}";
            if (_cultLvBtn != null) _cultLvBtn.interactable = true;
            if (_cultLvBtnTxt != null) _cultLvBtnTxt.text = lv >= 60 ? "已达满级" : (canLvUp ? "升级 (长按连升)" : "材料不足");
            if (_cultLvBtnImg != null)
            {
                var sp = UiTokens.UiSprite(canLvUp ? "ui_btn_gold" : "ui_btn_stone");
                if (sp != null) _cultLvBtnImg.sprite = sp;
            }
            if (_cultBonusPillTxt != null)
            {
                _session.GetSpiritTotalBonusSummary(out int totAtk, out int totHp, out float totAura, out _);
                _cultBonusPillTxt.text = $"全灵 攻+{totAtk:N0} · 血+{totHp:N0} · 光环+{totAura * 100f:0.#}%";
            }
            UpdateSpiritLiveHeader();
        }

        // ==================== 子页签 2：九霄唤灵台（全高活态水墨神坛 + 双保底舱 + 五幕召唤仪式入口） ====================

        void BuildLivingSummonAltarPage(int tickets, int jade)
        {
            if (_featuredMythicIdx != 7 && _featuredMythicIdx != 6) _featuredMythicIdx = 7;
            var featDef = SkillAndTalentConfig.Spirits[_featuredMythicIdx];
            Color featCol = SpiritGachaCeremonyView.TierGlowColor(featDef.Rarity);
            Color featHi = SpiritGachaCeremonyView.TierHighlightColor(featDef.Rarity);

            var altar = UiTokens.MakeStretch("LivingSummonAltar", _fullBody, 0f, 0f, 0f, 0f);
            var bgImg = UiTokens.AddImage(UiTokens.MakeStretch("AltarBg", altar),
                UiTokens.UiSprite("gacha_altar_bg") ?? UiTokens.UiSprite("ui_spirit_stage_bg"), Color.white, true, Image.Type.Simple);
            bgImg.preserveAspect = false;

            // 活态神坛动效层（双旋八卦阵 + 呼吸光晕 + 12 枚上浮星尘灵粒）
            var fxLayer = UiTokens.MakeStretch("AltarFxLayer", altar);
            var ticker = fxLayer.gameObject.AddComponent<SpiritGachaFxTicker>();

            var auraRt = UiTokens.MakeRect("AltarAura", fxLayer, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(620f, 620f));
            var auraImg = UiTokens.AddImage(auraRt, ArtLib.CircleSoft, new Color(featCol.r, featCol.g, featCol.b, 0.34f), false, Image.Type.Simple);
            auraImg.material = ArtLib.OpticalGlowSoftMat;
            ticker.AuraPulse = auraRt;

            var mandalaSpr = UiTokens.UiSprite("fx_gacha_mandala") ?? ArtLib.CircleRing;
            var outerRt = UiTokens.MakeRect("AltarMandalaOuter", fxLayer, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(580f, 580f));
            var outerImg = UiTokens.AddImage(outerRt, mandalaSpr, new Color(featHi.r, featHi.g, featHi.b, 0.44f), false, Image.Type.Simple);
            outerImg.material = ArtLib.OpticalGlowSoftMat;
            ticker.OuterMandala = outerRt;
            ticker.OuterSpinSpeed = 12f;

            var innerRt = UiTokens.MakeRect("AltarMandalaInner", fxLayer, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), Vector2.zero, new Vector2(390f, 390f));
            var innerImg = UiTokens.AddImage(innerRt, ArtLib.CircleRing, new Color(featCol.r, featCol.g, featCol.b, 0.36f), false, Image.Type.Simple);
            innerImg.material = ArtLib.OpticalGlowSoftMat;
            ticker.InnerMandala = innerRt;
            ticker.InnerSpinSpeed = -20f;

            for (int i = 0; i < 12; i++)
            {
                float sz = 16f + (i % 3) * 8f;
                float px = ((i * 197) % 860) - 430f;
                float py = ((i * 163) % 920) - 420f;
                var mRt = UiTokens.MakeRect($"AltarMote_{i}", fxLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(px, py), new Vector2(sz, sz));
                var mImg = UiTokens.AddImage(mRt, ArtLib.CircleSoft,
                    i % 2 == 0 ? new Color(1f, 0.88f, 0.54f, 0.55f) : new Color(0.52f, 0.94f, 0.88f, 0.48f), false, Image.Type.Simple);
                mImg.material = ArtLib.OpticalGlowMat;
                ticker.Motes.Add((mRt, 36f + (i % 4) * 14f, 22f + (i % 3) * 10f, i * 0.85f, -480f, 520f));
            }

            // 1. 顶部双保底进度舱 + 右上「卡池概率」按钮
            int epicCur = _session.Profile.SpiritPityCounter;
            int orangeCur = _session.Profile.SpiritOrangePity;
            int epicLeft = Math.Max(1, 30 - epicCur);
            int orangeLeft = Math.Max(1, 80 - orangeCur);

            var pityDeck = UiTokens.MakeRect("AltarPityDeck", altar, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-88f, -14f), new Vector2(822f, 158f));
            UiTokens.AddImage(pityDeck, UiTokens.UiSprite("ui_res_ribbon") ?? ArtLib.RoundedBox, new Color(0.06f, 0.08f, 0.14f, 0.88f));

            UiTokens.AddText(UiTokens.MakeRect("PityLine1", pityDeck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(786f, 38f)),
                $"再抽 <color=#DFB0FF>{epicLeft}</color> 次必出史诗+  ·  <color=#FFE066>{orangeLeft}</color> 次必出传说/神话",
                26, ArtLib.Hex("FFF6E2"), TextAnchor.MiddleCenter, true, true);

            // 传说/神话保底进度条
            var barRt = UiTokens.MakeRect("PityBar", pityDeck, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(746f, 42f));
            UiTokens.AddImage(barRt, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var barIn = UiTokens.MakeStretch("In", barRt, 4f, 4f, 4f, 4f);
            UiTokens.AddImage(barIn, ArtLib.WhiteRect, ArtLib.Hex("262B3A"));
            var barFill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", barIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("FFBE3B"), false, Image.Type.Filled);
            barFill.fillMethod = Image.FillMethod.Horizontal;
            barFill.fillAmount = Mathf.Clamp01(orangeCur / 80f);
            UiTokens.AddText(barRt, $"神灵保底 {orangeCur}/80  ·  史诗保底 {epicCur}/30", 26, Color.white, TextAnchor.MiddleCenter, true, true, false);

            UiTokens.AddText(UiTokens.MakeRect("PitySub", pityDeck, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(786f, 36f)),
                string.IsNullOrEmpty(_spiritNotice) ? "重复剑灵自动转同名碎片 ×10 · 用于升星突破" : _spiritNotice,
                26, string.IsNullOrEmpty(_spiritNotice) ? ArtLib.Hex("B8D0D8") : ArtLib.Hex("FFE680"), TextAnchor.MiddleCenter, true, true);

            // 右上「卡池概率」入口钮
            UiTokens.MakeComicButton(altar, "PoolInfoBtn", new Vector2(1f, 1f), new Vector2(-14f, -44f), new Vector2(174f, 98f),
                "卡池概率", UiBtnStyle.Stone, 28, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.50f);
                    OpenSpiritPoolModal();
                });

            // 2. 中央神坛 2.5D 绝世神话剑灵活体悬浮展示（可切换太古剑魂 / 幽冥玄凤！）
            var featRt = UiTokens.MakeRect("FeaturedMythicArt", altar, new Vector2(0.5f, 0.57f), new Vector2(0.5f, 0.57f), Vector2.zero, new Vector2(368f, 368f));
            var featImg = UiTokens.AddImage(featRt, UiTokens.UiSprite($"spirit_{_featuredMythicIdx}"), Color.white, true, Image.Type.Simple);
            featImg.preserveAspect = true;
            _altarFeaturedMat = ArtLib.CreateSpirit25DMaterial(featCol, featHi, 0.48f, 0.32f, 0.0042f);
            featImg.material = _altarFeaturedMat;
            ticker.FeaturedFloat = featRt;
            ticker.FeaturedBasePos = Vector2.zero;

            featRt.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("spirit_cast", 0.60f);
                _featuredMythicIdx = _featuredMythicIdx == 7 ? 6 : 7;
                RebuildContent(DrawerKind.Spirit);
            });

            // 左右极简神话切换微钮
            UiTokens.MakeComicButton(altar, "FeatPrev", new Vector2(0f, 0.57f), new Vector2(22f, 0f), new Vector2(88f, 88f),
                "‹", UiBtnStyle.Stone, 38, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    _featuredMythicIdx = _featuredMythicIdx == 7 ? 6 : 7;
                    RebuildContent(DrawerKind.Spirit);
                });
            UiTokens.MakeComicButton(altar, "FeatNext", new Vector2(1f, 0.57f), new Vector2(-22f, 0f), new Vector2(88f, 88f),
                "›", UiBtnStyle.Stone, 38, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.45f);
                    _featuredMythicIdx = _featuredMythicIdx == 7 ? 6 : 7;
                    RebuildContent(DrawerKind.Spirit);
                });

            // 3. 莲台下方绝世主推名帖（充足木纹金框内边距）
            var featPlaque = UiTokens.MakeRect("FeaturedPlaque", altar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 224f), new Vector2(856f, 144f));
            UiTokens.AddImage(featPlaque, UiTokens.UiSprite("ui_plaque_wood") ?? ArtLib.RoundedBox, Color.white);
            UiTokens.AddText(UiTokens.MakeRect("FName", featPlaque, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(776f, 48f)),
                $"◆ 绝世神话 · {featDef.Name} ◆", 34, featHi, TextAnchor.MiddleCenter, true, true);
            UiTokens.AddText(UiTokens.MakeRect("FSkill", featPlaque, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(776f, 42f)),
                $"<color=#{featDef.ColorHex}>{featDef.SkillName}</color> · {featDef.SkillDesc}  (轻触切换)",
                26, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleCenter, true, true);

            // 4. 底部唤灵双大钮（零静默：资源不足点击明确提示获取途径！）+ 跳过召唤演出复选框
            bool can1 = tickets >= 1 || jade >= 120;
            bool can10 = tickets >= 10 || jade >= 1080;

            var btn1 = UiTokens.MakeComicButton(altar, "Pull1", new Vector2(0.5f, 0f), new Vector2(-244f, 68f), new Vector2(452f, 122f),
                tickets >= 1 ? "单抽唤灵\n<size=26>1 唤灵符</size>" : "单抽唤灵\n<size=26>120 灵玉</size>",
                can1 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 34, () => ExecuteSpiritSummonWithCeremony(false), true);
            var btn1Txt = btn1.GetComponentInChildren<Text>();
            if (btn1Txt != null) btn1Txt.lineSpacing = 1.05f;

            var btn10 = UiTokens.MakeComicButton(altar, "Pull10", new Vector2(0.5f, 0f), new Vector2(244f, 68f), new Vector2(452f, 122f),
                tickets >= 10 ? "十连唤灵\n<size=26>10 唤灵符</size>" : "十连唤灵\n<size=26>1080 灵玉</size>",
                can10 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 34, () => ExecuteSpiritSummonWithCeremony(true), true);
            var btn10Txt = btn10.GetComponentInChildren<Text>();
            if (btn10Txt != null) btn10Txt.lineSpacing = 1.05f;

            // 十连按钮右上「高阶福利」小角标
            var tenBadge = UiTokens.MakeRect("TenTag", btn10.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-10f, 16f), new Vector2(174f, 40f));
            tenBadge.pivot = new Vector2(1f, 1f);
            UiTokens.AddImage(tenBadge, ArtLib.RoundedBox, ArtLib.Hex("C8281E"));
            UiTokens.AddText(tenBadge, "九折·冲保底", 26, ArtLib.Hex("FFF6C8"), TextAnchor.MiddleCenter, true, true);

            // 跳过召唤演出复选框（自带 raycast=true 触控底图，勾选后十连/单抽直出庆典结算！）
            bool skipSpiritAnim = _session.Profile.GetExtInt("skip_spirit_gacha_anim", 0) != 0;
            var skipSpiritRow = UiTokens.MakeRect("SkipSpiritGachaRow", altar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(360f, 54f));
            UiTokens.AddImage(skipSpiritRow, ArtLib.RoundedBox, new Color(0.06f, 0.08f, 0.14f, 0.78f), true);
            UiTokens.AddIcon(skipSpiritRow, "Cb", UiTokens.UiSprite(skipSpiritAnim ? "ui_checkbox_on" : "ui_checkbox_off"),
                new Vector2(0f, 0.5f), new Vector2(28f, 0f), new Vector2(38f, 38f));
            var skSpTxt = UiTokens.AddText(UiTokens.MakeRect("T", skipSpiritRow, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(78f, 0f), new Vector2(-82f, 42f)),
                "跳过召唤演出（直出结果）", 26, ArtLib.Hex("FFE9A6"), TextAnchor.MiddleLeft, true, true);
            skSpTxt.rectTransform.pivot = new Vector2(0f, 0.5f);
            skipSpiritRow.gameObject.AddComponent<UiPressScale>();
            skipSpiritRow.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                _session.Profile.SetExtInt("skip_spirit_gacha_anim", skipSpiritAnim ? 0 : 1, monotonicMax: false);
                _session.SaveDirty = true;
                RebuildContent(DrawerKind.Spirit);
            });
        }

        void ExecuteSpiritSummonWithCeremony(bool tenPull)
        {
            if (_session == null) return;
            if (!_session.TrySummonSpiritDetailed(tenPull, out var records) || records.Count == 0)
            {
                ProceduralSfx.I?.Play("click", 0.45f);
                _spiritNotice = tenPull ? "十连需 10 唤灵符或 1080 灵玉 · 闯关/每日福利可得！" : "单抽需 1 唤灵符或 120 灵玉 · 闯关/每日福利可得！";
                RebuildContent(DrawerKind.Spirit);
                return;
            }

            _lastSpiritPulls = new List<int>(records.Count);
            int bestId = records[0].SpiritId;
            for (int i = 0; i < records.Count; i++)
            {
                _lastSpiritPulls.Add(records[i].SpiritId);
                if (SkillAndTalentConfig.Spirits[records[i].SpiritId].Rarity > SkillAndTalentConfig.Spirits[bestId].Rarity)
                    bestId = records[i].SpiritId;
            }
            _selectedSpiritId = bestId;
            _spiritNotice = tenPull
                ? $"十连祥瑞！最高结缘【{SkillAndTalentConfig.Spirits[bestId].Name}】"
                : $"唤灵大吉！获得【{SkillAndTalentConfig.Spirits[bestId].Name}】";
            _onChanged?.Invoke();

            bool skipSpiritAnim = _session.Profile.GetExtInt("skip_spirit_gacha_anim", 0) != 0;
            if (_gachaCeremony != null)
                _gachaCeremony.PlayCeremony(records, skipSpiritAnim);
            else
                RebuildContent(DrawerKind.Spirit);
        }

        void OpenSpiritPoolModal()
        {
            ShowSubModal("九霄剑灵卡池与概率", 956f, 830f, body =>
            {
                var rateBar = UiTokens.MakeRect("RateBar", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(896f, 74f));
                UiTokens.AddImage(rateBar, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddText(rateBar, "神话 1.5% · 传说 7% · 史诗 21.5% · 稀有 70%  (30/80保底)",
                    26, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

                for (int i = 0; i < SkillAndTalentConfig.Spirits.Length; i++)
                {
                    int sid = i;
                    var def = SkillAndTalentConfig.Spirits[i];
                    bool owned = _session.GetSpiritStar(i) > 0;
                    int rIdx = Mathf.Clamp((int)def.Rarity, 0, SimBalance.RarityNames.Length - 1);
                    int col = i % 4;
                    int row = i / 4;
                    var cell = UiTokens.MakeRect($"PoolCell_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(-336f + col * 224f, -98f - row * 290f), new Vector2(210f, 274f));

                    var frSpr = UiTokens.UiSprite(SpiritGachaCeremonyView.TierFrameKey(def.Rarity)) ?? UiTokens.UiSprite("ui_slot_equipped");
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", cell), frSpr, Color.white, true, Image.Type.Simple).preserveAspect = false;

                    var pArt = UiTokens.MakeRect("Art", cell, new Vector2(0.5f, 0.59f), new Vector2(0.5f, 0.59f), Vector2.zero, new Vector2(150f, 150f));
                    UiTokens.AddImage(pArt, UiTokens.UiSprite($"spirit_{i}"), Color.white, false, Image.Type.Simple).preserveAspect = true;

                    var ft = UiTokens.MakeRect("Ft", cell, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 14f), new Vector2(-32f, 66f));
                    ft.pivot = new Vector2(0.5f, 0f);
                    UiTokens.AddImage(ft, ArtLib.RoundedBox, new Color(0.05f, 0.06f, 0.10f, 0.88f));
                    UiTokens.AddText(UiTokens.MakeRect("T", ft, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -2f), new Vector2(170f, 30f)),
                        SimBalance.RarityNames[rIdx], 26, SpiritGachaCeremonyView.TierHighlightColor(def.Rarity), TextAnchor.MiddleCenter, true, true);
                    UiTokens.AddText(UiTokens.MakeRect("N", ft, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 2f), new Vector2(170f, 32f)),
                        def.Name, 26, Color.white, TextAnchor.MiddleCenter, true, true);

                    if (owned)
                    {
                        var ownTag = UiTokens.MakeRect("Own", cell, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-14f, -14f), new Vector2(72f, 34f));
                        ownTag.pivot = new Vector2(1f, 1f);
                        UiTokens.AddImage(ownTag, ArtLib.RoundedBox, ArtLib.Hex("1F9C84"));
                        UiTokens.AddText(ownTag, "已得", 26, Color.white, TextAnchor.MiddleCenter, true, true);
                    }

                    cell.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                    {
                        _selectedSpiritId = sid;
                        HideSubModal();
                        _spiritTab = 0;
                        _triggerSpiritCastOnNextBuild = true;
                        RebuildContent(DrawerKind.Spirit);
                    });
                }
            });
        }

        // ==================== 子页签 3：全剑灵 2.5D 画册图鉴 ====================

        void BuildSpiritCodexDeck(RectTransform deck)
        {
            UiTokens.AddText(UiTokens.MakeRect("Hdr", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(968f, 44f)),
                $"已收录 {_session.Profile.OwnedSpiritIds.Count}/8  ·  未上阵亦享 30% 常驻加成",
                28, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            for (int i = 0; i < 8; i++)
            {
                int sid = i;
                var def = SkillAndTalentConfig.Spirits[i];
                bool owned = _session.GetSpiritStar(i) > 0;
                int rIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                int col = i % 2;
                int row = i / 2;
                var card = UiTokens.MakeRect($"Codex_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(col == 0 ? -248f : 248f, -72f - row * 184f), new Vector2(484f, 170f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), owned ? Color.white : new Color(0.80f, 0.76f, 0.69f, 0.90f), true);

                var av = UiTokens.MakeRect("Av", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(114f, 138f));
                av.pivot = new Vector2(0f, 0.5f);
                var frSpr = UiTokens.UiSprite(SpiritGachaCeremonyView.TierFrameKey(def.Rarity)) ?? UiTokens.UiSprite("ui_slot_equipped");
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", av), frSpr, owned ? Color.white : new Color(0.52f, 0.52f, 0.55f, 0.90f), false, Image.Type.Simple).preserveAspect = false;
                var cArt = UiTokens.MakeRect("Art", av, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(96f, 96f));
                UiTokens.AddImage(cArt, UiTokens.UiSprite($"spirit_{i}"), owned ? Color.white : new Color(0.42f, 0.42f, 0.46f, 0.85f), false, Image.Type.Simple).preserveAspect = true;

                string roleTag = def.Role == SpiritRole.Burst ? "爆发" : (def.Role == SpiritRole.Heal ? "治愈" : "护盾");
                var info = UiTokens.MakeRect("Inf", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(146f, 0f), new Vector2(-160f, 132f));
                info.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(info,
                    $"{def.Name} · {roleTag}\n<size=26><color=#5B452F>攻+{def.BaseAtk} · 血+{def.BaseHp}</color></size>",
                    28, owned ? UiTokens.RarityTextOnPaper[rIdx] : UiTokens.TextSub, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.24f;

                card.gameObject.AddComponent<UiPressScale>();
                card.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedSpiritId = sid;
                    _triggerSpiritCastOnNextBuild = owned;
                    ProceduralSfx.I?.Play("click", 0.45f);
                    RebuildContent(DrawerKind.Spirit);
                });
            }
        }
    }
}
