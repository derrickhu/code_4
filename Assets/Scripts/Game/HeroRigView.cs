using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShadowForge
{
    public enum HeroAnimState
    {
        Idle,
        Run,
        Attack1,      // 霸王下劈（蓄力后仰 -> 2帧暴劈前扑 -> 滞留重击 -> 反撩扛肩）
        Attack2,      // 疾风上挑（压低沉剑 -> 逆撩上挑 -> 翻腕扛肩）
        Attack3,      // 跨步重劈（深拉蓄力 -> 大箭步重砸 -> 震地回肩）
        Whirlwind,    // 旋风斩（扎稳宽马步压低重心 + 3 层叠合风暴气环）
        EarthCleave,  // 裂地重斩（深蹲起跳 -> 双脚离地高举 -> 垂直砸地箭步吃力）
        Hit,
        Die
    }

    /// <summary>
    /// 业界顶级 2D 暗黑战士骨骼控制器（对标《无尽宝藏》《英雄没有闪》Spine 级品质）：
    /// 1. 真实 2-Bone Analytical IK 双腿（髋 -> 大腿皮裤 -> 护膝关节 -> 绑腿小腿 -> 战靴）+ 胯部腰带战裙：
    ///    任意奔跑屈膝、深蹲、大箭步劈砍均 100% 血肉相连、严丝合缝、绝不断开留空！
    /// 2. 物理 Foot-Lock 地面锁定步态：支撑相脚底锁死草皮线且后蹬速度严格等于草皮滚速，零漂浮零滑步。
    /// 3. 真实 2-Bone Analytical IK 双臂（肩 -> 锁甲上臂 -> 肘关节 -> 护腕前臂 + 拳头）：
    ///    跑步时近侧臂真实屈肘冲刺摆臂，里侧臂屈肘稳托肩后巨剑，挥砍时由屈到直鞭打爆发。
    /// 4. 7 大可视部位 0 GC 实时热换装 + 品阶 Sheen 扫光 + 动态手剑一体层级切换 + 3 层旋风风暴环。
    /// </summary>
    public sealed class HeroRigView : MonoBehaviour
    {
        const float HeroScale = 1.14f;
        const float BasePelvisY = 0.49f;
        const float StrideHalf = 0.25f;      // 紧凑有力的 Q 版步幅（全跨距 0.50 局部单位）
        const float GroundFootY = -0.025f;   // 鞋底微咬进草叶 2px，视觉 100% 扎实踩地
        const float AnkleHeight = 0.145f;    // 脚踝关节高于鞋底的高度（深埋于战靴靴筒内部！）
        const float LegL1 = 0.215f;          // 大腿骨长（髋 -> 膝）
        const float LegL2 = 0.205f;          // 小腿骨长（膝 -> 踝）
        const float ArmL1 = 0.195f;          // 上臂骨长（肩 -> 肘）
        const float ArmL2 = 0.195f;          // 前臂骨长（肘 -> 手掌）

        const float ThighSpriteLen = 0.435f; // ArtLib.HeroThigh 原生枢轴到下端长度
        const float ShinSpriteLen = 0.435f;  // ArtLib.HeroShin 原生枢轴到下端长度
        const float UArmSpriteLen = 0.399f;  // ArtLib.HeroUpperArm 原生长度
        const float FArmSpriteLen = 0.417f;  // ArtLib.HeroForearm 原生长度

        const float RestSwordWorldRot = 46f; // 巨剑斜扛肩后上方 (10:30 方向)，绝不穿腿拖地
        static readonly Vector2 HipFarLocal = new Vector2(0.095f, -0.045f);
        static readonly Vector2 HipNearLocal = new Vector2(-0.095f, -0.045f);
        static readonly Vector2 ShldFarLocal = new Vector2(0.185f, 0.265f);
        static readonly Vector2 ShldNearLocal = new Vector2(-0.185f, 0.265f);

        static readonly Vector2 RestFarHand = new Vector2(0.24f, 0.32f);   // 扛剑手紧贴右肩前上方
        static readonly Vector2 RestNearHand = new Vector2(-0.20f, -0.02f); // 自由手自然微屈在腰侧

        struct BodyPose
        {
            public float BodyX, BodyY;
            public float ScaleX, ScaleY;
            public float TorsoRot, HeadRot;
            public Vector2 FarHandPos;  // 持剑手掌目标坐标（相对 _torso）
            public Vector2 NearHandPos; // 自由手掌目标坐标（相对 _torso）
            public float WpWorldRot;    // 巨剑相对 _root 目标朝向（0=正上, +46=斜扛肩后, -96=平劈向前）

            public Vector2 FootFarPos;  // 远侧鞋底接地坐标（相对 _root）
            public float FootFarRot;
            public Vector2 FootNearPos; // 近侧鞋底接地坐标（相对 _root）
            public float FootNearRot;

            public static BodyPose IdleDefault => new BodyPose
            {
                BodyX = 0f, BodyY = BasePelvisY,
                ScaleX = 1f, ScaleY = 1f,
                TorsoRot = -3f, HeadRot = 2f,
                FarHandPos = RestFarHand,
                NearHandPos = RestNearHand,
                WpWorldRot = RestSwordWorldRot,
                FootFarPos = new Vector2(0.135f, GroundFootY),
                FootFarRot = 0f,
                FootNearPos = new Vector2(-0.135f, GroundFootY),
                FootNearRot = 0f
            };

            public static BodyPose Lerp(in BodyPose a, in BodyPose b, float t)
            {
                return new BodyPose
                {
                    BodyX = Mathf.Lerp(a.BodyX, b.BodyX, t),
                    BodyY = Mathf.Lerp(a.BodyY, b.BodyY, t),
                    ScaleX = Mathf.Lerp(a.ScaleX, b.ScaleX, t),
                    ScaleY = Mathf.Lerp(a.ScaleY, b.ScaleY, t),
                    TorsoRot = Mathf.Lerp(a.TorsoRot, b.TorsoRot, t),
                    HeadRot = Mathf.Lerp(a.HeadRot, b.HeadRot, t),
                    FarHandPos = Vector2.Lerp(a.FarHandPos, b.FarHandPos, t),
                    NearHandPos = Vector2.Lerp(a.NearHandPos, b.NearHandPos, t),
                    WpWorldRot = Mathf.Lerp(a.WpWorldRot, b.WpWorldRot, t),
                    FootFarPos = Vector2.Lerp(a.FootFarPos, b.FootFarPos, t),
                    FootFarRot = Mathf.Lerp(a.FootFarRot, b.FootFarRot, t),
                    FootNearPos = Vector2.Lerp(a.FootNearPos, b.FootNearPos, t),
                    FootNearRot = Mathf.Lerp(a.FootNearRot, b.FootNearRot, t),
                };
            }
        }

        // 骨骼节点（2-Bone IK 完整四肢 + 独立接地战靴 + 胯部战裙）
        Transform _root;
        Transform _shadow;
        Transform _pelvis;
        Transform _torso;
        Transform _backAnchor, _wingLAnchor, _wingRAnchor;
        Transform _headAnchor;

        // 2-Bone IK 双腿节点（挂在 _root 下，由解析 IK 精确驱动髋->膝->踝->靴！）
        Transform _thighFar, _shinFar, _bootNodeFar;
        Transform _thighNear, _shinNear, _bootNodeNear;

        // 2-Bone IK 双臂节点（挂在 _torso 下，由解析 IK 精确驱动肩->肘->掌！）
        Transform _uArmFar, _fArmFar, _weaponMount, _bladeTip;
        Transform _uArmNear, _fArmNear;
        Transform _shldNodeFar, _shldNodeNear;

        // 渲染器
        SpriteRenderer _srBody, _srUnderTorso, _srPelvisSkirt, _srHead;
        SpriteRenderer _srThighFar, _srShinFar, _srThighNear, _srShinNear;
        SpriteRenderer _srUArmFar, _srFArmFar, _srUArmNear, _srFArmNear;

        SpriteRenderer _srWeapon, _srHelmet, _srChest;
        SpriteRenderer _srShoulderFar, _srShoulderNear;
        SpriteRenderer _srGloveFar, _srGloveNear;
        SpriteRenderer _srBootFar, _srBootNear;
        SpriteRenderer _srWingL, _srWingR;

        // 材质与换装高光系统
        readonly List<Material> _allMats = new List<Material>();
        readonly Dictionary<EquipSlot, List<Material>> _slotMats = new Dictionary<EquipSlot, List<Material>>();
        readonly Dictionary<EquipSlot, List<Transform>> _slotPopNodes = new Dictionary<EquipSlot, List<Transform>>();
        readonly Dictionary<EquipSlot, float> _slotPopTimers = new Dictionary<EquipSlot, float>();
        readonly Dictionary<EquipSlot, Color> _slotPopColors = new Dictionary<EquipSlot, Color>();

        // 剑刃光带 + 高阶武器粒子 + 换装圣光柱/光环 + 3 层旋风风暴环
        TrailRenderer _bladeTrail;
        ParticleSystem _weaponAuraPs;
        SpriteRenderer _equipFlashRing;
        SpriteRenderer _equipBeam;
        SpriteRenderer[] _whirlRings;
        float _equipFlashTimer;
        float _equipShowoffTimer;
        Color _equipFlashColor = Color.yellow;

        public HeroAnimState AnimState { get; private set; } = HeroAnimState.Idle;
        public int WeaponTier { get; private set; }
        public Rarity WeaponRarity { get; private set; } = Rarity.Common;

        BodyPose _curPose = BodyPose.IdleDefault;
        float _stateTime;
        float _globalTime;
        float _gaitPhase;
        int _lastStepHalf = -1;
        float _prevTorsoRot;
        float _headLagRot;
        float _wingLagRot;
        float _hitFlashTimer;
        bool _hasWings;

        public event Action<Vector3> OnFootstepDust;

        static readonly int PropFlashAmount = Shader.PropertyToID("_FlashAmount");
        static readonly int PropFlashColor = Shader.PropertyToID("_FlashColor");
        static readonly int PropSheenColor = Shader.PropertyToID("_SheenColor");
        static readonly int PropSheenIntensity = Shader.PropertyToID("_SheenIntensity");
        static readonly int PropSheenSpeed = Shader.PropertyToID("_SheenSpeed");

        public static HeroRigView Create(Transform parent, Vector3 pos)
        {
            var go = new GameObject("HeroRig");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var view = go.AddComponent<HeroRigView>();
            view.BuildRig();
            return view;
        }

        void BuildRig()
        {
            var sg = gameObject.AddComponent<SortingGroup>();
            sg.sortingOrder = 100;

            _root = MakeNode("Root", transform, Vector3.zero);

            // 脚底接地椭圆阴影
            var shGo = MakeSprite("Shadow", _root, new Vector3(0f, -0.025f, 0f), ArtLib.ShadowOval, -20, false);
            _shadow = shGo.transform;
            _shadow.localScale = new Vector3(1.52f, 0.54f, 1f);

            // ---- 2-Bone IK 双腿（大腿 -> 护膝 -> 小腿 -> 战靴，与胯部战裙 100% 血肉相连！） ----
            _thighFar = MakeNode("ThighFar", _root, Vector3.zero);
            _srThighFar = MakeSprite("ThighFar_Sp", _thighFar, Vector3.zero, ArtLib.HeroThigh, -4, true, 1f);
            _srThighFar.color = new Color(0.84f, 0.84f, 0.88f, 1f); // 远侧腿略压暗增加 3/4 景深！

            _shinFar = MakeNode("ShinFar", _root, Vector3.zero);
            _srShinFar = MakeSprite("ShinFar_Sp", _shinFar, Vector3.zero, ArtLib.HeroShin, -3, true, 1f);
            _srShinFar.color = new Color(0.84f, 0.84f, 0.88f, 1f);

            _bootNodeFar = MakeNode("BootNodeFar", _root, Vector3.zero);
            _srBootFar = MakeSprite("BootFar", _bootNodeFar, Vector3.zero, ArtLib.Load("Equip/boot_t0"), -2, true, 0.78f);
            _srBootFar.color = new Color(0.88f, 0.88f, 0.92f, 1f);

            _thighNear = MakeNode("ThighNear", _root, Vector3.zero);
            _srThighNear = MakeSprite("ThighNear_Sp", _thighNear, Vector3.zero, ArtLib.HeroThigh, 1, true, 1f);

            _shinNear = MakeNode("ShinNear", _root, Vector3.zero);
            _srShinNear = MakeSprite("ShinNear_Sp", _shinNear, Vector3.zero, ArtLib.HeroShin, 2, true, 1f);

            _bootNodeNear = MakeNode("BootNodeNear", _root, Vector3.zero);
            _srBootNear = MakeSprite("BootNear", _bootNodeNear, Vector3.zero, ArtLib.Load("Equip/boot_t0"), 4, true, 0.78f);

            // ---- 骨盆 + 暗黑腰带战裤裙甲（稳稳包住双大腿根部，严丝合缝绝不露空！） ----
            _pelvis = MakeNode("Pelvis", _root, new Vector3(0f, BasePelvisY, 0f));
            _srPelvisSkirt = MakeSprite("PelvisSkirt", _pelvis, new Vector3(0f, -0.032f, 0f), ArtLib.HeroPelvisSkirt, 3, true, 0.98f);

            _torso = MakeNode("Torso", _pelvis, Vector3.zero);

            // 背部光翼挂点
            _backAnchor = MakeNode("BackAnchor", _torso, new Vector3(-0.10f, 0.28f, 0f));
            _wingLAnchor = MakeNode("WingL", _backAnchor, new Vector3(-0.08f, 0.04f, 0f));
            _srWingL = MakeSprite("WingL_Sp", _wingLAnchor, Vector3.zero, null, -14, true, 1.08f);
            _wingLAnchor.localScale = new Vector3(-1f, 1f, 1f);
            _wingRAnchor = MakeNode("WingR", _backAnchor, new Vector3(0.06f, 0.02f, 0f));
            _srWingR = MakeSprite("WingR_Sp", _wingRAnchor, Vector3.zero, null, -10, true, 1.08f);

            // ---- 2-Bone IK 里侧主剑臂（肩 -> 上臂 -> 肘 -> 前臂拳头 -> 护手 & 巨剑） ----
            _uArmFar = MakeNode("UArmFar", _torso, ShldFarLocal);
            _srUArmFar = MakeSprite("UArmFar_Sp", _uArmFar, Vector3.zero, ArtLib.HeroUpperArm, -8, true, 1f);
            _srUArmFar.color = new Color(0.88f, 0.88f, 0.92f, 1f);

            _fArmFar = MakeNode("FArmFar", _torso, Vector3.zero);
            _srFArmFar = MakeSprite("FArmFar_Sp", _fArmFar, Vector3.zero, ArtLib.HeroForearm, -7, true, 1f);
            _srGloveFar = MakeSprite("GloveFar", _fArmFar, new Vector3(0f, -ArmL2 * 0.68f, 0f), null, -6, true, 0.56f);

            _weaponMount = MakeNode("WeaponMount", _fArmFar, new Vector3(0f, -ArmL2, 0f));
            _srWeapon = MakeSprite("Weapon", _weaponMount, Vector3.zero, null, -9, true, 1.22f);

            _shldNodeFar = MakeNode("ShldNodeFar", _torso, ShldFarLocal + new Vector2(0.02f, 0.03f));
            _srShoulderFar = MakeSprite("ShoulderFar", _shldNodeFar, Vector3.zero, null, -5, true, 0.62f);

            // ---- 躯干底模（穿胸甲时自动切换为干净锁甲内衬，彻底消灭截断肉色大腿/手臂穿帮！） ----
            _srBody = MakeSprite("BodyBase", _torso, new Vector3(0f, 0.16f, 0f), ArtLib.Load("Hero/hero_body"), 0, true, 0.74f);
            _srUnderTorso = MakeSprite("UnderTorso", _torso, new Vector3(0f, 0.19f, 0f), ArtLib.HeroUnderTorso, 7, true, 0.94f);
            _srUnderTorso.enabled = false;
            _srChest = MakeSprite("ChestArmor", _torso, new Vector3(0f, 0.20f, 0f), null, 8, true, 0.86f);

            // ---- 头部底模 + 头盔（贴合头型不偏高） ----
            _headAnchor = MakeNode("HeadAnchor", _torso, new Vector3(0.02f, 0.44f, 0f));
            _srHead = MakeSprite("HeadBase", _headAnchor, new Vector3(0f, 0.02f, 0f), ArtLib.Load("Hero/hero_head"), 12, true, 0.92f);
            _srHelmet = MakeSprite("Helmet", _headAnchor, new Vector3(0f, 0.10f, 0f), null, 14, true, 0.98f);

            // ---- 2-Bone IK 近镜头侧自由摆臂（肩 -> 上臂 -> 肘 -> 前臂拳头 -> 护手 + 肩甲） ----
            _uArmNear = MakeNode("UArmNear", _torso, ShldNearLocal);
            _srUArmNear = MakeSprite("UArmNear_Sp", _uArmNear, Vector3.zero, ArtLib.HeroUpperArm, 16, true, 1f);

            _fArmNear = MakeNode("FArmNear", _torso, Vector3.zero);
            _srFArmNear = MakeSprite("FArmNear_Sp", _fArmNear, Vector3.zero, ArtLib.HeroForearm, 17, true, 1f);
            _srGloveNear = MakeSprite("GloveNear", _fArmNear, new Vector3(0f, -ArmL2 * 0.68f, 0f), null, 18, true, 0.58f);

            _shldNodeNear = MakeNode("ShldNodeNear", _torso, ShldNearLocal + new Vector2(-0.02f, 0.04f));
            _srShoulderNear = MakeSprite("ShoulderNear", _shldNodeNear, Vector3.zero, null, 20, true, 0.72f);

            // 剑尖实时运动光带 + 高阶武器粒子
            BuildBladeTrail();
            BuildWeaponAuraFx();

            // 换装高光：脚底品阶圣光柱 + 扩张光环
            _equipBeam = MakeSprite("EquipBeam", _root, new Vector3(0f, 0.05f, 0f), ArtLib.LootBeam, 34, false, 1.0f);
            _equipBeam.color = new Color(1f, 0.85f, 0.3f, 0f);
            _equipFlashRing = MakeSprite("EquipFlashRing", _root, new Vector3(0f, 0.75f, 0f), ArtLib.CircleRing, 40, false, 1.5f);
            _equipFlashRing.color = new Color(1f, 0.85f, 0.3f, 0f);

            // 3 层叠合大号扁平旋风风暴环
            _whirlRings = new SpriteRenderer[3];
            float[] wy = { 0.44f, 0.88f, 1.30f };
            float[] wsx = { 3.3f, 3.85f, 3.1f };
            float[] wsy = { 0.92f, 1.08f, 0.85f };
            for (int i = 0; i < 3; i++)
            {
                var r = MakeSprite($"WhirlRing_{i}", _root, new Vector3(0.42f, wy[i], 0f), ArtLib.WhirlRing, 36 + i, false, 1f);
                r.transform.localScale = new Vector3(wsx[i], wsy[i], 1f);
                r.color = new Color(0.28f, 0.95f, 1f, 0f);
                _whirlRings[i] = r;
            }

            // 登记 7 大可视部位
            RegisterSlot(EquipSlot.Weapon, _srWeapon);
            RegisterSlot(EquipSlot.Helmet, _srHelmet);
            RegisterSlot(EquipSlot.Chest, _srChest);
            RegisterSlot(EquipSlot.Shoulder, _srShoulderFar, _srShoulderNear);
            RegisterSlot(EquipSlot.Gloves, _srGloveFar, _srGloveNear);
            RegisterSlot(EquipSlot.Boots, _srBootFar, _srBootNear);
            RegisterSlot(EquipSlot.Wing, _srWingL, _srWingR);

            transform.localScale = Vector3.one * HeroScale;
            SolvePoseAndApply(0.016f, 0f);
        }

        void BuildBladeTrail()
        {
            _bladeTip = MakeNode("BladeTip", _weaponMount, new Vector3(0f, 1.18f, 0f));
            _bladeTrail = _bladeTip.gameObject.AddComponent<TrailRenderer>();
            _bladeTrail.time = 0.13f;
            _bladeTrail.minVertexDistance = 0.04f;
            _bladeTrail.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.50f),
                new Keyframe(0.35f, 0.32f),
                new Keyframe(1f, 0.02f)
            );
            _bladeTrail.numCapVertices = 3;
            _bladeTrail.sortingOrder = 26;
            _bladeTrail.material = new Material(Shader.Find("Sprites/Default"));
            _bladeTrail.emitting = false;
            RefreshBladeTrailColor();
        }

        void RefreshBladeTrailColor()
        {
            if (_bladeTrail == null) return;
            Color c = GetSlashColor();
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(c, 0.25f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(0.90f, 0f), new GradientAlphaKey(0.55f, 0.45f), new GradientAlphaKey(0f, 1f) }
            );
            _bladeTrail.colorGradient = grad;
        }

        void BuildWeaponAuraFx()
        {
            var go = new GameObject("WeaponAuraFx");
            go.transform.SetParent(_weaponMount, false);
            go.transform.localPosition = new Vector3(0f, 0.92f, 0f);
            _weaponAuraPs = go.AddComponent<ParticleSystem>();
            var main = _weaponAuraPs.main;
            main.loop = true;
            main.startLifetime = 0.50f;
            main.startSpeed = 0.50f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.22f);
            main.maxParticles = 28;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var em = _weaponAuraPs.emission;
            em.rateOverTime = 0f;

            var shape = _weaponAuraPs.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(0.28f, 1.25f, 0.05f);

            var col = _weaponAuraPs.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Sprites/Default"));
            mat.mainTexture = ArtLib.SparkStar.texture;
            psr.material = mat;
            psr.sortingOrder = 27;
        }

        Transform MakeNode(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        SpriteRenderer MakeSprite(string name, Transform parent, Vector3 localPos, Sprite sp, int order, bool useEquipShader, float scale = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = Vector3.one * scale;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sortingOrder = order;
            if (useEquipShader)
            {
                var m = ArtLib.CreateEquipMaterial();
                sr.sharedMaterial = m;
                _allMats.Add(m);
            }
            return sr;
        }

        void RegisterSlot(EquipSlot slot, params SpriteRenderer[] srs)
        {
            var mats = new List<Material>();
            var nodes = new List<Transform>();
            for (int i = 0; i < srs.Length; i++)
            {
                if (srs[i].sharedMaterial != null) mats.Add(srs[i].sharedMaterial);
                nodes.Add(srs[i].transform);
            }
            _slotMats[slot] = mats;
            _slotPopNodes[slot] = nodes;
        }

        public Vector3 GetSlotWorldPos(EquipSlot slot)
        {
            switch (slot)
            {
                case EquipSlot.Weapon: return _weaponMount.position + Vector3.up * 0.40f;
                case EquipSlot.Helmet: return _headAnchor.position + Vector3.up * 0.22f;
                case EquipSlot.Chest: return _torso.position + Vector3.up * 0.18f;
                case EquipSlot.Shoulder: return _shldNodeNear.position;
                case EquipSlot.Gloves: return _srGloveNear.transform.position;
                case EquipSlot.Boots: return _bootNodeNear.position + Vector3.up * 0.14f;
                case EquipSlot.Wing: return _backAnchor.position + Vector3.up * 0.18f;
                default: return _torso.position + Vector3.up * 0.14f;
            }
        }

        public void SyncAllEquipment(EquipItem[] equipped, bool playPopFx = false)
        {
            for (int i = 0; i <= (int)EquipSlot.Wing; i++)
                ApplySlot((EquipSlot)i, equipped[i], playPopFx);
        }

        public void ApplySlot(EquipSlot slot, EquipItem item, bool playPopFx)
        {
            if ((int)slot > (int)EquipSlot.Wing)
            {
                if (playPopFx && item != null) TriggerEquipCelebration(item);
                return;
            }

            Sprite sp = item != null ? ArtLib.Load(item.ArtKey) : null;
            switch (slot)
            {
                case EquipSlot.Weapon:
                    _srWeapon.sprite = sp;
                    WeaponTier = item != null ? item.VisualTier : 0;
                    WeaponRarity = item != null ? item.Rarity : Rarity.Common;
                    UpdateWeaponAura(item);
                    RefreshBladeTrailColor();
                    break;
                case EquipSlot.Helmet:
                    _srHelmet.sprite = sp;
                    _srHelmet.enabled = sp != null;
                    break;
                case EquipSlot.Chest:
                    _srChest.sprite = sp;
                    _srChest.enabled = sp != null;
                    // 穿上任何胸甲时隐藏带截断大腿/大臂的裸底模，改用干净锁甲内衬，彻底零穿帮！
                    _srBody.enabled = sp == null;
                    _srUnderTorso.enabled = sp != null;
                    break;
                case EquipSlot.Shoulder:
                    _srShoulderFar.sprite = sp;
                    _srShoulderNear.sprite = sp;
                    _srShoulderFar.enabled = sp != null;
                    _srShoulderNear.enabled = sp != null;
                    break;
                case EquipSlot.Gloves:
                    _srGloveFar.sprite = sp;
                    _srGloveNear.sprite = sp;
                    _srGloveFar.enabled = sp != null;
                    _srGloveNear.enabled = sp != null;
                    break;
                case EquipSlot.Boots:
                    Sprite bootSp = sp != null ? sp : ArtLib.Load("Equip/boot_t0");
                    _srBootFar.sprite = bootSp;
                    _srBootNear.sprite = bootSp;
                    _srBootFar.enabled = bootSp != null;
                    _srBootNear.enabled = bootSp != null;
                    break;
                case EquipSlot.Wing:
                    _srWingL.sprite = sp;
                    _srWingR.sprite = sp;
                    _hasWings = sp != null;
                    _srWingL.enabled = _hasWings;
                    _srWingR.enabled = _hasWings;
                    break;
            }

            ApplyRaritySheen(slot, item != null ? item.Rarity : Rarity.Common);
            if (playPopFx && item != null)
                TriggerEquipPop(slot, item.Rarity);
        }

        public void TriggerEquipPop(EquipSlot slot, Rarity rarity)
        {
            Color col = ArtLib.Hex(SimBalance.RarityHex[(int)rarity]);
            _slotPopTimers[slot] = 0.34f;
            _slotPopColors[slot] = col;
            _equipFlashColor = col;
            _equipFlashTimer = 0.44f;
            _equipShowoffTimer = 0.28f;
        }

        public void TriggerEquipCelebration(EquipItem item)
        {
            Color col = ArtLib.Hex(SimBalance.RarityHex[(int)item.Rarity]);
            _equipFlashColor = col;
            _equipFlashTimer = 0.44f;
            _equipShowoffTimer = 0.28f;
        }

        void ApplyRaritySheen(EquipSlot slot, Rarity rarity)
        {
            if (!_slotMats.TryGetValue(slot, out var mats)) return;
            float intensity = rarity >= Rarity.Ancient ? 0.90f
                : rarity == Rarity.Mythic ? 0.72f
                : rarity == Rarity.Legendary ? 0.56f
                : rarity == Rarity.Epic ? 0.36f
                : rarity == Rarity.Rare ? 0.20f : 0f;
            float speed = rarity >= Rarity.Legendary ? 2.4f : 1.7f;
            Color col = ArtLib.Hex(SimBalance.RarityHex[(int)rarity]);
            for (int i = 0; i < mats.Count; i++)
            {
                mats[i].SetColor(PropSheenColor, col);
                mats[i].SetFloat(PropSheenIntensity, intensity);
                mats[i].SetFloat(PropSheenSpeed, speed);
            }
        }

        void UpdateWeaponAura(EquipItem item)
        {
            if (_weaponAuraPs == null) return;
            var em = _weaponAuraPs.emission;
            if (item == null || item.VisualTier < 3)
            {
                em.rateOverTime = 0f;
                return;
            }
            var main = _weaponAuraPs.main;
            main.startColor = GetSlashColor();
            em.rateOverTime = item.VisualTier >= 5 ? 24f : (item.VisualTier == 4 ? 17f : 11f);
        }

        public Color GetSlashColor()
        {
            switch (WeaponTier)
            {
                case 5: return ArtLib.Hex("D88CFF");
                case 4: return ArtLib.Hex("FF6E24");
                case 3: return ArtLib.Hex("C36BFF");
                case 2: return ArtLib.Hex("5BE2FF");
                case 1: return ArtLib.Hex("5EF29E");
                default: return ArtLib.Hex("E8F0FF");
            }
        }

        public void PlayAnim(HeroAnimState state)
        {
            if (AnimState == HeroAnimState.Die && state != HeroAnimState.Idle && state != HeroAnimState.Run)
                return;
            AnimState = state;
            _stateTime = 0f;
        }

        public void TriggerHitFlash() => _hitFlashTimer = 0.14f;

        public void TickVisual(float dt, bool isRunning, float runSpeed)
        {
            _globalTime += dt;
            _stateTime += dt;

            // 单次动作播完后丝滑回到跑步或待机
            float dur = GetOneShotDuration(AnimState);
            if (dur > 0f && _stateTime >= dur)
            {
                AnimState = isRunning ? HeroAnimState.Run : HeroAnimState.Idle;
                _stateTime = 0f;
            }
            else if (AnimState == HeroAnimState.Idle && isRunning)
            {
                AnimState = HeroAnimState.Run;
                _stateTime = 0f;
            }
            else if (AnimState == HeroAnimState.Run && !isRunning)
            {
                AnimState = HeroAnimState.Idle;
                _stateTime = 0f;
            }

            SolvePoseAndApply(dt, runSpeed);
            TickFlashesAndPops(dt);
        }

        static float GetOneShotDuration(HeroAnimState s)
        {
            switch (s)
            {
                case HeroAnimState.Attack1: return 0.40f;
                case HeroAnimState.Attack2: return 0.38f;
                case HeroAnimState.Attack3: return 0.46f;
                case HeroAnimState.Whirlwind: return 0.85f;
                case HeroAnimState.EarthCleave: return 0.66f;
                case HeroAnimState.Hit: return 0.22f;
                default: return 0f;
            }
        }

        /// <summary>
        /// 物理 Foot-Lock 单脚轨迹解算：
        /// phase ∈ [0, 0.5) 支撑相：y 锁死 GroundFootY，x 严格线性向后推地（相对草皮零滑移！）
        /// phase ∈ [0.5, 1.0) 迈步相：离地饱满弧线前甩，带动 2-Bone IK 真实屈膝高抬腿！
        /// </summary>
        static void EvalFootLockCycle(float phase, float strideScale, out Vector2 footPos, out float footRot)
        {
            float p = phase - Mathf.Floor(phase);
            float half = StrideHalf * strideScale;
            if (p < 0.5f)
            {
                float u = p * 2f;
                footPos = new Vector2(Mathf.Lerp(half, -half, u), GroundFootY);
                footRot = Mathf.Lerp(-12f, 22f, u);
            }
            else
            {
                float u = (p - 0.5f) * 2f;
                float sx = u * u * (3f - 2f * u);
                footPos = new Vector2(Mathf.Lerp(-half, half, sx), GroundFootY + Mathf.Sin(u * Mathf.PI) * 0.18f * strideScale);
                footRot = Mathf.Lerp(24f, -14f, u);
            }
        }

        /// <summary>
        /// 业界标准解析 2-Bone Analytical IK（余弦定理精准求关节坐标）：
        /// bendSign = +1 表示膝盖向连线右侧（即 +X 前方）弯折；bendSign = -1 表示肘部向后下方弯折！
        /// </summary>
        static void SolveTwoBoneIK(Vector2 rootPos, Vector2 targetPos, float l1, float l2, float bendSign,
            out Vector2 midPos, out Vector2 endPos, out float stretchScale)
        {
            Vector2 delta = targetPos - rootPos;
            float dist = delta.magnitude;
            if (dist < 0.001f)
            {
                delta = new Vector2(0f, -0.001f);
                dist = 0.001f;
            }
            Vector2 dir = delta / dist;
            float minDist = Mathf.Abs(l1 - l2) + 0.02f;
            float maxDist = (l1 + l2) * 0.996f;

            if (dist > maxDist)
            {
                // 极限弓步/甩直时允许微量柔顺伸展，绝不脱节留空！
                stretchScale = Mathf.Clamp(dist / (l1 + l2), 1f, 1.12f);
                float sl1 = l1 * stretchScale;
                float sl2 = l2 * stretchScale;
                float clamped = Mathf.Min(dist, (sl1 + sl2) * 0.998f);
                midPos = rootPos + dir * (clamped * (sl1 / (sl1 + sl2)));
                endPos = rootPos + dir * clamped;
                return;
            }

            stretchScale = 1f;
            float d = Mathf.Max(minDist, dist);
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            // 顺时针垂直向量 (dir.y, -dir.x)：当 dir 向下 (0,-1) 时，顺时针垂直 (-1,0) 朝左，逆时针 (-dir.y, dir.x) = (+1,0) 朝右(+X)!
            Vector2 perp = new Vector2(-dir.y, dir.x) * bendSign;
            midPos = rootPos + dir * (l1 * cosA) + perp * (l1 * sinA);
            endPos = rootPos + dir * d;
        }

        /// <summary>把向下延伸的胶囊贴图段精确对齐到 startPos -> endPos，关节圆帽无缝咬合！</summary>
        static void PlaceLimbSegment(Transform node, SpriteRenderer sr, Vector2 startPos, Vector2 endPos, float nativeLen, float widthScale)
        {
            Vector2 v = endPos - startPos;
            float len = Mathf.Max(0.02f, v.magnitude);
            // 贴图默认朝 -Y (0, -1)，故角度 = Atan2(v.x, -v.y)
            float angleDeg = Mathf.Atan2(v.x, -v.y) * Mathf.Rad2Deg;
            node.localPosition = new Vector3(startPos.x, startPos.y, 0f);
            node.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            sr.transform.localScale = new Vector3(widthScale, len / nativeLen, 1f);
        }

        static Vector2 Rotate2D(Vector2 v, float deg)
        {
            float r = deg * Mathf.Deg2Rad;
            float c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
        }

        void SolvePoseAndApply(float dt, float runSpeed)
        {
            BodyPose target = BodyPose.IdleDefault;
            float blendRate = 18f;
            bool showWhirl = false;
            bool trailOn = false;
            bool weaponInFront = false;
            float swordSmearY = 1f;

            switch (AnimState)
            {
                case HeroAnimState.Idle:
                {
                    float b = Mathf.Sin(_globalTime * 3.4f);
                    target.BodyY = BasePelvisY + b * 0.014f;
                    target.ScaleX = 1f - b * 0.014f;
                    target.ScaleY = 1f + b * 0.014f;
                    target.TorsoRot = -3f + b * 1.8f;
                    target.HeadRot = 2f - b * 1.5f;
                    target.FarHandPos = RestFarHand + new Vector2(0f, b * 0.015f);
                    target.NearHandPos = RestNearHand + new Vector2(b * 0.015f, -b * 0.01f);
                    target.WpWorldRot = RestSwordWorldRot + b * 2.2f;
                    target.FootFarPos = new Vector2(0.14f, GroundFootY);
                    target.FootNearPos = new Vector2(-0.14f, GroundFootY);
                    blendRate = 12f;
                    break;
                }
                case HeroAnimState.Run:
                {
                    // 物理速度精确锁定步频：支撑脚相对草皮滑移 = 0！
                    float localGroundSpd = Mathf.Max(0.8f, runSpeed / HeroScale);
                    float strideScale = Mathf.Clamp(runSpeed / 3.2f, 0.55f, 1.15f);
                    float fullStride = StrideHalf * 2f * strideScale;
                    float cycleFreq = localGroundSpd / Mathf.Max(0.2f, fullStride * 2f);
                    _gaitPhase += dt * cycleFreq;

                    int halfIdx = Mathf.FloorToInt(_gaitPhase * 2f);
                    if (halfIdx != _lastStepHalf)
                    {
                        _lastStepHalf = halfIdx;
                        OnFootstepDust?.Invoke(transform.position + new Vector3(0.14f, 0.01f, 0f));
                    }

                    EvalFootLockCycle(_gaitPhase, strideScale, out target.FootFarPos, out target.FootFarRot);
                    EvalFootLockCycle(_gaitPhase + 0.5f, strideScale, out target.FootNearPos, out target.FootNearRot);

                    // 迪士尼 Walk Cycle 重心规律：双脚张开着地最低，单脚过中点顶高
                    float doubleCycle = _gaitPhase * Mathf.PI * 4f;
                    float bounce = -Mathf.Cos(doubleCycle);
                    target.BodyY = BasePelvisY - 0.018f + bounce * 0.044f * strideScale;
                    target.ScaleX = 1f - bounce * 0.028f;
                    target.ScaleY = 1f + bounce * 0.028f;

                    float armSwing = Mathf.Sin(_gaitPhase * Mathf.PI * 2f);
                    target.TorsoRot = -10f * strideScale + armSwing * 3.0f;
                    target.HeadRot = 6f * strideScale - bounce * 2.2f;

                    // 近侧手 2-Bone IK 真实弧线屈肘摆臂（前摆抬至胸前屈肘，后摆甩至身后！）
                    float swingX = -armSwing * 0.21f * strideScale - 0.14f;
                    float swingY = 0.01f + Mathf.Max(0f, -armSwing) * 0.11f * strideScale + Mathf.Abs(armSwing) * 0.04f;
                    target.NearHandPos = new Vector2(swingX, swingY);

                    // 里侧持剑手稳稳屈肘托在右肩上方，巨剑随步频轻微点头
                    target.FarHandPos = RestFarHand + new Vector2(0.01f, bounce * 0.022f);
                    target.WpWorldRot = RestSwordWorldRot + 2f + bounce * 4.5f;
                    blendRate = 28f;
                    break;
                }
                case HeroAnimState.Attack1:
                {
                    // 霸王下劈：后仰拉弓蓄力 -> 2帧暴劈箭步前扑 -> 滞留重击 -> 反撩扛回肩头
                    float u = Mathf.Clamp01(_stateTime / 0.40f);
                    if (u < 0.28f)
                    {
                        float k = EaseOutCubic(u / 0.28f);
                        target.BodyX = Mathf.Lerp(0f, -0.09f, k);
                        target.BodyY = BasePelvisY - 0.045f * k;
                        target.ScaleX = Mathf.Lerp(1f, 1.07f, k);
                        target.ScaleY = Mathf.Lerp(1f, 0.93f, k);
                        target.TorsoRot = Mathf.Lerp(-3f, 24f, k);
                        target.HeadRot = Mathf.Lerp(2f, -10f, k);
                        target.FarHandPos = Vector2.Lerp(RestFarHand, new Vector2(0.04f, 0.48f), k);
                        target.NearHandPos = Vector2.Lerp(RestNearHand, new Vector2(0.10f, 0.28f), k);
                        target.WpWorldRot = Mathf.Lerp(RestSwordWorldRot, 56f, k);
                        target.FootFarPos = Vector2.Lerp(new Vector2(0.14f, GroundFootY), new Vector2(0.11f, GroundFootY + 0.035f), k);
                        target.FootFarRot = -12f * k;
                        target.FootNearPos = Vector2.Lerp(new Vector2(-0.14f, GroundFootY), new Vector2(-0.24f, GroundFootY), k);
                        target.FootNearRot = 10f * k;
                        blendRate = 28f;
                    }
                    else if (u < 0.48f)
                    {
                        float k = EaseOutQuint((u - 0.28f) / 0.20f);
                        target.BodyX = Mathf.Lerp(-0.09f, 0.22f, k);
                        target.BodyY = BasePelvisY - 0.085f * k;
                        target.ScaleX = Mathf.Lerp(1.08f, 0.96f, k);
                        target.ScaleY = Mathf.Lerp(0.92f, 1.06f, k);
                        target.TorsoRot = Mathf.Lerp(24f, -28f, k);
                        target.HeadRot = Mathf.Lerp(-10f, 14f, k);
                        // 持剑臂由高举屈肘瞬间向前全力甩直（Whip 鞭打发力！）
                        target.FarHandPos = Vector2.Lerp(new Vector2(0.04f, 0.48f), new Vector2(0.42f, 0.08f), k);
                        target.NearHandPos = Vector2.Lerp(new Vector2(0.10f, 0.28f), new Vector2(-0.36f, -0.02f), k);
                        target.WpWorldRot = Mathf.Lerp(56f, -96f, k);
                        // 前腿深弓步屈膝承重、后腿斜蹬绷直钉地！
                        target.FootFarPos = Vector2.Lerp(new Vector2(0.11f, GroundFootY + 0.035f), new Vector2(0.36f, GroundFootY), k);
                        target.FootFarRot = -8f * k;
                        target.FootNearPos = new Vector2(-0.26f, GroundFootY);
                        target.FootNearRot = 22f * k;
                        blendRate = 68f;
                        trailOn = true;
                        weaponInFront = true;
                        swordSmearY = 1.14f;
                    }
                    else if (u < 0.60f)
                    {
                        target.BodyX = 0.22f;
                        target.BodyY = BasePelvisY - 0.085f;
                        target.TorsoRot = -28f;
                        target.HeadRot = 14f;
                        target.FarHandPos = new Vector2(0.42f, 0.06f);
                        target.NearHandPos = new Vector2(-0.36f, -0.02f);
                        target.WpWorldRot = -98f;
                        target.FootFarPos = new Vector2(0.36f, GroundFootY);
                        target.FootFarRot = -8f;
                        target.FootNearPos = new Vector2(-0.26f, GroundFootY);
                        target.FootNearRot = 22f;
                        blendRate = 40f;
                        weaponInFront = true;
                    }
                    else
                    {
                        float k = EaseInOutQuad((u - 0.60f) / 0.40f);
                        target.BodyX = Mathf.Lerp(0.22f, 0f, k);
                        target.BodyY = Mathf.Lerp(BasePelvisY - 0.085f, BasePelvisY, k);
                        target.TorsoRot = Mathf.Lerp(-28f, -3f, k);
                        target.HeadRot = Mathf.Lerp(14f, 2f, k);
                        target.FarHandPos = Vector2.Lerp(new Vector2(0.42f, 0.06f), RestFarHand, k);
                        target.NearHandPos = Vector2.Lerp(new Vector2(-0.36f, -0.02f), RestNearHand, k);
                        target.WpWorldRot = Mathf.Lerp(-98f, RestSwordWorldRot, k);
                        target.FootFarPos = Vector2.Lerp(new Vector2(0.36f, GroundFootY), new Vector2(0.14f, GroundFootY), k);
                        target.FootNearPos = Vector2.Lerp(new Vector2(-0.26f, GroundFootY), new Vector2(-0.14f, GroundFootY), k);
                        weaponInFront = k < 0.50f;
                        blendRate = 22f;
                    }
                    break;
                }
                case HeroAnimState.Attack2:
                {
                    // 疾风上挑斩：压低沉剑 -> 逆撩上挑 -> 翻腕扛肩
                    float u = Mathf.Clamp01(_stateTime / 0.38f);
                    if (u < 0.26f)
                    {
                        float k = EaseOutCubic(u / 0.26f);
                        target.BodyX = 0.05f * k;
                        target.BodyY = BasePelvisY - 0.075f * k;
                        target.ScaleX = 1.07f;
                        target.ScaleY = 0.93f;
                        target.TorsoRot = Mathf.Lerp(-3f, -22f, k);
                        target.FarHandPos = Vector2.Lerp(RestFarHand, new Vector2(0.32f, -0.08f), k);
                        target.NearHandPos = Vector2.Lerp(RestNearHand, new Vector2(-0.32f, -0.04f), k);
                        target.WpWorldRot = Mathf.Lerp(RestSwordWorldRot, -112f, k);
                        target.FootFarPos = new Vector2(0.28f, GroundFootY);
                        target.FootNearPos = new Vector2(-0.22f, GroundFootY);
                        weaponInFront = k > 0.32f;
                        blendRate = 30f;
                    }
                    else if (u < 0.54f)
                    {
                        float k = EaseOutQuint((u - 0.26f) / 0.28f);
                        target.BodyX = Mathf.Lerp(0.05f, 0.20f, k);
                        target.BodyY = BasePelvisY - 0.05f + Mathf.Sin(k * Mathf.PI) * 0.06f;
                        target.ScaleX = 0.95f;
                        target.ScaleY = 1.07f;
                        target.TorsoRot = Mathf.Lerp(-22f, 20f, k);
                        target.HeadRot = Mathf.Lerp(10f, -10f, k);
                        target.FarHandPos = Vector2.Lerp(new Vector2(0.32f, -0.08f), new Vector2(0.26f, 0.48f), k);
                        target.NearHandPos = Vector2.Lerp(new Vector2(-0.32f, -0.04f), new Vector2(0.04f, 0.22f), k);
                        target.WpWorldRot = Mathf.Lerp(-112f, 32f, k);
                        target.FootFarPos = new Vector2(0.33f, GroundFootY);
                        target.FootNearPos = new Vector2(-0.25f, GroundFootY);
                        target.FootNearRot = 18f * k;
                        blendRate = 62f;
                        trailOn = true;
                        weaponInFront = true;
                        swordSmearY = 1.12f;
                    }
                    else
                    {
                        float k = EaseInOutQuad((u - 0.54f) / 0.46f);
                        target.BodyX = Mathf.Lerp(0.20f, 0f, k);
                        target.BodyY = BasePelvisY;
                        target.TorsoRot = Mathf.Lerp(20f, -3f, k);
                        target.FarHandPos = Vector2.Lerp(new Vector2(0.26f, 0.48f), RestFarHand, k);
                        target.NearHandPos = Vector2.Lerp(new Vector2(0.04f, 0.22f), RestNearHand, k);
                        target.WpWorldRot = Mathf.Lerp(32f, RestSwordWorldRot, k);
                        target.FootFarPos = Vector2.Lerp(new Vector2(0.33f, GroundFootY), new Vector2(0.14f, GroundFootY), k);
                        target.FootNearPos = Vector2.Lerp(new Vector2(-0.25f, GroundFootY), new Vector2(-0.14f, GroundFootY), k);
                        blendRate = 20f;
                    }
                    break;
                }
                case HeroAnimState.Attack3:
                {
                    // 三连终结重劈：深后仰拉满弓 + 超大弓步重砸 + 震地回肩
                    float u = Mathf.Clamp01(_stateTime / 0.46f);
                    if (u < 0.30f)
                    {
                        float k = EaseOutCubic(u / 0.30f);
                        target.BodyX = -0.12f * k;
                        target.BodyY = BasePelvisY - 0.06f * k;
                        target.ScaleX = 1.10f;
                        target.ScaleY = 0.90f;
                        target.TorsoRot = Mathf.Lerp(-3f, 30f, k);
                        target.HeadRot = -14f * k;
                        target.FarHandPos = Vector2.Lerp(RestFarHand, new Vector2(-0.04f, 0.52f), k);
                        target.NearHandPos = Vector2.Lerp(RestNearHand, new Vector2(0.14f, 0.32f), k);
                        target.WpWorldRot = Mathf.Lerp(RestSwordWorldRot, 64f, k);
                        target.FootFarPos = new Vector2(0.12f, GroundFootY + 0.045f * k);
                        target.FootNearPos = new Vector2(-0.27f, GroundFootY);
                        target.FootNearRot = 14f * k;
                        blendRate = 26f;
                    }
                    else if (u < 0.54f)
                    {
                        float k = EaseOutQuint((u - 0.30f) / 0.24f);
                        target.BodyX = Mathf.Lerp(-0.12f, 0.28f, k);
                        target.BodyY = BasePelvisY - 0.105f * k;
                        target.ScaleX = Mathf.Lerp(1.12f, 0.94f, k);
                        target.ScaleY = Mathf.Lerp(0.88f, 1.08f, k);
                        target.TorsoRot = Mathf.Lerp(30f, -34f, k);
                        target.HeadRot = Mathf.Lerp(-14f, 18f, k);
                        target.FarHandPos = Vector2.Lerp(new Vector2(-0.04f, 0.52f), new Vector2(0.46f, 0.04f), k);
                        target.NearHandPos = Vector2.Lerp(new Vector2(0.14f, 0.32f), new Vector2(-0.40f, -0.04f), k);
                        target.WpWorldRot = Mathf.Lerp(64f, -102f, k);
                        target.FootFarPos = Vector2.Lerp(new Vector2(0.12f, GroundFootY + 0.045f), new Vector2(0.42f, GroundFootY), k);
                        target.FootFarRot = -12f * k;
                        target.FootNearPos = new Vector2(-0.29f, GroundFootY);
                        target.FootNearRot = 26f * k;
                        blendRate = 72f;
                        trailOn = true;
                        weaponInFront = true;
                        swordSmearY = 1.18f;
                    }
                    else
                    {
                        float k = EaseInOutQuad((u - 0.54f) / 0.46f);
                        target.BodyX = Mathf.Lerp(0.28f, 0f, k);
                        target.BodyY = Mathf.Lerp(BasePelvisY - 0.105f, BasePelvisY, k);
                        target.TorsoRot = Mathf.Lerp(-34f, -3f, k);
                        target.FarHandPos = Vector2.Lerp(new Vector2(0.46f, 0.04f), RestFarHand, k);
                        target.NearHandPos = Vector2.Lerp(new Vector2(-0.40f, -0.04f), RestNearHand, k);
                        target.WpWorldRot = Mathf.Lerp(-102f, RestSwordWorldRot, k);
                        target.FootFarPos = Vector2.Lerp(new Vector2(0.42f, GroundFootY), new Vector2(0.14f, GroundFootY), k);
                        target.FootNearPos = Vector2.Lerp(new Vector2(-0.29f, GroundFootY), new Vector2(-0.14f, GroundFootY), k);
                        weaponInFront = k < 0.46f;
                        blendRate = 18f;
                    }
                    break;
                }
                case HeroAnimState.Whirlwind:
                {
                    float spin = _stateTime * 22f;
                    float s = Mathf.Sin(spin);
                    target.BodyX = s * 0.12f;
                    target.BodyY = BasePelvisY - 0.075f + Mathf.Abs(s) * 0.025f;
                    target.ScaleX = 1.06f;
                    target.ScaleY = 0.94f;
                    target.TorsoRot = -12f + s * 10f;
                    target.FarHandPos = new Vector2(0.38f + s * 0.08f, 0.08f);
                    target.NearHandPos = new Vector2(-0.34f - s * 0.08f, 0.04f);
                    target.WpWorldRot = -90f + s * 14f;
                    target.FootFarPos = new Vector2(0.29f, GroundFootY);
                    target.FootNearPos = new Vector2(-0.27f, GroundFootY);
                    target.FootFarRot = -8f;
                    target.FootNearRot = 14f;
                    blendRate = 48f;
                    showWhirl = true;
                    trailOn = true;
                    weaponInFront = true;
                    swordSmearY = 1.12f;
                    break;
                }
                case HeroAnimState.EarthCleave:
                {
                    float u = Mathf.Clamp01(_stateTime / 0.66f);
                    if (u < 0.14f)
                    {
                        float k = u / 0.14f;
                        target.BodyY = BasePelvisY - 0.10f * k;
                        target.ScaleX = 1.14f;
                        target.ScaleY = 0.86f;
                        target.TorsoRot = 12f * k;
                        target.FarHandPos = Vector2.Lerp(RestFarHand, new Vector2(0.08f, 0.46f), k);
                        target.WpWorldRot = Mathf.Lerp(RestSwordWorldRot, 62f, k);
                        target.FootFarPos = new Vector2(0.20f, GroundFootY);
                        target.FootNearPos = new Vector2(-0.20f, GroundFootY);
                        blendRate = 32f;
                    }
                    else if (u < 0.38f)
                    {
                        float k = EaseOutCubic((u - 0.14f) / 0.24f);
                        float jumpH = Mathf.Sin(k * Mathf.PI * 0.5f) * 1.15f;
                        target.BodyX = k * 0.24f;
                        target.BodyY = BasePelvisY + jumpH;
                        target.ScaleX = 0.92f;
                        target.ScaleY = 1.10f;
                        target.TorsoRot = Mathf.Lerp(12f, 28f, k);
                        target.FarHandPos = new Vector2(-0.02f, 0.52f);
                        target.NearHandPos = new Vector2(0.14f, 0.34f);
                        target.WpWorldRot = 42f;
                        target.FootFarPos = new Vector2(0.20f + target.BodyX, GroundFootY + jumpH * 0.92f + 0.08f);
                        target.FootNearPos = new Vector2(-0.15f + target.BodyX, GroundFootY + jumpH * 0.85f);
                        target.FootFarRot = -22f;
                        target.FootNearRot = 26f;
                        blendRate = 32f;
                    }
                    else if (u < 0.54f)
                    {
                        float k = (u - 0.38f) / 0.16f;
                        float drop = k * k;
                        float jumpH = Mathf.Lerp(1.15f, 0f, drop);
                        target.BodyX = Mathf.Lerp(0.24f, 0.34f, k);
                        target.BodyY = BasePelvisY - 0.11f * drop + jumpH;
                        target.ScaleX = Mathf.Lerp(0.92f, 1.22f, drop);
                        target.ScaleY = Mathf.Lerp(1.10f, 0.78f, drop);
                        target.TorsoRot = Mathf.Lerp(28f, -34f, k);
                        target.FarHandPos = Vector2.Lerp(new Vector2(-0.02f, 0.52f), new Vector2(0.46f, 0.02f), k);
                        target.NearHandPos = Vector2.Lerp(new Vector2(0.14f, 0.34f), new Vector2(-0.40f, -0.04f), k);
                        target.WpWorldRot = Mathf.Lerp(42f, -104f, k);
                        target.FootFarPos = new Vector2(Mathf.Lerp(0.44f, 0.42f, k), GroundFootY + jumpH * 0.9f);
                        target.FootNearPos = new Vector2(Mathf.Lerp(0.08f, -0.28f, k), GroundFootY + jumpH * 0.85f);
                        target.FootFarRot = -10f;
                        target.FootNearRot = 24f;
                        blendRate = 70f;
                        trailOn = true;
                        weaponInFront = true;
                        swordSmearY = 1.20f;
                    }
                    else
                    {
                        float k = EaseInOutQuad((u - 0.54f) / 0.46f);
                        target.BodyX = Mathf.Lerp(0.34f, 0f, k);
                        target.BodyY = Mathf.Lerp(BasePelvisY - 0.11f, BasePelvisY, k);
                        target.ScaleX = Mathf.Lerp(1.22f, 1f, EaseOutCubic(Mathf.Clamp01(k * 2.4f)));
                        target.ScaleY = Mathf.Lerp(0.78f, 1f, EaseOutCubic(Mathf.Clamp01(k * 2.4f)));
                        target.TorsoRot = Mathf.Lerp(-34f, -3f, k);
                        target.FarHandPos = Vector2.Lerp(new Vector2(0.46f, 0.02f), RestFarHand, k);
                        target.NearHandPos = Vector2.Lerp(new Vector2(-0.40f, -0.04f), RestNearHand, k);
                        target.WpWorldRot = Mathf.Lerp(-104f, RestSwordWorldRot, k);
                        target.FootFarPos = Vector2.Lerp(new Vector2(0.42f, GroundFootY), new Vector2(0.14f, GroundFootY), k);
                        target.FootNearPos = Vector2.Lerp(new Vector2(-0.28f, GroundFootY), new Vector2(-0.14f, GroundFootY), k);
                        weaponInFront = k < 0.45f;
                        blendRate = 18f;
                    }
                    break;
                }
                case HeroAnimState.Hit:
                {
                    float u = Mathf.Clamp01(_stateTime / 0.22f);
                    float back = Mathf.Sin(u * Mathf.PI);
                    target.BodyX = -back * 0.12f;
                    target.BodyY = BasePelvisY - back * 0.03f;
                    target.TorsoRot = back * 14f;
                    target.HeadRot = back * 10f;
                    target.FootFarPos = new Vector2(0.16f, GroundFootY);
                    target.FootNearPos = new Vector2(-0.18f, GroundFootY);
                    blendRate = 34f;
                    break;
                }
                case HeroAnimState.Die:
                {
                    float u = Mathf.Clamp01(_stateTime / 0.45f);
                    target.TorsoRot = Mathf.Lerp(0f, 78f, u);
                    target.BodyY = Mathf.Lerp(BasePelvisY, 0.24f, u);
                    target.WpWorldRot = Mathf.Lerp(RestSwordWorldRot, 115f, u);
                    blendRate = 14f;
                    break;
                }
            }

            // 换装挺胸炫耀微叠加
            if (_equipShowoffTimer > 0f)
            {
                _equipShowoffTimer = Mathf.Max(0f, _equipShowoffTimer - dt);
                float su = Mathf.Sin((_equipShowoffTimer / 0.28f) * Mathf.PI);
                target.ScaleX *= 1f + su * 0.05f;
                target.ScaleY *= 1f + su * 0.06f;
            }

            // 平滑插值（跑步期间双脚直接锁死 Foot-Lock 解算坐标确保 0 滑步！）
            float alpha = 1f - Mathf.Exp(-blendRate * Mathf.Max(0.0001f, dt));
            _curPose = BodyPose.Lerp(_curPose, target, alpha);
            if (AnimState == HeroAnimState.Run)
            {
                _curPose.FootFarPos = target.FootFarPos;
                _curPose.FootNearPos = target.FootNearPos;
                _curPose.FootFarRot = target.FootFarRot;
                _curPose.FootNearRot = target.FootNearRot;
            }

            // 二阶惯性跟动（头盔与光翼）
            float torsoVel = (_curPose.TorsoRot - _prevTorsoRot) / Mathf.Max(0.008f, dt);
            _prevTorsoRot = _curPose.TorsoRot;
            float lagAlpha = 1f - Mathf.Exp(-14f * dt);
            _headLagRot = Mathf.Lerp(_headLagRot, Mathf.Clamp(-torsoVel * 0.035f, -10f, 10f), lagAlpha);
            _wingLagRot = Mathf.Lerp(_wingLagRot, Mathf.Clamp(-torsoVel * 0.07f, -18f, 18f), lagAlpha);

            // 1. 应用骨盆、躯干、头部
            _pelvis.localPosition = new Vector3(_curPose.BodyX, _curPose.BodyY, 0f);
            _pelvis.localScale = new Vector3(_curPose.ScaleX, _curPose.ScaleY, 1f);
            _torso.localRotation = Quaternion.Euler(0f, 0f, _curPose.TorsoRot);
            _headAnchor.localRotation = Quaternion.Euler(0f, 0f, _curPose.HeadRot + _headLagRot);

            // 2. 真实 2-Bone Analytical IK 双腿（髋 -> 护膝 -> 踝 -> 战靴，100% 血肉相连零留空！）
            Vector2 pelvisRoot = new Vector2(_curPose.BodyX, _curPose.BodyY);
            ApplyLegIK(_thighFar, _srThighFar, _shinFar, _srShinFar, _bootNodeFar,
                pelvisRoot + new Vector2(HipFarLocal.x * _curPose.ScaleX, HipFarLocal.y * _curPose.ScaleY),
                _curPose.FootFarPos, _curPose.FootFarRot);
            ApplyLegIK(_thighNear, _srThighNear, _shinNear, _srShinNear, _bootNodeNear,
                pelvisRoot + new Vector2(HipNearLocal.x * _curPose.ScaleX, HipNearLocal.y * _curPose.ScaleY),
                _curPose.FootNearPos, _curPose.FootNearRot);

            // 3. 真实 2-Bone Analytical IK 双臂（肩 -> 肘 -> 掌 -> 护手/巨剑！）
            // 肘部自然朝后下方弯折（bendSign = -1）
            ApplyArmIK(_uArmNear, _srUArmNear, _fArmNear, _srFArmNear, _shldNodeNear, ShldNearLocal, _curPose.NearHandPos, -1f, out _);
            ApplyArmIK(_uArmFar, _srUArmFar, _fArmFar, _srFArmFar, _shldNodeFar, ShldFarLocal, _curPose.FarHandPos, -1f, out float farForearmRot);

            // 巨剑精确世界朝向 + 手剑一体动态层级切换
            float wpParentRot = _curPose.TorsoRot + farForearmRot;
            _weaponMount.localRotation = Quaternion.Euler(0f, 0f, _curPose.WpWorldRot - wpParentRot);
            _weaponMount.localScale = new Vector3(1f / Mathf.Sqrt(swordSmearY), swordSmearY, 1f);

            _srWeapon.sortingOrder = weaponInFront ? 22 : -9;
            _srUArmFar.sortingOrder = weaponInFront ? 23 : -8;
            _srFArmFar.sortingOrder = weaponInFront ? 24 : -7;
            _srGloveFar.sortingOrder = weaponInFront ? 25 : -6;
            _srShoulderFar.sortingOrder = weaponInFront ? 21 : -5;

            // 4. 剑尖光带
            if (_bladeTrail != null) _bladeTrail.emitting = trailOn;

            // 5. 光翼呼吸与惯性扇动
            if (_hasWings)
            {
                float flap = Mathf.Sin(_globalTime * (AnimState == HeroAnimState.Run ? 9.5f : 5.2f)) * 15f;
                _wingLAnchor.localRotation = Quaternion.Euler(0f, 0f, 8f + flap + _wingLagRot);
                _wingRAnchor.localRotation = Quaternion.Euler(0f, 0f, -8f - flap - _wingLagRot);
            }

            // 6. 脚底接地阴影
            float airH = Mathf.Max(0f, _curPose.BodyY - BasePelvisY);
            float shScale = Mathf.Clamp(1f - airH * 0.34f, 0.42f, 1.05f);
            _shadow.localPosition = new Vector3(_curPose.BodyX * 0.85f, -0.025f, 0f);
            _shadow.localScale = new Vector3(1.52f * shScale, 0.54f * shScale, 1f);

            // 7. 3 层旋风风暴环
            if (_whirlRings != null)
            {
                Color wc = GetSlashColor();
                float[] speeds = { -1100f, 1380f, -960f };
                for (int i = 0; i < _whirlRings.Length; i++)
                {
                    var r = _whirlRings[i];
                    if (showWhirl)
                    {
                        Color c = i == 1 ? Color.Lerp(wc, Color.white, 0.35f) : wc;
                        c.a = i == 1 ? 0.90f : 0.68f;
                        r.color = c;
                        r.transform.Rotate(0f, 0f, speeds[i] * dt);
                    }
                    else if (r.color.a > 0.01f)
                    {
                        var c = r.color;
                        c.a = Mathf.Max(0f, c.a - dt * 7f);
                        r.color = c;
                    }
                }
            }
        }

        static void ApplyLegIK(Transform thighNode, SpriteRenderer srThigh, Transform shinNode, SpriteRenderer srShin,
            Transform bootNode, Vector2 hipPos, Vector2 footSolePos, float footRotDeg)
        {
            // 根据鞋底倾角计算真实脚踝关节世界坐标（深藏在战靴靴口内部！）
            Vector2 anklePos = footSolePos + Rotate2D(new Vector2(-0.01f, AnkleHeight), footRotDeg);

            // bendSign = +1：角色朝右，膝盖自然向前(+X)弯曲！
            SolveTwoBoneIK(hipPos, anklePos, LegL1, LegL2, +1f, out Vector2 kneePos, out Vector2 solvedAnkle, out _);

            PlaceLimbSegment(thighNode, srThigh, hipPos, kneePos, ThighSpriteLen, 0.86f);
            PlaceLimbSegment(shinNode, srShin, kneePos, solvedAnkle, ShinSpriteLen, 0.84f);

            // 战靴严格钉死在鞋底接地坐标，并随脚掌真实滚转
            bootNode.localPosition = new Vector3(footSolePos.x, footSolePos.y, 0f);
            bootNode.localRotation = Quaternion.Euler(0f, 0f, footRotDeg);
        }

        static void ApplyArmIK(Transform uArmNode, SpriteRenderer srUArm, Transform fArmNode, SpriteRenderer srFArm,
            Transform shldNode, Vector2 shldPos, Vector2 handTargetPos, float bendSign, out float forearmRotDeg)
        {
            SolveTwoBoneIK(shldPos, handTargetPos, ArmL1, ArmL2, bendSign, out Vector2 elbowPos, out Vector2 solvedHand, out _);

            PlaceLimbSegment(uArmNode, srUArm, shldPos, elbowPos, UArmSpriteLen, 0.68f);
            PlaceLimbSegment(fArmNode, srFArm, elbowPos, solvedHand, FArmSpriteLen, 0.68f);

            Vector2 fv = solvedHand - elbowPos;
            forearmRotDeg = Mathf.Atan2(fv.x, -fv.y) * Mathf.Rad2Deg;

            // 肩甲随上臂微倾，立体包住肩关节
            Vector2 uv = elbowPos - shldPos;
            float uRot = Mathf.Atan2(uv.x, -uv.y) * Mathf.Rad2Deg;
            shldNode.localRotation = Quaternion.Euler(0f, 0f, Mathf.Clamp(uRot * 0.25f, -24f, 24f));
        }

        void TickFlashesAndPops(float dt)
        {
            if (_hitFlashTimer > 0f)
            {
                _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
                float a = _hitFlashTimer > 0f ? 0.85f : 0f;
                for (int i = 0; i < _allMats.Count; i++)
                {
                    _allMats[i].SetColor(PropFlashColor, Color.white);
                    _allMats[i].SetFloat(PropFlashAmount, a);
                }
            }

            if (_equipFlashTimer > 0f)
            {
                _equipFlashTimer = Mathf.Max(0f, _equipFlashTimer - dt);
                float u = 1f - (_equipFlashTimer / 0.44f);
                float sc = Mathf.Lerp(0.75f, 2.50f, EaseOutCubic(u));
                _equipFlashRing.transform.localScale = Vector3.one * sc;
                var rc = _equipFlashColor;
                rc.a = (1f - u) * 0.52f;
                _equipFlashRing.color = rc;

                float bw = Mathf.Lerp(1.15f, 0.22f, u);
                float bh = Mathf.Lerp(0.75f, 2.05f, EaseOutCubic(u));
                _equipBeam.transform.localScale = new Vector3(bw, bh, 1f);
                var bc = _equipFlashColor;
                bc.a = (1f - u) * 0.42f;
                _equipBeam.color = bc;
            }
            else
            {
                if (_equipBeam.color.a > 0.001f) _equipBeam.color = new Color(1f, 1f, 1f, 0f);
                if (_equipFlashRing.color.a > 0.001f) _equipFlashRing.color = new Color(1f, 1f, 1f, 0f);
            }

            foreach (var kv in _slotPopNodes)
            {
                if (!_slotPopTimers.TryGetValue(kv.Key, out float t) || t <= 0f) continue;
                t = Mathf.Max(0f, t - dt);
                _slotPopTimers[kv.Key] = t;
                float u = 1f - t / 0.34f;
                float mult = u < 0.32f
                    ? Mathf.Lerp(0.72f, 1.32f, EaseOutCubic(u / 0.32f))
                    : Mathf.Lerp(1.32f, 1.00f, EaseOutCubic((u - 0.32f) / 0.68f));
                float baseScale = DefaultScaleForSlot(kv.Key);
                var nodes = kv.Value;
                for (int i = 0; i < nodes.Count; i++)
                    nodes[i].localScale = Vector3.one * (baseScale * mult);

                if (_slotMats.TryGetValue(kv.Key, out var mats) && _hitFlashTimer <= 0f)
                {
                    float flash = (1f - u) * 0.50f;
                    Color fc = _slotPopColors.TryGetValue(kv.Key, out var col) ? Color.Lerp(col, Color.white, 0.45f) : Color.white;
                    for (int i = 0; i < mats.Count; i++)
                    {
                        mats[i].SetColor(PropFlashColor, fc);
                        mats[i].SetFloat(PropFlashAmount, flash);
                    }
                }
            }
        }

        static float EaseOutCubic(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp01(x), 3f);
        static float EaseOutQuint(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp01(x), 5f);
        static float EaseInOutQuad(float x)
        {
            x = Mathf.Clamp01(x);
            return x < 0.5f ? 2f * x * x : 1f - Mathf.Pow(-2f * x + 2f, 2f) * 0.5f;
        }

        static float DefaultScaleForSlot(EquipSlot slot)
        {
            switch (slot)
            {
                case EquipSlot.Weapon: return 1.22f;
                case EquipSlot.Helmet: return 0.98f;
                case EquipSlot.Chest: return 0.86f;
                case EquipSlot.Shoulder: return 0.68f;
                case EquipSlot.Gloves: return 0.57f;
                case EquipSlot.Boots: return 0.78f;
                case EquipSlot.Wing: return 1.08f;
                default: return 1f;
            }
        }
    }
}
