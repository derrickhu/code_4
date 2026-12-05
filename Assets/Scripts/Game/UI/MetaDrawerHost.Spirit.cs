using System;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 剑灵阁全高商业页面（完全对标视频 2 0:33~0:48）：
    /// - 上半区：暗墨水墨仙山莲台展示大舞台（ui_spirit_stage_bg）—— 230px 大尺寸悬浮剑灵立绘 + 品阶名牌 + 主动技能圆章 + 3 枚色块天赋词条 + 属性总加成横带！
    /// - 下半区：宣纸卡组，由底部 4 枚六角页签驱动【上阵 / 培养 / 招募 / 图鉴】！
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        void BuildSpiritHall()
        {
            int jade = _session.GetCurrency(CurrencyType.Jade);
            int tickets = _session.GetCurrency(CurrencyType.SummonTicket);
            int gold = _session.GetCurrency(CurrencyType.Gold);
            int dust = _session.GetCurrency(CurrencyType.ArcaneDust);

            // 若当前选中未拥有，优先自动切到第一只已拥有剑灵，确保大舞台永远生动饱满
            if (_session.Profile.OwnedSpiritIds.Count > 0 && _session.GetSpiritStar(_selectedSpiritId) <= 0 && _spiritTab != 3)
                _selectedSpiritId = _session.Profile.OwnedSpiritIds[0];
            _selectedSpiritId = Mathf.Clamp(_selectedSpiritId, 0, SkillAndTalentConfig.Spirits.Length - 1);

            string[] tabs = { "上阵", "培养", "招募", "图鉴" };
            string resTxt = _spiritTab == 1
                ? $"铜钱 {gold}  |  灵尘 {dust}  |  唤灵符 {tickets}"
                : $"唤灵符 {tickets}  |  灵玉 {jade}  |  保底 {_session.Profile.SpiritPityCounter}/30";
            SetFullHeader($"剑灵阁 · {tabs[_spiritTab]}", "ic_jade", resTxt, "ui_talent_bg", true);

            BuildBottomHexTabs(tabs, _spiritTab, idx =>
            {
                _spiritTab = idx;
                RebuildContent(DrawerKind.Spirit);
            });

            // 1. 上半区全幅暗墨祭坛展示舞台（高 516px，招募页签外常驻展示当前选中剑灵！）
            BuildSpiritShowcaseStage(_selectedSpiritId);

            // 2. 下半区宣纸功能底座（紧接舞台下方 -526px 到底部）
            var deck = UiTokens.MakeStretch("SpiritDeck", _fullBody, 0f, 0f, 0f, 526f);
            UiTokens.AddImage(deck, UiTokens.UiSprite("ui_parchment_panel"), Color.white, true);

            switch (_spiritTab)
            {
                case 0: BuildSpiritLineupDeck(deck); break;
                case 1: BuildSpiritCultivateDeck(deck, gold, dust); break;
                case 2: BuildSpiritSummonDeck(deck, tickets, jade); break;
                default: BuildSpiritCodexDeck(deck); break;
            }
        }

        void BuildSpiritShowcaseStage(int sid)
        {
            var def = SkillAndTalentConfig.Spirits[sid];
            int star = _session.GetSpiritStar(sid);
            int lv = Math.Max(1, _session.GetSpiritLevel(sid));
            bool owned = star > 0;
            int rIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);

            var stage = UiTokens.MakeRect("SpiritStage", _fullBody, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1036f, 514f));
            UiTokens.AddImage(stage, UiTokens.UiSprite("ui_spirit_stage_bg"), Color.white, true, Image.Type.Simple);

            // 左上：剑灵品阶徽标 + 等级星级 + 名称名牌
            var nameTag = UiTokens.MakeRect("NamePlaque", stage, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -18f), new Vector2(316f, 118f));
            UiTokens.AddImage(nameTag, UiTokens.UiSprite("ui_plaque_wood"), Color.white);
            string roleStr = def.Role == SpiritRole.Burst ? "剑气爆发" : (def.Role == SpiritRole.Heal ? "青莲治愈" : "玄甲护盾");
            UiTokens.AddText(UiTokens.MakeRect("T1", nameTag, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(280f, 40f)),
                $"{def.Name}  {(owned ? $"Lv.{lv}" : "未契约")}", 25, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
            UiTokens.AddText(UiTokens.MakeRect("T2", nameTag, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(280f, 34f)),
                $"{SimBalance.RarityNames[rIdx]} · {roleStr}  {(owned ? new string('★', star) : "")}",
                19, UiTokens.RaritySlotColors[rIdx], TextAnchor.MiddleCenter, true, true);

            // 中央大尺寸剑灵立绘（悬浮在手绘仙山莲台光环正中！）
            var glow = UiTokens.MakeRect("Glow", stage, new Vector2(0.5f, 0.57f), new Vector2(0.5f, 0.57f), Vector2.zero, new Vector2(304f, 304f));
            Color gCol = UiTokens.RaritySlotColors[rIdx];
            gCol.a = owned ? 0.32f : 0.14f;
            UiTokens.AddImage(glow, ArtLib.CircleSoft, gCol, false, Image.Type.Simple);

            UiTokens.AddIcon(stage, "HeroSpirit", UiTokens.UiSprite($"spirit_{sid}"), new Vector2(0.5f, 0.57f), Vector2.zero, new Vector2(246f, 246f),
                owned ? Color.white : new Color(0.55f, 0.55f, 0.60f, 0.85f));

            // 右侧：主动助战技 + 3 枚暗墨金边高级天赋词条（收敛高饱和色块，质感瞬间升级！）
            var skCard = UiTokens.MakeRect("SkCard", stage, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -18f), new Vector2(316f, 134f));
            UiTokens.AddImage(skCard, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.08f, 0.06f, 0.90f));
            UiTokens.AddText(UiTokens.MakeRect("SkT", skCard, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(280f, 114f)),
                $"✦ 助战技 · {def.SkillName}\n{def.SkillDesc}", 18, ArtLib.Hex("FFF4DC"), TextAnchor.MiddleLeft, true, true);

            string[] perkLabels =
            {
                $"✦ 攻击 +{Mathf.RoundToInt(def.BaseAtk * (1f + Math.Max(0, star - 1) * 0.45f) * (1f + Math.Max(0, lv - 1) * 0.16f))}",
                $"✦ 气血 +{Mathf.RoundToInt(def.BaseHp * (1f + Math.Max(0, star - 1) * 0.45f) * (1f + Math.Max(0, lv - 1) * 0.16f))}",
                "✦ 图鉴 30% 永久羁绊"
            };
            Color[] perkTextCols = { ArtLib.Hex("FFC27A"), ArtLib.Hex("86F0A8"), ArtLib.Hex("8CE4FF") };
            for (int p = 0; p < 3; p++)
            {
                var pRib = UiTokens.MakeRect($"Perk_{p}", stage, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -166f - p * 48f), new Vector2(272f, 40f));
                pRib.pivot = new Vector2(1f, 1f);
                UiTokens.AddImage(pRib, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.11f, 0.09f, 0.07f, 0.86f));
                UiTokens.AddText(pRib, perkLabels[p], 19, perkTextCols[p], TextAnchor.MiddleCenter, true, true);
            }

            // 舞台底部：「属性总加成」通栏深墨带（对标视频 2 0:34 舞台底部属性汇总！）
            _session.GetSpiritTotalBonusSummary(out int totAtk, out int totHp, out int ownedCnt);
            var sumBar = UiTokens.MakeRect("TotalBonus", stage, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(980f, 54f));
            UiTokens.AddImage(sumBar, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.10f, 0.08f, 0.06f, 0.90f));
            UiTokens.AddText(sumBar, $"✦ 剑灵属性总加成：攻击 +{totAtk:N0}   气血 +{totHp:N0}   已收录 {ownedCnt}/8 只",
                21, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
        }

        // ==================== 子页签 0：出战阵容 + 8剑灵快选 ====================

        void BuildSpiritLineupDeck(RectTransform deck)
        {
            UiTokens.AddText(UiTokens.MakeRect("Hdr", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(880f, 34f)),
                "出战灵阵（2 位主战剑灵 100% 属性生效并实时随行助战 · 其余剑灵 30% 图鉴常驻加成）",
                19, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);

            // 上方 2 张大竖卡（主战位 / 副战位，对标视频 2 0:35 竖幅品阶剑灵出战卡！）
            string[] slotNames = { "主战灵位 · 槽一", "护法灵位 · 槽二" };
            for (int s = 0; s < 2; s++)
            {
                int slotIdx = s;
                int eqId = _session.Profile.EquippedSpiritIds[s];
                bool has = eqId >= 0 && eqId < SkillAndTalentConfig.Spirits.Length;

                var card = UiTokens.MakeRect($"ActiveSlot_{s}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(s == 0 ? -246f : 246f, -62f), new Vector2(468f, 246f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), has ? ArtLib.Hex("F6EBD4") : new Color(0.84f, 0.78f, 0.68f, 0.92f));

                var slotHdr = UiTokens.MakeRect("SHdr", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(260f, 34f));
                UiTokens.AddImage(slotHdr, UiTokens.UiSprite("ui_wood_header"), Color.white);
                UiTokens.AddText(slotHdr, slotNames[s], 19, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);

                if (has)
                {
                    var def = SkillAndTalentConfig.Spirits[eqId];
                    int rIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                    int star = _session.GetSpiritStar(eqId);
                    int lv = _session.GetSpiritLevel(eqId);

                    var av = UiTokens.MakeRect("Av", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, -12f), new Vector2(138f, 138f));
                    av.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", av), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rIdx]);
                    UiTokens.AddIcon(av, "Art", UiTokens.UiSprite($"spirit_{eqId}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124f, 124f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", av), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                    var infoRt = UiTokens.MakeRect("Inf", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(176f, 8f), new Vector2(-190f, 118f));
                    infoRt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(infoRt, $"{def.Name}  Lv.{lv}\n{new string('★', star)}\n{def.SkillName}", 20, UiTokens.RarityTextOnPaper[rIdx], TextAnchor.MiddleLeft, false, true);

                    UiTokens.MakeComicButton(card, "Remove", new Vector2(1f, 0f), new Vector2(-18f, 18f), new Vector2(142f, 50f),
                        "卸 下", UiBtnStyle.Stone, 19, () =>
                        {
                            _session.EquipSpirit(slotIdx, -1);
                            ProceduralSfx.I?.Play("click", 0.5f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Spirit);
                        });
                }
                else
                {
                    UiTokens.AddText(card, "空置灵位\n点击下方已契约剑灵即可上阵", 20, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false);
                }
            }

            // 下方 8 剑灵方阵（4×2，点击切换大舞台预览，已拥有可直接一键上阵！）
            for (int i = 0; i < SkillAndTalentConfig.Spirits.Length; i++)
            {
                int sid = i;
                var def = SkillAndTalentConfig.Spirits[i];
                int star = _session.GetSpiritStar(sid);
                bool owned = star > 0;
                bool sel = sid == _selectedSpiritId;
                bool eq0 = _session.Profile.EquippedSpiritIds[0] == sid;
                bool eq1 = _session.Profile.EquippedSpiritIds[1] == sid;
                int rIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);

                int col = i % 4;
                int row = i / 4;
                float x = -362f + col * 241f;
                float y = -326f - row * 194f;

                var tile = UiTokens.MakeRect($"SpTile_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(226f, 182f));
                UiTokens.AddImage(tile, UiTokens.UiSprite("ui_parchment_card"), sel ? ArtLib.Hex("FFF1C4") : (owned ? Color.white : new Color(0.76f, 0.72f, 0.65f, 0.90f)));

                var av = UiTokens.MakeRect("Av", tile, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -14f), new Vector2(82f, 82f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", av), UiTokens.UiSprite("ui_slot_equipped"), owned ? UiTokens.RaritySlotColors[rIdx] : ArtLib.Hex("7C7468"));
                UiTokens.AddIcon(av, "Art", UiTokens.UiSprite($"spirit_{i}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(74f, 74f),
                    owned ? Color.white : new Color(0.45f, 0.43f, 0.40f, 0.85f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", av), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                var nmRt = UiTokens.MakeRect("Nm", tile, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(104f, -16f), new Vector2(-112f, 76f));
                nmRt.pivot = new Vector2(0f, 1f);
                UiTokens.AddText(nmRt, $"{def.Name}\n{(owned ? $"Lv.{_session.GetSpiritLevel(sid)} ★{star}" : "未获得")}",
                    18, UiTokens.RarityTextOnPaper[rIdx], TextAnchor.MiddleLeft, false, true);

                tile.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedSpiritId = sid;
                    ProceduralSfx.I?.Play("click", 0.45f);
                    RebuildContent(DrawerKind.Spirit);
                });

                if (owned)
                {
                    bool isEq = eq0 || eq1;
                    UiTokens.MakeComicButton(tile, "ToggleEq", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(194f, 52f),
                        eq0 ? "主战中✓" : (eq1 ? "护法中✓" : "出 战"),
                        isEq ? UiBtnStyle.Jade : UiBtnStyle.Gold, 19, () =>
                        {
                            _selectedSpiritId = sid;
                            int targetSlot = eq0 ? 0 : (eq1 ? 1 : (_session.Profile.EquippedSpiritIds[0] < 0 ? 0 : 1));
                            _session.EquipSpirit(targetSlot, isEq ? -1 : sid);
                            ProceduralSfx.I?.Play("equip", 0.65f);
                            _onChanged?.Invoke();
                            RebuildContent(DrawerKind.Spirit);
                        });
                }
                else
                {
                    UiTokens.AddText(UiTokens.MakeRect("Lock", tile, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 20f), new Vector2(190f, 32f)),
                        "前往【招募】契约", 17, UiTokens.TextSub, TextAnchor.MiddleCenter, false, false);
                }
            }
        }

        // ==================== 子页签 1：剑灵培养（升级 / 升星，对标视频 2 0:42~0:48！） ====================

        void BuildSpiritCultivateDeck(RectTransform deck, int gold, int dust)
        {
            int sid = _selectedSpiritId;
            var def = SkillAndTalentConfig.Spirits[sid];
            int star = _session.GetSpiritStar(sid);
            int lv = _session.GetSpiritLevel(sid);
            int shards = _session.GetSpiritShards(sid);
            bool owned = star > 0;

            // 顶部横向 8 剑灵头像选择栏
            for (int i = 0; i < 8; i++)
            {
                int id = i;
                bool has = _session.GetSpiritStar(i) > 0;
                bool sel = i == sid;
                var av = UiTokens.MakeRect($"Pick_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-413f + i * 118f, -20f), new Vector2(106f, 106f));
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", av), UiTokens.UiSprite("ui_slot_equipped"),
                    sel ? ArtLib.Hex("FFD84A") : (has ? UiTokens.RaritySlotColors[Mathf.Clamp((int)SkillAndTalentConfig.Spirits[i].Rarity, 0, 6)] : ArtLib.Hex("7C7468")));
                UiTokens.AddIcon(av, "Art", UiTokens.UiSprite($"spirit_{i}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(88f, 88f),
                    has ? Color.white : new Color(0.45f, 0.43f, 0.40f, 0.85f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", av), UiTokens.UiSprite("ui_slot_frame"), Color.white);
                av.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedSpiritId = id;
                    ProceduralSfx.I?.Play("click", 0.45f);
                    RebuildContent(DrawerKind.Spirit);
                });
            }

            if (!owned)
            {
                UiTokens.AddText(deck, $"尚未契约【{def.Name}】\n请前往【招募】召唤获得后再进行升级与升星培养",
                    24, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                return;
            }

            // 培养成长预览卡（升级 Lv.X -> Lv.X+1 属性增幅 + 铜钱/灵尘消耗进度条！）
            int gCost = _session.GetSpiritLevelUpGoldCost(sid);
            int dCost = _session.GetSpiritLevelUpDustCost(sid);
            bool canLvUp = lv < 60 && gold >= gCost && dust >= dCost;

            int curAtk = Mathf.RoundToInt(def.BaseAtk * (1f + (star - 1) * 0.45f) * (1f + (lv - 1) * 0.16f));
            int nxtAtk = Mathf.RoundToInt(def.BaseAtk * (1f + (star - 1) * 0.45f) * (1f + lv * 0.16f));
            int curHp = Mathf.RoundToInt(def.BaseHp * (1f + (star - 1) * 0.45f) * (1f + (lv - 1) * 0.16f));
            int nxtHp = Mathf.RoundToInt(def.BaseHp * (1f + (star - 1) * 0.45f) * (1f + lv * 0.16f));

            var lvCard = UiTokens.MakeRect("LvCard", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(944f, 240f));
            UiTokens.AddImage(lvCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddText(UiTokens.MakeRect("Hdr", lvCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -16f), new Vector2(880f, 38f)),
                $"✦ 灵力灌注升级：{def.Name}  Lv.{lv}  →  Lv.{Math.Min(60, lv + 1)}", 24, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);
            UiTokens.AddText(UiTokens.MakeRect("Diff", lvCard, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -64f), new Vector2(880f, 40f)),
                $"攻击：{curAtk} → <color=#1E8838>{nxtAtk}</color>        气血：{curHp} → <color=#1E8838>{nxtHp}</color>",
                22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            // 材料进度条（对标视频 2 0:46 橙黄进度条！）
            var track = UiTokens.MakeRect("DustTrack", lvCard, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 92f), new Vector2(720f, 36f));
            UiTokens.AddImage(track, UiTokens.UiSprite("ui_bar_frame"), Color.white);
            var trIn = UiTokens.MakeStretch("In", track, 4f, 4f, 4f, 4f);
            UiTokens.AddImage(trIn, ArtLib.WhiteRect, ArtLib.Hex("594E43"));
            var fill = UiTokens.AddImage(UiTokens.MakeStretch("Fill", trIn), UiTokens.UiSprite("ui_bar_fill"), ArtLib.Hex("F2A824"), false, Image.Type.Filled);
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = Mathf.Clamp01((float)dust / Math.Max(1, dCost));
            UiTokens.AddText(track, $"灵尘 {dust}/{dCost}   ·   铜钱 {gold}/{gCost}", 19, Color.white, TextAnchor.MiddleCenter, true, true, true);

            UiTokens.MakeComicButton(lvCard, "LvUpBtn", new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(360f, 66f),
                lv >= 60 ? "已达满级" : "升 级 剑 灵", canLvUp ? UiBtnStyle.Gold : UiBtnStyle.Stone, 24, () =>
                {
                    if (_session.TryLevelUpSpirit(sid))
                    {
                        ProceduralSfx.I?.Play("levelup", 0.85f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Spirit);
                    }
                }, canLvUp);

            // 下方：升星突破卡（消耗同名碎片，每星全属性 +45% + 冷却缩减！）
            int needShards = _session.GetSpiritStarUpNeed(star);
            bool canStar = star < 5 && shards >= needShards;
            var starCard = UiTokens.MakeRect("StarCard", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -404f), new Vector2(944f, 198f));
            UiTokens.AddImage(starCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddText(UiTokens.MakeRect("SHdr", starCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(32f, 0f), new Vector2(560f, 144f)),
                $"✦ 剑灵升星突破：{new string('★', star)}  →  {(star >= 5 ? "已满星" : new string('★', star + 1))}\n同名碎片：{shards} / {needShards}\n升星全属性 +45% · 助战冷却 -0.2 秒",
                21, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).rectTransform.pivot = new Vector2(0f, 0.5f);

            UiTokens.MakeComicButton(starCard, "StarBtn", new Vector2(1f, 0.5f), new Vector2(-28f, 0f), new Vector2(280f, 82f),
                star >= 5 ? "已满 5 星" : (canStar ? $"突破至 ★{star + 1}" : $"碎片不足 ({shards}/{needShards})"),
                canStar ? UiBtnStyle.Jade : UiBtnStyle.Stone, 22, () =>
                {
                    if (_session.TryStarUpSpirit(sid))
                    {
                        ProceduralSfx.I?.Play("levelup", 0.92f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Spirit);
                    }
                }, canStar);
        }

        // ==================== 子页签 2：剑灵招募神坛 ====================

        void BuildSpiritSummonDeck(RectTransform deck, int tickets, int jade)
        {
            var infoCard = UiTokens.MakeRect("SumInfo", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(944f, 148f));
            UiTokens.AddImage(infoCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
            UiTokens.AddText(infoCard,
                $"✦ 太古唤灵契约 · 必得水墨剑灵或同名升星碎片\n史诗保底：{_session.Profile.SpiritPityCounter}/30 抽   |   传说/神话保底：{_session.Profile.SpiritOrangePity}/80 抽" +
                (string.IsNullOrEmpty(_spiritNotice) ? "" : $"\n<color=#B8381E>{_spiritNotice}</color>"),
                21, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            // 最近一次抽卡结果展示条
            if (_lastSpiritPulls != null && _lastSpiritPulls.Count > 0)
            {
                int cnt = Math.Min(10, _lastSpiritPulls.Count);
                for (int i = 0; i < cnt; i++)
                {
                    int pid = _lastSpiritPulls[i];
                    var def = SkillAndTalentConfig.Spirits[pid];
                    int rIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                    int col = i % 5;
                    int row = i / 5;
                    var box = UiTokens.MakeRect($"Res_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(-340f + col * 170f, -196f - row * 144f), new Vector2(150f, 132f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Bg", box), UiTokens.UiSprite("ui_slot_equipped"), UiTokens.RaritySlotColors[rIdx]);
                    UiTokens.AddIcon(box, "Art", UiTokens.UiSprite($"spirit_{pid}"), new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(82f, 82f));
                    UiTokens.AddImage(UiTokens.MakeStretch("Fr", box), UiTokens.UiSprite("ui_slot_frame"), Color.white);
                    UiTokens.AddText(UiTokens.MakeRect("Nm", box, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(140f, 28f)),
                        def.Name, 17, Color.white, TextAnchor.MiddleCenter, true, true);
                }
            }
            else
            {
                UiTokens.AddText(UiTokens.MakeRect("Hint", deck, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f), Vector2.zero, new Vector2(840f, 140f)),
                    "8 大水墨剑灵等你契约\n首次获得自动入阵随行斩妖 · 重复化作 10 枚升星碎片",
                    23, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
            }

            bool can1 = tickets >= 1 || jade >= 120;
            bool can10 = tickets >= 10 || jade >= 1080;

            UiTokens.MakeComicButton(deck, "Pull1", new Vector2(0.5f, 0f), new Vector2(-224f, 44f), new Vector2(404f, 96f),
                tickets >= 1 ? "单抽唤灵 (1唤灵符)" : "单抽唤灵 (120灵玉)", can1 ? UiBtnStyle.Jade : UiBtnStyle.Stone, 23, () =>
                {
                    if (_session.TrySummonSpirit(false, out var res) && res.Count > 0)
                    {
                        _lastSpiritPulls = res;
                        _selectedSpiritId = res[0];
                        _spiritNotice = $"唤灵大吉！获得【{SkillAndTalentConfig.Spirits[res[0]].Name}】！";
                        ProceduralSfx.I?.Play("levelup", 0.8f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Spirit);
                    }
                }, can1);

            UiTokens.MakeComicButton(deck, "Pull10", new Vector2(0.5f, 0f), new Vector2(224f, 44f), new Vector2(404f, 96f),
                tickets >= 10 ? "十连唤灵 (10唤灵符)" : "十连唤灵 (1080灵玉)", can10 ? UiBtnStyle.Gold : UiBtnStyle.Stone, 23, () =>
                {
                    if (_session.TrySummonSpirit(true, out var res) && res.Count > 0)
                    {
                        _lastSpiritPulls = res;
                        int best = res[0];
                        for (int k = 1; k < res.Count; k++)
                            if (SkillAndTalentConfig.Spirits[res[k]].Rarity > SkillAndTalentConfig.Spirits[best].Rarity) best = res[k];
                        _selectedSpiritId = best;
                        _spiritNotice = $"十连祥瑞！最高得【{SkillAndTalentConfig.Spirits[best].Name}】！";
                        ProceduralSfx.I?.Play("levelup", 0.92f);
                        _onChanged?.Invoke();
                        RebuildContent(DrawerKind.Spirit);
                    }
                }, can10);
        }

        // ==================== 子页签 3：全剑灵图鉴 ====================

        void BuildSpiritCodexDeck(RectTransform deck)
        {
            UiTokens.AddText(UiTokens.MakeRect("Hdr", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(900f, 34f)),
                $"水墨剑灵图鉴（已收录 {_session.Profile.OwnedSpiritIds.Count}/8 · 未上阵剑灵亦提供 30% 永久属性羁绊）",
                20, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true);

            for (int i = 0; i < 8; i++)
            {
                int sid = i;
                var def = SkillAndTalentConfig.Spirits[i];
                bool owned = _session.GetSpiritStar(i) > 0;
                int rIdx = Mathf.Clamp((int)def.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                int col = i % 2;
                int row = i / 2;
                var card = UiTokens.MakeRect($"Codex_{i}", deck, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(col == 0 ? -242f : 242f, -66f - row * 158f), new Vector2(466f, 144f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), owned ? Color.white : new Color(0.76f, 0.72f, 0.65f, 0.88f));

                var av = UiTokens.MakeRect("Av", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(104f, 104f));
                av.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddImage(UiTokens.MakeStretch("Bg", av), UiTokens.UiSprite("ui_slot_equipped"), owned ? UiTokens.RaritySlotColors[rIdx] : ArtLib.Hex("7C7468"));
                UiTokens.AddIcon(av, "Art", UiTokens.UiSprite($"spirit_{i}"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(92f, 92f),
                    owned ? Color.white : new Color(0.45f, 0.43f, 0.40f, 0.85f));
                UiTokens.AddImage(UiTokens.MakeStretch("Fr", av), UiTokens.UiSprite("ui_slot_frame"), Color.white);

                var info = UiTokens.MakeRect("Inf", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(138f, 0f), new Vector2(-150f, 118f));
                info.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(info, $"{def.Name}（{SimBalance.RarityNames[rIdx]}）\n{def.SkillDesc}\n基础：攻+{def.BaseAtk} 血+{def.BaseHp}",
                    17, owned ? UiTokens.TextDark : UiTokens.TextSub, TextAnchor.MiddleLeft, false, true);

                card.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _selectedSpiritId = sid;
                    RebuildContent(DrawerKind.Spirit);
                });
            }
        }
    }
}
