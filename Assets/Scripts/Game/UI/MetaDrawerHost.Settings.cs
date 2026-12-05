using System;
using ShadowForge.Platform;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 《墨火问剑》侠客档案 · 设置、云端同步、江湖密令（兑换码）、中性账号诊断（5连点版本号6位认领码）与四层封锁调试工坊：
    /// - 所有面向普通玩家的文案严格保持中性（不含 GM / 后门 等字样）；
    /// - 调试工坊严格门控 Gm.Allowed（仅开发工具环境或经分后台白名单授权后显现，默认 fail-closed）。
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        string _settingsNotice = "";
        int _verTapCount;
        float _verTapWindowStart;
        GameManage.ClaimCodeResult _lastClaimCode;
        bool _claimCodeLoading;

        public void OpenSettingsModal()
        {
            var p = _session.Profile;
            string playerId = ResolveNeutralPlayerId();

            ShowSubModal("侠客档案 · 设置与账号", 868f, 1080f, body =>
            {
                // 1. 顶部侠客档案名片
                var heroCard = UiTokens.MakeRect("HeroCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(786f, 148f));
                UiTokens.AddImage(heroCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddIcon(heroCard, "Av", ArtLib.Load("Icons/hero_avatar") ?? ArtLib.CircleSoft, new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(106f, 106f));
                var hTxt = UiTokens.MakeRect("HTxt", heroCard, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(150f, 0f), new Vector2(-170f, 118f));
                hTxt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(hTxt,
                    $"《墨火问剑》  ·  墨羽侠客  Lv.{_session.Battle.HeroLevel}\n" +
                    $"当前境界：{_session.CurrentRealm.Name}   ·   综合战力：{_session.Battle.Stats.TotalPower:N0}\n" +
                    $"主线进度：第 {_session.Battle.StageIndex} 关   ·   累计斩妖：{p.TotalKills:N0}",
                    20, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.26f;

                // 2. 音效与配乐开关
                var audioRow = UiTokens.MakeRect("AudioRow", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -172f), new Vector2(786f, 76f));
                UiTokens.AddImage(audioRow, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.92f));
                var aLbl = UiTokens.MakeRect("ALbl", audioRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(460f, 48f));
                aLbl.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(aLbl, $"音效与配乐：{(p.AudioMuted ? "已静音" : "已开启")}", 22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                UiTokens.MakeToggleSwitch(audioRow, "AudioSwitch", new Vector2(1f, 0.5f), new Vector2(-78f, 0f), !p.AudioMuted, () =>
                {
                    bool nextMuted = !p.AudioMuted;
                    _session.SetAudioMuted(nextMuted);
                    ProceduralSfx.I?.SetMuted(nextMuted);
                    if (!nextMuted) ProceduralSfx.I?.Play("click", 0.5f);
                    _settingsNotice = nextMuted ? "已静音全部游戏音频" : "已恢复游戏音效与配乐";
                    OpenSettingsModal();
                });

                // 3. 云端存档状态 & 立即同步
                var cloudRow = UiTokens.MakeRect("CloudRow", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -260f), new Vector2(786f, 84f));
                UiTokens.AddImage(cloudRow, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.92f));
                var cLbl = UiTokens.MakeRect("CLbl", cloudRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(510f, 60f));
                cLbl.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(cLbl, $"云端存档状态：{CloudSync.StatusSummary}\n<size=16><color=#6D5B47>换机自动同步进度，断网自动双槽本地保护</color></size>",
                    20, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                UiTokens.MakeComicButton(cloudRow, "SyncBtn", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(196f, 56f),
                    "立即同步", UiBtnStyle.Jade, 20, () =>
                    {
                        ProceduralSfx.I?.Play("click", 0.5f);
                        SaveManager.Save(_session.ExportSave(), touchCloud: true);
                        CloudSync.FlushNow("manual-settings");
                        _settingsNotice = "已触发云端存档同步！";
                        OpenSettingsModal();
                    });

                // 4. 玩家 ID 与一键复制（严格中性文案）
                var idRow = UiTokens.MakeRect("IdRow", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -356f), new Vector2(786f, 84f));
                UiTokens.AddImage(idRow, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.92f));
                var idLbl = UiTokens.MakeRect("IdLbl", idRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(510f, 60f));
                idLbl.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(idLbl, $"玩家 ID：{playerId}\n<size=16><color=#6D5B47>反馈问题或找回存档时请提供此编号</color></size>",
                    20, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                UiTokens.MakeComicButton(idRow, "CopyIdBtn", new Vector2(1f, 0.5f), new Vector2(-20f, 0f), new Vector2(196f, 56f),
                    "复制 ID", UiBtnStyle.Gold, 20, () =>
                    {
                        ProceduralSfx.I?.Play("click", 0.5f);
                        CloudBackend.CopyToClipboard(playerId);
                        _settingsNotice = $"已复制玩家 ID：{playerId}";
                        OpenSettingsModal();
                    });

                // 5. 江湖密令（兑换码福利区，2×2 快捷一键兑换）
                AddSectionHeader(body, -456f, "江湖密令 · 开服福利兑换");
                for (int i = 0; i < GameSession.GiftCodes.Length; i++)
                {
                    int idx = i;
                    var def = GameSession.GiftCodes[i];
                    bool redeemed = _session.IsGiftCodeRedeemed(idx);
                    int col = i % 2;
                    int row = i / 2;
                    var gCard = UiTokens.MakeRect($"GiftCode_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(col == 0 ? -198f : 198f, -504f - row * 126f), new Vector2(382f, 112f));
                    UiTokens.AddImage(gCard, UiTokens.UiSprite("ui_parchment_card"), redeemed ? new Color(0.86f, 0.82f, 0.75f, 0.88f) : Color.white);

                    var gTxt = UiTokens.MakeRect("T", gCard, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(18f, 0f), new Vector2(-156f, 88f));
                    gTxt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(gTxt,
                        $"{def.Code}\n<size=16><color=#6D5B47>{def.Title}</color></size>",
                        19, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                    UiTokens.MakeComicButton(gCard, "Redeem", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(126f, 56f),
                        redeemed ? "已领取" : "兑 换", redeemed ? UiBtnStyle.Stone : UiBtnStyle.Gold, 19, () =>
                        {
                            if (_session.TryRedeemGiftCode(def.Code, out string msg))
                            {
                                ProceduralSfx.I?.Play("loot", 0.85f);
                                _settingsNotice = msg;
                                _onChanged?.Invoke();
                                OpenSettingsModal();
                            }
                        }, !redeemed);
                }

                // 提示反馈条
                if (!string.IsNullOrEmpty(_settingsNotice))
                {
                    var nRt = UiTokens.MakeRect("NoticeBar", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 124f), new Vector2(760f, 44f));
                    UiTokens.AddImage(nRt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.06f, 0.90f));
                    UiTokens.AddText(nRt, $"✦ {_settingsNotice}", 19, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
                }

                // 6. 底部版本号行（3秒内连点 5 次触发中性账号诊断信息弹窗，无任何敏感提示）
                bool showGm = Gm.Allowed;
                var verRt = UiTokens.MakeRect("VersionBar", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(showGm ? -120f : 0f, 26f), new Vector2(showGm ? 480f : 620f, 68f));
                UiTokens.AddImage(verRt, UiTokens.UiSprite("ui_parchment_card"), new Color(0.92f, 0.88f, 0.78f, 0.85f), true);
                UiTokens.AddText(verRt, $"墨火问剑  v{Application.version}", 21, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                verRt.gameObject.AddComponent<Button>().onClick.AddListener(OnVersionTapped);

                if (showGm)
                {
                    UiTokens.MakeComicButton(body, "GmWorkshopBtn", new Vector2(0.5f, 0f), new Vector2(262f, 26f), new Vector2(236f, 68f),
                        "调试工坊", UiBtnStyle.Crimson, 21, () =>
                        {
                            ProceduralSfx.I?.Play("click", 0.5f);
                            OpenGmWorkshopModal();
                        });
                }
            });
        }

        string ResolveNeutralPlayerId()
        {
            if (!string.IsNullOrEmpty(GameManage.PlayerCode)) return GameManage.PlayerCode;
            string uid = GameManage.UserId;
            if (!string.IsNullOrEmpty(uid))
                return uid.Length > 14 ? uid.Substring(uid.Length - 12) : uid;
            return "本地侠客";
        }

        void OnVersionTapped()
        {
            float now = Time.realtimeSinceStartup;
            if (_verTapCount == 0 || now - _verTapWindowStart > 3.0f)
            {
                _verTapWindowStart = now;
                _verTapCount = 1;
            }
            else
            {
                _verTapCount++;
            }

            if (_verTapCount >= 5)
            {
                _verTapCount = 0;
                ProceduralSfx.I?.Play("click", 0.6f);
                _lastClaimCode = null;
                _claimCodeLoading = true;
                OpenAccountDiagModal();
                GameManage.RequestClaimCode(res =>
                {
                    _claimCodeLoading = false;
                    _lastClaimCode = res;
                    if (_subModalDim != null && _subModalDim.activeSelf)
                        OpenAccountDiagModal();
                });
            }
        }

        void OpenAccountDiagModal()
        {
            string playerCode = !string.IsNullOrEmpty(_lastClaimCode?.PlayerCode)
                ? _lastClaimCode.PlayerCode
                : ResolveNeutralPlayerId();
            string openId = !string.IsNullOrEmpty(_lastClaimCode?.OpenId) ? _lastClaimCode.OpenId : GameManage.OpenId;
            string unionId = !string.IsNullOrEmpty(_lastClaimCode?.UnionId) ? _lastClaimCode.UnionId : GameManage.UnionId;
            string claimTxt = _claimCodeLoading
                ? "正在获取临时验证码..."
                : (_lastClaimCode != null && _lastClaimCode.Ok
                    ? $"{_lastClaimCode.ClaimCode}（{_lastClaimCode.ExpiresInSec / 60} 分钟内有效）"
                    : (!string.IsNullOrEmpty(_lastClaimCode?.Error) ? _lastClaimCode.Error : "暂不可用"));

            ShowSubModal("账号诊断信息", 840f, 760f, body =>
            {
                var card = UiTokens.MakeRect("DiagCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(760f, 468f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);

                string info =
                    $"游戏标识：mohuo（墨火问剑 v{Application.version}）\n\n" +
                    $"一次性认领码：{claimTxt}\n\n" +
                    $"玩家短码：{playerCode}\n" +
                    $"OpenID：{(string.IsNullOrEmpty(openId) ? "未绑定" : openId)}\n" +
                    $"UnionID：{(string.IsNullOrEmpty(unionId) ? "未绑定" : unionId)}\n" +
                    $"云存档状态：{CloudSync.StatusSummary}";
                UiTokens.AddText(UiTokens.MakeStretch("T", card, 28f, 22f, 28f, 22f), info, 21, UiTokens.TextDark, TextAnchor.UpperLeft, false, true).lineSpacing = 1.28f;

                UiTokens.MakeComicButton(body, "CopyDiag", new Vector2(0.5f, 0f), new Vector2(-180f, 34f), new Vector2(332f, 80f),
                    "复制诊断信息", UiBtnStyle.Gold, 22, () =>
                    {
                        CloudBackend.CopyToClipboard($"mohuo|{playerCode}|{_lastClaimCode?.ClaimCode ?? ""}|{openId}|{unionId}");
                        _settingsNotice = "已复制账号诊断信息到剪贴板";
                        OpenSettingsModal();
                    });

                UiTokens.MakeComicButton(body, "RefreshDiag", new Vector2(0.5f, 0f), new Vector2(180f, 34f), new Vector2(332f, 80f),
                    "刷新服务状态", UiBtnStyle.Jade, 22, () =>
                    {
                        GameManage.Refresh(true, _ =>
                        {
                            _settingsNotice = "已刷新账号服务状态";
                            OpenSettingsModal();
                        });
                    });
            });
        }

        void OpenGmWorkshopModal()
        {
            if (!Gm.Allowed) return;

            ShowSubModal("调试工坊（仅测试授权可见）", 840f, 820f, body =>
            {
                var hdr = UiTokens.MakeRect("GmHdr", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(760f, 64f));
                UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.20f, 0.08f, 0.08f, 0.90f));
                UiTokens.AddText(hdr, $"授权来源：{Gm.SourceSummary}", 20, ArtLib.Hex("FFE699"), TextAnchor.MiddleCenter, true, true);

                AddGmButton(body, -104f, -184f, "发放全套测试资源", UiBtnStyle.Gold, () =>
                {
                    _session.AddCurrency(CurrencyType.Gold, 5000);
                    _session.AddCurrency(CurrencyType.ArcaneDust, 1500);
                    _session.AddCurrency(CurrencyType.SoulStone, 50);
                    _session.AddCurrency(CurrencyType.Jade, 600);
                    _session.AddCurrency(CurrencyType.SummonTicket, 10);
                    _session.AddCurrency(CurrencyType.TalentScroll, 30);
                    _session.AddCurrency(CurrencyType.EnhanceStone, 30);
                    _onChanged?.Invoke();
                });

                AddGmButton(body, -104f, 184f, "世界之树 +1 阶", UiBtnStyle.Jade, () =>
                {
                    int next = Math.Min(MetaConfig.MaxForgeLevel, _session.Profile.ForgeLevel + 1);
                    _session.Profile.ForgeLevel = next;
                    _session.Battle.SetForgeLevel(next);
                    _session.SaveDirty = true;
                    _onChanged?.Invoke();
                });

                AddGmButton(body, -214f, -184f, "穿戴 T3 玄竹全套", UiBtnStyle.Gold, () =>
                {
                    _session.Battle.DebugEquipFullSet(3);
                    _session.SaveDirty = true;
                    _onChanged?.Invoke();
                });

                AddGmButton(body, -214f, 184f, "穿戴 T5 太古全套", UiBtnStyle.Crimson, () =>
                {
                    _session.Battle.DebugEquipFullSet(5);
                    _session.SaveDirty = true;
                    _onChanged?.Invoke();
                });

                AddGmButton(body, -324f, -184f, "立即触发当前关首领", UiBtnStyle.Jade, () =>
                {
                    HideSubModal();
                    _session.Battle.TriggerBossFight();
                    _onChanged?.Invoke();
                });

                AddGmButton(body, -324f, 184f, "重置本地存档", UiBtnStyle.Stone, () =>
                {
                    SaveManager.Clear();
                    _session.ReloadFromSave(SaveData.CreateFresh(_session.Clock.UtcNowSeconds, _session.Clock.LocalDayKeyUtc8));
                    _onChanged?.Invoke();
                    HideSubModal();
                });

                UiTokens.MakeComicButton(body, "BackSettings", new Vector2(0.5f, 0f), new Vector2(0f, 32f), new Vector2(360f, 76f),
                    "返回侠客档案", UiBtnStyle.Stone, 22, OpenSettingsModal);
            });
        }

        void AddGmButton(RectTransform parent, float y, float x, string label, UiBtnStyle style, Action onClick)
        {
            UiTokens.MakeComicButton(parent, "Gm_" + label, new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(344f, 84f),
                label, style, 22, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    onClick?.Invoke();
                });
        }
    }
}
