using UnityEngine;

namespace ShadowForge
{
    /// <summary>
    /// 商业级 3D 透视多层 GPU 龙卷风系统（「墨火旋风」三色冷暖撞色设计）：
    /// 1) 打破单色块的平面感，按武器阶位提供专属「玄墨冷底 + 高饱和主气旋 + 异色温炽焰对比辅刃 + 冰白刃锋」四色设计盘；
    /// 2) 层叠波浪鼓包倒圆锥漏斗体（后半壳深水墨压底 + 前后半壳冷暖流火主漏斗，左右极边缘柔滑羽化无直线斜边）；
    /// 3) 4 道双色冷暖交缠离心外甩大风刃（2 道冷锋主斩弯钩 + 2 道炽金朱砂火刃丝带反向错相缠绕）；
    /// 4) 贴地高速旋转能量气旋底环(-14)，全程复用预分配网格缓冲，零 GC。
    /// </summary>
    internal sealed class WhirlSilhouette : MonoBehaviour
    {
        const int HalfCols = 32;
        const int FunnelRows = 14;
        const int FunnelVerts = (HalfCols + 1) * (FunnelRows + 1);

        const int WhipCount = 4;
        const int WhipSegs = 28;

        const int GroundCols = 40;
        const int GroundVerts = (GroundCols + 1) * 2;

        const float CenterOffsetX = 0.22f;

        static readonly int PropColor = Shader.PropertyToID("_Color");
        static readonly int PropAccentColor = Shader.PropertyToID("_AccentColor");
        static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        static readonly int PropDeepColor = Shader.PropertyToID("_DeepColor");
        static readonly int PropPhase = Shader.PropertyToID("_Phase");
        static readonly int PropPower = Shader.PropertyToID("_Power");

        public struct WhirlPalette
        {
            public Color Deep;
            public Color Main;
            public Color Accent;
            public Color Core;
        }

        public static WhirlPalette GetPalette(int weaponTier)
        {
            switch (weaponTier)
            {
                case 5: // 太古星穹：星夜深靛 + 太古神紫 + 圣耀鎏金撞色
                    return new WhirlPalette
                    {
                        Deep = ArtLib.Hex("150B30"),
                        Main = ArtLib.Hex("C24BFF"),
                        Accent = ArtLib.Hex("FFC634"),
                        Core = ArtLib.Hex("FFFDF2")
                    };
                case 4: // 焚天赤焰：焦黑曜红 + 熔岩朱砂 + 鎏金白热撞色
                    return new WhirlPalette
                    {
                        Deep = ArtLib.Hex("2E0A08"),
                        Main = ArtLib.Hex("FF460E"),
                        Accent = ArtLib.Hex("FFD438"),
                        Core = ArtLib.Hex("FFFCE8")
                    };
                case 3: // 幽冥紫雷：玄紫深墨 + 霓虹紫芒 + 电光冰青冷电撞色
                    return new WhirlPalette
                    {
                        Deep = ArtLib.Hex("190B34"),
                        Main = ArtLib.Hex("A83CFF"),
                        Accent = ArtLib.Hex("12EEFF"),
                        Core = ArtLib.Hex("F6F2FF")
                    };
                case 1: // 翠风丹火：深松青墨 + 碧玉疾风 + 丹金暖焰撞色
                    return new WhirlPalette
                    {
                        Deep = ArtLib.Hex("0B2922"),
                        Main = ArtLib.Hex("16E688"),
                        Accent = ArtLib.Hex("FF8818"),
                        Core = ArtLib.Hex("F8FFF4")
                    };
                default: // T0/T2 墨火青风：玄靛水墨底 + 琉璃电青主涡 + 炽金朱砂火刃（经典蓝橙冷暖互补！）
                    return new WhirlPalette
                    {
                        Deep = ArtLib.Hex("0B1E38"),
                        Main = ArtLib.Hex("0CD8F4"),
                        Accent = ArtLib.Hex("FF6E16"),
                        Core = ArtLib.Hex("FFFDF2")
                    };
            }
        }

        struct LayerMesh
        {
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public Material Mat;
            public Vector3[] Pos;
            public Vector2[] Uv;
            public Color32[] Col;
        }

        Mesh _backFunnelMesh, _frontFunnelMesh;
        readonly Vector3[] _backPos = new Vector3[FunnelVerts];
        readonly Vector2[] _backUv = new Vector2[FunnelVerts];
        readonly Color32[] _backCol = new Color32[FunnelVerts];
        readonly Vector3[] _frontPos = new Vector3[FunnelVerts];
        readonly Vector2[] _frontUv = new Vector2[FunnelVerts];
        readonly Color32[] _frontCol = new Color32[FunnelVerts];

        MeshRenderer _inkBackR;
        MeshRenderer _energyBackR, _energyFrontR;
        Material _inkMat, _energyMat;

        LayerMesh _whipBack, _whipFront;
        Material _whipMat;

        LayerMesh _groundRing;
        Material _groundMat;

        bool _visible;

        public static WhirlSilhouette Create(Transform root)
        {
            var go = new GameObject("WhirlVortexRig");
            go.transform.SetParent(root, false);
            var v = go.AddComponent<WhirlSilhouette>();
            v.BuildAll();
            return v;
        }

        void BuildAll()
        {
            _inkMat = ArtLib.CreateWhirlVortexMaterial(0, false);
            _energyMat = ArtLib.CreateWhirlVortexMaterial(1, false);
            _whipMat = ArtLib.CreateWhirlVortexMaterial(2, false);
            _groundMat = ArtLib.CreateWhirlVortexMaterial(1, false);

            _backFunnelMesh = CreateFunnelMesh("WhirlFunnelBack", _backPos, _backUv, _backCol);
            _frontFunnelMesh = CreateFunnelMesh("WhirlFunnelFront", _frontPos, _frontUv, _frontCol);

            // 深玄墨底韵仅放在后半壳(-13)：在浅冷宣纸远山上立住骨法对比，同时让主角正面清澈透亮！
            _inkBackR = AttachRenderer("InkUnderlayBack", _backFunnelMesh, _inkMat, -13);

            // 高能冷暖流火主漏斗（后半壳 -11，前半壳 +36）
            _energyBackR = AttachRenderer("EnergyFunnelBack", _backFunnelMesh, _energyMat, -11);
            _energyFrontR = AttachRenderer("EnergyFunnelFront", _frontFunnelMesh, _energyMat, 36);

            // 4 道冷暖双色交缠外甩大风刃（后层 -10，前层 +38）
            _whipBack = CreateStripLayer("WhipRibbonsBack", WhipCount, WhipSegs, _whipMat, -10);
            _whipFront = CreateStripLayer("WhipRibbonsFront", WhipCount, WhipSegs, _whipMat, 38);

            // 贴地高速能量气旋底环（-14）
            _groundRing = CreateGroundRingLayer("GroundVortexRing", _groundMat, -14);

            SetRenderersEnabled(false);
        }

        Mesh CreateFunnelMesh(string name, Vector3[] pos, Vector2[] uv, Color32[] col)
        {
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.vertices = pos;
            mesh.uv = uv;
            mesh.colors32 = col;
            int[] idx = new int[HalfCols * FunnelRows * 6];
            int n = 0;
            for (int r = 0; r < FunnelRows; r++)
            {
                for (int c = 0; c < HalfCols; c++)
                {
                    int k = r * (HalfCols + 1) + c;
                    int next = k + (HalfCols + 1);
                    idx[n++] = k; idx[n++] = next; idx[n++] = k + 1;
                    idx[n++] = k + 1; idx[n++] = next; idx[n++] = next + 1;
                }
            }
            mesh.triangles = idx;
            mesh.bounds = new Bounds(new Vector3(CenterOffsetX, 1.0f, 0f), new Vector3(6.4f, 3.8f, 1f));
            return mesh;
        }

        MeshRenderer AttachRenderer(string name, Mesh mesh, Material mat, int sortingOrder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.sortingOrder = sortingOrder;
            return r;
        }

        LayerMesh CreateStripLayer(string name, int count, int segs, Material mat, int sortingOrder)
        {
            int vertCount = count * (segs + 1) * 2;
            var lm = new LayerMesh
            {
                Pos = new Vector3[vertCount],
                Uv = new Vector2[vertCount],
                Col = new Color32[vertCount],
                Mat = mat
            };
            lm.Mesh = new Mesh { name = name };
            lm.Mesh.MarkDynamic();
            lm.Mesh.vertices = lm.Pos;
            lm.Mesh.uv = lm.Uv;
            lm.Mesh.colors32 = lm.Col;
            int[] idx = new int[count * segs * 6];
            int n = 0;
            for (int w = 0; w < count; w++)
            {
                int baseV = w * (segs + 1) * 2;
                for (int s = 0; s < segs; s++)
                {
                    int k = baseV + s * 2;
                    idx[n++] = k; idx[n++] = k + 2; idx[n++] = k + 1;
                    idx[n++] = k + 1; idx[n++] = k + 2; idx[n++] = k + 3;
                }
            }
            lm.Mesh.triangles = idx;
            lm.Mesh.bounds = new Bounds(new Vector3(CenterOffsetX, 1.1f, 0f), new Vector3(7.0f, 4.0f, 1f));
            lm.Renderer = AttachRenderer(name, lm.Mesh, mat, sortingOrder);
            return lm;
        }

        LayerMesh CreateGroundRingLayer(string name, Material mat, int sortingOrder)
        {
            var lm = new LayerMesh
            {
                Pos = new Vector3[GroundVerts],
                Uv = new Vector2[GroundVerts],
                Col = new Color32[GroundVerts],
                Mat = mat
            };
            lm.Mesh = new Mesh { name = name };
            lm.Mesh.MarkDynamic();
            lm.Mesh.vertices = lm.Pos;
            lm.Mesh.uv = lm.Uv;
            lm.Mesh.colors32 = lm.Col;
            int[] idx = new int[GroundCols * 6];
            int n = 0;
            for (int c = 0; c < GroundCols; c++)
            {
                int k = c * 2;
                idx[n++] = k; idx[n++] = k + 2; idx[n++] = k + 1;
                idx[n++] = k + 1; idx[n++] = k + 2; idx[n++] = k + 3;
            }
            lm.Mesh.triangles = idx;
            lm.Mesh.bounds = new Bounds(new Vector3(CenterOffsetX, 0.1f, 0f), new Vector3(4.8f, 1.5f, 1f));
            lm.Renderer = AttachRenderer(name, lm.Mesh, mat, sortingOrder);
            return lm;
        }

        void SetRenderersEnabled(bool on)
        {
            _visible = on;
            if (_inkBackR != null) _inkBackR.enabled = on;
            if (_energyBackR != null) _energyBackR.enabled = on;
            if (_energyFrontR != null) _energyFrontR.enabled = on;
            if (_whipBack.Renderer != null) _whipBack.Renderer.enabled = on;
            if (_whipFront.Renderer != null) _whipFront.Renderer.enabled = on;
            if (_groundRing.Renderer != null) _groundRing.Renderer.enabled = on;
        }

        public void Sample(float phase, float power, int weaponTier)
        {
            bool shouldShow = power > 0.006f;
            if (shouldShow != _visible) SetRenderersEnabled(shouldShow);
            if (!shouldShow) return;

            var pal = GetPalette(weaponTier);
            ApplyMaterialParams(_inkMat, pal, phase, power);
            ApplyMaterialParams(_energyMat, pal, phase, power);
            ApplyMaterialParams(_whipMat, pal, phase, power);
            ApplyMaterialParams(_groundMat, pal, phase * 1.35f, power * 0.90f);

            float expand = 0.36f + 0.64f * Mathf.SmoothStep(0f, 1f, power);
            float heightScale = 0.50f + 0.50f * Mathf.SmoothStep(0f, 1f, power);

            UpdateFunnelHalf(false, phase, power, expand, heightScale, _backFunnelMesh, _backPos, _backUv, _backCol);
            UpdateFunnelHalf(true, phase, power, expand, heightScale, _frontFunnelMesh, _frontPos, _frontUv, _frontCol);
            UpdateWhipRibbons(phase, power, expand, heightScale);
            UpdateGroundRing(phase, power, expand);
        }

        static void ApplyMaterialParams(Material mat, WhirlPalette pal, float phase, float power)
        {
            if (mat == null) return;
            mat.SetColor(PropColor, pal.Main);
            mat.SetColor(PropAccentColor, pal.Accent);
            mat.SetColor(PropCoreColor, pal.Core);
            mat.SetColor(PropDeepColor, pal.Deep);
            mat.SetFloat(PropPhase, phase);
            mat.SetFloat(PropPower, power);
        }

        static void UpdateFunnelHalf(bool front, float phase, float power, float expand, float heightScale,
            Mesh mesh, Vector3[] pos, Vector2[] uv, Color32[] col)
        {
            const float BaseY = 0.04f;
            const float TopY = 1.94f;
            int k = 0;

            for (int r = 0; r <= FunnelRows; r++)
            {
                float vf = r / (float)FunnelRows;
                float tierWave = 1f + 0.14f * Mathf.Sin((vf * 3.8f - phase * 0.32f) * Mathf.PI * 2f) * Mathf.Sin(vf * Mathf.PI);
                float flare = (0.46f + 1.18f * Mathf.Pow(vf, 0.68f)) * tierWave;
                float radius = flare * expand;

                float swayX = CenterOffsetX + Mathf.Sin(phase * 0.90f + vf * 4.2f) * (0.05f + 0.16f * vf) * power + vf * 0.12f;
                float baseRowY = Mathf.Lerp(BaseY, TopY, vf) * heightScale;

                for (int c = 0; c <= HalfCols; c++)
                {
                    float cf = c / (float)HalfCols;
                    float angle = Mathf.PI * (cf + (front ? 0f : 1f));
                    float cs = Mathf.Cos(angle);
                    float sn = Mathf.Sin(angle);

                    float waveR = 1f + (0.06f + 0.08f * vf) * Mathf.Sin(angle * 2f - phase * 1.25f + vf * 3.6f);
                    float waveY = 0.09f * vf * Mathf.Sin(angle * 3f - phase * 1.45f);

                    float x = swayX + cs * radius * waveR;
                    float y = baseRowY - sn * radius * 0.22f + waveY;

                    pos[k] = new Vector3(x, y, 0f);
                    uv[k] = new Vector2(front ? cf * 0.5f : 0.5f + cf * 0.5f, vf);

                    float limbSoft = Mathf.Pow(Mathf.Sin(cf * Mathf.PI), 0.32f);
                    float a = (front ? 0.88f : 0.96f) * Mathf.Lerp(0.18f, 1f, limbSoft);

                    if (front)
                    {
                        float centerHeroMask = Mathf.Clamp01(sn) * Mathf.Sin(vf * Mathf.PI);
                        a *= (1f - 0.44f * centerHeroMask);
                    }

                    byte ab = (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255);
                    col[k] = new Color32(255, 255, 255, ab);
                    k++;
                }
            }

            mesh.vertices = pos;
            mesh.uv = uv;
            mesh.colors32 = col;
        }

        void UpdateWhipRibbons(float phase, float power, float expand, float heightScale)
        {
            // 4 道双色冷暖交缠离心大风刃（r=0 为冷锋主刃，r=255 为炽焰对比副火刃！）：
            // 0 = 下腰炽焰火蛇（暖焰点睛，勾勒底盘张力！）
            // 1 = 中腰冷锋主横斩风刃（宽厚霸气，横扫劈入敌群！）
            // 2 = 上腰炽金流火丝带（高对比暖色穿插，与冷青风暴强烈撞色！）
            // 3 = 顶冠冲天冷青龙卷风大弯钩（最高处甩出标志性弯月风尾！）
            for (int w = 0; w < WhipCount; w++)
            {
                bool isMain = (w == 1 || w == 3);
                byte accentFlag = isMain ? (byte)0 : (byte)255;

                float hNorm = w == 0 ? 0.24f : w == 1 ? 0.54f : w == 2 ? 0.76f : 0.93f;
                float baseY = Mathf.Lerp(0.16f, 1.88f, hNorm) * heightScale;
                float baseR = (w == 0 ? 1.02f : w == 1 ? 1.40f : w == 2 ? 1.60f : 1.66f) * expand;
                float whipOutR = (w == 0 ? 0.44f : w == 1 ? 0.62f : w == 2 ? 0.58f : 0.72f) * expand;
                float halfW = (w == 0 ? 0.13f : w == 1 ? 0.23f : w == 2 ? 0.15f : 0.25f) * (0.55f + 0.45f * power);
                float arcLen = isMain ? 4.15f : 3.55f;
                // 暖焰副刃与冷风主刃错开相位并以略快角速度追逐缠绕！
                float headAngle = phase * (isMain ? (1.12f + w * 0.14f) : (1.36f + w * 0.12f)) + w * 1.85f;
                float tailLiftY = w == 3 ? 0.34f : (w == 2 ? 0.24f : (w == 1 ? 0.16f : 0.12f));

                int baseVert = w * (WhipSegs + 1) * 2;
                for (int s = 0; s <= WhipSegs; s++)
                {
                    float u = s / (float)WhipSegs;
                    float a = headAngle - (1f - u) * arcLen;
                    float sn = Mathf.Sin(a);
                    float cs = Mathf.Cos(a);

                    float tailFactor = Mathf.Pow(1f - u, 1.88f);
                    float r = baseR + whipOutR * tailFactor;
                    float tiltY = tailLiftY * tailFactor * heightScale;

                    float cx = CenterOffsetX + cs * r + hNorm * 0.12f;
                    float cy = baseY - sn * r * 0.22f + tiltY + 0.06f * Mathf.Sin(a * 2f - phase);

                    float widthEnv = Mathf.Sin(Mathf.Pow(u, 0.68f) * Mathf.PI);
                    float wCurr = halfW * (0.10f + 0.96f * widthEnv);

                    float nextA = a + 0.06f;
                    float dx = Mathf.Cos(nextA) * r - cs * r;
                    float dy = -Mathf.Sin(nextA) * r * 0.22f + sn * r * 0.22f;
                    Vector2 dir = new Vector2(dx, dy);
                    if (dir.sqrMagnitude < 1e-5f) dir = Vector2.right;
                    dir.Normalize();
                    Vector2 perp = new Vector2(-dir.y, dir.x);
                    Vector2 thickVec = Vector2.Lerp(perp, Vector2.up, 0.62f).normalized * wCurr;

                    Vector3 pBot = new Vector3(cx - thickVec.x, cy - thickVec.y, 0f);
                    Vector3 pTop = new Vector3(cx + thickVec.x, cy + thickVec.y, 0f);

                    float frontWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.14f, 0.14f, sn));
                    float backWeight = 1f - frontWeight;
                    float tierAlpha = isMain ? 1f : 0.92f;

                    int k = baseVert + s * 2;
                    byte fb = (byte)Mathf.Clamp(Mathf.RoundToInt(frontWeight * tierAlpha * 255f), 0, 255);
                    byte bb = (byte)Mathf.Clamp(Mathf.RoundToInt(backWeight * tierAlpha * 235f), 0, 255);

                    _whipFront.Pos[k] = pBot;
                    _whipFront.Pos[k + 1] = pTop;
                    _whipFront.Uv[k] = new Vector2(u, 0f);
                    _whipFront.Uv[k + 1] = new Vector2(u, 1f);
                    _whipFront.Col[k] = new Color32(accentFlag, 255, 255, fb);
                    _whipFront.Col[k + 1] = new Color32(accentFlag, 255, 255, fb);

                    _whipBack.Pos[k] = pBot;
                    _whipBack.Pos[k + 1] = pTop;
                    _whipBack.Uv[k] = new Vector2(u, 0f);
                    _whipBack.Uv[k + 1] = new Vector2(u, 1f);
                    _whipBack.Col[k] = new Color32(accentFlag, 255, 255, bb);
                    _whipBack.Col[k + 1] = new Color32(accentFlag, 255, 255, bb);
                }
            }

            _whipFront.Mesh.vertices = _whipFront.Pos;
            _whipFront.Mesh.uv = _whipFront.Uv;
            _whipFront.Mesh.colors32 = _whipFront.Col;

            _whipBack.Mesh.vertices = _whipBack.Pos;
            _whipBack.Mesh.uv = _whipBack.Uv;
            _whipBack.Mesh.colors32 = _whipBack.Col;
        }

        void UpdateGroundRing(float phase, float power, float expand)
        {
            float innerR = 0.30f * expand;
            float outerR = 1.62f * expand;
            const float Flatness = 0.25f;
            const float GroundY = 0.06f;

            for (int c = 0; c <= GroundCols; c++)
            {
                float u = c / (float)GroundCols;
                float a = u * Mathf.PI * 2f;
                float cs = Mathf.Cos(a);
                float sn = Mathf.Sin(a);
                float pulse = 1f + 0.09f * Mathf.Sin(a * 3f - phase * 1.9f);

                int k = c * 2;
                _groundRing.Pos[k] = new Vector3(CenterOffsetX + cs * innerR, GroundY - sn * innerR * Flatness, 0f);
                _groundRing.Pos[k + 1] = new Vector3(CenterOffsetX + cs * outerR * pulse, GroundY - sn * outerR * pulse * Flatness, 0f);
                _groundRing.Uv[k] = new Vector2(u, 0.10f);
                _groundRing.Uv[k + 1] = new Vector2(u, 0.95f);
                _groundRing.Col[k] = new Color32(255, 255, 255, 210);
                _groundRing.Col[k + 1] = new Color32(255, 255, 255, 0);
            }

            _groundRing.Mesh.vertices = _groundRing.Pos;
            _groundRing.Mesh.uv = _groundRing.Uv;
            _groundRing.Mesh.colors32 = _groundRing.Col;
        }

        void OnDestroy()
        {
            if (_backFunnelMesh != null) Destroy(_backFunnelMesh);
            if (_frontFunnelMesh != null) Destroy(_frontFunnelMesh);
            if (_whipBack.Mesh != null) Destroy(_whipBack.Mesh);
            if (_whipFront.Mesh != null) Destroy(_whipFront.Mesh);
            if (_groundRing.Mesh != null) Destroy(_groundRing.Mesh);
            if (_inkMat != null) Destroy(_inkMat);
            if (_energyMat != null) Destroy(_energyMat);
            if (_whipMat != null) Destroy(_whipMat);
            if (_groundMat != null) Destroy(_groundMat);
        }
    }
}
