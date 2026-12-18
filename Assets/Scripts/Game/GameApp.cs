using System;
using System.Collections;
using System.IO;
using Gp.PublishSdk;
using ShadowForge.Platform;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShadowForge
{
    /// <summary>
    /// ShadowForge 核心启动入口：
    /// - 正常游玩时自动从 SaveManager 读档构造 GameSession（局内 + 局外全链路统一聚合根），支持离线聚灵阵结算与自动原子存盘；
    /// - 命令行传入 `-shots / -hero-reel / -motion-study / -skill-study` 时以纯净沙盒态运行自动化验收剧本，不污染玩家存档。
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public static GameApp I { get; private set; }

        Camera _cam;
        GameSession _session;
        BattleSim _sim;
        BattleStageView _stage;
        BattleHudView _hud;
        ShadowForge.UI.LoadingOverlayView _loading;
        string _shotsDir;
        bool _studioAuditMode;
        bool _heroReel;
        bool _motionStudy;
        bool _skillStudy;
        bool _enemyStudy;
        float _autoSaveTimer;
        float _lastArenaFetchTime = -999f;
        bool _fetchingArenaRivals;
        readonly float[] _lastLeaderboardFetchTime = { -999f, -999f, -999f };
        readonly bool[] _fetchingLeaderboard = { false, false, false };
        BattlePhase _lastTrackedPhase = BattlePhase.Running;
        int _lastTrackedSpec = -1;
        int _lastTrackedCrafts = 0;
        bool _reportedFirstEquip;

        /// <summary>异步拉取云端真实玩家镜像（30 秒内节流复用，零阻塞打开演武场）。</summary>
        public void RefreshCloudArenaRivalsAsync(Action onUpdated = null, bool force = false)
        {
            if (_session == null || _studioAuditMode || _fetchingArenaRivals) return;
            if (!force && Time.unscaledTime - _lastArenaFetchTime < 30f && _session.HasCloudArenaRivals) return;
            _fetchingArenaRivals = true;
            _lastArenaFetchTime = Time.unscaledTime;
            StartCoroutine(CoFetchArenaRivals(onUpdated));
        }

        IEnumerator CoFetchArenaRivals(Action onUpdated)
        {
            int pwr = Math.Max(1200, _sim != null ? _sim.Stats.TotalPower : _session.Profile.HighestPower);
            int rank = Math.Max(1, _session.Profile.ArenaRank);
            int score = Math.Max(1000, _session.Profile.ArenaScore);
            yield return CloudBackend.FetchArenaRivals(pwr, rank, score, (data, err) =>
            {
                _fetchingArenaRivals = false;
                if (data == null || data.rivals == null || _session == null) return;
                var list = new System.Collections.Generic.List<GameSession.ArenaRivalDef>(data.rivals.Length);
                for (int i = 0; i < data.rivals.Length; i++)
                {
                    var d = data.rivals[i];
                    if (d == null || d.power <= 0 || string.IsNullOrEmpty(d.name)) continue;
                    int rLv = Math.Clamp(d.realmLevel, 0, MetaConfig.Realms.Length - 1);
                    int spec = Math.Clamp(d.specIndex, 0, SkillAndTalentConfig.SpecNames.Length - 1);
                    string realmName = MetaConfig.Realms[rLv].Name;
                    string specName = SkillAndTalentConfig.SpecNames[spec];
                    list.Add(new GameSession.ArenaRivalDef
                    {
                        MirrorId = d.mirrorId ?? "",
                        Name = d.name,
                        Title = $"{realmName} · {specName}",
                        Power = d.power,
                        Rank = Math.Max(1, d.rank),
                        SpecIndex = spec,
                        IsRealPlayer = true,
                    });
                }
                _session.SetCloudArenaRivals(list);
                onUpdated?.Invoke();
            });
        }

        /// <summary>异步拉取云端全服 Top-30 天榜（0=战力天榜 / 1=推关天榜 / 2=镇魔杯榜，30 秒内按榜节流复用）。</summary>
        public void RefreshCloudLeaderboardAsync(int boardIdx, Action onUpdated = null, bool force = false)
        {
            int idx = Math.Clamp(boardIdx, 0, 2);
            if (_session == null || _studioAuditMode || _fetchingLeaderboard[idx]) return;
            if (!force && Time.unscaledTime - _lastLeaderboardFetchTime[idx] < 30f && _session.GetCloudLeaderboardRealCount(idx) > 0) return;
            _fetchingLeaderboard[idx] = true;
            _lastLeaderboardFetchTime[idx] = Time.unscaledTime;
            StartCoroutine(CoFetchLeaderboard(idx, onUpdated));
        }

        IEnumerator CoFetchLeaderboard(int boardIdx, Action onUpdated)
        {
            string boardKey = boardIdx == 1 ? "stage" : (boardIdx == 2 ? "demon" : "power");
            yield return CloudBackend.FetchLeaderboard(boardKey, (data, err) =>
            {
                _fetchingLeaderboard[boardIdx] = false;
                if (data == null || data.entries == null || _session == null) return;
                var list = new System.Collections.Generic.List<LeaderboardEntry>(data.entries.Length);
                for (int i = 0; i < data.entries.Length; i++)
                {
                    var d = data.entries[i];
                    if (d == null || string.IsNullOrEmpty(d.name)) continue;
                    int rLv = Math.Clamp(d.realmLevel, 0, MetaConfig.Realms.Length - 1);
                    int spec = Math.Clamp(d.specIndex, 0, SkillAndTalentConfig.SpecNames.Length - 1);
                    list.Add(new LeaderboardEntry
                    {
                        Rank = Math.Max(1, d.rank),
                        Name = d.name,
                        Title = $"{MetaConfig.Realms[rLv].Name} · {SkillAndTalentConfig.SpecNames[spec]}",
                        Power = Math.Max(0, d.power),
                        Stage = Math.Max(1, d.stage),
                        DemonDamage = Math.Max(0, d.demonDamage),
                        IsRealPlayer = d.isRealPlayer,
                        IsSelf = d.isSelf,
                    });
                }
                _session.SetCloudLeaderboard(boardIdx, list, data.myRank, data.isWeekendCup);
                onUpdated?.Invoke();
            });
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("GameApp");
            DontDestroyOnLoad(go);
            I = go.AddComponent<GameApp>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            Input.multiTouchEnabled = false;
            ParseArgs();

            bool isAutomatedCapture = !string.IsNullOrEmpty(_shotsDir) || _studioAuditMode;
            SaveManager.Volatile = isAutomatedCapture;
            SaveManager.Enabled = !isAutomatedCapture;

            // 统一走手机竖屏标准（9:16 居中 Pillarbox + 全面屏安全区自适应，水平世界半宽 4.16 对应 9:16 orthoSize=7.4）
            // 相机背景清屏色改为东方水墨宣纸淡雾灰 E8E7DE，与水墨远山天空无缝融为一体
            _cam = PortraitViewport.Init(transform, 4.16f, 1.35f, ArtLib.Hex("E8E7DE"));
            ProceduralSfx.Init(gameObject);

            var loaded = isAutomatedCapture ? null : SaveManager.Load();
            _session = new GameSession(loaded, new SystemSimClock(), 202612);
            if (!isAutomatedCapture)
                _session.NotifyWeChatLaunchScene(CloudBackend.GetWeChatLaunchScene());
            _session.Events.MetaEventEmitted += HandleSessionMetaEventForTelemetry;
            _sim = _session.Battle;
            if (!isAutomatedCapture)
                SaveManager.LiveSnapshotProvider = () => _session != null ? _session.ExportSave() : null;
            ProceduralSfx.I?.SyncInitialProfileMute(_session.Profile.AudioMuted);

            var stageGo = new GameObject("BattleStage");
            stageGo.transform.SetParent(transform, false);
            _stage = stageGo.AddComponent<BattleStageView>();
            _stage.Init(_session, _cam, PortraitViewport.FloatLayer);

            var hudGo = new GameObject("BattleHud");
            hudGo.transform.SetParent(transform, false);
            _hud = hudGo.AddComponent<BattleHudView>();
            _hud.Init(_session, _stage, PortraitViewport.PhoneRoot);
            _stage.BindHudCallbacks(_hud.GetSlotScreenPos, _hud.TriggerSlotPulse);
            RewardGate.OnAdNotice -= HandleRewardAdNotice;
            RewardGate.OnAdNotice += HandleRewardAdNotice;

            if (!isAutomatedCapture)
                CloudBackend.Init();

            var loadingGo = new GameObject("LoadingOverlayHost");
            loadingGo.transform.SetParent(transform, false);
            _loading = loadingGo.AddComponent<ShadowForge.UI.LoadingOverlayView>();
            _loading.Init(PortraitViewport.PhoneRoot);

            if (_studioAuditMode)
            {
                _loading.HideImmediate();
            }
            else if (isAutomatedCapture)
            {
                if (_enemyStudy || _skillStudy || _motionStudy || _heroReel)
                    _loading.HideImmediate();
                StartCoroutine(_enemyStudy ? RunEnemyStudy() : _skillStudy ? RunSkillStudy() : _motionStudy ? RunMotionStudy() : _heroReel ? RunHeroReel() : RunAutoShots());
            }
            else
            {
                // 1. 先立即应用本地缓存/默认活服配置，再异步拉取云端热更配置（0 阻塞进游戏）
                Analytics.BootMilestone("first_frame");
                _session.ApplyLiveOpsConfig(LiveOpsClient.Current, LiveOpsClient.ServerNowUtcSec, LiveOpsClient.ClientVersion);
                LiveOpsClient.Updated += OnLiveOpsUpdated;
                LiveOpsClient.FetchAsync(this);

                GameManage.ReleaseControlChanged += OnReleaseControlChanged;
                CloudSync.Imported += OnCloudSaveImported;
                CloudSync.WipedRemotely += OnCloudWipedRemotely;
                CloudSync.Startup(() =>
                {
                    if (_sim != null)
                        Analytics.LevelStart(_sim.StageIndex, $"第{_sim.StageIndex}关", "main");
                });
                StartCoroutine(InitWechatBootNextFrame());
            }
        }

        IEnumerator InitWechatBootNextFrame()
        {
            yield return null;
            CloudBackend.InitShareMenu();
            // 等待自有 Loading 界面完整退场后再执行微信隐私授权检查，杜绝加载期被弹窗抢镜
            while (_loading != null && !_loading.IsDone)
                yield return null;
            yield return null;
            WxPrivacyGate.EnsurePrivacy(this, true);
        }

        void OnLiveOpsUpdated(LiveOpsConfigPayload cfg)
        {
            if (_session == null) return;
            _session.ApplyLiveOpsConfig(cfg, LiveOpsClient.ServerNowUtcSec, LiveOpsClient.ClientVersion);
            _hud?.RefreshAll(true);
        }

        void OnCloudSaveImported()
        {
            if (_session == null || SaveManager.Volatile || CloudSync.IsWiping) return;
            var merged = SaveManager.Load();
            if (merged == null) return;

            bool stillBootLoading = _loading != null && !_loading.IsDone;
            if (stillBootLoading)
            {
                // 启动封面尚未揭开：可安全做全量读档同步
                _session.ReloadFromSave(merged);
                ProceduralSfx.I?.SyncInitialProfileMute(_session.Profile.AudioMuted);
                _stage?.ResetVisualsAfterReload();
                _hud?.RefreshAll(true);
            }
            else
            {
                // 玩家已处于实时战斗/挑战首领/对比装备：只做温和局外合并，绝不清空首领、小怪或已弹出装备对比卡！
                _session.SoftMergeFromCloud(merged);
                ProceduralSfx.I?.SyncInitialProfileMute(_session.Profile.AudioMuted);
                _hud?.RefreshAll(false);
            }
            _autoSaveTimer = 0f;
            Debug.Log($"[GameApp] Cloud save synced (boot={stillBootLoading}): Stage={_session.Battle.StageIndex} Power={_session.Battle.Stats.TotalPower}");
        }

        void OnCloudWipedRemotely()
        {
            if (_session == null || SaveManager.Volatile) return;
            var remoteFresh = SaveManager.Load() ?? SaveData.CreateFresh(_session.Clock.UtcNowSeconds, _session.Clock.LocalDayKeyUtc8);
            _session.ReloadFromSave(remoteFresh);
            _session.SaveDirty = false;
            SaveManager.Save(_session.ExportSave(), touchCloud: false);
            _stage?.ResetVisualsAfterReload();
            _hud?.RefreshAll(true);
            _autoSaveTimer = 0f;
            Debug.Log("[GameApp] Synchronized remote GM wipe: reset session to fresh Stage 1");
        }

        public void NotifyLocalWipeReset()
        {
            _autoSaveTimer = 0f;
            _reportedFirstEquip = false;
            _lastTrackedCrafts = 0;
            _stage?.ResetVisualsAfterReload();
            _hud?.RefreshAll(true);
        }

        /// <summary>关键状态变更（如启动世界之树升阶倒计时/加速/渡劫）后立即原子落盘，0ms 消除自动存盘延迟窗口。</summary>
        public void SaveNow()
        {
            if (CloudSync.IsWiping || !SaveManager.Enabled || SaveManager.Volatile || _session == null) return;
            _autoSaveTimer = 0f;
            SaveManager.Save(_session.ExportSave(), touchCloud: true);
        }

        void OnReleaseControlChanged(ReleaseControlInfo info)
        {
            var gate = GameManage.EvaluateVersionGate();
            if (!gate.Allowed && _hud != null)
            {
                _hud.ShowVersionGateNotice(gate);
            }
        }

        void OnDestroy()
        {
            if (_session != null) _session.Events.MetaEventEmitted -= HandleSessionMetaEventForTelemetry;
            SaveManager.LiveSnapshotProvider = null;
            CloudSync.Imported -= OnCloudSaveImported;
            CloudSync.WipedRemotely -= OnCloudWipedRemotely;
            LiveOpsClient.Updated -= OnLiveOpsUpdated;
            GameManage.ReleaseControlChanged -= OnReleaseControlChanged;
        }

        void ParseArgs()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-studio-audit")
                    _studioAuditMode = true;
                if (args[i] == "-shots")
                    _shotsDir = args[i + 1];
                if (args[i] == "-hero-reel" || args[i] == "-motion-study" || args[i] == "-skill-study" || args[i] == "-enemy-study")
                {
                    _heroReel = true;
                    _motionStudy = args[i] == "-motion-study";
                    _skillStudy = args[i] == "-skill-study";
                    _enemyStudy = args[i] == "-enemy-study";
                    _shotsDir = args[i + 1];
                }
            }
        }

#if STUDIO_TEST_HARNESS
        internal GameSession AuditSession => _session;
        internal BattleSim AuditSim => _sim;
        internal BattleHudView AuditHud => _hud;
        internal BattleStageView AuditStage => _stage;
        internal ShadowForge.UI.LoadingOverlayView AuditLoading => _loading;
        internal Camera AuditCam => _cam;
#endif

        void Update()
        {
            if (PortraitViewport.ApplyFit())
                _stage?.SyncCameraBase(PortraitViewport.CamBasePos);
            if (_stage == null || _hud == null || _heroReel) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool loadingActive = _loading != null && !_loading.IsDone;
            if (loadingActive)
            {
                ProceduralSfx.I?.SetBootHold(true);
                _loading.Tick(dt);
                return;
            }
            ProceduralSfx.I?.SetBootHold(false);
            _stage.Tick(dt, _hud.IsFullDrawerOpen);
            _hud.TickHud(dt);
            ReportTelemetryFromFrame();

            if (!CloudSync.IsWiping && SaveManager.Enabled && _session != null)
            {
                _autoSaveTimer += dt;
                if ((_session.SaveDirty && _autoSaveTimer >= 3f) || _autoSaveTimer >= 20f)
                {
                    _autoSaveTimer = 0f;
                    SaveManager.Save(_session.ExportSave());
                }
            }
        }

        void ReportTelemetryFromFrame()
        {
            if (SaveManager.Volatile || _session == null || _sim == null) return;

            // 1. 战败/Boss 超时流失点归因（五维漏斗核心：定位具体卡死关卡）
            if (_sim.Phase == BattlePhase.Defeated && _lastTrackedPhase != BattlePhase.Defeated)
            {
                Analytics.LevelFail(_lastTrackedPhase == BattlePhase.BossFight ? "boss_defeated" : "mob_defeated", _sim.WaveInStage, _sim.TotalKills);
            }
            else if (_lastTrackedPhase == BattlePhase.BossFight && _sim.Phase == BattlePhase.Running && _sim.BossTimerLeft <= 0.1f)
            {
                Analytics.LevelFail("boss_timeout", _sim.WaveInStage, _sim.TotalKills);
            }
            _lastTrackedPhase = _sim.Phase;

            // 2. 流派切换策略分布
            int curSpec = _session.Profile.ActiveSpecIndex;
            if (_lastTrackedSpec >= 0 && curSpec != _lastTrackedSpec)
            {
                string specName = SkillAndTalentConfig.SpecNames[Mathf.Clamp(curSpec, 0, 2)];
                Analytics.ProgressionEvent("spec_switched", _sim.StageIndex, _sim.Stats.TotalPower, curSpec, specName);
            }
            _lastTrackedSpec = curSpec;

            // 3. 前 15 秒核心爽点：首次魂晶施法到达率（同时兼容历史 TotalCrafts 存档与新版 total_soul_spent）
            int curSoulUse = Math.Max(_session.Profile.TotalCrafts, _session.Profile.GetExtInt("total_soul_spent", 0));
            if (curSoulUse >= 1 && _lastTrackedCrafts == 0)
                Analytics.GuideStep("first_soul_summon", _sim.StageIndex, _session.Profile.HighestStageCleared);
            _lastTrackedCrafts = curSoulUse;

            for (int i = 0; i < _sim.Events.Count; i++)
            {
                var ev = _sim.Events[i];
                if (ev.Type == BattleEventType.StageAdvanced)
                {
                    Analytics.LevelClear(BattleSim.WavesPerStage, _sim.TotalKills);
                    Analytics.LevelStart(ev.IntParam, $"第{ev.IntParam}关", "main");
                }
                else if (ev.Type == BattleEventType.ForgeUpgraded)
                {
                    Analytics.ProgressionEvent("forge_upgrade", _sim.StageIndex, _sim.Stats.TotalPower, ev.IntParam);
                }
                else if (ev.Type == BattleEventType.EquipChanged && !_reportedFirstEquip)
                {
                    _reportedFirstEquip = true;
                    Analytics.GuideStep("first_equip_changed", _sim.StageIndex, _session.Profile.HighestStageCleared);
                }
            }
        }

        /// <summary>通过 GameSession.Events 事件总线实时解耦订阅局外领域埋点（彻底告别脆弱的帧末轮询与事件漏报）。</summary>
        void HandleRewardAdNotice(string msg)
        {
            if (!string.IsNullOrEmpty(msg))
                _hud?.TriggerForgeFeed(msg);
        }

        void HandleSessionMetaEventForTelemetry(MetaEvent me)
        {
            if (SaveManager.Volatile || _session == null || _sim == null) return;
            if (me.Type == MetaEventType.QuestClaimed)
                Analytics.GuideStep($"quest_{me.IntA}", _sim.StageIndex, _session.Profile.HighestStageCleared);
            else if (me.Type == MetaEventType.RealmPromoted)
                Analytics.ProgressionEvent("realm_promote", _sim.StageIndex, _sim.Stats.TotalPower, me.IntA, me.Text);
            else if (me.Type == MetaEventType.DungeonCleared)
                Analytics.ProgressionEvent("dungeon_clear", _sim.StageIndex, _sim.Stats.TotalPower, me.IntA, me.Text);
            else if (me.Type == MetaEventType.OfflineClaimed)
                Analytics.EconomyEvent("offline_claimed", "gold_dust", me.IntA, _session.GetCurrency(CurrencyType.Gold));
            else if (me.Type == MetaEventType.FeatureUnlocked)
                Analytics.GuideStep($"unlock_{(FeatureId)me.IntA}", _sim.StageIndex, _session.Profile.HighestStageCleared);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused && !CloudSync.IsWiping && SaveManager.Enabled && _session != null)
            {
                SaveManager.Save(_session.ExportSave(), touchCloud: true);
                CloudSync.FlushNow("pause");
                Analytics.OnHide("pause");
            }
        }

        void OnApplicationQuit()
        {
            if (!CloudSync.IsWiping && SaveManager.Enabled && _session != null)
            {
                SaveManager.Save(_session.ExportSave(), touchCloud: true);
                CloudSync.FlushNow("quit");
                Analytics.OnHide("quit");
            }
        }

        void LateUpdate()
        {
            PortraitViewport.ApplyFit();
        }

        // 5 大怪物走路 + 4 拍攻击动作全帧实机检验（不触发主角抢杀，清晰验证迈步/挥武器/拉弓射箭/Boss 重砸！）
        IEnumerator RunEnemyStudy()
        {
            Directory.CreateDirectory(_shotsDir);
            _sim.DebugEquipFullSet(1);
            _sim.AutoSalvageWorse = true;
            foreach (var sk in _sim.Skills) sk.Unlocked = false;

            var types = new[]
            {
                EnemyArchetype.Goblin,
                EnemyArchetype.Wolf,
                EnemyArchetype.Archer,
                EnemyArchetype.Knight,
                EnemyArchetype.BossTreant
            };
            string[] names = { "goblin", "wolf", "archer", "knight", "boss" };

            for (int t = 0; t < types.Length; t++)
            {
                float startX = types[t] == EnemyArchetype.Archer ? BattleSim.HeroX + 4.35f : BattleSim.HeroX + 3.55f;
                var unit = _sim.DebugSpawnEnemyForStudy(types[t], startX);
                // 压低主角伤害避免怪物受击闪白干扰骨骼动作检验
                _sim.Stats.Attack = 1;

                // 连续采集 12 帧（约 1.8 秒完整走路接近 -> 停步起手 -> 挥击/放箭 -> 回位）
                for (int f = 0; f < 12; f++)
                {
                    for (int step = 0; step < 9; step++)
                    {
                        _stage.Tick(1f / 60f);
                        _hud.TickHud(1f / 60f);
                    }
                    yield return Capture($"enemy_{t}_{names[t]}_{f:D2}.png");
                }
            }
            Debug.Log("[GameApp] Enemy study finished: " + _shotsDir);
            Application.Quit(0);
        }

        // 从真实释放事件驱动，不直接摆拍特效。覆盖全部 5 大主动技能（严格执行全技能特效一致性验收！）。
        IEnumerator RunSkillStudy()
        {
            Directory.CreateDirectory(_shotsDir);
            _sim.DebugEquipFullSet(2);
            _sim.AutoSalvageWorse = true;
            foreach (var sk in _sim.Skills) sk.Unlocked = false;
            for (int take = 0; take < _sim.Skills.Count; take++)
            {
                _sim.TriggerBossFight();
                var boss = _sim.Enemies[0];
                boss.X = BattleSim.HeroX + 2.3f;
                boss.MaxHp = boss.Hp = 100000;
                for (int frame = 0; frame < 57; frame++)
                {
                    if (frame == 19)
                    {
                        var sk = _sim.Skills[take];
                        sk.Unlocked = true;
                        if (!_sim.TryCastSkill(sk.Id, true)) throw new InvalidOperationException("Skill study cast failed: " + sk.Id);
                        sk.Unlocked = false;
                    }
                    for (int i = 0; i < 2; i++) { _stage.Tick(1f / 60f); _hud.TickHud(1f / 60f); }
                    if (frame >= 16) yield return Capture($"skill_{take}_{frame:D2}.png");
                    else yield return null;
                }
            }
            Application.Quit(0);
        }

        // 固定时钟的角色排练，不推进敌人、不触发命中闪光。不同版本按同一帧比较。
        IEnumerator RunMotionStudy()
        {
            Directory.CreateDirectory(_shotsDir);
            var hero = _stage.Hero;
            var slots = new[] { EquipSlot.Weapon, EquipSlot.Chest, EquipSlot.Shoulder,
                EquipSlot.Helmet, EquipSlot.Gloves, EquipSlot.Boots };
            int[] tiers = { 2, 2, 1, 1, 0, 2 };
            for (int take = 0; take < 3; take++)
            {
                if (take == 1)
                    for (int i = 0; i < slots.Length; i++)
                        hero.ApplySlot(slots[i], _sim.CreatePresetItem(slots[i], Rarity.Rare, 15, tiers[i]), false);
                if (take == 2)
                {
                    _sim.DebugEquipFullSet(4);
                    hero.SyncAllEquipment(_sim.Equipped);
                }
                for (int frame = 0; frame < 96; frame++)
                {
                    if (frame == 30) hero.PlayAnim(HeroAnimState.Attack1);
                    if (frame == 45) hero.PlayAnim(HeroAnimState.Attack2);
                    if (frame == 60) hero.PlayAnim(HeroAnimState.Attack3);
                    float speed = Mathf.Clamp01((28 - frame) / 5f) * 2.65f;
                    for (int i = 0; i < 2; i++) hero.TickVisual(1f / 60f, speed > 0f, speed);
                    yield return Capture($"study_{take}_{frame:D2}.png");
                }
            }
            Application.Quit(0);
        }

        // 可重复的竖屏动作样片：保留真实战场、装备事件和 UI，采样速度不受磁盘写入影响。
        IEnumerator RunHeroReel()
        {
            Directory.CreateDirectory(_shotsDir);
            _sim.AutoEquipBetter = false;
            _sim.AutoSalvageWorse = true;
            for (int frame = 0; frame < 120; frame++)
            {
                if (frame == 12)
                {
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Helmet, Rarity.Uncommon, 16, 1));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Chest, Rarity.Rare, 13, 2));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Shoulder, Rarity.Uncommon, 15, 1));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Gloves, Rarity.Common, 41, 0));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Boots, Rarity.Rare, 15, 2));
                    _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Weapon, Rarity.Rare, 15, 2));
                }
                for (int tick = 0; tick < 2; tick++)
                {
                    if (_sim.ActiveModalLoot != null) _sim.ConfirmSalvageActive();
                    _stage.Tick(1f / 60f);
                    _hud.TickHud(1f / 60f);
                }
                yield return Capture($"hero_{frame:D3}.png");
            }
            Application.Quit(0);
        }

        IEnumerator RunAutoShots()
        {
            Directory.CreateDirectory(_shotsDir);

            // 00_loading. 业界标准启动 Loading 界面（全屏水墨主视觉 + 刷宝大侠主标题 + CADPA 12+ + 进度条 + 48字健康游戏忠告）
            if (_loading != null)
            {
                _loading.SetProgressForInspect(
                    0.76f,
                    "正在校验本地双槽存档与云端进度...",
                    "小贴士：斩妖爆落神装实时换装，余装化红晶升级世界之树提升爆率");
                while (!UnityEngine.Rendering.SplashScreen.isFinished) yield return null;
                yield return WaitSimSeconds(0.15f);
                yield return Capture("00_loading_screen.png");
                _loading.HideImmediate();
            }

            // 00. 新手开局 t=0s：验证渐进解锁锁态（零满屏红点）+ 非阻塞流光手把手引导指环！
            yield return WaitSimSeconds(0.15f);
            yield return Capture("00_ftue_start.png");

            // 00b. 触发「新功能解锁仪式」横幅（验证世界之树解锁动效与音频闪避）
            _hud.TriggerFeatureUnlockBanner(FeatureId.Furnace);
            yield return WaitSimSeconds(0.18f);
            yield return Capture("00b_ftue_unlock_ceremony.png");

            // 01. 开局纯裸身（只装备 1 把初始重剑！）连拍 3 帧检验轻盈慢步频
            for (int f = 0; f < 3; f++)
            {
                yield return Capture($"01_naked_run_{f:00}.png");
                yield return WaitSimSeconds(0.11f);
            }

            // 02. 单穿护肩（经真实 EquipDirect Pop 后连拍 3 帧跑步，直观验证护肩随手臂晃动 + 绝不挡头 + 紧张战斗疾行姿！）
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Shoulder, Rarity.Uncommon, 4, 1));
            yield return WaitSimSeconds(0.45f);
            for (int f = 0; f < 3; f++)
            {
                yield return Capture($"02_only_shoulder_{f:00}.png");
                yield return WaitSimSeconds(0.085f);
            }

            // 03. 叠穿武服胸甲 + 护臂 + 快靴（经真实 EquipDirect Pop 后逐件检查贴合！）
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Chest, Rarity.Uncommon, 4, 1));
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Gloves, Rarity.Uncommon, 4, 1));
            _sim.EquipDirect(_sim.CreatePresetItem(EquipSlot.Boots, Rarity.Uncommon, 4, 1));
            yield return WaitSimSeconds(0.45f);
            yield return Capture("03_t1_body_mix.png");

            // 04. 穿 T1 游侠全套（解锁全部局外系统以全面验收中后期商业界面！）
            _session.UnlockAllFeaturesForInspect();
            _session.Profile.CurrentQuestIndex = 10;
            _sim.AutoEquipBetter = true;
            _sim.AutoSalvageWorse = true;
            while (_sim.ActiveModalLoot != null) _sim.ConfirmSalvageActive();
            _sim.DebugEquipFullSet(1);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("04_t1_full.png");

            // 05. 穿 T2 银甲白羽冠全套
            _sim.DebugEquipFullSet(2);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("05_t2_full.png");

            // 06. 穿 T3 玄竹黑斗笠全套
            _sim.DebugEquipFullSet(3);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("06_t3_bamboohat.png");

            // 07. 穿 T4 赤焰炎龙全套（含烈焰剑翼！）
            _sim.DebugEquipFullSet(4);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("07_t4_flame.png");

            // 08. 穿 T5 太古紫金全套（含紫金凤翼！）
            _sim.DebugEquipFullSet(5);
            yield return WaitSimSeconds(0.45f);
            yield return Capture("08_t5_ancient.png");

            // 09. Stage 2：左右双卡装备对比弹窗 + 已穿槽位详情弹窗
            _sim.AutoEquipBetter = false;
            _sim.AutoSalvageWorse = false;
            _session.AddCurrency(CurrencyType.SoulStone, 6);
            _session.SummonFromSoulCrystal(out _, out _);
            yield return WaitSimSeconds(0.25f);
            yield return Capture("09_dual_loot_compare.png");
            _sim.AutoEquipBetter = true;
            _sim.AutoSalvageWorse = true;
            while (_sim.ActiveModalLoot != null) _sim.ConfirmSalvageActive();
            _sim.PendingLoot.Clear();

            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.None, 1, true);
            yield return WaitSimSeconds(0.18f);
            yield return Capture("09b_slot_inspect_modal.png");
            _hud.OpenDrawerForInspect(ShadowForge.UI.DrawerKind.None);

            // 10. 武学殿：心法树 + 技能符文详情弹窗 + 符文刻印神台 + 十连爆发结果 + 经脉赐福加点
            _session.AddCurrency(CurrencyType.SummonTicket, 10);
            _session.TrySummonSpirit(true, out _);
            _session.AddCurrency(CurrencyType.Gold, 2000);
            _session.AddCurrency(CurrencyType.ArcaneDust, 800);
            _session.AddCurrency(CurrencyType.TalentScroll, 45);
            _session.OneKeyUpgradeActiveSpec();
            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Martial, 0, false);
            yield return WaitSimSeconds(0.25f);
            yield return Capture("10_martial_talent.png");

            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Martial, 0, true);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("10b_martial_skill_modal.png");

            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Martial, 2, false);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("10c_martial_engraving.png");

            _session.TryEngraveRunes(true, false, out var engDrops);
            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Martial, 3, false);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("10d_martial_blessing.png");

            // 11. 剑灵阁全幅舞台：上阵展示 + 升级培养工作台
            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Spirit, 0, false);
            yield return WaitSimSeconds(0.22f);
            yield return Capture("11_spirit_hall.png");

            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Spirit, 1, false);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("11b_spirit_cultivate.png");

            // 12. 世界之树 7 色彩条爆率升级弹窗（对齐《无尽宝藏》frame_009.jpg）
            _hud.OpenDrawerForInspect(ShadowForge.UI.DrawerKind.WorldTree);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("12_worldtree_modal.png");

            // 13. 自动战斗设置撕边羊皮纸弹窗（含魂晶消耗倍数 1×/2×/3×）
            _session.ApplyAutoSettings(s => s.SoulCrystalMultiplier = 2);
            _hud.OpenDrawerForInspect(ShadowForge.UI.DrawerKind.AutoSettings);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("13_auto_settings.png");

            // 14e. 关卡首领挑战预览弹窗（对齐《无尽宝藏》frame_023.jpg）
            _hud.OpenDrawerForInspect(ShadowForge.UI.DrawerKind.BossPreview);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("14e_boss_preview_modal.png");

            // 14. 妖窟秘境（4张宽幅场景横幅）+ 灵脉洞穴（探矿/打磨/共鸣）
            _session.TryExploreCavern(true, out _, out _);
            _session.TryRefillCavernStamina(true);
            _session.TryRefillCavernStamina(true);
            _session.TryPolishCrystal(0, true, out _, out _);
            _session.TryPolishCrystal(1, true, out _, out _);
            _session.TryPolishCrystal(2, true, out _, out _);
            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Dungeon, 0, false);
            yield return WaitSimSeconds(0.22f);
            yield return Capture("14_dungeon_banners.png");

            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Dungeon, 1, false);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("14b_cavern_explore.png");

            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Dungeon, 2, false);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("14c_cavern_polish.png");

            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Dungeon, 3, false);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("14d_cavern_resonance.png");

            // 15. 宗门仙山场景化地图（5座古木牌匾地标）
            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Sect, 0, false);
            yield return WaitSimSeconds(0.22f);
            yield return Capture("15_sect_courtyard.png");

            // 16. 江湖坊市掌柜 NPC 商店（通关宝箱 + 朱红折扣丝带 + 全 IAA 福利）
            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Shop, 0, false);
            yield return WaitSimSeconds(0.22f);
            yield return Capture("16_shopkeeper_market.png");

            // 19. 妖窟秘境 · 镇魔试炼（原假仙盟已彻底移除，30s 魔尊讨伐已并入妖窟秘境）
            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Dungeon, 0, false);
            yield return WaitSimSeconds(0.22f);
            yield return Capture("19_dungeon_with_demon_trial.png");

            // 19c. 远程活服限时活动微牌与活动豪礼弹窗验收（使用标准活服配置注入）
            var inspectLiveOps = new LiveOpsConfigPayload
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
                        subtitle = "活动期间击杀首领与妖魔产出魂晶 ×2，离线聚灵额外 +25%！",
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
            LiveOpsClient.ApplyOverrideForTest(inspectLiveOps);
            _session.ApplyLiveOpsConfig(inspectLiveOps, LiveOpsClient.ServerNowUtcSec, "1.0.0");
            _hud.OpenDrawerForInspect(ShadowForge.UI.DrawerKind.None);
            _hud.RefreshAll(true);
            yield return WaitSimSeconds(0.18f);
            yield return Capture("19c_liveops_hud_badge.png");
            _hud.OpenLiveOpsModalForInspect();
            yield return WaitSimSeconds(0.18f);
            yield return Capture("19d_liveops_event_modal.png");
            _hud.CloseLiveOpsModalForInspect();

            // 20. 演武场（新增《无尽宝藏》竞技场段位排行与对手挑战！）
            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.Arena, 0, false);
            yield return WaitSimSeconds(0.22f);
            yield return Capture("20_arena_hall.png");

            // 21. 侠客档案 · 设置、云存档、江湖密令与中性账号诊断弹窗（拍摄前先清掉任何挂起掉落对比卡）
            while (_sim.ActiveModalLoot != null) _sim.ConfirmSalvageActive();
            _sim.PendingLoot.Clear();
            _hud.InspectDrawerTab(ShadowForge.UI.DrawerKind.None, 3, true);
            yield return WaitSimSeconds(0.20f);
            yield return Capture("21_settings_account.png");

            // 17. 三大首领机制 × 三大武学流派实机激战验收（炎魔护盾×狂刃 / 玄铁金身×墨风 / 嗜血狂袭×霸体）
            while (_sim.ActiveModalLoot != null) _sim.ConfirmSalvageActive();
            _sim.PendingLoot.Clear();
            _hud.OpenDrawerForInspect(ShadowForge.UI.DrawerKind.None);

            // 17a: 第 1 关 炎魔牛王（炎魔护盾）× 狂刃流派
            _sim.DebugEquipFullSet(2);
            _sim.DebugStartBossStageForInspect(1, 0, 0.08f);
            _hud.SyncStageIndexSilently();
            yield return WaitSimSeconds(0.55f);
            yield return Capture("17_boss_battle.png");

            // 17b: 第 2 关 玄甲石魔将（玄铁金身）预览弹窗（展示亮金「切换【墨风】」钮）+ 墨风实机战
            _sim.DebugStartBossStageForInspect(2, 0, 99f);
            _hud.SyncStageIndexSilently();
            _hud.OpenDrawerForInspect(ShadowForge.UI.DrawerKind.BossPreview);
            yield return WaitSimSeconds(0.18f);
            yield return Capture("14f_boss_preview_ironarmor.png");
            _hud.OpenDrawerForInspect(ShadowForge.UI.DrawerKind.None);
            _session.SwitchActiveSpec(1);
            _sim.DebugStartBossStageForInspect(2, 1, 0.08f);
            _hud.SyncStageIndexSilently();
            yield return WaitSimSeconds(0.95f);
            yield return Capture("17b_boss_ironarmor_ink.png");

            // 17c: 第 3 关 血影妖狼王（嗜血四连袭）× 霸体流派（中段连扑反震实战瞬间！）
            _session.SwitchActiveSpec(2);
            _sim.DebugStartBossStageForInspect(3, 2, 0.08f);
            _hud.SyncStageIndexSilently();
            yield return WaitSimSeconds(0.58f);
            yield return Capture("17c_boss_frenzy_bulwark.png");

            // 18. 龙冠双号角胜利横幅
            while (_sim.ActiveModalLoot != null) _sim.ConfirmSalvageActive();
            _sim.PendingLoot.Clear();
            _hud.ShowVictoryBannerForInspect("炎魔牛王伏诛 · 迈入第 2 关", CurrencyType.SoulStone, 50, CurrencyType.Jade, 30);
            yield return WaitSimSeconds(0.18f);
            yield return Capture("18_victory_banner.png");
            _hud.HideVictoryBanner();

            Debug.Log("[GameApp] Auto shots finished: " + _shotsDir);
            Application.Quit(0);
        }

        IEnumerator WaitSimSeconds(float sec)
        {
            float elapsed = 0f;
            while (elapsed < sec)
            {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        IEnumerator Capture(string fileName)
        {
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(_shotsDir, fileName);
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null)
            {
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Destroy(tex);
                Debug.Log("[GameApp] Saved shot: " + path);
            }
            yield return null;
        }
    }
}
