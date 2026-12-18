#if (UNITY_MINIGAME || WEIXINMINIGAME || UNITY_WEIXINMINIGAME || TUANJIE_WEIXINMINIGAME || MINIGAME_SUBPLATFORM_WEIXIN) && !UNITY_EDITOR
#define MOHUO_WX_AUDIO
#endif
using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
#if MOHUO_WX_AUDIO
using WeChatWASM;
#endif

namespace ShadowForge
{
    /// <summary>
    /// 商业级分层音频引擎（优先加载 Resources/Sfx/*.mp3 真采样母带音效，缺失时无缝回退物理合成）：
    /// - 独立双轨 BGM / SFX 持久化开关（PlayerPrefs：mohuo_bgm_muted / mohuo_sfx_muted）；
    /// - 微信小游戏音频中断与前后台自动恢复（WX.OnAudioInterruptionBegin/End + WX.OnHide/OnShow + OnApplicationPause/Focus），
    ///   且严格避让激励视频广告播放期（RewardGate.IsAdShowing），杜绝来电/切后台/广告后永静音；
    /// - PlayCombo 递增变调 + PlayLootByRarity 品阶分级 + 自动 BGM 闪避（Ducking）+ Boss 双曲平滑交叉淡入淡出。
    /// </summary>
    public sealed class ProceduralSfx : MonoBehaviour
    {
        const string BgmMutedPrefKey = "mohuo_bgm_muted";
        const string SfxMutedPrefKey = "mohuo_sfx_muted";

        public static ProceduralSfx I { get; private set; }

        public bool BgmMuted { get; private set; }
        public bool SfxMuted { get; private set; }
        public bool Muted
        {
            get => BgmMuted && SfxMuted;
            set => SetMuted(value);
        }

        public void SetBgmMuted(bool muted, bool persist = true)
        {
            BgmMuted = muted;
            if (persist)
            {
                PlayerPrefs.SetInt(BgmMutedPrefKey, muted ? 1 : 0);
                PlayerPrefs.Save();
            }
            ApplyAudioBusStates();
        }

        public void SetSfxMuted(bool muted, bool persist = true)
        {
            SfxMuted = muted;
            if (persist)
            {
                PlayerPrefs.SetInt(SfxMutedPrefKey, muted ? 1 : 0);
                PlayerPrefs.Save();
            }
            ApplyAudioBusStates();
        }

        public void SetMuted(bool muted)
        {
            BgmMuted = muted;
            SfxMuted = muted;
            PlayerPrefs.SetInt(BgmMutedPrefKey, muted ? 1 : 0);
            PlayerPrefs.SetInt(SfxMutedPrefKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyAudioBusStates();
        }

        /// <summary>仅当本机尚未保存独立双轨偏好时，从存档全局静音字段同步初值。</summary>
        public void SyncInitialProfileMute(bool profileAllMuted)
        {
            if (!PlayerPrefs.HasKey(BgmMutedPrefKey) && !PlayerPrefs.HasKey(SfxMutedPrefKey))
            {
                BgmMuted = profileAllMuted;
                SfxMuted = profileAllMuted;
            }
            ApplyAudioBusStates();
        }

        public enum BgmScene
        {
            Battle = 0,
            Boss = 1,
            Dungeon = 2,
            Sect = 3
        }

        AudioSource _src;
        AudioSource _voiceSrc;
        AudioSource _bgmSrc;
        AudioClip _bgmNormal;
        AudioClip _bgmBoss;
        AudioClip _bgmDungeon;
        AudioClip _bgmSect;
        BgmScene _bgmScene = BgmScene.Battle;
        bool _inBoss;
        bool _interrupted;
        bool _bootHold = true;
        float _bgmBaseVol = 0.30f;
        float _bgmCrossfade = 1f;
        AudioClip _pendingBgmClip;
        float _duckTimer;
        float _duckFactor = 1f;
        float _lastVoiceTime = -99f;

        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>(32);
        readonly Dictionary<string, AudioClip> _voiceClips = new Dictionary<string, AudioClip>(12);
        readonly Dictionary<string, float> _lastPlay = new Dictionary<string, float>(24);
        readonly Dictionary<string, int> _comboSteps = new Dictionary<string, int>(8);
        readonly Dictionary<string, float> _comboLastTime = new Dictionary<string, float>(8);

        public static void Init(GameObject host)
        {
            if (I != null) return;
            I = host.AddComponent<ProceduralSfx>();
        }

        void Awake()
        {
            BgmMuted = PlayerPrefs.GetInt(BgmMutedPrefKey, 0) == 1;
            SfxMuted = PlayerPrefs.GetInt(SfxMutedPrefKey, 0) == 1;

            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 0f;

            _voiceSrc = gameObject.AddComponent<AudioSource>();
            _voiceSrc.playOnAwake = false;
            _voiceSrc.spatialBlend = 0f;

            BuildAllClips();
            LoadVoiceClips();

            _bgmNormal = Resources.Load<AudioClip>("Sfx/bgm_battle");
            _bgmBoss = Resources.Load<AudioClip>("Sfx/bgm_boss");
            _bgmDungeon = Resources.Load<AudioClip>("Sfx/bgm_dungeon");
            _bgmSect = Resources.Load<AudioClip>("Sfx/bgm_sect");
            if (_bgmNormal != null)
            {
                _bgmSrc = gameObject.AddComponent<AudioSource>();
                _bgmSrc.clip = _bgmNormal;
                _bgmSrc.loop = true;
                _bgmSrc.volume = _bgmBaseVol;
                _bgmSrc.spatialBlend = 0f;
            }

            ApplyAudioBusStates();
            RegisterLifecycleHooks();
        }

        void OnDestroy()
        {
            UnregisterLifecycleHooks();
            if (I == this) I = null;
        }

        void RegisterLifecycleHooks()
        {
#if MOHUO_WX_AUDIO
            try
            {
                WX.OnAudioInterruptionBegin(OnWxAudioInterruptionBegin);
                WX.OnAudioInterruptionEnd(OnWxAudioInterruptionEnd);
                WX.OnHide(OnWxHide);
                WX.OnShow(OnWxShow);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ProceduralSfx] RegisterLifecycleHooks failed: " + ex.Message);
            }
#endif
        }

        void UnregisterLifecycleHooks()
        {
#if MOHUO_WX_AUDIO
            try
            {
                WX.OffAudioInterruptionBegin(OnWxAudioInterruptionBegin);
                WX.OffAudioInterruptionEnd(OnWxAudioInterruptionEnd);
                WX.OffHide(OnWxHide);
                WX.OffShow(OnWxShow);
            }
            catch (Exception) { }
#endif
        }

#if MOHUO_WX_AUDIO
        void OnWxAudioInterruptionBegin(GeneralCallbackResult _)
        {
            PauseForSystemInterruption();
        }

        void OnWxAudioInterruptionEnd(GeneralCallbackResult _)
        {
            RecoverAfterSystemInterruption();
        }

        void OnWxHide(GeneralCallbackResult _)
        {
            PauseForSystemInterruption();
        }

        void OnWxShow(OnShowListenerResult _)
        {
            RecoverAfterSystemInterruption();
        }
#endif

        void OnApplicationPause(bool paused)
        {
            if (paused) PauseForSystemInterruption();
            else RecoverAfterSystemInterruption();
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus) RecoverAfterSystemInterruption();
        }

        void PauseForSystemInterruption()
        {
            _interrupted = true;
            if (_bgmSrc != null && _bgmSrc.isPlaying)
                _bgmSrc.Pause();
        }

        void RecoverAfterSystemInterruption()
        {
            _interrupted = false;
            if (RewardGate.IsAdShowing) return;
            AudioListener.pause = false;
            ApplyAudioBusStates();
            if (_bgmSrc != null && !BgmMuted && _bgmSrc.clip != null)
            {
                _bgmSrc.UnPause();
                if (!_bgmSrc.isPlaying)
                    _bgmSrc.Play();
            }
        }

        /// <summary>启动加载期间静默背景音乐与战斗音效，待自有 Loading 退场后再平滑拉起。</summary>
        public void SetBootHold(bool held)
        {
            if (_bootHold == held) return;
            _bootHold = held;
            if (_bootHold)
            {
                if (_bgmSrc != null && _bgmSrc.isPlaying) _bgmSrc.Pause();
            }
            else
            {
                if (_bgmSrc != null) _bgmSrc.volume = 0f;
                ApplyAudioBusStates();
            }
        }

        void ApplyAudioBusStates()
        {
            if (_src != null) _src.mute = SfxMuted || _bootHold;
            if (_voiceSrc != null) _voiceSrc.mute = SfxMuted || _bootHold;
            if (_bgmSrc != null)
            {
                _bgmSrc.mute = BgmMuted || _bootHold;
                if (!BgmMuted && !_bootHold && !_interrupted && !RewardGate.IsAdShowing && _bgmSrc.clip != null && !_bgmSrc.isPlaying)
                    _bgmSrc.Play();
            }
            AudioListener.volume = (BgmMuted && SfxMuted) ? 0f : 1f;
        }

        void Update()
        {
            if (_bgmSrc == null || _interrupted || _bootHold) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (_duckTimer > 0f)
            {
                _duckTimer = Mathf.Max(0f, _duckTimer - dt);
                if (_duckTimer <= 0f) _duckFactor = 1f;
            }

            if (_pendingBgmClip != null)
            {
                _bgmCrossfade = Mathf.MoveTowards(_bgmCrossfade, 0f, dt * 3.5f);
                if (_bgmCrossfade <= 0.02f)
                {
                    _bgmSrc.clip = _pendingBgmClip;
                    _pendingBgmClip = null;
                    if (!BgmMuted && !RewardGate.IsAdShowing)
                        _bgmSrc.Play();
                }
            }
            else if (_bgmCrossfade < 1f)
            {
                _bgmCrossfade = Mathf.MoveTowards(_bgmCrossfade, 1f, dt * 2.4f);
            }

            float targetVol = (_inBoss ? _bgmBaseVol * 1.16f : _bgmBaseVol) * _duckFactor * _bgmCrossfade;
            float targetPitch = (_inBoss && _bgmBoss == null) ? 1.05f : 1.0f;
            _bgmSrc.volume = Mathf.MoveTowards(_bgmSrc.volume, targetVol, dt * 1.6f);
            _bgmSrc.pitch = Mathf.MoveTowards(_bgmSrc.pitch, targetPitch, dt * 0.4f);
        }

        public void SetBossIntensity(bool inBoss)
        {
            SetBgmScene(inBoss ? BgmScene.Boss : (_bgmScene == BgmScene.Boss ? BgmScene.Battle : _bgmScene));
        }

        /// <summary>4 场景平滑交叉淡入淡出 BGM 切换（竹林主战 / 妖王激战 / 秘境试炼 / 宗门雅室），根治单曲 32 秒循环听觉疲劳！</summary>
        public void SetBgmScene(BgmScene scene)
        {
            if (_bgmScene == scene && _inBoss == (scene == BgmScene.Boss)) return;
            _bgmScene = scene;
            _inBoss = scene == BgmScene.Boss;
            if (_bgmSrc == null) return;
            AudioClip targetClip = scene switch
            {
                BgmScene.Boss => _bgmBoss ?? _bgmNormal,
                BgmScene.Dungeon => _bgmDungeon ?? _bgmBoss ?? _bgmNormal,
                BgmScene.Sect => _bgmSect ?? _bgmNormal,
                _ => _bgmNormal
            };
            if (targetClip != null && _bgmSrc.clip != targetClip)
                _pendingBgmClip = targetClip;
        }

        /// <summary>播放武侠招牌 CV 配音（全局互斥节流永不叠音 + 自动闪避 BGM，让高光瞬间更具大片质感）。</summary>
        public void PlayVoice(string key, float volume = 0.90f, float minGlobalGap = 4.2f)
        {
            if (SfxMuted || _bootHold || _interrupted || RewardGate.IsAdShowing || _voiceSrc == null) return;
            float now = Time.unscaledTime;
            if (now - _lastVoiceTime < minGlobalGap) return;
            if (_voiceSrc.isPlaying) return;
            if (!_voiceClips.TryGetValue(key, out var clip) || clip == null) return;
            _lastVoiceTime = now;
            _voiceSrc.pitch = 1f;
            _voiceSrc.clip = clip;
            _voiceSrc.volume = Mathf.Clamp01(volume);
            _voiceSrc.Play();
            DuckBgm(Mathf.Max(1.4f, clip.length + 0.15f), 0.34f);
        }

        void LoadVoiceClips()
        {
            string[] voiceKeys =
            {
                "vo_sword_intent", "vo_skill_burst", "vo_boss_enter", "vo_boss_break",
                "vo_ancient_drop", "vo_realm_up", "vo_victory", "vo_wing_unlock"
            };
            for (int i = 0; i < voiceKeys.Length; i++)
            {
                var c = Resources.Load<AudioClip>("Sfx/" + voiceKeys[i]);
                if (c != null) _voiceClips[voiceKeys[i]] = c;
            }
        }

        public void DuckBgm(float duration = 1.2f, float factor = 0.38f)
        {
            _duckTimer = Mathf.Max(_duckTimer, duration);
            _duckFactor = Mathf.Min(_duckFactor, Mathf.Clamp(factor, 0.15f, 1f));
        }

        public void Play(string key, float volume = 0.7f, float pitchJitter = 0.06f, float minGap = 0.045f)
        {
            if (SfxMuted || _bootHold || _interrupted || RewardGate.IsAdShowing || _src == null) return;
            float now = Time.unscaledTime;
            if (_lastPlay.TryGetValue(key, out float prev) && now - prev < minGap) return;
            _lastPlay[key] = now;

            if (_clips.TryGetValue(key, out var clip) && clip != null)
            {
                _src.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
                _src.PlayOneShot(clip, volume);
                if (key == "victory" || key == "levelup" || key == "unlock" || key == "loot_legendary" || key == "gacha_reveal_mythic" || key == "gacha_fakeout")
                    DuckBgm(1.35f, 0.36f);
                if (key == "victory" || key == "gacha_reveal_mythic" || key == "gacha_fakeout" || key == "loot_legendary")
                    ShadowForge.Platform.Haptics.Heavy();
                else if (key == "unlock" || key == "gacha_reveal_epic")
                    ShadowForge.Platform.Haptics.Medium();
            }
        }

        /// <summary>连点递增变调反馈（如连点中央魂晶球召装，每次递升半音，1.4s 停顿自动复位）。</summary>
        public void PlayCombo(string key, float volume = 0.78f, float stepPitch = 0.055f, float maxPitch = 1.44f, float resetWindow = 1.45f)
        {
            if (SfxMuted || _bootHold || _interrupted || RewardGate.IsAdShowing || _src == null) return;
            float now = Time.unscaledTime;
            int step = 0;
            if (_comboLastTime.TryGetValue(key, out float last) && now - last <= resetWindow)
            {
                _comboSteps.TryGetValue(key, out step);
                step++;
            }
            _comboSteps[key] = step;
            _comboLastTime[key] = now;

            if (_clips.TryGetValue(key, out var clip) && clip != null)
            {
                _src.pitch = Mathf.Min(maxPitch, 1f + step * stepPitch);
                _src.PlayOneShot(clip, volume);
            }
        }

        /// <summary>按装备 7 阶稀有度分级播放掉落音效（神话/太古自动触发天籁圣光 + BGM 闪避）。</summary>
        public void PlayLootByRarity(Rarity rarity)
        {
            if (rarity >= Rarity.Mythic)
            {
                Play("loot_legendary", 0.92f, 0.02f, 0.08f);
                ShadowForge.Platform.Haptics.Heavy();
            }
            else if (rarity >= Rarity.Epic)
            {
                Play("loot_epic", 0.82f, 0.04f, 0.06f);
                DuckBgm(0.65f, 0.55f);
                ShadowForge.Platform.Haptics.Medium();
            }
            else
            {
                Play("loot", 0.68f, 0.07f, 0.05f);
            }
        }

        void BuildAllClips()
        {
            _clips["click"] = LoadOrSynth("click", 0.09f, SynthClick);
            _clips["slash"] = LoadOrSynth("slash", 0.16f, SynthSlash);
            _clips["slash_heavy"] = LoadOrSynth("slash_heavy", 0.24f, SynthSlash);
            _clips["hit"] = LoadOrSynth("hit", 0.14f, SynthHit);
            _clips["crit"] = LoadOrSynth("crit", 0.24f, SynthCrit);
            _clips["whirlwind"] = LoadOrSynth("whirlwind", 0.45f, SynthWhirlwind);
            _clips["cleave"] = LoadOrSynth("cleave", 0.42f, SynthCleave);
            _clips["sword_rain"] = LoadOrSynth("sword_rain", 0.50f, SynthWhirlwind);
            _clips["boss_slam"] = LoadOrSynth("boss_slam", 0.46f, SynthBossSlam);
            _clips["loot"] = LoadOrSynth("loot", 0.34f, SynthLootChime);
            _clips["loot_epic"] = LoadOrSynth("loot_epic", 0.55f, SynthEpicChime);
            _clips["loot_legendary"] = LoadOrSynth("loot_legendary", 0.72f, SynthEpicChime);
            _clips["soul_summon"] = LoadOrSynth("soul_summon", 0.30f, SynthLootChime);
            _clips["equip"] = LoadOrSynth("equip", 0.28f, SynthEquipArmor);
            _clips["salvage"] = LoadOrSynth("salvage", 0.22f, SynthSalvage);
            _clips["upgrade"] = LoadOrSynth("upgrade", 0.52f, SynthUpgrade);
            _clips["levelup"] = LoadOrSynth("levelup", 0.64f, SynthUpgrade);
            _clips["unlock"] = LoadOrSynth("unlock", 0.64f, SynthEpicChime);
            _clips["victory"] = LoadOrSynth("victory", 0.85f, SynthUpgrade);
            // 剑灵战斗释放与五幕唤灵仪式专属洁净声学音效（纯模态古磬/玉铃/天雷/五声雅乐，零沙哑白噪！）
            _clips["spirit_cast"] = LoadOrSynth("spirit_cast", 0.28f, SynthSpiritCast);
            _clips["gacha_charge"] = LoadOrSynth("gacha_charge", 0.72f, SynthGachaCharge);
            _clips["gacha_crack"] = LoadOrSynth("gacha_crack", 0.26f, SynthGachaCrack);
            _clips["gacha_fakeout"] = LoadOrSynth("gacha_fakeout", 0.62f, SynthGachaFakeout);
            _clips["gacha_flip"] = LoadOrSynth("gacha_flip", 0.18f, SynthGachaFlip);
            _clips["gacha_reveal_epic"] = LoadOrSynth("gacha_reveal_epic", 0.52f, SynthGachaRevealEpic);
            _clips["gacha_reveal_mythic"] = LoadOrSynth("gacha_reveal_mythic", 0.96f, SynthGachaRevealMythic);
        }

        AudioClip LoadOrSynth(string name, float dur, Func<float, float, float> fn)
        {
            var ext = Resources.Load<AudioClip>("Sfx/" + name);
            if (ext != null) return ext;

            const int sr = 22050;
            int samples = Mathf.Max(256, Mathf.RoundToInt(sr * dur));
            var data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)sr;
                float u = i / (float)samples;
                float fadeOut = u > 0.85f ? (1f - u) / 0.15f : 1f;
                data[i] = Mathf.Clamp(fn(t, u) * fadeOut, -0.95f, 0.95f);
            }
            var clip = AudioClip.Create("sfx_" + name, samples, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        static float Noise(float t)
        {
            float s = Mathf.Sin(t * 91834.23f) * 43758.5453f;
            return (s - Mathf.Floor(s)) * 2f - 1f;
        }

        static float SynthSlash(float t, float u)
        {
            float env = Mathf.Pow(1f - u, 1.8f) * Mathf.Min(1f, u * 18f);
            float sweep = Mathf.Sin(2f * Mathf.PI * (620f - 440f * u) * t);
            return (Noise(t) * 0.55f + sweep * 0.35f) * env * 0.75f;
        }

        static float SynthHit(float t, float u)
        {
            float env = Mathf.Exp(-u * 14f);
            float thump = Mathf.Sin(2f * Mathf.PI * (170f * Mathf.Exp(-u * 6f)) * t);
            return (thump * 0.75f + Noise(t) * 0.35f) * env * 0.9f;
        }

        static float SynthCrit(float t, float u)
        {
            float env = Mathf.Exp(-u * 9f);
            float punch = Mathf.Sin(2f * Mathf.PI * (240f * Mathf.Exp(-u * 5f)) * t);
            float metal = Mathf.Sin(2f * Mathf.PI * 1280f * t) * 0.35f + Mathf.Sin(2f * Mathf.PI * 1940f * t) * 0.22f;
            return (punch * 0.8f + metal * Mathf.Exp(-u * 12f) + Noise(t) * 0.3f) * env * 0.95f;
        }

        static float SynthWhirlwind(float t, float u)
        {
            float env = Mathf.Sin(Mathf.PI * u);
            float lfo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * 14f * t);
            float tone = Mathf.Sin(2f * Mathf.PI * (340f + 160f * Mathf.Sin(2f * Mathf.PI * 9f * t)) * t);
            return (Noise(t) * 0.45f + tone * 0.4f) * env * lfo * 0.7f;
        }

        static float SynthCleave(float t, float u)
        {
            float env = Mathf.Exp(-u * 5.5f);
            float sub = Mathf.Sin(2f * Mathf.PI * (120f * Mathf.Exp(-u * 4f) + 38f) * t);
            float crack = Noise(t) * Mathf.Exp(-u * 16f);
            return (sub * 0.85f + crack * 0.65f) * env;
        }

        static float SynthLootChime(float t, float u)
        {
            float env = Mathf.Exp(-u * 6.5f);
            float f = u < 0.25f ? 880f : 1318.5f;
            return (Mathf.Sin(2f * Mathf.PI * f * t) * 0.6f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.25f) * env * 0.7f;
        }

        static float SynthEpicChime(float t, float u)
        {
            float env = Mathf.Exp(-u * 4.2f);
            float f1 = u < 0.2f ? 784f : (u < 0.4f ? 1046.5f : 1568f);
            float bell = Mathf.Sin(2f * Mathf.PI * f1 * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f1 * 1.5f * t) * 0.3f;
            return bell * env * 0.85f;
        }

        static float SynthEquipArmor(float t, float u)
        {
            float env = Mathf.Exp(-u * 10f);
            float clank = Mathf.Sin(2f * Mathf.PI * 460f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1120f * t) * 0.35f;
            float snap = Noise(t) * Mathf.Exp(-u * 25f) * 0.5f;
            return (clank + snap) * env * 0.85f;
        }

        static float SynthSalvage(float t, float u)
        {
            float env = Mathf.Exp(-u * 12f);
            float crunch = Noise(t) * 0.45f + Mathf.Sin(2f * Mathf.PI * (520f + 420f * u) * t) * 0.4f;
            return crunch * env * 0.65f;
        }

        static float SynthUpgrade(float t, float u)
        {
            float env = Mathf.Sin(Mathf.PI * Mathf.Pow(u, 0.55f));
            float freq = 440f * Mathf.Pow(2f, u * 1.15f);
            return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.3f) * env * 0.75f;
        }

        static float SynthClick(float t, float u)
        {
            float env = Mathf.Exp(-u * 24f);
            return Mathf.Sin(2f * Mathf.PI * 1450f * t) * env * 0.55f;
        }

        static float SynthBossSlam(float t, float u)
        {
            float env = Mathf.Exp(-u * 4.8f);
            float boom = Mathf.Sin(2f * Mathf.PI * (95f * Mathf.Exp(-u * 3.5f) + 32f) * t);
            return (boom * 0.9f + Noise(t) * Mathf.Exp(-u * 10f) * 0.55f) * env;
        }

        static float SynthSpiritCast(float t, float u)
        {
            float env = Mathf.Pow(1f - u, 1.5f) * Mathf.Min(1f, u * 22f);
            float f = 660f + 520f * u;
            float chime = Mathf.Sin(2f * Mathf.PI * f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * f * 1.5f * t) * 0.28f;
            return chime * env * 0.68f;
        }

        static float SynthGachaCharge(float t, float u)
        {
            // 纯净玉磬泛音渐强共鸣（零沙哑颗粒）
            float env = Mathf.Pow(u, 0.85f) * (u > 0.92f ? (1f - u) / 0.08f : 1f);
            float baseF = 293.66f * Mathf.Pow(2f, u * 0.72f); // D4 -> A4+
            float bowl = Mathf.Sin(2f * Mathf.PI * baseF * t) * 0.52f
                       + Mathf.Sin(2f * Mathf.PI * baseF * 2f * t) * 0.28f
                       + Mathf.Sin(2f * Mathf.PI * baseF * 3f * t) * 0.14f;
            float shimmer = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * (6f + 10f * u) * t);
            return bowl * env * shimmer * 0.78f;
        }

        static float SynthGachaCrack(float t, float u)
        {
            float env = Mathf.Exp(-u * 11f);
            float crystal = Mathf.Sin(2f * Mathf.PI * 1760f * t) * 0.42f
                          + Mathf.Sin(2f * Mathf.PI * 2637f * t) * 0.30f
                          + Mathf.Sin(2f * Mathf.PI * 3520f * t) * 0.16f;
            float sub = Mathf.Sin(2f * Mathf.PI * (180f * Mathf.Exp(-u * 6f)) * t) * 0.45f;
            return (crystal + sub) * env * 0.82f;
        }

        static float SynthGachaFakeout(float t, float u)
        {
            // 逆袭转金：厚实亚低频天雷破印 + 璀璨五声宫商角徵羽和弦炸开
            float subEnv = Mathf.Exp(-u * 6.5f);
            float boom = Mathf.Sin(2f * Mathf.PI * (125f * Mathf.Exp(-u * 4f) + 42f) * t) * 0.70f * subEnv;
            float chordEnv = Mathf.Exp(-Mathf.Max(0f, u - 0.06f) * 3.2f) * Mathf.Clamp01(u * 18f);
            float chord = (Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.34f
                         + Mathf.Sin(2f * Mathf.PI * 659.25f * t) * 0.28f
                         + Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.26f
                         + Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 0.22f) * chordEnv;
            return (boom + chord) * 0.88f;
        }

        static float SynthGachaFlip(float t, float u)
        {
            float env = Mathf.Exp(-u * 15f) * Mathf.Min(1f, u * 30f);
            float sweep = Mathf.Sin(2f * Mathf.PI * (920f + 620f * u) * t) * 0.55f
                        + Mathf.Sin(2f * Mathf.PI * (1380f + 420f * u) * t) * 0.25f;
            return sweep * env * 0.65f;
        }

        static float SynthGachaRevealEpic(float t, float u)
        {
            // 五声三连琶音（D5 -> F#5 -> A5 -> D6）
            float f = u < 0.22f ? 587.33f : (u < 0.44f ? 739.99f : (u < 0.66f ? 880f : 1174.66f));
            float env = Mathf.Exp(-u * 3.8f) * Mathf.Min(1f, u * 24f);
            float bell = Mathf.Sin(2f * Mathf.PI * f * t) * 0.52f + Mathf.Sin(2f * Mathf.PI * f * 2f * t) * 0.24f;
            return bell * env * 0.82f;
        }

        static float SynthGachaRevealMythic(float t, float u)
        {
            // 绝世神话降临：古钟共鸣 + 宫商角徵羽升华大合奏
            float gongEnv = Mathf.Exp(-u * 2.6f);
            float gong = (Mathf.Sin(2f * Mathf.PI * 261.63f * t) * 0.36f
                        + Mathf.Sin(2f * Mathf.PI * 392.00f * t) * 0.24f) * gongEnv;
            float arpF = u < 0.16f ? 523.25f : (u < 0.32f ? 587.33f : (u < 0.48f ? 783.99f : (u < 0.64f ? 1046.5f : 1318.5f)));
            float arpEnv = Mathf.Exp(-Mathf.Max(0f, u - 0.05f) * 2.4f) * Mathf.Clamp01(u * 20f);
            float chime = (Mathf.Sin(2f * Mathf.PI * arpF * t) * 0.44f
                         + Mathf.Sin(2f * Mathf.PI * arpF * 1.5f * t) * 0.22f
                         + Mathf.Sin(2f * Mathf.PI * arpF * 2f * t) * 0.12f) * arpEnv;
            return (gong + chime) * 0.86f;
        }
    }
}
