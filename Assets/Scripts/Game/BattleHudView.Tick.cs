using System;
using ShadowForge.Sim;
using ShadowForge.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge
{
    public sealed partial class BattleHudView
    {
        // ==================== 6. 每帧刷新与丝滑动画 ====================

        public bool IsFullDrawerOpen
        {
            get
            {
                var curDk = _router != null ? _router.CurrentDrawer : DrawerKind.None;
                return curDk == DrawerKind.Martial || curDk == DrawerKind.Spirit
                    || curDk == DrawerKind.Dungeon || curDk == DrawerKind.Sect
                    || curDk == DrawerKind.Shop || curDk == DrawerKind.Arena;
            }
        }

        public void TickHud(float dt)
        {
            bool fullDrawerCoveringHud = IsFullDrawerOpen;

            if (!fullDrawerCoveringHud)
            {
                float hpRatio = _sim.Stats.MaxHp > 0 ? Mathf.Clamp01((float)_sim.HeroHp / _sim.Stats.MaxHp) : 0f;
                _hpDelayRatio = Mathf.MoveTowards(_hpDelayRatio, hpRatio, dt * (hpRatio < _hpDelayRatio ? 0.55f : 2.5f));
                _heroHpFill.fillAmount = hpRatio;
                _heroHpDelayFill.fillAmount = _hpDelayRatio;
                bool hasHeroShield = _sim.HeroShield > 0 && _sim.Stats.MaxHp > 0;
                if (_heroShieldTrackGo != null && _heroShieldTrackGo.activeSelf != hasHeroShield)
                    _heroShieldTrackGo.SetActive(hasHeroShield);
                if (_heroShieldFill != null)
                    _heroShieldFill.fillAmount = hasHeroShield ? Mathf.Clamp01((float)_sim.HeroShield / _sim.Stats.MaxHp) : 0f;
                _heroRageFill.fillAmount = Mathf.Clamp01(_sim.HeroRage / 100f);

                // 更新左上限时活服活动徽牌（非 Boss/秘境且非 0s 新手首屏时展示，零遮挡！）
                if (_liveOpsPill != null && _session != null)
                {
                    var ev = _session.ActiveLiveOpsEvent;
                    bool inSpecialBattle = _sim.Mode != BattleMode.MainCampaign || _sim.Phase == BattlePhase.BossFight || _sim.Phase == BattlePhase.BossIntro;
                    bool unlockedUi = _session.IsFeatureUnlocked(FeatureId.Furnace);
                    bool showEvent = ev != null && !inSpecialBattle && unlockedUi;
                    if (_liveOpsPill.activeSelf != showEvent) _liveOpsPill.SetActive(showEvent);
                    if (showEvent)
                    {
                        string tag = string.IsNullOrEmpty(ev.badge) ? "限时活动" : ev.badge;
                        string pillTxt = $"★ {tag} ×{_session.LiveOpsSoulGainMult:0.#}";
                        if (_txtLiveOpsPill.text != pillTxt) _txtLiveOpsPill.text = pillTxt;
                        if (_liveOpsPillDot != null)
                        {
                            bool dotOn = _session.CanClaimActiveLiveOpsGift();
                            if (_liveOpsPillDot.gameObject.activeSelf != dotOn) _liveOpsPillDot.gameObject.SetActive(dotOn);
                        }
                    }
                }

                // 更新左上流派实时触发链与护盾微章（26px 清晰可读：主角持有护盾时同步直白标注【金盾 XX%】，彻底消除玩家困惑！）
                if (_specStatusPill != null)
                {
                    bool showSpec = hasHeroShield || _session == null || _session.IsFeatureUnlocked(FeatureId.MartialHall) || _sim.Phase == BattlePhase.BossFight;
                    if (_specStatusPill.activeSelf != showSpec) _specStatusPill.SetActive(showSpec);
                    if (showSpec)
                    {
                        int si = _sim.ActiveSpecIndex;
                        int shPct = hasHeroShield ? Mathf.Max(1, Mathf.RoundToInt(100f * _sim.HeroShield / _sim.Stats.MaxHp)) : 0;
                        string specTxt;
                        if (si == 0)
                        {
                            _specStatusBg.color = hasHeroShield ? new Color(0.38f, 0.24f, 0.08f, 0.92f) : new Color(0.42f, 0.16f, 0.08f, 0.90f);
                            specTxt = hasHeroShield ? $"金盾 {shPct}% · 炽印 {_sim.BlazingMarkStacks}/4" : $"狂刃 · 炽印 {_sim.BlazingMarkStacks}/4";
                            _txtSpecStatus.color = hasHeroShield ? ArtLib.Hex("FFF099") : (_sim.BlazingMarkStacks >= 3 ? ArtLib.Hex("FFD84A") : ArtLib.Hex("FFE7B8"));
                        }
                        else if (si == 1)
                        {
                            int maxBurn = 0;
                            for (int k = 0; k < _sim.Enemies.Count; k++)
                                if (!_sim.Enemies[k].Dead && _sim.Enemies[k].BurnStacks > maxBurn) maxBurn = _sim.Enemies[k].BurnStacks;
                            _specStatusBg.color = hasHeroShield ? new Color(0.24f, 0.28f, 0.14f, 0.92f) : new Color(0.08f, 0.28f, 0.34f, 0.90f);
                            specTxt = hasHeroShield ? $"金盾 {shPct}% · 墨焰 ×{maxBurn}" : (maxBurn > 0 ? $"墨风 · 墨焰 ×{maxBurn}/8" : "墨风 · 墨焰蚀骨");
                            _txtSpecStatus.color = hasHeroShield ? ArtLib.Hex("FFF099") : ArtLib.Hex("88F8FF");
                        }
                        else
                        {
                            _specStatusBg.color = new Color(0.32f, 0.25f, 0.09f, 0.92f);
                            specTxt = shPct > 0 ? $"霸体 · 金盾 {shPct}%" : "霸体 · 反震就绪";
                            _txtSpecStatus.color = ArtLib.Hex("FFE688");
                        }
                        if (_txtSpecStatus.text != specTxt) _txtSpecStatus.text = specTxt;
                    }
                }
            }

            int curPower = _sim.Stats.TotalPower;
            if (curPower > _lastTrackedPower && _lastTrackedPower > 0)
                TriggerPowerSurgeBanner(curPower, curPower - _lastTrackedPower);
            _lastTrackedPower = curPower;

            if (_displayedPower != curPower)
            {
                int diff = curPower - _displayedPower;
                int step = Mathf.Abs(diff) < 12 ? diff : (int)(diff * Mathf.Clamp01(dt * 12f));
                if (step == 0) step = Math.Sign(diff);
                _displayedPower += step;
                _txtPower.text = UiTokens.FormatPowerNum(_displayedPower);
            }

            // 首领战败 / 超时后自动弹出「破壁指津」诊断（仅正式游玩态弹出，不影响无存档自动化截图验收）
            if (_prevHudBattlePhase == BattlePhase.BossFight && _sim.Mode == BattleMode.MainCampaign)
            {
                bool bossLost = _sim.Phase == BattlePhase.Defeated;
                bool bossTimeout = _sim.Phase == BattlePhase.Running && _sim.BossTimerLeft <= 0.1f;
                if ((bossLost || bossTimeout)
                    && _session != null
                    && ShadowForge.Platform.SaveManager.Enabled
                    && !ShadowForge.Platform.SaveManager.Volatile
                    && (_router == null || _router.CurrentDrawer == DrawerKind.None))
                {
                    ShowBossRescueModal(bossTimeout);
                }
            }
            _prevHudBattlePhase = _sim.Phase;

            // 关卡推进自动触发「战斗胜利」庆贺横幅（奖励口径与 SimBalance.GetStageClearRewards 100% 统一）
            if (_sim.StageIndex > _lastStageIndex)
            {
                int clearedSt = Math.Max(1, _sim.StageIndex - 1);
                _lastStageIndex = _sim.StageIndex;
                SimBalance.GetStageClearRewards(clearedSt, out int rwSoul, out int rwJade);
                TriggerVictoryBanner($"第 {clearedSt} 关妖王伏诛 · 迈入第 {_lastStageIndex} 关",
                    CurrencyType.SoulStone, rwSoul, CurrencyType.Jade, rwJade);
            }

            // 仅主界面可见时驱动背后 5 技能 / 自动战斗光环 / 魂晶球 / 徽章呼吸，杜绝全屏殿堂（如武学心法树）每帧被隐藏 Canvas 节点强制重建导致帧耗 >20ms！
            if (_trialBannerTimer > 0f)
            {
                _trialBannerTimer -= dt;
                if (_trialBannerTimer <= 0f && _trialBannerGo != null && _trialBannerGo.activeSelf)
                    _trialBannerGo.SetActive(false);
            }
            if (!fullDrawerCoveringHud)
            {
            // 5 技能动态图标同步、独立冷却、秒数读数、渐进解锁态与就绪流光呼吸
            bool starvedOfSoul = _sim.IsSkillStarvedOfSoul;
            for (int i = 0; i < _skillCdOverlays.Length && i < _sim.Skills.Count; i++)
            {
                var sk = _sim.Skills[i];
                bool unlocked = sk.Unlocked;
                if (_skillIcons != null && i < _skillIcons.Length && _skillIcons[i] != null
                    && _renderedSkillBookIds != null && i < _renderedSkillBookIds.Length
                    && _renderedSkillBookIds[i] != sk.SkillBookId)
                {
                    _renderedSkillBookIds[i] = sk.SkillBookId;
                    var sp = ArtLib.Load(sk.IconKey);
                    if (sp != null) _skillIcons[i].sprite = sp;
                }
                if (_skillLocks != null && i < _skillLocks.Length && _skillLocks[i] != null && _skillLocks[i].activeSelf != !unlocked)
                    _skillLocks[i].SetActive(!unlocked);
                if (_skillIcons != null && i < _skillIcons.Length && _skillIcons[i] != null)
                    _skillIcons[i].color = !unlocked
                        ? new Color(0.50f, 0.46f, 0.42f, 0.85f)
                        : (starvedOfSoul ? new Color(0.56f, 0.52f, 0.48f, 0.88f) : Color.white);
                _skillCdOverlays[i].fillAmount = unlocked
                    ? (starvedOfSoul ? 0.62f : (sk.Cooldown > 0f ? Mathf.Clamp01(sk.CooldownLeft / sk.Cooldown) : 0f))
                    : 0f;
                if (_skillCdTexts != null && i < _skillCdTexts.Length && _skillCdTexts[i] != null)
                {
                    if (unlocked && starvedOfSoul)
                    {
                        _skillCdTexts[i].enabled = true;
                        _skillCdTexts[i].fontSize = 26;
                        _skillCdTexts[i].color = ArtLib.Hex("FFBF7A");
                        if (_skillCdTexts[i].text != "需晶") _skillCdTexts[i].text = "需晶";
                    }
                    else
                    {
                        bool onCd = unlocked && sk.CooldownLeft > 0.1f;
                        _skillCdTexts[i].enabled = onCd;
                        if (onCd)
                        {
                            _skillCdTexts[i].fontSize = 36;
                            _skillCdTexts[i].color = ArtLib.Hex("FFF6CC");
                            string secStr = Mathf.CeilToInt(sk.CooldownLeft).ToString();
                            if (_skillCdTexts[i].text != secStr) _skillCdTexts[i].text = secStr;
                        }
                    }
                }
                bool ready = unlocked && !starvedOfSoul && sk.CooldownLeft <= 0f;
                float pulse = ready ? (0.48f + 0.34f * Mathf.Sin(Time.time * 8f + i)) : 0f;
                Color ringCol = string.IsNullOrEmpty(sk.ElementHex) ? new Color(1f, 0.84f, 0.24f, pulse) : Color.Lerp(ArtLib.Hex(sk.ElementHex), new Color(1f, 0.88f, 0.34f), 0.45f);
                ringCol.a = pulse;
                _skillGlowRings[i].color = ringCol;
            }

            // 右端【自动战斗】持续双轨旋转光圈 + 彗星光点 + 内轮转动（暂停时定格、手动技能时切青蓝清晰提示！）
            bool isPaused = _sim.IsPaused;
            bool autoSkillsOn = _sim.AutoCastSkills;
            bool combatRunning = !isPaused && _sim.Phase != BattlePhase.Defeated;
            int activeAutoCnt = _session != null ? _session.GetEnabledAutoModuleCount() : 1;
            bool fullHangup = autoSkillsOn && activeAutoCnt >= 2;
            float orbitSpd = fullHangup ? -215f : (autoSkillsOn ? -165f : -72f);
            float counterSpd = fullHangup ? 145f : (autoSkillsOn ? 112f : 48f);
            float autoPulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 5.2f);
            if (combatRunning)
            {
                if (_autoOrbitRingARt != null) _autoOrbitRingARt.Rotate(0f, 0f, orbitSpd * dt);
                if (_autoOrbitSparkRt != null) _autoOrbitSparkRt.Rotate(0f, 0f, orbitSpd * dt);
                if (_autoOrbitRingBRt != null) _autoOrbitRingBRt.Rotate(0f, 0f, counterSpd * dt);
                if (_autoWheelRt != null) _autoWheelRt.Rotate(0f, 0f, (fullHangup ? -88f : -56f) * dt);
            }
            if (_autoOrbitRingA != null)
            {
                Color ringCol = isPaused ? ArtLib.Hex("FFB84D") : (!autoSkillsOn ? ArtLib.Hex("68D4FF") : (fullHangup ? ArtLib.Hex("FFD84A") : ArtLib.Hex("5EFFA8")));
                ringCol.a = combatRunning ? (0.80f + 0.20f * autoPulse) : 0.34f;
                _autoOrbitRingA.color = ringCol;
            }
            if (_autoOrbitRingB != null)
            {
                Color subCol = fullHangup ? new Color(1f, 0.96f, 0.72f, 0.92f) : new Color(0.84f, 1f, 0.90f, 0.86f);
                subCol.a = combatRunning ? (0.68f + 0.26f * autoPulse) : 0.18f;
                _autoOrbitRingB.color = subCol;
            }
            if (_autoOrbitSpark != null)
            {
                _autoOrbitSpark.enabled = combatRunning;
                _autoOrbitSpark.color = fullHangup ? ArtLib.Hex("FFF9C4") : Color.white;
            }
            if (_autoWheelGlow != null)
            {
                Color gCol = isPaused
                    ? new Color(1f, 0.68f, 0.22f, 0.24f)
                    : (fullHangup ? new Color(1f, 0.84f, 0.24f, 0.42f + 0.24f * autoPulse) : new Color(0.32f, 0.98f, 0.58f, 0.30f + 0.20f * autoPulse));
                if (!combatRunning && !isPaused) gCol.a = 0.08f;
                _autoWheelGlow.color = gCol;
            }
            if (_txtAutoWheel != null)
            {
                _txtAutoWheel.text = isPaused ? "已暂停" : (!autoSkillsOn ? "手动技" : (activeAutoCnt >= 4 ? "全自动" : "自动中"));
                _txtAutoWheel.color = isPaused ? ArtLib.Hex("FFC266") : (!autoSkillsOn ? ArtLib.Hex("8CE4FF") : (fullHangup ? ArtLib.Hex("FFE66D") : ArtLib.Hex("7CFFB2")));
            }
            if (_pauseOverlayBanner != null)
            {
                bool showPauseBanner = isPaused && (_router == null || _router.CurrentDrawer == DrawerKind.None);
                if (_pauseOverlayBanner.activeSelf != showPauseBanner)
                    _pauseOverlayBanner.SetActive(showPauseBanner);
            }

            // 中央【魂晶】漩涡球随催化倍率动态提速旋转 + 仅对内层球体与光晕施加呼吸/催化脉冲（保持外框 1:1 零扩框撞击相邻按钮、铭牌字号恒定 28px！）
            int soulCnt = _session != null ? _session.GetCurrency(CurrencyType.SoulStone) : 0;
            int activeSoulMult = _session != null ? _session.GetActiveSoulCatalystMultiplier() : 1;
            bool catalyzing = soulCnt > 0 && activeSoulMult > 0;
            float punch = 0f;
            if (_soulOrbPunchTimer > 0f)
            {
                _soulOrbPunchTimer = Mathf.Max(0f, _soulOrbPunchTimer - dt);
                punch = Mathf.Sin((_soulOrbPunchTimer / 0.30f) * Mathf.PI) * 0.22f;
            }
            float breath = catalyzing ? (0.04f * Mathf.Sin(Time.time * 4.8f)) : 0f;
            if (_soulOrbSpinRt != null)
            {
                _soulOrbSpinRt.Rotate(0f, 0f, (catalyzing ? -(36f + activeSoulMult * 11f) : -14f) * dt);
                _soulOrbSpinRt.localScale = Vector3.one * (1f + breath + punch);
            }
            if (_soulGlowImg != null)
            {
                _soulGlowImg.rectTransform.localScale = Vector3.one * (1f + breath * 1.4f + punch * 1.15f);
                _soulGlowImg.color = catalyzing
                    ? new Color(0.45f, 0.62f, 1f, 0.50f + 0.28f * Mathf.Sin(Time.time * 4.8f))
                    : new Color(0.35f, 0.45f, 0.70f, 0.18f);
            }
            if (_soulOrbBurstRing != null)
            {
                if (_soulOrbBurstTimer > 0f)
                {
                    _soulOrbBurstTimer = Mathf.Max(0f, _soulOrbBurstTimer - dt);
                    float u = 1f - (_soulOrbBurstTimer / 0.28f);
                    float sc = Mathf.Lerp(1.0f, 1.72f, u);
                    _soulOrbBurstRing.rectTransform.localScale = Vector3.one * sc;
                    _soulOrbBurstRing.color = new Color(0.62f, 0.92f, 1f, (1f - u) * 0.85f);
                }
                else if (_soulOrbBurstRing.color.a > 0.001f)
                {
                    _soulOrbBurstRing.color = new Color(0.62f, 0.92f, 1f, 0f);
                }
            }

            // 右下角【世界之树】可升级金光呼吸脉冲
            int treeCost = _session != null ? MetaConfig.GetForgeUpgradeCost(_sim.ForgeLevel) : SimBalance.ForgeUpgradeCost(_sim.ForgeLevel);
            bool canTreeUp = treeCost > 0 && _sim.ArcaneDust >= treeCost;
            if (_treeBadgeGlow != null)
            {
                _treeBadgeGlow.color = canTreeUp
                    ? new Color(1f, 0.84f, 0.26f, 0.48f + 0.34f * Mathf.Sin(Time.time * 6.5f))
                    : new Color(1f, 0.84f, 0.26f, 0f);
            }

            // 首领就绪（严格受主线任务 + 波次双重门控！）与主线可领轻呼吸脉动
            bool bossChallengeReady = _session != null ? _session.CanChallengeCurrentStageBoss(out _) : _sim.BossReady;
            if (_bossDotRt != null)
            {
                float bScale = bossChallengeReady ? (1.03f + 0.045f * Mathf.Sin(Time.time * 6.0f)) : 1f;
                _bossDotRt.localScale = Vector3.one * bScale;
            }
            if (_questBtnRt != null && _session != null)
            {
                bool qReady = _session.CanClaimCurrentQuest();
                float qScale = qReady ? (1.01f + 0.02f * Mathf.Sin(Time.time * 5.2f)) : 1f;
                _questBtnRt.localScale = Vector3.one * qScale;
            }
            } // end !fullDrawerCoveringHud

            TickSwordIntentWidget(dt);
            TickEncounterWidget(dt);
            TickBanners(dt);
            TickFtueGuide(dt);
            if (!fullDrawerCoveringHud) RefreshBossBar(dt);

            // 监听增量新功能解锁事件，触发庆祝仪式（批量全解不刷屏）
            if (_session != null && _session.Profile.UnlockedFeatureMask != _lastSeenUnlockMask)
            {
                int added = _session.Profile.UnlockedFeatureMask & ~_lastSeenUnlockMask;
                _lastSeenUnlockMask = _session.Profile.UnlockedFeatureMask;
                int bitCount = 0;
                int firstBit = -1;
                for (int b = 0; b <= (int)FeatureId.Arena; b++)
                {
                    if ((added & (1 << b)) != 0) { bitCount++; if (firstBit < 0) firstBit = b; }
                }
                if (bitCount > 0 && bitCount <= 2 && firstBit >= 0)
                    TriggerFeatureUnlockBanner((FeatureId)firstBit);
            }

            if (_sim.ActiveModalLoot != _lastModalItem)
                RefreshLootModal();

            for (int i = 0; i < 12; i++)
            {
                if (_slotPulseTimers[i] > 0f)
                {
                    _slotPulseTimers[i] = Mathf.Max(0f, _slotPulseTimers[i] - dt);
                    float u = 1f - _slotPulseTimers[i] / 0.34f;
                    float amp = i == (int)EquipSlot.Charm ? 0.06f : 0.08f;
                    float sc = 1f + Mathf.Sin(u * Mathf.PI) * amp;
                    if (_slotRts[i] != null)
                        _slotRts[i].localScale = _slotPulseTimers[i] <= 0f ? Vector3.one : Vector3.one * sc;
                }
                // 高阶（史诗/传说/神话/太古）装备槽周期斜向鎏金扫光（零 GC，赋予主屏活景生命力）
                if (!fullDrawerCoveringHud && _slotSheenImgs[i] != null && _slotSheenRts[i] != null)
                {
                    int rTier = _cachedSlotRars[i];
                    bool wantSheen = rTier >= 3;
                    if (_slotSheenImgs[i].enabled != wantSheen) _slotSheenImgs[i].enabled = wantSheen;
                    if (wantSheen)
                    {
                        float period = rTier >= 5 ? 2.6f : 3.8f;
                        float phase = ((Time.time + i * 0.29f) % period) / period;
                        if (phase < 0.32f)
                        {
                            float t = phase / 0.32f;
                            _slotSheenRts[i].anchoredPosition = new Vector2(Mathf.Lerp(-170f, 170f, t), 0f);
                            float alpha = Mathf.Sin(t * Mathf.PI) * (rTier >= 6 ? 0.56f : (rTier >= 5 ? 0.42f : 0.30f));
                            _slotSheenImgs[i].color = rTier >= 6
                                ? new Color(1f, 0.88f, 0.48f, alpha)
                                : new Color(1f, 0.96f, 0.84f, alpha);
                        }
                        else
                        {
                            _slotSheenImgs[i].color = new Color(1f, 0.96f, 0.84f, 0f);
                        }
                    }
                }
            }

            _drawerHost?.TickDrawer(dt);
            _hudRefreshAccum += dt;
            float refreshGap = fullDrawerCoveringHud ? 0.35f : 0.12f;
            if (_hudRefreshAccum >= refreshGap)
            {
                _hudRefreshAccum = 0f;
                RefreshAll(false);
            }
        }

        void TickSwordIntentWidget(float dt)
        {
            if (_swordIntentRt == null || _sim == null) return;
            bool inDrawer = _router != null && _router.CurrentDrawer != DrawerKind.None;
            bool inOverlay = _sim.IsPaused
                || _sim.Phase == BattlePhase.DungeonIntro
                || _sim.Phase == BattlePhase.DungeonResult
                || (_dungeonResultDim != null && _dungeonResultDim.activeSelf)
                || (_liveOpsModal != null && _liveOpsModal.activeSelf)
                || (_bossRescueModal != null && _bossRescueModal.activeSelf)
                || (_drawerHost != null && _drawerHost.IsSubModalOpen);
            bool hasStartedCharge = _sim.SwordIntent >= 1f || _sim.Phase == BattlePhase.BossFight || _sim.Mode != BattleMode.MainCampaign;
            bool show = !inDrawer && !inOverlay && hasStartedCharge;
            if (_swordIntentRt.gameObject.activeSelf != show)
                _swordIntentRt.gameObject.SetActive(show);
            if (!show) return;

            float ratio = Mathf.Clamp01(_sim.SwordIntent / BattleSim.SwordIntentMax);
            bool ready = _sim.IsSwordIntentReady;
            if (_swordIntentFill != null)
            {
                _swordIntentFill.fillAmount = ratio;
                _swordIntentFill.color = ready ? ArtLib.Hex("FFE24A") : ArtLib.Hex("FF8C24");
            }
            if (_swordIntentGlow != null)
            {
                float a = ready ? (0.62f + 0.34f * Mathf.Sin(Time.time * 9.5f)) : (ratio * 0.22f);
                _swordIntentGlow.color = ready
                    ? new Color(1f, 0.46f, 0.14f, a)
                    : new Color(1f, 0.72f, 0.22f, a);
            }
            if (_swordIntentIcon != null)
            {
                _swordIntentIcon.color = ready ? Color.white : new Color(0.95f, 0.88f, 0.78f, 0.92f);
            }
            if (_swordIntentPillBg != null)
            {
                _swordIntentPillBg.color = ready
                    ? new Color(0.76f, 0.18f, 0.10f, 0.96f)
                    : new Color(0.20f, 0.14f, 0.10f, 0.94f);
            }
            if (_txtSwordIntent != null)
            {
                _txtSwordIntent.text = ready ? "斩 天!" : $"剑意{Mathf.FloorToInt(ratio * 100f)}%";
                _txtSwordIntent.color = ready ? ArtLib.Hex("FFF9C8") : ArtLib.Hex("FFE9A6");
            }
            float sc = ready ? (1.03f + 0.045f * Mathf.Sin(Time.time * 8.5f)) : 1f;
            _swordIntentRt.localScale = Vector3.one * sc;
        }

        void TickEncounterWidget(float dt)
        {
            if (_encounterRt == null || _session == null || _sim == null) return;
            var enc = _session.ActiveEncounter;
            bool inDrawer = _router != null && _router.CurrentDrawer != DrawerKind.None;
            bool inOverlay = _sim.IsPaused
                || _sim.Mode != BattleMode.MainCampaign
                || _sim.Phase == BattlePhase.BossFight
                || _sim.Phase == BattlePhase.BossIntro
                || (_dungeonResultDim != null && _dungeonResultDim.activeSelf)
                || (_liveOpsModal != null && _liveOpsModal.activeSelf)
                || (_bossRescueModal != null && _bossRescueModal.activeSelf)
                || (_drawerHost != null && _drawerHost.IsSubModalOpen);
            bool show = enc != null && enc.Active && !inDrawer && !inOverlay;
            if (_encounterRt.gameObject.activeSelf != show)
                _encounterRt.gameObject.SetActive(show);
            if (!show) return;

            if (_encounterGlow != null)
                _encounterGlow.color = new Color(1f, 0.76f, 0.20f, 0.54f + 0.34f * Mathf.Sin(Time.time * 7.5f));
            if (_encounterIcon != null)
            {
                string key = enc.Kind switch
                {
                    InkEncounterKind.GoldenLootPig => "ic_encounter_pig",
                    InkEncounterKind.SwordImmortal => "ic_soul",
                    InkEncounterKind.MasterBlacksmith => "ic_enhance_stone",
                    InkEncounterKind.LootFrenzyPortal => "ic_soul",
                    _ => "ic_power_swords"
                };
                var sp = UiTokens.UiSprite(key) ?? UiTokens.UiSprite("ic_chest_gold");
                if (sp != null && _encounterIcon.sprite != sp) _encounterIcon.sprite = sp;
            }
            if (_txtEncounterLbl != null)
            {
                string tag = enc.Kind switch
                {
                    InkEncounterKind.GoldenLootPig => "金猪",
                    InkEncounterKind.SwordImmortal => "剑仙",
                    InkEncounterKind.AncientSwordTomb => "剑冢",
                    InkEncounterKind.DemonWager => "赌约",
                    InkEncounterKind.MasterBlacksmith => "神匠",
                    _ => "狂潮"
                };
                _txtEncounterLbl.text = $"{tag}{Mathf.CeilToInt(enc.TimeLeftSec)}s";
            }
            _encounterRt.localScale = Vector3.one * (1.02f + 0.04f * Mathf.Sin(Time.time * 6.2f));
        }

        void TickBanners(float dt)
        {
            if (_powerBannerTimer > 0f && _powerBannerRt != null)
            {
                _powerBannerTimer -= dt;
                _powerBannerRollElapsed += dt;

                // 剑灵阁/武学殿等养成殿堂内升级保持 100% 置顶可见强感知；仅在秘境大厅/秘境首领双顶栏/秘境开场/结算/抽卡演出期间避让防压盖！
                var dk = _router != null ? _router.CurrentDrawer : DrawerKind.None;
                bool isCenterModal = dk == DrawerKind.Furnace || dk == DrawerKind.WorldTree
                    || dk == DrawerKind.AutoSettings || dk == DrawerKind.Realm || dk == DrawerKind.BossPreview || dk == DrawerKind.SoulAltar;
                bool inDungeonOverlay = dk == DrawerKind.Dungeon
                    || (_dungeonBarPanel != null && _dungeonBarPanel.activeSelf && _bossBarPanel != null && _bossBarPanel.activeSelf);
                bool blockedByOverlay = inDungeonOverlay
                    || (_victoryOverlayRt != null && _victoryOverlayRt.gameObject.activeSelf)
                    || (_dungeonIntroBannerRt != null && _dungeonIntroBannerRt.gameObject.activeSelf)
                    || (_dungeonResultDim != null && _dungeonResultDim.activeSelf)
                    || (_drawerHost != null && (_drawerHost.IsCeremonyActive || _drawerHost.IsSubModalOpen));
                bool inDrawer = dk != DrawerKind.None;
                bool hasTopBar = !inDrawer && ((_bossBarPanel != null && _bossBarPanel.activeSelf)
                    || (_dungeonBarPanel != null && _dungeonBarPanel.activeSelf));

                float topBarY = -Mathf.Max(84f, PortraitViewport.TopSafeDesignPx + 12f);
                // 殿堂全屏展开时让战力横幅在 FullHeader 下缘缝隙居中微缩 0.78×，既 100% 置顶强感知，又避开左上标题字与下方主卡片文字！
                bool fullDrawerHeader = inDrawer && !isCenterModal;
                float targetY = inDrawer
                    ? (isCenterModal ? (topBarY - 22f) : (topBarY - 34f))
                    : (hasTopBar ? (_powerBannerBaseY - 148f) : _powerBannerBaseY);

                // 丝滑里程表滚字（EaseOutCubic 0.42s 滚到最新总战力）
                float rollT = Mathf.Clamp01(_powerBannerRollElapsed / 0.42f);
                float eased = 1f - (1f - rollT) * (1f - rollT) * (1f - rollT);
                _powerBannerDisplayPower = Mathf.Lerp(_powerBannerRollStart, _powerBannerTargetPower, eased);
                if (_txtBannerPower != null)
                    _txtBannerPower.text = UiTokens.FormatPowerNum(Mathf.RoundToInt(_powerBannerDisplayPower));

                _powerBannerRt.anchoredPosition = new Vector2(0f, targetY);
                Vector3 goalScale = fullDrawerHeader ? (Vector3.one * 0.78f) : Vector3.one;
                _powerBannerRt.localScale = Vector3.Lerp(_powerBannerRt.localScale, goalScale, Mathf.Clamp01(dt * 14f));
                if (!blockedByOverlay)
                    _powerBannerRt.SetAsLastSibling();
                float fade = _powerBannerTimer < 0.38f ? Mathf.Clamp01(_powerBannerTimer / 0.38f) : 1f;
                _powerBannerCg.alpha = blockedByOverlay ? 0f : fade;
                if (_powerBannerTimer <= 0f)
                {
                    _powerBannerAccDelta = 0;
                    _powerBannerRt.gameObject.SetActive(false);
                }
            }

            if (_victoryTimer > 0f && _victoryOverlayRt != null)
            {
                _victoryTimer -= dt;
                if (_victoryRaysRt != null) _victoryRaysRt.Rotate(0f, 0f, 22f * dt);
                if (_victoryTimer < 0.4f)
                    _victoryCg.alpha = Mathf.Clamp01(_victoryTimer / 0.4f);
                if (_victoryTimer <= 0f)
                    _victoryOverlayRt.gameObject.SetActive(false);
            }

            if (_rewardToastTimer > 0f && _rewardToastRt != null)
            {
                _rewardToastTimer -= dt;
                if (_rewardRaysRt != null) _rewardRaysRt.Rotate(0f, 0f, 28f * dt);
                _rewardToastRt.localScale = Vector3.Lerp(_rewardToastRt.localScale, Vector3.one, Mathf.Clamp01(dt * 12f));
                if (_rewardToastTimer < 0.35f)
                    _rewardToastCg.alpha = Mathf.Clamp01(_rewardToastTimer / 0.35f);
                if (_rewardToastTimer <= 0f)
                    _rewardToastRt.gameObject.SetActive(false);
            }

            if (_unlockBannerTimer > 0f && _unlockBannerRt != null)
            {
                bool occluded = _router != null && _router.CurrentDrawer != DrawerKind.None;
                if (occluded)
                {
                    _unlockBannerTimer = 0f;
                    _unlockBannerRt.gameObject.SetActive(false);
                }
                else
                {
                    _unlockBannerTimer -= dt;
                    if (_unlockRaysRt != null) _unlockRaysRt.Rotate(0f, 0f, 24f * dt);
                    _unlockBannerRt.localScale = Vector3.Lerp(_unlockBannerRt.localScale, Vector3.one, Mathf.Clamp01(dt * 12f));
                    if (_unlockBannerTimer < 0.45f)
                        _unlockBannerCg.alpha = Mathf.Clamp01(_unlockBannerTimer / 0.45f);
                    if (_unlockBannerTimer <= 0f)
                    {
                        _unlockBannerRt.gameObject.SetActive(false);
                        RefreshLootModal();
                    }
                }
            }

            if (_unlockBannerTimer <= 0f && _pendingUnlockQueue.Count > 0
                && (_router == null || _router.CurrentDrawer == DrawerKind.None)
                && (_sim == null || _sim.ActiveModalLoot == null)
                && (_lootModalRoot == null || !_lootModalRoot.activeSelf))
            {
                ShowFeatureUnlockBannerNow(_pendingUnlockQueue.Dequeue());
            }

            if (_forgeFeedTimer > 0f && _forgeFeedRt != null)
            {
                _forgeFeedTimer -= dt;
                if (_forgeFeedTimer < 0.45f)
                    _forgeFeedCg.alpha = Mathf.Clamp01(_forgeFeedTimer / 0.45f);
                if (_forgeFeedTimer <= 0f)
                    _forgeFeedRt.gameObject.SetActive(false);
            }
        }

        void TickFtueGuide(float dt)
        {
            if (_ftueGuideRoot == null) return;
            bool baseAllow = _session != null
                && _session.Profile.CurrentQuestIndex < 25
                && _sim.ActiveModalLoot == null
                && (_victoryOverlayRt == null || !_victoryOverlayRt.gameObject.activeSelf)
                && (_unlockBannerRt == null || !_unlockBannerRt.gameObject.activeSelf)
                && (_liveOpsModal == null || !_liveOpsModal.activeSelf)
                && (_drawerHost == null || (!_drawerHost.IsSubModalOpen && !_drawerHost.IsCeremonyActive));

            if (!baseAllow)
            {
                if (_ftueGuideRoot.gameObject.activeSelf) _ftueGuideRoot.gameObject.SetActive(false);
                return;
            }

            RectTransform target = null;
            string tip = "";
            bool inDrawer = _router != null && _router.CurrentDrawer != DrawerKind.None;

            if (inDrawer)
            {
                // 系统殿堂/弹窗内部延续引导（覆盖世界树/强化/首领/境界/心法/藏经阁/神技/坊市/秘境/灵脉/剑灵全首开闭环）
                if (_drawerHost == null || !_drawerHost.TryResolveInDrawerGuideTarget(_router.CurrentDrawer, out target, out tip))
                {
                    if (_ftueGuideRoot.gameObject.activeSelf) _ftueGuideRoot.gameObject.SetActive(false);
                    return;
                }
            }
            else
            {
                var q = _session.CurrentQuest;
                if (_session.CanClaimCurrentQuest())
                {
                    target = _questBtnRt;
                    tip = "点击领取主线豪礼！";
                }
                else if (q != null
                    && _session.Profile.CurrentQuestIndex == 0
                    && q.GoalType == QuestGoalType.KillEnemies
                    && _session.Profile.GetExtInt("ftue_orb_tapped", 0) == 0
                    && _session.GetCurrency(CurrencyType.SoulStone) > 0
                    && (_soulOrbSpinRt != null || _soulOrbRt != null))
                {
                    target = _soulOrbSpinRt != null ? _soulOrbSpinRt : _soulOrbRt;
                    tip = "点击中央【魂晶球】放技能，斩妖爆神装！";
                }
                else if (q != null && q.GoalType == QuestGoalType.UpgradeForgeLevel && _session.IsFeatureUnlocked(FeatureId.Furnace))
                {
                    target = _worldTreeBadgeRt;
                    tip = "点击【世界之树】升级提爆率！";
                }
                else if (q != null && q.GoalType == QuestGoalType.ClearStage && _session.CanChallengeCurrentStageBoss(out _))
                {
                    target = _bossDotRt;
                    string bNm = EnemyCatalog.Get(EnemyCatalog.GetStageBossArchetype(_sim.StageIndex)).Name;
                    tip = $"点击挑战关底{bNm}！";
                }
                else if (q != null && q.GoalType == QuestGoalType.EnhanceAnySlot && _session.IsFeatureUnlocked(FeatureId.MartialHall))
                {
                    target = _slotForgeBtnRt != null ? _slotForgeBtnRt : _martialNavRt;
                    tip = "点击【全身强化】提升装备槽！";
                }
                else if (q != null && q.GoalType == QuestGoalType.RealmBreakthrough && _session.IsFeatureUnlocked(FeatureId.Realm) && _session.CanRealmBreakthrough())
                {
                    target = _realmBadgeRt;
                    tip = "点击【头衔渡劫】突破境界战力暴涨！";
                }
                else if (q != null && GameSession.GetQuestTargetRoute(q, out int reqFeat, out int drawerId, out _)
                    && (reqFeat < 0 || _session.IsFeatureUnlocked((FeatureId)reqFeat)))
                {
                    var dKind = (DrawerKind)drawerId;
                    if (dKind == DrawerKind.Martial && _navBtnRts[2] != null)
                    {
                        target = _navBtnRts[2];
                        tip = q.GoalType == QuestGoalType.StudyTalent ? "进【武学殿】研习流派心法！"
                            : (q.GoalType == QuestGoalType.AllocateBlessing ? "进【武学殿】分配经脉赐福点！"
                            : (q.GoalType == QuestGoalType.UpgradeRuneTotal ? "进【藏经阁】免费参悟神技！"
                            : "进【武学殿】升级或装配神技！"));
                    }
                    else if (dKind == DrawerKind.Shop && _navBtnRts[5] != null)
                    {
                        target = _navBtnRts[5];
                        tip = "进【江湖坊市】领取每日免费礼！";
                    }
                    else if (dKind == DrawerKind.Dungeon && _navBtnRts[3] != null)
                    {
                        target = _navBtnRts[3];
                        tip = q.GoalType == QuestGoalType.ExploreCavern ? "进【妖窟秘境 · 灵脉】一键探矿！" : "进【妖窟秘境】挑战红晶矿洞！";
                    }
                    else if (dKind == DrawerKind.Spirit && _navBtnRts[1] != null)
                    {
                        target = _navBtnRts[1];
                        tip = q.GoalType == QuestGoalType.SummonSpirit ? "进【剑灵阁】免费唤灵结契剑灵！" : "进【剑灵阁】升级出战剑灵！";
                    }
                    else if (dKind == DrawerKind.Sect && _navBtnRts[0] != null)
                    {
                        target = _navBtnRts[0];
                        tip = "进【宗门仙山】聚灵宝殿每日签到！";
                    }
                }
            }

            if (target == null || !target.gameObject.activeInHierarchy)
            {
                if (_ftueGuideRoot.gameObject.activeSelf) _ftueGuideRoot.gameObject.SetActive(false);
                return;
            }

            if (!_ftueGuideRoot.gameObject.activeSelf) _ftueGuideRoot.gameObject.SetActive(true);
            _ftueGuideRoot.SetAsLastSibling();

            // 用真实视觉中心与完整外廓包裹目标按钮（宽按钮外缘留 10px 净空，中央魂晶大球精确居中贴合不裁底边！）
            Vector3 worldCenter = target.TransformPoint(target.rect.center);
            Vector2 localCenter = _ftueGuideRoot.InverseTransformPoint(worldCenter);
            float pad = 10f + 4f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6.5f));
            bool isSoulOrb = target == _soulOrbSpinRt || target == _soulOrbRt;
            if (isSoulOrb) localCenter.y += 14f; // 居中环绕发光魂晶球体，彻底避开下方「500」魂晶读数牌！
            float frameW = isSoulOrb ? (132f + pad) : Mathf.Clamp(target.rect.width + pad * 2f, 80f, 440f);
            float frameH = isSoulOrb ? (132f + pad) : Mathf.Clamp(target.rect.height + pad * 2f, 64f, 220f);
            _ftueRingRt.sizeDelta = new Vector2(frameW, frameH);
            _ftueRingRt.anchoredPosition = localCenter;
            _ftueRingRt.localScale = Vector3.one;

            // 隐藏容易与邻近按钮/文字互撞的散落箭头，仅保留指环聚焦 + 停泊在 100% 净空安全带的醒目引导横牌！
            _ftueArrowRt.gameObject.SetActive(false);

            float botSafe = PortraitViewport.BottomSafeDesignPx;
            float pillY = inDrawer ? (268f + botSafe) : (856f + botSafe);
            _ftuePillRt.anchoredPosition = new Vector2(0f, pillY);
            if (_ftueGuideTxt.text != tip) _ftueGuideTxt.text = tip;
            var tipSettings = _ftueGuideTxt.GetGenerationSettings(new Vector2(2000f, 64f));
            tipSettings.scaleFactor = 1f;
            float prefW = _ftueGuideTxt.cachedTextGeneratorForLayout.GetPreferredWidth(tip, tipSettings);
            float pillW = Mathf.Clamp(prefW + 124f, 480f, 996f);
            if (Mathf.Abs(_ftuePillRt.sizeDelta.x - pillW) > 2f)
                _ftuePillRt.sizeDelta = new Vector2(pillW, 64f);
        }

        void RefreshBossBar(float dt)
        {
            bool inDungeon = _sim.Mode != BattleMode.MainCampaign;
            bool inDungeonIntro = inDungeon && _sim.Phase == BattlePhase.DungeonIntro;
            bool inDungeonResult = inDungeon && _sim.Phase == BattlePhase.DungeonResult;

            // 1. 进秘境后 100% 隐藏主线关卡波次条，绝不让「[墨韵竹林] 第 1 关」和秘境同时同屏打架！
            if (_stagePanelRt != null)
            {
                bool showCampaignStage = !inDungeon;
                if (_stagePanelRt.gameObject.activeSelf != showCampaignStage)
                    _stagePanelRt.gameObject.SetActive(showCampaignStage);
            }

            // 2. 秘境入场居中水墨金边大横幅（DungeonIntro 1.15s 期间霸气亮相）
            if (_dungeonIntroBannerRt != null)
            {
                bool showIntro = inDungeonIntro && (_router == null || _router.CurrentDrawer == DrawerKind.None);
                if (_dungeonIntroBannerRt.gameObject.activeSelf != showIntro)
                    _dungeonIntroBannerRt.gameObject.SetActive(showIntro);
                if (showIntro)
                {
                    int dIdx = GameSession.BattleModeToDungeonIndex(_sim.Mode);
                    int tier = Math.Max(1, _sim.DungeonFloor);
                    string title;
                    if (_sim.Mode == BattleMode.DungeonArena && _sim.ArenaDuelActive)
                    {
                        string tag = _sim.ArenaDuelIsRealPlayer ? "云端真人镜像" : "宗师幻影";
                        title = $"演武对决 · {_sim.ArenaDuelRivalName} ({tag})";
                    }
                    else if (dIdx >= 0 && dIdx <= 4)
                    {
                        var info = GameSession.GetDungeonDisplayInfo(dIdx);
                        string tStr = dIdx == 1 ? $"难度 {tier}" : $"第 {tier} {info.TierUnit}";
                        title = (_sim.Mode == BattleMode.DungeonBossBounty && _sim.DungeonSubWave >= 2)
                            ? $"★ 悬赏大妖降临 · {tStr} ★"
                            : $"{info.Name} · {tStr}";
                    }
                    else
                    {
                        title = $"镇魔试炼 · 第 {tier} 阶";
                    }
                    _txtDungeonIntroTitle.text = title;
                    _txtDungeonIntroSub.text = string.IsNullOrEmpty(_sim.DungeonActiveAffix) ? "限时破关 · 赢取海量珍宝" : _sim.DungeonActiveAffix;
                    float fade = _sim.DungeonIntroTimer < 0.24f ? Mathf.Clamp01(_sim.DungeonIntroTimer / 0.24f) : 1f;
                    _dungeonIntroCg.alpha = fade;
                    _dungeonIntroBannerRt.SetAsLastSibling();
                }
            }

            // 3. 秘境战后定格结算弹窗（0.65s 爆晶/凯旋慢镜结束后自动弹出，绝不私自秒退回草地！）
            if (!inDungeonResult)
            {
                _dungeonResultShownForCurrentRun = false;
                if (_dungeonResultDim != null && _dungeonResultDim.activeSelf)
                    _dungeonResultDim.SetActive(false);
            }
            else if (!_dungeonResultShownForCurrentRun && _sim.DungeonResultAnimTimer <= 0.01f && _session?.LastDungeonSettlement != null)
            {
                _dungeonResultShownForCurrentRun = true;
                ShowDungeonResultModal(_session.LastDungeonSettlement);
            }

            // 4. 专属秘境双行顶栏（秘境名+阶段+动态进度/4 阶宝箱轨+大号倒计时+退出钮）
            if (_dungeonBarPanel != null)
            {
                _dungeonBarPanel.SetActive(inDungeon);
                if (inDungeon)
                {
                    int secLeft = Mathf.CeilToInt(_sim.DungeonTimerLeft);
                    int tier = Math.Max(1, _sim.DungeonFloor);
                    if (_txtDungeonTimer != null)
                    {
                        _txtDungeonTimer.text = $"{secLeft}s";
                        _txtDungeonTimer.color = secLeft <= 6 ? ArtLib.Hex("FF7668") : ArtLib.Hex("FFF9E6");
                    }

                    bool isMine = _sim.Mode == BattleMode.DungeonDustMine;
                    if (_dungeonMilestoneRoot != null && _dungeonMilestoneRoot.activeSelf != isMine)
                        _dungeonMilestoneRoot.SetActive(isMine);

                    float prog = Mathf.Clamp01(_sim.DungeonProgress01);
                    if (_dungeonProgFill != null) _dungeonProgFill.fillAmount = prog;

                    if (isMine)
                    {
                        int pct = Mathf.RoundToInt(prog * 100f);
                        _txtDungeonInfo.text = $"红晶矿洞·第{tier}层 · 破晶 {pct}% ({_sim.DungeonMilestonesCleared}/4箱)";
                        if (_dungeonProgFill != null) _dungeonProgFill.color = ArtLib.Hex("FF4B76");
                        // 矿渊进度轨由 4 枚里程碑晶箱节点清晰指示，关闭中置文字彻底杜绝与 2 号晶箱重叠！
                        if (_txtDungeonProgLabel != null) _txtDungeonProgLabel.gameObject.SetActive(false);
                        for (int m = 0; m < 4; m++)
                        {
                            bool lit = _sim.DungeonMilestonesCleared > m;
                            if (_dungeonMilestoneDots[m] != null)
                                _dungeonMilestoneDots[m].color = lit ? ArtLib.Hex("FFD84A") : new Color(0.28f, 0.22f, 0.20f, 0.96f);
                            if (_dungeonMilestoneLbls[m] != null)
                                _dungeonMilestoneLbls[m].color = lit ? ArtLib.Hex("3B1E04") : ArtLib.Hex("CFC2B0");
                        }
                    }
                    else if (_sim.Mode == BattleMode.DungeonBossBounty)
                    {
                        if (_txtDungeonProgLabel != null) _txtDungeonProgLabel.gameObject.SetActive(true);
                        bool bossWave = _sim.DungeonSubWave >= 2;
                        _txtDungeonInfo.text = bossWave
                            ? $"妖王悬赏 · 难度{tier}（首领降临 · 斩杀掉神装）"
                            : $"妖王悬赏 · 难度{tier}（第 1/2 阶段 · 妖潮充能）";
                        if (_dungeonProgFill != null) _dungeonProgFill.color = bossWave ? ArtLib.Hex("FF6A2B") : ArtLib.Hex("E89A2C");
                        if (_txtDungeonProgLabel != null)
                            _txtDungeonProgLabel.text = bossWave
                                ? $"悬赏妖王击杀进度 {Mathf.RoundToInt(prog * 100f)}%"
                                : $"裂隙充能 {Mathf.RoundToInt(prog * 100f)}%（满100%召唤大妖王）";
                    }
                    else if (_sim.Mode == BattleMode.DungeonEndlessTower)
                    {
                        if (_txtDungeonProgLabel != null) _txtDungeonProgLabel.gameObject.SetActive(true);
                        bool isBossFloor = tier % 5 == 0;
                        _txtDungeonInfo.text = isBossFloor
                            ? $"无尽剑塔 · 第{tier}层（五层大妖 · 第{_sim.DungeonSubWave}/{_sim.DungeonSubWaveTotal}波）"
                            : $"无尽剑塔 · 第{tier}层（第{_sim.DungeonSubWave}/{_sim.DungeonSubWaveTotal}波）";
                        if (_dungeonProgFill != null) _dungeonProgFill.color = ArtLib.Hex("50C4FF");
                        if (_txtDungeonProgLabel != null) _txtDungeonProgLabel.text = $"清塔进度 {Mathf.RoundToInt(prog * 100f)}%";
                    }
                    else if (_sim.Mode == BattleMode.DungeonGuildBoss)
                    {
                        if (_txtDungeonProgLabel != null) _txtDungeonProgLabel.gameObject.SetActive(true);
                        _txtDungeonInfo.text = $"镇魔试炼 · 九幽魔尊 | 伤害 {FormatHudNum((int)Math.Min(int.MaxValue, _sim.DungeonDamageDealt))}";
                        if (_dungeonProgFill != null) _dungeonProgFill.color = ArtLib.Hex("FF5238");
                        if (_txtDungeonProgLabel != null) _txtDungeonProgLabel.text = $"30秒限时测伤 · 伤害越高魂晶分红越厚";
                    }
                    else
                    {
                        if (_txtDungeonProgLabel != null) _txtDungeonProgLabel.gameObject.SetActive(true);
                        if (_sim.ArenaDuelActive)
                        {
                            string tag = _sim.ArenaDuelIsRealPlayer ? "真人镜像" : "宗师幻影";
                            _txtDungeonInfo.text = $"演武擂台 · 对决【{_sim.ArenaDuelRivalName}】({tag})";
                            if (_dungeonProgFill != null) _dungeonProgFill.color = ArtLib.Hex("B86BFF");
                            if (_txtDungeonProgLabel != null) _txtDungeonProgLabel.text = $"1v1 擂台压制进度 {Mathf.RoundToInt(prog * 100f)}%";
                        }
                        else
                        {
                            _txtDungeonInfo.text = $"演武剑台 · 第{tier}阶（1v1 决战玄影剑宗）";
                            if (_dungeonProgFill != null) _dungeonProgFill.color = ArtLib.Hex("B86BFF");
                            if (_txtDungeonProgLabel != null) _txtDungeonProgLabel.text = $"宗师镜像压制进度 {Mathf.RoundToInt(prog * 100f)}%";
                        }
                    }
                }
            }

            // 5. 10 管 Boss 血条与独立金盾轨（主线首领 + 秘境所有大妖/悬赏妖王/剑塔5层大妖/玄影剑宗/仙盟魔尊 100% 启用！）
            EnemyUnit activeBoss = null;
            for (int k = 0; k < _sim.Enemies.Count; k++)
            {
                if (!_sim.Enemies[k].Dead && _sim.Enemies[k].IsBoss) { activeBoss = _sim.Enemies[k]; break; }
            }
            bool inMainBoss = !inDungeon && (_sim.Phase == BattlePhase.BossFight || _sim.Phase == BattlePhase.BossIntro);
            bool inDungeonBoss = inDungeon && !inDungeonIntro && !inDungeonResult && activeBoss != null;
            bool inBoss = inMainBoss || inDungeonBoss;
            bool inDrawerMenu = _router != null && _router.CurrentDrawer != DrawerKind.None;
            var bgmScene = inBoss
                ? ProceduralSfx.BgmScene.Boss
                : (inDungeon
                    ? ProceduralSfx.BgmScene.Dungeon
                    : (inDrawerMenu ? ProceduralSfx.BgmScene.Sect : ProceduralSfx.BgmScene.Battle));
            ProceduralSfx.I?.SetBgmScene(bgmScene);
            _bossBarPanel.SetActive(inBoss);
            if (!inBoss || activeBoss == null)
            {
                _bossVisualBossId = -1;
                if (_bossShieldTrackGo != null) _bossShieldTrackGo.SetActive(false);
                return;
            }

            // 秘境首领战时自动顺滑停泊于秘境顶栏正下方 12px，与 134px 秘境顶栏 0 重叠！
            if (_bossBarRt != null)
            {
                float topBaseY = -Mathf.Max(86f, PortraitViewport.TopSafeDesignPx + 12f);
                float wantY = inDungeonBoss ? (topBaseY - 342f) : (topBaseY - 198f);
                if (Mathf.Abs(_bossBarRt.anchoredPosition.y - wantY) > 1f)
                    _bossBarRt.anchoredPosition = new Vector2(0f, wantY);
            }

            var boss = activeBoss;
            _txtBossName.text = boss.Name;
            _txtBossTimer.text = $"{Mathf.CeilToInt(inDungeon ? _sim.DungeonTimerLeft : _sim.BossTimerLeft)}";

            // 10 管清晰逐管退血（一条一条从右往左顺滑扣完再切换下一管色，配同管暖白尾迹 + 独立下方金盾条，零叠色串色！）
            const int totalBars = 10;
            float actualRatio = boss.MaxHp > 0 ? Mathf.Clamp01((float)((double)boss.Hp / boss.MaxHp)) : 0f;
            if (boss.Id != _bossVisualBossId || actualRatio > _bossVisualRatio + 0.001f)
            {
                _bossVisualBossId = boss.Id;
                _bossVisualRatio = actualRatio;
                _bossTrailRatio = actualRatio;
            }
            else
            {
                float drainSpd = actualRatio <= 0.001f ? 1.85f : 0.45f;
                _bossVisualRatio = Mathf.MoveTowards(_bossVisualRatio, actualRatio, dt * drainSpd);
                _bossTrailRatio = Mathf.MoveTowards(_bossTrailRatio, _bossVisualRatio, dt * 0.22f);
            }

            float scaled = _bossVisualRatio * totalBars;
            int fullBars = Mathf.FloorToInt(scaled);
            float curFill = scaled - fullBars;
            if (_bossVisualRatio > 0f && curFill <= 0.001f && fullBars > 0)
            {
                curFill = 1f;
                fullBars--;
            }

            int dispBars = _bossVisualRatio <= 0f ? 0 : fullBars + 1;
            _txtBossBars.text = $"×{dispBars}";
            Color activeCol = BossBarPalette[fullBars % BossBarPalette.Length];
            Color darkTrough = ArtLib.Hex("1D1412");
            _bossHpFront.color = activeCol;
            _bossHpFront.fillAmount = _bossVisualRatio <= 0f ? 0f : curFill;
            // 尾迹严格限制在当前单管内，绝不跨管串色
            if (_bossHpTrail != null)
            {
                float trailInCurBar = Mathf.Clamp(_bossTrailRatio * totalBars - fullBars, _bossHpFront.fillAmount, 1f);
                _bossHpTrail.fillAmount = _bossVisualRatio <= 0f ? 0f : trailInCurBar;
            }
            // 底槽：深墨暗槽微透下一管暗色（压暗 62%），视觉焦距 100% 锁定当前单条主血条
            _bossHpBack.color = fullBars > 0
                ? Color.Lerp(BossBarPalette[(fullBars - 1) % BossBarPalette.Length], darkTrough, 0.62f)
                : darkTrough;

            // 独立底部 Boss 护盾金条（仅护盾存在时显现，与上方血条彻底分离零叠色！）
            bool hasBossShield = boss.Shield > 0 && boss.ShieldMax > 0;
            if (_bossShieldTrackGo != null)
                _bossShieldTrackGo.SetActive(hasBossShield);
            if (_bossShieldFill != null)
                _bossShieldFill.fillAmount = hasBossShield ? Mathf.Clamp01((float)((double)boss.Shield / boss.ShieldMax)) : 0f;

            if (_txtBossMech != null && _bossMechBg != null)
            {
                string burnSuffix = boss.BurnStacks > 0 ? $" · 墨焰×{boss.BurnStacks}" : "";
                string blessSuffix = _session != null && _session.HasActiveBossBlessing ? " · 护佑+25%" : "";
                burnSuffix += blessSuffix;
                if (boss.IsTelegraphing && boss.ActiveBossSkill != BossSkillKind.None)
                {
                    string skName = EnemyCatalog.GetBossSkillDisplayName(boss.ActiveBossSkill);
                    bool blink = Mathf.Sin(Time.time * 18f) > 0f;
                    _bossMechBg.color = boss.BossSkillInterruptible
                        ? (blink ? new Color(0.62f, 0.36f, 0.06f, 0.96f) : new Color(0.42f, 0.22f, 0.06f, 0.96f))
                        : (blink ? new Color(0.68f, 0.12f, 0.10f, 0.96f) : new Color(0.48f, 0.08f, 0.08f, 0.96f));
                    _txtBossMech.color = boss.BossSkillInterruptible ? ArtLib.Hex("FFF288") : ArtLib.Hex("FFE2C8");
                    _txtBossMech.text = boss.BossSkillInterruptible
                        ? $"⚠ {skName} · 可打断!"
                        : $"⚠ 蓄力 · {skName}!";
                }
                else if (boss.ShieldBreakWeakTimer > 0f)
                {
                    _bossMechBg.color = new Color(0.12f, 0.44f, 0.22f, 0.94f);
                    _txtBossMech.color = ArtLib.Hex("C4FFD2");
                    _txtBossMech.text = $"★ 破盾虚弱 +55% ({boss.ShieldBreakWeakTimer:0.0}s){burnSuffix}";
                }
                else if (boss.Shield > 0 && boss.ShieldMax > 0)
                {
                    int spct = Mathf.CeilToInt((float)(100.0 * boss.Shield / boss.ShieldMax));
                    bool isMirror = boss.ArtKey == "Enemies/dg_mirror_swordsman";
                    _bossMechBg.color = isMirror ? new Color(0.32f, 0.14f, 0.44f, 0.95f) : new Color(0.58f, 0.22f, 0.08f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("FFE696");
                    _txtBossMech.text = isMirror ? $"剑意金盾 {spct}% · 减伤50%{burnSuffix}" : $"炎魔护盾 {spct}% · 减伤50%{burnSuffix}";
                }
                else if (boss.IronArmorTimer > 0f)
                {
                    _bossMechBg.color = new Color(0.16f, 0.30f, 0.48f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("B8E6FF");
                    _txtBossMech.text = $"玄铁金身 {boss.IronArmorTimer:0.0}s · 直伤-64%{burnSuffix}";
                }
                else if (boss.FrenzyHitsLeft > 0)
                {
                    _bossMechBg.color = new Color(0.56f, 0.10f, 0.18f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("FFD0D6");
                    _txtBossMech.text = $"嗜血四连袭 · 余{boss.FrenzyHitsLeft}击!{burnSuffix}";
                }
                else if (boss.ThornsTimer > 0f)
                {
                    _bossMechBg.color = new Color(0.10f, 0.34f, 0.46f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("B8F4FF");
                    _txtBossMech.text = $"寒霜荆棘 {boss.ThornsTimer:0.0}s · 反伤压制{burnSuffix}";
                }
                else if (boss.Phase2Triggered)
                {
                    _bossMechBg.color = new Color(0.58f, 0.16f, 0.08f, 0.95f);
                    _txtBossMech.color = ArtLib.Hex("FFE288");
                    _txtBossMech.text = $"★ 焚天二阶段 · 攻速狂暴{burnSuffix}";
                }
                else
                {
                    if (inDungeon && boss.ArtKey == "Enemies/dg_mirror_swordsman")
                    {
                        _bossMechBg.color = new Color(0.24f, 0.14f, 0.34f, 0.92f);
                        _txtBossMech.color = ArtLib.Hex("F2D8FF");
                        _txtBossMech.text = $"玄影剑宗 · 半血剑意护体{burnSuffix}";
                    }
                    else
                    {
                        BattleSim.GetBossArchetypeInfo(_sim.StageIndex, out _, out _, out string mTag, out _, out int cSpec);
                        _bossMechBg.color = new Color(0.18f, 0.13f, 0.10f, 0.90f);
                        _txtBossMech.color = ArtLib.Hex("FFE7B5");
                        _txtBossMech.text = $"{mTag} · 推荐{SkillAndTalentConfig.SpecNames[cSpec]}{burnSuffix}";
                    }
                }
            }
        }

        public void RefreshAll(bool force)
        {
            if (force) _hudRefreshAccum = 0f;
            if (force || _cachedHeroLv != _sim.HeroLevel)
            {
                _cachedHeroLv = _sim.HeroLevel;
                _txtHeroLv.text = $"Lv.{_sim.HeroLevel}";
                _txtExpLv.text = _sim.HeroLevel.ToString();
            }
            if (force || _cachedExp != _sim.HeroExp || _cachedExpNeed != _sim.HeroExpNeed)
            {
                _cachedExp = _sim.HeroExp;
                _cachedExpNeed = _sim.HeroExpNeed;
                _expFill.fillAmount = _sim.HeroExpNeed > 0 ? Mathf.Clamp01((float)_sim.HeroExp / _sim.HeroExpNeed) : 0f;
                _txtExpVal.text = $"{UiTokens.FormatCompactNum(_sim.HeroExp)}/{UiTokens.FormatCompactNum(_sim.HeroExpNeed)}";
            }
            if (force || _cachedGold != _sim.Gold)
            {
                _cachedGold = _sim.Gold;
                _txtGold.text = FormatHudNum(_sim.Gold);
            }
            if (force || _cachedDust != _sim.ArcaneDust)
            {
                _cachedDust = _sim.ArcaneDust;
                _txtDust.text = FormatHudNum(_sim.ArcaneDust);
            }
            int topSoul = _session != null ? _session.GetCurrency(CurrencyType.SoulStone) : 0;
            if (_txtTopSoul != null && (force || _cachedTopSoul != topSoul))
            {
                _cachedTopSoul = topSoul;
                _txtTopSoul.text = FormatHudNum(topSoul);
            }

            if (_session != null && _txtHeroTitle != null)
            {
                string realmTxt = _session.CurrentRealm.Name.Replace("·", "");
                if (_txtHeroTitle.text != realmTxt) _txtHeroTitle.text = realmTxt;
            }

            string stageBadge;
            if (_sim.Mode == BattleMode.MainCampaign && (_sim.Phase == BattlePhase.BossIntro || _sim.Phase == BattlePhase.BossFight))
            {
                EnemyCatalog.ResolveStageChapter(_sim.StageIndex, out int bossChIdx, out _, out _, out _);
                EnemyCatalog.GetBossArenaInfo(bossChIdx, out string arenaNm, out _);
                stageBadge = $"[{arenaNm}] 第 {_sim.StageIndex} 关";
            }
            else
            {
                stageBadge = EnemyCatalog.FormatStageBadge(_sim.StageIndex);
            }
            if (_txtStageName.text != stageBadge) _txtStageName.text = stageBadge;

            for (int i = 0; i < _waveDots.Length; i++)
                _waveDots[i].color = i < _sim.WaveInStage ? ArtLib.Hex("FFAA24") : ArtLib.Hex("594E43");
            bool canBossNow = _session != null ? _session.CanChallengeCurrentStageBoss(out _) : _sim.BossReady;
            _waveBossRing.color = canBossNow ? ArtLib.Hex("FF3B30") : ArtLib.Hex("965848");
            int pct = Mathf.Min(100, Mathf.RoundToInt((float)_sim.WaveInStage / BattleSim.WavesPerStage * 100f));
            if (_bossPctBg != null)
            {
                _bossPctBg.sprite = UiTokens.UiSprite(canBossNow ? "ui_btn_crimson" : "ui_bar_frame");
                _bossPctBg.color = canBossNow ? Color.white : new Color(0.18f, 0.12f, 0.09f, 0.94f);
            }
            if (_txtBossPct != null)
            {
                _txtBossPct.text = canBossNow ? "挑战妖王" : (_sim.BossReady ? "待完主线" : $"{pct}%");
                _txtBossPct.color = canBossNow ? ArtLib.Hex("FFE97A") : ArtLib.Hex("FFE69C");
            }

            if (_txtPauseBtn != null && _imgPauseBg != null)
            {
                bool paused = _sim.IsPaused;
                _txtPauseBtn.text = paused ? "继 续" : "暂 停";
                _imgPauseBg.sprite = UiTokens.UiSprite(paused ? "ui_btn_gold" : "ui_btn_stone");
                _txtPauseBtn.color = paused ? UiTokens.TextDark : Color.white;
                var pOut = _txtPauseBtn.GetComponent<Outline>();
                if (pOut != null) pOut.enabled = !paused;
            }

            bool has2xPriv = _session == null || _session.HasSpeed2xPrivilege;
            bool is2x = has2xPriv && _sim.SpeedScale > 1.5f;
            float maxSpd = _session != null ? _session.MaxUnlockedBattleSpeed : 2.0f;
            string fastLbl = maxSpd >= 2.3f ? "×2.5 速" : "×2 速";
            _txtSpeedBtn.text = is2x ? fastLbl : (has2xPriv ? "×1 速" : $"▶ {fastLbl}");
            _imgSpeedBg.sprite = UiTokens.UiSprite(is2x ? "ui_btn_gold" : "ui_btn_jade");
            _txtSpeedBtn.color = is2x ? UiTokens.TextDark : Color.white;
            var spdOut = _txtSpeedBtn.GetComponent<Outline>();
            if (spdOut != null) spdOut.enabled = !is2x;

            if (_txtPresetBtn != null && _session != null)
            {
                int si = Mathf.Clamp(_session.Profile.ActiveSpecIndex, 0, 2);
                _txtPresetBtn.text = $"{SkillAndTalentConfig.SpecNames[si]}流派";
                if (_imgPresetBg != null)
                {
                    _imgPresetBg.sprite = UiTokens.UiSprite(si == 0 ? "ui_btn_crimson" : (si == 1 ? "ui_btn_jade" : "ui_btn_gold"));
                    _imgPresetBg.color = Color.white;
                }
                _txtPresetBtn.color = si == 2 ? UiTokens.TextDark : ArtLib.Hex("FFF6DC");
                var preOut = _txtPresetBtn.GetComponent<Outline>();
                if (preOut != null) preOut.enabled = si != 2;
            }

            // 刷新 12 格宣纸装备面板（仅在装备图/等级/强化/品阶真实变化时更新，杜绝每帧 12 次 ArtLib.Load 与字符串 GC 触发整屏 Canvas 重建！）
            for (int i = 0; i < 12; i++)
            {
                if (i == (int)EquipSlot.Wing && _session != null)
                {
                    int actWing = _session.GetActiveWingId();
                    bool hasAnyWing = _session.GetOwnedWingCount() > 0;
                    int dispWing = actWing >= 0 ? actWing : (hasAnyWing ? 0 : -1);
                    int enh = _session.Profile.SlotEnhanceLevels[i];
                    if (dispWing >= 0)
                    {
                        var wDef = WingAndCosmeticConfig.GetWing(dispWing);
                        int wStar = Math.Max(1, _session.GetWingStar(dispWing));
                        int rIdx = Mathf.Clamp((int)wDef.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                        _cachedSlotRars[i] = rIdx;
                        _cachedSlotArtKeys[i] = wDef.ArtKey;
                        _slotEmptyBgs[i].enabled = false;
                        _slotSils[i].enabled = false;
                        _slotEquipBgs[i].enabled = true;
                        _slotEquipBgs[i].raycastTarget = true;
                        var wingTierSp = UiTokens.UiSprite($"ui_slot_tier_{rIdx}", null);
                        if (wingTierSp != null)
                        {
                            _slotEquipBgs[i].sprite = wingTierSp;
                            _slotEquipBgs[i].type = Image.Type.Sliced;
                            _slotEquipBgs[i].color = Color.white;
                            _slotFrames[i].enabled = false;
                        }
                        else
                        {
                            _slotEquipBgs[i].color = UiTokens.RaritySlotColors[rIdx];
                            _slotFrames[i].enabled = true;
                        }
                        var sp = ArtLib.Load(wDef.ArtKey);
                        _slotIcons[i].sprite = sp;
                        _slotIcons[i].color = Color.white;
                        _slotIcons[i].enabled = sp != null;
                        _slotLvs[i].text = $"{wStar}★灵翼";
                        _slotLvs[i].color = ArtLib.Hex("FFE97D");
                        _slotEnhs[i].text = enh > 0 ? $"+{enh}" : "";
                    }
                    else
                    {
                        bool canClaim = _session.CanClaimStarterWingByDay3();
                        _cachedSlotRars[i] = -2;
                        _cachedSlotArtKeys[i] = "Equip/wing_t1";
                        _slotEmptyBgs[i].enabled = false;
                        _slotSils[i].enabled = false;
                        _slotEquipBgs[i].enabled = true;
                        _slotEquipBgs[i].raycastTarget = true;
                        var lockedWingSp = UiTokens.UiSprite(canClaim ? "ui_slot_tier_4" : "ui_slot_tier_2", null);
                        if (lockedWingSp != null)
                        {
                            _slotEquipBgs[i].sprite = lockedWingSp;
                            _slotEquipBgs[i].type = Image.Type.Sliced;
                            _slotEquipBgs[i].color = Color.white;
                            _slotFrames[i].enabled = false;
                        }
                        else
                        {
                            _slotEquipBgs[i].color = canClaim ? ArtLib.Hex("C88A22") : new Color(0.24f, 0.28f, 0.34f, 0.94f);
                            _slotFrames[i].enabled = true;
                        }
                        var sp = ArtLib.Load("Equip/wing_t1");
                        _slotIcons[i].sprite = sp;
                        _slotIcons[i].color = canClaim ? Color.white : new Color(0.84f, 0.90f, 0.94f, 0.78f);
                        _slotIcons[i].enabled = sp != null;
                        _slotLvs[i].text = canClaim ? "可领灵翼" : "3观领翼";
                        _slotLvs[i].color = canClaim ? ArtLib.Hex("FFE97D") : ArtLib.Hex("B8F5FF");
                        _slotEnhs[i].text = enh > 0 ? $"+{enh}" : "";
                    }
                    continue;
                }

                var eq = _sim.Equipped[i];
                if (eq == null)
                {
                    if (force || _cachedSlotRars[i] != -1)
                    {
                        _cachedSlotRars[i] = -1;
                        _cachedSlotArtKeys[i] = null;
                        _cachedSlotLvs[i] = -1;
                        _cachedSlotEnhs[i] = -1;
                        _slotEmptyBgs[i].enabled = true;
                        _slotSils[i].enabled = true;
                        _slotEquipBgs[i].enabled = false;
                        _slotFrames[i].enabled = false;
                        _slotIcons[i].enabled = false;
                        _slotLvs[i].text = "";
                        _slotEnhs[i].text = "";
                    }
                }
                else
                {
                    int rIdx = Mathf.Clamp((int)eq.Rarity, 0, UiTokens.RaritySlotColors.Length - 1);
                    int enh = _session != null ? _session.Profile.SlotEnhanceLevels[i] : 0;
                    if (force || _cachedSlotRars[i] != rIdx)
                    {
                        _cachedSlotRars[i] = rIdx;
                        _slotEmptyBgs[i].enabled = false;
                        _slotSils[i].enabled = false;
                        _slotEquipBgs[i].enabled = true;
                        _slotEquipBgs[i].raycastTarget = true;
                        var tierSp = UiTokens.UiSprite($"ui_slot_tier_{rIdx}", null);
                        if (tierSp != null)
                        {
                            _slotEquipBgs[i].sprite = tierSp;
                            _slotEquipBgs[i].type = Image.Type.Sliced;
                            _slotEquipBgs[i].color = Color.white;
                            _slotFrames[i].enabled = false;
                        }
                        else
                        {
                            _slotEquipBgs[i].color = UiTokens.RaritySlotColors[rIdx];
                            _slotFrames[i].enabled = true;
                        }
                    }
                    if (force || !string.Equals(_cachedSlotArtKeys[i], eq.ArtKey, StringComparison.Ordinal))
                    {
                        _cachedSlotArtKeys[i] = eq.ArtKey;
                        var sp = ArtLib.Load(eq.ArtKey);
                        _slotIcons[i].sprite = sp;
                        _slotIcons[i].enabled = sp != null;
                    }
                    if (force || _cachedSlotLvs[i] != eq.Level)
                    {
                        _cachedSlotLvs[i] = eq.Level;
                        _slotLvs[i].text = $"{eq.Level}级";
                    }
                    if (force || _cachedSlotEnhs[i] != enh)
                    {
                        _cachedSlotEnhs[i] = enh;
                        _slotEnhs[i].text = enh > 0 ? $"+{enh}" : "";
                    }
                }
            }

            // 中央【魂晶】放技能大球铭牌（1:1 复刻《无尽宝藏》：主线显余量/高倍，0晶亮「0·领+100」+红点，首领/秘境显「技能免费」）
            int soul = _session != null ? _session.GetCurrency(CurrencyType.SoulStone) : 0;
            int activeMult = _session != null ? _session.GetActiveSoulCatalystMultiplier() : 1;
            bool mainCostActive = _sim.IsMainMobSkillCostActive;
            bool needRefill = mainCostActive && soul <= 0;
            if (_txtSoulCount != null)
            {
                if (!mainCostActive)
                {
                    _txtSoulCount.text = "技能免费";
                    _txtSoulCount.color = ArtLib.Hex("7CFFB2");
                }
                else if (needRefill)
                {
                    _txtSoulCount.text = "0·领+100";
                    _txtSoulCount.color = ArtLib.Hex("FFBF7A");
                }
                else
                {
                    string sFmt = FormatHudNum(soul);
                    _txtSoulCount.text = activeMult <= 1
                        ? sFmt
                        : (sFmt.Length >= 4 ? $"{sFmt} ×{activeMult}" : $"{sFmt} · ×{activeMult}");
                    _txtSoulCount.color = ArtLib.Hex("FFE99A");
                }
            }
            if (_soulPillBg != null)
                _soulPillBg.color = needRefill
                    ? new Color(0.45f, 0.17f, 0.12f, 0.96f)
                    : (mainCostActive ? new Color(0.28f, 0.20f, 0.13f, 0.96f) : new Color(0.12f, 0.30f, 0.22f, 0.94f));
            if (_soulCountOutline != null)
                _soulCountOutline.enabled = true;
            if (_txtTreeLvBadge != null) _txtTreeLvBadge.text = $"树 Lv.{_sim.ForgeLevel}";

            if (_session != null)
            {
                var q = _session.CurrentQuest;
                if (q != null)
                {
                    int prog = _session.GetCurrentQuestProgress();
                    bool ready = _session.CanClaimCurrentQuest();
                    _txtQuestTitle.text = q.Title;
                    if (ready)
                    {
                        _txtQuestProg.text = "★ 可领奖 · 点击领取";
                        _txtQuestProg.color = ArtLib.Hex("12682F");
                    }
                    else
                    {
                        string suffix = "";
                        if (q.GoalType == QuestGoalType.ClearStage && _session.CanChallengeCurrentStageBoss(out _))
                            suffix = " · 挑妖王";
                        else if (GameSession.GetQuestTargetRoute(q, out int reqF, out _, out _)
                            && (reqF < 0 || _session.IsFeatureUnlocked((FeatureId)reqF)))
                            suffix = " · 前往";
                        _txtQuestProg.text = $"({prog}/{q.TargetValue}){suffix}";
                        _txtQuestProg.color = ArtLib.Hex("A82B24");
                    }
                    _questRewardIcon.sprite = UiTokens.UiSprite(UiTokens.CurrencyIconKey(q.RewardCurrency));
                    _txtQuestRewardAmt.text = UiTokens.FormatCompactNum(q.RewardAmount);
                    _questBarBg.sprite = UiTokens.UiSprite(ready ? "ui_quest_ribbon_ready" : "ui_quest_ribbon");
                    if (_questFocusRim != null)
                        _questFocusRim.color = ready ? ArtLib.Hex("FFD84A") : new Color(0.58f, 0.44f, 0.24f, 0.72f);
                    if (_questRedDot != null) _questRedDot.gameObject.SetActive(ready);
                }
                else
                {
                    _txtQuestTitle.text = "主线圆满 · 冲击高阶";
                    _txtQuestProg.text = "已全部完成";
                    _txtQuestProg.color = ArtLib.Hex("5B4B39");
                    _txtQuestRewardAmt.text = "✓";
                    _questBarBg.sprite = UiTokens.UiSprite("ui_quest_ribbon");
                    if (_questFocusRim != null) _questFocusRim.color = new Color(0.58f, 0.44f, 0.24f, 0.72f);
                    if (_questRedDot != null) _questRedDot.gameObject.SetActive(false);
                }

                if (_txtRealmBadge != null)
                {
                    string rn = _session.CurrentRealm.Name;
                    int dot = rn.IndexOf('·');
                    _txtRealmBadge.text = dot > 0 ? rn.Substring(0, dot) : rn;
                }

                var rd = _session.RedDots;
                bool uRealm = _session.IsFeatureUnlocked(FeatureId.Realm);
                bool uTree = _session.IsFeatureUnlocked(FeatureId.Furnace);
                Color lockTint = new Color(0.62f, 0.58f, 0.52f, 0.86f);

                if (_realmCrest != null) _realmCrest.color = uRealm ? Color.white : lockTint;
                if (_treeCrest != null) _treeCrest.color = uTree ? Color.white : lockTint;
                if (_autoWheelIcon != null) _autoWheelIcon.color = Color.white;
                if (_realmLock != null) _realmLock.SetActive(!uRealm);
                if (_treeLock != null) _treeLock.SetActive(!uTree);
                if (_autoLock != null) _autoLock.SetActive(false);

                bool uMartial = _session.IsFeatureUnlocked(FeatureId.MartialHall);
                if (_slotForgeLock != null) _slotForgeLock.SetActive(!uMartial);
                if (_slotForgeBtnDot != null)
                {
                    bool[] mTabs = _session.GetMartialTabRedDots();
                    _slotForgeBtnDot.gameObject.SetActive(uMartial && mTabs[4]);
                }
                if (_txtSlotForgeResonance != null)
                {
                    if (!uMartial)
                    {
                        string lockSub = FeatureRegistry.GetShortLockTag(FeatureId.MartialHall) + "解锁";
                        if (_txtSlotForgeResonance.text != lockSub) _txtSlotForgeResonance.text = lockSub;
                        _txtSlotForgeResonance.color = ArtLib.Hex("FFBF7A");
                    }
                    else
                    {
                        int minEnh = int.MaxValue;
                        for (int k = 0; k < 12; k++)
                            if (_session.Profile.SlotEnhanceLevels[k] < minEnh) minEnh = _session.Profile.SlotEnhanceLevels[k];
                        int resTier = (minEnh / 5) * 5;
                        string forgeSub = resTier > 0 ? $"共鸣+{resTier}" : "12槽继承";
                        if (_txtSlotForgeResonance.text != forgeSub) _txtSlotForgeResonance.text = forgeSub;
                        _txtSlotForgeResonance.color = ArtLib.Hex("FFE678");
                    }
                }

                // 右侧 2 枚纹章采用单焦点红点克制（优先级：世界之树 > 境界渡劫），杜绝红点噪声！
                bool treeReady = uTree && rd.WorldTree;
                bool realmReady = uRealm && rd.Realm;
                if (_treeBadgeDot != null) _treeBadgeDot.gameObject.SetActive(treeReady);
                if (_realmBadgeDot != null) _realmBadgeDot.gameObject.SetActive(!treeReady && realmReady);

                if (_soulNavDot != null) _soulNavDot.gameObject.SetActive(needRefill);
                if (_autoWheelDot != null) _autoWheelDot.gameObject.SetActive(rd.AutoBattle);

                DrawerKind[] navKinds = { DrawerKind.Sect, DrawerKind.Spirit, DrawerKind.Martial, DrawerKind.Dungeon, DrawerKind.Arena, DrawerKind.Shop };
                FeatureId[] navFeats = { FeatureId.SectHall, FeatureId.SpiritCabinet, FeatureId.MartialHall, FeatureId.Dungeon, FeatureId.Arena, FeatureId.Shop };
                bool[] navFlags = { rd.SectHall, rd.SpiritCabinet, rd.MartialHall, rd.Dungeon, rd.Arena, rd.Shop };
                bool anyDrawerOpen = _router != null && _router.CurrentDrawer != DrawerKind.None;

                // 底部 6 导航采用 Top-2 焦点红点配额（优先突出战力提升核心：武学 > 剑灵 > 秘境 > 坊市 > 宗门 > 演武），彻底消灭满屏红点噪声！
                int[] priorityOrder = { 2, 1, 3, 5, 0, 4 };
                bool[] showDot = new bool[6];
                int dotBudget = anyDrawerOpen ? 0 : 2;
                for (int p = 0; p < priorityOrder.Length && dotBudget > 0; p++)
                {
                    int idx = priorityOrder[p];
                    if (_session.IsFeatureUnlocked(navFeats[idx]) && navFlags[idx])
                    {
                        showDot[idx] = true;
                        dotBudget--;
                    }
                }

                for (int i = 0; i < 6; i++)
                {
                    bool unlocked = _session.IsFeatureUnlocked(navFeats[i]);
                    if (_navLocks[i] != null) _navLocks[i].SetActive(!unlocked);
                    if (_navIcons[i] != null) _navIcons[i].color = unlocked ? Color.white : lockTint;
                    if (_navTileBgs[i] != null)
                        _navTileBgs[i].color = unlocked ? new Color(0.30f, 0.22f, 0.15f, 0.84f) : new Color(0.18f, 0.14f, 0.10f, 0.56f);
                    if (_navDots[i] != null) _navDots[i].gameObject.SetActive(showDot[i]);
                }
            }

            RefreshGmQuickButton();
            if (force) RefreshLootModal();
        }

        static string FormatHudNum(int n) => UiTokens.FormatCompactNum(n);
        static string FormatHudNum(long n) => UiTokens.FormatCompactNum(n);

        static string CurrencyShortName(CurrencyType c)
        {
            switch (c)
            {
                case CurrencyType.Gold: return "铜钱";
                case CurrencyType.ArcaneDust: return "红晶";
                case CurrencyType.SoulStone: return "魂晶";
                case CurrencyType.Jade: return "灵玉";
                case CurrencyType.TalentScroll: return "心法残卷";
                case CurrencyType.EnhanceStone: return "强化精铁";
                case CurrencyType.SpeedupTicket: return "加速符";
                default: return "秘境令";
            }
        }

        static string FormatAffixLine(EquipItem it)
        {
            if (it == null) return "";
            string s = "";
            if (it.CritRate > 0.001f) s += $"暴击+{(it.CritRate * 100f):0.#}%  ";
            if (it.Lifesteal > 0.001f) s += $"吸血+{(it.Lifesteal * 100f):0.#}%  ";
            if (it.AttackSpeed > 0.001f) s += $"攻速+{(it.AttackSpeed * 100f):0.#}%  ";
            if (it.Affixes != null && it.Affixes.Count > 0)
            {
                for (int i = 0; i < it.Affixes.Count && i < 2; i++)
                {
                    var af = it.Affixes[i];
                    string an = af.Type switch
                    {
                        AffixType.CritRate => "暴击",
                        AffixType.CritDamage => "暴伤",
                        AffixType.Lifesteal => "吸血",
                        AffixType.AttackSpeed => "攻速",
                        AffixType.SkillDamage => "技伤",
                        _ => "妖王伤"
                    };
                    int grade = WingAndCosmeticConfig.EvaluateAffixGrade(it.Rarity, af);
                    string gLbl = grade >= 2 ? $"[{WingAndCosmeticConfig.GetAffixGradeLabel(grade)}]" : "";
                    s += $"{an}+{(af.Value * 100f):0.#}%{gLbl} ";
                }
            }
            if (it.AncientPerkId > 0)
            {
                var pk = WingAndCosmeticConfig.GetAncientPerk(it.AncientPerkId);
                if (!string.IsNullOrEmpty(pk.Name))
                    s += $"\n<color=#B85A00>★太古【{pk.Name}】{pk.ShortDesc}</color>";
            }
            else if (it.SetId != EquipSetId.None)
            {
                string setName = it.SetId == EquipSetId.CanglanWind ? "沧澜风套" : (it.SetId == EquipSetId.ChiyanBurst ? "赤焰爆套" : "玄甲反套");
                s += $"\n套装：[{setName}]";
            }
            return s.Trim();
        }

    }
}
