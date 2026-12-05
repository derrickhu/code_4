using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShadowForge
{
    /// <summary>
    /// 零外部依赖物理合成短音效系统：
    /// 解决 Demo 期无第三方音频文件仍能保证按下即响、极具金属打击感与爆装爽感；
    /// 后续放入 Assets/Resources/Sfx/*.mp3 时自动优先使用外部 mp3。
    /// </summary>
    public sealed class ProceduralSfx : MonoBehaviour
    {
        public static ProceduralSfx I { get; private set; }
        public bool Muted { get; set; }

        public void SetMuted(bool muted)
        {
            Muted = muted;
            if (_bgmSrc != null) _bgmSrc.mute = muted;
            AudioListener.volume = muted ? 0f : 1f;
        }

        AudioSource _src;
        AudioSource _bgmSrc;
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _lastPlay = new Dictionary<string, float>();

        public static void Init(GameObject host)
        {
            if (I != null) return;
            I = host.AddComponent<ProceduralSfx>();
        }

        void Awake()
        {
            _src = gameObject.AddComponent<AudioSource>();
            _src.playOnAwake = false;
            _src.spatialBlend = 0f;
            BuildAllClips();

            var bgm = Resources.Load<AudioClip>("Sfx/bgm_battle");
            if (bgm != null)
            {
                _bgmSrc = gameObject.AddComponent<AudioSource>();
                _bgmSrc.clip = bgm;
                _bgmSrc.loop = true;
                _bgmSrc.volume = 0.32f;
                _bgmSrc.spatialBlend = 0f;
                _bgmSrc.Play();
            }
        }

        public void Play(string key, float volume = 0.7f, float pitchJitter = 0.08f, float minGap = 0.05f)
        {
            if (Muted || _src == null) return;
            float now = Time.unscaledTime;
            if (_lastPlay.TryGetValue(key, out float prev) && now - prev < minGap) return;
            _lastPlay[key] = now;

            if (_clips.TryGetValue(key, out var clip) && clip != null)
            {
                _src.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
                _src.PlayOneShot(clip, volume);
            }
        }

        void BuildAllClips()
        {
            _clips["slash"] = LoadOrSynth("slash", 0.16f, SynthSlash);
            _clips["hit"] = LoadOrSynth("hit", 0.14f, SynthHit);
            _clips["crit"] = LoadOrSynth("crit", 0.24f, SynthCrit);
            _clips["whirlwind"] = LoadOrSynth("whirlwind", 0.45f, SynthWhirlwind);
            _clips["cleave"] = LoadOrSynth("cleave", 0.42f, SynthCleave);
            _clips["loot"] = LoadOrSynth("loot", 0.34f, SynthLootChime);
            _clips["loot_epic"] = LoadOrSynth("loot_epic", 0.55f, SynthEpicChime);
            _clips["equip"] = LoadOrSynth("equip", 0.28f, SynthEquipArmor);
            _clips["salvage"] = LoadOrSynth("salvage", 0.22f, SynthSalvage);
            _clips["upgrade"] = LoadOrSynth("upgrade", 0.52f, SynthUpgrade);
            _clips["click"] = LoadOrSynth("click", 0.09f, SynthClick);
            _clips["boss_slam"] = LoadOrSynth("boss_slam", 0.46f, SynthBossSlam);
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
    }
}
