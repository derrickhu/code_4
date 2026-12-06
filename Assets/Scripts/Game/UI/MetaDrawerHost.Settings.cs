using System;
using Gp.PublishSdk;
using ShadowForge.Platform;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 《刷宝大侠》侠客档案 · 设置（独立 BGM/SFX 双轨混音）、云端同步、江湖密令（兑换码）、
    /// 中性账号诊断（FiveTapTrigger 5连点版本号 6位认领码）与四层封锁调试工坊：
    /// - 全部经工作室唯一统一包 com.gp.publish-sdk（AppVersionInfo / FiveTapTrigger / WxPrivacyGate / WxPlatformBridge）驱动；
    /// - 所有面向普通玩家的文案严格保持中性（不含 GM / 后门 等字样）；
    /// - 调试工坊严格门控 Gm.Allowed（仅开发工具环境或经分后台白名单授权后显现，默认 fail-closed）。
    /// </summary>
    public sealed partial class MetaDrawerHost
    {
        string _settingsNotice = "";
        string _wxNickName = "";
        readonly FiveTapTrigger _verTapTrigger = new FiveTapTrigger(5, 3f);
        ClaimCodeResult _lastClaimCode;
        bool _claimCodeLoading;
        INativeOverlayHandle _wxProfileBtn;

        void SetSettingsNativeOverlayVisible(bool visible)
        {
            _wxProfileBtn?.SetVisible(visible);
        }

        void DisposeSettingsNativeOverlay()
        {
            if (_wxProfileBtn != null)
            {
                _wxProfileBtn.SetVisible(false);
                _wxProfileBtn.Dispose();
                _wxProfileBtn = null;
            }
        }

        void AttachWxProfileOverlayIfNeeded(RectTransform avatarRt)
        {
            DisposeSettingsNativeOverlay();
            var driver = WxPlatformBridge.Driver;
            if (driver == null || !driver.IsWeChatRuntime || !WxPrivacyGate.PrivacyAgreed) return;
            if (avatarRt == null) return;

            var corners = new Vector3[4];
            avatarRt.GetWorldCorners(corners);
            float minX = corners[0].x;
            float maxX = corners[2].x;
            float minY = corners[0].y;
            float maxY = corners[2].y;
            var screenRect = new Rect(minX, minY, Mathf.Max(48f, maxX - minX), Mathf.Max(48f, maxY - minY));

            _wxProfileBtn = driver.CreateUserInfoButton(
                screenRect,
                (nick, _) =>
                {
                    string clean = WxProfileNameFilter.Sanitize(nick);
                    if (!string.IsNullOrEmpty(clean))
                    {
                        _wxNickName = clean;
                        _settingsNotice = $"已同步微信名号：{clean}";
                        if (_subModalDim != null && _subModalDim.activeSelf)
                            OpenSettingsModal();
                    }
                });
            _wxProfileBtn?.SetVisible(true);
        }

        public void OpenSettingsModal()
        {
            var p = _session.Profile;
            string playerId = ResolveNeutralPlayerId();
            string displayHeroName = string.IsNullOrEmpty(_wxNickName) ? "墨羽大侠" : _wxNickName;
            bool bgmOn = ProceduralSfx.I != null ? !ProceduralSfx.I.BgmMuted : !p.AudioMuted;
            bool sfxOn = ProceduralSfx.I != null ? !ProceduralSfx.I.SfxMuted : !p.AudioMuted;

            ShowSubModal("侠客档案 · 设置与账号", 876f, 1152f, body =>
            {
                // 1. 顶部侠客档案名片
                var heroCard = UiTokens.MakeRect("HeroCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(796f, 156f));
                UiTokens.AddImage(heroCard, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                var avImg = UiTokens.AddIcon(heroCard, "Av", ArtLib.Load("Icons/hero_avatar") ?? ArtLib.CircleSoft, new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(108f, 108f));
                AttachWxProfileOverlayIfNeeded(avImg != null ? avImg.rectTransform : null);

                var hTxt = UiTokens.MakeRect("HTxt", heroCard, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(148f, 0f), new Vector2(-164f, 130f));
                hTxt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(hTxt,
                    $"{displayHeroName}  Lv.{_session.Battle.HeroLevel}\n" +
                    $"境界：{_session.CurrentRealm.Name} · 战力 {_session.Battle.Stats.TotalPower:N0}\n" +
                    $"第 {_session.Battle.StageIndex} 关 · 累计斩妖 {p.TotalKills:N0}",
                    22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true).lineSpacing = 1.24f;

                // 2. 独立双轨音频开关（背景音乐 BGM / 战斗音效 SFX，分别持久化）
                var audioRow = UiTokens.MakeRect("AudioRow", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(796f, 80f));
                UiTokens.AddImage(audioRow, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.92f));

                var bgmLbl = UiTokens.MakeRect("BgmLbl", audioRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(204f, 50f));
                bgmLbl.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(bgmLbl, $"背景音乐：{(bgmOn ? "开" : "关")}", 23, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                UiTokens.MakeToggleSwitch(audioRow, "BgmSwitch", new Vector2(0f, 0.5f), new Vector2(256f, 0f), bgmOn, () =>
                {
                    bool nextMuted = bgmOn;
                    ProceduralSfx.I?.SetBgmMuted(nextMuted);
                    bool allMuted = ProceduralSfx.I != null ? ProceduralSfx.I.Muted : nextMuted;
                    _session.SetAudioMuted(allMuted);
                    ProceduralSfx.I?.Play("click", 0.5f);
                    _settingsNotice = nextMuted ? "已关闭背景音乐" : "已开启背景音乐";
                    OpenSettingsModal();
                });

                var audioDiv = UiTokens.MakeRect("AudioDiv", audioRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2f, 44f));
                UiTokens.AddImage(audioDiv, null, new Color(0.56f, 0.45f, 0.34f, 0.35f));

                var sfxLbl = UiTokens.MakeRect("SfxLbl", audioRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(422f, 0f), new Vector2(204f, 50f));
                sfxLbl.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(sfxLbl, $"战斗音效：{(sfxOn ? "开" : "关")}", 23, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                UiTokens.MakeToggleSwitch(audioRow, "SfxSwitch", new Vector2(1f, 0.5f), new Vector2(-24f, 0f), sfxOn, () =>
                {
                    bool nextMuted = sfxOn;
                    ProceduralSfx.I?.SetSfxMuted(nextMuted);
                    bool allMuted = ProceduralSfx.I != null ? ProceduralSfx.I.Muted : nextMuted;
                    _session.SetAudioMuted(allMuted);
                    if (!nextMuted) ProceduralSfx.I?.Play("click", 0.55f);
                    _settingsNotice = nextMuted ? "已关闭战斗与界面音效" : "已开启战斗与界面音效";
                    OpenSettingsModal();
                });

                // 3. 云端存档状态 & 立即同步
                var cloudRow = UiTokens.MakeRect("CloudRow", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -270f), new Vector2(796f, 96f));
                UiTokens.AddImage(cloudRow, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.92f));
                var cLbl = UiTokens.MakeRect("CLbl", cloudRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(528f, 76f));
                cLbl.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(cLbl, $"云端存档：{CloudSync.StatusSummary}\n<color=#6D5B47>换机自动同步 · 本地双槽防丢档</color>",
                    22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                UiTokens.MakeComicButton(cloudRow, "SyncBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(204f, 62f),
                    "立即同步", UiBtnStyle.Jade, 22, () =>
                    {
                        ProceduralSfx.I?.Play("click", 0.5f);
                        SaveManager.Save(_session.ExportSave(), touchCloud: true);
                        CloudSync.FlushNow("manual-settings");
                        _settingsNotice = "已触发云端存档同步！";
                        OpenSettingsModal();
                    });

                // 4. 玩家 ID 与一键复制（严格中性文案）
                var idRow = UiTokens.MakeRect("IdRow", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -378f), new Vector2(796f, 96f));
                UiTokens.AddImage(idRow, UiTokens.UiSprite("ui_parchment_card"), new Color(0.96f, 0.93f, 0.86f, 0.92f));
                var idLbl = UiTokens.MakeRect("IdLbl", idRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(24f, 0f), new Vector2(528f, 76f));
                idLbl.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(idLbl, $"玩家 ID：{playerId}\n<color=#6D5B47>反馈问题或找回存档请提供此号</color>",
                    22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);
                UiTokens.MakeComicButton(idRow, "CopyIdBtn", new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(204f, 62f),
                    "复制 ID", UiBtnStyle.Gold, 22, () =>
                    {
                        ProceduralSfx.I?.Play("click", 0.5f);
                        CloudBackend.CopyToClipboard(playerId);
                        _settingsNotice = $"已复制玩家 ID：{playerId}";
                        OpenSettingsModal();
                    });

                // 5. 江湖密令（兑换码福利区，2×2 快捷一键兑换）
                AddSectionHeader(body, -488f, "江湖密令 · 开服福利兑换");
                for (int i = 0; i < GameSession.GiftCodes.Length; i++)
                {
                    int idx = i;
                    var def = GameSession.GiftCodes[i];
                    bool redeemed = _session.IsGiftCodeRedeemed(idx);
                    int col = i % 2;
                    int row = i / 2;
                    var gCard = UiTokens.MakeRect($"GiftCode_{i}", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                        new Vector2(col == 0 ? -200f : 200f, -536f - row * 134f), new Vector2(388f, 120f));
                    UiTokens.AddImage(gCard, UiTokens.UiSprite("ui_parchment_card"), redeemed ? new Color(0.86f, 0.82f, 0.75f, 0.88f) : Color.white);

                    var gTxt = UiTokens.MakeRect("T", gCard, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(16f, 0f), new Vector2(-162f, 98f));
                    gTxt.pivot = new Vector2(0f, 0.5f);
                    UiTokens.AddText(gTxt,
                        $"{def.Code}\n<color=#6D5B47>{def.Title}</color>",
                        22, UiTokens.TextDark, TextAnchor.MiddleLeft, false, true);

                    UiTokens.MakeComicButton(gCard, "Redeem", new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(134f, 60f),
                        redeemed ? "已领取" : "兑 换", redeemed ? UiBtnStyle.Stone : UiBtnStyle.Gold, 22, () =>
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
                    var nRt = UiTokens.MakeRect("NoticeBar", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 114f), new Vector2(776f, 50f));
                    UiTokens.AddImage(nRt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.06f, 0.90f));
                    UiTokens.AddText(nRt, $"★ {_settingsNotice}", 22, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
                }

                // 6. 底部动态真实版本号行（3秒内连点 5 次触发中性账号诊断信息弹窗，无任何敏感提示）
                bool showGm = Gm.Allowed;
                var verRt = UiTokens.MakeRect("VersionBar", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(showGm ? -122f : 0f, 22f), new Vector2(showGm ? 500f : 660f, 72f));
                UiTokens.AddImage(verRt, UiTokens.UiSprite("ui_parchment_card"), new Color(0.92f, 0.88f, 0.78f, 0.85f), true);
                string footerText = AppVersionInfo.FormatFooter("刷宝大侠");
                UiTokens.AddText(verRt, footerText, 23, UiTokens.TextSub, TextAnchor.MiddleCenter, false, true);
                verRt.gameObject.AddComponent<Button>().onClick.AddListener(OnVersionTapped);

                if (showGm)
                {
                    UiTokens.MakeComicButton(body, "GmWorkshopBtn", new Vector2(0.5f, 0f), new Vector2(268f, 22f), new Vector2(244f, 72f),
                        "调试工坊", UiBtnStyle.Crimson, 23, () =>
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
            if (_verTapTrigger.RecordTap())
            {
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
                    $"客户端版本：刷宝大侠 {AppVersionInfo.DiagnosticSummary}（{CloudConfig.GameKey}）\n\n" +
                    $"一次性认领码：{claimTxt}\n\n" +
                    $"玩家短码：{playerCode}\n" +
                    $"OpenID：{(string.IsNullOrEmpty(openId) ? "未绑定" : openId)}\n" +
                    $"UnionID：{(string.IsNullOrEmpty(unionId) ? "未绑定" : unionId)}\n" +
                    $"云存档状态：{CloudSync.StatusSummary}";
                UiTokens.AddText(UiTokens.MakeStretch("T", card, 28f, 22f, 28f, 22f), info, 23, UiTokens.TextDark, TextAnchor.UpperLeft, false, true).lineSpacing = 1.28f;

                UiTokens.MakeComicButton(body, "CopyDiag", new Vector2(0.5f, 0f), new Vector2(-180f, 34f), new Vector2(332f, 80f),
                    "复制诊断信息", UiBtnStyle.Gold, 22, () =>
                    {
                        CloudBackend.CopyToClipboard($"mohuo|{AppVersionInfo.DiagnosticSummary}|{playerCode}|{_lastClaimCode?.ClaimCode ?? ""}|{openId}|{unionId}");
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

        public void OpenGmWorkshopModal()
        {
            if (!Gm.Allowed) return;

            ShowSubModal("调试工坊（仅测试授权可见）", 880f, 1180f, body =>
            {
                // 顶部授权状态栏 + 实时「刷新权限」按钮（同步经分后台远程白名单）
                var hdr = UiTokens.MakeRect("GmHdr", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(800f, 76f));
                UiTokens.AddImage(hdr, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.20f, 0.08f, 0.08f, 0.92f));
                var srcRt = UiTokens.MakeRect("Src", hdr, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(20f, 0f), new Vector2(-224f, 60f));
                srcRt.pivot = new Vector2(0f, 0.5f);
                UiTokens.AddText(srcRt, $"授权：{Gm.SourceSummary}\n第 {_session.Battle.StageIndex} 关 · 战力 {_session.Battle.Stats.TotalPower:N0}",
                    22, ArtLib.Hex("FFE699"), TextAnchor.MiddleLeft, true, true);

                UiTokens.MakeComicButton(hdr, "RefreshGm", new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(186f, 54f),
                    "刷新权限", UiBtnStyle.Jade, 22, () =>
                    {
                        _settingsNotice = "正在同步经分远程 GM 权限...";
                        GameManage.Refresh(true, ok =>
                        {
                            _settingsNotice = !ok
                                ? "远程权限同步失败，请稍后重试"
                                : (Gm.Allowed ? $"已同步最新权限：{Gm.SourceSummary}" : "当前账号远程 GM 权限已关闭");
                            if (!Gm.Allowed) OpenSettingsModal();
                            else OpenGmWorkshopModal();
                        });
                    });

                void Exec(Func<GmCommandResult> action, bool closeAfter = false)
                {
                    var res = action();
                    _settingsNotice = res.Message;
                    _onChanged?.Invoke();
                    if (closeAfter && res.Ok) HideSubModal();
                    else OpenGmWorkshopModal();
                }

                // 6 行 × 2 列 = 12 项全链路 GM 测试工具（严格执行细粒度权限校验！）
                float rowY = -102f;
                const float stepY = 98f;
                const float colX = 198f;

                AddGmButton(body, rowY, -colX, "发放全套测试资源", UiBtnStyle.Gold,
                    () => Exec(() => GmCommandService.GrantTestResources(_session, Gm.HasPermission)));
                AddGmButton(body, rowY, colX, "世界之树 +1 阶", UiBtnStyle.Jade,
                    () => Exec(() => GmCommandService.UpgradeWorldTree(_session, 1, Gm.HasPermission)));

                rowY -= stepY;
                AddGmButton(body, rowY, -colX, "穿戴 T3 玄竹全套", UiBtnStyle.Gold,
                    () => Exec(() => GmCommandService.EquipTierSet(_session, 3, Gm.HasPermission)));
                AddGmButton(body, rowY, colX, "穿戴 T5 太古全套", UiBtnStyle.Crimson,
                    () => Exec(() => GmCommandService.EquipTierSet(_session, 5, Gm.HasPermission)));

                rowY -= stepY;
                AddGmButton(body, rowY, -colX, "跳至下一关 (+1)", UiBtnStyle.Jade,
                    () => Exec(() => GmCommandService.SkipStages(_session, 1, Gm.HasPermission)));
                AddGmButton(body, rowY, colX, "连跳五关 (+5)", UiBtnStyle.Gold,
                    () => Exec(() => GmCommandService.SkipStages(_session, 5, Gm.HasPermission)));

                rowY -= stepY;
                AddGmButton(body, rowY, -colX, "解锁全 10 大系统", UiBtnStyle.Gold,
                    () => Exec(() => GmCommandService.UnlockAllFeatures(_session, Gm.HasPermission)));
                AddGmButton(body, rowY, colX, "境界+1 · 全槽+5", UiBtnStyle.Jade,
                    () => Exec(() => GmCommandService.PromoteRealmAndEnhanceAll(_session, 5, Gm.HasPermission)));

                rowY -= stepY;
                AddGmButton(body, rowY, -colX, "解锁全部 8 剑灵", UiBtnStyle.Gold,
                    () => Exec(() => GmCommandService.UnlockAllSpirits(_session, Gm.HasPermission)));
                AddGmButton(body, rowY, colX, "重置今日全次数", UiBtnStyle.Jade,
                    () => Exec(() => GmCommandService.ResetDailyLimits(_session, Gm.HasPermission)));

                rowY -= stepY;
                AddGmButton(body, rowY, -colX, "立即召唤关底首领", UiBtnStyle.Crimson,
                    () => Exec(() => GmCommandService.TriggerBossNow(_session, Gm.HasPermission), closeAfter: true));
                AddGmButton(body, rowY, colX, "瞬间清波 / 秒怪", UiBtnStyle.Crimson,
                    () => Exec(() => GmCommandService.InstantClearCurrentWave(_session, Gm.HasPermission), closeAfter: true));

                rowY -= stepY;
                AddGmButton(body, rowY, -colX, "重置新手指引", UiBtnStyle.Stone,
                    () => Exec(() => GmCommandService.ResetGuide(_session, Gm.HasPermission)));
                AddGmButton(body, rowY, colX, "跳过引导全解锁", UiBtnStyle.Stone,
                    () => Exec(() => GmCommandService.SkipGuideToMidgame(_session, Gm.HasPermission)));

                rowY -= stepY;
                AddGmButton(body, rowY, -colX, "强制拉取云端存档", UiBtnStyle.Jade, () =>
                {
                    CloudSync.PullNow(ok =>
                    {
                        _settingsNotice = ok ? "已从云端刷新最新存档" : "云端拉取跳过（离线/无新档）";
                        _onChanged?.Invoke();
                        OpenGmWorkshopModal();
                    });
                });
                AddGmButton(body, rowY, colX, "一键清档（本地+云端）", UiBtnStyle.Crimson, OpenConfirmWipeModal);

                if (!string.IsNullOrEmpty(_settingsNotice))
                {
                    var nRt = UiTokens.MakeRect("GmNotice", body, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 106f), new Vector2(780f, 48f));
                    UiTokens.AddImage(nRt, UiTokens.UiSprite("ui_res_ribbon"), new Color(0.14f, 0.09f, 0.06f, 0.92f));
                    UiTokens.AddText(nRt, $"★ {_settingsNotice}", 22, ArtLib.Hex("FFE99A"), TextAnchor.MiddleCenter, true, true);
                }

                UiTokens.MakeComicButton(body, "BackSettings", new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(360f, 72f),
                    "返回侠客档案", UiBtnStyle.Stone, 22, OpenSettingsModal);
            });
        }

        void OpenConfirmWipeModal()
        {
            if (!Gm.Allowed) return;
            ShowSubModal("确认全量清档（本地 + 云端）", 820f, 540f, body =>
            {
                var card = UiTokens.MakeRect("WipeWarnCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(740f, 260f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddText(UiTokens.MakeStretch("T", card, 28f, 20f, 28f, 20f),
                    "确认彻底清空当前账号全部档案并从第 1 关重新开始？\n\n将同步删除：本地主备双槽 + 远程云端存档 + 新手引导记录。\n此操作立即生效且不可恢复！",
                    23, ArtLib.Hex("8A1B12"), TextAnchor.MiddleCenter, false, true).lineSpacing = 1.28f;

                UiTokens.MakeComicButton(body, "CancelWipe", new Vector2(0.5f, 0f), new Vector2(-178f, 34f), new Vector2(316f, 82f),
                    "取 消", UiBtnStyle.Stone, 24, OpenGmWorkshopModal);

                UiTokens.MakeComicButton(body, "ConfirmWipe", new Vector2(0.5f, 0f), new Vector2(178f, 34f), new Vector2(336f, 82f),
                    "确认彻底清档", UiBtnStyle.Crimson, 24, () =>
                    {
                        string freshJson = null;
                        var res = GmCommandService.ResetFreshSave(
                            _session,
                            Gm.HasPermission,
                            SaveManager.Clear,
                            fresh =>
                            {
                                SaveManager.Save(fresh, touchCloud: false);
                                freshJson = JsonUtility.ToJson(fresh);
                            });

                        if (!res.Ok)
                        {
                            _settingsNotice = res.Message;
                            OpenGmWorkshopModal();
                            return;
                        }

                        _settingsNotice = "正在同步清空远程云端存档...";
                        GameApp.I?.NotifyLocalWipeReset();
                        _onChanged?.Invoke();
                        CloudSync.WipeRemoteAndLocal(freshJson, (remoteOk, msg) =>
                        {
                            // 本地重新落盘干净新档（不触发旧脏标记）
                            if (_session != null)
                            {
                                SaveManager.Save(_session.ExportSave(), touchCloud: false);
                                _session.SaveDirty = false;
                            }
                            GameApp.I?.NotifyLocalWipeReset();
                            _settingsNotice = msg;
                            _onChanged?.Invoke();
                        });
                        HideSubModal();
                    });
            });
        }

        public void ShowVersionGateNotice(VersionGateResult gate)
        {
            if (gate == null || gate.Allowed) return;
            string title = gate.MaintenanceMode ? "停服维护公告" : "发现新版本";
            string msg = !string.IsNullOrEmpty(gate.Notice)
                ? gate.Notice
                : (gate.MaintenanceMode
                    ? "江湖正在停服维护升级中，请稍后再试。"
                    : $"当前版本 {gate.CurrentVersion} 已低于最低要求 {gate.MinVersion}，请退出小游戏重新进入以获取最新版本。");

            ShowSubModal(title, 820f, 520f, body =>
            {
                var card = UiTokens.MakeRect("GateCard", body, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -20f), new Vector2(740f, 250f));
                UiTokens.AddImage(card, UiTokens.UiSprite("ui_parchment_card"), Color.white);
                UiTokens.AddText(UiTokens.MakeStretch("T", card, 28f, 20f, 28f, 20f),
                    $"{msg}\n\n当前版本：{AppVersionInfo.Display}", 22, UiTokens.TextDark, TextAnchor.MiddleCenter, false, true).lineSpacing = 1.32f;

                UiTokens.MakeComicButton(body, "RecheckGate", new Vector2(0.5f, 0f), new Vector2(0f, 34f), new Vector2(360f, 78f),
                    "重新检测状态", UiBtnStyle.Gold, 24, () =>
                    {
                        GameManage.Refresh(true, _ =>
                        {
                            var latest = GameManage.EvaluateVersionGate();
                            if (latest.Allowed) HideSubModal();
                            else ShowVersionGateNotice(latest);
                        });
                    });
            });
        }

        void HandleGmChanged()
        {
            if (_subModalDim == null || !_subModalDim.activeSelf || _txtSubModalTitle == null) return;
            string title = _txtSubModalTitle.text ?? "";
            if (title.Contains("调试工坊"))
            {
                if (!Gm.Allowed) HideSubModal();
                else OpenGmWorkshopModal();
            }
            else if (title.Contains("侠客档案"))
            {
                OpenSettingsModal();
            }
        }

        void AddGmButton(RectTransform parent, float y, float x, string label, UiBtnStyle style, Action onClick)
        {
            UiTokens.MakeComicButton(parent, "Gm_" + label, new Vector2(0.5f, 1f), new Vector2(x, y), new Vector2(376f, 78f),
                label, style, 22, () =>
                {
                    ProceduralSfx.I?.Play("click", 0.55f);
                    onClick?.Invoke();
                });
        }
    }
}
