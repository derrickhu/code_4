using System;
using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ShadowForge
{
    /// <summary>
    /// 竖屏横版卷轴战场控制器：
    /// 1. 3 层暗黑幽林无缝视差滚动（带平滑加减速阻尼，告别机械急刹）
    /// 2. 精准命中帧打击感（刀锋触敌瞬间同步触发刀光、冲击波、顿帧、震屏与爆火花）
    /// 3. 业界顶级实时换装反馈：槽位→角色身体对应部位品阶流光贝塞尔飞入 + 换装修订号双保险永不漏刷！
    /// </summary>
    public sealed class BattleStageView : MonoBehaviour
    {
        public const float GroundY = 0.65f;

        GameSession _session;
        BattleSim _sim;
        Camera _cam;
        RectTransform _floatCanvas;
        Vector3 _camBasePos;
        Func<EquipSlot, Vector3> _slotScreenPosProvider;
        Action<EquipSlot> _onSlotVisualEquipped;

        public HeroRigView Hero { get; private set; }
        SpiritRigView _spiritRig;
        readonly Dictionary<int, EnemyView> _enemies = new Dictionary<int, EnemyView>();
        readonly Dictionary<int, EnemyUnit> _simUnitMap = new Dictionary<int, EnemyUnit>(16);
        readonly List<int> _enemiesToRemove = new List<int>(8);

        // 3 层视差双拼无限循环 + 平滑滚速 + 章节/秘境动态氛围色 + 6 大首领专属妖域切场底图
        Transform[] _farTiles, _midTiles, _groundTiles;
        Material _farGradeMat, _midGradeMat, _groundGradeMat;
        SpriteRenderer _bossArenaSr;
        SpriteRenderer _bossArenaSkySr;
        SpriteRenderer _bossArenaMistSr;
        SpriteRenderer _bossArenaFloorShadeSr;
        SpriteRenderer _bossArenaUnderSr;
        int _bossArenaChapter = -1;
        float _bossArenaAlpha;
        public event Action<int, EnemyArchetype> OnBossArenaEntered;
        public event Action<int, int> OnSoulCatalystTriggered;
        int _lastThemeKey = -1;
        float _farW, _midW, _groundW;
        float _smoothScrollSpeed;
        int _lastVisualRevision = -1;
        bool _stageVisualHidden;

        // 瞬时特效、光柱、飘字、换装飞入流光、水墨飘落银杏叶
        readonly List<TransientFx> _fxList = new List<TransientFx>();
        readonly Stack<SpriteRenderer> _fxPool = new Stack<SpriteRenderer>(96);
        Material _spriteMaterial;
        int _damageLane;
        static readonly float[] WaveBeats = { 0.13f, 0.43f, 0.75f, 1f };
        static readonly float[] EruptionBeats = { 0.14f, 0.52f, 0.79f, 1f };
        readonly List<LootBeamFx> _lootBeams = new List<LootBeamFx>();
        readonly List<FloatTextFx> _floatTexts = new List<FloatTextFx>();
        readonly List<EquipFlyOrb> _flyOrbs = new List<EquipFlyOrb>();
        readonly List<AmbientLeaf> _ambientLeaves = new List<AmbientLeaf>();

        struct AmbientLeaf
        {
            public Transform Tr;
            public SpriteRenderer Sr;
            public float SpeedX, SpeedY, SwayPhase, SwayAmp, RotSpeed, BaseScale;
        }

        float _hitStopTimer;
        float _shakeTrauma;
        float _slamPunchY;
        float _lastMobCoinFloatTime = -10f;
        float _lastDustFloatTime = -10f;
        SpriteRenderer _screenFlashSr;
        float _screenFlashTimer;
        float _screenFlashDur;
        Color _screenFlashCol;
        // 业界顶级 5 层立体体积护盾系统（L0 透视法阵 + L1 背后凹壳 + L2 前球面菲涅尔六角晶格罩 + L3 真 3D 绕体深度排序灵符 + L4 生成/受击涟漪/碎裂！）
        SpriteRenderer _heroShieldBackSr;
        SpriteRenderer _heroBellAuraSr;
        SpriteRenderer _heroBellSealSr;
        Material _heroShieldBackMat;
        Material _heroShieldFrontMat;
        readonly SpriteRenderer[] _heroShieldOrbs = new SpriteRenderer[3];
        readonly Transform[] _heroShieldOrbTrs = new Transform[3];
        bool _heroShieldWasActive;
        float _heroShieldSpawnTimer;
        float _heroShieldHitFlash;
        Vector2 _heroShieldHitDir = new Vector2(0.58f, 0.08f);

        static readonly int PropShieldBaseCol = Shader.PropertyToID("_BaseColor");
        static readonly int PropShieldRimCol = Shader.PropertyToID("_RimColor");
        static readonly int PropShieldEdgeCol = Shader.PropertyToID("_EdgeDarkColor");
        static readonly int PropShieldHexCol = Shader.PropertyToID("_HexColor");
        static readonly int PropShieldPhase = Shader.PropertyToID("_Phase");
        static readonly int PropShieldHitFlash = Shader.PropertyToID("_HitFlash");
        static readonly int PropShieldHitDir = Shader.PropertyToID("_HitDir");
        static readonly int PropShieldAlpha = Shader.PropertyToID("_AlphaScale");

        struct TransientFx
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public Sprite[] Frames;   // 非空时按生命周期进度自动播 4 帧手绘 Flipbook 形变动画！
            public float[] FrameEnds; // 可选非均匀节拍（每帧结束的归一化 u 节点，如 {0.20, 0.56, 0.80, 1.0}）
            public float Delay;       // >0 时延迟显形
            public float Age, Life;
            public Vector3 Vel, StartScale, EndScale;
            public float ScalePower;  // 缩放缓动幂次（0 默认用 3 次方 EaseOut，越大拉开越迅猛！）
            public float Gravity;     // >0 时受重力抛物线下坠（裂地飞石/火星！）
            public float Drag;        // 空气阻力阻尼
            public float RotSpeed;
            public float FadeStartU;  // 前段保持满亮，后段急速淡出（0..1）
            public bool PinBottom;    // true 时按 sprite.bounds.min.y 绝对锁死底边贴草皮，永不掉进地下！
            public float PinBottomY;
            public bool PinLeft;      // true 时按 sprite.bounds.min.x 绝对锁死左端对齐剑落点！
            public float PinLeftX;
            public Color BaseCol;
        }

        struct LootBeamFx
        {
            public GameObject Go;
            public SpriteRenderer BeamSr;
            public SpriteRenderer IconSr;
            public float Age, Life;
            public Vector3 BasePos;
            public Color Col;
        }

        struct FloatTextFx
        {
            public RectTransform Rt;
            public Text Txt;
            public Outline Out;
            public float Age, Life;
            public Vector2 Vel;
            public float BaseScale;
            public bool IsCrit;
        }

        struct EquipFlyOrb
        {
            public GameObject Go;
            public SpriteRenderer Sr;
            public Vector3 P0, P1, P2;
            public float Age, Life;
            public Color Col;
            public EquipSlot TargetSlot;
        }

        public void Init(GameSession session, Camera cam, RectTransform floatLayer)
        {
            _session = session;
            Init(session.Battle, cam, floatLayer);
        }

        public void Init(BattleSim sim, Camera cam, RectTransform floatLayer)
        {
            _sim = sim;
            _cam = cam;
            _floatCanvas = floatLayer;
            _camBasePos = cam.transform.localPosition;

            BuildParallaxBackground();
            BuildScreenFlashOverlay();
            Hero = HeroRigView.Create(transform, new Vector3(BattleSim.HeroX, GroundY, 0f));
            BuildHeroBuffAuras();
            Hero.OnFootstepDust += pos => SpawnDustPuff(pos, 1, 0.55f);
            SyncHeroVisualEquipment(false);
            _spiritRig = SpiritRigView.Create(transform);
            _spiritRig.SyncEquipped(_sim.ActiveSpiritIds);
            _lastVisualRevision = _sim.EquipVisualRevision;
            UpdateStageThemeIfNeeded();
        }

        void BuildScreenFlashOverlay()
        {
            var go = new GameObject("ScreenImpactFlash");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 3.6f, 0f);
            go.transform.localScale = new Vector3(18f, 18f, 1f);
            _screenFlashSr = go.AddComponent<SpriteRenderer>();
            _screenFlashSr.sprite = ArtLib.WhiteRect;
            _screenFlashSr.sharedMaterial = ArtLib.VfxAdditiveSoftMat;
            _screenFlashSr.sortingOrder = 190;
            _screenFlashSr.color = new Color(1f, 1f, 1f, 0f);
        }

        void BuildHeroBuffAuras()
        {
            Color baseCol = ArtLib.Hex("F2A818");
            Color rimCol = ArtLib.Hex("FFFBE0");
            Color edgeCol = ArtLib.Hex("4A1D03");
            Color hexCol = ArtLib.Hex("FFE066");

            // L0：脚底透视压扁旋转符文法阵（order=89，把结界牢牢锚定在草皮上！）
            var sealGo = new GameObject("HeroBellSeal");
            sealGo.transform.SetParent(transform, false);
            sealGo.transform.localPosition = new Vector3(BattleSim.HeroX + 0.04f, GroundY + 0.03f, 0f);
            _heroBellSealSr = sealGo.AddComponent<SpriteRenderer>();
            _heroBellSealSr.sprite = ArtLib.ShieldSeal;
            _heroBellSealSr.sharedMaterial = ArtLib.VfxAnimeCoreMat;
            _heroBellSealSr.sortingOrder = 89;
            _heroBellSealSr.color = new Color(1f, 0.84f, 0.34f, 0f);
            sealGo.SetActive(false);

            // L1：人物背后的凹面结界内壳（order=94，严格位于主角 SortingGroup=100 之后，建立真 3D 空间包裹感！）
            _heroShieldBackMat = ArtLib.CreateVolumetricShieldMaterial(0, baseCol, rimCol, edgeCol, hexCol, 6.0f);
            var backGo = new GameObject("HeroShieldBackShell");
            backGo.transform.SetParent(transform, false);
            backGo.transform.localPosition = new Vector3(BattleSim.HeroX + 0.04f, GroundY + 1.11f, 0f);
            _heroShieldBackSr = backGo.AddComponent<SpriteRenderer>();
            _heroShieldBackSr.sprite = ArtLib.WhiteRect;
            _heroShieldBackSr.sharedMaterial = _heroShieldBackMat;
            _heroShieldBackSr.sortingOrder = 94;
            _heroShieldBackSr.color = Color.white;
            backGo.SetActive(false);

            // L2：人物前方 3D 球面菲涅尔 + 曲率六角晶格 + 亮底轮廓高对比主罩（order=144）
            _heroShieldFrontMat = ArtLib.CreateVolumetricShieldMaterial(1, baseCol, rimCol, edgeCol, hexCol, 6.2f);
            var bellGo = new GameObject("HeroBellAura");
            bellGo.transform.SetParent(transform, false);
            bellGo.transform.localPosition = new Vector3(BattleSim.HeroX + 0.04f, GroundY + 1.11f, 0f);
            _heroBellAuraSr = bellGo.AddComponent<SpriteRenderer>();
            _heroBellAuraSr.sprite = ArtLib.WhiteRect;
            _heroBellAuraSr.sharedMaterial = _heroShieldFrontMat;
            _heroBellAuraSr.sortingOrder = 144;
            _heroBellAuraSr.color = Color.white;
            bellGo.SetActive(false);

            // L3：3 枚真 3D 倾斜轨道绕体灵符（随 sin(θ) 实时翻转 sortingOrder 93 ↔ 148，穿行主角前后！）
            for (int k = 0; k < 3; k++)
            {
                var orbGo = new GameObject($"HeroShieldOrb_{k}");
                orbGo.transform.SetParent(transform, false);
                var sr = orbGo.AddComponent<SpriteRenderer>();
                sr.sprite = ArtLib.EnergyShard;
                sr.sharedMaterial = ArtLib.VfxAnimeCoreMat;
                sr.sortingOrder = 148;
                sr.color = ArtLib.Hex("FFE680");

                // 灵符内置星芒光核
                var coreGo = new GameObject("Core");
                coreGo.transform.SetParent(orbGo.transform, false);
                coreGo.transform.localPosition = Vector3.zero;
                coreGo.transform.localScale = Vector3.one * 0.72f;
                var csr = coreGo.AddComponent<SpriteRenderer>();
                csr.sprite = ArtLib.SparkStar;
                csr.sharedMaterial = ArtLib.VfxAdditiveMat;
                csr.sortingOrder = 1;
                csr.color = new Color(1f, 0.98f, 0.85f, 0.92f);

                _heroShieldOrbs[k] = sr;
                _heroShieldOrbTrs[k] = orbGo.transform;
                orbGo.SetActive(false);
            }
        }

        void TickHeroBuffAuras()
        {
            if (_heroBellAuraSr == null || _sim == null) return;
            bool hasShield = _sim.HeroShield > 0 && _sim.HeroShieldTimer > 0f;
            bool hasFrenzy = _sim.FrenzyTimer > 0f;
            bool active = hasShield || hasFrenzy;

            if (active && !_heroShieldWasActive)
                _heroShieldSpawnTimer = 0.24f;
            _heroShieldWasActive = active;

            if (_heroBellAuraSr.gameObject.activeSelf != active)
                _heroBellAuraSr.gameObject.SetActive(active);
            if (_heroShieldBackSr != null && _heroShieldBackSr.gameObject.activeSelf != active)
                _heroShieldBackSr.gameObject.SetActive(active);
            if (_heroBellSealSr != null && _heroBellSealSr.gameObject.activeSelf != active)
                _heroBellSealSr.gameObject.SetActive(active);
            for (int k = 0; k < 3; k++)
            {
                if (_heroShieldOrbTrs[k] != null && _heroShieldOrbTrs[k].gameObject.activeSelf != active)
                    _heroShieldOrbTrs[k].gameObject.SetActive(active);
            }
            if (!active) return;

            float dt = Time.deltaTime;
            if (_heroShieldSpawnTimer > 0f)
                _heroShieldSpawnTimer = Mathf.Max(0f, _heroShieldSpawnTimer - dt);
            if (_heroShieldHitFlash > 0f)
                _heroShieldHitFlash = Mathf.Max(0f, _heroShieldHitFlash - dt / 0.36f);

            // 生成回弹缩放（EaseOutBack 从地面法阵撑开！）
            float spawnU = 1f - (_heroShieldSpawnTimer / 0.24f);
            float spawnEase = spawnU >= 1f ? 1f : (1f + 2.1f * Mathf.Pow(spawnU - 1f, 3f) + 1.1f * Mathf.Pow(spawnU - 1f, 2f));
            float spawnScale = Mathf.Lerp(0.45f, 1.0f, spawnEase);

            float t = Time.time;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 5.2f);
            float remainSec = hasShield ? _sim.HeroShieldTimer : _sim.FrenzyTimer;
            float fadeOut = Mathf.Clamp01(remainSec / 0.55f);
            // 残余盾量不足 25% 时轻微高频闪烁预警即将破盾
            float lowFlicker = (hasShield && _sim.HeroShieldTimer < 1.2f) ? (0.76f + 0.24f * Mathf.Sin(t * 24f)) : 1f;
            float alphaScale = fadeOut * lowFlicker * (hasShield ? 1.02f : 0.78f);

            // 护盾色系随状态实时切换：玄甲金钟（鎏金暖玉）/ 金钟血怒（炽焰鎏金）/ 纯血怒（赤炎战意）
            Color baseCol, rimCol, edgeCol, hexCol, orbCol;
            if (hasFrenzy && !hasShield)
            {
                baseCol = ArtLib.Hex("E83A1E");
                rimCol = ArtLib.Hex("FFE6A3");
                edgeCol = ArtLib.Hex("4D0806");
                hexCol = ArtLib.Hex("FF7E38");
                orbCol = ArtLib.Hex("FF6A38");
            }
            else if (hasFrenzy)
            {
                baseCol = ArtLib.Hex("FA8218");
                rimCol = ArtLib.Hex("FFF6C4");
                edgeCol = ArtLib.Hex("541604");
                hexCol = ArtLib.Hex("FFD254");
                orbCol = ArtLib.Hex("FFB442");
            }
            else
            {
                baseCol = ArtLib.Hex("F2A818");
                rimCol = ArtLib.Hex("FFFBE0");
                edgeCol = ArtLib.Hex("4A1D03");
                hexCol = ArtLib.Hex("FFE478");
                orbCol = ArtLib.Hex("FFE88A");
            }

            // 紧贴身形的轻盈护体罡气尺寸（1.62×1.88 严丝贴合侠客身姿，告别笨重塑料大泡泡！）
            Vector3 domeCenter = new Vector3(BattleSim.HeroX + 0.03f, GroundY + 0.96f, 0f);
            float w = (1.62f + 0.03f * pulse) * spawnScale;
            float h = (1.88f + 0.03f * pulse) * spawnScale;
            Vector3 domeScale = new Vector3(w, h, 1f);

            void ApplyShieldMat(Material mat, float aMul)
            {
                if (mat == null) return;
                mat.SetColor(PropShieldBaseCol, baseCol);
                mat.SetColor(PropShieldRimCol, rimCol);
                mat.SetColor(PropShieldEdgeCol, edgeCol);
                mat.SetColor(PropShieldHexCol, hexCol);
                mat.SetFloat(PropShieldPhase, t);
                mat.SetFloat(PropShieldHitFlash, _heroShieldHitFlash);
                mat.SetVector(PropShieldHitDir, new Vector4(_heroShieldHitDir.x, _heroShieldHitDir.y, 0f, 0f));
                mat.SetFloat(PropShieldAlpha, alphaScale * aMul);
            }

            ApplyShieldMat(_heroShieldBackMat, 0.26f);
            ApplyShieldMat(_heroShieldFrontMat, 0.78f);

            _heroShieldBackSr.transform.localPosition = domeCenter;
            _heroShieldBackSr.transform.localScale = domeScale * 1.01f;

            _heroBellAuraSr.transform.localPosition = domeCenter;
            _heroBellAuraSr.transform.localScale = domeScale;

            // L0 地面法阵：轻盈贴地小巧符环，不喧宾夺主
            if (_heroBellSealSr != null)
            {
                _heroBellSealSr.color = new Color(hexCol.r, hexCol.g, hexCol.b, (0.38f + 0.14f * pulse) * fadeOut);
                _heroBellSealSr.transform.localPosition = new Vector3(BattleSim.HeroX + 0.03f, GroundY + 0.02f, 0f);
                _heroBellSealSr.transform.localScale = new Vector3(1.06f * spawnScale, 0.30f * spawnScale, 1f);
                _heroBellSealSr.transform.localRotation = Quaternion.Euler(0f, 0f, -t * 32f);
            }

            // L3 3 枚纤巧倾斜绕体灵光（紧贴身周 0.86 轨道，穿行主角前后）
            const float tiltRad = 14f * Mathf.Deg2Rad;
            float cosT = Mathf.Cos(tiltRad);
            float sinT = Mathf.Sin(tiltRad);
            for (int k = 0; k < 3; k++)
            {
                var orbTr = _heroShieldOrbTrs[k];
                var orbSr = _heroShieldOrbs[k];
                if (orbTr == null || orbSr == null) continue;
                float ang = t * 2.5f + k * (Mathf.PI * 2f / 3f);
                float ex = Mathf.Cos(ang) * 0.86f * spawnScale;
                float ey = Mathf.Sin(ang) * 0.24f * spawnScale;
                float ox = ex * cosT - ey * sinT;
                float oy = ex * sinT + ey * cosT;
                float zDepth = -Mathf.Sin(ang); // +1 在前，-1 在后

                orbTr.localPosition = new Vector3(domeCenter.x + ox, domeCenter.y - 0.04f + oy, 0f);
                float oSc = Mathf.Lerp(0.13f, 0.20f, 0.5f + 0.5f * zDepth) * spawnScale;
                orbTr.localScale = new Vector3(oSc, oSc * 1.24f, 1f);
                orbTr.localRotation = Quaternion.Euler(0f, 0f, Mathf.Cos(ang) * -18f);

                bool inFront = zDepth >= 0f;
                orbSr.sortingOrder = inFront ? 148 : 93;
                float dim = inFront ? 1.0f : 0.72f;
                orbSr.color = new Color(orbCol.r * dim, orbCol.g * dim, orbCol.b * dim, (inFront ? 0.78f : 0.45f) * fadeOut);
            }
        }

        void TriggerHeroShieldHitFx(int absorbed, bool broken)
        {
            _heroShieldHitFlash = 1.0f;
            _heroShieldHitDir = new Vector2(0.56f, UnityEngine.Random.Range(-0.18f, 0.24f));
            Vector3 impactPos = new Vector3(BattleSim.HeroX + 0.88f, GroundY + 1.08f + UnityEngine.Random.Range(-0.18f, 0.22f), 0f);
            Color gold = ArtLib.Hex("FFE678");
            SpawnHitSparks(impactPos, gold, broken ? 10 : 5);
            SpawnShockwave(impactPos, gold, broken ? 2.1f : 1.25f);
            if (absorbed > 0)
                SpawnFloatingText($"格挡 {absorbed}", impactPos + new Vector3(-0.15f, 0.42f, 0f), ArtLib.Hex("FFF2A6"), 0.88f, false);

            if (broken)
            {
                // 护盾碎裂：8 枚结界能量碎片四散抛飞 + 震屏反馈！
                Vector3 center = new Vector3(BattleSim.HeroX + 0.04f, GroundY + 1.11f, 0f);
                SpawnShockwave(center, ArtLib.Hex("FFD84A"), 2.8f);
                AddShake(0.26f);
                for (int i = 0; i < 8; i++)
                {
                    float a = (i / 8f) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
                    float spd = UnityEngine.Random.Range(3.2f, 5.6f);
                    Vector3 pos = center + new Vector3(Mathf.Cos(a) * 0.72f, Mathf.Sin(a) * 0.72f, 0f);
                    var shardSr = CreateFxObj("ShieldShard", pos, a * Mathf.Rad2Deg, ArtLib.EnergyShard, 149, ArtLib.Hex("FFE57A"), FxMatKind.AnimeCore);
                    _fxList.Add(new TransientFx
                    {
                        Go = shardSr.gameObject,
                        Sr = shardSr,
                        Life = 0.46f,
                        Vel = new Vector3(Mathf.Cos(a) * spd, Mathf.Sin(a) * spd + 1.8f, 0f),
                        StartScale = new Vector3(0.30f, 0.36f, 1f),
                        EndScale = new Vector3(0.06f, 0.08f, 1f),
                        RotSpeed = UnityEngine.Random.Range(-420f, 420f),
                        Gravity = 11.5f,
                        Drag = 1.8f,
                        FadeStartU = 0.35f,
                        BaseCol = ArtLib.Hex("FFE57A")
                    });
                }
                ProceduralSfx.I?.Play("crit", 0.58f);
            }
            else
            {
                ProceduralSfx.I?.Play("upgrade", 0.38f);
            }
        }

        public void TriggerScreenFlash(Color col, float alpha, float dur)
        {
            _screenFlashCol = new Color(col.r, col.g, col.b, alpha);
            _screenFlashDur = Mathf.Max(0.02f, dur);
            _screenFlashTimer = _screenFlashDur;
        }

        public void BindHudCallbacks(Func<EquipSlot, Vector3> slotScreenPosProvider, Action<EquipSlot> onSlotVisualEquipped)
        {
            _slotScreenPosProvider = slotScreenPosProvider;
            _onSlotVisualEquipped = onSlotVisualEquipped;
        }

        public void SyncCameraBase(Vector3 basePos) => _camBasePos = basePos;

        void BuildParallaxBackground()
        {
            var bgRoot = new GameObject("ParallaxBg").transform;
            bgRoot.SetParent(transform, false);

            // 严格执行「冷暖 + 饱和度 + 明度」三层视觉分层法则（非破坏 Shader 调色）：
            // L0 远山压饱和(0.66) + 清冷青岚空气透视退后，彻底不再和前景主角/技能抢视线；
            // L0.5 中景微冷退后(0.82)，留出银杏点睛暖意；
            // L1 地面压饱和(0.78) + 微冷去闷黄，让前景英雄、火焰 Boss 与墨火旋风瞬间「图底分离」！
            Color mistCol = new Color(0.86f, 0.91f, 0.94f, 1f);
            _farGradeMat = ArtLib.CreateStageLayerGradeMaterial(0.66f, new Color(0.88f, 0.93f, 0.98f, 1f), mistCol, 0.28f);
            _midGradeMat = ArtLib.CreateStageLayerGradeMaterial(0.82f, new Color(0.91f, 0.94f, 0.96f, 1f), mistCol, 0.08f);
            _groundGradeMat = ArtLib.CreateStageLayerGradeMaterial(0.78f, new Color(0.85f, 0.90f, 0.89f, 1f), mistCol, 0.0f);

            _farTiles = BuildLayer(bgRoot, "BgFar", ArtLib.Load("Bg/bg_far"), 4.95f, 1.96f, -60, out _farW, Color.white, _farGradeMat);
            _midTiles = BuildLayer(bgRoot, "BgMid", ArtLib.Load("Bg/bg_mid"), GroundY - 0.04f, 1.18f, -45, out _midW, Color.white, _midGradeMat);
            _groundTiles = BuildLayer(bgRoot, "BgGround", ArtLib.Load("Bg/bg_ground"), GroundY - 0.54f, 1.18f, -25, out _groundW, Color.white, _groundGradeMat);

            var under = new GameObject("UnderFill");
            under.transform.SetParent(bgRoot, false);
            under.transform.localPosition = new Vector3(0f, -4.5f, 0f);
            under.transform.localScale = new Vector3(18f, 9f, 1f);
            var uSr = under.AddComponent<SpriteRenderer>();
            uSr.sprite = ArtLib.WhiteRect;
            uSr.color = ArtLib.Hex("231E1A");
            uSr.sortingOrder = -24;

            BuildBossArenaLayer(bgRoot);
            BuildAmbientGinkgoLeaves(bgRoot);
        }

        void BuildBossArenaLayer(Transform parent)
        {
            var arenaRoot = new GameObject("BossArenaLayer").transform;
            arenaRoot.SetParent(parent, false);

            // 全面屏顶部天幕延伸层（保证 20:9 超长屏顶部毫无接缝）
            var skyGo = new GameObject("BossArenaSkyCap");
            skyGo.transform.SetParent(arenaRoot, false);
            skyGo.transform.localPosition = new Vector3(0f, 6.2f, 0f);
            skyGo.transform.localScale = new Vector3(18f, 14f, 1f);
            _bossArenaSkySr = skyGo.AddComponent<SpriteRenderer>();
            _bossArenaSkySr.sprite = ArtLib.WhiteRect;
            _bossArenaSkySr.sortingOrder = -22;
            _bossArenaSkySr.color = new Color(0.10f, 0.06f, 0.07f, 0f);

            // 6 大首领专属国潮水墨妖域主底图（sortingOrder=-20 完整覆盖常规视差，严格位于角色/影子/特效之下）
            var mainGo = new GameObject("BossArenaBackdrop");
            mainGo.transform.SetParent(arenaRoot, false);
            mainGo.transform.localPosition = new Vector3(0f, GroundY + 0.08f, 0f);
            mainGo.transform.localScale = Vector3.one * 2.46f;
            _bossArenaSr = mainGo.AddComponent<SpriteRenderer>();
            _bossArenaSr.sprite = ArtLib.Load("Bg/boss_arena_0");
            _bossArenaSr.sortingOrder = -20;
            _bossArenaSr.color = new Color(1f, 1f, 1f, 0f);

            // 上半高空冷月清雾层（sortingOrder=-18，严控位于 GroundY+2.55 以上高空远景，绝不渗入下方战斗区，全面屏/标准屏稳定拉开冷远景 vs 暖前景光影分离！）
            var mistGo = new GameObject("BossArenaSkyMist");
            mistGo.transform.SetParent(arenaRoot, false);
            mistGo.transform.localPosition = new Vector3(0f, GroundY + 5.15f, 0f);
            mistGo.transform.localScale = new Vector3(17.2f, 5.2f, 1f);
            _bossArenaMistSr = mistGo.AddComponent<SpriteRenderer>();
            _bossArenaMistSr.sprite = ArtLib.CircleSoft;
            _bossArenaMistSr.sortingOrder = -18;
            _bossArenaMistSr.color = new Color(0.88f, 0.92f, 0.97f, 0f);

            // 前景战斗带墨韵地影托底（sortingOrder=-18，紧贴脚下石台轻压地色，让侠客/首领剪影与刀光火浪更具视觉冲击力！）
            var floorShadeGo = new GameObject("BossArenaFloorShade");
            floorShadeGo.transform.SetParent(arenaRoot, false);
            floorShadeGo.transform.localPosition = new Vector3(0f, GroundY + 0.35f, 0f);
            floorShadeGo.transform.localScale = new Vector3(16.4f, 3.2f, 1f);
            _bossArenaFloorShadeSr = floorShadeGo.AddComponent<SpriteRenderer>();
            _bossArenaFloorShadeSr.sprite = ArtLib.CircleSoft;
            _bossArenaFloorShadeSr.sortingOrder = -18;
            _bossArenaFloorShadeSr.color = new Color(0.06f, 0.04f, 0.03f, 0f);

            // 底部石台衔接压暗层（顺滑过渡到下半屏羊皮纸面板，零露边）
            var lowGo = new GameObject("BossArenaUnderFill");
            lowGo.transform.SetParent(arenaRoot, false);
            lowGo.transform.localPosition = new Vector3(0f, -4.65f, 0f);
            lowGo.transform.localScale = new Vector3(18f, 8.2f, 1f);
            _bossArenaUnderSr = lowGo.AddComponent<SpriteRenderer>();
            _bossArenaUnderSr.sprite = ArtLib.WhiteRect;
            _bossArenaUnderSr.sortingOrder = -19;
            _bossArenaUnderSr.color = new Color(0.08f, 0.07f, 0.07f, 0f);
        }

        const int ArenaChapterCrystalMine = 100;
        const int ArenaChapterSwordTower = 101;
        const int ArenaChapterMartialArena = 102;

        bool IsBossArenaActive(out int chapterIdx)
        {
            chapterIdx = 0;
            if (_sim == null) return false;
            if (_sim.Mode == BattleMode.DungeonDustMine)
            {
                chapterIdx = ArenaChapterCrystalMine;
                return true;
            }
            if (_sim.Mode == BattleMode.DungeonArena)
            {
                chapterIdx = ArenaChapterMartialArena;
                return true;
            }
            if (_sim.Mode == BattleMode.DungeonEndlessTower)
            {
                // 每 5 层直面大妖首领切入对应章节妖域；常规层全员落位云端【无尽剑塔】专属实景，绝不退回主线绿草地！
                if (_sim.DungeonFloor % 5 == 0)
                {
                    chapterIdx = Mathf.Clamp((Math.Max(1, _sim.DungeonFloor) - 1) % EnemyCatalog.TotalChapters, 0, EnemyCatalog.TotalChapters - 1);
                    return true;
                }
                chapterIdx = ArenaChapterSwordTower;
                return true;
            }
            if (_sim.Mode == BattleMode.DungeonBossBounty)
            {
                chapterIdx = Mathf.Clamp((Math.Max(1, _sim.DungeonFloor) - 1) % EnemyCatalog.TotalChapters, 0, EnemyCatalog.TotalChapters - 1);
                return true;
            }
            if (_sim.Mode == BattleMode.DungeonGuildBoss)
            {
                chapterIdx = 5;
                return true;
            }
            bool isBossScene = _sim.Mode == BattleMode.MainCampaign
                               && (_sim.Phase == BattlePhase.BossIntro || _sim.Phase == BattlePhase.BossFight || _sim.Phase == BattlePhase.StageClear);
            if (!isBossScene) return false;

            // 优先取场上真实首领所属章节，确保主线首领 100% 匹配专属妖域场景！
            for (int i = 0; i < _sim.Enemies.Count; i++)
            {
                var u = _sim.Enemies[i];
                if (u != null && u.IsBoss)
                {
                    chapterIdx = Mathf.Clamp(EnemyCatalog.Get(u.Type).HomeChapter, 0, EnemyCatalog.TotalChapters - 1);
                    return true;
                }
            }
            EnemyCatalog.ResolveStageChapter(_sim.StageIndex, out chapterIdx, out _, out _, out _);
            return true;
        }

        void ApplyBossArenaTheme(int chIdx)
        {
            if (_bossArenaSr == null) return;
            bool isCustomDungeonBg = chIdx == ArenaChapterCrystalMine || chIdx == ArenaChapterSwordTower || chIdx == ArenaChapterMartialArena;
            if (!isCustomDungeonBg)
                chIdx = Mathf.Clamp(chIdx, 0, EnemyCatalog.TotalChapters - 1);
            if (_bossArenaChapter == chIdx) return;
            _bossArenaChapter = chIdx;

            string bgKey;
            if (chIdx == ArenaChapterCrystalMine)
                bgKey = "Bg/dungeon_mine_bg";
            else if (chIdx == ArenaChapterSwordTower)
                bgKey = "Bg/dungeon_tower_bg";
            else if (chIdx == ArenaChapterMartialArena)
                bgKey = "Bg/dungeon_arena_bg";
            else
                EnemyCatalog.GetBossArenaInfo(chIdx, out _, out bgKey);

            var sp = ArtLib.Load(bgKey) ?? ArtLib.Load("Bg/boss_arena_0");
            if (sp != null) _bossArenaSr.sprite = sp;
        }

        static Color GetBossArenaSkyColor(int chIdx) => chIdx switch
        {
            ArenaChapterCrystalMine => ArtLib.Hex("341C28"),  // 幽暗地下红晶矿洞穹顶（留出柔和紫红岩壁反光，防全面屏顶部死黑）
            ArenaChapterSwordTower => ArtLib.Hex("15172A"),   // 云端无尽剑塔暮紫苍穹
            ArenaChapterMartialArena => ArtLib.Hex("24150E"), // 山巅演武剑台暖金晚霞
            0 => ArtLib.Hex("241413"), // 赤炎焚林夜空
            1 => ArtLib.Hex("1D222D"), // 玄铁古峰雷云
            2 => ArtLib.Hex("24111A"), // 血月荒殿绯夜
            3 => ArtLib.Hex("0F1E1A"), // 幽冥骨渊瘴夜
            4 => ArtLib.Hex("111D2D"), // 寒霜断剑玄空
            _ => ArtLib.Hex("230E0D"), // 九幽焚天赤冥
        };

        static Color GetBossClimateParticleColor(int chIdx) => chIdx switch
        {
            ArenaChapterCrystalMine => ArtLib.Hex("FF6B8A"),  // 赤晶浮尘星芒
            ArenaChapterSwordTower => ArtLib.Hex("9EE6FF"),   // 剑塔青紫剑气星尘
            ArenaChapterMartialArena => ArtLib.Hex("FFCE70"), // 演武金霞银杏火星
            0 => ArtLib.Hex("FF7E38"), // 炽炎余烬
            1 => ArtLib.Hex("FFD878"), // 金雷浮尘
            2 => ArtLib.Hex("FF3D5E"), // 血月绯瓣
            3 => ArtLib.Hex("5CFF9D"), // 幽冥鬼火
            4 => ArtLib.Hex("A8F4FF"), // 寒霜冰晶
            _ => ArtLib.Hex("FF5824"), // 九幽熔星
        };

        void TickBossArenaTransition(float dt)
        {
            if (_bossArenaSr == null) return;
            bool wantArena = IsBossArenaActive(out int chIdx);
            if (wantArena) ApplyBossArenaTheme(chIdx);

            float targetAlpha = wantArena ? 1f : 0f;
            // 秘境模式 0 帧立刻满屏呈现专属场景（杜绝任何 0.36s 半透明主线草地穿帮！）
            if (wantArena && _sim != null && _sim.Mode != BattleMode.MainCampaign)
                _bossArenaAlpha = 1f;
            else
                _bossArenaAlpha = Mathf.MoveTowards(_bossArenaAlpha, targetAlpha, dt * (wantArena ? 2.8f : 2.2f));

            float a = _bossArenaAlpha;
            _bossArenaSr.color = new Color(1.00f, 0.98f, 0.97f, a);
            if (_bossArenaSkySr != null)
            {
                Color sky = GetBossArenaSkyColor(_bossArenaChapter >= 0 ? _bossArenaChapter : 0);
                sky.a = a;
                _bossArenaSkySr.color = sky;
            }
            if (_bossArenaUnderSr != null)
                _bossArenaUnderSr.color = new Color(0.08f, 0.07f, 0.07f, a);
            bool isDungeonBannerMode = _sim != null && _sim.Mode != BattleMode.MainCampaign;
            if (_bossArenaMistSr != null)
            {
                if (_bossArenaChapter == ArenaChapterSwordTower)
                    _bossArenaMistSr.color = new Color(0.86f, 0.90f, 0.96f, 0.10f * a);
                else if (isDungeonBannerMode)
                    // 秘境/悬赏/演武模式顶部已有深墨进度横幅：压暗冷景高空，与下方暖色聚光战斗带拉开清晰层次！
                    _bossArenaMistSr.color = new Color(0.07f, 0.09f, 0.13f, 0.42f * a);
                else
                    _bossArenaMistSr.color = new Color(0.88f, 0.92f, 0.97f, 0.56f * a);
            }
            if (_bossArenaFloorShadeSr != null)
            {
                if (_bossArenaChapter == ArenaChapterSwordTower)
                    _bossArenaFloorShadeSr.color = new Color(0.06f, 0.04f, 0.03f, 0.06f * a);
                else if (isDungeonBannerMode)
                    // 秘境/悬赏/演武舞台暖金聚光：提亮前景对战带与人物刀光，彻底告别洞窟/擂台上下发平！
                    _bossArenaFloorShadeSr.color = new Color(1.00f, 0.91f, 0.74f, 0.34f * a);
                else
                    _bossArenaFloorShadeSr.color = new Color(0.06f, 0.04f, 0.03f, 0.26f * a);
            }

            // 切入妖域时附带微妙呼吸镜头构图落位（2.54 -> 2.46 沉稳定焦）
            float sc = Mathf.Lerp(2.54f, 2.46f, a) + Mathf.Sin(Time.time * 0.7f) * 0.012f * a;
            _bossArenaSr.transform.localScale = Vector3.one * sc;
            float swayX = Mathf.Sin(Time.time * 0.45f) * 0.08f * a;
            _bossArenaSr.transform.localPosition = new Vector3(swayX, GroundY + 0.08f, 0f);
        }

        void BuildAmbientGinkgoLeaves(Transform parent)
        {
            var leafRoot = new GameObject("GinkgoLeaves").transform;
            leafRoot.SetParent(parent, false);
            var sp = ArtLib.GinkgoLeaf;
            for (int i = 0; i < 9; i++)
            {
                var go = new GameObject($"Leaf_{i}");
                go.transform.SetParent(leafRoot, false);
                float x = -4.6f + i * 1.15f;
                float y = GroundY + 0.8f + (i % 4) * 1.25f;
                go.transform.localPosition = new Vector3(x, y, 0f);
                float sc = 0.34f + (i % 3) * 0.11f;
                go.transform.localScale = Vector3.one * sc;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp;
                sr.sortingOrder = (i % 3 == 0) ? 145 : -30; // 少数前景飘叶 + 多数中景飘叶，拉出空间纵深
                sr.color = new Color(1f, 0.96f, 0.84f, (i % 3 == 0) ? 0.92f : 0.82f);
                _ambientLeaves.Add(new AmbientLeaf
                {
                    Tr = go.transform,
                    Sr = sr,
                    SpeedX = 0.55f + (i % 3) * 0.22f,
                    SpeedY = 0.24f + (i % 4) * 0.08f,
                    SwayPhase = i * 1.37f,
                    SwayAmp = 0.28f + (i % 2) * 0.14f,
                    RotSpeed = (i % 2 == 0 ? 1f : -1f) * (38f + (i % 3) * 18f),
                    BaseScale = sc
                });
            }
        }

        void TickAmbientLeaves(float dt)
        {
            float t = Time.time;
            float scrollBoost = _smoothScrollSpeed * 0.28f;
            bool inBossClimate = _bossArenaAlpha > 0.35f;
            bool risingEmbers = inBossClimate && (_bossArenaChapter == 0 || _bossArenaChapter == 3 || _bossArenaChapter == 5);
            Color climateCol = inBossClimate ? GetBossClimateParticleColor(_bossArenaChapter >= 0 ? _bossArenaChapter : 0) : new Color(1f, 0.96f, 0.84f, 1f);
            for (int i = 0; i < _ambientLeaves.Count; i++)
            {
                var lf = _ambientLeaves[i];
                var p = lf.Tr.localPosition;
                if (risingEmbers)
                {
                    // 赤炎/幽冥/九幽妖域：飘叶化作向上升腾的火星余烬/鬼火！
                    p.x -= (lf.SpeedX * 0.45f) * dt;
                    p.y += (lf.SpeedY * 1.65f) * dt;
                    p.x += Mathf.Sin(t * 2.6f + lf.SwayPhase) * lf.SwayAmp * dt;
                    if (p.y > GroundY + 6.4f || p.x < -4.9f)
                    {
                        p.x = -3.8f + (i * 0.95f) % 8.2f;
                        p.y = GroundY + 0.10f + (i % 3) * 0.35f;
                    }
                }
                else
                {
                    p.x -= (lf.SpeedX + scrollBoost) * dt;
                    p.y -= lf.SpeedY * (inBossClimate ? 1.25f : 1f) * dt;
                    p.y += Mathf.Sin(t * 2.1f + lf.SwayPhase) * lf.SwayAmp * dt;
                    if (p.x < -4.9f || p.y < GroundY - 0.15f)
                    {
                        p.x = 4.6f + (i % 3) * 0.55f;
                        p.y = GroundY + 2.6f + (i % 4) * 1.15f;
                    }
                }
                lf.Tr.localPosition = p;
                lf.Tr.Rotate(0f, 0f, lf.RotSpeed * dt);
                float flip = risingEmbers ? 0.72f : (0.65f + 0.35f * Mathf.Cos(t * 3.1f + lf.SwayPhase));
                float scMul = risingEmbers ? 0.62f : 1f;
                lf.Tr.localScale = new Vector3(lf.BaseScale * scMul, lf.BaseScale * scMul * flip, 1f);
                if (lf.Sr != null)
                {
                    float baseA = (i % 3 == 0) ? 0.90f : 0.78f;
                    lf.Sr.color = new Color(climateCol.r, climateCol.g, climateCol.b, baseA);
                }
            }
        }

        Transform[] BuildLayer(Transform parent, string name, Sprite sp, float y, float scale, int order, out float tileWidth, Color tint, Material mat = null)
        {
            var tiles = new Transform[3];
            tileWidth = sp != null ? sp.bounds.size.x * scale : 10f;
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject($"{name}_{i}");
                go.transform.SetParent(parent, false);
                go.transform.localPosition = new Vector3((i - 1) * tileWidth, y, 0f);
                go.transform.localScale = Vector3.one * scale;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sp != null ? sp : ArtLib.WhiteRect;
                sr.color = tint;
                if (mat != null) sr.sharedMaterial = mat;
                sr.sortingOrder = order;
                tiles[i] = go.transform;
            }
            return tiles;
        }

        void ScrollLayer(Transform[] tiles, float tileW, float deltaX)
        {
            if (tiles == null || tileW <= 0.1f) return;
            for (int i = 0; i < tiles.Length; i++)
            {
                var p = tiles[i].localPosition;
                p.x -= deltaX;
                if (p.x < -tileW * 1.5f) p.x += tileW * 3f;
                tiles[i].localPosition = p;
            }
        }

        public void Tick(float unscaledDt, bool stageVisualHidden = false)
        {
            _stageVisualHidden = stageVisualHidden;
            float battleDt = unscaledDt;
            if (_hitStopTimer > 0f)
            {
                _hitStopTimer = Mathf.Max(0f, _hitStopTimer - unscaledDt);
                battleDt = 0f;
            }

            if (battleDt > 0f)
            {
                if (_session != null) _session.Tick(battleDt);
                else _sim.Tick(battleDt);
                ConsumeSimEvents();
                ConsumeMetaEvents();
                UpdateStageThemeIfNeeded();

                // 双保险换装一致性校对：确保任何途径改过 Equipped 或外观幻化都 100% 同步到主角身上
                if (_lastVisualRevision != _sim.EquipVisualRevision)
                {
                    _lastVisualRevision = _sim.EquipVisualRevision;
                    SyncHeroVisualEquipment(false);
                }

                // 暂停期间或全屏不透明殿堂遮盖战场时跳过背后视差/角色/怪物视觉更新（战斗逻辑照常挂机结算，节省 50% 帧耗与 GC！）
                if (!_sim.IsPaused && !stageVisualHidden)
                {
                    // 平滑阻尼滚动（自然起跑与遇敌缓冲减速，告别突兀急刹）
                    float targetScroll = _sim.ScrollSpeed;
                    _smoothScrollSpeed = Mathf.Lerp(_smoothScrollSpeed, targetScroll, 1f - Mathf.Exp(-12f * battleDt));
                    if (_smoothScrollSpeed < 0.02f) _smoothScrollSpeed = 0f;

                    float scroll = _smoothScrollSpeed * battleDt * _sim.SpeedScale;
                    if (scroll > 0.0001f)
                    {
                        ScrollLayer(_farTiles, _farW, scroll * 0.18f);
                        ScrollLayer(_midTiles, _midW, scroll * 0.48f);
                        ScrollLayer(_groundTiles, _groundW, scroll * 1.00f);
                    }

                    bool isRunning = _smoothScrollSpeed > 0.35f || _sim.Phase == BattlePhase.Running || _sim.Phase == BattlePhase.StageClear;
                    if (_sim.Phase == BattlePhase.Defeated) Hero.PlayAnim(HeroAnimState.Die);
                    Hero.TickVisual(battleDt * _sim.SpeedScale, isRunning, _smoothScrollSpeed);
                    if (_spiritRig != null)
                    {
                        _spiritRig.SyncEquipped(_sim.ActiveSpiritIds);
                        _spiritRig.TickVisual(battleDt, new Vector3(BattleSim.HeroX, GroundY, 0f));
                    }
                    SyncEnemies(battleDt * _sim.SpeedScale);
                }
            }

            if (!stageVisualHidden)
            {
                TickCameraShake(unscaledDt);
                TickScreenFlash(unscaledDt);
                TickBossArenaTransition(unscaledDt);
                TickHeroBuffAuras();
                TickAmbientLeaves(unscaledDt);
                TickBattlefieldTapInput();
            }
            TickTransientFx(unscaledDt);
            TickLootBeams(unscaledDt);
            TickEquipFlyOrbs(unscaledDt);
            TickFloatTexts(unscaledDt);
        }

        void TickBattlefieldTapInput()
        {
            if (_cam == null || _sim == null || _sim.IsPaused) return;
            if (!Input.GetMouseButtonDown(0)) return;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return;
            if (Input.touchCount > 0 && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId)) return;

            Vector3 sp = Input.mousePosition;
            Vector3 wp = _cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, Mathf.Abs(_cam.transform.position.z)));
            wp.z = 0f;
            // 仅响应上方实时水墨战斗视野内的轻触点击，严防穿透下半屏面板误触
            if (wp.y < GroundY - 0.30f || wp.y > GroundY + 5.85f || Mathf.Abs(wp.x) > 4.25f) return;

            // 克制的水墨鎏金涟漪 + 3 枚轻星芒
            SpawnShockwave(wp, ArtLib.Hex("FFE28A"), 1.05f);
            SpawnHitSparks(wp, ArtLib.Hex("FFD866"), 3);

            if (_sim.TryTapAssistStrike(out int dmg, out int targetId))
            {
                Vector3 hitPos = wp;
                if (targetId > 0 && _enemies.TryGetValue(targetId, out var ev))
                    hitPos = ev.transform.localPosition + Vector3.up * (ev.IsBoss ? 1.15f : 0.72f);
                SpawnHitSparks(hitPos, ArtLib.Hex("FFCE48"), 5);
                SpawnFloatingText(dmg.ToString(), hitPos + Vector3.up * 0.35f, ArtLib.Hex("FFE98A"), 0.84f, false);
                ProceduralSfx.I?.PlayCombo("hit", 0.42f, 0.04f, 1.32f, 0.90f);
                ShadowForge.Platform.Haptics.Light();
            }
            else
            {
                ProceduralSfx.I?.Play("click", 0.24f, 0.08f, 0.08f);
            }
        }

        void TickScreenFlash(float dt)
        {
            if (_screenFlashSr == null) return;
            if (_screenFlashTimer > 0f)
            {
                _screenFlashTimer = Mathf.Max(0f, _screenFlashTimer - dt);
                float u = _screenFlashTimer / _screenFlashDur;
                var c = _screenFlashCol;
                c.a = _screenFlashCol.a * (u * u);
                _screenFlashSr.color = c;
            }
            else if (_screenFlashSr.color.a > 0.001f)
            {
                _screenFlashSr.color = new Color(1f, 1f, 1f, 0f);
            }
        }

        void ConsumeSimEvents()
        {
            for (int i = 0; i < _sim.Events.Count; i++)
            {
                var ev = _sim.Events[i];
                switch (ev.Type)
                {
                    case BattleEventType.HeroAttack:
                        // 3 段丝滑重剑连击起手：0 霸王顺劈 / 1 疾风上挑 / 2 跨步重斩
                        Hero.PlayAnim(ev.IntParam == 0 ? HeroAnimState.Attack1
                                    : ev.IntParam == 1 ? HeroAnimState.Attack2
                                    : HeroAnimState.Attack3, ev.FloatParam);
                        SpawnDustPuff(new Vector3(BattleSim.HeroX - 0.15f, GroundY + 0.02f, 0f), ev.IntParam == 2 ? 3 : 1, 0.7f);
                        ProceduralSfx.I?.Play(ev.IntParam == 2 ? "slash_heavy" : "slash", ev.IntParam == 2 ? 0.72f : 0.52f);
                        break;

                    case BattleEventType.HeroSkill:
                    {
                        int bookId = Math.Clamp(ev.IntParam, 0, SkillAndTalentConfig.TotalHeroSkills - 1);
                        int runeIdx = Math.Clamp(ev.TargetId, 0, 2);
                        var skDef = SkillAndTalentConfig.GetHeroSkill(bookId);
                        var runeDef = SkillAndTalentConfig.GetHeroSkillRune(bookId, runeIdx);
                        Color runeCol = ArtLib.Hex(runeDef.TintHex);

                        if (ev.IntParam2 > 0)
                        {
                            // 每次消耗魂晶放技能时同步触发大球脉冲 + 复刻《无尽宝藏》金色「怒气 +10」飘字！
                            OnSoulCatalystTriggered?.Invoke(ev.IntParam2, 0);
                            string soulCue = ev.IntParam2 >= 2 ? $"怒气+10 · 耗{ev.IntParam2}晶" : "怒气 +10";
                            SpawnFloatingText(soulCue, new Vector3(BattleSim.HeroX - 0.18f, GroundY + 0.55f, 0f), ArtLib.Hex("FFE66D"), 0.86f, false);
                        }
                        if (ev.BoolParam)
                        {
                            // 实机试招清晰横标：明确告知当前施放哪招 + 哪枚变身符文视觉形态！
                            SpawnFloatingText($"★ 试招 · {skDef.Name}（{runeDef.VisualTag}）", new Vector3(BattleSim.HeroX + 0.8f, GroundY + 2.90f, 0f), runeCol, 1.30f, true);
                        }

                        if (bookId == 0)
                        {
                            Hero.PlayAnim(HeroAnimState.Attack3);
                            SpawnHitSparks(new Vector3(BattleSim.HeroX + 0.10f, GroundY + 1.25f, 0f), runeCol, 6);
                            SpawnShockwave(new Vector3(BattleSim.HeroX + 0.35f, GroundY + 0.95f, 0f), runeCol, 1.65f);
                            SpawnDustPuff(new Vector3(BattleSim.HeroX - 0.15f, GroundY + 0.02f, 0f), 2, 0.85f);
                            ProceduralSfx.I?.Play("slash_heavy", 0.80f);
                        }
                        else if (bookId == 1)
                        {
                            Hero.PlayAnim(HeroAnimState.Whirlwind);
                            SpawnWhirlwindStartBurst();
                            SpawnShockwave(new Vector3(BattleSim.HeroX + 0.25f, GroundY + 0.35f, 0f), runeCol, 2.5f);
                            SpawnDustPuff(new Vector3(BattleSim.HeroX + 0.35f, GroundY + 0.03f, 0f), 4, 1.0f);
                            TriggerScreenFlash(runeCol, 0.12f, 0.07f);
                            AddShake(0.28f);
                            SpawnFloatingText($"{skDef.Name}!", new Vector3(BattleSim.HeroX, GroundY + 2.25f, 0f), runeCol, 1.32f, true);
                            ProceduralSfx.I?.Play("whirlwind", 0.75f);
                        }
                        else if (bookId == 2)
                        {
                            Hero.PlayAnim(HeroAnimState.EarthCleave);
                            SpawnDustPuff(new Vector3(BattleSim.HeroX, GroundY + 0.02f, 0f), 4, 1.05f);
                            SpawnShockwave(new Vector3(BattleSim.HeroX + 0.2f, GroundY + 0.15f, 0f), runeCol, 2.2f);
                            SpawnFloatingText($"{skDef.Name}!", new Vector3(BattleSim.HeroX + 0.4f, GroundY + 2.45f, 0f), runeCol, 1.42f, true);
                        }
                        else if (bookId == 3)
                        {
                            Hero.PlayAnim(HeroAnimState.Attack2);
                            SpawnIronShieldCastChoreography(runeIdx);
                            TriggerScreenFlash(runeCol, 0.16f, 0.09f);
                            TriggerHitStop(0.036f);
                            AddShake(0.34f);
                            ProceduralSfx.I?.Play("upgrade", 0.86f);
                        }
                        else if (bookId == 4)
                        {
                            Hero.PlayAnim(HeroAnimState.Attack2);
                            SpawnSwordRainPortal();
                            SpawnShockwave(new Vector3(BattleSim.HeroX + 0.8f, GroundY + 2.65f, 0f), runeCol, 2.8f);
                            TriggerScreenFlash(runeCol, 0.16f, 0.10f);
                            AddShake(0.36f);
                            SpawnFloatingText($"{skDef.Name}!", new Vector3(BattleSim.HeroX + 0.35f, GroundY + 2.55f, 0f), runeCol, 1.46f, true);
                            ProceduralSfx.I?.Play("sword_rain", 0.88f);
                        }
                        else
                        {
                            // 10 招全新可收集稀世神技（5..14）专属起手动画 + 符文变身辉光 + 招式呼喝！
                            SpawnCollectedHeroSkillCast(bookId, runeIdx, skDef, runeCol);
                        }
                        break;
                    }

                    case BattleEventType.HeroSkillWave:
                        SpawnCollectedHeroSkillWave(ev.IntParam, ev.TargetId, ev.IntParam2, ev.FloatParam, ev.BoolParam);
                        break;

                    case BattleEventType.HeroStrikeImpact:
                        // 严格分级：普攻弧光与侠客三连剑式严丝合缝（惊鸿下劈 / 游龙上挑 / 断岳重斩），技能三层纵深爆发！
                        if (ev.IntParam == 0)
                        {
                            SpawnSlashArc(8f, false, 0.96f, false);
                        }
                        else if (ev.IntParam == 1)
                        {
                            SpawnSlashArc(-20f, true, 0.94f, false);
                        }
                        else if (ev.IntParam == 2) // 3 连断岳重斩：大幅弧光 + 踏步扬尘 + 28ms 沉实顿帧
                        {
                            SpawnSlashArc(2f, false, 1.22f, true);
                            SpawnDustPuff(new Vector3(BattleSim.HeroX + 1.18f, GroundY + 0.02f, 0f), 4, 0.95f);
                            TriggerHitStop(0.028f);
                            AddShake(0.24f);
                        }
                        else if (ev.IntParam == 10) // 狂怒顺劈：手绘 4 帧裂空剑气波 + 贴地刮尘轨！
                        {
                            SpawnHeavySlashWave();
                            TriggerScreenFlash(Hero.GetSlashColor(), 0.14f, 0.06f);
                            TriggerHitStop(0.036f);
                            AddShake(0.36f);
                            ProceduralSfx.I?.Play("crit", 0.78f);
                        }
                        else if (ev.IntParam == 11) // 旋风斩每跳绞杀：轻巧利落手绘打击火星 + 扬尘
                        {
                            SpawnWhirlwindTickFx();
                            AddShake(0.12f);
                            ProceduralSfx.I?.Play("slash", 0.42f);
                        }
                        else if (ev.IntParam == 12) // 裂地重斩落地引爆：垂直裂空竖斩 + 3 组崩山岩刺 + 震飞敌群 + 垂直顿压震屏 + 68ms 顿帧！
                        {
                            SpawnEarthCleaveEruption();
                            TriggerHitStop(0.068f);
                            AddSlamPunch(0.24f);
                            AddShake(0.76f);
                            ProceduralSfx.I?.Play("cleave", 0.96f);
                        }
                        break;

                    case BattleEventType.DungeonIntroStarted:
                        // 清理上一段主线残留飘字与光柱，杜绝主线「+4铜钱」飞过秘境开场大横幅！
                        for (int fi = _floatTexts.Count - 1; fi >= 0; fi--)
                        {
                            if (_floatTexts[fi].Rt != null) Destroy(_floatTexts[fi].Rt.gameObject);
                            _floatTexts.RemoveAt(fi);
                        }
                        for (int li = _lootBeams.Count - 1; li >= 0; li--)
                        {
                            if (_lootBeams[li].Go != null) Destroy(_lootBeams[li].Go);
                            _lootBeams.RemoveAt(li);
                        }
                        if (IsBossArenaActive(out int introCh))
                        {
                            ApplyBossArenaTheme(introCh);
                            _bossArenaAlpha = 1f;
                        }
                        TriggerScreenFlash(ArtLib.Hex("FFE699"), 0.30f, 0.28f);
                        SpawnShockwave(new Vector3(BattleSim.HeroX + 0.5f, GroundY + 0.85f, 0f), ArtLib.Hex("FFD84A"), 2.4f);
                        ProceduralSfx.I?.Play("unlock", 0.76f);
                        break;

                    case BattleEventType.DungeonMilestone:
                    {
                        Vector3 mPos = new Vector3(BattleSim.HeroX + 1.85f, GroundY + 1.05f, 0f);
                        if (_enemies.TryGetValue(ev.TargetId, out var mTarget))
                            mPos = mTarget.transform.localPosition + Vector3.up * 1.15f;
                        if (ev.IntParam >= 1 && ev.IntParam <= 4)
                        {
                            // 红晶矿洞 4 阶护晶爆裂：满屏赤金晶花喷泉 + 震屏 + 清脆掉宝音！
                            SpawnShockwave(mPos, ArtLib.Hex("FF4E7A"), ev.IntParam == 4 ? 3.4f : 2.2f);
                            SpawnHitSparks(mPos, ArtLib.Hex("FF5C8A"), ev.IntParam == 4 ? 14 : 8);
                            SpawnHitSparks(mPos + Vector3.up * 0.25f, ArtLib.Hex("FFD84A"), ev.IntParam == 4 ? 10 : 6);
                            TriggerScreenFlash(ArtLib.Hex("FF6E94"), ev.IntParam == 4 ? 0.26f : 0.14f, 0.16f);
                            AddShake(ev.IntParam == 4 ? 0.42f : 0.22f);
                            SpawnFloatingText(ev.IntParam == 4 ? "★ 巨矿碎裂 · 满晶大爆！" : $"★ 破晶爆泉 ({ev.IntParam}/4)",
                                mPos + Vector3.up * 0.85f, ArtLib.Hex("FFE98A"), ev.IntParam == 4 ? 1.24f : 1.06f, true);
                            ProceduralSfx.I?.Play(ev.IntParam == 4 ? "levelup" : "loot", 0.86f);
                        }
                        else if (ev.IntParam == 50)
                        {
                            // 演武剑台 · 玄影剑宗半血剑意护体！
                            SpawnShockwave(mPos, ArtLib.Hex("C86BFF"), 2.6f);
                            TriggerScreenFlash(ArtLib.Hex("C86BFF"), 0.20f, 0.18f);
                            AddShake(0.28f);
                            SpawnFloatingText("玄影剑宗 · 剑意金盾！", mPos + Vector3.up * 0.95f, ArtLib.Hex("FFD86A"), 1.12f, true);
                            ProceduralSfx.I?.Play("cleave", 0.82f);
                        }
                        else if (ev.IntParam == 100)
                        {
                            // 妖王悬赏 · 妖潮充能 100% 悬赏妖王雷鸣降临！
                            TriggerScreenFlash(ArtLib.Hex("FF4422"), 0.30f, 0.26f);
                            AddShake(0.45f);
                            SpawnShockwave(new Vector3(BattleSim.HeroX + 2.4f, GroundY + 1.1f, 0f), ArtLib.Hex("FF6A24"), 3.6f);
                            SpawnFloatingText("★ 妖潮满能 · 悬赏妖王降临！", new Vector3(BattleSim.HeroX + 1.5f, GroundY + 2.25f, 0f), ArtLib.Hex("FFE27A"), 1.20f, true);
                            ProceduralSfx.I?.Play("boss_roar", 0.88f);
                        }
                        break;
                    }

                    case BattleEventType.DungeonFinished:
                        if (ev.BoolParam)
                        {
                            Vector3 vPos = new Vector3(BattleSim.HeroX + 1.4f, GroundY + 1.1f, 0f);
                            SpawnShockwave(vPos, ArtLib.Hex("FFD84A"), 3.5f);
                            SpawnHitSparks(vPos, ArtLib.Hex("FFE680"), 14);
                            TriggerScreenFlash(ArtLib.Hex("FFE99A"), 0.28f, 0.24f);
                            AddShake(0.32f);
                            ProceduralSfx.I?.Play("levelup", 0.90f);
                        }
                        break;

                    case BattleEventType.EnemyAttackStart:
                        if (_enemies.TryGetValue(ev.TargetId, out var atkEnemy))
                        {
                            atkEnemy.TriggerAttackStart(ev.FloatParam, false);
                            if (ev.BoolParam)
                            {
                                // 真远程/法系/首领弹道：严格按距离匹配飞行时长并支持连射！
                                SpawnEnemyProjectile(
                                    atkEnemy.GetAttackOriginWorldPos(),
                                    ev.FloatParam,
                                    ev.FloatParam2 > 0.05f ? ev.FloatParam2 : 0.24f,
                                    (EnemyProjectileKind)ev.IntParam2,
                                    ev.BoolParam2);
                            }
                        }
                        break;

                    case BattleEventType.EnemySupportCast:
                    {
                        Vector3 targetPos = new Vector3(BattleSim.HeroX + 1.4f, GroundY + 0.9f, 0f);
                        if (_enemies.TryGetValue(ev.TargetId, out var supTarget))
                            targetPos = supTarget.transform.localPosition + Vector3.up * (supTarget.IsBoss ? 1.4f : 0.9f);

                        if (ev.IntParam2 == 0) // 招魂祭司后排愈灵
                        {
                            Vector3 fromPos = targetPos + new Vector3(1.4f, 0.3f, 0f);
                            if (_enemies.TryGetValue(ev.IntParam, out var caster))
                                fromPos = caster.GetAttackOriginWorldPos();
                            var sp = ArtLib.Load("Fx/fx_enemy_heal_orb") ?? ArtLib.SparkStar;
                            var sr = CreateFxObj("EnemyHealOrb", fromPos, 0f, sp, 152, Color.white, FxMatKind.Normal);
                            _fxList.Add(new TransientFx
                            {
                                Go = sr.gameObject, Sr = sr, Life = 0.26f,
                                Vel = (targetPos - fromPos) / 0.26f,
                                StartScale = Vector3.one * 0.62f, EndScale = Vector3.one * 0.45f,
                                FadeStartU = 0.72f, BaseCol = Color.white
                            });
                            SpawnShockwave(targetPos, ArtLib.Hex("4BF2C4"), 1.35f);
                            SpawnFloatingText($"+{Mathf.RoundToInt(ev.FloatParam)}", targetPos + Vector3.up * 0.45f, ArtLib.Hex("62FFCC"), 0.80f, false);
                        }
                        else if (ev.IntParam2 == 1) // 青石傀儡石肤护体
                        {
                            SpawnShockwave(targetPos, ArtLib.Hex("C8B894"), 1.65f);
                            SpawnFloatingText("石肤!", targetPos + Vector3.up * 0.55f, ArtLib.Hex("E8DEC0"), 0.84f, false);
                        }
                        else // 赤焰力士熔火自爆
                        {
                            SpawnShockwave(targetPos, ArtLib.Hex("FF5B1A"), 2.45f);
                            SpawnHitSparks(targetPos, ArtLib.Hex("FF8C24"), 7);
                            AddShake(0.28f);
                            SpawnFloatingText("熔火爆裂!", targetPos + Vector3.up * 0.65f, ArtLib.Hex("FF7E38"), 0.96f, true);
                        }
                        break;
                    }

                    case BattleEventType.DamageDealt:
                        if (ev.BoolParam2)
                        {
                            Hero.TriggerHitFlash();
                            if (_enemies.TryGetValue(ev.TargetId, out var attacker))
                            {
                                attacker.TriggerAttackLunge();
                                if (attacker.Projectile == EnemyProjectileKind.None)
                                    SpawnEnemyMeleeSlash(attacker);
                            }
                            SpawnHandHitBurst(new Vector3(BattleSim.HeroX + 0.30f, GroundY + 0.85f, 0f), 0.56f, false);
                            SpawnFloatingText($"-{ev.IntParam}", new Vector3(BattleSim.HeroX + UnityEngine.Random.Range(-0.3f, 0.3f), GroundY + 1.85f, 0f), ArtLib.Hex("FF4B55"), ev.BoolParam ? 1.25f : 0.92f, ev.BoolParam);
                            if (ev.BoolParam) AddShake(0.40f);
                        }
                        else
                        {
                            Vector3 hitPos = new Vector3(BattleSim.HeroX + 1.45f, GroundY + 1.05f, 0f);
                            if (_enemies.TryGetValue(ev.TargetId, out var target))
                            {
                                target.TriggerHit(ev.BoolParam);
                                hitPos = target.transform.localPosition + new Vector3(UnityEngine.Random.Range(-0.18f, 0.18f), target.IsBoss ? 1.65f : 0.92f, 0f);
                            }
                            Color slashCol = Hero.GetSlashColor();
                            if (Hero.AnimState == HeroAnimState.Whirlwind)
                            {
                                // 旋风斩绞杀命中：炸开超高亮度电光多芒十字斩星 + 飞溅电弧（对标商业标杆割草打击感！）
                                SpawnWhirlwindHitStar(hitPos, slashCol, ev.BoolParam);
                            }
                            else
                            {
                                // 普攻克制小巧火星，暴击升级醒目漫画爆裂星+顿帧，层次清清爽爽！
                                SpawnHandHitBurst(hitPos, ev.BoolParam ? 0.88f : 0.54f, ev.BoolParam);
                                SpawnHitSparks(hitPos, ev.BoolParam ? ArtLib.Hex("FFAA33") : slashCol, ev.BoolParam ? 5 : 2);
                            }
                            SpawnFloatingText(
                                ev.BoolParam ? $"{ev.IntParam}!" : ev.IntParam.ToString(),
                                hitPos + new Vector3(((_damageLane++ % 3)-1)*0.27f, 0.52f, 0f),
                                ev.BoolParam ? ArtLib.Hex("FF6B1A") : ArtLib.Hex("FFF4D6"),
                                ev.BoolParam ? 1.03f : 0.90f,
                                ev.BoolParam);

                            if (ev.BoolParam)
                            {
                                TriggerHitStop(0.030f);
                                AddShake(0.22f);
                                ProceduralSfx.I?.Play("crit", 0.62f);
                            }
                            else
                            {
                                ProceduralSfx.I?.Play("hit", 0.48f);
                            }
                        }
                        break;

                    case BattleEventType.HeroHeal:
                        SpawnFloatingText($"+{ev.IntParam}", new Vector3(BattleSim.HeroX - 0.35f, GroundY + 1.75f, 0f), ArtLib.Hex("4BF27C"), 0.85f, false);
                        break;

                    case BattleEventType.RageGain:
                        SpawnFloatingText($"怒气 +{ev.IntParam}", new Vector3(BattleSim.HeroX - 0.55f, GroundY + 0.18f, 0f), ArtLib.Hex("FFE04A"), 0.78f, false);
                        break;

                    case BattleEventType.EnemyDied:
                        if (_enemies.TryGetValue(ev.TargetId, out var dead))
                        {
                            Vector3 diePos = dead.transform.localPosition;
                            dead.TriggerDie();
                            int goldDrop = ev.IntParam;
                            float soulMult = _session != null ? _session.LiveOpsSoulGainMult : 1f;
                            if (ev.BoolParam)
                            {
                                TriggerHitStop(0.085f);
                                AddShake(0.65f);
                                SpawnHandHitBurst(diePos + Vector3.up * 1.15f, 1.35f, true);
                                SpawnDustPuff(diePos + Vector3.up * 0.05f, 6, 1.35f);
                                SpawnHitSparks(diePos + Vector3.up * 0.9f, ArtLib.Hex("FFD84A"), 6);
                                string bTitle = EnemyCatalog.Get((EnemyArchetype)ev.IntParam2).Name;
                                SpawnFloatingText($"{bTitle}击破!", new Vector3(diePos.x, GroundY + 2.85f, 0f), ArtLib.Hex("FFD84A"), 1.32f, true);
                                int bossSoul = Mathf.Max(5, Mathf.RoundToInt(5f * soulMult));
                                if (goldDrop > 0)
                                    SpawnFloatingText($"+{goldDrop}铜钱  +{bossSoul}魂晶", new Vector3(diePos.x, GroundY + 1.92f, 0f), ArtLib.Hex("FFE678"), 0.96f, false);
                                ProceduralSfx.I?.Play("upgrade", 0.85f);
                            }
                            else if (ev.BoolParam2)
                            {
                                if (_sim.Mode == BattleMode.DungeonDustMine)
                                {
                                    TriggerHitStop(0.075f);
                                    AddShake(0.55f);
                                    SpawnHandHitBurst(diePos + Vector3.up * 1.15f, 1.35f, true);
                                    SpawnHitSparks(diePos + Vector3.up * 0.9f, ArtLib.Hex("FF5270"), 8);
                                    SpawnHitSparks(diePos + Vector3.up * 1.05f, ArtLib.Hex("FFD84A"), 6);
                                    SpawnFloatingText("★ 赤晶巨矿击碎!", new Vector3(diePos.x, GroundY + 2.55f, 0f), ArtLib.Hex("FFE678"), 1.24f, true);
                                    ProceduralSfx.I?.Play("upgrade", 0.85f);
                                }
                                else
                                {
                                    SpawnHitSparks(diePos + Vector3.up * 0.8f, ArtLib.Hex("FFD84A"), 4);
                                    SpawnHitSparks(diePos + Vector3.up * 1.0f, ArtLib.Hex("6CF5FF"), 3);
                                }
                                int eliteSoul = Mathf.Max(1, Mathf.RoundToInt(1f * soulMult));
                                SpawnFloatingText($"+{goldDrop}铜钱  +{eliteSoul}魂晶", new Vector3(diePos.x, GroundY + 1.48f, 0f), ArtLib.Hex("9CF5FF"), 0.88f, false);
                            }
                            else if (goldDrop > 0)
                            {
                                SpawnHitSparks(diePos + Vector3.up * 0.65f, ArtLib.Hex("FFD448"), 2);
                                if (Time.time - _lastMobCoinFloatTime >= 1.6f)
                                {
                                    _lastMobCoinFloatTime = Time.time;
                                    SpawnFloatingText($"+{goldDrop}铜钱", new Vector3(diePos.x, GroundY + 0.98f, 0f), ArtLib.Hex("FFE37A"), 0.78f, false);
                                }
                            }
                        }
                        break;

                    case BattleEventType.BossArenaEnter:
                    {
                        int chIdx = Mathf.Clamp(ev.IntParam, 0, EnemyCatalog.TotalChapters - 1);
                        ApplyBossArenaTheme(chIdx);
                        // 切入专属首领妖域：水墨暗红/寒霜转场闪屏 + 轻震 + BossIntro 仪式飘幅！
                        TriggerScreenFlash(GetBossClimateParticleColor(chIdx), 0.24f, 0.26f);
                        AddShake(0.32f);
                        ProceduralSfx.I?.SetBossIntensity(true);
                        ProceduralSfx.I?.Play("boss_slam", 0.72f);
                        ProceduralSfx.I?.PlayVoice("vo_boss_enter", 0.90f, 6.0f);
                        if (_sim.Phase == BattlePhase.BossIntro)
                        {
                            EnemyCatalog.GetBossArenaInfo(chIdx, out string arenaNm, out _);
                            string bName = EnemyCatalog.Get((EnemyArchetype)ev.IntParam2).Name;
                            SpawnFloatingText($"★ {arenaNm} · {bName}降临!", new Vector3(0f, GroundY + 3.45f, 0f), ArtLib.Hex("FFE680"), 1.24f, true);
                        }
                        OnBossArenaEntered?.Invoke(chIdx, (EnemyArchetype)ev.IntParam2);
                        break;
                    }

                    case BattleEventType.BossTelegraph:
                        if (_enemies.TryGetValue(ev.TargetId, out var bossT))
                        {
                            var bSkill = (BossSkillKind)ev.IntParam;
                            bossT.TriggerTelegraph(ev.FloatParam, bSkill, ev.BoolParam);
                            if (ev.BoolParam)
                            {
                                SpawnFloatingText("⚠ 咏唱·可眩晕打断!", bossT.transform.localPosition + Vector3.up * 2.55f, ArtLib.Hex("FFE670"), 1.05f, true);
                            }
                        }
                        break;

                    case BattleEventType.BossSlam:
                        if (_enemies.TryGetValue(ev.TargetId, out var bossS))
                            bossS.StopTelegraph(playSlamAnim: true);
                        AddShake(0.58f);
                        ProceduralSfx.I?.Play("boss_slam", 0.88f);
                        break;

                    case BattleEventType.BossSkillCast:
                        SpawnBossSkillVfx(ev);
                        break;

                    case BattleEventType.BossHazardTick:
                        SpawnHitSparks(new Vector3(BattleSim.HeroX + UnityEngine.Random.Range(-0.35f, 0.35f), GroundY + 0.35f, 0f), ArtLib.Hex("4BF28C"), 3);
                        break;

                    case BattleEventType.SpecProc:
                    {
                        Vector3 procPos = new Vector3(BattleSim.HeroX + 1.55f, GroundY + 1.25f, 0f);
                        if (_enemies.TryGetValue(ev.TargetId, out var procTarget))
                        {
                            procTarget.TriggerHit(true);
                            procPos = procTarget.transform.localPosition + new Vector3(0f, procTarget.IsBoss ? 1.70f : 1.05f, 0f);
                        }
                        int dmgVal = Mathf.RoundToInt(ev.FloatParam);
                        if (ev.IntParam == 0) // 狂刃 · 炽刃爆斩
                        {
                            Color col = ArtLib.Hex("FF7A1A");
                            SpawnHandHitBurst(procPos, 1.25f, true);
                            SpawnHitSparks(procPos, col, 7);
                            SpawnShockwave(procPos, col, 2.35f);
                            TriggerHitStop(0.042f);
                            AddShake(0.36f);
                            SpawnFloatingText($"炽刃爆斩 {dmgVal}!", procPos + Vector3.up * 0.55f, ArtLib.Hex("FFAE28"), 1.12f, true);
                            ProceduralSfx.I?.Play("crit", 0.82f);
                        }
                        else if (ev.IntParam == 1) // 墨风 · 墨焰引爆
                        {
                            Color col = ArtLib.Hex("38ECFF");
                            SpawnShockwave(procPos, col, 2.65f);
                            SpawnHitSparks(procPos, ArtLib.Hex("9B6CFF"), 8);
                            TriggerHitStop(0.036f);
                            AddShake(0.30f);
                            SpawnFloatingText($"墨焰引爆 {dmgVal}!", procPos + Vector3.up * 0.58f, col, 1.12f, true);
                            ProceduralSfx.I?.Play("cleave", 0.74f);
                        }
                        else // 霸体 · 玄甲反震
                        {
                            Color col = ArtLib.Hex("FFD84A");
                            SpawnShockwave(new Vector3(BattleSim.HeroX, GroundY + 0.90f, 0f), col, 2.75f);
                            SpawnHitSparks(procPos, col, 5);
                            AddShake(0.24f);
                            SpawnFloatingText($"玄甲反震 {dmgVal}!", procPos + Vector3.up * 0.45f, col, 1.08f, true);
                            ProceduralSfx.I?.Play("upgrade", 0.66f);
                        }
                        break;
                    }

                    case BattleEventType.BossMechanicState:
                    {
                        Vector3 bPos = new Vector3(BattleSim.HeroX + 2.0f, GroundY + 1.55f, 0f);
                        if (_enemies.TryGetValue(ev.TargetId, out var mechBoss))
                        {
                            bPos = mechBoss.transform.localPosition + Vector3.up * 1.65f;
                            if (ev.IntParam == 1)
                            {
                                mechBoss.StopTelegraph();
                                mechBoss.TriggerKnockUp(0.22f);
                            }
                        }
                        if (ev.IntParam == 0) // 炎魔护盾开启
                        {
                            SpawnShockwave(bPos, ArtLib.Hex("FF8C24"), 2.9f);
                            SpawnFloatingText("炎魔护盾!", new Vector3(bPos.x + 0.35f, GroundY + 1.72f, 0f), ArtLib.Hex("FFA834"), 1.20f, true);
                        }
                        else if (ev.IntParam == 1) // 破盾虚弱高光爆发！
                        {
                            // 破盾瞬间立即清除尚未消散的「炎魔护盾!」旧飘字，防止新旧状态飘字重叠！
                            for (int fi = _floatTexts.Count - 1; fi >= 0; fi--)
                            {
                                var oldFt = _floatTexts[fi];
                                if (oldFt.Txt != null && oldFt.Txt.text.Contains("护盾"))
                                {
                                    Destroy(oldFt.Rt.gameObject);
                                    _floatTexts.RemoveAt(fi);
                                }
                            }
                            TriggerScreenFlash(ArtLib.Hex("FFE268"), 0.22f, 0.13f);
                            TriggerHitStop(0.065f);
                            AddShake(0.62f);
                            SpawnHandHitBurst(bPos, 1.45f, true);
                            SpawnShockwave(bPos, ArtLib.Hex("6BFF8E"), 3.3f);
                            SpawnHitSparks(bPos, ArtLib.Hex("FFE268"), 10);
                            SpawnFloatingText("★ 破盾虚弱!", new Vector3(bPos.x + 0.20f, GroundY + 2.52f, 0f), ArtLib.Hex("6BFF8E"), 1.30f, true);
                            ProceduralSfx.I?.Play("crit", 0.92f);
                            ProceduralSfx.I?.PlayVoice("vo_boss_break", 0.88f, 4.0f);
                        }
                        else if (ev.IntParam == 2) // 玄铁金身
                        {
                            SpawnShockwave(bPos, ArtLib.Hex("62B8FF"), 2.9f);
                            SpawnFloatingText("玄铁金身!", new Vector3(bPos.x + 0.25f, GroundY + 2.42f, 0f), ArtLib.Hex("7CCBFF"), 1.24f, true);
                            ProceduralSfx.I?.Play("upgrade", 0.72f);
                        }
                        else if (ev.IntParam == 3) // 嗜血四连袭
                        {
                            SpawnShockwave(bPos, ArtLib.Hex("FF2E4D"), 2.9f);
                            SpawnFloatingText("嗜血四连袭!", new Vector3(bPos.x + 0.30f, GroundY + 2.42f, 0f), ArtLib.Hex("FF526B"), 1.24f, true);
                            ProceduralSfx.I?.Play("boss_slam", 0.72f);
                        }
                        else if (ev.IntParam == 4) // 白骨毒巫王 · 幽冥召魂回血
                        {
                            SpawnShockwave(bPos, ArtLib.Hex("4BF27C"), 3.0f);
                            SpawnHitSparks(bPos, ArtLib.Hex("68FF9A"), 8);
                            SpawnFloatingText("幽冥召魂!", new Vector3(bPos.x + 0.25f, GroundY + 2.42f, 0f), ArtLib.Hex("72FF9C"), 1.24f, true);
                            ProceduralSfx.I?.Play("upgrade", 0.76f);
                        }
                        else if (ev.IntParam == 5) // 玄冰剑傀主 · 寒霜荆棘
                        {
                            SpawnShockwave(bPos, ArtLib.Hex("5EE6FF"), 3.0f);
                            SpawnHitSparks(bPos, ArtLib.Hex("A8F4FF"), 8);
                            SpawnFloatingText("寒霜荆棘!", new Vector3(bPos.x + 0.25f, GroundY + 2.42f, 0f), ArtLib.Hex("8CEEFF"), 1.24f, true);
                            ProceduralSfx.I?.Play("upgrade", 0.76f);
                        }
                        else if (ev.IntParam == 6) // 九幽焚天魔尊 · 半血二阶段暴走
                        {
                            TriggerScreenFlash(ArtLib.Hex("FF5824"), 0.22f, 0.14f);
                            AddShake(0.56f);
                            SpawnShockwave(bPos, ArtLib.Hex("FF4E1A"), 3.4f);
                            SpawnHitSparks(bPos, ArtLib.Hex("FFD24C"), 12);
                            SpawnFloatingText("★ 魔尊暴走!", new Vector3(bPos.x + 0.20f, GroundY + 2.52f, 0f), ArtLib.Hex("FF8C38"), 1.32f, true);
                            ProceduralSfx.I?.Play("boss_slam", 0.90f);
                        }
                        break;
                    }

                    case BattleEventType.BurnTick:
                    {
                        if (_enemies.TryGetValue(ev.TargetId, out var bt))
                        {
                            Vector3 p = bt.transform.localPosition + new Vector3(UnityEngine.Random.Range(-0.22f, 0.22f), bt.IsBoss ? 1.45f : 0.88f, 0f);
                            SpawnHitSparks(p, ArtLib.Hex("45E6FF"), 2);
                            SpawnFloatingText($"焰 {ev.IntParam}", p + Vector3.up * 0.30f, ArtLib.Hex("5CF2FF"), 0.84f, false);
                        }
                        break;
                    }

                    case BattleEventType.LootDropped:
                        SpawnLootBeam(ev.Item, ev.FloatParam, ev.IntParam >= 2);
                        ProceduralSfx.I?.PlayLootByRarity(ev.Item.Rarity);
                        if (ev.Item.Rarity >= Rarity.Ancient)
                            ProceduralSfx.I?.PlayVoice("vo_ancient_drop", 0.92f, 5.5f);
                        if (ev.Item.Rarity >= Rarity.Mythic)
                        {
                            Vector3 mythPos = new Vector3(Mathf.Clamp(ev.FloatParam, -1.6f, 2.6f), GroundY + 0.55f, 0f);
                            Color mythCol = ev.Item.Rarity >= Rarity.Ancient ? ArtLib.Hex("FFE26A") : ArtLib.Hex("FF4E6A");
                            SpawnShockwave(mythPos, mythCol, 2.9f);
                            SpawnHitSparks(mythPos + Vector3.up * 0.45f, ArtLib.Hex("FFE99A"), 12);
                            TriggerScreenFlash(mythCol, 0.20f, 0.20f);
                            AddShake(0.24f);
                            string mythBanner = ev.Item.Rarity >= Rarity.Ancient ? "★ 太古神兵降世!" : "★ 神话神装出世!";
                            SpawnFloatingText(mythBanner, new Vector3(mythPos.x, GroundY + 2.35f, 0f), ArtLib.Hex("FFE678"), 1.24f, true);
                        }
                        if (ev.IntParam >= 2)
                        {
                            Vector3 catPos = new Vector3(Mathf.Clamp(ev.FloatParam, -1.6f, 2.6f), GroundY + 0.95f, 0f);
                            SpawnShockwave(catPos, ArtLib.Hex("6CF5FF"), 1.65f);
                            SpawnHitSparks(catPos, ArtLib.Hex("FFE26A"), 5);
                            string catTxt = ev.IntParam2 > 0
                                ? $"{ev.IntParam}倍掉落 · 红晶+{ShadowForge.UI.UiTokens.FormatCompactNum(ev.IntParam2)}"
                                : $"{ev.IntParam}倍掉落!";
                            SpawnFloatingText(catTxt, new Vector3(catPos.x, GroundY + 1.52f, 0f), ArtLib.Hex("7CE8FF"), 0.90f, false);
                        }
                        break;

                    case BattleEventType.SwordIntentUltimate:
                    {
                        Hero.PlayAnim(HeroAnimState.EarthCleave);
                        SpawnSwordIntentDragonSlash(ev.BoolParam);
                        ProceduralSfx.I?.PlayVoice("vo_sword_intent", 0.92f, 5.0f);
                        TriggerHitStop(0.14f);
                        AddSlamPunch(0.28f);
                        AddShake(0.88f);
                        TriggerScreenFlash(ArtLib.Hex("FF8C24"), 0.32f, 0.28f);
                        string ultTxt = ev.FloatParam > 0f
                            ? (ev.BoolParam ? "★ 墨火斩天×1.25 · 破盾!" : "★ 墨火斩天 · 破盾!")
                            : (ev.BoolParam ? "★ 墨火斩天 · 手动×1.25!" : "★ 墨火斩天!");
                        SpawnFloatingText(ultTxt, new Vector3(BattleSim.HeroX + 1.15f, GroundY + 2.55f, 0f), ArtLib.Hex("FFE26A"), 1.42f, true);
                        ProceduralSfx.I?.Play("cleave", 1.0f);
                        ProceduralSfx.I?.Play("crit", 0.85f);
                        ProceduralSfx.I?.DuckBgm(1.1f, 0.40f);
                        break;
                    }

                    case BattleEventType.EquipChanged:
                        OnHeroEquipChanged(ev.Item, ev.IntParam);
                        break;

                    case BattleEventType.EquipSalvaged:
                        ProceduralSfx.I?.Play("salvage", 0.45f);
                        if (ev.IntParam > 0 && Time.time - _lastDustFloatTime >= 1.2f)
                        {
                            _lastDustFloatTime = Time.time;
                            SpawnFloatingText($"+{ShadowForge.UI.UiTokens.FormatCompactNum(ev.IntParam)}红晶", new Vector3(BattleSim.HeroX - 0.55f, GroundY + 1.48f, 0f), ArtLib.Hex("FF96B4"), 0.78f, false);
                        }
                        break;

                    case BattleEventType.ForgeUpgraded:
                        SpawnShockwave(new Vector3(BattleSim.HeroX, GroundY + 0.6f, 0f), ArtLib.Hex("FFBE3B"), 2.4f);
                        SpawnFloatingText($"世界之树 Lv.{ev.IntParam}!", new Vector3(BattleSim.HeroX, GroundY + 2.5f, 0f), ArtLib.Hex("FFD44A"), 1.38f, true);
                        ProceduralSfx.I?.Play("upgrade", 0.88f);
                        break;

                    case BattleEventType.LevelUp:
                        SpawnShockwave(new Vector3(BattleSim.HeroX, GroundY + 0.4f, 0f), ArtLib.Hex("6CF5FF"), 2.2f);
                        SpawnFloatingText($"升级 Lv.{ev.IntParam}!", new Vector3(BattleSim.HeroX - 0.65f, GroundY + 3.20f, 0f), ArtLib.Hex("6CF5FF"), 1.18f, true);
                        ProceduralSfx.I?.Play("upgrade", 0.72f);
                        break;

                    case BattleEventType.HeroRevived:
                        Hero.PlayAnim(HeroAnimState.Idle);
                        SpawnShockwave(new Vector3(BattleSim.HeroX, GroundY + 0.4f, 0f), ArtLib.Hex("FFD84A"), 2.6f);
                        break;

                    case BattleEventType.HeroBuffed:
                    {
                        Color col = ev.IntParam == 1 ? ArtLib.Hex("FF5B4A") : (ev.IntParam == 2 ? ArtLib.Hex("4BF27C") : ArtLib.Hex("FFD85E"));
                        _heroShieldSpawnTimer = 0.24f;
                        SpawnShockwave(new Vector3(BattleSim.HeroX, GroundY + 0.7f, 0f), col, 2.3f);
                        string label = ev.IntParam == 1 ? "血怒狂暴!" : (ev.IntParam == 2 ? "回春护体!" : $"玄甲护盾 +{(int)ev.FloatParam}");
                        SpawnFloatingText(label, new Vector3(BattleSim.HeroX - 0.35f, GroundY + 1.48f, 0f), col, 0.96f, false);
                        break;
                    }

                    case BattleEventType.HeroShieldHit:
                        TriggerHeroShieldHitFx(ev.IntParam, ev.BoolParam);
                        break;

                    case BattleEventType.SwordRainStrike:
                        SpawnSwordRainWave(ev.IntParam == 0);
                        AddShake(ev.IntParam == 0 ? 0.42f : 0.24f);
                        if (ev.IntParam == 0)
                        {
                            AddSlamPunch(0.16f);
                            TriggerHitStop(0.032f);
                        }
                        ProceduralSfx.I?.Play(ev.IntParam == 0 ? "cleave" : "slash", ev.IntParam == 0 ? 0.76f : 0.56f);
                        break;

                    case BattleEventType.SpiritAssist:
                    {
                        int slotIdx = Mathf.RoundToInt(ev.FloatParam);
                        Vector3 targetPos = new Vector3(BattleSim.HeroX + 1.8f, GroundY + 1.1f, 0f);
                        if (ev.BoolParam)
                        {
                            if (ev.TargetId > 0 && _enemies.TryGetValue(ev.TargetId, out var spTarget))
                            {
                                targetPos = spTarget.transform.localPosition + Vector3.up * (spTarget.IsBoss ? 1.5f : 0.9f);
                            }
                            else
                            {
                                for (int k = 0; k < _sim.Enemies.Count; k++)
                                {
                                    var e = _sim.Enemies[k];
                                    if (!e.Dead && e.X <= BattleSim.MaxVisibleCombatX)
                                    {
                                        targetPos = new Vector3(e.X, GroundY + (e.IsBoss ? 1.5f : 0.9f), 0f);
                                        break;
                                    }
                                }
                            }
                        }
                        else
                        {
                            targetPos = new Vector3(BattleSim.HeroX, GroundY + 1.1f, 0f);
                        }
                        _spiritRig?.TriggerAssist(slotIdx, ev.IntParam, targetPos);
                        break;
                    }

                    case BattleEventType.SpiritBondCombo:
                    {
                        int bIdx = Mathf.Clamp(ev.IntParam, 0, GameSession.SpiritBonds.Length - 1);
                        var bond = GameSession.SpiritBonds[bIdx];
                        Color colA = ArtLib.Hex(bond.ColorHexA);
                        Color colB = ArtLib.Hex(bond.ColorHexB);
                        Vector3 cPos = new Vector3(BattleSim.HeroX + 1.85f, GroundY + 1.15f, 0f);
                        SpawnShockwave(cPos, colA, 3.1f);
                        SpawnShockwave(cPos + Vector3.right * 0.65f, colB, 2.7f);
                        SpawnHitSparks(cPos, colA, 10);
                        SpawnHitSparks(cPos + Vector3.up * 0.35f, colB, 10);
                        TriggerScreenFlash(colA, 0.22f, 0.18f);
                        TriggerHitStop(0.055f);
                        AddShake(0.46f);
                        SpawnFloatingText($"合击 · {bond.ComboName}!", new Vector3(0.25f, GroundY + 2.45f, 0f), ArtLib.Hex("FFE678"), 1.14f, true);
                        ProceduralSfx.I?.Play("cleave", 0.88f);
                        ShadowForge.Platform.Haptics.Medium();
                        break;
                    }
                }
            }
        }

        void ConsumeMetaEvents()
        {
            if (_session == null || _session.MetaEvents.Count == 0) return;
            for (int i = 0; i < _session.MetaEvents.Count; i++)
            {
                var ev = _session.MetaEvents[i];
                if (ev.Type == MetaEventType.PowerChanged && ev.IntB > 0)
                {
                    // 战力飙升已由顶部独立商业刷墨横幅 BattleHudView.PowerSurgeBanner 统一合并展示，避免角色头顶文字重叠堆叠！
                }
                else if (ev.Type == MetaEventType.RealmPromoted)
                {
                    ShadowForge.Platform.Haptics.Heavy();
                    SpawnShockwave(new Vector3(BattleSim.HeroX, GroundY + 0.7f, 0f), ArtLib.Hex("FFD84A"), 3.2f);
                    TriggerScreenFlash(ArtLib.Hex("FFD84A"), 0.22f, 0.16f);
                    SpawnFloatingText($"渡劫晋升 · {ev.Text}!", new Vector3(BattleSim.HeroX + 0.2f, GroundY + 2.85f, 0f), ArtLib.Hex("FFD84A"), 1.52f, true);
                    ProceduralSfx.I?.Play("upgrade", 0.92f);
                }
                else if (ev.Type == MetaEventType.DungeonCleared && !string.IsNullOrEmpty(ev.Text))
                {
                    // 实机秘境已由专属【秘境结算大弹窗】完整呈现图标战利品，仅在局外扫荡时播轻飘字反馈
                    if (_sim.Mode == BattleMode.MainCampaign)
                    {
                        string shortMsg = ev.Text.Length > 18 ? ev.Text.Substring(0, 18) : ev.Text;
                        SpawnFloatingText(shortMsg, new Vector3(BattleSim.HeroX + 0.6f, GroundY + 2.55f, 0f), ArtLib.Hex("6CF5FF"), 0.92f, true);
                    }
                }
            }
        }

        void UpdateStageThemeIfNeeded()
        {
            if (_farGradeMat == null || _midGradeMat == null || _groundGradeMat == null) return;
            int themeKey;
            if (_sim.Mode != BattleMode.MainCampaign)
            {
                themeKey = 100 + (int)_sim.Mode;
            }
            else
            {
                EnemyCatalog.ResolveStageChapter(_sim.StageIndex, out int chIdx, out _, out _, out _);
                themeKey = chIdx;
            }
            if (_lastThemeKey == themeKey) return;
            _lastThemeKey = themeKey;

            Color farTint, midTint, gndTint, mistCol;
            if (themeKey == 100 + (int)BattleMode.DungeonGuildBoss) // 仙盟镇魔坛（赤炭深冥魔气）
            {
                farTint = new Color(0.84f, 0.66f, 0.68f, 1f);
                midTint = new Color(0.84f, 0.68f, 0.68f, 1f);
                gndTint = new Color(0.76f, 0.68f, 0.66f, 1f);
                mistCol = new Color(0.80f, 0.62f, 0.64f, 1f);
            }
            else if (themeKey >= 100) // 妖窟秘境深冥氛围
            {
                farTint = new Color(0.74f, 0.78f, 0.96f, 1f);
                midTint = new Color(0.78f, 0.80f, 0.94f, 1f);
                gndTint = new Color(0.74f, 0.77f, 0.86f, 1f);
                mistCol = new Color(0.68f, 0.74f, 0.92f, 1f);
            }
            else if (themeKey == 1) // 第二章·银杏孤峰（微暖秋韵但保持远景退后）
            {
                farTint = new Color(0.92f, 0.90f, 0.86f, 1f);
                midTint = new Color(0.95f, 0.91f, 0.84f, 1f);
                gndTint = new Color(0.88f, 0.87f, 0.82f, 1f);
                mistCol = new Color(0.90f, 0.88f, 0.84f, 1f);
            }
            else if (themeKey == 2) // 第三章·伏妖古刹（清幽紫雾）
            {
                farTint = new Color(0.84f, 0.83f, 0.96f, 1f);
                midTint = new Color(0.88f, 0.86f, 0.95f, 1f);
                gndTint = new Color(0.82f, 0.82f, 0.88f, 1f);
                mistCol = new Color(0.82f, 0.81f, 0.93f, 1f);
            }
            else if (themeKey == 3) // 第四章·幽冥沼泽（冷翠瘴雾）
            {
                farTint = new Color(0.78f, 0.90f, 0.84f, 1f);
                midTint = new Color(0.81f, 0.91f, 0.84f, 1f);
                gndTint = new Color(0.77f, 0.86f, 0.81f, 1f);
                mistCol = new Color(0.74f, 0.88f, 0.82f, 1f);
            }
            else if (themeKey == 4) // 第五章·寒霜剑冢（清冽冰青）
            {
                farTint = new Color(0.80f, 0.90f, 0.99f, 1f);
                midTint = new Color(0.84f, 0.92f, 0.99f, 1f);
                gndTint = new Color(0.80f, 0.88f, 0.94f, 1f);
                mistCol = new Color(0.82f, 0.92f, 1.00f, 1f);
            }
            else if (themeKey == 5) // 第六章·赤焰妖窟（冷炭底 + 远山微绛雾）
            {
                farTint = new Color(0.90f, 0.80f, 0.80f, 1f);
                midTint = new Color(0.88f, 0.80f, 0.79f, 1f);
                gndTint = new Color(0.82f, 0.79f, 0.78f, 1f);
                mistCol = new Color(0.86f, 0.77f, 0.76f, 1f);
            }
            else // 第一章·墨韵竹林（清冷青岚标准底）
            {
                farTint = new Color(0.88f, 0.93f, 0.98f, 1f);
                midTint = new Color(0.91f, 0.94f, 0.96f, 1f);
                gndTint = new Color(0.85f, 0.90f, 0.89f, 1f);
                mistCol = new Color(0.86f, 0.91f, 0.94f, 1f);
            }

            _farGradeMat.SetColor("_Tint", farTint);
            _farGradeMat.SetColor("_MistColor", mistCol);
            _midGradeMat.SetColor("_Tint", midTint);
            _midGradeMat.SetColor("_MistColor", mistCol);
            _groundGradeMat.SetColor("_Tint", gndTint);
            _groundGradeMat.SetColor("_MistColor", mistCol);
        }

        /// <summary>技能 4【金钟血怒】完整 5 层手绘光学特效编排（亮底双通 AlphaBlend + AdditiveGlow）。</summary>
        void SpawnIronShieldCastChoreography(int runeIdx)
        {
            Color mainTint = runeIdx == 1
                ? ArtLib.Hex("FF9052")   // 血怒赤金
                : (runeIdx == 2 ? ArtLib.Hex("74FFB0") : Color.white); // 回春翠玉 / 金钟鎏金
            Color glowTint = runeIdx == 1
                ? ArtLib.Hex("FF5232")
                : (runeIdx == 2 ? ArtLib.Hex("4BF27C") : ArtLib.Hex("FFD85E"));

            Vector3 feetPos = new Vector3(BattleSim.HeroX, GroundY + 0.05f, 0f);
            Vector3 bodyPos = new Vector3(BattleSim.HeroX, GroundY + 1.05f, 0f);

            // 层 1：脚下透视压扁八卦金光法阵快速展开并稳钉草皮（不再竖立成扁圆贴纸！）
            var srSeal = CreateFxObj("IronShieldSeal", feetPos, 0f, ArtLib.ShieldSeal, 91, mainTint, FxMatKind.Normal);
            _fxList.Add(new TransientFx
            {
                Go = srSeal.gameObject,
                Sr = srSeal,
                Life = 0.65f,
                StartScale = new Vector3(0.45f, 0.15f, 1f),
                EndScale = new Vector3(1.62f, 0.50f, 1f),
                ScalePower = 5f,
                RotSpeed = -95f,
                FadeStartU = 0.52f,
                BaseCol = mainTint
            });

            // 层 2：周身聚气金焰气旋（0.24s 高速旋缩聚能导入立体结界！）
            var srVortex = CreateFxObj("IronShieldVortex", bodyPos, 0f, ArtLib.ShieldVortex, 145, mainTint, FxMatKind.Normal);
            _fxList.Add(new TransientFx
            {
                Go = srVortex.gameObject,
                Sr = srVortex,
                Life = 0.26f,
                StartScale = Vector3.one * 1.42f,
                EndScale = Vector3.one * 0.52f,
                ScalePower = 3f,
                RotSpeed = -460f,
                FadeStartU = 0.42f,
                BaseCol = mainTint
            });

            // 层 3：星芒震爆外环（延迟 0.06s 随 5 层立体球罩撑开瞬间向外释放气浪，不遮挡人物核心剪影！）
            var srBurst = CreateFxObj("IronShieldBurst", bodyPos, 0f, ArtLib.ShieldBurst, 152, mainTint, FxMatKind.AdditiveSoft);
            srBurst.enabled = false;
            _fxList.Add(new TransientFx
            {
                Go = srBurst.gameObject,
                Sr = srBurst,
                Delay = 0.06f,
                Life = 0.34f,
                StartScale = Vector3.one * 0.55f,
                EndScale = Vector3.one * 1.85f,
                ScalePower = 5f,
                RotSpeed = 48f,
                FadeStartU = 0.36f,
                BaseCol = new Color(glowTint.r, glowTint.g, glowTint.b, 0.72f)
            });

            // 层 4：由常驻 5 层立体体积护盾罩（L0透视阵 + L1背后凹壳 + L2前球面菲涅尔六角晶格罩 + L3 3D绕体灵符）以 EaseOutBack 弹性撑起，彻底废除旧版扁平遮脸贴纸！
            _heroShieldSpawnTimer = 0.24f;

            // 层 5：贴地扬尘与上升金焰火星余韵
            SpawnDustPuff(feetPos, 4, 0.95f);
            SpawnHitSparks(bodyPos, glowTint, 8);
        }

        /// <summary>技能 5【万剑归宗】层 1：战场上空展开巨幅青金太极剑阵召唤法环（0.10s 即刻悬空铺开并持续至全部剑雨结束）。</summary>
        void SpawnSwordRainPortal()
        {
            Vector3 skyPos = new Vector3(BattleSim.HeroX + 2.35f, GroundY + 4.35f, 0f);
            var srCore = CreateFxObj("SwordRainPortalCore", skyPos, 0f, ArtLib.SwordRainSeal, 146, Color.white, FxMatKind.Normal);
            _fxList.Add(new TransientFx
            {
                Go = srCore.gameObject,
                Sr = srCore,
                Life = 1.25f,
                StartScale = new Vector3(0.85f, 0.55f, 1f),
                EndScale = new Vector3(2.45f, 1.72f, 1f),
                ScalePower = 7f,
                FadeStartU = 0.72f,
                BaseCol = Color.white
            });

            var srGlow = CreateFxObj("SwordRainPortalGlow", skyPos, 0f, ArtLib.SwordRainSeal, 147, new Color(0.42f, 0.94f, 1f, 0.48f), FxMatKind.AdditiveSoft);
            _fxList.Add(new TransientFx
            {
                Go = srGlow.gameObject,
                Sr = srGlow,
                Life = 1.18f,
                StartScale = new Vector3(1.0f, 0.65f, 1f),
                EndScale = new Vector3(2.80f, 1.95f, 1f),
                ScalePower = 6f,
                FadeStartU = 0.65f,
                BaseCol = new Color(0.42f, 0.94f, 1f, 0.48f)
            });
        }

        /// <summary>技能 5【万剑归宗】层 2~5：手绘青金灵剑倾泻贯地 + 命中十字星芒爆裂 + 地面残剑裂光（彻底告别 CircleSoft 白点！）。</summary>
        void SpawnSwordRainWave(bool isFinalGrandWave)
        {
            int count = isFinalGrandWave ? 8 : 6;
            Color cyanGlow = new Color(0.40f, 0.94f, 1f, 0.45f);
            Color goldTint = ArtLib.Hex("FFE278");
            // 优先将前几把飞剑精准瞄准当前可见存活敌人 X 坐标，杜绝“怪没被飞剑碰到却凭空倒下”！
            var liveXs = new List<float>(4);
            if (_sim != null)
            {
                float maxReachX = BattleSim.HeroX + (isFinalGrandWave ? 4.55f : 4.05f);
                for (int k = 0; k < _sim.Enemies.Count; k++)
                {
                    var u = _sim.Enemies[k];
                    if (u != null && !u.Dead && u.X <= BattleSim.MaxVisibleCombatX && u.X <= maxReachX)
                        liveXs.Add(u.X);
                }
            }

            for (int i = 0; i < count; i++)
            {
                bool isImperial = isFinalGrandWave && i == count / 2;
                float tx = (i < liveXs.Count)
                    ? liveXs[i] + UnityEngine.Random.Range(-0.12f, 0.12f)
                    : BattleSim.HeroX + 0.65f + i * 0.62f + UnityEngine.Random.Range(-0.16f, 0.16f);
                float startY = GroundY + (isImperial ? 5.15f : 4.35f + UnityEngine.Random.Range(0f, 0.55f));
                float delay = i * 0.032f;
                float flight = isImperial ? 0.22f : 0.20f;
                // 灵剑贴合 -16° 倾角从天幕法阵斜劈贯入地面，刃尖严丝合缝朝向运动速度向量！
                float dx = 1.05f;
                float dy = -(startY - (GroundY + 0.25f));
                float tiltDeg = Mathf.Atan2(dx, -dy) * Mathf.Rad2Deg;
                Vector3 vel = new Vector3(dx / flight, dy / flight, 0f);
                float sc = isImperial ? 1.52f : UnityEngine.Random.Range(0.92f, 1.16f);
                Color coreCol = isImperial ? goldTint : Color.white;

                var srBlade = CreateFxObj(
                    "SwordRainBlade",
                    new Vector3(tx - dx, startY, 0f),
                    tiltDeg,
                    ArtLib.SwordRainBlade,
                    isImperial ? 156 : 152,
                    coreCol,
                    FxMatKind.Normal);
                srBlade.enabled = delay <= 0f;
                _fxList.Add(new TransientFx
                {
                    Go = srBlade.gameObject,
                    Sr = srBlade,
                    Delay = delay,
                    Life = flight + 0.05f,
                    Vel = vel,
                    StartScale = new Vector3(sc * 0.88f, sc * 0.96f, 1f),
                    EndScale = new Vector3(sc * 1.05f, sc * 1.12f, 1f),
                    FadeStartU = 0.80f,
                    BaseCol = coreCol
                });

                // 辅层 Additive 拖尾流光
                var srWake = CreateFxObj(
                    "SwordRainWake",
                    new Vector3(tx - dx, startY + 0.18f, 0f),
                    tiltDeg,
                    ArtLib.SwordRainBlade,
                    153,
                    isImperial ? new Color(1f, 0.86f, 0.36f, 0.52f) : cyanGlow,
                    FxMatKind.AdditiveSoft);
                srWake.enabled = delay <= 0f;
                _fxList.Add(new TransientFx
                {
                    Go = srWake.gameObject,
                    Sr = srWake,
                    Delay = delay,
                    Life = flight + 0.04f,
                    Vel = vel,
                    StartScale = new Vector3(sc * 1.18f, sc * 1.24f, 1f),
                    EndScale = new Vector3(sc * 1.32f, sc * 1.38f, 1f),
                    FadeStartU = 0.60f,
                    BaseCol = isImperial ? new Color(1f, 0.86f, 0.36f, 0.52f) : cyanGlow
                });

                // 层 3：触地瞬间手绘星芒爆裂（严格按飞行耗时 delay + flight 错峰炸开！）
                if (isImperial || i % 2 == 0)
                {
                    var srImp = CreateFxObj(
                        "SwordRainImpact",
                        new Vector3(tx, GroundY + 0.42f, 0f),
                        UnityEngine.Random.Range(-14f, 14f),
                        ArtLib.SwordRainImpact,
                        isImperial ? 158 : 154,
                        coreCol,
                        FxMatKind.Normal);
                    srImp.enabled = false;
                    float impSc = isImperial ? 1.55f : 0.98f;
                    _fxList.Add(new TransientFx
                    {
                        Go = srImp.gameObject,
                        Sr = srImp,
                        Delay = delay + flight * 0.86f,
                        Life = isImperial ? 0.34f : 0.24f,
                        StartScale = Vector3.one * (impSc * 0.42f),
                        EndScale = Vector3.one * (impSc * 1.18f),
                        ScalePower = 5f,
                        FadeStartU = 0.48f,
                        BaseCol = coreCol
                    });
                }
            }

            // 层 5：地面三剑贯地剑痕裂光余韵（紧贴绿草皮 PinBottom，持续 0.82s 自然熄灭！）
            int clusters = isFinalGrandWave ? 3 : 2;
            for (int c = 0; c < clusters; c++)
            {
                float gx = BattleSim.HeroX + 1.25f + c * 1.45f;
                var srGnd = CreateFxObj(
                    "SwordRainGround",
                    new Vector3(gx, GroundY + 0.05f, 0f),
                    0f,
                    ArtLib.SwordRainGround,
                    142,
                    Color.white,
                    FxMatKind.Normal);
                srGnd.enabled = false;
                float gSc = isFinalGrandWave && c == 1 ? 1.26f : 0.96f;
                _fxList.Add(new TransientFx
                {
                    Go = srGnd.gameObject,
                    Sr = srGnd,
                    Delay = 0.18f + c * 0.06f,
                    Life = 0.82f,
                    StartScale = new Vector3(gSc * 0.84f, gSc * 0.88f, 1f),
                    EndScale = new Vector3(gSc * 1.04f, gSc * 1.02f, 1f),
                    ScalePower = 6f,
                    PinBottom = true,
                    PinBottomY = GroundY - 0.04f,
                    FadeStartU = 0.62f,
                    BaseCol = Color.white
                });
                SpawnDustPuff(new Vector3(gx, GroundY + 0.04f, 0f), 2, 0.90f, 0.20f + c * 0.06f);
            }
        }

        /// <summary>10 招全新可收集国潮神技（5..14）起手前摇演出 + 符文变身元素爆发。</summary>
        void SpawnCollectedHeroSkillCast(int bookId, int runeIdx, HeroSkillBookDef def, Color runeCol)
        {
            Vector3 heroPos = new Vector3(BattleSim.HeroX, GroundY + 0.95f, 0f);
            HeroAnimState anim = bookId switch
            {
                5 or 14 => HeroAnimState.EarthCleave,
                7 or 12 => HeroAnimState.Whirlwind,
                6 or 8 => HeroAnimState.Attack3,
                _ => HeroAnimState.Attack2
            };
            Hero.PlayAnim(anim);
            SpawnDustPuff(new Vector3(BattleSim.HeroX - 0.1f, GroundY + 0.02f, 0f), bookId >= 13 ? 5 : 3, 1.05f);
            SpawnHitSparks(heroPos + new Vector3(0.2f, 0.25f, 0f), runeCol, bookId >= 13 ? 10 : 6);
            SpawnShockwave(heroPos, runeCol, bookId >= 13 ? 3.2f : 2.1f);
            TriggerScreenFlash(runeCol, bookId >= 13 ? 0.24f : 0.14f, bookId >= 13 ? 0.14f : 0.08f);
            AddShake(bookId >= 13 ? 0.42f : 0.24f);
            SpawnFloatingText($"{def.Name}!", new Vector3(BattleSim.HeroX + 0.35f, GroundY + 2.48f, 0f), runeCol, bookId >= 13 ? 1.54f : 1.38f, true);

            string sfx = bookId switch
            {
                5 => "cleave",
                6 => "slash_heavy",
                7 => "whirlwind",
                8 => "slash_heavy",
                9 => "upgrade",
                10 => "sword_rain",
                11 => "upgrade",
                12 => "whirlwind",
                13 => "boss_slam",
                _ => "cleave"
            };
            ProceduralSfx.I?.Play(sfx, bookId >= 13 ? 0.94f : 0.82f);

            // 领域类起手即刻铺开大地法阵（碧玉青莲阵 / 太极剑域）与天际裂隙预兆（诛仙太古剑）
            if (bookId == 9)
            {
                Vector3 c = new Vector3(BattleSim.HeroX + 0.65f, GroundY + 0.42f, 0f);
                SpawnDualPassOpticalFx("LotusCastSeal", c, 0f, ArtLib.HeroFxLotusSeal, 148,
                    Color.Lerp(Color.white, runeCol, 0.32f), runeCol, 1.35f,
                    new Vector3(0.55f, 0.42f, 1f), new Vector3(2.35f, 1.85f, 1f), Vector3.zero, 45f, false);
            }
            else if (bookId == 11)
            {
                Vector3 c = new Vector3(BattleSim.HeroX + 1.55f, GroundY + 0.35f, 0f);
                SpawnDualPassOpticalFx("TaijiCastDomain", c, 0f, ArtLib.HeroFxTaijiDomain, 98,
                    Color.Lerp(Color.white, runeCol, 0.26f), runeCol, 1.65f,
                    new Vector3(0.70f, 0.48f, 1f), new Vector3(3.10f, 2.05f, 1f), Vector3.zero, -78f, false);
            }
            else if (bookId == 14)
            {
                Vector3 sky = new Vector3(BattleSim.HeroX + 1.75f, GroundY + 4.35f, 0f);
                SpawnShockwave(sky, runeCol, 3.8f);
                SpawnHitSparks(sky, ArtLib.Hex("FFF6CC"), 12);
            }
        }

        /// <summary>10 招全新神技（5..14）双通 AlphaBlend + AdditiveSoft 光学特效波次编排（零黑晕、明背景高饱和、符文真实变色！）。</summary>
        void SpawnCollectedHeroSkillWave(int bookId, int runeIdx, int waveIdx, float targetX, bool heavy)
        {
            var rDef = SkillAndTalentConfig.GetHeroSkillRune(bookId, runeIdx);
            Color runeCol = ArtLib.Hex(rDef.TintHex);
            Color coreTint = Color.Lerp(Color.white, runeCol, 0.35f);
            float baseX = Mathf.Clamp(targetX, BattleSim.HeroX + 0.85f, BattleSim.MaxVisibleCombatX + 0.2f);

            switch (bookId)
            {
                case 5: // 寒霜裂冰斩：破土玄冰剑刺 + 极寒霜环
                {
                    Vector3 gPos = new Vector3(baseX, GroundY + 0.02f, 0f);
                    SpawnDualPassOpticalFx("FrostSpears", gPos, 0f, ArtLib.HeroFxFrostSpears, 154,
                        coreTint, runeCol, 0.62f,
                        new Vector3(0.85f, 0.32f, 1f), new Vector3(2.15f, 2.05f, 1f), Vector3.zero, 0f, true);
                    var novaSp = ArtLib.Load("Fx/fx_boss_frost_nova") ?? ArtLib.ShockWave;
                    SpawnDualPassOpticalFx("FrostNovaRing", gPos + Vector3.up * 0.25f, 0f, novaSp, 148,
                        coreTint, runeCol, 0.48f,
                        new Vector3(0.65f, 0.38f, 1f), new Vector3(2.65f, 1.35f, 1f), Vector3.zero, 25f, false);
                    SpawnHitSparks(gPos + Vector3.up * 0.95f, runeCol, 10);
                    SpawnDustPuff(gPos, 5, 1.1f);
                    AddSlamPunch(0.18f);
                    TriggerHitStop(0.042f);
                    AddShake(0.44f);
                    ProceduralSfx.I?.Play("cleave", 0.86f);
                    break;
                }
                case 6: // 烈焰炎龙波：巨幅咆哮炎龙横贯全屏推进
                {
                    Vector3 start = new Vector3(BattleSim.HeroX + 0.75f, GroundY + 1.05f, 0f);
                    SpawnDualPassOpticalFx("DragonWave", start, 0f, ArtLib.HeroFxDragonWave, 158,
                        coreTint, runeCol, 0.54f,
                        new Vector3(1.15f, 0.95f, 1f), new Vector3(2.55f, 1.85f, 1f), new Vector3(5.4f, 0.12f, 0f), 0f, false);
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 p = new Vector3(BattleSim.HeroX + 1.2f + k * 1.15f, GroundY + 0.85f, 0f);
                        SpawnHitSparks(p, runeCol, 6);
                        SpawnDustPuff(new Vector3(p.x, GroundY + 0.04f, 0f), 2, 0.95f, k * 0.05f);
                    }
                    TriggerScreenFlash(runeCol, 0.18f, 0.10f);
                    TriggerHitStop(0.036f);
                    AddShake(0.42f);
                    ProceduralSfx.I?.Play("crit", 0.85f);
                    break;
                }
                case 7: // 瞬影五连斩：高频错角紫电/青电月牙瞬斩连闪
                {
                    float ox = baseX + ((waveIdx % 3) - 1) * 0.45f;
                    float oy = GroundY + 0.85f + (waveIdx % 2 == 0 ? 0.30f : -0.10f);
                    float ang = (waveIdx % 2 == 0 ? 22f : -28f) + waveIdx * 7f;
                    SpawnDualPassOpticalFx($"PhantomSlash_{waveIdx}", new Vector3(ox, oy, 0f), ang, ArtLib.HeroFxPhantomSlash, 156,
                        coreTint, runeCol, 0.24f,
                        new Vector3(0.95f, 0.85f, 1f), new Vector3(1.95f, 1.55f, 1f), new Vector3(1.4f, 0f, 0f), 0f, false);
                    SpawnHitSparks(new Vector3(ox, oy, 0f), runeCol, heavy ? 8 : 4);
                    AddShake(heavy ? 0.30f : 0.12f);
                    if (heavy) TriggerHitStop(0.034f);
                    ProceduralSfx.I?.Play(heavy ? "crit" : "slash", heavy ? 0.82f : 0.48f);
                    break;
                }
                case 8: // 噬血魔刃：猩红巨幅血月十字斩 + 血气回流治疗星尘
                {
                    Vector3 pos = new Vector3(baseX, GroundY + 1.08f, 0f);
                    var clawSp = ArtLib.Load("Fx/fx_boss_blood_claw") ?? ArtLib.HeroFxCloneCross;
                    SpawnDualPassOpticalFx("BloodMoonSlash", pos, -6f, clawSp, 158,
                        coreTint, runeCol, 0.46f,
                        new Vector3(0.95f, 0.95f, 1f), new Vector3(2.35f, 2.20f, 1f), Vector3.zero, 0f, false);
                    SpawnShockwave(pos, runeCol, 2.9f);
                    SpawnHitSparks(pos, runeCol, 10);
                    SpawnHitSparks(new Vector3(BattleSim.HeroX, GroundY + 1.0f, 0f), ArtLib.Hex("FF5C78"), 6);
                    TriggerScreenFlash(runeCol, 0.18f, 0.09f);
                    TriggerHitStop(0.045f);
                    AddShake(0.46f);
                    ProceduralSfx.I?.Play("crit", 0.88f);
                    break;
                }
                case 9: // 碧玉青莲阵：4 跳圣莲灵波绽放 + 翠玉回血粒子
                {
                    Vector3 c = new Vector3(BattleSim.HeroX + 0.95f, GroundY + 0.65f, 0f);
                    SpawnDualPassOpticalFx($"LotusPulse_{waveIdx}", c, waveIdx * 18f, ArtLib.HeroFxLotusSeal, 150,
                        coreTint, runeCol, 0.42f,
                        new Vector3(0.95f, 0.72f, 1f), new Vector3(2.15f, 1.65f, 1f), Vector3.zero, 30f, false);
                    SpawnShockwave(c, runeCol, 2.8f);
                    SpawnHitSparks(new Vector3(BattleSim.HeroX, GroundY + 1.15f, 0f), ArtLib.Hex("68FFAE"), 7);
                    AddShake(0.14f);
                    ProceduralSfx.I?.Play("upgrade", 0.56f);
                    break;
                }
                case 10: // 紫霄天雷引：5~7 道九霄天雷纵贯劈落全场
                {
                    float tx = Mathf.Clamp(BattleSim.HeroX + 1.15f + (waveIdx % 4) * 0.78f, BattleSim.HeroX + 0.9f, BattleSim.MaxVisibleCombatX);
                    Vector3 gPos = new Vector3(tx, GroundY + 0.02f, 0f);
                    SpawnDualPassOpticalFx($"ThunderPillar_{waveIdx}", gPos, UnityEngine.Random.Range(-5f, 5f), ArtLib.HeroFxThunderPillar, 160,
                        coreTint, runeCol, 0.34f,
                        new Vector3(0.85f, 1.45f, 1f), new Vector3(1.55f, 2.35f, 1f), Vector3.zero, 0f, true);
                    SpawnShockwave(gPos + Vector3.up * 0.18f, runeCol, heavy ? 2.8f : 2.0f);
                    SpawnHitSparks(gPos + Vector3.up * 0.9f, runeCol, heavy ? 9 : 5);
                    SpawnDustPuff(gPos, 3, 1.0f);
                    TriggerScreenFlash(runeCol, heavy ? 0.18f : 0.09f, 0.06f);
                    AddShake(heavy ? 0.42f : 0.20f);
                    if (heavy) TriggerHitStop(0.036f);
                    ProceduralSfx.I?.Play(heavy ? "cleave" : "crit", heavy ? 0.86f : 0.62f);
                    break;
                }
                case 11: // 太极剑域：八卦域内多波阴阳剑罡绞杀
                {
                    float tx = Mathf.Clamp(baseX + ((waveIdx % 3) - 1) * 0.65f, BattleSim.HeroX + 0.8f, BattleSim.MaxVisibleCombatX);
                    Vector3 p = new Vector3(tx, GroundY + 0.95f, 0f);
                    SpawnDualPassOpticalFx($"TaijiPulse_{waveIdx}", p, waveIdx * 36f, ArtLib.HeroFxTaijiDomain, 152,
                        coreTint, runeCol, 0.36f,
                        new Vector3(0.75f, 0.55f, 1f), new Vector3(2.15f, 1.60f, 1f), Vector3.zero, -90f, false);
                    SpawnHitSparks(p, runeCol, 6);
                    AddShake(0.16f);
                    ProceduralSfx.I?.Play("slash", 0.54f);
                    break;
                }
                case 12: // 修罗分身斩：墨影双刀必暴十字交叉斩
                {
                    float tx = Mathf.Clamp(baseX + (waveIdx % 2 == 0 ? -0.25f : 0.35f), BattleSim.HeroX + 0.9f, BattleSim.MaxVisibleCombatX);
                    Vector3 p = new Vector3(tx, GroundY + 1.05f, 0f);
                    SpawnDualPassOpticalFx($"CloneCross_{waveIdx}", p, (waveIdx - 1) * 14f, ArtLib.HeroFxCloneCross, 159,
                        coreTint, runeCol, 0.34f,
                        new Vector3(0.92f, 0.92f, 1f), new Vector3(2.30f, 2.15f, 1f), new Vector3(0.8f, 0f, 0f), 0f, false);
                    SpawnShockwave(p, runeCol, heavy ? 3.1f : 2.1f);
                    SpawnHitSparks(p, runeCol, heavy ? 11 : 6);
                    if (heavy) { TriggerScreenFlash(runeCol, 0.20f, 0.09f); TriggerHitStop(0.048f); }
                    AddShake(heavy ? 0.48f : 0.24f);
                    ProceduralSfx.I?.Play("crit", heavy ? 0.90f : 0.68f);
                    break;
                }
                case 13: // 焚天陨星坠（神话）：天外巨陨连环斜坠爆熔岩柱！
                {
                    float tx = Mathf.Clamp(BattleSim.HeroX + 1.15f + (waveIdx % 4) * 0.72f, BattleSim.HeroX + 0.95f, BattleSim.MaxVisibleCombatX);
                    Vector3 gPos = new Vector3(tx, GroundY + 0.04f, 0f);
                    var meteorSp = ArtLib.Load("Fx/fx_boss_meteor_burst") ?? ArtLib.HeroFxDragonWave;
                    var magmaSp = ArtLib.Load("Fx/fx_boss_magma_pillar") ?? ArtLib.EarthCleaveFrames[1];
                    SpawnDualPassOpticalFx($"MythicMeteor_{waveIdx}", gPos + new Vector3(-0.9f, 2.3f, 0f), -42f, meteorSp, 162,
                        coreTint, runeCol, 0.32f,
                        new Vector3(1.20f, 1.20f, 1f), new Vector3(2.15f, 2.15f, 1f), new Vector3(3.1f, -6.8f, 0f), 0f, false);
                    SpawnDualPassOpticalFx($"MythicMagma_{waveIdx}", gPos, 0f, magmaSp, 160,
                        coreTint, runeCol, 0.48f,
                        new Vector3(1.05f, 0.42f, 1f), new Vector3(1.95f, 2.05f, 1f), Vector3.zero, 0f, true);
                    SpawnShockwave(gPos + Vector3.up * 0.15f, runeCol, 3.2f);
                    SpawnHitSparks(gPos + Vector3.up * 0.9f, ArtLib.Hex("FFE678"), 11);
                    SpawnDustPuff(gPos, 5, 1.25f);
                    TriggerScreenFlash(runeCol, 0.22f, 0.10f);
                    AddSlamPunch(0.20f);
                    AddShake(0.54f);
                    if (waveIdx == 0) TriggerHitStop(0.055f);
                    ProceduralSfx.I?.Play("boss_slam", 0.90f);
                    break;
                }
                case 14: // 诛仙太古剑（神话）：百丈黄金太古神剑从天劈落斩神！
                {
                    Vector3 gPos = new Vector3(baseX, GroundY + 0.02f, 0f);
                    // 天剑主刀身从天贯下并稳稳钉地留驻辉光
                    SpawnDualPassOpticalFx("GodSwordDescend", gPos + new Vector3(0f, 2.8f, 0f), 0f, ArtLib.HeroFxGodSwordBlade, 166,
                        coreTint, runeCol, 0.20f,
                        new Vector3(2.15f, 2.55f, 1f), new Vector3(2.40f, 2.85f, 1f), new Vector3(0f, -13.5f, 0f), 0f, false);
                    SpawnDualPassOpticalFx("GodSwordImpact", gPos, 0f, ArtLib.HeroFxGodSwordBlade, 165,
                        Color.white, runeCol, 0.78f,
                        new Vector3(2.35f, 2.75f, 1f), new Vector3(2.55f, 2.95f, 1f), Vector3.zero, 0f, true);
                    SpawnDualPassOpticalFx("GodSwordSeal", gPos + Vector3.up * 0.18f, 0f, ArtLib.HeroFxTaijiDomain, 152,
                        coreTint, runeCol, 0.68f,
                        new Vector3(1.1f, 0.55f, 1f), new Vector3(3.6f, 1.75f, 1f), Vector3.zero, 40f, false);
                    SpawnShockwave(gPos + Vector3.up * 0.20f, runeCol, 4.4f);
                    SpawnShockwave(gPos + Vector3.up * 0.85f, ArtLib.Hex("FFF9D0"), 3.2f);
                    SpawnHitSparks(gPos + Vector3.up * 1.1f, ArtLib.Hex("FFE97A"), 16);
                    SpawnDustPuff(gPos, 7, 1.45f);
                    TriggerScreenFlash(ArtLib.Hex("FFF2B0"), 0.34f, 0.16f);
                    TriggerHitStop(0.072f);
                    AddSlamPunch(0.28f);
                    AddShake(0.84f);
                    ProceduralSfx.I?.Play("cleave", 0.98f);
                    break;
                }
            }
        }

        void SpawnDualPassOpticalFx(string name, Vector3 pos, float rotZ, Sprite sp, int sortingOrder,
            Color baseTint, Color glowTint, float life, Vector3 startScale, Vector3 endScale,
            Vector3 vel, float spinDeg, bool pinBottom)
        {
            if (sp == null) return;
            var srCore = CreateFxObj(name, pos, rotZ, sp, sortingOrder, baseTint, FxMatKind.Normal);
            _fxList.Add(new TransientFx
            {
                Go = srCore.gameObject, Sr = srCore, Life = life,
                Vel = vel, RotSpeed = spinDeg,
                StartScale = startScale, EndScale = endScale,
                ScalePower = 5f, FadeStartU = 0.52f,
                PinBottom = pinBottom, PinBottomY = GroundY - 0.02f,
                BaseCol = baseTint
            });
            Color gCol = new Color(glowTint.r, glowTint.g, glowTint.b, 0.64f);
            var srGlow = CreateFxObj(name + "_Glow", pos, rotZ, sp, sortingOrder + 1, gCol, FxMatKind.AdditiveSoft);
            _fxList.Add(new TransientFx
            {
                Go = srGlow.gameObject, Sr = srGlow, Life = life * 0.90f,
                Vel = vel, RotSpeed = spinDeg,
                StartScale = startScale * 1.12f, EndScale = endScale * 1.16f,
                ScalePower = 5f, FadeStartU = 0.42f,
                PinBottom = pinBottom, PinBottomY = GroundY - 0.02f,
                BaseCol = gCol
            });
        }

        void SyncHeroVisualEquipment(bool playPopFx = false)
        {
            if (Hero == null || _sim == null) return;
            for (int i = 0; i <= (int)EquipSlot.Wing; i++)
            {
                var slot = (EquipSlot)i;
                var vis = _session != null ? _session.GetEffectiveVisualItem(slot) : _sim.Equipped[i];
                Hero.ApplySlot(slot, vis, playPopFx);
            }
        }

        void SpawnSwordIntentDragonSlash(bool manualTap)
        {
            Color fireGold = ArtLib.Hex("FF9824");
            Color crimsonCore = ArtLib.Hex("FF3D22");
            Color brightGold = ArtLib.Hex("FFE87A");

            SpawnHeavySlashWave();
            SpawnEarthCleaveEruption();

            for (int k = 0; k < 3; k++)
            {
                float sx = BattleSim.HeroX + 1.15f + k * 1.15f;
                Vector3 pos = new Vector3(sx, GroundY + 0.95f + (k % 2) * 0.25f, 0f);
                SpawnShockwave(pos, k == 1 ? brightGold : fireGold, (manualTap ? 3.2f : 2.6f) + k * 0.35f);
                SpawnHitSparks(pos, k == 0 ? crimsonCore : brightGold, manualTap ? 9 : 6);
                SpawnDustPuff(new Vector3(sx, GroundY + 0.04f, 0f), 3, 1.15f, k * 0.05f);
            }

            // 横贯全屏的炽金墨火斩天剑罡弧波
            Vector3 sweepPos = new Vector3(BattleSim.HeroX + 2.0f, GroundY + 1.18f, 0f);
            var sr = CreateFxObj("SwordIntentSweep", sweepPos, -8f, ArtLib.SlashArc ?? ArtLib.SparkStar, 166, brightGold, FxMatKind.Additive);
            _fxList.Add(new TransientFx
            {
                Go = sr.gameObject,
                Sr = sr,
                Life = 0.42f,
                Vel = new Vector3(3.6f, 0.25f, 0f),
                StartScale = new Vector3(2.8f, 1.85f, 1f),
                EndScale = new Vector3(5.6f, 2.65f, 1f),
                ScalePower = 4f,
                FadeStartU = 0.45f,
                BaseCol = manualTap ? brightGold : fireGold
            });
        }

        /// <summary>业界顶级实时换装完整演出：立刻上身 + 部位星尘爆发 + 底部槽位流光飞入 + 战力飘字 + 底部格同步高亮。</summary>
        void OnHeroEquipChanged(EquipItem item, int powerDelta)
        {
            if (item == null) return;
            _lastVisualRevision = _sim.EquipVisualRevision;
            var vis = _session != null ? _session.GetEffectiveVisualItem(item.Slot) : item;
            Hero.ApplySlot(item.Slot, vis, true);
            _onSlotVisualEquipped?.Invoke(item.Slot);

            Color rc = ArtLib.Hex(SimBalance.RarityHex[(int)item.Rarity]);
            Vector3 slotWorld = Hero.GetSlotWorldPos(item.Slot);
            SpawnHitSparks(slotWorld, rc, item.Rarity >= Rarity.Epic ? 10 : 6);
            SpawnEquipFlyIn(item.Slot, rc);

            // 穿戴瞬间已有部位星尘爆闪 + 槽位飞入流光 + 顶部战力飙升合并横幅，避免连续换装时头顶文字重叠！

            if (item.Rarity >= Rarity.Epic) AddShake(0.20f);
            ProceduralSfx.I?.Play("equip", 0.84f);
        }

        void SpawnEquipFlyIn(EquipSlot slot, Color col)
        {
            if (_cam == null || _slotScreenPosProvider == null) return;
            Vector3 screenStart = _slotScreenPosProvider(slot);
            if (screenStart.sqrMagnitude < 0.01f) return;

            Vector3 p0 = _cam.ScreenToWorldPoint(new Vector3(screenStart.x, screenStart.y, 10f));
            p0.z = 0f;
            Vector3 p2 = Hero.GetSlotWorldPos(slot);
            p2.z = 0f;
            Vector3 p1 = (p0 + p2) * 0.5f + new Vector3(UnityEngine.Random.Range(-1.1f, 0.9f), 1.35f, 0f);

            var go = new GameObject("EquipFlyOrb");
            go.transform.SetParent(transform, false);
            go.transform.position = p0;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtLib.SparkStar;
            sr.color = col;
            sr.sortingOrder = 160;
            go.transform.localScale = Vector3.one * 0.85f;

            var tr = go.AddComponent<TrailRenderer>();
            tr.time = 0.16f;
            tr.startWidth = 0.34f;
            tr.endWidth = 0.02f;
            tr.sortingOrder = 158;
            tr.material = new Material(Shader.Find("Sprites/Default"));
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(col, 0.4f), new GradientColorKey(col, 1f) },
                new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            tr.colorGradient = grad;

            _flyOrbs.Add(new EquipFlyOrb
            {
                Go = go,
                Sr = sr,
                P0 = p0,
                P1 = p1,
                P2 = p2,
                Age = 0f,
                Life = 0.24f,
                Col = col,
                TargetSlot = slot
            });
        }

        void TickEquipFlyOrbs(float dt)
        {
            for (int i = _flyOrbs.Count - 1; i >= 0; i--)
            {
                var o = _flyOrbs[i];
                o.Age += dt;
                if (o.Age >= o.Life)
                {
                    Vector3 endPos = Hero != null ? Hero.GetSlotWorldPos(o.TargetSlot) : o.P2;
                    SpawnHitSparks(endPos, o.Col, 6);
                    Destroy(o.Go);
                    _flyOrbs.RemoveAt(i);
                    continue;
                }
                float u = o.Age / o.Life;
                float t = 1f - Mathf.Pow(1f - u, 2f);
                Vector3 target = Hero != null ? Hero.GetSlotWorldPos(o.TargetSlot) : o.P2;
                Vector3 pos = (1f - t) * (1f - t) * o.P0 + 2f * (1f - t) * t * o.P1 + t * t * target;
                pos.z = 0f;
                o.Go.transform.position = pos;
                o.Go.transform.Rotate(0f, 0f, 720f * dt);
                _flyOrbs[i] = o;
            }
        }

        public void ResetVisualsAfterReload()
        {
            if (_sim != null && Hero != null)
            {
                _lastVisualRevision = _sim.EquipVisualRevision;
                SyncHeroVisualEquipment(false);
                Hero.PlayAnim(HeroAnimState.Idle);
            }
            _heroShieldWasActive = false;
            _heroShieldSpawnTimer = 0f;
            for (int i = _flyOrbs.Count - 1; i >= 0; i--)
                if (_flyOrbs[i].Go != null) Destroy(_flyOrbs[i].Go);
            _flyOrbs.Clear();
            for (int i = _lootBeams.Count - 1; i >= 0; i--)
                if (_lootBeams[i].Go != null) Destroy(_lootBeams[i].Go);
            _lootBeams.Clear();
            for (int i = _floatTexts.Count - 1; i >= 0; i--)
                if (_floatTexts[i].Rt != null) Destroy(_floatTexts[i].Rt.gameObject);
            _floatTexts.Clear();
            foreach (var kv in _enemies)
                if (kv.Value != null && !kv.Value.IsDying) kv.Value.TriggerFadeOut();
        }

        void SyncEnemies(float dt)
        {
            _simUnitMap.Clear();
            for (int i = 0; i < _sim.Enemies.Count; i++)
            {
                var u = _sim.Enemies[i];
                _simUnitMap[u.Id] = u;
                if (!u.Dead && !_enemies.ContainsKey(u.Id))
                {
                    var evView = EnemyView.Create(transform, u, GroundY);
                    if (u.IsBoss)
                    {
                        evView.OnBossFootstepStomp += OnBossFootstepStomp;
                        if (_sim.Phase == BattlePhase.BossIntro)
                            evView.TriggerBossEntrance();
                    }
                    _enemies[u.Id] = evView;
                }
            }

            _enemiesToRemove.Clear();
            foreach (var kv in _enemies)
            {
                _simUnitMap.TryGetValue(kv.Key, out var u);
                if (kv.Value != null)
                {
                    if (u != null && u.Dead && !kv.Value.IsDying)
                    {
                        // 兜底保护：若任何死亡事件漏网，立刻触发击飞死亡动画，绝不让怪僵在 0 血随后瞬间消失
                        kv.Value.TriggerDie();
                    }
                    else if (u == null && !kv.Value.IsDying)
                    {
                        // 非死亡切场退场（如切关/进副本/清档）：单次轻烟 + 0.24s 平滑淡出，彻底告别 0 帧凭空消失！
                        SpawnDustPuff(kv.Value.transform.localPosition + Vector3.up * 0.4f, 2, 0.65f);
                        kv.Value.TriggerFadeOut();
                    }
                }
                if (!kv.Value.TickView(u, dt, GroundY))
                    _enemiesToRemove.Add(kv.Key);
            }
            for (int i = 0; i < _enemiesToRemove.Count; i++)
                _enemies.Remove(_enemiesToRemove[i]);
        }

        void OnBossFootstepStomp(Vector3 pos, float intensity)
        {
            int dustCnt = intensity >= 0.7f ? 6 : 2;
            SpawnDustPuff(pos, dustCnt, 0.85f + intensity * 0.55f);
            AddShake(intensity * 0.34f);
            if (intensity >= 0.7f)
            {
                SpawnShockwave(pos, ArtLib.Hex("FF9E48"), 2.4f);
                AddSlamPunch(0.14f);
                ProceduralSfx.I?.Play("boss_slam", 0.78f);
            }
            else if (intensity >= 0.35f)
            {
                ProceduralSfx.I?.Play("hit", 0.24f);
            }
        }

        /// <summary>6 大首领 8 套手绘光学技能特效编排（零黑晕双通 AlphaBlend + AdditiveSoft + 顿帧震屏 + 破招打断高光！）。</summary>
        void SpawnBossSkillVfx(BattleEvent ev)
        {
            var skill = (BossSkillKind)ev.IntParam;
            Vector3 bossPos = new Vector3(BattleSim.HeroX + 2.2f, GroundY + 1.35f, 0f);
            if (_enemies.TryGetValue(ev.TargetId, out var bView))
            {
                bossPos = bView.transform.localPosition + Vector3.up * 1.35f;
                if (ev.BoolParam)
                {
                    bView.StopTelegraph(playSlamAnim: false);
                    bView.TriggerKnockUp(0.28f);
                }
                else
                {
                    bView.StopTelegraph(playSlamAnim: true);
                }
            }

            // (A) 眩晕破招打断高光反馈！
            if (ev.BoolParam)
            {
                TriggerScreenFlash(ArtLib.Hex("FFE670"), 0.24f, 0.14f);
                TriggerHitStop(0.065f);
                AddShake(0.55f);
                SpawnHandHitBurst(bossPos, 1.40f, true);
                SpawnShockwave(bossPos, ArtLib.Hex("6BFF8E"), 3.2f);
                SpawnHitSparks(bossPos, ArtLib.Hex("FFE670"), 10);
                SpawnFloatingText("★ 破招打断!", bossPos + Vector3.up * 1.15f, ArtLib.Hex("FFE670"), 1.36f, true);
                ProceduralSfx.I?.Play("crit", 0.94f);
                return;
            }

            Vector3 heroFeet = new Vector3(BattleSim.HeroX + 0.12f, GroundY + 0.04f, 0f);
            Vector3 heroBody = new Vector3(BattleSim.HeroX + 0.18f, GroundY + 1.05f, 0f);

            switch (skill)
            {
                case BossSkillKind.MoltenSlam:
                case BossSkillKind.FlameStompWave:
                {
                    // 熔岩裂地爆柱：底端贴地冲天喷发 + 炽热Additive叠加 + 碎石与冲击波！
                    var pillarSp = ArtLib.Load("Fx/fx_boss_magma_pillar") ?? ArtLib.EarthCleaveFrames[1];
                    var srCore = CreateFxObj("BossMagmaPillar", heroFeet, 0f, pillarSp, 152, Color.white, FxMatKind.Normal);
                    _fxList.Add(new TransientFx
                    {
                        Go = srCore.gameObject, Sr = srCore, Life = 0.56f,
                        StartScale = new Vector3(1.10f, 0.35f, 1f),
                        EndScale = new Vector3(1.52f, 1.72f, 1f),
                        ScalePower = 6f, FadeStartU = 0.55f, BaseCol = Color.white
                    });
                    var srGlow = CreateFxObj("BossMagmaGlow", heroFeet, 0f, pillarSp, 153, new Color(1f, 0.62f, 0.22f, 0.65f), FxMatKind.AdditiveSoft);
                    _fxList.Add(new TransientFx
                    {
                        Go = srGlow.gameObject, Sr = srGlow, Life = 0.48f,
                        StartScale = new Vector3(1.25f, 0.45f, 1f),
                        EndScale = new Vector3(1.75f, 1.95f, 1f),
                        ScalePower = 5f, FadeStartU = 0.45f, BaseCol = new Color(1f, 0.62f, 0.22f, 0.65f)
                    });
                    SpawnShockwave(heroFeet + Vector3.up * 0.10f, ArtLib.Hex("FF521A"), 3.2f);
                    SpawnDustPuff(heroFeet, 5, 1.15f);
                    SpawnHitSparks(heroBody, ArtLib.Hex("FF9828"), 8);
                    AddSlamPunch(0.22f);
                    TriggerScreenFlash(ArtLib.Hex("FF5C24"), 0.18f, 0.09f);
                    SpawnFloatingText(EnemyCatalog.GetBossSkillDisplayName(skill) + "!", bossPos + Vector3.up * 1.15f, ArtLib.Hex("FF9E38"), 1.18f, true);
                    break;
                }
                case BossSkillKind.ShieldCharge:
                case BossSkillKind.BronzeQuake:
                {
                    // 玄铁盾撞冲击波：金色弧形气浪从首领猛推过主角！
                    var waveSp = ArtLib.Load("Fx/fx_boss_charge_wave") ?? ArtLib.ShockWave;
                    Vector3 midPos = new Vector3(BattleSim.HeroX + 0.95f, GroundY + 1.05f, 0f);
                    var srWave = CreateFxObj("BossShieldWave", midPos, 0f, waveSp, 152, Color.white, FxMatKind.Normal);
                    _fxList.Add(new TransientFx
                    {
                        Go = srWave.gameObject, Sr = srWave, Life = 0.36f,
                        Vel = new Vector3(-3.8f, 0f, 0f),
                        StartScale = new Vector3(0.95f, 1.15f, 1f),
                        EndScale = new Vector3(1.85f, 1.45f, 1f),
                        ScalePower = 4f, FadeStartU = 0.48f, BaseCol = Color.white
                    });
                    var srGlow = CreateFxObj("BossShieldWaveGlow", midPos, 0f, waveSp, 153, new Color(1f, 0.84f, 0.36f, 0.58f), FxMatKind.AdditiveSoft);
                    _fxList.Add(new TransientFx
                    {
                        Go = srGlow.gameObject, Sr = srGlow, Life = 0.32f,
                        Vel = new Vector3(-4.1f, 0f, 0f),
                        StartScale = new Vector3(1.10f, 1.25f, 1f),
                        EndScale = new Vector3(2.10f, 1.60f, 1f),
                        ScalePower = 4f, FadeStartU = 0.40f, BaseCol = new Color(1f, 0.84f, 0.36f, 0.58f)
                    });
                    SpawnDustPuff(heroFeet, 5, 1.05f);
                    SpawnHitSparks(heroBody, ArtLib.Hex("FFD258"), 8);
                    AddSlamPunch(0.16f);
                    TriggerScreenFlash(ArtLib.Hex("FFD258"), 0.15f, 0.08f);
                    SpawnFloatingText("镇岳盾撞!", bossPos + Vector3.up * 1.15f, ArtLib.Hex("FFE27A"), 1.18f, true);
                    break;
                }
                case BossSkillKind.BloodLeapClaw:
                {
                    // 血影十字利爪斩：巨幅猩红 X 型撕裂抓痕横扫主角！
                    var clawSp = ArtLib.Load("Fx/fx_boss_blood_claw") ?? ArtLib.SlashArc;
                    var srClaw = CreateFxObj("BossBloodClaw", heroBody, UnityEngine.Random.Range(-8f, 8f), clawSp, 154, Color.white, FxMatKind.Normal);
                    _fxList.Add(new TransientFx
                    {
                        Go = srClaw.gameObject, Sr = srClaw, Life = 0.38f,
                        StartScale = Vector3.one * 0.85f, EndScale = Vector3.one * 1.65f,
                        ScalePower = 5f, FadeStartU = 0.42f, BaseCol = Color.white
                    });
                    var srGlow = CreateFxObj("BossBloodClawGlow", heroBody, 0f, clawSp, 155, new Color(1f, 0.22f, 0.38f, 0.62f), FxMatKind.AdditiveSoft);
                    _fxList.Add(new TransientFx
                    {
                        Go = srGlow.gameObject, Sr = srGlow, Life = 0.34f,
                        StartScale = Vector3.one * 0.95f, EndScale = Vector3.one * 1.85f,
                        ScalePower = 5f, FadeStartU = 0.35f, BaseCol = new Color(1f, 0.22f, 0.38f, 0.62f)
                    });
                    SpawnHitSparks(heroBody, ArtLib.Hex("FF2E54"), 9);
                    TriggerScreenFlash(ArtLib.Hex("FF244C"), 0.18f, 0.09f);
                    ProceduralSfx.I?.Play("slash_heavy", 0.85f);
                    SpawnFloatingText("血月扑杀!", bossPos + Vector3.up * 1.15f, ArtLib.Hex("FF5876"), 1.18f, true);
                    break;
                }
                case BossSkillKind.VenomRitualChannel:
                {
                    var ringSp = ArtLib.Load("Fx/fx_boss_rune_ring") ?? ArtLib.CircleRing;
                    Vector3 bFeet = new Vector3(bossPos.x, GroundY + 0.05f, 0f);
                    var srRing = CreateFxObj("BossVenomRitual", bFeet, 0f, ringSp, 92, ArtLib.Hex("4BF28C"), FxMatKind.AdditiveSoft);
                    _fxList.Add(new TransientFx
                    {
                        Go = srRing.gameObject, Sr = srRing, Life = 0.72f,
                        StartScale = new Vector3(1.2f, 0.40f, 1f), EndScale = new Vector3(3.2f, 1.05f, 1f),
                        ScalePower = 4f, RotSpeed = -120f, FadeStartU = 0.50f, BaseCol = ArtLib.Hex("4BF28C")
                    });
                    break;
                }
                case BossSkillKind.VenomPool:
                {
                    // 腐骨毒潭阵：持续 3.8 秒旋动铺在主角脚下石台的幽绿毒阵！
                    var poolSp = ArtLib.Load("Fx/fx_boss_venom_pool") ?? ArtLib.CircleRing;
                    float poolDur = Mathf.Clamp(ev.FloatParam > 0.5f ? ev.FloatParam : 3.8f, 1.5f, 5.0f);
                    var srPool = CreateFxObj("BossVenomPool", heroFeet, 0f, poolSp, 44, Color.white, FxMatKind.Normal);
                    _fxList.Add(new TransientFx
                    {
                        Go = srPool.gameObject, Sr = srPool, Life = poolDur,
                        StartScale = new Vector3(1.15f, 0.42f, 1f), EndScale = new Vector3(2.45f, 0.86f, 1f),
                        ScalePower = 8f, FadeStartU = 0.80f, BaseCol = Color.white
                    });
                    var srPoolGlow = CreateFxObj("BossVenomPoolGlow", heroFeet + Vector3.up * 0.02f, 0f, poolSp, 45, new Color(0.32f, 1f, 0.58f, 0.48f), FxMatKind.AdditiveSoft);
                    _fxList.Add(new TransientFx
                    {
                        Go = srPoolGlow.gameObject, Sr = srPoolGlow, Life = poolDur,
                        StartScale = new Vector3(1.20f, 0.45f, 1f), EndScale = new Vector3(2.65f, 0.94f, 1f),
                        ScalePower = 8f, FadeStartU = 0.76f, BaseCol = new Color(0.32f, 1f, 0.58f, 0.48f)
                    });
                    SpawnFloatingText("腐骨毒潭!", bossPos + Vector3.up * 1.15f, ArtLib.Hex("5EFF9E"), 1.16f, true);
                    ProceduralSfx.I?.Play("upgrade", 0.72f);
                    break;
                }
                case BossSkillKind.FrostSwordVolley:
                {
                    Vector3 origin = bossPos + new Vector3(-0.75f, 0.30f, 0f);
                    for (int k = 0; k < 3; k++)
                        SpawnEnemyProjectile(origin + new Vector3(0f, (k - 1) * 0.24f, 0f), k * 0.14f, 0.20f, EnemyProjectileKind.FrostBlade, false);
                    SpawnFloatingText("万冰剑阵!", bossPos + Vector3.up * 1.15f, ArtLib.Hex("7CF4FF"), 1.16f, true);
                    ProceduralSfx.I?.Play("sword_rain", 0.78f);
                    break;
                }
                case BossSkillKind.FrostNova:
                {
                    var novaSp = ArtLib.Load("Fx/fx_boss_frost_nova") ?? ArtLib.ShockWave;
                    var srNova = CreateFxObj("BossFrostNova", heroBody, 0f, novaSp, 152, Color.white, FxMatKind.Normal);
                    _fxList.Add(new TransientFx
                    {
                        Go = srNova.gameObject, Sr = srNova, Life = 0.44f,
                        StartScale = Vector3.one * 0.55f, EndScale = Vector3.one * 2.15f,
                        ScalePower = 5f, RotSpeed = 65f, FadeStartU = 0.45f, BaseCol = Color.white
                    });
                    var srGlow = CreateFxObj("BossFrostNovaGlow", heroBody, 0f, novaSp, 153, new Color(0.45f, 0.94f, 1f, 0.60f), FxMatKind.AdditiveSoft);
                    _fxList.Add(new TransientFx
                    {
                        Go = srGlow.gameObject, Sr = srGlow, Life = 0.40f,
                        StartScale = Vector3.one * 0.65f, EndScale = Vector3.one * 2.45f,
                        ScalePower = 5f, RotSpeed = -75f, FadeStartU = 0.38f, BaseCol = new Color(0.45f, 0.94f, 1f, 0.60f)
                    });
                    SpawnHitSparks(heroBody, ArtLib.Hex("8CEEFF"), 10);
                    TriggerScreenFlash(ArtLib.Hex("72ECFF"), 0.18f, 0.10f);
                    SpawnFloatingText("极寒霜环!", bossPos + Vector3.up * 1.15f, ArtLib.Hex("8CEEFF"), 1.18f, true);
                    break;
                }
                case BossSkillKind.MeteorBarrage:
                {
                    var burstSp = ArtLib.Load("Fx/fx_boss_meteor_burst") ?? ArtLib.ShockWave;
                    var metSp = ArtLib.Load("Fx/fx_enemy_meteor") ?? ArtLib.SparkStar;
                    for (int k = 0; k < 3; k++)
                    {
                        float dly = k * 0.22f;
                        float tx = BattleSim.HeroX + (k - 1) * 0.55f;
                        Vector3 skyFrom = new Vector3(tx + 1.8f, GroundY + 4.8f, 0f);
                        Vector3 impactPos = new Vector3(tx, GroundY + 0.35f, 0f);
                        var srMet = CreateFxObj("BossMeteor_" + k, skyFrom, -35f, metSp, 153, Color.white, FxMatKind.Normal);
                        srMet.enabled = dly <= 0f;
                        _fxList.Add(new TransientFx
                        {
                            Go = srMet.gameObject, Sr = srMet, Delay = dly, Life = 0.20f,
                            Vel = (impactPos - skyFrom) / 0.20f,
                            StartScale = Vector3.one * 1.15f, EndScale = Vector3.one * 1.35f,
                            FadeStartU = 0.85f, BaseCol = Color.white
                        });
                        var srExp = CreateFxObj("BossMeteorBurst_" + k, impactPos + Vector3.up * 0.35f, UnityEngine.Random.Range(-15f, 15f), burstSp, 154, Color.white, FxMatKind.Normal);
                        srExp.enabled = false;
                        _fxList.Add(new TransientFx
                        {
                            Go = srExp.gameObject, Sr = srExp, Delay = dly + 0.18f, Life = 0.44f,
                            StartScale = Vector3.one * 0.55f, EndScale = Vector3.one * 1.85f,
                            ScalePower = 5f, FadeStartU = 0.48f, BaseCol = Color.white
                        });
                    }
                    AddShake(0.62f);
                    TriggerScreenFlash(ArtLib.Hex("FF5820"), 0.20f, 0.12f);
                    ProceduralSfx.I?.Play("boss_slam", 0.90f);
                    SpawnFloatingText("九幽陨火连轰!", bossPos + Vector3.up * 1.25f, ArtLib.Hex("FF8C32"), 1.22f, true);
                    break;
                }
                case BossSkillKind.InfernoDemonSlash:
                {
                    var slashSp = ArtLib.Load("Fx/fx_boss_demon_slash") ?? ArtLib.SlashArc;
                    Vector3 from = new Vector3(bossPos.x - 0.65f, GroundY + 1.25f, 0f);
                    var srCore = CreateFxObj("BossDemonSlash", from, 0f, slashSp, 154, Color.white, FxMatKind.Normal);
                    _fxList.Add(new TransientFx
                    {
                        Go = srCore.gameObject, Sr = srCore, Life = 0.42f,
                        Vel = new Vector3(-5.2f, 0f, 0f),
                        StartScale = Vector3.one * 1.15f, EndScale = Vector3.one * 2.05f,
                        ScalePower = 4f, FadeStartU = 0.55f, BaseCol = Color.white
                    });
                    var srGlow = CreateFxObj("BossDemonSlashGlow", from, 0f, slashSp, 155, new Color(1f, 0.28f, 0.20f, 0.65f), FxMatKind.AdditiveSoft);
                    _fxList.Add(new TransientFx
                    {
                        Go = srGlow.gameObject, Sr = srGlow, Life = 0.38f,
                        Vel = new Vector3(-5.5f, 0f, 0f),
                        StartScale = Vector3.one * 1.28f, EndScale = Vector3.one * 2.30f,
                        ScalePower = 4f, FadeStartU = 0.45f, BaseCol = new Color(1f, 0.28f, 0.20f, 0.65f)
                    });
                    SpawnHitSparks(heroBody, ArtLib.Hex("FF4222"), 10);
                    TriggerHitStop(0.048f);
                    AddShake(0.68f);
                    TriggerScreenFlash(ArtLib.Hex("FF3824"), 0.22f, 0.11f);
                    ProceduralSfx.I?.Play("cleave", 0.92f);
                    SpawnFloatingText("焚天魔月斩!", bossPos + Vector3.up * 1.25f, ArtLib.Hex("FF6442"), 1.24f, true);
                    break;
                }
            }
        }

        /// <summary>全 7 类远程/法系/首领飞行投射物（按真实距离飞行时长与弹道类型差异化呈现，支持二连射！）。</summary>
        void SpawnEnemyProjectile(Vector3 startPos, float delay, float travelDur, EnemyProjectileKind kind, bool isMultiShot)
        {
            string fxKey = kind switch
            {
                EnemyProjectileKind.CrossbowBolt => "Fx/fx_enemy_bolt",
                EnemyProjectileKind.TalismanOrb => "Fx/fx_enemy_talisman",
                EnemyProjectileKind.VenomGlob => "Fx/fx_enemy_venom",
                EnemyProjectileKind.FrostBlade => "Fx/fx_enemy_frost_blade",
                EnemyProjectileKind.InfernoMeteor => "Fx/fx_enemy_meteor",
                EnemyProjectileKind.SoulHealBolt => "Fx/fx_enemy_heal_orb",
                _ => "Fx/fx_enemy_arrow"
            };
            var sp = ArtLib.Load(fxKey) ?? ArtLib.Load("Fx/fx_enemy_arrow") ?? ArtLib.EnergyShard;
            float baseScale = kind switch
            {
                EnemyProjectileKind.InfernoMeteor => 1.05f,
                EnemyProjectileKind.FrostBlade => 0.92f,
                EnemyProjectileKind.VenomGlob => 0.80f,
                EnemyProjectileKind.TalismanOrb => 0.82f,
                _ => 0.74f
            };
            bool lobbed = kind == EnemyProjectileKind.VenomGlob || kind == EnemyProjectileKind.InfernoMeteor;
            float flight = Mathf.Clamp(travelDur, 0.16f, 0.54f);
            int shots = isMultiShot ? 2 : 1;

            for (int s = 0; s < shots; s++)
            {
                float shotDelay = delay + s * 0.15f;
                Vector3 from = startPos + new Vector3(0f, s * 0.14f, 0f);
                Vector3 targetPos = new Vector3(BattleSim.HeroX + 0.25f, GroundY + 0.92f + (s == 1 ? 0.12f : 0f), 0f);
                Vector3 vel = (targetPos - from) / flight;
                float grav = lobbed ? 5.2f : 0f;
                if (lobbed) vel.y += 0.5f * grav * flight;

                var sr = CreateFxObj("EnemyProj_" + kind, from, 0f, sp, 154, Color.white, FxMatKind.Normal);
                sr.enabled = shotDelay <= 0f;
                _fxList.Add(new TransientFx
                {
                    Go = sr.gameObject,
                    Sr = sr,
                    Delay = shotDelay,
                    Life = flight,
                    Vel = vel,
                    Gravity = grav,
                    StartScale = Vector3.one * (baseScale * 0.94f),
                    EndScale = Vector3.one * (baseScale * 1.04f),
                    FadeStartU = 0.86f,
                    BaseCol = Color.white
                });
            }
        }

        /// <summary>怪物近战挥砸/爪击/重戟/首领重拳命中刀弧特效，让每一次怪物出手清晰可见！</summary>
        void SpawnEnemyMeleeSlash(EnemyView attacker)
        {
            Color col = attacker.Archetype switch
            {
                EnemyArchetype.Wolf => ArtLib.Hex("FF4B3A"),
                EnemyArchetype.ShadowAssassin => ArtLib.Hex("C84BFF"),
                EnemyArchetype.BossBloodWolf => ArtLib.Hex("FF2644"),
                EnemyArchetype.Knight => ArtLib.Hex("B8D2E8"),
                EnemyArchetype.StoneGolem => ArtLib.Hex("D6C8A0"),
                EnemyArchetype.BossIronGolem => ArtLib.Hex("8CE0FF"),
                EnemyArchetype.FlameBrute => ArtLib.Hex("FF741A"),
                EnemyArchetype.BossTreant => ArtLib.Hex("FF6A1A"),
                EnemyArchetype.BossInfernoLord => ArtLib.Hex("FF4818"),
                EnemyArchetype.BoneSpearman => ArtLib.Hex("F2E4B8"),
                _ => ArtLib.Hex("E8C478")
            };
            float sc = attacker.IsBoss ? 1.32f : (attacker.Role == EnemyRole.Tank ? 0.96f : 0.78f);
            Vector3 pos = new Vector3(BattleSim.HeroX + 0.42f, GroundY + (attacker.IsBoss ? 1.15f : 0.90f), 0f);
            var sr = CreateFxObj("EnemySlash", pos, 185f, ArtLib.SlashArc, 149, col, FxMatKind.AnimeCore);
            _fxList.Add(new TransientFx
            {
                Go = sr.gameObject,
                Sr = sr,
                Life = 0.18f,
                Vel = new Vector3(-1.4f, -0.25f, 0f),
                StartScale = new Vector3(sc * 0.75f, sc * 0.75f, 1f),
                EndScale = new Vector3(sc * 1.15f, sc * 1.05f, 1f),
                ScalePower = 4f,
                RotSpeed = 95f,
                FadeStartU = 0.45f,
                BaseCol = col
            });
        }

        /// <summary>点击底部中央【魂晶】大球召唤装备时的战场紫青星爆与品阶光柱！</summary>
        public void TriggerSoulCrystalBurst(EquipItem crafted)
        {
            if (crafted == null) return;
            Color rc = ArtLib.Hex(SimBalance.RarityHex[Mathf.Clamp((int)crafted.Rarity, 0, SimBalance.RarityHex.Length - 1)]);
            float dropX = BattleSim.HeroX + 1.05f;
            SpawnLootBeam(crafted, dropX);
            SpawnShockwave(new Vector3(dropX, GroundY + 0.18f, 0f), ArtLib.Hex("7C64FF"), 2.1f);
            SpawnHitSparks(new Vector3(dropX, GroundY + 0.95f, 0f), rc, 8);
        }

        enum FxMatKind { Normal, AnimeCore, Additive, AdditiveSoft }

        SpriteRenderer CreateFxObj(string name, Vector3 localPos, float rotZ, Sprite sp, int order, Color col, FxMatKind matKind)
        {
            SpriteRenderer sr;
            if (_fxPool.Count != 0) sr = _fxPool.Pop();
            else
            {
                sr = new GameObject(name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(transform,false);
                if (_spriteMaterial == null) _spriteMaterial = sr.sharedMaterial;
            }
            var go = sr.gameObject;
            go.name=name;
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            go.transform.localScale=Vector3.one;
            go.SetActive(true);
            sr.enabled=true;
            sr.sharedMaterial=_spriteMaterial;
            sr.sprite = sp;
            sr.sortingOrder = order;
            if (matKind == FxMatKind.AnimeCore) sr.sharedMaterial = ArtLib.VfxAnimeCoreMat;
            else if (matKind == FxMatKind.Additive) sr.sharedMaterial = ArtLib.VfxAdditiveMat;
            else if (matKind == FxMatKind.AdditiveSoft) sr.sharedMaterial = ArtLib.VfxAdditiveSoftMat;
            sr.color = col;
            return sr;
        }

        void SpawnSlashArc(float rotZ, bool flipY, float scale, bool heavyFinisher)
        {
            // 商业级克制普攻斩击：贴合大剑挥砍半径，播放真实 4 帧手绘形变 Flipbook（HSV 精准元素换色，保留全部墨线与白刃！）
            int tier = Hero != null ? Hero.WeaponTier : 0;
            var frames = ArtLib.SlashFrames;
            float sy = flipY ? -scale : scale;
            Vector3 origin = new Vector3(BattleSim.HeroX + 1.08f, GroundY + 1.00f, 0f);

            var srMain = CreateFxObj("SlashFlipbook", origin, rotZ, frames[0], 142, Color.white, FxMatKind.Normal);
            if (tier>=3) srMain.sharedMaterial=ArtLib.BladeMaterial(tier);
            _fxList.Add(new TransientFx
            {
                Go = srMain.gameObject,
                Sr = srMain,
                Frames = frames,
                Life = heavyFinisher ? 0.20f : 0.16f,
                Vel = new Vector3(1.15f, 0f, 0f),
                Drag = 4.5f,
                StartScale = new Vector3(scale * 0.94f, sy * 0.94f, 1f),
                EndScale = new Vector3(scale * 1.12f, sy * 1.08f, 1f),
                RotSpeed = flipY ? 55f : -65f,
                FadeStartU = 0.72f,
                BaseCol = Color.white
            });

            // 仅 3 连重劈加 3 粒细碎火星点睛，绝不喧宾夺主遮挡怪物与主角！
            if (heavyFinisher)
                SpawnEnergySplash(origin + Vector3.right * 0.35f, Hero.GetSlashColor(), 3, 0.75f);
        }

        void SpawnHandHitBurst(Vector3 pos, float scale, bool isCrit, float delay = 0f)
        {
            // 商业手绘 4 帧漫画打击火花（白热十字闪 -> 粗黑描边金橙爆炸星 -> 散开暗烟球 -> 细烟消散！）
            var frames = ArtLib.HitFrames;
            Color col = isCrit ? Color.white : new Color(1f, 0.96f, 0.88f, 0.92f);
            var sr = CreateFxObj("HitFlipbook", pos, UnityEngine.Random.Range(-18f, 18f), frames[0], isCrit ? 156 : 150, col, FxMatKind.Normal);
            if (delay > 0f) sr.enabled = false;
            _fxList.Add(new TransientFx
            {
                Go = sr.gameObject,
                Sr = sr,
                Frames = frames,
                Delay = delay,
                Life = isCrit ? 0.26f : 0.18f,
                Vel = Vector3.zero,
                StartScale = Vector3.one * (scale * 0.82f),
                EndScale = Vector3.one * (scale * 1.08f),
                FadeStartU = 0.75f,
                BaseCol = col
            });
        }

        void SpawnHeavySlashWave()
        {
            // 狂怒顺劈三层纵深：
            // 1) 底层贴地写实暗灰刮地尘轨（3 处错峰扬起，稳稳钉住地面！）
            // 2) 中层手绘 4 帧裂空破甲剑气波 Flipbook（墨蓝/赤焰暗影背缘 + 裂空电弧 -> 撕裂烟消！）
            // 3) 顶层沿途 2 处克制漫画打击火花点睛
            int tier = Hero != null ? Hero.WeaponTier : 0;
            var frames = ArtLib.WaveFrames;
            Vector3 start = new Vector3(BattleSim.HeroX + 1.08f, GroundY + 1.02f, 0f);

            var srWave = CreateFxObj("HeavyWaveFlipbook", start, -3f, frames[0], 146, Color.white, FxMatKind.Normal);
            if (tier>=3) srWave.sharedMaterial=ArtLib.BladeMaterial(tier);
            _fxList.Add(new TransientFx
            {
                Go = srWave.gameObject,
                Sr = srWave,
                Frames = frames,
                FrameEnds = WaveBeats,
                Life = 0.36f,
                Vel = new Vector3(8.2f, 0.05f, 0f),
                Drag = 2.4f,
                StartScale = new Vector3(1.18f, 1.32f, 1f),
                EndScale = new Vector3(1.48f, 1.56f, 1f),
                FadeStartU = 0.78f,
                BaseCol = Color.white
            });

            // 沿途贴地灰尘轨 + 2 处精炼打击火星（层次分明不糊屏！）
            for (int i = 0; i < 3; i++)
            {
                float px = BattleSim.HeroX + 1.25f + i * 0.90f;
                SpawnDustPuff(new Vector3(px, GroundY + 0.03f, 0f), 2, 0.95f - i * 0.12f, i*0.10f);
            }
            SpawnEnergySplash(start + Vector3.right * 0.4f, Hero.GetSlashColor(), 5, 1.05f);
        }

        void SpawnWhirlwindStartBurst()
        {
            var pal = WhirlSilhouette.GetPalette(Hero != null ? Hero.WeaponTier : 0);
            Vector3 basePos = new Vector3(BattleSim.HeroX + 0.22f, GroundY + 0.08f, 0f);
            // 贴地高速爆开的冷电冲击环 + 内圈炽金流火环（冷暖双环爆气！）
            var sr = CreateFxObj("WhirlStartRing", basePos, 0f, ArtLib.WhirlRing, 92, pal.Main, FxMatKind.AnimeCore);
            _fxList.Add(new TransientFx
            {
                Go = sr.gameObject,
                Sr = sr,
                Life = 0.24f,
                StartScale = new Vector3(0.42f, 0.14f, 1f),
                EndScale = new Vector3(2.35f, 0.58f, 1f),
                ScalePower = 4f,
                RotSpeed = -320f,
                FadeStartU = 0.25f,
                BaseCol = Color.Lerp(pal.Main, Color.white, 0.18f)
            });
            var srAccent = CreateFxObj("WhirlStartAccent", basePos, 48f, ArtLib.WhirlRing, 93, pal.Accent, FxMatKind.AnimeCore);
            _fxList.Add(new TransientFx
            {
                Go = srAccent.gameObject,
                Sr = srAccent,
                Life = 0.20f,
                StartScale = new Vector3(0.28f, 0.10f, 1f),
                EndScale = new Vector3(1.80f, 0.44f, 1f),
                ScalePower = 4f,
                RotSpeed = 420f,
                FadeStartU = 0.22f,
                BaseCol = pal.Accent
            });
            SpawnHitSparks(new Vector3(BattleSim.HeroX + 0.28f, GroundY + 0.95f, 0f), pal.Accent, 5);
            SpawnHitSparks(new Vector3(BattleSim.HeroX + 0.28f, GroundY + 0.95f, 0f), pal.Main, 4);
        }

        void SpawnWhirlwindHitStar(Vector3 pos, Color col, bool crit)
        {
            var pal = WhirlSilhouette.GetPalette(Hero != null ? Hero.WeaponTier : 0);
            float ang = UnityEngine.Random.Range(-32f, 32f);
            float sz = crit ? 1.32f : 0.98f;

            // 层 1：外层冷锋主色超高锐度十字斩裂星
            var srX = CreateFxObj("WhirlCrossStar", pos, ang, ArtLib.CrossSlashX, 158, pal.Main, FxMatKind.AnimeCore);
            _fxList.Add(new TransientFx
            {
                Go = srX.gameObject,
                Sr = srX,
                Life = crit ? 0.20f : 0.15f,
                StartScale = Vector3.one * (sz * 0.45f),
                EndScale = Vector3.one * (sz * 1.18f),
                ScalePower = 5f,
                RotSpeed = UnityEngine.Random.Range(-90f, 90f),
                FadeStartU = 0.35f,
                BaseCol = pal.Main
            });

            // 层 2：内层高爆 Additive 鎏金暖焰星核（冷青锋芒外框 + 烫金白热过曝星心，零发灰发浊！）
            var srB = CreateFxObj("WhirlStarCore", pos, ang + 45f, ArtLib.ImpactBurst, 159, Color.Lerp(pal.Accent, Color.white, 0.48f), FxMatKind.Additive);
            _fxList.Add(new TransientFx
            {
                Go = srB.gameObject,
                Sr = srB,
                Life = 0.13f,
                StartScale = Vector3.one * (sz * 0.36f),
                EndScale = Vector3.one * (sz * 0.94f),
                ScalePower = 4f,
                FadeStartU = 0.28f,
                BaseCol = Color.Lerp(pal.Accent, Color.white, 0.52f)
            });

            SpawnHitSparks(pos, pal.Accent, crit ? 5 : 3);
            SpawnHitSparks(pos, pal.Main, crit ? 3 : 2);
        }

        void SpawnWhirlwindTickFx()
        {
            // 旋风斩每跳绞杀：轻巧精准的贴地飞尘，敌身斩星火花统一由 DamageDealt 生成！
            SpawnDustPuff(new Vector3(BattleSim.HeroX + UnityEngine.Random.Range(0.2f, 1.4f), GroundY + 0.03f, 0f), 2, 0.85f);
        }

        static void ApplyFxPins(GameObject go, SpriteRenderer sr, bool pinLeft, float pinLeftX, bool pinBottom, float pinBottomY)
        {
            if (sr == null || sr.sprite == null) return;
            var p = go.transform.localPosition;
            var s = go.transform.localScale;
            var b = sr.sprite.bounds;
            if (pinLeft) p.x = pinLeftX - b.min.x * s.x;
            if (pinBottom) p.y = pinBottomY - b.min.y * s.y;
            go.transform.localPosition = p;
        }

        void SpawnEarthCleaveEruption()
        {
            // 业界顶级「崩山裂地重斩」一体化大招演出（《Hades》×《DNF》黄金标准）：
            // 1) 彻底废除假圆形黑坑与孤立小贴片！
            // 2) 横向锯齿熔岩地裂长缝 fx_cleave_fissure：从重剑砸地剑尖处沿绿草皮表面瞬间向右撕裂，绝不盖压泥土根须！
            // 3) 一体化超宽幅 4 帧「崩山裂地重斩」主大招 fx_earth_cleave_0..3：
            //    - Frame 0（0.00~0.12s）：巨型弧形重剑下劈刀光 + 砸地星爆 + 沿草皮向右贯射地震光刃
            //    - Frame 1（0.12~0.32s）：整排前倾冲锋势暗黑玄武岩巨刺 + 白金冲天剑气狂澜（零黑烟！）
            //    - Frame 2（0.32~0.46s）：整排玄武岩刺向前剧烈崩碎狂飞
            //    - Frame 3（0.46~0.58s）：炽亮金橙余烬火星干脆消散
            // 4) 运行时 PinBottomY + PinLeftX 数学级硬锁底边在绿草皮表面，无论编辑器缓存/pivot如何，100% 永不掉进地下！
            float cleaveStartX = BattleSim.HeroX + 0.72f;
            float grassSurfaceY = GroundY + 0.04f;
            Vector3 impactOrigin = new Vector3(cleaveStartX + 0.25f, grassSurfaceY, 0f);

            // (1) 横向锯齿熔岩地裂长缝（紧贴绿草皮表面，从剑尖落点瞬间向右高速撕开！）
            var srFissure = CreateFxObj("EarthCleaveFissure", new Vector3(cleaveStartX, grassSurfaceY, 0f),
                0f, ArtLib.CleaveFissure, 88, Color.white, FxMatKind.Normal);
            srFissure.transform.localScale = new Vector3(0.28f, 1.05f, 1f);
            ApplyFxPins(srFissure.gameObject, srFissure, true, cleaveStartX + 0.08f, false, 0f);
            _fxList.Add(new TransientFx
            {
                Go = srFissure.gameObject,
                Sr = srFissure,
                Life = 1.48f,
                StartScale = new Vector3(0.28f, 1.02f, 1f),
                EndScale = new Vector3(1.58f, 1.10f, 1f),
                ScalePower = 10f, // 前 0.14s 闪电般向右撕裂展开，之后稳稳钉死在草皮上缓缓熄灭！
                PinLeft = true,
                PinLeftX = cleaveStartX + 0.08f,
                FadeStartU = 0.68f,
                BaseCol = Color.white
            });

            // (2) 一体化超宽幅 4 帧手绘「崩山裂地重斩」主大招（非均匀打击感节拍 + 绝对贴草皮底边锁！）
            var cleaveFrames = ArtLib.EarthCleaveFrames;
            Color cleaveTint = Hero != null && Hero.WeaponTier >= 5
                ? ArtLib.SoftHandTint(ArtLib.Hex("F2BAFF"), 0.14f)
                : Color.white;
            var srCleave = CreateFxObj("EarthCleaveMain", new Vector3(cleaveStartX, grassSurfaceY, 0f),
                0f, cleaveFrames[0], 148, cleaveTint, FxMatKind.Normal);
            srCleave.transform.localScale = new Vector3(1.60f, 1.56f, 1f);
            ApplyFxPins(srCleave.gameObject, srCleave, true, cleaveStartX, true, grassSurfaceY - 0.02f);
            _fxList.Add(new TransientFx
            {
                Go = srCleave.gameObject,
                Sr = srCleave,
                Frames = cleaveFrames,
                FrameEnds = EruptionBeats,
                Life = 0.56f,
                StartScale = new Vector3(1.58f, 1.52f, 1f),
                EndScale = new Vector3(1.74f, 1.66f, 1f),
                ScalePower = 4f,
                PinLeft = true,
                PinLeftX = cleaveStartX,
                PinBottom = true,
                PinBottomY = grassSurfaceY - 0.02f,
                FadeStartU = 0.82f,
                BaseCol = cleaveTint
            });

            // (3) 真实物理地震反馈：震飞前方战区所有存活怪物腾空弹起再重重摔回草皮！
            foreach (var kv in _enemies)
            {
                var enemy = kv.Value;
                if (enemy == null) continue;
                float dx = enemy.transform.localPosition.x - BattleSim.HeroX;
                if (dx > -0.4f && dx < 5.8f)
                    enemy.TriggerKnockUp(enemy.IsBoss ? 0.26f : 0.58f);
            }

            // (4) 8 块重力抛物线高速飞溅碎石（从绿草皮之上起飞，向右上前方顺斩势狂飙！）+ 炽亮金橙火星 + 1 帧白金爆闪！
            for (int i = 0; i < 8; i++)
            {
                float rockX=UnityEngine.Random.Range(0.15f, 3.4f);
                var srRock = CreateFxObj("RockDebris", impactOrigin + new Vector3(rockX, 0.14f, 0f),
                    UnityEngine.Random.Range(0f, 360f), ArtLib.RockDebris, 152, Color.white, FxMatKind.Normal);
                float rs = UnityEngine.Random.Range(0.42f, 0.78f);
                _fxList.Add(new TransientFx
                {
                    Go = srRock.gameObject,
                    Sr = srRock,
                    Delay = rockX/19f,
                    Life = UnityEngine.Random.Range(0.38f, 0.58f),
                    Vel = new Vector3(UnityEngine.Random.Range(1.2f, 6.2f), UnityEngine.Random.Range(5.2f, 9.2f), 0f),
                    Gravity = 22.0f,
                    StartScale = Vector3.one * rs,
                    EndScale = Vector3.one * (rs * 0.40f),
                    RotSpeed = UnityEngine.Random.Range(-640f, 640f),
                    FadeStartU = 0.68f,
                    BaseCol = Color.white
                });
                srRock.enabled=false;
            }
            SpawnHitSparks(impactOrigin + new Vector3(0.40f, 0.45f, 0f), ArtLib.Hex("FFC84A"), 10);
            SpawnDustPuff(impactOrigin + new Vector3(0.20f, 0.04f, 0f), 4, 1.05f);
            TriggerScreenFlash(ArtLib.Hex("FFE6B0"), 0.24f, 0.06f);
        }

        void SpawnEnergySplash(Vector3 pos, Color col, int count, float speedMult)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = UnityEngine.Random.Range(-0.85f, 1.25f); // 主向右前方斜上飞散，极富切割方向感！
                if (UnityEngine.Random.value < 0.25f) ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float spd = UnityEngine.Random.Range(4.2f, 9.8f) * speedMult;
                Vector3 vel = new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd, 0f);
                var sr = CreateFxObj("EnergyShard", pos + new Vector3(UnityEngine.Random.Range(-0.22f, 0.22f), UnityEngine.Random.Range(-0.22f, 0.22f), 0f),
                    ang * Mathf.Rad2Deg, ArtLib.EnergyShard, 150, col, FxMatKind.AnimeCore);
                float len = UnityEngine.Random.Range(0.55f, 1.15f);
                float wid = UnityEngine.Random.Range(0.32f, 0.62f);
                _fxList.Add(new TransientFx
                {
                    Go = sr.gameObject,
                    Sr = sr,
                    Life = UnityEngine.Random.Range(0.16f, 0.28f),
                    Vel = vel,
                    Drag = 4.2f,
                    StartScale = new Vector3(len, wid, 1f),
                    EndScale = new Vector3(len * 0.25f, wid * 0.12f, 1f),
                    FadeStartU = 0.35f,
                    BaseCol = col
                });
            }
        }

        void SpawnDustPuff(Vector3 pos, int count, float sizeMult, float delay=0f)
        {
            for (int i = 0; i < count; i++)
            {
                var sr = CreateFxObj("Dust", pos + new Vector3(UnityEngine.Random.Range(-0.18f, 0.18f), 0.04f, 0f),
                    0f, ArtLib.CircleSoft, 98, new Color(0.76f, 0.72f, 0.60f, 0.55f), FxMatKind.Normal);
                float s = UnityEngine.Random.Range(0.22f, 0.36f) * sizeMult;
                sr.enabled=delay<=0f;
                _fxList.Add(new TransientFx
                {
                    Go = sr.gameObject,
                    Sr = sr,
                    Delay=delay,
                    Life = UnityEngine.Random.Range(0.24f, 0.36f),
                    Vel = new Vector3(UnityEngine.Random.Range(-1.4f, -0.35f), UnityEngine.Random.Range(0.35f, 0.95f), 0f),
                    StartScale = Vector3.one * s,
                    EndScale = Vector3.one * (s * 2.1f),
                    BaseCol = new Color(0.76f, 0.72f, 0.60f, 0.55f)
                });
            }
        }

        void SpawnShockwave(Vector3 pos, Color col, float maxScale)
        {
            var sr = CreateFxObj("ShockWave", pos, 0f, ArtLib.ShockWave, 138, col, FxMatKind.AnimeCore);
            _fxList.Add(new TransientFx
            {
                Go = sr.gameObject,
                Sr = sr,
                Life = 0.30f,
                StartScale = new Vector3(0.45f, 0.16f, 1f),
                EndScale = new Vector3(maxScale, maxScale * 0.34f, 1f),
                FadeStartU = 0.30f,
                BaseCol = col
            });
        }

        void SpawnHitSparks(Vector3 pos, Color col, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float spd = UnityEngine.Random.Range(3.2f, 7.6f);
                var sr = CreateFxObj("Spark", pos, ang * Mathf.Rad2Deg, ArtLib.EnergyShard, 154, col, FxMatKind.AnimeCore);
                float sz = UnityEngine.Random.Range(0.45f, 0.88f);
                _fxList.Add(new TransientFx
                {
                    Go = sr.gameObject,
                    Sr = sr,
                    Life = UnityEngine.Random.Range(0.16f, 0.26f),
                    Vel = new Vector3(Mathf.Cos(ang) * spd, Mathf.Sin(ang) * spd, 0f),
                    Drag = 4.5f,
                    StartScale = new Vector3(sz, sz * 0.55f, 1f),
                    EndScale = Vector3.one * 0.05f,
                    FadeStartU = 0.35f,
                    BaseCol = col
                });
            }
        }

        void SpawnLootBeam(EquipItem item, float dropX, bool soulCatalyzed = false)
        {
            if (_stageVisualHidden) return;
            Color col = ArtLib.Hex(SimBalance.RarityHex[(int)item.Rarity]);
            var go = new GameObject("LootBeam");
            go.transform.SetParent(transform, false);
            var basePos = new Vector3(Mathf.Clamp(dropX, -1.6f, 2.6f), GroundY + 0.05f, 0f);
            go.transform.localPosition = basePos;

            var beamGo = new GameObject("Beam");
            beamGo.transform.SetParent(go.transform, false);
            var bSr = beamGo.AddComponent<SpriteRenderer>();
            bSr.sprite = ArtLib.LootBeam;
            bSr.color = col;
            bSr.sortingOrder = 115;
            bool isTopTier = item.Rarity >= Rarity.Mythic;
            float beamH = (0.75f + (int)item.Rarity * 0.30f) * (soulCatalyzed ? 1.24f : 1f) * (isTopTier ? 1.52f : 1f);
            float beamW = (0.55f + (int)item.Rarity * 0.12f) * (soulCatalyzed ? 1.22f : 1f) * (isTopTier ? 1.36f : 1f);
            beamGo.transform.localScale = new Vector3(beamW, beamH, 1f);

            var iconGo = new GameObject("Icon");
            iconGo.transform.SetParent(go.transform, false);
            iconGo.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            var iSr = iconGo.AddComponent<SpriteRenderer>();
            iSr.sprite = ArtLib.Load(item.ArtKey) ?? ArtLib.SparkStar;
            iSr.sortingOrder = 118;
            iconGo.transform.localScale = Vector3.one * (item.Slot == EquipSlot.Weapon ? 0.36f : 0.58f);

            _lootBeams.Add(new LootBeamFx
            {
                Go = go,
                BeamSr = bSr,
                IconSr = iSr,
                Age = 0f,
                Life = isTopTier ? 1.45f : 0.85f,
                BasePos = basePos,
                Col = col
            });
        }

        const float FloatLaneMinY = -58f;
        const float FloatLaneMaxY = 286f;

        public void SpawnFloatingText(string text, Vector3 worldPos, Color col, float scale, bool isCrit)
        {
            if (_stageVisualHidden || _floatCanvas == null || _cam == null) return;
            bool isPureNum = !string.IsNullOrEmpty(text);
            if (isPureNum)
            {
                for (int ci = 0; ci < text.Length; ci++)
                {
                    char ch = text[ci];
                    if (!(char.IsDigit(ch) || ch == '+' || ch == '-' || ch == '!' || ch == ',' || ch == '.' || ch == ' ' || ch == '×' || ch == 'x' || ch == '%'))
                    {
                        isPureNum = false;
                        break;
                    }
                }
            }
            // 同屏大号招式/状态喊话互斥替换：杜绝连续放技时“★墨火斩天!”与“墨火旋风!”互相压盖，保证战局可读性！
            if (!isPureNum && isCrit)
            {
                for (int fi = _floatTexts.Count - 1; fi >= 0; fi--)
                {
                    var oldFx = _floatTexts[fi];
                    if (oldFx.Rt == null || oldFx.Txt == null) continue;
                    if (oldFx.Txt.fontSize >= 44 && oldFx.Txt.font != ArtLib.FontNumber)
                    {
                        Destroy(oldFx.Rt.gameObject);
                        _floatTexts.RemoveAt(fi);
                    }
                }
            }
            Vector3 sp = _cam.WorldToScreenPoint(worldPos);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_floatCanvas, sp, null, out Vector2 lp);
            float baseFont = isCrit ? 48f : 34f;
            float peakScale = isCrit ? scale * 1.38f : scale;
            Vector2 myHalf = EstimateFloatHalfSize(text, baseFont, peakScale);
            // 防止左侧主角头上较长中文飘字贴边被裁切 + 右侧严格避让悬空「墨火剑意/奇遇」章（x=380..522）+ 精准包围盒防重叠错位！
            float maxY = FloatLaneMaxY - myHalf.y;
            float minY = FloatLaneMinY + myHalf.y * 0.55f;
            float minX = -Mathf.Max(0f, 476f - myHalf.x);
            float maxX = Mathf.Min(Mathf.Max(0f, 476f - myHalf.x), 356f - myHalf.x);
            if (maxX < minX) maxX = minX;
            lp.x = Mathf.Clamp(lp.x, minX, maxX);
            lp.y = Mathf.Clamp(lp.y, minY, maxY);
            for (int iter = 0; iter < 8; iter++)
            {
                bool hit = false;
                for (int k = 0; k < _floatTexts.Count; k++)
                {
                    var fx = _floatTexts[k];
                    if (fx.Rt == null || fx.Txt == null) continue;
                    Vector2 other = fx.Rt.anchoredPosition;
                    Vector2 otherHalf = EstimateFloatHalfSize(fx.Txt.text, fx.Txt.fontSize, Mathf.Max(fx.BaseScale, fx.Rt.localScale.x));
                    float minDx = myHalf.x + otherHalf.x + 18f;
                    float minDy = myHalf.y + otherHalf.y + 14f;
                    if (Mathf.Abs(lp.x - other.x) < minDx && Mathf.Abs(lp.y - other.y) < minDy)
                    {
                        float tryUp = other.y + minDy + 6f;
                        if (tryUp <= maxY)
                            lp.y = tryUp;
                        else
                            lp.y = Mathf.Max(minY, other.y - minDy - 6f);
                        lp.x = Mathf.Clamp(lp.x + ((iter % 2 == 0) ? -48f : 48f), minX, maxX);
                        hit = true;
                        break;
                    }
                }
                if (!hit) break;
            }
            lp.x = Mathf.Clamp(lp.x, minX, maxX);
            lp.y = Mathf.Clamp(lp.y, minY, maxY);

            var go = new GameObject("DmgText");
            go.transform.SetParent(_floatCanvas, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = lp;
            rt.sizeDelta = new Vector2(420f, 96f);

            var t = go.AddComponent<Text>();
            t.font = isPureNum ? ArtLib.FontNumber : (isCrit ? ArtLib.FontHeavy : ArtLib.FontBold);
            t.fontSize = isCrit ? 48 : 34;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.color = col;
            t.text = text;
            t.raycastTarget = false;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.96f);
            outline.effectDistance = isCrit ? new Vector2(3.2f, -3.2f) : new Vector2(2.2f, -2.2f);
            var outlineV = go.AddComponent<Outline>();
            outlineV.effectColor = new Color(0.08f, 0.04f, 0.02f, 0.96f);
            outlineV.effectDistance = isCrit ? new Vector2(0f, 3.2f) : new Vector2(0f, 2.2f);

            _floatTexts.Add(new FloatTextFx
            {
                Rt = rt,
                Txt = t,
                Out = outline,
                Age = 0f,
                Life = isCrit ? 0.92f : 0.72f,
                Vel = new Vector2(UnityEngine.Random.Range(-36f, 36f), isCrit ? 150f : 112f),
                BaseScale = scale,
                IsCrit = isCrit
            });
        }

        public void TriggerHitStop(float dur) => _hitStopTimer = Mathf.Max(_hitStopTimer, dur);
        public void AddShake(float trauma) => _shakeTrauma = Mathf.Min(1f, _shakeTrauma + trauma);
        public void AddSlamPunch(float downOffset) => _slamPunchY = Mathf.Min(_slamPunchY, -Mathf.Abs(downOffset));

        void TickCameraShake(float dt)
        {
            if (_cam == null) return;
            Vector3 offset = Vector3.zero;
            if (_shakeTrauma > 0.001f)
            {
                float amp = _shakeTrauma * _shakeTrauma * 0.28f;
                offset += new Vector3(
                    UnityEngine.Random.Range(-amp, amp), UnityEngine.Random.Range(-amp, amp), 0f);
                _shakeTrauma = Mathf.Max(0f, _shakeTrauma - dt * 2.8f);
            }
            if (Mathf.Abs(_slamPunchY) > 0.001f)
            {
                offset.y += _slamPunchY;
                _slamPunchY = Mathf.Lerp(_slamPunchY, 0f, Mathf.Clamp01(dt * 18f));
            }
            _cam.transform.localPosition = _camBasePos + offset;
        }

        void TickTransientFx(float dt)
        {
            for (int i = _fxList.Count - 1; i >= 0; i--)
            {
                var fx = _fxList[i];
                float step=dt;
                if (fx.Delay > 0f)
                {
                    fx.Delay -= dt;
                    if (fx.Delay > 0f) { _fxList[i]=fx; continue; }
                    fx.Sr.enabled=true;
                    step=-fx.Delay;
                }
                fx.Age += step;
                if (fx.Age >= fx.Life)
                {
                    if (_fxPool.Count<96) { fx.Go.SetActive(false); _fxPool.Push(fx.Sr); }
                    else Destroy(fx.Go);
                    _fxList.RemoveAt(i);
                    continue;
                }
                float u = fx.Age / fx.Life;
                if (fx.Frames != null && fx.Frames.Length > 0)
                {
                    int idx = 0;
                    if (fx.FrameEnds != null && fx.FrameEnds.Length == fx.Frames.Length)
                    {
                        idx = fx.Frames.Length - 1;
                        for (int k = 0; k < fx.FrameEnds.Length; k++)
                        {
                            if (u <= fx.FrameEnds[k]) { idx = k; break; }
                        }
                    }
                    else
                    {
                        idx = Mathf.Clamp(Mathf.FloorToInt(u * fx.Frames.Length), 0, fx.Frames.Length - 1);
                    }
                    if (fx.Sr.sprite != fx.Frames[idx]) fx.Sr.sprite = fx.Frames[idx];
                }
                if (fx.Gravity > 0f) fx.Vel.y -= fx.Gravity * step;
                if (fx.Drag > 0f) fx.Vel *= Mathf.Exp(-fx.Drag * step);
                fx.Go.transform.position += fx.Vel * step;
                float pow = fx.ScalePower > 0.1f ? fx.ScalePower : 3f;
                float ease = 1f - Mathf.Pow(1f - u, pow);
                fx.Go.transform.localScale = Vector3.Lerp(fx.StartScale, fx.EndScale, ease);
                if (fx.PinLeft || fx.PinBottom)
                    ApplyFxPins(fx.Go, fx.Sr, fx.PinLeft, fx.PinLeftX, fx.PinBottom, fx.PinBottomY);
                if (Mathf.Abs(fx.RotSpeed) > 0.1f)
                    fx.Go.transform.Rotate(0f, 0f, fx.RotSpeed * step);
                var c = fx.BaseCol;
                float fadeU = fx.FadeStartU > 0.01f
                    ? Mathf.Clamp01((u - fx.FadeStartU) / Mathf.Max(0.05f, 1f - fx.FadeStartU))
                    : u;
                c.a = (1f - fadeU) * fx.BaseCol.a;
                fx.Sr.color = c;
                _fxList[i] = fx;
            }
        }

        void TickLootBeams(float dt)
        {
            for (int i = _lootBeams.Count - 1; i >= 0; i--)
            {
                var lb = _lootBeams[i];
                lb.Age += dt;
                if (lb.Age >= lb.Life)
                {
                    Destroy(lb.Go);
                    _lootBeams.RemoveAt(i);
                    continue;
                }
                float u = lb.Age / lb.Life;
                float bounce = u < 0.28f ? Mathf.Sin((u / 0.28f) * Mathf.PI) * 0.65f : 0f;
                lb.IconSr.transform.localPosition = new Vector3(0f, 0.42f + bounce, 0f);
                float alpha = u > 0.72f ? (1f - (u - 0.72f) / 0.28f) : 1f;
                var bc = lb.Col;
                bc.a = alpha * 0.88f;
                lb.BeamSr.color = bc;
                lb.IconSr.color = new Color(1f, 1f, 1f, alpha);
                _lootBeams[i] = lb;
            }
        }

        void TickFloatTexts(float dt)
        {
            for (int i = _floatTexts.Count - 1; i >= 0; i--)
            {
                var ft = _floatTexts[i];
                ft.Age += dt;
                if (ft.Age >= ft.Life)
                {
                    Destroy(ft.Rt.gameObject);
                    _floatTexts.RemoveAt(i);
                    continue;
                }
                float u = ft.Age / ft.Life;
                Vector2 nextPos = ft.Rt.anchoredPosition + ft.Vel * dt;
                Vector2 halfSz = EstimateFloatHalfSize(ft.Txt.text, ft.Txt.fontSize, ft.Rt.localScale.x);
                float minXTick = -Mathf.Max(0f, 476f - halfSz.x);
                float maxXTick = Mathf.Min(Mathf.Max(0f, 476f - halfSz.x), 356f - halfSz.x);
                if (maxXTick < minXTick) maxXTick = minXTick;
                nextPos.x = Mathf.Clamp(nextPos.x, minXTick, maxXTick);
                nextPos.y = Mathf.Clamp(nextPos.y, FloatLaneMinY + halfSz.y * 0.55f, FloatLaneMaxY - halfSz.y);
                ft.Rt.anchoredPosition = nextPos;
                ft.Vel.y *= Mathf.Pow(0.25f, dt);

                float sc = ft.BaseScale;
                if (ft.IsCrit && u < 0.22f)
                    sc *= Mathf.Lerp(1.65f, 1.02f, u / 0.22f);
                ft.Rt.localScale = Vector3.one * sc;

                float a = u > 0.62f ? Mathf.Clamp01(1f - (u - 0.62f) / 0.38f) : 1f;
                var c = ft.Txt.color;
                c.a = a;
                ft.Txt.color = c;
                _floatTexts[i] = ft;
            }

            // 连续帧防追尾分离：防止高速暴击/技能大字中途追上上方慢速跳字发生重叠（含顶边全量下推防挤压）
            for (int pass = 0; pass < 5; pass++)
            {
                bool moved = false;
                for (int i = 0; i < _floatTexts.Count; i++)
                {
                    var a = _floatTexts[i];
                    if (a.Rt == null || a.Txt == null) continue;
                    Vector2 posA = a.Rt.anchoredPosition;
                    Vector2 halfA = EstimateFloatHalfSize(a.Txt.text, a.Txt.fontSize, a.Rt.localScale.x);
                    for (int j = i + 1; j < _floatTexts.Count; j++)
                    {
                        var b = _floatTexts[j];
                        if (b.Rt == null || b.Txt == null) continue;
                        Vector2 posB = b.Rt.anchoredPosition;
                        Vector2 halfB = EstimateFloatHalfSize(b.Txt.text, b.Txt.fontSize, b.Rt.localScale.x);
                        float minDx = halfA.x + halfB.x + 18f;
                        float minDy = halfA.y + halfB.y + 18f;
                        float curDy = Mathf.Abs(posA.y - posB.y);
                        if (Mathf.Abs(posA.x - posB.x) < minDx && curDy < minDy)
                        {
                            float need = (minDy - curDy) + 4f;
                            float halfNeed = need * 0.52f;
                            float maxYA = FloatLaneMaxY - halfA.y;
                            float maxYB = FloatLaneMaxY - halfB.y;
                            if (posA.y >= posB.y)
                            {
                                float headroom = Mathf.Max(0f, maxYA - posA.y);
                                float up = Mathf.Min(halfNeed, headroom);
                                posA.y += up;
                                posB.y -= (need - up);
                            }
                            else
                            {
                                float headroom = Mathf.Max(0f, maxYB - posB.y);
                                float up = Mathf.Min(halfNeed, headroom);
                                posB.y += up;
                                posA.y -= (need - up);
                            }
                            float minYA = FloatLaneMinY + halfA.y * 0.55f;
                            float minYB = FloatLaneMinY + halfB.y * 0.55f;
                            posA.y = Mathf.Clamp(posA.y, minYA, maxYA);
                            posB.y = Mathf.Clamp(posB.y, minYB, maxYB);
                            // 若碰顶/碰底边界后仍纵向压盖，则沿横向双向错开（右缘严格避让悬空墨火剑意章 x=380），从数学上杜绝双字重叠！
                            if (Mathf.Abs(posA.y - posB.y) < minDy - 2f)
                            {
                                float pushX = (minDx - Mathf.Abs(posA.x - posB.x)) * 0.54f + 8f;
                                float dirX = posA.x >= posB.x ? 1f : -1f;
                                float minXA = -Mathf.Max(0f, 476f - halfA.x);
                                float maxXA = Mathf.Max(minXA, 356f - halfA.x);
                                float minXB = -Mathf.Max(0f, 476f - halfB.x);
                                float maxXB = Mathf.Max(minXB, 356f - halfB.x);
                                posA.x = Mathf.Clamp(posA.x + dirX * pushX, minXA, maxXA);
                                posB.x = Mathf.Clamp(posB.x - dirX * pushX, minXB, maxXB);
                            }
                            a.Rt.anchoredPosition = posA;
                            b.Rt.anchoredPosition = posB;
                            moved = true;
                        }
                    }
                }
                if (!moved) break;
            }
        }

        static Vector2 EstimateFloatHalfSize(string text, float fontSize, float scale)
        {
            float units = 0f;
            if (!string.IsNullOrEmpty(text))
            {
                for (int i = 0; i < text.Length; i++)
                    units += text[i] > 127 ? 1.08f : 0.65f;
            }
            float w = Mathf.Max(74f, units * fontSize * scale);
            float h = Mathf.Max(42f, fontSize * 1.48f * scale);
            return new Vector2(w * 0.5f, h * 0.5f);
        }

        void OnDestroy()
        {
            if (_heroShieldBackMat != null) Destroy(_heroShieldBackMat);
            if (_heroShieldFrontMat != null) Destroy(_heroShieldFrontMat);
            if (_farGradeMat != null) Destroy(_farGradeMat);
            if (_midGradeMat != null) Destroy(_midGradeMat);
            if (_groundGradeMat != null) Destroy(_groundGradeMat);
        }
    }
}
