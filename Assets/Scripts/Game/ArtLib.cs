using System.Collections.Generic;
using UnityEngine;

namespace ShadowForge
{
    /// <summary>
    /// 统一美术与程序化高清特效贴图库（缓存管理，零重复加载）：
    /// - 外部美术图走 Resources/Art/<key>
    /// - 刀光月牙、旋风剑气环、地裂冲击波、冲天光柱、地面预警圈、圆角卡片、脚底阴影走高清程序化纹理，锐利且零缺图风险。
    /// </summary>
    public static class ArtLib
    {
        static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>();
        static Font _fontBold;
        static Font _fontHeavy;
        static Font _fontBrush;
        static Font _fontNumber;
        static Material _equipMatTemplate;
        static Material _vfxAdditiveMat;
        static Material _vfxAdditiveSoftMat;
        static Material _vfxAnimeCoreMat;
        static Material _opticalGlowMat;
        static Material _opticalGlowSoftMat;
        static Material _spirit25DTemplate;

        public static Font FontBold => _fontBold ??= LoadFont("Fonts/Bold");
        public static Font FontHeavy => _fontHeavy ??= LoadFont("Fonts/Heavy");
        public static Font FontBrush => _fontBrush ??= LoadFont("Fonts/Brush");
        public static Font FontNumber => _fontNumber ??= LoadFont("Fonts/Number");

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            if (f != null) return f;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        static Shader LoadShader(string resPath, string shaderName)
        {
            return Resources.Load<Shader>(resPath)
                ?? Shader.Find(shaderName)
                ?? Shader.Find("Sprites/Default");
        }

        public static Material CreateEquipMaterial()
        {
            if (_equipMatTemplate == null)
            {
                var sh = LoadShader("Shaders/EquipSprite", "ShadowForge/EquipSprite");
                _equipMatTemplate = new Material(sh);
            }
            return new Material(_equipMatTemplate);
        }

        /// <summary>纯 Additive 高亮白芯动漫特效共享材质（零 GC、同批合批！）</summary>
        public static Material VfxAdditiveMat
        {
            get
            {
                if (_vfxAdditiveMat == null)
                {
                    var sh = LoadShader("Shaders/VfxAdditive", "ShadowForge/VfxAdditive");
                    _vfxAdditiveMat = new Material(sh);
                    if (_vfxAdditiveMat.HasProperty("_Intensity"))
                        _vfxAdditiveMat.SetFloat("_Intensity", 1.75f);
                }
                return _vfxAdditiveMat;
            }
        }

        public static Material VfxAdditiveSoftMat
        {
            get
            {
                if (_vfxAdditiveSoftMat == null)
                {
                    var sh = LoadShader("Shaders/VfxAdditive", "ShadowForge/VfxAdditive");
                    _vfxAdditiveSoftMat = new Material(sh);
                    if (_vfxAdditiveSoftMat.HasProperty("_Intensity"))
                        _vfxAdditiveSoftMat.SetFloat("_Intensity", 1.18f);
                }
                return _vfxAdditiveSoftMat;
            }
        }

        /// <summary>商业动漫硬边赛璐璐核心材质（任意明暗背景下 100% 高饱和色外焰 + 刺眼纯白核！）</summary>
        public static Material VfxAnimeCoreMat
        {
            get
            {
                if (_vfxAnimeCoreMat == null)
                {
                    var sh = LoadShader("Shaders/VfxAnimeCore", "ShadowForge/VfxAnimeCore");
                    _vfxAnimeCoreMat = new Material(sh);
                    if (_vfxAnimeCoreMat.HasProperty("_ColorBoost"))
                        _vfxAnimeCoreMat.SetFloat("_ColorBoost", 1.28f);
                }
                return _vfxAnimeCoreMat;
            }
        }

        /// <summary>全彩手绘光学加法材质（保留纯黑底提取的真实 RGB 色彩，适用于剑灵弹道与抽卡仪式光效，SpriteRenderer/UI 通用！）</summary>
        public static Material OpticalGlowMat
        {
            get
            {
                if (_opticalGlowMat == null)
                {
                    var sh = LoadShader("Shaders/OpticalGlow", "ShadowForge/OpticalGlow");
                    _opticalGlowMat = new Material(sh);
                    if (_opticalGlowMat.HasProperty("_Intensity"))
                        _opticalGlowMat.SetFloat("_Intensity", 1.32f);
                }
                return _opticalGlowMat;
            }
        }

        public static Material OpticalGlowSoftMat
        {
            get
            {
                if (_opticalGlowSoftMat == null)
                {
                    var sh = LoadShader("Shaders/OpticalGlow", "ShadowForge/OpticalGlow");
                    _opticalGlowSoftMat = new Material(sh);
                    if (_opticalGlowSoftMat.HasProperty("_Intensity"))
                        _opticalGlowSoftMat.SetFloat("_Intensity", 1.05f);
                }
                return _opticalGlowSoftMat;
            }
        }

        /// <summary>2.5D 立体雕刻剑灵材质（内轮廓元素边缘光 + 3D 体积扫光 + 轻柔灵动呼吸）。</summary>
        public static Material CreateSpirit25DMaterial(Color rimColor, Color sheenColor, float rimStrength = 0.42f, float sheenIntensity = 0.24f, float breathAmp = 0.0045f)
        {
            if (_spirit25DTemplate == null)
            {
                var sh = LoadShader("Shaders/Spirit25D", "ShadowForge/Spirit25D");
                _spirit25DTemplate = new Material(sh);
            }
            var mat = new Material(_spirit25DTemplate);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimColor);
            if (mat.HasProperty("_RimStrength")) mat.SetFloat("_RimStrength", rimStrength);
            if (mat.HasProperty("_SheenColor")) mat.SetColor("_SheenColor", sheenColor);
            if (mat.HasProperty("_SheenIntensity")) mat.SetFloat("_SheenIntensity", sheenIntensity);
            if (mat.HasProperty("_BreathAmp")) mat.SetFloat("_BreathAmp", breathAmp);
            return mat;
        }

        /// <summary>加载 8 大剑灵对应的手绘光学元素弹道贴图（冰霜月刃 / 幽狐灵弹 / 赤龙火枪 / 太古飞剑）。</summary>
        public static Sprite SpiritProjectileSprite(int spiritId)
        {
            string key = spiritId switch
            {
                0 => "Fx/fx_spirit_proj_ice",
                2 => "Fx/fx_spirit_proj_fox",
                4 => "Fx/fx_spirit_proj_flame",
                6 => "Fx/fx_spirit_proj_flame",
                7 => "Fx/fx_spirit_proj_sword",
                _ => "Fx/fx_spirit_proj_sword",
            };
            return Load(key) ?? CircleSoft;
        }

        // 15 招主角可收集神技专属手绘光学特效贴图（零黑晕光学去底，供 BattleStageView 双通 AlphaBlend + AdditiveSoft 编排）
        public static Sprite HeroFxThunderPillar => Load("Fx/fx_skill_thunder_pillar") ?? SparkStar;
        public static Sprite HeroFxDragonWave => Load("Fx/fx_skill_dragon_wave") ?? SlashArc;
        public static Sprite HeroFxLotusSeal => Load("Fx/fx_skill_lotus_seal") ?? CircleRing;
        public static Sprite HeroFxPhantomSlash => Load("Fx/fx_skill_phantom_slash") ?? SlashArc;
        public static Sprite HeroFxTaijiDomain => Load("Fx/fx_skill_taiji_domain") ?? CircleRing;
        public static Sprite HeroFxCloneCross => Load("Fx/fx_skill_clone_cross") ?? SlashArc;
        public static Sprite HeroFxGodSwordBlade => Load("Fx/fx_skill_godsword_blade") ?? SparkStar;
        public static Sprite HeroFxFrostSpears => Load("Fx/fx_skill_frost_spears") ?? SparkStar;

        public static Material CreateWhirlVortexMaterial(int mode, bool additive)
        {
            var sh = LoadShader("Shaders/WhirlVortex", "ShadowForge/WhirlVortex");
            var mat = new Material(sh);
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", mode);
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            return mat;
        }

        /// <summary>业界顶级 3D 球面菲涅尔 + 曲率六角晶格 + 亮底轮廓高对比立体护盾材质（layerMode: 0=背后凹面壳 1=前方菲涅尔主罩）。</summary>
        public static Material CreateVolumetricShieldMaterial(int layerMode, Color baseColor, Color rimColor, Color edgeDarkColor, Color hexColor, float hexScale = 6.2f)
        {
            var sh = LoadShader("Shaders/VolumetricShield", "ShadowForge/VolumetricShield");
            var mat = new Material(sh);
            if (mat.HasProperty("_LayerMode")) mat.SetFloat("_LayerMode", layerMode);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimColor);
            if (mat.HasProperty("_EdgeDarkColor")) mat.SetColor("_EdgeDarkColor", edgeDarkColor);
            if (mat.HasProperty("_HexColor")) mat.SetColor("_HexColor", hexColor);
            if (mat.HasProperty("_HexScale")) mat.SetFloat("_HexScale", hexScale);
            if (mat.HasProperty("_FresnelPow")) mat.SetFloat("_FresnelPow", layerMode == 0 ? 2.1f : 2.55f);
            return mat;
        }

        public static Material CreateStageLayerGradeMaterial(float satScale, Color gradeTint, Color mistColor, float mistAmount)
        {
            var sh = LoadShader("Shaders/StageLayerGrade", "ShadowForge/StageLayerGrade");
            var mat = new Material(sh);
            if (mat.HasProperty("_SatScale")) mat.SetFloat("_SatScale", satScale);
            if (mat.HasProperty("_GradeTint")) mat.SetColor("_GradeTint", gradeTint);
            if (mat.HasProperty("_MistColor")) mat.SetColor("_MistColor", mistColor);
            if (mat.HasProperty("_MistAmount")) mat.SetFloat("_MistAmount", mistAmount);
            return mat;
        }

        public static Sprite Load(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_cache.TryGetValue(key, out var sp)) return sp;
            sp = Resources.Load<Sprite>("Art/" + key);
            _cache[key] = sp;
            return sp;
        }

        public static Sprite LoadUi(string uiName) => Load("UI/" + uiName) ?? Load("Icons/" + uiName);

        public static Sprite WhiteRect => GetProc("proc_white", 16, 16, 16f, BuildSolid);
        public static Sprite RoundedBox => GetProc("proc_round", 64, 64, 64f, BuildRoundedBox, new Vector4(18, 18, 18, 18));
        public static Sprite CircleSoft => GetProc("proc_circle_soft", 128, 128, 128f, BuildSoftCircle);
        public static Sprite CircleRing => GetProc("proc_circle_ring", 128, 128, 128f, BuildRing);
        public static Sprite ShadowOval => GetProc("proc_shadow", 128, 64, 128f, BuildShadowOval);

        // ---- 商业级手绘暗黑美漫 VFX 序列帧资产（带墨线暗影、笔触纹理、浓烟体积与冷暖层次！） ----
        static Sprite[] _slashFrames;
        static Sprite[] _hitFrames;
        static Sprite[] _waveFrames;
        static Sprite[] _whirlFrames;
        static Sprite[] _earthCleaveFrames;

        static Sprite[] LoadFxFrames(ref Sprite[] cache, string prefix, int count, Sprite fallback)
        {
            if (cache != null) return cache;
            cache = new Sprite[count];
            for (int i = 0; i < count; i++)
                cache[i] = Load($"Fx/{prefix}_{i}") ?? fallback;
            return cache;
        }

        public static Sprite[] SlashFrames => LoadFxFrames(ref _slashFrames, "fx_slash", 4, SlashArc);
        public static Sprite[] HitFrames => LoadFxFrames(ref _hitFrames, "fx_hit", 4, ImpactBurst);
        public static Sprite[] WaveFrames => LoadFxFrames(ref _waveFrames, "fx_wave", 4, SlashArc);
        public static Sprite[] WhirlFrames => LoadFxFrames(ref _whirlFrames, "fx_whirl", 4, WhirlRing);
        public static Sprite[] EarthCleaveFrames => LoadFxFrames(ref _earthCleaveFrames, "fx_earth_cleave", 4, EruptionPillar);
        public static Sprite CleaveFissure => Load("Fx/fx_cleave_fissure") ?? GroundCrack;
        public static Sprite CrackDecal => CleaveFissure;
        public static Sprite WhirlDust => Load("Fx/fx_whirl_dust") ?? ShadowOval;
        // Skill 4（金钟血怒）& Skill 5（万剑归宗）全手绘光学去黑特效件（与前 3 技能保持 100% 顶级制作一致性！）
        public static Sprite ShieldVortex => Load("Fx/fx_shield_vortex") ?? WhirlRing;
        public static Sprite ShieldBell => Load("Fx/fx_shield_bell") ?? ShockWave;
        public static Sprite ShieldBurst => Load("Fx/fx_shield_burst") ?? ImpactBurst;
        public static Sprite ShieldSeal => Load("Fx/fx_shield_seal") ?? ShockWave;
        public static Sprite SwordRainBlade => Load("Fx/fx_sword_rain_blade") ?? EnergyShard;
        public static Sprite SwordRainSeal => Load("Fx/fx_sword_rain_seal") ?? ShockWave;
        public static Sprite SwordRainImpact => Load("Fx/fx_sword_rain_impact") ?? ImpactBurst;
        public static Sprite SwordRainGround => Load("Fx/fx_sword_rain_ground") ?? GroundCrack;
        static Sprite _ginkgoLeaf;
        public static Sprite GinkgoLeaf => _ginkgoLeaf ??= BuildGinkgoLeaf();

        static Sprite BuildGinkgoLeaf()
        {
            const int sz = 48;
            var px = new Color32[sz * sz];
            Color gold = Hex("F2B824");
            Color hi = Hex("FFE46B");
            Color sh = Hex("C47E14");
            Color ink = new Color(0.11f, 0.08f, 0.06f, 1f);
            for (int y = 0; y < sz; y++)
            for (int x = 0; x < sz; x++)
            {
                float u = (x - sz * 0.5f) / (sz * 0.42f);
                float v = (y - sz * 0.22f) / (sz * 0.58f);
                // 银杏扇形叶面 + 中间小缺口 + 下方细叶柄
                float r = Mathf.Sqrt(u * u + v * v);
                float ang = Mathf.Atan2(u, Mathf.Max(0.001f, v));
                bool inFan = v >= 0.08f && r <= 1.02f && Mathf.Abs(ang) < 1.05f;
                bool notch = v > 0.72f && Mathf.Abs(u) < 0.14f * (v - 0.65f) / 0.35f;
                bool stem = v >= -0.26f && v <= 0.14f && Mathf.Abs(u) < 0.08f;
                if ((inFan && !notch) || stem)
                {
                    bool edge = (inFan && (r > 0.88f || Mathf.Abs(ang) > 0.90f)) || (stem && Mathf.Abs(u) > 0.045f);
                    Color c = edge ? ink : Color.Lerp(sh, Color.Lerp(gold, hi, Mathf.Clamp01(v)), Mathf.Clamp01(0.5f - u * 0.35f + v * 0.45f));
                    px[y * sz + x] = c;
                }
            }
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 128f);
        }

        static readonly Material[] BladeMaterials = new Material[3];

        public static Material BladeMaterial(int tier)
        {
            int i = Mathf.Clamp(tier-3,0,2);
            if (BladeMaterials[i] == null)
            {
                var mat = new Material(LoadShader("Shaders/InkBlade", "ShadowForge/InkBlade"));
                mat.SetColor("_Element", Hex(i==0 ? "A148FF" : i==1 ? "FF5718" : "D346FF"));
                BladeMaterials[i]=mat;
            }
            return BladeMaterials[i];
        }

        /// <summary>保留手绘黑墨轮廓与冷暖层次的柔和元素染色（避免死涂色破坏手绘笔触）</summary>
        public static Color SoftHandTint(Color weaponCol, float strength)
        {
            return Color.Lerp(Color.white, weaponCol, Mathf.Clamp01(strength));
        }

        // ---- 程序化辅助 VFX 贴图（脚底阴影、碎石、冲击环、飞溅碎屑） ----
        public static Sprite SlashArc => GetProc("proc_slash_arc_v2", 512, 512, 220f, BuildSlashArc);
        public static Sprite CrossSlashX => GetProc("proc_cross_slash_x", 256, 256, 160f, BuildCrossSlashX);
        public static Sprite ImpactBurst => GetProc("proc_impact_burst", 256, 256, 160f, BuildImpactBurst);
        public static Sprite WhirlRing => GetProc("proc_whirl_ribbon_v2", 512, 512, 220f, BuildWhirlRing);
        public static Sprite ShockWave => GetProc("proc_shockwave_v2", 256, 256, 140f, BuildShockWave);
        public static Sprite EnergyShard => GetProc("proc_energy_shard", 128, 128, 128f, BuildEnergyShard);
        public static Sprite GroundCrack => GetProc("proc_ground_crack", 512, 256, 160f, BuildGroundCrack);
        public static Sprite EruptionPillar => GetProc("proc_eruption_pillar", 256, 512, 180f, BuildEruptionPillar, default, new Vector2(0.5f, 0.06f));
        public static Sprite RockDebris => GetProc("proc_rock_debris", 64, 64, 96f, BuildRockDebris);
        public static Sprite LootBeam => GetProc("proc_loot_beam", 64, 256, 64f, BuildLootBeam, default, new Vector2(0.5f, 0f));
        public static Sprite SparkStar => GetProc("proc_spark", 64, 64, 64f, BuildSpark);

        // 暗黑美漫粗黑描边赛璐璐解剖部件（与外部 AI 装备 100% 画风融合，供 2-Bone IK 无缝衔接！）
        public static Sprite HeroUnderTorso => GetProc("proc_hero_undertorso", 160, 160, 256f, BuildHeroUnderTorso, default, new Vector2(0.5f, 0.5f));
        public static Sprite HeroPelvisSkirt => GetProc("proc_hero_pelvis", 192, 128, 256f, BuildHeroPelvisSkirt, default, new Vector2(0.5f, 0.62f));
        public static Sprite HeroThigh => GetProc("proc_hero_thigh", 128, 192, 256f, BuildHeroThigh, default, new Vector2(0.5f, 0.82f));
        public static Sprite HeroShin => GetProc("proc_hero_shin", 128, 192, 256f, BuildHeroShin, default, new Vector2(0.5f, 0.82f));
        public static Sprite HeroUpperArm => GetProc("proc_hero_uarm", 112, 176, 256f, BuildHeroUpperArm, default, new Vector2(0.5f, 0.82f));
        public static Sprite HeroForearm => GetProc("proc_hero_farm", 112, 184, 256f, BuildHeroForearm, default, new Vector2(0.5f, 0.82f));

        public static Color Hex(string hex, float alpha = 1f)
        {
            if (!ColorUtility.TryParseHtmlString("#" + hex.TrimStart('#'), out var c))
                c = Color.white;
            c.a = alpha;
            return c;
        }

        delegate void PixelFill(Color32[] pixels, int w, int h);

        static Sprite GetProc(string id, int w, int h, float ppu, PixelFill fill, Vector4 border = default, Vector2? pivot = null)
        {
            if (_cache.TryGetValue(id, out var cached) && cached != null) return cached;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var px = new Color32[w * h];
            fill(px, w, h);
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, w, h), pivot ?? new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
            _cache[id] = sp;
            return sp;
        }

        static void BuildSolid(Color32[] px, int w, int h)
        {
            var c = new Color32(255, 255, 255, 255);
            for (int i = 0; i < px.Length; i++) px[i] = c;
        }

        static void BuildRoundedBox(Color32[] px, int w, int h)
        {
            float r = 14f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x - (w - 1) * 0.5f) - (w * 0.5f - r));
                float dy = Mathf.Max(0f, Mathf.Abs(y - (h - 1) * 0.5f) - (h * 0.5f - r));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - d);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        }

        static void BuildSoftCircle(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.Clamp01(1f - r);
                a = a * a;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        }

        static void BuildRing(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.10f);
                float fill = r < 0.84f ? 0.22f : 0f;
                float a = Mathf.Clamp01(Mathf.Max(rim, fill));
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        }

        static void BuildShadowOval(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.Clamp01((1f - r) * 1.4f);
                px[y * w + x] = new Color32(0, 0, 0, (byte)(a * a * 145));
            }
        }

        /// <summary>标准 GLSL/HLSL 语义 smoothstep(edge0, edge1, x)：将 x 从 [edge0, edge1] 平滑映射到 [0, 1]（Unity 的 Mathf.SmoothStep 是值插值！）</summary>
        static float SmoothRange(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        static void BuildSlashArc(Color32[] px, int w, int h)
        {
            // 对标《无尽宝藏》顶级硬边动漫大月牙斩：
            // 剃刀般锋利外弧 + 带切风疾速尖刺锯齿的内尾 + 45% 纯白炽亮刃芯 + 高饱和荧光外焰！
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                // 略偏移圆心让月牙右侧厚重饱满、两端自然收尖成针锋
                float r = Mathf.Sqrt((nx + 0.14f) * (nx + 0.14f) + ny * ny);
                float ang = Mathf.Atan2(ny, nx + 0.14f); // 右侧为 0，范围 [-PI, PI]
                float absA = Mathf.Abs(ang);
                if (absA > 1.88f) continue;

                float angSpan = Mathf.Clamp01(1f - absA / 1.88f);
                // 内边缘叠加动漫切风疾速尖刺锯齿波纹
                float jagged = Mathf.Sin(ang * 13f) * 0.032f + Mathf.Sin(ang * 27f + 1.2f) * 0.018f;
                float outer = 0.96f - (1f - angSpan) * 0.04f;
                float thickness = (0.14f + 0.44f * Mathf.Pow(angSpan, 0.58f)) + jagged * angSpan;
                float inner = outer - thickness;
                if (r < inner - 0.02f || r > outer + 0.02f) continue;

                float t = Mathf.Clamp01((r - inner) / Mathf.Max(0.02f, thickness));
                // 外缘硬边抗锯齿（剃刀锋利！）+ 内缘动漫干脆拉丝消散
                float outerMask = Mathf.Clamp01((outer - r) * 38f);
                float innerMask = SmoothRange(0f, 0.24f, t);
                float tipFade = SmoothRange(0f, 0.18f, angSpan);
                // 内部叠加一条高速顺弧切风条纹增强动感
                float streak = 0.82f + 0.18f * Mathf.Sin(t * 14f - ang * 4f);
                float alpha = outerMask * innerMask * tipFade * streak;
                if (alpha <= 0.01f) continue;

                // R = 外焰强度(全弧饱和), G = 纯白高爆刃芯(靠近外刃 45% 区域刺眼纯白!)
                float flame = Mathf.Clamp01(0.72f + 0.28f * t);
                float core = SmoothRange(0.50f, 0.88f, t) * SmoothRange(0.08f, 0.45f, angSpan);
                // 外缘留一圈高饱和色边（不让白芯吞掉边缘荧光色）
                core *= Mathf.Clamp01((outer - r) * 18f);
                px[y * w + x] = new Color32(
                    (byte)(flame * 255),
                    (byte)(core * 255),
                    (byte)(core * 255),
                    (byte)(Mathf.Clamp01(alpha * 1.15f) * 255));
            }
        }

        static void BuildCrossSlashX(Color32[] px, int w, int h)
        {
            // 对标《无尽宝藏》高爽感不对称大号交错 X 斩痕（主轴超长斜劈 + 副轴反斜交叉 + 中心菱形白爆核）
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;

                // 主斩痕（40° 超长锐利剑芒）
                float c1 = 0.766f, s1 = 0.643f;
                float u1 = nx * c1 + ny * s1;
                float v1 = -nx * s1 + ny * c1;
                float len1 = Mathf.Clamp01(1f - Mathf.Abs(u1) / 0.96f);
                float w1 = 0.015f + 0.135f * Mathf.Pow(len1, 1.35f);
                float slash1 = Mathf.Clamp01((w1 - Mathf.Abs(v1)) / Mathf.Max(0.01f, w1)) * SmoothRange(0f, 0.14f, len1);

                // 副斩痕（-48° 交错副斩）
                float c2 = 0.669f, s2 = -0.743f;
                float u2 = nx * c2 + ny * s2;
                float v2 = -nx * s2 + ny * c2;
                float len2 = Mathf.Clamp01(1f - Mathf.Abs(u2) / 0.78f);
                float w2 = 0.012f + 0.110f * Mathf.Pow(len2, 1.4f);
                float slash2 = Mathf.Clamp01((w2 - Mathf.Abs(v2)) / Mathf.Max(0.01f, w2)) * SmoothRange(0f, 0.16f, len2);

                // 中心爆核
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float hub = Mathf.Clamp01(1f - r / 0.30f);

                float energy = Mathf.Clamp01(Mathf.Max(Mathf.Max(slash1, slash2), hub * 0.95f));
                if (energy <= 0.01f) continue;

                float alpha = SmoothRange(0.06f, 0.42f, energy);
                float core = SmoothRange(0.46f, 0.82f, energy);
                px[y * w + x] = new Color32(255, (byte)(core * 255), (byte)(core * 255), (byte)(alpha * 255));
            }
        }

        static void BuildImpactBurst(Color32[] px, int w, int h)
        {
            // 对标《无尽宝藏》拳拳到肉的多角尖刺动漫碰撞爆发星（Comic Starburst）
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                if (r > 0.98f) continue;
                float ang = Mathf.Atan2(ny, nx);
                // 10 角不对称锐利动漫星刺（大刺小刺交错，极有漫画张力！）
                float spike1 = Mathf.Pow(Mathf.Abs(Mathf.Cos(ang * 5f + 0.3f)), 2.2f);
                float spike2 = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 3f - 0.5f)), 2.8f) * 0.55f;
                float radius = 0.34f + 0.56f * Mathf.Max(spike1, spike2);
                if (r > radius + 0.04f) continue;

                float edge = Mathf.Clamp01((radius - r) * 18f);
                float core = SmoothRange(0.15f, 0.62f, 1f - r / Mathf.Max(0.2f, radius * 0.85f));
                px[y * w + x] = new Color32(255, (byte)(core * 255), (byte)(core * 255), (byte)(edge * 255));
            }
        }

        static void BuildWhirlRing(Color32[] px, int w, int h)
        {
            // 对标《无尽宝藏》05_endgame 帧 13~14 顶级旋风斩：
            // 饱满厚实的 2 股高速螺旋硬边丝带风刃（压扁成 3D 透视椭圆后依然极其醒目清晰，带纯白高光刃脊+镂空动感！）
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                if (r < 0.18f || r > 0.99f) continue;

                float ang = Mathf.Atan2(ny, nx);
                // 主外风带（250° 长弧厚实丝带，尾端尖锐收细）
                float phase1 = Mathf.Repeat((ang + Mathf.PI) / (Mathf.PI * 2f) + r * 0.18f, 1f);
                float arc1 = SmoothRange(0.01f, 0.12f, phase1) * (1f - SmoothRange(0.48f, 0.88f, phase1));
                float r1Target = 0.80f - phase1 * 0.12f;
                float r1Thick = 0.085f + 0.105f * arc1;
                float band1 = Mathf.Clamp01(1f - Mathf.Abs(r - r1Target) / Mathf.Max(0.02f, r1Thick)) * arc1;

                // 副交错中风带（与主风带错开 180°，形成双龙盘旋立体感）
                float phase2 = Mathf.Repeat(phase1 + 0.50f, 1f);
                float arc2 = SmoothRange(0.01f, 0.12f, phase2) * (1f - SmoothRange(0.42f, 0.82f, phase2));
                float r2Target = 0.58f - phase2 * 0.14f;
                float r2Thick = 0.070f + 0.085f * arc2;
                float band2 = Mathf.Clamp01(1f - Mathf.Abs(r - r2Target) / Mathf.Max(0.02f, r2Thick)) * arc2 * 0.92f;

                // 内层高速核心涡带
                float phase3 = Mathf.Repeat(phase1 * 2f + 0.25f, 1f);
                float arc3 = SmoothRange(0.03f, 0.18f, phase3) * (1f - SmoothRange(0.50f, 0.90f, phase3));
                float band3 = Mathf.Clamp01(1f - Mathf.Abs(r - 0.34f) / 0.065f) * arc3 * 0.80f;

                float e = Mathf.Clamp01(Mathf.Max(band1, Mathf.Max(band2, band3)));
                if (e <= 0.03f) continue;

                float alpha = SmoothRange(0.06f, 0.36f, e);
                float core = SmoothRange(0.52f, 0.88f, e);
                px[y * w + x] = new Color32(255, (byte)(core * 255), (byte)(core * 255), (byte)(alpha * 255));
            }
        }

        static void BuildShockWave(Color32[] px, int w, int h)
        {
            // 柔和克制的单层羽化气浪微晕（彻底淘汰生硬难看的白色双圈框！）
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                if (r > 0.98f || r < 0.45f) continue;

                float band = Mathf.Clamp01(1f - Mathf.Abs(r - 0.80f) / 0.16f);
                if (band <= 0.02f) continue;

                float alpha = SmoothRange(0.05f, 0.75f, band) * 0.72f;
                float core = SmoothRange(0.70f, 0.98f, band) * 0.45f;
                px[y * w + x] = new Color32(255, (byte)(core * 255), (byte)(core * 255), (byte)(alpha * 255));
            }
        }

        static void BuildEnergyShard(Color32[] px, int w, int h)
        {
            // 锐利菱形拉长动漫能量飞溅碎屑（带亮白中心，沿 +X 方向拉长）
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                // 头部略宽、尾部细长尖锐
                float ax = nx > 0f ? nx * 1.45f : -nx * 1.02f;
                float d = ax + Mathf.Abs(ny) * 2.75f;
                if (d > 0.98f) continue;
                float alpha = Mathf.Clamp01((0.98f - d) * 8f);
                float core = SmoothRange(0.32f, 0.78f, 1f - d);
                px[y * w + x] = new Color32(255, (byte)(core * 255), (byte)(core * 255), (byte)(alpha * 255));
            }
        }

        static void BuildGroundCrack(Color32[] px, int w, int h)
        {
            // 裂地重斩透视放射地裂纹：深焦黑撕裂边缘 + 内部滚烫白焰发光裂隙（Alpha 材质渲染，质感超真实！）
            float[] dirs = { 0.05f, 0.62f, 1.24f, 1.92f, 2.55f, -0.52f, -1.18f, -1.85f, -2.52f };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                if (r > 0.96f) continue;

                float ang = Mathf.Atan2(ny, nx);
                // 中央砸坑焦痕 + 9 条锯齿闪电状放射裂隙
                float crater = Mathf.Clamp01(1f - r / 0.30f);
                float bestCrack = 0f;
                for (int i = 0; i < dirs.Length; i++)
                {
                    float zig = Mathf.Sin(r * 19f + i * 2.1f) * 0.09f;
                    float da = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, (dirs[i] + zig) * Mathf.Rad2Deg)) * Mathf.Deg2Rad;
                    float arcDist = da * Mathf.Max(0.12f, r);
                    float maxLen = 0.68f + (i % 3) * 0.12f;
                    float lenMask = Mathf.Clamp01((maxLen - r) / 0.25f);
                    float width = Mathf.Lerp(0.065f, 0.012f, r / maxLen);
                    float c = Mathf.Clamp01(1f - arcDist / Mathf.Max(0.008f, width)) * lenMask;
                    if (c > bestCrack) bestCrack = c;
                }

                float mask = Mathf.Max(crater * 0.92f, bestCrack);
                if (mask <= 0.04f) continue;

                float alpha = SmoothRange(0.05f, 0.32f, mask);
                // 外缘焦黑暗影，裂隙核心炙亮白金（渲染时乘以武器/烈焰色！）
                float glow = SmoothRange(0.40f, 0.85f, mask);
                byte rCol = (byte)Mathf.Lerp(26f, 255f, glow);
                byte gCol = (byte)Mathf.Lerp(14f, 245f, glow * glow);
                byte bCol = (byte)Mathf.Lerp(14f, 225f, glow * glow * glow);
                px[y * w + x] = new Color32(rCol, gCol, bCol, (byte)(alpha * 255));
            }
        }

        static void BuildEruptionPillar(Color32[] px, int w, int h)
        {
            // 裂地重斩冲天动漫火焰/能量喷发柱（底部宽亮白核 + 向上翻涌撕裂的 3 股火舌，pivot 在底部 0.06！）
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = y / (h - 1f); // 0 底 -> 1 顶
                // 底部宽、中部收束、顶部拉尖成不规则火舌
                float sway = Mathf.Sin(ny * 10.5f) * 0.10f * ny + Mathf.Sin(ny * 22f) * 0.045f;
                float halfW = Mathf.Lerp(0.76f, 0.06f, Mathf.Pow(ny, 0.72f)) + Mathf.Sin(ny * 17f) * 0.07f * (1f - ny * 0.4f);
                float dist = Mathf.Abs(nx - sway);
                float baseMask = SmoothRange(0f, 0.08f, ny);
                float topMask = Mathf.Clamp01((0.97f - ny) * 14f);
                float mainCol = Mathf.Clamp01(1f - dist / Mathf.Max(0.03f, halfW)) * baseMask * topMask;

                // 两侧伴生副火舌（更有动漫爆发层次！）
                float sideL = Mathf.Clamp01(1f - Mathf.Abs(nx + 0.34f - ny * 0.14f) / Mathf.Max(0.02f, 0.24f * (1f - ny))) * Mathf.Clamp01((0.68f - ny) * 6f) * baseMask;
                float sideR = Mathf.Clamp01(1f - Mathf.Abs(nx - 0.34f + ny * 0.12f) / Mathf.Max(0.02f, 0.24f * (1f - ny))) * Mathf.Clamp01((0.74f - ny) * 6f) * baseMask;

                float e = Mathf.Clamp01(Mathf.Max(mainCol, Mathf.Max(sideL * 0.85f, sideR * 0.85f)));
                if (e <= 0.03f) continue;

                float alpha = SmoothRange(0.08f, 0.46f, e);
                float core = SmoothRange(0.46f, 0.86f, e) * Mathf.Clamp01(1.15f - ny * 0.55f);
                px[y * w + x] = new Color32(255, (byte)(core * 255), (byte)(core * 255), (byte)(alpha * 255));
            }
        }

        static void BuildRockDebris(Color32[] px, int w, int h)
        {
            // 暗黑粗黑描边不规则裂地碎石块（带一丝炽热暗红受光面）
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float ang = Mathf.Atan2(ny, nx);
                float rad = 0.62f + 0.18f * Mathf.Cos(ang * 3f + 0.4f) + 0.10f * Mathf.Sin(ang * 5f);
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float sdf = (r - rad) * 28f;
                if (sdf > 1.5f) continue;
                float light = -nx * 0.55f + ny * 0.65f;
                px[y * w + x] = CelOutline(sdf, 4.2f,
                    new Color(0.28f, 0.24f, 0.22f),
                    new Color(0.56f, 0.42f, 0.34f),
                    new Color(0.14f, 0.11f, 0.10f), light);
            }
        }

        static void BuildLootBeam(Color32[] px, int w, int h)
        {
            // 暗黑刷宝灵魂：从地面向上冲天渐隐的耀眼光柱
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = Mathf.Abs((x / (w - 1f)) * 2f - 1f);
                float ny = y / (h - 1f); // 0 底 -> 1 顶
                float horiz = Mathf.Pow(Mathf.Clamp01(1f - nx), 2.2f);
                float vert = Mathf.Pow(Mathf.Clamp01(1f - ny), 1.35f) * Mathf.Clamp01(ny * 14f);
                float core = Mathf.Pow(Mathf.Clamp01(1f - nx * 2.4f), 2f) * Mathf.Clamp01(1f - ny * 0.85f);
                float a = Mathf.Clamp01(horiz * vert * 0.85f + core * 0.75f);
                byte c = (byte)Mathf.Lerp(210, 255, core);
                px[y * w + x] = new Color32(c, c, c, (byte)(a * 255));
            }
        }

        static void BuildSpark(Color32[] px, int w, int h)
        {
            // 四芒星高光粒子（双通道白芯编码）
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = Mathf.Abs((x / (w - 1f)) * 2f - 1f);
                float ny = Mathf.Abs((y / (h - 1f)) * 2f - 1f);
                float star = Mathf.Clamp01(1f - (nx * 4.2f + ny * 0.9f)) + Mathf.Clamp01(1f - (ny * 4.2f + nx * 0.9f));
                float dot = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny) * 2.2f);
                float a = Mathf.Clamp01(star * 0.85f + dot);
                float core = SmoothRange(0.35f, 0.85f, a);
                px[y * w + x] = new Color32(255, (byte)(core * 255), (byte)(core * 255), (byte)(a * 255));
            }
        }

        // ---- 暗黑厚涂美漫赛璐璐解剖部件绘制工具 ----

        static float SdCapsule(Vector2 p, Vector2 a, Vector2 b, float rA, float rB)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
            float r = Mathf.Lerp(rA, rB, h);
            return (pa - ba * h).magnitude - r;
        }

        static Color32 CelOutline(float sdf, float outlineW, Color baseCol, Color hiCol, Color shCol, float lightDot, bool rimOutline = true)
        {
            float a = Mathf.Clamp01(1f - sdf * 0.85f);
            if (a <= 0.01f) return new Color32(0, 0, 0, 0);
            Color outlineCol = new Color(0.10f, 0.055f, 0.045f, 1f); // 暖深棕黑粗描边，匹配 AI 装备风格
            if (rimOutline && sdf > -outlineW)
            {
                float edgeT = Mathf.Clamp01((-sdf) / outlineW);
                Color c = Color.Lerp(outlineCol, baseCol, Mathf.SmoothStep(0.65f, 1f, edgeT));
                return new Color32((byte)(c.r * 255), (byte)(c.g * 255), (byte)(c.b * 255), (byte)(a * 255));
            }
            // 三段式厚涂赛璐璐明暗
            Color shaded = lightDot > 0.28f
                ? Color.Lerp(baseCol, hiCol, Mathf.Clamp01((lightDot - 0.28f) * 1.8f))
                : Color.Lerp(shCol, baseCol, Mathf.Clamp01((lightDot + 0.55f) * 1.2f));
            return new Color32((byte)(shaded.r * 255), (byte)(shaded.g * 255), (byte)(shaded.b * 255), (byte)(a * 255));
        }

        static void BuildHeroUnderTorso(Color32[] px, int w, int h)
        {
            // 穿胸甲时的暗黑锁甲内衬躯干（覆盖脖颈、腋下、腰部，无截断肉色腿/臂穿帮）
            Color baseC = new Color(0.24f, 0.22f, 0.26f);
            Color hiC = new Color(0.38f, 0.36f, 0.42f);
            Color shC = new Color(0.13f, 0.11f, 0.15f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x - w * 0.5f, y - h * 0.5f);
                float body = SdCapsule(p, new Vector2(0f, 24f), new Vector2(0f, -26f), 42f, 34f);
                float neck = SdCapsule(p, new Vector2(0f, 32f), new Vector2(0f, 52f), 19f, 16f);
                float d = Mathf.Min(body, neck);
                float light = (-p.x / 46f) * 0.65f + (p.y / 60f) * 0.35f;
                // 细腻锁甲网格纹理
                float mail = (((x / 4 + y / 4) & 1) == 0 ? 0.04f : -0.04f);
                px[y * w + x] = CelOutline(d, 5.2f, baseC + new Color(mail, mail, mail), hiC, shC, light);
            }
        }

        static void BuildHeroPelvisSkirt(Color32[] px, int w, int h)
        {
            // 武侠玄墨劲装战裤 + 朱红暗革腰带 + 鎏金方扣（与东方水墨少侠交领武服 100% 血肉相连！）
            Color clothBase = new Color(0.18f, 0.19f, 0.22f);
            Color clothHi = new Color(0.32f, 0.34f, 0.39f);
            Color clothSh = new Color(0.09f, 0.09f, 0.12f);
            Color beltBase = new Color(0.58f, 0.16f, 0.13f);
            Color beltHi = new Color(0.78f, 0.26f, 0.20f);
            Color beltSh = new Color(0.32f, 0.08f, 0.07f);
            Color goldBase = new Color(0.84f, 0.64f, 0.24f);
            Color goldHi = new Color(1.00f, 0.90f, 0.55f);
            Color goldSh = new Color(0.48f, 0.32f, 0.10f);

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float cx = x - w * 0.5f;
                float cy = y - h * 0.55f;
                // 上窄下微张的厚实护胯战裙/暗黑短战裤轮廓
                float halfW = Mathf.Lerp(56f, 48f, Mathf.Clamp01((cy + 34f) / 64f));
                float arch = Mathf.Max(0f, 8f - Mathf.Abs(cx) * 0.22f); // 裆底自然微弧
                float dx = Mathf.Abs(cx) - halfW;
                float dyTop = cy - 28f;
                float dyBot = (-30f + arch) - cy;
                float boxD = Mathf.Max(dx, Mathf.Max(dyTop, dyBot));
                // 圆角柔化
                float roundD = Mathf.Sqrt(Mathf.Pow(Mathf.Max(dx, 0f), 2f) + Mathf.Pow(Mathf.Max(Mathf.Max(dyTop, dyBot), 0f), 2f))
                             + Mathf.Min(0f, boxD) - 10f;
                if (roundD > 1.5f) continue;

                float light = (-cx / 58f) * 0.55f + (cy / 42f) * 0.45f;
                // 战裙竖向布褶阴影
                float fold = Mathf.Sin(cx * 0.16f) * 0.14f;

                // 腰带区域 (cy ∈ [6, 25])
                bool isBelt = cy > 5f && cy < 26f && roundD < -4f;
                // 中央略偏右的金属方扣（适配 3/4 朝右）
                float bx = cx - 7f, by = cy - 15.5f;
                bool isBuckleOuter = Mathf.Abs(bx) < 14f && Mathf.Abs(by) < 12f && roundD < -3f;
                bool isBuckleHole = Mathf.Abs(bx) < 6f && Mathf.Abs(by) < 5f;
                // 下摆厚皮滚边
                bool isTrim = cy < -18f + arch && roundD < -4f;

                if (isBuckleOuter && !isBuckleHole)
                {
                    bool buckleEdge = Mathf.Abs(bx) > 11.5f || Mathf.Abs(by) > 9.5f || (Mathf.Abs(bx) < 8f && Mathf.Abs(by) < 7f);
                    if (buckleEdge)
                        px[y * w + x] = new Color32(26, 14, 11, 255);
                    else
                        px[y * w + x] = CelOutline(-10f, 1f, goldBase, goldHi, goldSh, light + 0.25f, false);
                }
                else if (isBelt)
                {
                    bool beltLine = cy < 8.5f || cy > 22.8f;
                    if (beltLine)
                        px[y * w + x] = new Color32(26, 14, 11, 255);
                    else
                        px[y * w + x] = CelOutline(roundD, 5.2f, beltBase, beltHi, beltSh, light + 0.1f);
                }
                else if (isTrim)
                {
                    bool trimLine = cy > -20.5f + arch;
                    if (trimLine)
                        px[y * w + x] = new Color32(26, 14, 11, 255);
                    else
                        px[y * w + x] = CelOutline(roundD, 5.2f, beltBase * 0.85f, beltHi * 0.85f, beltSh, light);
                }
                else
                {
                    px[y * w + x] = CelOutline(roundD, 5.2f, clothBase, clothHi, clothSh, light + fold);
                }
            }
        }

        static void BuildHeroThigh(Color32[] px, int w, int h)
        {
            // 暗黑贴身皮裤大腿 + 底部圆润金属/厚皮护膝盖（pivot = (0.5, 0.82) 在髋关节中心，下端在膝关节中心！）
            Vector2 a = new Vector2(w * 0.5f, h * 0.82f); // 髋关节中心
            Vector2 b = new Vector2(w * 0.5f, h * 0.24f); // 膝关节中心（长 0.58 * 192 = 111px ≈ 0.435 单位，配合缩放精准匹配 L1！）
            Color baseC = new Color(0.24f, 0.22f, 0.27f);
            Color hiC = new Color(0.39f, 0.37f, 0.45f);
            Color shC = new Color(0.12f, 0.11f, 0.15f);
            Color kneeBase = new Color(0.36f, 0.26f, 0.20f);
            Color kneeHi = new Color(0.55f, 0.42f, 0.32f);
            Color kneeSh = new Color(0.20f, 0.13f, 0.09f);

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x, y);
                float d = SdCapsule(p, a, b, 27f, 22f);
                if (d > 1.5f) continue;

                float nx = (x - w * 0.5f) / 28f;
                float ny = (y - h * 0.5f) / 60f;
                float light = -nx * 0.72f + ny * 0.22f;
                // 膝关节护膝圆片（位于底部 b 略偏右前）
                float kneeDist = (p - (b + new Vector2(5f, 4f))).magnitude;
                bool isKneePad = kneeDist < 17f && d < -4.5f;
                if (isKneePad)
                {
                    if (kneeDist > 14f)
                        px[y * w + x] = new Color32(26, 14, 11, 255);
                    else
                        px[y * w + x] = CelOutline(-10f, 1f, kneeBase, kneeHi, kneeSh, light + 0.22f, false);
                }
                else
                {
                    // 顶部髋帽隐藏描边避免接裆处生硬黑圈；两侧及底部完整粗黑描边
                    bool rim = y < a.y + 4f;
                    px[y * w + x] = CelOutline(d, 5.2f, baseC, hiC, shC, light, rim);
                }
            }
        }

        static void BuildHeroShin(Color32[] px, int w, int h)
        {
            // 暗黑绑腿小腿过渡段（pivot = (0.5, 0.82) 在膝关节中心，无缝咬合大腿底部，下端插进战靴靴筒！）
            Vector2 a = new Vector2(w * 0.5f, h * 0.82f); // 膝关节中心
            Vector2 b = new Vector2(w * 0.5f, h * 0.24f); // 脚踝中心
            Color baseC = new Color(0.29f, 0.24f, 0.22f);
            Color hiC = new Color(0.45f, 0.38f, 0.34f);
            Color shC = new Color(0.15f, 0.12f, 0.11f);

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x, y);
                float d = SdCapsule(p, a, b, 21f, 17f);
                if (d > 1.5f) continue;

                float nx = (x - w * 0.5f) / 22f;
                float light = -nx * 0.72f + ((y - h * 0.5f) / 60f) * 0.18f;
                // 绑腿交叉暗纹
                float wrap = Mathf.Sin((y * 0.28f) + (x * 0.08f)) > 0.72f ? -0.25f : 0f;
                // 膝盖顶帽圆滑过渡（无顶部黑线，仅保留两侧与下端描边）
                bool rim = y < a.y - 2f;
                px[y * w + x] = CelOutline(d, 5.0f, baseC, hiC, shC, light + wrap, rim);
            }
        }

        static void BuildHeroUpperArm(Color32[] px, int w, int h)
        {
            // 暗黑锁甲布袖上臂（pivot = (0.5, 0.82) 在肩关节，下端在肘关节）
            Vector2 a = new Vector2(w * 0.5f, h * 0.82f);
            Vector2 b = new Vector2(w * 0.5f, h * 0.24f);
            Color baseC = new Color(0.26f, 0.24f, 0.30f);
            Color hiC = new Color(0.42f, 0.39f, 0.48f);
            Color shC = new Color(0.14f, 0.12f, 0.18f);

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x, y);
                float d = SdCapsule(p, a, b, 20f, 17f);
                if (d > 1.5f) continue;
                float nx = (x - w * 0.5f) / 22f;
                float light = -nx * 0.72f + ((y - h * 0.5f) / 55f) * 0.2f;
                px[y * w + x] = CelOutline(d, 4.8f, baseC, hiC, shC, light);
            }
        }

        static void BuildHeroForearm(Color32[] px, int w, int h)
        {
            // 暗黑皮护腕前臂 + 底部紧握肉色/皮手套拳头（pivot = (0.5, 0.82) 在肘关节，底部在手掌中心！）
            Vector2 a = new Vector2(w * 0.5f, h * 0.82f); // 肘关节
            Vector2 b = new Vector2(w * 0.5f, h * 0.24f); // 手掌中心
            Color sleeveBase = new Color(0.36f, 0.25f, 0.18f);
            Color sleeveHi = new Color(0.54f, 0.38f, 0.27f);
            Color sleeveSh = new Color(0.19f, 0.12f, 0.08f);
            Color fistBase = new Color(0.86f, 0.66f, 0.53f); // 与 hero_head 皮肤完全一致！
            Color fistHi = new Color(0.97f, 0.82f, 0.70f);
            Color fistSh = new Color(0.62f, 0.42f, 0.32f);

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x, y);
                float armD = SdCapsule(p, a, b + new Vector2(0f, 10f), 17f, 15f);
                float fistD = (p - (b - new Vector2(0f, 4f))).magnitude - 18f;
                float d = Mathf.Min(armD, fistD);
                if (d > 1.5f) continue;

                float nx = (x - w * 0.5f) / 22f;
                float light = -nx * 0.70f + ((y - h * 0.5f) / 55f) * 0.25f;
                bool isFist = y < b.y + 10f;
                bool rim = y < a.y - 2f;
                if (isFist)
                {
                    // 手腕皮带分界线
                    if (Mathf.Abs(y - (b.y + 9f)) < 2.2f && d < -3.5f)
                        px[y * w + x] = new Color32(26, 14, 11, 255);
                    else
                        px[y * w + x] = CelOutline(d, 4.8f, fistBase, fistHi, fistSh, light, true);
                }
                else
                {
                    px[y * w + x] = CelOutline(d, 4.8f, sleeveBase, sleeveHi, sleeveSh, light, rim);
                }
            }
        }
    }
}
