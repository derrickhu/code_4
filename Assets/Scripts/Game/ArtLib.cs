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
        static Font _fontNumber;
        static Material _equipMatTemplate;

        public static Font FontBold => _fontBold ??= LoadFont("Fonts/Bold");
        public static Font FontHeavy => _fontHeavy ??= LoadFont("Fonts/Heavy");
        public static Font FontNumber => _fontNumber ??= LoadFont("Fonts/Number");

        static Font LoadFont(string path)
        {
            var f = Resources.Load<Font>(path);
            if (f != null) return f;
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public static Material CreateEquipMaterial()
        {
            if (_equipMatTemplate == null)
            {
                var sh = Shader.Find("ShadowForge/EquipSprite") ?? Shader.Find("Sprites/Default");
                _equipMatTemplate = new Material(sh);
            }
            return new Material(_equipMatTemplate);
        }

        public static Sprite Load(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            if (_cache.TryGetValue(key, out var sp)) return sp;
            sp = Resources.Load<Sprite>("Art/" + key);
            _cache[key] = sp;
            return sp;
        }

        public static Sprite WhiteRect => GetProc("proc_white", 16, 16, 16f, BuildSolid);
        public static Sprite RoundedBox => GetProc("proc_round", 64, 64, 64f, BuildRoundedBox, new Vector4(18, 18, 18, 18));
        public static Sprite CircleSoft => GetProc("proc_circle_soft", 128, 128, 128f, BuildSoftCircle);
        public static Sprite CircleRing => GetProc("proc_circle_ring", 128, 128, 128f, BuildRing);
        public static Sprite ShadowOval => GetProc("proc_shadow", 128, 64, 128f, BuildShadowOval);
        public static Sprite SlashArc => GetProc("proc_slash_arc", 256, 256, 128f, BuildSlashArc);
        public static Sprite WhirlRing => GetProc("proc_whirl_ring", 256, 256, 128f, BuildWhirlRing);
        public static Sprite ShockWave => GetProc("proc_shockwave", 256, 128, 128f, BuildShockWave);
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

        static void BuildSlashArc(Color32[] px, int w, int h)
        {
            // 锐利宽幅月牙剑气（右半圆弧，外缘高亮白芯+内缘渐隐拖尾）
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float ang = Mathf.Atan2(ny, nx); // -PI..PI，右侧为 0
                float angSpan = Mathf.Clamp01(1f - Mathf.Abs(ang) / 1.95f);
                float thickness = 0.24f + 0.24f * Mathf.Pow(angSpan, 0.7f);
                float outer = 0.94f;
                float inner = outer - thickness;
                if (r < inner || r > outer || angSpan <= 0.01f) continue;

                float t = (r - inner) / thickness; // 0 内 -> 1 外刃
                float blade = Mathf.Pow(t, 0.65f) * Mathf.Clamp01((outer - r) * 16f);
                float alpha = blade * Mathf.Pow(angSpan, 0.65f);
                float core = Mathf.Pow(t, 3.0f);
                byte v = (byte)Mathf.Clamp(Mathf.Lerp(215f, 255f, core), 0, 255);
                px[y * w + x] = new Color32(v, v, 255, (byte)(Mathf.Clamp01(alpha * 1.35f) * 255));
            }
        }

        static void BuildWhirlRing(Color32[] px, int w, int h)
        {
            // 360° 双重旋转风刃气环
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                if (r < 0.25f || r > 0.98f) continue;
                float ang = Mathf.Atan2(ny, nx);
                float spiral1 = Mathf.Sin(ang * 3f - r * 7.5f) * 0.5f + 0.5f;
                float band = Mathf.Clamp01(1f - Mathf.Abs(r - 0.76f) / 0.24f);
                float band2 = Mathf.Clamp01(1f - Mathf.Abs(r - 0.48f) / 0.16f) * 0.65f;
                float a = Mathf.Clamp01((band + band2) * (0.45f + 0.55f * spiral1));
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        }

        static void BuildShockWave(Color32[] px, int w, int h)
        {
            // 裂地斩扇形冲击波
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = (x / (w - 1f)) * 2f - 1f;
                float ny = (y / (h - 1f)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(r - 0.78f) / 0.22f);
                float core = Mathf.Clamp01(1f - r) * 0.55f;
                float a = Mathf.Clamp01(Mathf.Max(rim, core));
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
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
            // 四芒星高光粒子
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float nx = Mathf.Abs((x / (w - 1f)) * 2f - 1f);
                float ny = Mathf.Abs((y / (h - 1f)) * 2f - 1f);
                float star = Mathf.Clamp01(1f - (nx * 4.2f + ny * 0.9f)) + Mathf.Clamp01(1f - (ny * 4.2f + nx * 0.9f));
                float dot = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny) * 2.2f);
                float a = Mathf.Clamp01(star * 0.85f + dot);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255));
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
            // 暗黑重甲战裤 + 厚皮腰带 + 暗金金属方扣 + 护胯战裙下摆（完美连接胸甲与双大腿，零透风！）
            Color clothBase = new Color(0.22f, 0.21f, 0.25f);
            Color clothHi = new Color(0.36f, 0.35f, 0.41f);
            Color clothSh = new Color(0.11f, 0.10f, 0.14f);
            Color beltBase = new Color(0.42f, 0.25f, 0.14f);
            Color beltHi = new Color(0.60f, 0.38f, 0.22f);
            Color beltSh = new Color(0.24f, 0.13f, 0.07f);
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
