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
        const float HeroScale = 1.18f;
        const float BasePelvisY = 0.582f;    // 临战蓄势黄金重心（腿呈 94% 弹性微屈，沉稳有爆发力、绝不直挺站桩也不蹲拱膝！）
        const float StrideHalf = 0.255f;     // 矫健舒展奔袭步幅（全跨距 0.51，轻快有冲劲不碎步）
        const float StrideCenterOffset = -0.075f; // 强劲前倾重心：前脚稳落 +0.18、后脚猛力后蹬 -0.33，充满向前压迫感！
        const float GroundFootY = -0.015f;   // 脚底微咬草叶 2px，100% 扎实接地
        const float AnkleHeight = 0.082f;    // 裸足与快靴统一脚踝高度，穿脱靴子身高 0 跳动！
        const float LegL1 = 0.270f;          // 修长健美大腿骨（髋 -> 膝）
        const float LegL2 = 0.255f;          // 矫健小腿骨（膝 -> 踝）
        const float ArmL1 = 0.195f;          // 上臂骨长（肩 -> 肘）
        const float ArmL2 = 0.190f;          // 前臂骨长（肘 -> 拳心）

        const float ThighSpriteLen = 0.435f; // 手绘 hero_thigh (0.82 -> 0.24) * 192 / 256
        const float ShinSpriteLen = 0.435f;  // 手绘 hero_shin
        const float UArmSpriteLen = 0.435f;  // 手绘 hero_uarm
        const float FArmSpriteLen = 0.435f;  // 手绘 hero_farm

        // 临战戒备仗剑姿（沉肩压低重心、重剑斜指前方随时暴起斩杀，满屏战斗张力！）：
        const float RestSwordWorldRot = -32f;
        static readonly Vector2 HipFarLocal = new Vector2(0.062f, -0.042f);
        static readonly Vector2 HipNearLocal = new Vector2(-0.062f, -0.042f);
        static readonly Vector2 ShldFarLocal = new Vector2(0.112f, 0.340f);
        static readonly Vector2 ShldNearLocal = new Vector2(-0.125f, 0.348f);

        static readonly Vector2 RestFarHand = new Vector2(0.255f, 0.075f);   // 持剑手沉稳微屈蓄势
        static readonly Vector2 RestNearHand = new Vector2(-0.135f, 0.065f); // 自由拳微提护于腰腹前侧，戒备迎敌！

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
                TorsoRot = -9.5f, HeadRot = 8.5f,
                FarHandPos = RestFarHand,
                NearHandPos = RestNearHand,
                WpWorldRot = RestSwordWorldRot,
                FootFarPos = new Vector2(0.15f, GroundFootY),
                FootFarRot = 0f,
                FootNearPos = new Vector2(-0.19f, GroundFootY),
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
        Transform _bodyPivot;  // 角色本体容器（独立于脚底阴影与旋风特效，支持 2.5D 真实 360° 绕纵轴立体旋身！）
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
        Transform _shldMantleNode;

        // 渲染器
        SpriteRenderer _srBody, _srPelvisShorts, _srHead;
        SpriteRenderer _srThighFar, _srShortLegFar, _srShinFar, _srThighNear, _srShortLegNear, _srShinNear;
        SpriteRenderer _srUArmFar, _srFArmFar, _srUArmNear, _srFArmNear;

        SpriteRenderer _srWeapon, _srHelmet, _srChest;
        SpriteRenderer _srShoulderMantle, _srShoulderNear, _srShoulderFar;
        SpriteRenderer _srGloveFar, _srGloveNear;
        SpriteRenderer _srBootFar, _srBootNear;
        SpriteRenderer _srWingL, _srWingR;
        bool _hasBoots;

        // 材质与换装高光系统
        readonly List<Material> _allMats = new List<Material>();
        readonly Dictionary<EquipSlot, List<Material>> _slotMats = new Dictionary<EquipSlot, List<Material>>();
        readonly Dictionary<EquipSlot, float> _slotPopTimers = new Dictionary<EquipSlot, float>();
        readonly Dictionary<EquipSlot, Color> _slotPopColors = new Dictionary<EquipSlot, Color>();
        static readonly int PropHemBend = Shader.PropertyToID("_HemBend");
        float _hemBend;
        float _hemFlex;

        // 剑刃光带 + 高阶武器粒子 + 换装圣光柱/光环 + 6 层倒锥形 3D 透视龙卷风
        TrailRenderer _bladeTrail;
        ParticleSystem _weaponAuraPs;
        ParticleSystem _whirlDebrisPs;
        SpriteRenderer _equipFlashRing;
        SpriteRenderer _equipBeam;
        Transform[] _whirlSpinners;
        SpriteRenderer[] _whirlRings;
        float _whirlBlend;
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

            // 脚底接地椭圆阴影（挂在 _root，不随角色旋身翻转）
            var shGo = MakeSprite("Shadow", _root, new Vector3(0f, -0.025f, 0f), ArtLib.ShadowOval, -20, false);
            _shadow = shGo.transform;
            _shadow.localScale = new Vector3(1.52f, 0.54f, 1f);

            // 角色本体容器（双腿+骨盆+躯干+双臂+大剑全挂在此下，旋风斩时整体做 2.5D 360° 绕纵轴立体自转！）
            _bodyPivot = MakeNode("BodyPivot", _root, Vector3.zero);

            // ---- 2-Bone IK 手绘健美双腿 + 动态独立裤腿（随大腿 100% 同步摆动，绝不僵硬穿模！） ----
            Sprite spThigh = ArtLib.Load("Hero/hero_thigh") ?? ArtLib.HeroThigh;
            Sprite spShortLeg = ArtLib.Load("Hero/hero_shortleg");
            Sprite spShin = ArtLib.Load("Hero/hero_shin") ?? ArtLib.HeroShin;
            Sprite spFoot = ArtLib.Load("Hero/hero_foot") ?? ArtLib.Load("Equip/boot_t0");
            Sprite spUArm = ArtLib.Load("Hero/hero_uarm") ?? ArtLib.HeroUpperArm;
            Sprite spFArm = ArtLib.Load("Hero/hero_farm") ?? ArtLib.HeroForearm;
            Sprite spWaist = ArtLib.Load("Hero/hero_pelvis_waist") ?? ArtLib.Load("Hero/hero_shorts") ?? ArtLib.HeroPelvisSkirt;

            Color farDepthTint = new Color(0.90f, 0.87f, 0.85f, 1f); // 温润景深微压暗，不发灰脏

            _thighFar = MakeNode("ThighFar", _bodyPivot, Vector3.zero);
            _srThighFar = MakeSprite("ThighFar_Sp", _thighFar, Vector3.zero, spThigh, -5, true, 1f);
            _srThighFar.color = farDepthTint;
            _srShortLegFar = MakeSprite("ShortLegFar_Sp", _thighFar, Vector3.zero, spShortLeg, -4, true, 1f);
            _srShortLegFar.color = new Color(0.84f, 0.84f, 0.86f, 1f);

            _shinFar = MakeNode("ShinFar", _bodyPivot, Vector3.zero);
            _srShinFar = MakeSprite("ShinFar_Sp", _shinFar, Vector3.zero, spShin, -3, true, 1f);
            _srShinFar.color = farDepthTint;

            _bootNodeFar = MakeNode("BootNodeFar", _bodyPivot, Vector3.zero);
            _srBootFar = MakeSprite("BootFar", _bootNodeFar, Vector3.zero, spFoot, -2, true, 0.46f);
            _srBootFar.color = farDepthTint;

            _thighNear = MakeNode("ThighNear", _bodyPivot, Vector3.zero);
            _srThighNear = MakeSprite("ThighNear_Sp", _thighNear, Vector3.zero, spThigh, 1, true, 1f);
            _srShortLegNear = MakeSprite("ShortLegNear_Sp", _thighNear, Vector3.zero, spShortLeg, 3, true, 1f);

            _shinNear = MakeNode("ShinNear", _bodyPivot, Vector3.zero);
            _srShinNear = MakeSprite("ShinNear_Sp", _shinNear, Vector3.zero, spShin, 2, true, 1f);

            _bootNodeNear = MakeNode("BootNodeNear", _bodyPivot, Vector3.zero);
            _srBootNear = MakeSprite("BootNear", _bootNodeNear, Vector3.zero, spFoot, 4, true, 0.46f);

            // ---- 骨盆 + 贴身麻绳腰胯（紧箍腹肌下缘 0 像素缝隙，随躯干柔性共转！） ----
            _pelvis = MakeNode("Pelvis", _bodyPivot, new Vector3(0f, BasePelvisY, 0f));
            _srPelvisShorts = MakeSprite("PelvisShorts", _pelvis, new Vector3(0f, -0.010f, 0f), spWaist, 7, true, 1f);
            _srPelvisShorts.transform.localScale = new Vector3(0.47f, 0.50f, 1f);

            _torso = MakeNode("Torso", _pelvis, Vector3.zero);

            // 背部光翼挂点
            _backAnchor = MakeNode("BackAnchor", _torso, new Vector3(-0.07f, 0.34f, 0f));
            _wingLAnchor = MakeNode("WingL", _backAnchor, new Vector3(-0.08f, 0.04f, 0f));
            _srWingL = MakeSprite("WingL_Sp", _wingLAnchor, Vector3.zero, null, -14, true, 1.02f);
            _wingLAnchor.localScale = new Vector3(-1f, 1f, 1f);
            _wingRAnchor = MakeNode("WingR", _backAnchor, new Vector3(0.06f, 0.02f, 0f));
            _srWingR = MakeSprite("WingR_Sp", _wingRAnchor, Vector3.zero, null, -10, true, 1.02f);

            // ---- 2-Bone IK 里侧主剑臂（精悍武侠少年肌肉上臂 + 远侧活动肩甲 -> 前臂握拳 -> 护臂 & 重剑） ----
            _uArmFar = MakeNode("UArmFar", _torso, ShldFarLocal);
            _srUArmFar = MakeSprite("UArmFar_Sp", _uArmFar, Vector3.zero, spUArm, -8, true, 1f);
            _srUArmFar.color = farDepthTint;
            // 远侧活动护肩直接绑定在 _uArmFar 上，100% 跟随持剑右臂同步转动，左右严密贴全！
            _srShoulderFar = MakeSprite("ShoulderFar", _uArmFar, new Vector3(0.008f, 0.016f, 0f), null, -5, true, 0.50f);

            _fArmFar = MakeNode("FArmFar", _torso, Vector3.zero);
            _srFArmFar = MakeSprite("FArmFar_Sp", _fArmFar, Vector3.zero, spFArm, -7, true, 1f);
            _srFArmFar.color = farDepthTint;
            _srGloveFar = MakeSprite("GloveFar", _fArmFar, new Vector3(0f, -ArmL2 * 0.72f, 0f), null, -6, true, 0.38f);

            _weaponMount = MakeNode("WeaponMount", _fArmFar, new Vector3(0f, -ArmL2, 0f));
            _srWeapon = MakeSprite("Weapon", _weaponMount, Vector3.zero, null, -9, true, 1.16f);

            // ---- 精瘦健美赤膊上身（静态矫正 -6.5° 抵消原图天生挺肚后仰，脊柱笔直挺拔且腰底紧扣麻绳正中！） ----
            _srBody = MakeSprite("BodyBase", _torso, new Vector3(-0.022f, 0.238f, 0f), ArtLib.Load("Hero/hero_body"), 6, true, 1f);
            _srBody.transform.localScale = new Vector3(0.49f, 0.54f, 1f);
            _srBody.transform.localRotation = Quaternion.Euler(0f, 0f, -6.5f);
            // 贴身武服/胸甲（order=8，与躯干脊柱同轴微倾 -4°，左右胸廓腰摆严丝合缝贴身！）
            _srChest = MakeSprite("ChestArmor", _torso, new Vector3(-0.002f, 0.218f, 0f), null, 8, true, 0.56f);
            _srChest.transform.localRotation = Quaternion.Euler(0f, 0f, -4.0f);

            // 贴身前胸云肩护心片（order=9，精准覆盖锁骨与胸口，左右无缝对接双侧活动肩甲，永不挡脸！）
            _shldMantleNode = MakeNode("ShoulderMantle", _torso, new Vector3(0.012f, 0.312f, 0f));
            _srShoulderMantle = MakeSprite("ShoulderMantle_Sp", _shldMantleNode, Vector3.zero, null, 9, true, 0.52f);

            // ---- 黄金 2.75 头身英气少侠头（order=16 永远压在所有胸甲/云肩之上，整张脸清晰完整永不遮挡！） ----
            _headAnchor = MakeNode("HeadAnchor", _torso, new Vector3(-0.002f, 0.442f, 0f));
            _srHead = MakeSprite("HeadBase", _headAnchor, Vector3.zero, ArtLib.Load("Hero/hero_head"), 16, true, 0.68f);
            _srHelmet = MakeSprite("Helmet", _headAnchor, new Vector3(-0.01f, 0.175f, 0f), null, 18, true, 0.66f);

            // ---- 2-Bone IK 近镜头侧自由摆臂 + 近侧活动大护肩（直接绑在 _uArmNear 上 100% 随臂摆动！） ----
            _uArmNear = MakeNode("UArmNear", _torso, ShldNearLocal);
            _srUArmNear = MakeSprite("UArmNear_Sp", _uArmNear, Vector3.zero, spUArm, 10, true, 1f);
            _srShoulderNear = MakeSprite("ShoulderNear", _uArmNear, new Vector3(-0.006f, 0.018f, 0f), null, 12, true, 0.50f);

            _fArmNear = MakeNode("FArmNear", _torso, Vector3.zero);
            _srFArmNear = MakeSprite("FArmNear_Sp", _fArmNear, Vector3.zero, spFArm, 14, true, 1f);
            _srGloveNear = MakeSprite("GloveNear", _fArmNear, new Vector3(0f, -ArmL2 * 0.72f, 0f), null, 15, true, 0.40f);

            // 剑尖实时运动光带 + 高阶武器粒子
            BuildBladeTrail();
            BuildWeaponAuraFx();

            // 换装高光：脚底品阶圣光柱 + 扩张光环（升级 Additive 自发光！）
            _equipBeam = MakeSprite("EquipBeam", _root, new Vector3(0f, 0.05f, 0f), ArtLib.LootBeam, 34, false, 1.0f);
            _equipBeam.sharedMaterial = ArtLib.VfxAdditiveSoftMat;
            _equipBeam.color = new Color(1f, 0.85f, 0.3f, 0f);
            _equipFlashRing = MakeSprite("EquipFlashRing", _root, new Vector3(0f, 0.75f, 0f), ArtLib.ShockWave, 40, false, 1.5f);
            _equipFlashRing.sharedMaterial = ArtLib.VfxAdditiveMat;
            _equipFlashRing.color = new Color(1f, 0.85f, 0.3f, 0f);

            // 商业级人剑风一体 3 层手绘旋风斩（以主角身体中轴为中心，彻底消除双圈白框！）：
            // 层 0：脚底手绘暗黑旋风尘土漩涡 fx_whirl_dust（贴草皮旋转，稳稳接地！）
            // 层 1：主角身后手绘通透风刃环（sortingOrder = -11，随巨剑绕背同步亮起！）
            // 层 2：主角身前手绘通透风刃环（sortingOrder = +36，与巨剑正面横扫 1:1 锁步同步！）
            _whirlRings = new SpriteRenderer[3];
            _whirlSpinners = new Transform[3];
            float[] wy = { 0.06f, 0.72f, 0.88f };
            float[] wrx = { 1.48f, 1.72f, 1.92f };
            float[] wry = { 0.92f, 0.76f, 0.84f };
            float[] wtilt = { 0f, -3f, 4f };
            int[] orders = { -16, -11, 36 };
            for (int i = 0; i < 3; i++)
            {
                var cone = MakeNode($"WhirlCone_{i}", _root, new Vector3(0.08f, wy[i], 0f));
                cone.localRotation = Quaternion.Euler(0f, 0f, wtilt[i]);
                cone.localScale = new Vector3(wrx[i], wry[i], 1f);
                var spGo = new GameObject($"WhirlSpin_{i}");
                spGo.transform.SetParent(cone, false);
                var r = spGo.AddComponent<SpriteRenderer>();
                r.sprite = i == 0 ? ArtLib.WhirlDust : ArtLib.WhirlFrames[0];
                r.sortingOrder = orders[i];
                r.color = new Color(1f, 1f, 1f, 0f);
                _whirlSpinners[i] = spGo.transform;
                _whirlRings[i] = r;
            }
            BuildWhirlDebrisFx();

            // 登记 7 大可视部位
            RegisterSlot(EquipSlot.Weapon, _srWeapon);
            RegisterSlot(EquipSlot.Helmet, _srHelmet);
            RegisterSlot(EquipSlot.Chest, _srChest);
            RegisterSlot(EquipSlot.Shoulder, _srShoulderMantle, _srShoulderNear, _srShoulderFar);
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
            _bladeTrail.time = 0.085f;
            _bladeTrail.minVertexDistance = 0.02f;
            _bladeTrail.widthCurve = new AnimationCurve(
                new Keyframe(0f, 0.28f),
                new Keyframe(0.40f, 0.14f),
                new Keyframe(1f, 0.01f)
            );
            _bladeTrail.numCapVertices = 2;
            _bladeTrail.sortingOrder = 26;
            // 使用标准透明材质以精确呈现武器彩色渐变，绝不因缺纹理变死白折带！
            _bladeTrail.material = new Material(Shader.Find("Sprites/Default"));
            _bladeTrail.emitting = false;
            RefreshBladeTrailColor();
        }

        void BuildWhirlDebrisFx()
        {
            var go = new GameObject("WhirlDebrisFx");
            go.transform.SetParent(_root, false);
            go.transform.localPosition = new Vector3(0.45f, 0.35f, 0f);
            _whirlDebrisPs = go.AddComponent<ParticleSystem>();
            var main = _whirlDebrisPs.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.24f, 0.38f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.22f);
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var em = _whirlDebrisPs.emission;
            em.rateOverTime = 0f;

            var shape = _whirlDebrisPs.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 28f;
            shape.radius = 1.05f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = _whirlDebrisPs.velocityOverLifetime;
            vel.enabled = true;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(8.5f);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(ArtLib.VfxAnimeCoreMat);
            mat.mainTexture = ArtLib.EnergyShard.texture;
            psr.material = mat;
            psr.renderMode = ParticleSystemRenderMode.Stretch;
            psr.lengthScale = 2.0f;
            psr.sortingOrder = 44;
        }

        void RefreshBladeTrailColor()
        {
            if (_bladeTrail == null) return;
            Color c = GetSlashColor();
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.55f), 0f), new GradientColorKey(c, 0.35f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(0.62f, 0f), new GradientAlphaKey(0.28f, 0.45f), new GradientAlphaKey(0f, 1f) }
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
            for (int i = 0; i < srs.Length; i++)
            {
                if (srs[i].sharedMaterial != null) mats.Add(srs[i].sharedMaterial);
            }
            _slotMats[slot] = mats;
        }

        public Vector3 GetSlotWorldPos(EquipSlot slot)
        {
            switch (slot)
            {
                case EquipSlot.Weapon: return _weaponMount.position + Vector3.up * 0.40f;
                case EquipSlot.Helmet: return _headAnchor.position + Vector3.up * 0.22f;
                case EquipSlot.Chest: return _torso.position + Vector3.up * 0.18f;
                case EquipSlot.Shoulder: return _shldMantleNode.position;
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
                    _srWeapon.transform.localScale = Vector3.one * 1.16f;
                    WeaponTier = item != null ? item.VisualTier : 0;
                    WeaponRarity = item != null ? item.Rarity : Rarity.Common;
                    UpdateWeaponAura(item);
                    RefreshBladeTrailColor();
                    break;
                case EquipSlot.Helmet:
                    _srHelmet.sprite = sp;
                    _srHelmet.enabled = sp != null;
                    if (sp != null && item != null)
                    {
                        // 随精准脖心 pivot.x=0.687 与头缩放 0.68 逐阶校准 T1~T5 冠笠正中贴合，并同步锁定 Pop 基准缩放！
                        int ht = item.VisualTier;
                        float hs;
                        if (ht == 1)
                        {
                            _srHelmet.transform.localPosition = new Vector3(-0.080f, 0.140f, 0f);
                            hs = 0.64f;
                        }
                        else if (ht == 2)
                        {
                            _srHelmet.transform.localPosition = new Vector3(0.005f, 0.245f, 0f);
                            hs = 0.66f;
                        }
                        else if (ht == 3)
                        {
                            _srHelmet.transform.localPosition = new Vector3(0.020f, 0.215f, 0f);
                            hs = 1.06f;
                        }
                        else
                        {
                            _srHelmet.transform.localPosition = new Vector3(0.015f, 0.150f, 0f);
                            hs = 0.70f;
                        }
                        _srHelmet.transform.localScale = Vector3.one * hs;
                    }
                    break;
                case EquipSlot.Chest:
                    _srChest.sprite = sp;
                    _srChest.enabled = sp != null;
                    if (sp != null && item != null)
                    {
                        // 饱满贴身武服/重甲（0.56~0.58），左右严密贴合胸腰且领口精准停在脖根下绝不挡脸！
                        float cs = item.VisualTier >= 3 ? 0.58f : 0.56f;
                        _srChest.transform.localScale = Vector3.one * cs;
                        _hemFlex = item.VisualTier < 3 ? 0.095f : 0.035f;
                    }
                    // 未穿胸甲时展现精壮手绘赤膊少侠上身；穿上胸甲后无缝覆盖胸腰，玄黑短裤继续承接双腿！
                    _srBody.enabled = sp == null;
                    break;
                case EquipSlot.Shoulder:
                {
                    // 业界顶级三分式活护肩：
                    // 1) 前胸贴身云肩护心片 (_collar) 紧贴锁骨胸膛
                    // 2) 近侧大护肩 (_near) 直接绑在 _uArmNear 随左臂 100% 真实摆动
                    // 3) 远侧护肩 (_far) 直接绑在 _uArmFar 随持剑右臂 100% 真实摆动，左右严密贴全！
                    Sprite spCollar = item != null ? (ArtLib.Load(item.ArtKey + "_collar") ?? sp) : null;
                    Sprite spNear = item != null ? ArtLib.Load(item.ArtKey + "_near") : null;
                    Sprite spFar = item != null ? ArtLib.Load(item.ArtKey + "_far") : null;

                    _srShoulderMantle.sprite = spCollar;
                    _srShoulderMantle.enabled = spCollar != null;
                    _srShoulderNear.sprite = spNear;
                    _srShoulderNear.enabled = spNear != null;
                    _srShoulderFar.sprite = spFar;
                    _srShoulderFar.enabled = spFar != null;

                    if (item != null && spCollar != null)
                    {
                        float sc = item.VisualTier >= 4 ? 0.54f : 0.52f;
                        _srShoulderMantle.transform.localScale = Vector3.one * sc;
                        _srShoulderNear.transform.localScale = Vector3.one * (sc * 0.96f);
                        _srShoulderFar.transform.localScale = Vector3.one * (sc * 0.96f);
                    }
                    break;
                }
                case EquipSlot.Gloves:
                    _srGloveFar.sprite = sp;
                    _srGloveNear.sprite = sp;
                    _srGloveFar.enabled = sp != null;
                    _srGloveNear.enabled = sp != null;
                    _srGloveFar.transform.localScale = Vector3.one * 0.38f;
                    _srGloveNear.transform.localScale = Vector3.one * 0.40f;
                    break;
                case EquipSlot.Boots:
                    _hasBoots = sp != null;
                    Sprite footSp = _hasBoots ? sp : ArtLib.Load("Hero/hero_foot");
                    float footSc = _hasBoots ? 0.62f : 0.48f;
                    _srBootFar.sprite = footSp;
                    _srBootNear.sprite = footSp;
                    _srBootFar.transform.localScale = Vector3.one * footSc;
                    _srBootNear.transform.localScale = Vector3.one * footSc;
                    _srBootFar.enabled = footSp != null;
                    _srBootNear.enabled = footSp != null;
                    break;
                case EquipSlot.Wing:
                    _srWingL.sprite = sp;
                    _srWingR.sprite = sp;
                    _srWingL.transform.localScale = Vector3.one * 0.96f;
                    _srWingR.transform.localScale = Vector3.one * 0.96f;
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
            // 对标《无尽宝藏》高饱和霓虹动漫元素色（配合 Additive 白芯过曝，视觉炸裂！）
            switch (WeaponTier)
            {
                case 5: return ArtLib.Hex("C84BFF"); // 虚空神话：高饱和电光紫焰
                case 4: return ArtLib.Hex("FF5508"); // 熔岩战神：炽烈熔岩橘焰
                case 3: return ArtLib.Hex("A83CFF"); // 暗影紫骸：幽冥紫芒
                case 2: return ArtLib.Hex("0CE4FF"); // 圣殿钢骑：爆闪冰电青
                case 1: return ArtLib.Hex("18FF8A"); // 绿林游侠：疾风翠电
                default: return ArtLib.Hex("2CE8FF"); // 初始大剑即拥有爽快的冰青剑气！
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
        /// 物理 Foot-Lock 正常人类前行走单脚轨迹解算（重心在前、推蹬在后，彻底根绝「腿太往前/仰走」）：
        /// frontX = +half + StrideCenterOffset (~+0.16) 稳落身前，backX = -half + StrideCenterOffset (~-0.27) 充分后蹬推进！
        /// phase ∈ [0, 0.5) 支撑相：y 锁死 GroundFootY，三段真实「脚跟落平 -> 全掌平踩 -> 后蹬抬踵」，0 滑步！
        /// phase ∈ [0.5, 1.0) 迈步相：低掠地面自然前摆（抬脚仅 0.060），绝无高抬膝！
        /// </summary>
        static void EvalFootLockCycle(float phase, float strideScale, out Vector2 footPos, out float footRot)
        {
            float p = phase - Mathf.Floor(phase);
            float half = StrideHalf * strideScale;
            float cx = StrideCenterOffset * strideScale;
            float frontX = cx + half;
            float backX = cx - half;
            if (p < 0.5f)
            {
                float u = p * 2f;
                footPos = new Vector2(Mathf.Lerp(frontX, backX, u), GroundFootY);
                if (u < 0.14f)
                    footRot = Mathf.Lerp(10f, 0f, u / 0.14f);
                else if (u < 0.70f)
                    footRot = 0f;
                else
                    footRot = Mathf.Lerp(0f, -18f, (u - 0.70f) / 0.30f);
            }
            else
            {
                float u = (p - 0.5f) * 2f;
                float sx = u * u * (3f - 2f * u);
                // 轻盈矫健疾行弧线：抬脚 0.088（腿长 ~16.8%），干净利落不拖沓也绝不高抬膝！
                float arc = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 1.12f) * (1.10f - 0.20f * u);
                footPos = new Vector2(Mathf.Lerp(backX, frontX, sx), GroundFootY + arc * 0.088f * strideScale);
                footRot = Mathf.Lerp(-18f, 10f, sx);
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
            float weaponDepthScale = 1f;
            float bodySpinScaleX = 1f;
            float whirlTheta = 0f;

            switch (AnimState)
            {
                case HeroAnimState.Idle:
                {
                    // 临战警觉战姿：压低重心、微前倾盯敌、有力战意呼吸（5.2 rad/s）+ 剑尖蓄势微动！
                    float b = Mathf.Sin(_globalTime * 5.2f);
                    target.BodyY = BasePelvisY + b * 0.015f;
                    target.ScaleX = 1f - b * 0.014f;
                    target.ScaleY = 1f + b * 0.014f;
                    target.TorsoRot = -9.5f + b * 2.0f;
                    target.HeadRot = 8.5f - b * 1.8f;
                    target.FarHandPos = RestFarHand + new Vector2(b * 0.008f, b * 0.016f);
                    target.NearHandPos = RestNearHand + new Vector2(b * 0.014f, -b * 0.012f);
                    target.WpWorldRot = RestSwordWorldRot + b * 2.8f;
                    target.FootFarPos = new Vector2(0.15f, GroundFootY);
                    target.FootNearPos = new Vector2(-0.19f, GroundFootY);
                    blendRate = 14f;
                    break;
                }
                case HeroAnimState.Run:
                {
                    // 轻快矫健战斗疾行步频（~2.05 cycles/sec，约 0.24s/步，充满前冲紧迫感又不碎步！）
                    float localGroundSpd = Mathf.Max(0f, runSpeed / HeroScale);
                    float strideScale = Mathf.Clamp(runSpeed / 2.65f, 0.76f, 1.08f);
                    float fullStride = StrideHalf * 2f * strideScale;
                    float cycleFreq = localGroundSpd / (fullStride * 2f);
                    _gaitPhase += dt * cycleFreq;

                    int halfIdx = Mathf.FloorToInt(_gaitPhase * 2f);
                    if (halfIdx != _lastStepHalf)
                    {
                        _lastStepHalf = halfIdx;
                        OnFootstepDust?.Invoke(transform.position + new Vector3(0.14f, 0.01f, 0f));
                    }

                    EvalFootLockCycle(_gaitPhase, strideScale, out target.FootFarPos, out target.FootFarRot);
                    EvalFootLockCycle(_gaitPhase + 0.5f, strideScale, out target.FootNearPos, out target.FootNearRot);

                    // 矫健弹性奔袭重心：单脚过中点轻盈弹起，落步蓄力微沉，充满战斗动感！
                    float doubleCycle = _gaitPhase * Mathf.PI * 4f;
                    // 脚跟先触地，承重后骨盆才下沉；经过支撑脚时再伸展。
                    float bounce = -Mathf.Cos(doubleCycle - 0.75f);
                    target.BodyY = BasePelvisY - 0.006f + bounce * 0.028f * strideScale;
                    target.ScaleX = 1f - bounce * 0.014f;
                    target.ScaleY = 1f + bounce * 0.014f;

                    float gaitRad = _gaitPhase * Mathf.PI * 2f;
                    float armSwing = Mathf.Sin(gaitRad);
                    // 猎豹突进式压低前倾（-11.5°），同时头稳平视死锁前方敌群（+10.0°），张力拉满！
                    target.TorsoRot = -11.5f * strideScale + armSwing * 2.4f;
                    target.HeadRot = 10.0f * strideScale - bounce * 1.6f;

                    // 自由臂（画面左/解剖右手）：带战斗劲道的屈肘矫健摆臂（前摆提拳护胸、后摆劲甩蓄势）！
                    float nearSw = Mathf.Cos(gaitRad + 0.16f); // 远脚触地时，近手到达前方
                    float nearX = -0.125f + nearSw * 0.145f * strideScale;
                    float nearArcLift = nearSw * nearSw * 0.042f + Mathf.Max(0f, nearSw) * 0.068f * strideScale;
                    float nearY = 0.042f + nearArcLift;
                    target.NearHandPos = new Vector2(nearX, nearY);

                    // 持剑臂（画面右）：沉肩蓄势提剑前冲，反向有力摆送 + 重剑压低破风(-36°)延迟微荡！
                    float farSw = -Mathf.Cos(gaitRad + 0.16f);
                    float swordLag = -Mathf.Cos(gaitRad - 0.38f);
                    float farX = RestFarHand.x + farSw * 0.095f * strideScale;
                    float farY = RestFarHand.y + farSw * farSw * 0.025f + Mathf.Max(0f, farSw) * 0.030f - bounce * 0.022f;
                    target.FarHandPos = new Vector2(farX, farY);
                    target.WpWorldRot = RestSwordWorldRot - 4.5f * strideScale + swordLag * 8.5f * strideScale - bounce * 2.0f;
                    blendRate = 26f;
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
                    // 业界顶级 2D 动作游戏旋风斩（《DNF》《冒险岛》《Hades》黄金标准）：
                    // 1) 严禁连续 cos 水平压扁（彻底根绝纸片变形！），人物永远保持 100% 立体饱满宽度，仅在正面风刃最亮掠过胸前的瞬间干净利落 ±1.0 等比翻面！
                    // 2) 大剑随旋转角在「正面横扫（order=+32 霸气近景）」与「绕背回抡（order=-12 纵深退景）」高速切扫！
                    // 3) 前后双层通透手绘风刃环 + 脚底手绘暗黑尘涡与大剑旋转角 1:1 锁步同步，人、剑、风、地尘四位一体！
                    whirlTheta = _stateTime * 19.5f;
                    float cosT = Mathf.Cos(whirlTheta);
                    float sinT = Mathf.Sin(whirlTheta);
                    bool frontPass = sinT >= 0f;

                    // 严格等比 ±1.0 瞬间翻面：0 压扁、0 纸片变形！翻面恰好藏在正面风刃掠过胸前的爆发帧！
                    bodySpinScaleX = frontPass ? 1f : -1f;

                    target.BodyX = sinT * 0.11f;
                    target.BodyY = BasePelvisY - 0.055f + Mathf.Abs(sinT) * 0.035f;
                    target.ScaleX = 1.03f;
                    target.ScaleY = 0.97f;
                    target.TorsoRot = frontPass ? -15f : -9f;
                    target.HeadRot = frontPass ? 6f : -4f;

                    // 双臂舒展平衡，持剑手顺势霸气甩出重剑做 360° 水平斩扫！
                    target.FarHandPos = frontPass
                        ? new Vector2(0.42f, 0.10f)
                        : new Vector2(0.32f, 0.05f);
                    target.NearHandPos = new Vector2(-0.34f, 0.06f);
                    target.WpWorldRot = frontPass ? (-92f + cosT * 7f) : (-84f - cosT * 8f);

                    // 稳健旋步微跃
                    target.FootFarPos = new Vector2(0.25f, GroundFootY + (frontPass ? 0.04f : 0f));
                    target.FootNearPos = new Vector2(-0.23f, GroundFootY + (frontPass ? 0f : 0.04f));
                    target.FootFarRot = -10f;
                    target.FootNearRot = 12f;

                    blendRate = 60f;
                    showWhirl = true;
                    trailOn = false;
                    weaponInFront = frontPass;
                    swordSmearY = frontPass ? 1.18f : 1.02f;
                    weaponDepthScale = frontPass ? 1.08f : 0.90f;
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

            // 1. 应用角色等比镜像翻面（严格 +1 / -1 瞬切，彻底杜绝滑过 0 宽导致的纸片压扁变形！）+ 骨盆、躯干、头部
            if (_bodyPivot != null)
            {
                float nextSx = showWhirl ? bodySpinScaleX : 1f;
                _bodyPivot.localScale = new Vector3(nextSx, 1f, 1f);
            }
            _pelvis.localPosition = new Vector3(_curPose.BodyX, _curPose.BodyY, 0f);
            _pelvis.localScale = new Vector3(_curPose.ScaleX, _curPose.ScaleY, 1f);
            _torso.localRotation = Quaternion.Euler(0f, 0f, _curPose.TorsoRot);
            // 麻绳裤腰随躯干做 45% 柔性共转，彻底杜绝前倾/挥砍时「腰与裤子剪刀错位」！
            if (_srPelvisShorts != null)
                _srPelvisShorts.transform.localRotation = Quaternion.Euler(0f, 0f, _curPose.TorsoRot * 0.45f);
            _headAnchor.localRotation = Quaternion.Euler(0f, 0f, _curPose.HeadRot + _headLagRot);

            // 2. 真实 2-Bone Analytical IK 双腿 + 独立动态短裤裤腿（裤管 100% 随大腿同步摆动，绝不僵硬穿模！）
            Vector2 pelvisRoot = new Vector2(_curPose.BodyX, _curPose.BodyY);
            ApplyLegIK(_thighFar, _srThighFar, _srShortLegFar, _shinFar, _srShinFar, _bootNodeFar,
                pelvisRoot + new Vector2(HipFarLocal.x * _curPose.ScaleX, HipFarLocal.y * _curPose.ScaleY),
                _curPose.FootFarPos, _curPose.FootFarRot, _hasBoots);
            ApplyLegIK(_thighNear, _srThighNear, _srShortLegNear, _shinNear, _srShinNear, _bootNodeNear,
                pelvisRoot + new Vector2(HipNearLocal.x * _curPose.ScaleX, HipNearLocal.y * _curPose.ScaleY),
                _curPose.FootNearPos, _curPose.FootNearRot, _hasBoots);

            if (_srChest.enabled)
            {
                // 上衣随胸廓，只有腰线以下被前腿带动。两侧腿交错时保留近侧遮挡的主导关系。
                float skirtTarget = Mathf.Clamp((_thighNear.right.y * 0.8f + _thighFar.right.y * 0.2f), -1f, 1f) * _hemFlex;
                _hemBend = Mathf.Lerp(_hemBend, skirtTarget, 1f - Mathf.Exp(-14f * dt));
                _srChest.sharedMaterial.SetFloat(PropHemBend, _hemBend);
            }

            // 3. 真实 2-Bone Analytical IK 双臂 + 活肩带联动（肩关节与护肩云肩随摆臂/挥砍实时晃动起伏！）
            // 近侧手前摆 -> 近侧肩顺势前探微耸；持剑手发力 -> 远侧肩同步牵引，彻底告别「死焊铁块肩」！
            Vector2 nearHandDelta = _curPose.NearHandPos - RestNearHand;
            Vector2 farHandDelta = _curPose.FarHandPos - RestFarHand;
            Vector2 dynShldNear = ShldNearLocal + new Vector2(
                Mathf.Clamp(nearHandDelta.x * 0.14f, -0.024f, 0.024f),
                Mathf.Clamp(nearHandDelta.y * 0.11f, -0.018f, 0.022f));
            Vector2 dynShldFar = ShldFarLocal + new Vector2(
                Mathf.Clamp(farHandDelta.x * 0.12f, -0.022f, 0.024f),
                Mathf.Clamp(farHandDelta.y * 0.10f, -0.018f, 0.024f));

            // 肘部自然朝后下方弯折（bendSign = -1）
            ApplyArmIK(_uArmNear, _srUArmNear, _fArmNear, _srFArmNear, dynShldNear, _curPose.NearHandPos, -1f, out _);
            ApplyArmIK(_uArmFar, _srUArmFar, _fArmFar, _srFArmFar, dynShldFar, _curPose.FarHandPos, -1f, out float farForearmRot);

            // 贴身云肩护心片与胸膛同轴微倾(-6.5°)，并随双肩带产生细微呼吸与扭转联动！
            // （而左右两侧大护肩已直接挂在 _uArmNear / _uArmFar 上，100% 严格跟随双臂真实旋转摆动！）
            if (_shldMantleNode != null)
            {
                float collarTwist = Mathf.Clamp((nearHandDelta.x - farHandDelta.x) * 14f, -4.5f, 4.5f);
                float collarShiftX = Mathf.Clamp((nearHandDelta.x + farHandDelta.x) * 0.04f, -0.010f, 0.010f);
                float collarShiftY = Mathf.Clamp((nearHandDelta.y + farHandDelta.y) * 0.035f, -0.010f, 0.012f);
                _shldMantleNode.localPosition = new Vector3(0.012f + collarShiftX, 0.312f + collarShiftY, 0f);
                _shldMantleNode.localRotation = Quaternion.Euler(0f, 0f, -6.5f + collarTwist);
            }

            // 巨剑精确世界朝向 + 手剑一体动态层级切换（含远侧护肩同步切前层，挥砍零穿模！）
            float wpParentRot = _curPose.TorsoRot + farForearmRot;
            _weaponMount.localRotation = Quaternion.Euler(0f, 0f, _curPose.WpWorldRot - wpParentRot);
            _weaponMount.localScale = new Vector3((1f / Mathf.Sqrt(swordSmearY)) * weaponDepthScale, swordSmearY * weaponDepthScale, 1f);

            int wpFrontOrder = showWhirl ? 32 : 22;
            int wpBackOrder = showWhirl ? -12 : -9;
            _srWeapon.sortingOrder = weaponInFront ? wpFrontOrder : wpBackOrder;
            _srUArmFar.sortingOrder = weaponInFront ? 23 : -8;
            if (_srShoulderFar != null) _srShoulderFar.sortingOrder = weaponInFront ? 24 : -5;
            _srFArmFar.sortingOrder = weaponInFront ? 25 : -7;
            _srGloveFar.sortingOrder = weaponInFront ? 26 : -6;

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

            // 7. 人剑风四位一体 3 层手绘旋风斩（手绘地面尘涡锚定 + 前后双层风刃与大剑旋转角 theta 1:1 锁步！）
            _whirlBlend = Mathf.MoveTowards(_whirlBlend, showWhirl ? 1f : 0f, dt * (showWhirl ? 14f : 8f));
            if (_whirlRings != null)
            {
                var frames = ArtLib.GetElementFxFrames("whirl", ArtLib.WhirlFrames, WeaponTier);
                // 帧索引直接由大剑旋转角 whirlTheta 驱动：大剑转满 360°，4 帧风刃精确轮完一圈！
                float normTurn = Mathf.Repeat(whirlTheta / (Mathf.PI * 2f), 1f);
                int syncFrame = Mathf.FloorToInt(normTurn * frames.Length) % frames.Length;
                bool frontPass = Mathf.Sin(whirlTheta) >= 0f;

                for (int i = 0; i < _whirlRings.Length; i++)
                {
                    var r = _whirlRings[i];
                    if (_whirlBlend > 0.005f)
                    {
                        if (i == 0)
                        {
                            // 底层手绘暗黑地面旋风尘土漩涡（绝无塑料双圈白框！通过水平镜像脉动呈现高速卷尘！）
                            r.color = new Color(1f, 1f, 1f, 0.90f * _whirlBlend);
                            float dustFlip = (syncFrame % 2 == 0) ? 1f : -1f;
                            float dustPulse = 0.96f + 0.08f * Mathf.Sin(whirlTheta * 2f);
                            _whirlSpinners[0].localScale = new Vector3(dustFlip * dustPulse, dustPulse, 1f);
                        }
                        else if (i == 1)
                        {
                            // 身后风刃层：大剑绕背时明亮、大剑扫前时柔和收退，立体纵深极强！
                            r.sprite = frames[(syncFrame + 2) % frames.Length];
                            float backAlpha = (frontPass ? 0.56f : 0.92f) * _whirlBlend;
                            r.color = new Color(1f, 1f, 1f, backAlpha);
                            float bob = 1f + Mathf.Sin(whirlTheta) * 0.04f;
                            _whirlSpinners[1].localScale = new Vector3(bob, 1f / bob, 1f);
                        }
                        else
                        {
                            // 身前主风刃层：大剑正面狂扫时全亮锋利切入敌群，与剑锋 100% 同步！
                            r.sprite = frames[syncFrame];
                            float frontAlpha = (frontPass ? 0.96f : 0.52f) * _whirlBlend;
                            r.color = new Color(1f, 1f, 1f, frontAlpha);
                            float bob = 1f - Mathf.Sin(whirlTheta) * 0.05f;
                            _whirlSpinners[2].localScale = new Vector3(bob, 1f / bob, 1f);
                        }
                    }
                    else if (r.color.a > 0f)
                    {
                        r.color = new Color(1f, 1f, 1f, 0f);
                    }
                }
            }
            if (_whirlDebrisPs != null)
            {
                var em = _whirlDebrisPs.emission;
                em.rateOverTime = showWhirl ? 20f : 0f;
                if (showWhirl)
                {
                    var pm = _whirlDebrisPs.main;
                    pm.startColor = GetSlashColor();
                }
            }
        }

        static void ApplyLegIK(Transform thighNode, SpriteRenderer srThigh, SpriteRenderer srShortLeg,
            Transform shinNode, SpriteRenderer srShin, Transform bootNode,
            Vector2 hipPos, Vector2 footSolePos, float footRotDeg, bool hasBoots)
        {
            // 根据鞋底倾角计算真实脚踝关节目标坐标
            Vector2 anklePos = footSolePos + Rotate2D(new Vector2(0f, AnkleHeight), footRotDeg);

            // bendSign = +1：角色朝右，膝盖自然向前(+X)弯曲！
            SolveTwoBoneIK(hipPos, anklePos, LegL1, LegL2, +1f, out Vector2 kneePos, out Vector2 solvedAnkle, out _);

            PlaceLimbSegment(thighNode, srThigh, hipPos, kneePos, ThighSpriteLen, 0.56f);
            // 动态独立裤腿直接套在同大腿节点上，随大腿 100% 实时旋转且完整包覆大腿不露肉边！
            if (srShortLeg != null)
            {
                float thighLen = Mathf.Max(0.02f, (kneePos - hipPos).magnitude);
                srShortLeg.transform.localScale = new Vector3(0.69f, (thighLen / ThighSpriteLen) * 0.98f, 1f);
            }
            PlaceLimbSegment(shinNode, srShin, kneePos, solvedAnkle, ShinSpriteLen, 0.55f);

            // 计算小腿骨真实朝向角（0°=竖直向下，与快靴靴筒天然同轴！）
            Vector2 shinVec = solvedAnkle - kneePos;
            float shinRot = Mathf.Atan2(shinVec.x, -shinVec.y) * Mathf.Rad2Deg;

            // 顶级鞋-腿绝对一致性铁律：
            // 1. 位置直接锁死在小腿真实末端 solvedAnkle（0.000mm 误差，绝不脱离小腿！）
            // 2. 穿上高筒快靴时，靴筒 95% 严格锁死小腿骨轴线 shinRot 同轴转动（任何抬腿、后折、跳劈靴子都 100% 长在腿上！）
            // 3. 裸足时脚踝紧锁小腿末端，脚掌柔和贴合地面倾角
            bootNode.localPosition = new Vector3(solvedAnkle.x, solvedAnkle.y, 0f);
            float finalFootRot = hasBoots
                ? Mathf.LerpAngle(shinRot, footRotDeg, 0.05f)
                : Mathf.LerpAngle(footRotDeg, shinRot * 0.45f, 0.25f);
            bootNode.localRotation = Quaternion.Euler(0f, 0f, finalFootRot);
        }

        static void ApplyArmIK(Transform uArmNode, SpriteRenderer srUArm, Transform fArmNode, SpriteRenderer srFArm,
            Vector2 shldPos, Vector2 handTargetPos, float bendSign, out float forearmRotDeg)
        {
            SolveTwoBoneIK(shldPos, handTargetPos, ArmL1, ArmL2, bendSign, out Vector2 elbowPos, out Vector2 solvedHand, out _);

            // 精悍矫健的武侠少年手臂粗细（彻底告别健美施瓦辛格巨臂！）
            PlaceLimbSegment(uArmNode, srUArm, shldPos, elbowPos, UArmSpriteLen, 0.52f);
            PlaceLimbSegment(fArmNode, srFArm, elbowPos, solvedHand, FArmSpriteLen, 0.50f);

            Vector2 fv = solvedHand - elbowPos;
            forearmRotDeg = Mathf.Atan2(fv.x, -fv.y) * Mathf.Rad2Deg;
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

            // 穿到身上的物件保持原来每个附件的合身尺寸，仅用扫光和界面反馈提示换装。
            foreach (var kv in _slotMats)
            {
                if (!_slotPopTimers.TryGetValue(kv.Key, out float t) || t <= 0f) continue;
                t = Mathf.Max(0f, t - dt);
                _slotPopTimers[kv.Key] = t;
                float u = 1f - t / 0.34f;
                var mats = kv.Value;
                if (_hitFlashTimer <= 0f)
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

    }
}
