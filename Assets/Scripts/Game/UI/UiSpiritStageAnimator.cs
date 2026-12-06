using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace ShadowForge.UI
{
    /// <summary>
    /// 剑灵阁 2.5D 大舞台活体动画驱动器（零 GC、WebGL 1.0 100% 安全）：
    /// - 共享 SpiritMotionSpec 8 大剑灵差异化待机轨迹 + Spirit25D 内轮廓边缘光与立体体积扫光；
    /// - 联动莲台投影缩放、双层光学八卦旋光阵（fx_gacha_mandala）、3 颗真 3D 前后切层绕体灵火；
    /// - 支持点击舞台剑灵或升级/升星时触发「演练专属技能」三段式高光演出（蓄力 → 跃起爆发星芒与冲击波 → 招式飘字回弹）。
    /// </summary>
    public sealed class UiSpiritStageAnimator : MonoBehaviour
    {
        const float ShowcaseCastDur = 0.72f;
        const int SparkCount = 8;

        int _spiritId;
        bool _owned;
        SpiritMotionSpec _spec;
        Color _mainCol;
        Color _subCol;

        RectTransform _stageRoot;
        RectTransform _bodyRt;
        Image _bodyImg;
        Material _bodyMat;
        RectTransform _shadowRt;
        Image _shadowImg;
        RectTransform _ringOuterRt;
        RectTransform _ringInnerRt;
        Image _auraImg;
        RectTransform _waveRt;
        Image _waveImg;
        RectTransform _burstRt;
        Image _burstImg;
        RectTransform _skillPopRt;
        Text _skillPopTxt;
        RectTransform _powerPopRt;
        CanvasGroup _powerPopCg;
        Text _powerPopTxt;
        float _powerPopTimer;
        int _powerPopAccPw;
        int _powerPopAccAtk;
        int _powerPopAccHp;

        readonly RectTransform[] _wispRts = new RectTransform[3];
        readonly Image[] _wispImgs = new Image[3];
        readonly RectTransform[] _sparkRts = new RectTransform[SparkCount];
        readonly Image[] _sparkImgs = new Image[SparkCount];
        readonly Vector2[] _sparkDirs = new Vector2[SparkCount];

        Vector2 _baseBodyPos;
        float _castTimer;
        float _phaseOffset;
        int _bodySiblingIdx;

        public void Init(
            int spiritId, bool owned, RectTransform stageRoot,
            RectTransform bodyRt, RectTransform shadowRt, Image shadowImg,
            RectTransform ringOuterRt, RectTransform ringInnerRt, Image auraImg)
        {
            _spiritId = Mathf.Clamp(spiritId, 0, SkillAndTalentConfig.Spirits.Length - 1);
            _owned = owned;
            _spec = SpiritMotionSpec.Get(_spiritId);
            var def = SkillAndTalentConfig.Spirits[_spiritId];
            _mainCol = ArtLib.Hex(def.ColorHex);
            _subCol = _spec.SecondaryColor;

            _stageRoot = stageRoot;
            _bodyRt = bodyRt;
            _bodyImg = bodyRt != null ? bodyRt.GetComponent<Image>() : null;
            _shadowRt = shadowRt;
            _shadowImg = shadowImg;
            _ringOuterRt = ringOuterRt;
            _ringInnerRt = ringInnerRt;
            _auraImg = auraImg;
            _baseBodyPos = bodyRt != null ? bodyRt.anchoredPosition : Vector2.zero;
            _phaseOffset = _spiritId * 0.9f;
            _bodySiblingIdx = bodyRt != null ? bodyRt.GetSiblingIndex() : 2;

            // 为大舞台剑灵赋能 2.5D 立体边缘光与金属/水晶扫光材质，彻底告别扁平剪纸感！
            if (_bodyImg != null && owned)
            {
                _bodyMat = ArtLib.CreateSpirit25DMaterial(
                    Color.Lerp(_mainCol, _subCol, 0.35f),
                    _subCol,
                    rimStrength: 0.42f,
                    sheenIntensity: 0.26f,
                    breathAmp: 0.0040f);
                _bodyImg.material = _bodyMat;
            }

            BuildOrbitWispsAndFx(def.SkillName);
        }

        void OnDestroy()
        {
            if (_bodyMat != null)
            {
                Destroy(_bodyMat);
                _bodyMat = null;
            }
        }

        void BuildOrbitWispsAndFx(string skillName)
        {
            if (_stageRoot == null) return;
            for (int w = 0; w < 3; w++)
            {
                var rt = UiTokens.MakeRect($"StageWisp_{w}", _stageRoot, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(32f, 32f));
                var img = UiTokens.AddImage(rt, ArtLib.CircleSoft, Color.Lerp(_mainCol, _subCol, w * 0.35f), false, Image.Type.Simple);
                img.material = ArtLib.OpticalGlowMat;
                img.raycastTarget = false;
                if (!_owned)
                {
                    var c = img.color;
                    c.a = 0.28f;
                    img.color = c;
                }
                _wispRts[w] = rt;
                _wispImgs[w] = img;
            }

            _waveRt = UiTokens.MakeRect("CastWave", _stageRoot, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(200f, 200f));
            _waveImg = UiTokens.AddImage(_waveRt, ArtLib.CircleRing, new Color(_subCol.r, _subCol.g, _subCol.b, 0f), false, Image.Type.Simple);
            _waveImg.material = ArtLib.OpticalGlowSoftMat;
            _waveImg.raycastTarget = false;

            _burstRt = UiTokens.MakeRect("CastBurst", _stageRoot, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(310f, 310f));
            _burstImg = UiTokens.AddImage(_burstRt, UiTokens.UiSprite("fx_gacha_burst") ?? ArtLib.CircleSoft, new Color(_subCol.r, _subCol.g, _subCol.b, 0f), false, Image.Type.Simple);
            _burstImg.material = ArtLib.OpticalGlowMat;
            _burstImg.raycastTarget = false;

            for (int i = 0; i < SparkCount; i++)
            {
                float rad = (i * (360f / SparkCount) + 18f) * Mathf.Deg2Rad;
                _sparkDirs[i] = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                var sRt = UiTokens.MakeRect($"CastSpark_{i}", _stageRoot, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), Vector2.zero, new Vector2(26f, 26f));
                var sImg = UiTokens.AddImage(sRt, ArtLib.CircleSoft, new Color(_subCol.r, _subCol.g, _subCol.b, 0f), false, Image.Type.Simple);
                sImg.material = ArtLib.OpticalGlowMat;
                sImg.raycastTarget = false;
                _sparkRts[i] = sRt;
                _sparkImgs[i] = sImg;
            }

            _skillPopRt = UiTokens.MakeRect("SkillCastPop", _stageRoot, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(0f, 152f), new Vector2(380f, 52f));
            _skillPopTxt = UiTokens.AddText(_skillPopRt, $"★ {skillName}!", 32, _subCol, TextAnchor.MiddleCenter, true, true);
            _skillPopTxt.raycastTarget = false;
            _skillPopRt.gameObject.SetActive(false);

            // 升级/升星局部强感知属性飙升浮标（零 GC、支持长按连升累加！）
            _powerPopRt = UiTokens.MakeRect("PowerGainPop", _stageRoot, new Vector2(0.5f, 0.55f), new Vector2(0.5f, 0.55f), new Vector2(0f, 92f), new Vector2(540f, 56f));
            _powerPopCg = _powerPopRt.gameObject.AddComponent<CanvasGroup>();
            _powerPopCg.blocksRaycasts = false;
            var popBg = UiTokens.AddImage(_powerPopRt, UiTokens.UiSprite("ui_res_ribbon") ?? ArtLib.RoundedBox, new Color(0.08f, 0.06f, 0.03f, 0.88f));
            popBg.raycastTarget = false;
            _powerPopTxt = UiTokens.AddText(UiTokens.MakeStretch("Txt", _powerPopRt, 14f, 4f, 14f, 4f),
                "", 28, ArtLib.Hex("FFE97A"), TextAnchor.MiddleCenter, true, true);
            _powerPopTxt.raycastTarget = false;
            _powerPopRt.gameObject.SetActive(false);
        }

        public void ShowPowerGainPop(int powerDelta, int atkDelta, int hpDelta)
        {
            if (_powerPopRt == null || _powerPopTxt == null) return;
            if (powerDelta <= 0 && atkDelta <= 0 && hpDelta <= 0) return;

            if (_powerPopTimer > 0f)
            {
                _powerPopAccPw += Mathf.Max(0, powerDelta);
                _powerPopAccAtk += Mathf.Max(0, atkDelta);
                _powerPopAccHp += Mathf.Max(0, hpDelta);
            }
            else
            {
                _powerPopAccPw = Mathf.Max(0, powerDelta);
                _powerPopAccAtk = Mathf.Max(0, atkDelta);
                _powerPopAccHp = Mathf.Max(0, hpDelta);
            }
            _powerPopTimer = 1.35f;
            _powerPopRt.gameObject.SetActive(true);
            _powerPopRt.SetAsLastSibling();
            _powerPopRt.localScale = Vector3.one * 1.18f;
            if (_powerPopCg != null) _powerPopCg.alpha = 1f;
            _powerPopTxt.text = _powerPopAccPw > 0
                ? $"战力 <color=#62FF7A>+{_powerPopAccPw:N0}</color>  ·  攻+{_powerPopAccAtk:N0} 血+{_powerPopAccHp:N0}"
                : $"攻 <color=#62FF7A>+{_powerPopAccAtk:N0}</color>  ·  血 <color=#62FF7A>+{_powerPopAccHp:N0}</color>";
        }

        public void TriggerShowcaseCast(bool playSfx = true)
        {
            _castTimer = ShowcaseCastDur;
            if (_skillPopRt != null) _skillPopRt.gameObject.SetActive(true);
            if (playSfx) ProceduralSfx.I?.Play("spirit_cast", 0.65f);
        }

        void Update()
        {
            if (_bodyRt == null) return;
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime + _phaseOffset;

            float phase = t * _spec.BobFreq;
            float swayPhase = t * _spec.SwayFreq;

            // 1. 差异化待机轨迹（2.5D 大立绘 320px 悬浮律动）
            float bobPx = Mathf.Sin(phase) * (_spec.BobAmp * 90f);
            float swayPx = Mathf.Sin(swayPhase) * (_spec.SwayAmp * 66f);
            float bWave = Mathf.Sin(phase);
            float sx = 1f + (_spec.WingFlapCouple ? -bWave * (_spec.BreathScaleX * 1.15f) : bWave * _spec.BreathScaleX);
            float sy = 1f + bWave * (_spec.BreathScaleY * 1.15f);
            float tilt = Mathf.Sin(swayPhase) * (_spec.TiltDeg * 0.85f);

            // 2. 施法演练三段高光
            float castLiftY = 0f;
            float castPunchX = 0f;
            float castGlow = 0f;
            if (_castTimer > 0f)
            {
                _castTimer = Mathf.Max(0f, _castTimer - dt);
                float p = 1f - (_castTimer / ShowcaseCastDur);
                if (p < 0.25f)
                {
                    float u = p / 0.25f;
                    castLiftY = -12f * u;
                    sx *= 1f + 0.07f * u;
                    sy *= 1f - 0.09f * u;
                    castGlow = u * 0.58f;
                }
                else if (p < 0.62f)
                {
                    float u = (p - 0.25f) / 0.37f;
                    float peak = Mathf.Sin(u * Mathf.PI);
                    castLiftY = 34f * peak;
                    castPunchX = _spec.WingFlapCouple ? 0f : (18f * peak);
                    sx *= 1f + 0.14f * peak;
                    sy *= 1f + 0.14f * peak;
                    tilt += (_spec.WingFlapCouple ? 0f : -9f * peak);
                    castGlow = 1f - u * 0.35f;
                }
                else
                {
                    float u = (p - 0.62f) / 0.38f;
                    float settle = (1f - u) * Mathf.Sin(u * Mathf.PI);
                    sx *= 1f - 0.04f * settle;
                    sy *= 1f + 0.04f * settle;
                }

                if (_waveRt != null && _waveImg != null)
                {
                    float wu = Mathf.Clamp01((p - 0.18f) / 0.62f);
                    float sc = Mathf.Lerp(0.75f, 2.35f, 1f - (1f - wu) * (1f - wu));
                    _waveRt.localScale = Vector3.one * sc;
                    var wc = _subCol;
                    wc.a = p >= 0.18f ? (1f - wu) * 0.88f : 0f;
                    _waveImg.color = wc;
                }
                if (_burstRt != null && _burstImg != null)
                {
                    float bu = Mathf.Clamp01((p - 0.20f) / 0.55f);
                    float bsc = Mathf.Lerp(0.45f, 1.55f, 1f - (1f - bu) * (1f - bu));
                    _burstRt.localScale = Vector3.one * bsc;
                    _burstRt.Rotate(0f, 0f, 110f * dt);
                    var bc = _subCol;
                    bc.a = p >= 0.20f ? (1f - bu) * 0.90f : 0f;
                    _burstImg.color = bc;
                }
                for (int i = 0; i < SparkCount; i++)
                {
                    if (_sparkRts[i] == null || _sparkImgs[i] == null) continue;
                    float su = Mathf.Clamp01((p - 0.20f) / 0.66f);
                    float dist = Mathf.Lerp(32f, 198f, 1f - (1f - su) * (1f - su));
                    _sparkRts[i].anchoredPosition = _sparkDirs[i] * dist;
                    _sparkRts[i].localScale = Vector3.one * Mathf.Lerp(1.15f, 0.22f, su);
                    var sc = i % 2 == 0 ? _subCol : _mainCol;
                    sc.a = p >= 0.20f ? (1f - su) * 0.94f : 0f;
                    _sparkImgs[i].color = sc;
                }
                if (_skillPopRt != null && _skillPopTxt != null)
                {
                    float tu = Mathf.Clamp01((p - 0.14f) / 0.80f);
                    _skillPopRt.anchoredPosition = new Vector2(0f, 140f + tu * 44f);
                    var tc = _subCol;
                    tc.a = tu < 0.72f ? 1f : (1f - (tu - 0.72f) / 0.28f);
                    _skillPopTxt.color = tc;
                    if (_castTimer <= 0f) _skillPopRt.gameObject.SetActive(false);
                }
            }

            if (_powerPopTimer > 0f && _powerPopRt != null)
            {
                _powerPopTimer = Mathf.Max(0f, _powerPopTimer - dt);
                float pu = 1f - (_powerPopTimer / 1.35f);
                _powerPopRt.anchoredPosition = new Vector2(0f, 88f + pu * 44f);
                _powerPopRt.localScale = Vector3.Lerp(_powerPopRt.localScale, Vector3.one, Mathf.Clamp01(dt * 14f));
                if (_powerPopCg != null)
                    _powerPopCg.alpha = pu < 0.72f ? 1f : Mathf.Clamp01(1f - (pu - 0.72f) / 0.28f);
                if (_powerPopTimer <= 0f)
                {
                    _powerPopAccPw = _powerPopAccAtk = _powerPopAccHp = 0;
                    _powerPopRt.gameObject.SetActive(false);
                }
            }

            if (_bodyMat != null && _bodyMat.HasProperty("_FlashAmount"))
                _bodyMat.SetFloat("_FlashAmount", castGlow * 0.36f);

            _bodyRt.anchoredPosition = _baseBodyPos + new Vector2(swayPx, bobPx + castLiftY) + new Vector2(castPunchX, 0f);
            _bodyRt.localScale = new Vector3(sx, sy, 1f);
            _bodyRt.localRotation = Quaternion.Euler(0f, 0f, tilt);

            // 3. 莲台投影反向耦合高度
            if (_shadowRt != null)
            {
                float hNorm = Mathf.Clamp((bobPx + castLiftY) / 36f, -1f, 1.5f);
                float shS = Mathf.Lerp(1.08f, 0.70f, (hNorm + 1f) * 0.45f);
                _shadowRt.localScale = new Vector3(shS, shS * 0.90f, 1f);
                if (_shadowImg != null)
                {
                    var sc = _shadowImg.color;
                    sc.a = Mathf.Lerp(0.48f, 0.22f, (hNorm + 1f) * 0.45f);
                    _shadowImg.color = sc;
                }
            }

            // 4. 双层光学八卦灵阵正反慢旋 + 光晕呼吸
            if (_ringOuterRt != null) _ringOuterRt.Rotate(0f, 0f, 18f * dt);
            if (_ringInnerRt != null) _ringInnerRt.Rotate(0f, 0f, -32f * dt);
            if (_auraImg != null)
            {
                float aBase = _owned ? 0.36f : 0.14f;
                var ac = _mainCol;
                ac.a = Mathf.Clamp01(aBase + 0.08f * bWave + castGlow * 0.34f);
                _auraImg.color = ac;
                _auraImg.rectTransform.localScale = Vector3.one * (1f + 0.07f * bWave + castGlow * 0.26f);
            }

            // 5. 3 颗真 3D 椭圆绕体灵珠（前后切换层级）
            for (int w = 0; w < 3; w++)
            {
                var wRt = _wispRts[w];
                if (wRt == null) continue;
                float ang = t * _spec.OrbitSpeed + w * 2.0944f;
                float ox = Mathf.Cos(ang) * 156f;
                float oy = Mathf.Sin(ang) * 48f + bobPx * 0.35f;
                float depth = Mathf.Sin(ang);
                wRt.anchoredPosition = new Vector2(ox, oy);
                float sc = Mathf.Lerp(1.18f, 0.56f, (depth + 1f) * 0.5f) * (1f + castGlow * 0.45f);
                wRt.localScale = Vector3.one * sc;
                int desiredIdx = depth < 0f ? (_bodySiblingIdx + 1) : Mathf.Max(1, _bodySiblingIdx - 1);
                if (wRt.GetSiblingIndex() != desiredIdx)
                    wRt.SetSiblingIndex(desiredIdx);
            }
        }
    }

    /// <summary>轻柔呼吸微动器（用于《无尽宝藏》式剑灵方阵中当前选中的剑灵卡片，让整页鲜活不僵硬）。</summary>
    public sealed class UiCardIdlePulse : MonoBehaviour
    {
        float _freq = 3.0f;
        float _amp = 0.035f;
        float _phase;

        public void Init(float freq, float amp, float phase)
        {
            _freq = freq;
            _amp = amp;
            _phase = phase;
        }

        void Update()
        {
            float s = 1f + Mathf.Sin(Time.unscaledTime * _freq + _phase) * _amp;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
