using System.Collections.Generic;
using ShadowForge.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace ShadowForge
{
    /// <summary>
    /// 商业级 Spine 式多部件骨骼怪物表现组件（覆盖全部 5 大怪物：朽木矿工 / 狂啸影狼 / 沼泽骨弓 / 掘墓铁卫 / 炎魔牛王）：
    /// - 真实解剖分层骨骼（躯干 / 头 / 前臂武器 / 后臂 / 前腿 / 后腿 / 影狼长尾），0 像素 rest 误差、关节无断缝；
    /// - 走路动画：双腿交替大幅迈步 + 膝抬离地 + 双臂/武器反相摆动 + 躯干前倾起伏 + 头部/长尾二阶惯性跟动；
    /// - 4 拍攻击动画：起手高举蓄势/拉弓拉弦 → 极速挥砸/扑击/放箭 → 打击滞留 → 顺势回位；
    /// - Boss 双拳高举蓄力震动 + 双拳重砸地面爆发；全骨骼共享材质实现整体爆闪白/暴击赤金闪与旋转砍飞！
    /// </summary>
    public sealed class EnemyView : MonoBehaviour
    {
        public int UnitId { get; private set; }
        public bool IsBoss { get; private set; }
        public EnemyArchetype Archetype { get; private set; }
        public EnemyRole Role { get; private set; }
        public EnemyProjectileKind Projectile { get; private set; }

        Transform _rigRoot;
        Transform _torso;
        Transform _head;
        Transform _armFront;
        Transform _armBack;
        Transform _legFront;
        Transform _legBack;
        Transform _tail;

        Vector3 _torsoRest;
        Vector3 _headRelRest;
        Vector3 _armFrontRelRest;
        Vector3 _armBackRelRest;
        Vector3 _tailRelRest;
        Vector3 _legFrontRest;
        Vector3 _legBackRest;

        bool _articulated;
        readonly List<SpriteRenderer> _allRenderers = new List<SpriteRenderer>(8);
        Material _mat;
        Transform _shadow;
        Transform _hpBarRoot;
        Transform _hpFill;
        SpriteRenderer _telegraphRing;
        SpriteRenderer _telegraphGlow;
        SpriteRenderer _mechAuraRing;
        SpriteRenderer _mechAuraBack;
        Material _mechShieldFrontMat;
        Material _mechShieldBackMat;
        float _bossShieldHitFlash;
        BossMechanicKind _bossMech;
        BossSkillKind _telegraphSkill;
        bool _telegraphInterruptible;
        Color _baseArchetypeTint = Color.white;

        // 霸气 Boss 登场演出 & 重型踏地反馈事件（尘土 + 镜头微震）
        public event System.Action<Vector3, float> OnBossFootstepStomp;
        bool _bossIntroActive;
        float _bossIntroElapsed;
        float _bossIntroDur;
        bool _bossIntroImpactFired;
        int _prevWalkStepHalf = -1;

        static readonly int PropShieldBase = Shader.PropertyToID("_BaseColor");
        static readonly int PropShieldRim = Shader.PropertyToID("_RimColor");
        static readonly int PropShieldEdge = Shader.PropertyToID("_EdgeDarkColor");
        static readonly int PropShieldHex = Shader.PropertyToID("_HexColor");
        static readonly int PropShieldPhase = Shader.PropertyToID("_Phase");
        static readonly int PropShieldHit = Shader.PropertyToID("_HitFlash");
        static readonly int PropShieldHitDir = Shader.PropertyToID("_HitDir");
        static readonly int PropShieldAlpha = Shader.PropertyToID("_AlphaScale");

        float _baseScale = 1f;
        float _animSeed;
        float _walkPhase;
        float _walkBlend;
        float _idleTime;
        float _flashTimer;
        float _squashTimer;
        float _knockUpTimer;
        float _knockUpDur;
        float _knockUpHeight;

        // 4 拍攻击状态机（起手前摇 -> 命中爆发 -> 回位恢复）
        float _atkElapsed;
        float _atkWindup;
        float _atkTotal;
        bool _atkActive;
        bool _atkIsBossSlam;

        float _telegraphDur;
        float _telegraphElapsed;
        bool _telegraphing;
        bool _dying;
        bool _fadingOut;
        float _dieTimer;
        float _fadeTimer;
        Vector3 _dieVel;

        public bool IsDying => _dying || _fadingOut;

        static readonly int PropFlashAmount = Shader.PropertyToID("_FlashAmount");
        static readonly int PropFlashColor = Shader.PropertyToID("_FlashColor");

        public static EnemyView Create(Transform parent, EnemyUnit unit, float groundY)
        {
            var go = new GameObject("Enemy_" + unit.Id);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(unit.X, groundY, 0f);
            var ev = go.AddComponent<EnemyView>();
            ev.Init(unit);
            return ev;
        }

        void Init(EnemyUnit unit)
        {
            UnitId = unit.Id;
            IsBoss = unit.IsBoss;
            Archetype = unit.Type;
            Role = unit.Role;
            Projectile = unit.Projectile;
            _animSeed = unit.Id * 1.37f;

            var sg = gameObject.AddComponent<SortingGroup>();
            sg.sortingOrder = unit.IsBoss ? 95 : 85 + (unit.Id % 10);

            _baseScale = unit.VisualScale > 0.1f
                ? unit.VisualScale
                : (unit.IsBoss ? 1.52f : (unit.IsElite ? 1.18f : (unit.Type == EnemyArchetype.Wolf ? 0.96f : 0.98f)));

            // 脚底阴影
            var sh = new GameObject("Shadow");
            sh.transform.SetParent(transform, false);
            _shadow = sh.transform;
            var shSr = sh.AddComponent<SpriteRenderer>();
            shSr.sprite = ArtLib.ShadowOval;
            shSr.sortingOrder = -5;
            bool isCrystalVein = unit.ArtKey == "Enemies/dg_crystal_vein";
            _shadow.localScale = new Vector3(unit.IsBoss ? 2.65f : (isCrystalVein ? 1.95f : 1.30f), unit.IsBoss ? 0.95f : (isCrystalVein ? 0.72f : 0.56f), 1f);

            // 骨骼容器
            var rootGo = new GameObject("RigRoot");
            rootGo.transform.SetParent(transform, false);
            _rigRoot = rootGo.transform;
            _rigRoot.localScale = Vector3.one * _baseScale;

            _mat = ArtLib.CreateEquipMaterial();

            string rigKey = ResolveRigKey(unit.ArtKey);
            if (!string.IsNullOrEmpty(rigKey) && TryBuildArticulatedRig(rigKey))
            {
                _articulated = true;
            }
            else
            {
                // 兜底单图渲染
                var bodyGo = new GameObject("Body");
                bodyGo.transform.SetParent(_rigRoot, false);
                _torso = bodyGo.transform;
                var sr = bodyGo.AddComponent<SpriteRenderer>();
                sr.sprite = ArtLib.Load(unit.ArtKey);
                sr.sharedMaterial = _mat;
                sr.sortingOrder = 1;
                _allRenderers.Add(sr);
            }

            if (!unit.IsBoss)
            {
                if (isCrystalVein)
                    BuildMiniHpBar(2.58f, 1.62f);
                else
                    BuildMiniHpBar(unit.IsElite ? 2.15f : 1.66f, unit.IsElite ? 1.25f : 0.96f);
            }
            else
            {
                _bossMech = unit.BossMechanic;
                // 6 大首领均已具备独立水墨立绘与解剖骨骼，严禁再做廉价染色污染原画色彩！
                _baseArchetypeTint = Color.white;

                var tg = new GameObject("BossTelegraph");
                tg.transform.SetParent(transform.parent, false);
                tg.transform.localPosition = new Vector3(BattleSim.HeroX + 0.15f, transform.localPosition.y + 0.05f, 0f);
                _telegraphRing = tg.AddComponent<SpriteRenderer>();
                _telegraphRing.sprite = ArtLib.Load("Fx/fx_boss_rune_ring") ?? ArtLib.CircleRing;
                _telegraphRing.color = new Color(1f, 0.22f, 0.14f, 0f);
                _telegraphRing.sortingOrder = 42;
                tg.transform.localScale = new Vector3(2.8f, 0.92f, 1f);

                var tgGlow = new GameObject("BossTelegraphGlow");
                tgGlow.transform.SetParent(tg.transform, false);
                tgGlow.transform.localPosition = Vector3.zero;
                tgGlow.transform.localScale = Vector3.one * 1.12f;
                _telegraphGlow = tgGlow.AddComponent<SpriteRenderer>();
                _telegraphGlow.sprite = ArtLib.Load("Fx/fx_boss_rune_ring") ?? ArtLib.CircleRing;
                _telegraphGlow.sharedMaterial = ArtLib.VfxAdditiveSoftMat;
                _telegraphGlow.color = new Color(1f, 0.35f, 0.16f, 0f);
                _telegraphGlow.sortingOrder = 43;

                // Boss 立体体积护盾/玄铁金身/嗜血狂袭双层结界（与主角同套 VolumetricShield 球面菲涅尔六角晶格！）
                _mechShieldBackMat = ArtLib.CreateVolumetricShieldMaterial(0, ArtLib.Hex("FF6E1A"), ArtLib.Hex("FFF2B0"), ArtLib.Hex("541004"), ArtLib.Hex("FFB842"), 5.5f);
                var backGo = new GameObject("BossMechAuraBack");
                backGo.transform.SetParent(_rigRoot, false);
                backGo.transform.localPosition = new Vector3(0f, 0.96f, 0f);
                _mechAuraBack = backGo.AddComponent<SpriteRenderer>();
                _mechAuraBack.sprite = ArtLib.WhiteRect;
                _mechAuraBack.sharedMaterial = _mechShieldBackMat;
                _mechAuraBack.sortingOrder = -4;
                _mechAuraBack.color = Color.white;
                backGo.transform.localScale = new Vector3(2.38f, 2.30f, 1f);
                backGo.SetActive(false);

                _mechShieldFrontMat = ArtLib.CreateVolumetricShieldMaterial(1, ArtLib.Hex("FF6E1A"), ArtLib.Hex("FFF2B0"), ArtLib.Hex("541004"), ArtLib.Hex("FFB842"), 5.8f);
                var auraGo = new GameObject("BossMechAura");
                auraGo.transform.SetParent(_rigRoot, false);
                auraGo.transform.localPosition = new Vector3(0f, 0.96f, 0f);
                _mechAuraRing = auraGo.AddComponent<SpriteRenderer>();
                _mechAuraRing.sprite = ArtLib.WhiteRect;
                _mechAuraRing.sharedMaterial = _mechShieldFrontMat;
                _mechAuraRing.sortingOrder = 9;
                _mechAuraRing.color = Color.white;
                auraGo.transform.localScale = new Vector3(2.36f, 2.28f, 1f);
                auraGo.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            if (_mechShieldFrontMat != null) Destroy(_mechShieldFrontMat);
            if (_mechShieldBackMat != null) Destroy(_mechShieldBackMat);
        }

        static string ResolveRigKey(string artKey)
        {
            if (string.IsNullOrEmpty(artKey)) return null;
            int slash = artKey.LastIndexOf('/');
            return slash >= 0 ? artKey.Substring(slash + 1) : artKey;
        }

        bool TryBuildArticulatedRig(string rigKey)
        {
            if (!EnemyRigCatalog.Rigs.TryGetValue(rigKey, out var parts)) return false;
            if (!parts.TryGetValue("torso", out var torsoSpec)) return false;
            var torsoSp = ArtLib.Load(torsoSpec.ArtKey);
            if (torsoSp == null) return false;

            _torsoRest = new Vector3(torsoSpec.RestOffset.x, torsoSpec.RestOffset.y, 0f);

            // 1. 双腿挂在 _rigRoot（接地基准），前腿排序 1、后腿排序 -2（自然立体景深！）
            if (parts.TryGetValue("leg_back", out var lb))
            {
                _legBackRest = new Vector3(lb.RestOffset.x, lb.RestOffset.y, 0f);
                _legBack = AddPartNode("LegBack", _rigRoot, lb, _legBackRest, -2, new Color(0.92f, 0.92f, 0.94f, 1f));
            }
            if (parts.TryGetValue("leg_front", out var lf))
            {
                _legFrontRest = new Vector3(lf.RestOffset.x, lf.RestOffset.y, 0f);
                _legFront = AddPartNode("LegFront", _rigRoot, lf, _legFrontRest, 1, Color.white);
            }

            // 2. 躯干挂在 _rigRoot（层级 2）
            _torso = AddPartNode("Torso", _rigRoot, torsoSpec, _torsoRest, 2, Color.white);

            // 3. 影狼黑烟长尾（挂在躯干后方，层级 -3）
            if (parts.TryGetValue("tail", out var tl))
            {
                _tailRelRest = new Vector3(tl.RestOffset.x - torsoSpec.RestOffset.x, tl.RestOffset.y - torsoSpec.RestOffset.y, 0f);
                _tail = AddPartNode("Tail", _torso, tl, _tailRelRest, -3, Color.white);
            }

            // 4. 后臂（挂在躯干下，层级按怪型微调：弓弩手/法系托举臂在前，其余在身侧后）
            if (parts.TryGetValue("arm_back", out var ab))
            {
                _armBackRelRest = new Vector3(ab.RestOffset.x - torsoSpec.RestOffset.x, ab.RestOffset.y - torsoSpec.RestOffset.y, 0f);
                int abOrder = (Archetype == EnemyArchetype.Archer || Archetype == EnemyArchetype.CrossbowGuard) ? 5
                            : (Archetype == EnemyArchetype.Knight || Archetype == EnemyArchetype.BossIronGolem) ? 4
                            : -1;
                _armBack = AddPartNode("ArmBack", _torso, ab, _armBackRelRest, abOrder, Color.white);
            }

            // 5. 头部（挂在躯干下，层级 4）
            if (parts.TryGetValue("head", out var hd))
            {
                _headRelRest = new Vector3(hd.RestOffset.x - torsoSpec.RestOffset.x, hd.RestOffset.y - torsoSpec.RestOffset.y, 0f);
                _head = AddPartNode("Head", _torso, hd, _headRelRest, 4, Color.white);
            }

            // 6. 前臂+武器（挂在躯干下，最前层 6，挥砸/拉弓/刺戟永不被躯干遮挡！）
            if (parts.TryGetValue("arm_front", out var af))
            {
                _armFrontRelRest = new Vector3(af.RestOffset.x - torsoSpec.RestOffset.x, af.RestOffset.y - torsoSpec.RestOffset.y, 0f);
                _armFront = AddPartNode("ArmFront", _torso, af, _armFrontRelRest, 6, Color.white);
            }

            return _allRenderers.Count >= 4;
        }

        Transform AddPartNode(string name, Transform parent, EnemyPartSpec spec, Vector3 localPos, int order, Color tint)
        {
            var sp = ArtLib.Load(spec.ArtKey);
            if (sp == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sp;
            sr.sharedMaterial = _mat;
            sr.sortingOrder = order;
            sr.color = tint;
            _allRenderers.Add(sr);
            return go.transform;
        }

        void BuildMiniHpBar(float height, float width)
        {
            var root = new GameObject("HpBar");
            root.transform.SetParent(transform, false);
            root.transform.localPosition = new Vector3(0f, height, 0f);
            _hpBarRoot = root.transform;

            var bg = new GameObject("Bg");
            bg.transform.SetParent(root.transform, false);
            var bgSr = bg.AddComponent<SpriteRenderer>();
            bgSr.sprite = ArtLib.WhiteRect;
            bgSr.color = new Color(0.08f, 0.08f, 0.10f, 0.88f);
            bgSr.sortingOrder = 10;
            bg.transform.localScale = new Vector3(width + 0.08f, 0.18f, 1f);

            var fillPivot = new GameObject("FillPivot");
            fillPivot.transform.SetParent(root.transform, false);
            fillPivot.transform.localPosition = new Vector3(-width * 0.5f, 0f, 0f);
            _hpFill = fillPivot.transform;

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillPivot.transform, false);
            fill.transform.localPosition = new Vector3(width * 0.5f, 0f, 0f);
            var fSr = fill.AddComponent<SpriteRenderer>();
            fSr.sprite = ArtLib.WhiteRect;
            fSr.color = ArtLib.Hex("E83D47");
            fSr.sortingOrder = 11;
            fill.transform.localScale = new Vector3(width, 0.12f, 1f);
        }

        public Vector3 GetAttackOriginWorldPos()
        {
            if (IsBoss)
            {
                float by = Archetype == EnemyArchetype.BossBoneShaman ? 1.85f
                         : Archetype == EnemyArchetype.BossFrostPuppet ? 1.55f
                         : 1.45f;
                float bx = Archetype == EnemyArchetype.BossBoneShaman ? -1.05f : -0.95f;
                return transform.localPosition + new Vector3(bx, by, 0f);
            }
            float yOff = Archetype switch
            {
                EnemyArchetype.Archer => 0.98f,
                EnemyArchetype.CrossbowGuard => 1.06f,
                EnemyArchetype.TalismanMage => 1.15f,
                EnemyArchetype.SoulShaman => 1.25f,
                EnemyArchetype.VenomToad => 0.92f,
                _ => 0.82f
            };
            float xOff = Projectile != EnemyProjectileKind.None ? -0.68f : -0.45f;
            return transform.localPosition + new Vector3(xOff, yOff, 0f);
        }

        public void TriggerHit(bool isCrit)
        {
            _flashTimer = isCrit ? 0.10f : 0.07f;
            _squashTimer = isCrit ? 0.20f : 0.16f;
            if (IsBoss) _bossShieldHitFlash = 1.0f;
            _mat.SetColor(PropFlashColor, isCrit ? new Color(1f, 0.36f, 0.22f, 1f) : new Color(1f, 0.96f, 0.88f, 1f));
            _mat.SetFloat(PropFlashAmount, isCrit ? 0.72f : 0.52f);
        }

        public void TriggerKnockUp(float height)
        {
            if (_dying) return;
            _knockUpHeight = Mathf.Max(_knockUpHeight, height);
            _knockUpDur = IsBoss ? 0.24f : 0.34f;
            _knockUpTimer = _knockUpDur;
            _flashTimer = Mathf.Max(_flashTimer, 0.13f);
            _squashTimer = Mathf.Max(_squashTimer, 0.22f);
            _mat.SetColor(PropFlashColor, new Color(1f, 0.72f, 0.32f, 1f));
            _mat.SetFloat(PropFlashAmount, 0.92f);
        }

        /// <summary>触发怪物 4 拍攻击动画（前摇高举/蓄势/拉弓 -> 极速挥砸/扑击/放箭 -> 滞留 -> 复位）。</summary>
        public void TriggerAttackStart(float windupDur, bool isBossSlam = false)
        {
            if (_dying) return;
            _atkActive = true;
            _atkIsBossSlam = isBossSlam;
            _atkElapsed = 0f;
            _atkWindup = Mathf.Max(0.14f, windupDur);
            _atkTotal = _atkWindup + (isBossSlam ? 0.42f : 0.30f);
        }

        public void TriggerAttackLunge()
        {
            // 若外部直接触发（如旧事件路径或 Boss 砸地爆发瞬间），补齐打击后段演出！
            if (!_atkActive)
            {
                _atkActive = true;
                _atkIsBossSlam = IsBoss && _telegraphing;
                _atkWindup = 0.06f;
                _atkElapsed = 0.06f;
                _atkTotal = _atkIsBossSlam ? 0.44f : 0.28f;
            }
        }

        /// <summary>触发首领专属霸气登场演出（重装天降震地 / 血影疾掠突袭 / 法系剑尊符阵升空）。</summary>
        public void TriggerBossEntrance()
        {
            if (!IsBoss) return;
            _bossIntroActive = true;
            _bossIntroElapsed = 0f;
            _bossIntroImpactFired = false;
            _bossIntroDur = IsHoverBoss ? 0.62f : (Archetype == EnemyArchetype.BossBloodWolf ? 0.50f : 0.72f);
        }

        bool IsHoverBoss => Archetype == EnemyArchetype.BossBoneShaman || Archetype == EnemyArchetype.BossFrostPuppet;

        public void TriggerTelegraph(float duration, BossSkillKind skill = BossSkillKind.MoltenSlam, bool interruptible = false)
        {
            _telegraphing = true;
            _telegraphDur = Mathf.Max(0.2f, duration);
            _telegraphElapsed = 0f;
            _telegraphSkill = skill;
            _telegraphInterruptible = interruptible;
        }

        public void StopTelegraph(bool playSlamAnim = true)
        {
            _telegraphing = false;
            _telegraphInterruptible = false;
            if (_telegraphRing != null)
                _telegraphRing.color = new Color(1f, 0.16f, 0.16f, 0f);
            if (_telegraphGlow != null)
                _telegraphGlow.color = new Color(1f, 0.16f, 0.16f, 0f);
            // Boss 技能爆发瞬间立即切入重砸/施法释放帧！
            if (IsBoss && playSlamAnim)
            {
                _atkActive = true;
                _atkIsBossSlam = true;
                _atkWindup = 0.04f;
                _atkElapsed = 0.04f;
                _atkTotal = 0.48f;
            }
        }

        public void TriggerDie()
        {
            if (_dying) return;
            _dying = true;
            _dieTimer = 0f;
            _atkActive = false;
            StopTelegraph();
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(false);
            if (_shadow != null) _shadow.gameObject.SetActive(false);
            _dieVel = new Vector3(IsBoss ? 1.2f : Random.Range(2.4f, 4.0f), IsBoss ? 2.4f : Random.Range(3.6f, 5.2f), 0f);
            _mat.SetColor(PropFlashColor, new Color(1f, 0.45f, 0.25f, 1f));
            _mat.SetFloat(PropFlashAmount, 0.78f);
        }

        public void TriggerFadeOut()
        {
            if (_dying || _fadingOut) return;
            _fadingOut = true;
            _fadeTimer = 0f;
            _atkActive = false;
            _telegraphing = false;
            if (_telegraphRing != null) _telegraphRing.color = new Color(1f, 0.16f, 0.16f, 0f);
            if (_telegraphGlow != null) _telegraphGlow.color = new Color(1f, 0.16f, 0.16f, 0f);
            if (_hpBarRoot != null) _hpBarRoot.gameObject.SetActive(false);
            if (_shadow != null) _shadow.gameObject.SetActive(false);
        }

        public bool TickView(EnemyUnit unit, float dt, float groundY)
        {
            if (_fadingOut)
            {
                _fadeTimer += dt;
                float a = Mathf.Clamp01(1f - _fadeTimer / 0.24f);
                for (int i = 0; i < _allRenderers.Count; i++)
                {
                    var c = _allRenderers[i].color;
                    c.a = a;
                    _allRenderers[i].color = c;
                }
                if (_fadeTimer >= 0.24f)
                {
                    if (_telegraphRing != null) Destroy(_telegraphRing.gameObject);
                    Destroy(gameObject);
                    return false;
                }
                return true;
            }

            if (_dying)
            {
                _dieTimer += dt;
                _dieVel.y -= 16f * dt;
                transform.localPosition += _dieVel * dt;
                _rigRoot.Rotate(0f, 0f, -340f * dt);
                float a = Mathf.Clamp01(1f - _dieTimer / 0.42f);
                for (int i = 0; i < _allRenderers.Count; i++)
                {
                    var c = _allRenderers[i].color;
                    c.a = a;
                    _allRenderers[i].color = c;
                }
                if (_dieTimer >= 0.42f)
                {
                    if (_telegraphRing != null) Destroy(_telegraphRing.gameObject);
                    Destroy(gameObject);
                    return false;
                }
                return true;
            }

            if (unit == null)
            {
                if (_telegraphRing != null) Destroy(_telegraphRing.gameObject);
                Destroy(gameObject);
                return false;
            }

            _idleTime += dt;

            // 平滑跟随 Sim 坐标，用真实水平位移 dx 直接驱动步态相位（零原地滑步/零倒放太空步！）
            var pos = transform.localPosition;
            float prevX = pos.x;
            pos.x = Mathf.Lerp(pos.x, unit.X, Mathf.Clamp01(dt * 15f));
            pos.y = groundY;
            transform.localPosition = pos;

            float dxLeft = Mathf.Max(0f, prevX - pos.x);
            // 仅由 Sim 权威的 unit.IsSelfMoving 驱动迈步动画：主角追击卷轴平移时，远程怪稳稳扎马步原地射击零鬼畜迈腿！
            bool isMoving = unit.IsSelfMoving && !unit.IsDummy && !_atkActive;
            _walkBlend = Mathf.MoveTowards(_walkBlend, isMoving ? 1f : 0f, dt * 10f);

            // 按职能体型单步幅长将真实位移映射为步态周期 [0..1)，确保支撑脚后蹬与地面位移严格同步！
            float strideLen = Role switch
            {
                EnemyRole.Flanker => 1.55f * _baseScale,
                EnemyRole.Tank => 1.20f * _baseScale,
                EnemyRole.Ranged => 1.28f * _baseScale,
                EnemyRole.Caster => 1.32f * _baseScale,
                EnemyRole.Support => 1.32f * _baseScale,
                EnemyRole.BossMelee => 1.48f * _baseScale,
                EnemyRole.BossRanged => 1.42f * _baseScale,
                _ => 1.12f * _baseScale
            };
            if (isMoving)
            {
                float stepDelta = Mathf.Max(dxLeft / Mathf.Max(0.4f, strideLen), dt * (IsBoss ? 1.15f : 1.55f) * 0.45f);
                _walkPhase = (_walkPhase + stepDelta) % 1f;
                // 重装首领每半步触地时派发踏地尘土与微震回调（彻底告别飘忽木头走路！）
                if (IsBoss && !IsHoverBoss)
                {
                    int half = _walkPhase < 0.5f ? 0 : 1;
                    if (_prevWalkStepHalf != -1 && half != _prevWalkStepHalf)
                    {
                        float stompPower = Archetype == EnemyArchetype.BossBloodWolf ? 0.22f : 0.42f;
                        OnBossFootstepStomp?.Invoke(transform.localPosition + new Vector3(-0.15f, 0.04f, 0f), stompPower);
                    }
                    _prevWalkStepHalf = half;
                }
            }
            else if (_walkBlend > 0.001f)
            {
                // 停步收脚平滑归位至站姿，避免腿僵在半空
                _walkPhase = (_walkPhase + dt * 0.85f * _walkBlend) % 1f;
            }
            else
            {
                _prevWalkStepHalf = -1;
            }

            // 推进攻击状态机
            float atkPhase = 0f; // 0=无，(0..1)前摇蓄力，(1..2)极速挥击，(2..3)滞留复位
            if (_atkActive)
            {
                _atkElapsed += dt;
                if (_atkElapsed >= _atkTotal)
                {
                    _atkActive = false;
                }
                else if (_atkElapsed < _atkWindup)
                {
                    atkPhase = Mathf.Clamp01(_atkElapsed / _atkWindup); // [0..1]
                }
                else
                {
                    float after = (_atkElapsed - _atkWindup) / Mathf.Max(0.05f, _atkTotal - _atkWindup);
                    atkPhase = 1f + Mathf.Clamp01(after) * 2f; // [1..3]
                }
            }

            // 整体受击压扁 & 震飞浮空
            float rootX = 0f;
            float rootY = 0f;
            float rootRot = 0f;
            float sx = _baseScale, sy = _baseScale;

            if (_squashTimer > 0f)
            {
                _squashTimer = Mathf.Max(0f, _squashTimer - dt);
                float s = Mathf.Sin((_squashTimer / 0.16f) * Mathf.PI);
                sx *= (1f + s * 0.22f);
                sy *= (1f - s * 0.18f);
            }

            if (_knockUpTimer > 0f && _knockUpDur > 0f)
            {
                _knockUpTimer = Mathf.Max(0f, _knockUpTimer - dt);
                float u = 1f - (_knockUpTimer / _knockUpDur);
                rootY += Mathf.Sin(u * Mathf.PI) * _knockUpHeight;
                rootRot += (IsBoss ? -7f : -18f) * Mathf.Sin(u * Mathf.PI);
                if (_knockUpTimer <= 0f)
                {
                    _knockUpHeight = 0f;
                    _squashTimer = Mathf.Max(_squashTimer, 0.14f);
                }
            }

            // Boss 霸气专属登场演出（重装天降砸坑 / 血狼疾掠急刹 / 巫王剑傀浮空现身）
            if (_bossIntroActive)
            {
                _bossIntroElapsed += dt;
                float u = Mathf.Clamp01(_bossIntroElapsed / Mathf.Max(0.1f, _bossIntroDur));
                if (IsHoverBoss)
                {
                    float ease = EaseOutCubic(u);
                    rootY += Mathf.Lerp(-0.45f, 0.24f, ease);
                    float sc = Mathf.Lerp(0.64f, 1.0f, ease);
                    sx *= sc;
                    sy *= sc;
                    if (!_bossIntroImpactFired && u >= 0.35f)
                    {
                        _bossIntroImpactFired = true;
                        OnBossFootstepStomp?.Invoke(transform.localPosition + Vector3.up * 0.1f, 0.55f);
                    }
                }
                else if (Archetype == EnemyArchetype.BossBloodWolf)
                {
                    if (u < 0.60f)
                    {
                        float d = EaseOutCubic(u / 0.60f);
                        rootX += Mathf.Lerp(3.2f, 0f, d);
                        rootY += Mathf.Sin(d * Mathf.PI) * 0.48f;
                        sx *= Mathf.Lerp(1.24f, 1.0f, d);
                        sy *= Mathf.Lerp(0.84f, 1.0f, d);
                    }
                    else
                    {
                        if (!_bossIntroImpactFired)
                        {
                            _bossIntroImpactFired = true;
                            OnBossFootstepStomp?.Invoke(transform.localPosition + Vector3.up * 0.04f, 0.72f);
                        }
                        float rec = (u - 0.60f) / 0.40f;
                        float sq = Mathf.Sin(rec * Mathf.PI);
                        sx *= 1f + sq * 0.14f;
                        sy *= 1f - sq * 0.12f;
                    }
                }
                else // 重装首领（炎魔牛王 / 玄甲石魔将 / 九幽焚天魔尊）：高空蓄势猛坠震地！
                {
                    if (u < 0.52f)
                    {
                        float fall = u / 0.52f;
                        float drop = 1f - fall * fall * fall;
                        rootY += drop * 4.8f;
                        sx *= Mathf.Lerp(0.86f, 0.94f, fall);
                        sy *= Mathf.Lerp(1.16f, 1.06f, fall);
                        if (_shadow != null)
                        {
                            float shS = Mathf.Lerp(0.32f, 1.0f, fall);
                            _shadow.localScale = new Vector3(2.65f * shS, 0.95f * shS, 1f);
                        }
                    }
                    else
                    {
                        if (!_bossIntroImpactFired)
                        {
                            _bossIntroImpactFired = true;
                            if (_shadow != null) _shadow.localScale = new Vector3(2.65f, 0.95f, 1f);
                            OnBossFootstepStomp?.Invoke(transform.localPosition + Vector3.up * 0.04f, 1.0f);
                        }
                        float rec = (u - 0.52f) / 0.48f;
                        float sq = Mathf.Sin((1f - rec) * Mathf.PI);
                        sx *= 1f + sq * 0.20f;
                        sy *= 1f - sq * 0.17f;
                    }
                }
                if (u >= 1f)
                {
                    _bossIntroActive = false;
                    if (_shadow != null) _shadow.localScale = new Vector3(2.65f, 0.95f, 1f);
                }
            }

            // Boss 手绘妖纹地面预警法阵（按技能属性变色 + 旋转双层脉动 + 可打断金白闪光提示！）
            float teleU = 0f;
            if (_telegraphing && _telegraphRing != null)
            {
                _telegraphElapsed += dt;
                teleU = Mathf.Clamp01(_telegraphElapsed / _telegraphDur);
                rootX += Mathf.Sin(_telegraphElapsed * 56f) * 0.055f;
                sx *= 1f + teleU * 0.10f;
                sy *= 1f - teleU * 0.06f;

                Color ringCol = _telegraphSkill switch
                {
                    BossSkillKind.ShieldCharge or BossSkillKind.BronzeQuake => ArtLib.Hex("FFB838"),
                    BossSkillKind.BloodLeapClaw => ArtLib.Hex("FF244C"),
                    BossSkillKind.VenomRitualChannel or BossSkillKind.VenomPool => ArtLib.Hex("3CFF82"),
                    BossSkillKind.FrostSwordVolley or BossSkillKind.FrostNova => ArtLib.Hex("5CEEFF"),
                    _ => ArtLib.Hex("FF4B1E")
                };
                if (_telegraphInterruptible && Mathf.Sin(_telegraphElapsed * 28f) > 0.35f)
                    ringCol = Color.Lerp(ringCol, ArtLib.Hex("FFF288"), 0.55f);

                bool selfCentered = _telegraphSkill == BossSkillKind.VenomRitualChannel;
                float ringX = selfCentered ? transform.localPosition.x : (BattleSim.HeroX + 0.22f);
                _telegraphRing.transform.localPosition = new Vector3(ringX, groundY + 0.05f, 0f);
                float pulse = 0.62f + 0.38f * Mathf.Sin(_telegraphElapsed * 22f);
                float alpha = (0.45f + 0.52f * teleU) * pulse;
                _telegraphRing.color = new Color(ringCol.r, ringCol.g, ringCol.b, alpha);
                float rx = Mathf.Lerp(1.85f, 3.35f, EaseOutCubic(teleU));
                float ry = Mathf.Lerp(0.62f, 1.08f, EaseOutCubic(teleU));
                _telegraphRing.transform.localScale = new Vector3(rx, ry, 1f);
                if (_telegraphGlow != null)
                {
                    _telegraphGlow.color = new Color(ringCol.r, ringCol.g, ringCol.b, alpha * 0.68f);
                    _telegraphGlow.transform.localRotation = Quaternion.Euler(0f, 0f, -_telegraphElapsed * 95f);
                }
            }

            if (_articulated)
                ApplyArticulatedPose(atkPhase, teleU, ref rootX, ref rootY, ref rootRot, ref sx, ref sy);
            else
                ApplyFallbackPose(atkPhase, ref rootX, ref rootY, ref rootRot);

            // 眩晕/破盾虚弱受控体态（轻微低头抖动，战中肉眼一眼识别破盾窗口！）
            if (unit.StunTimer > 0f || unit.ShieldBreakWeakTimer > 0f)
            {
                float wobble = Mathf.Sin(_idleTime * 28f) * (unit.StunTimer > 0f ? 0.045f : 0.02f);
                rootX += wobble;
                if (unit.StunTimer > 0f) rootRot += Mathf.Sin(_idleTime * 16f) * 5.5f;
            }

            // 更新 Boss 6 大机制立体体积结界（护盾 / 玄铁金身 / 嗜血狂袭 / 寒霜荆棘 / 破盾虚弱）
            if (_mechAuraRing != null)
            {
                if (_bossShieldHitFlash > 0f)
                    _bossShieldHitFlash = Mathf.Max(0f, _bossShieldHitFlash - dt / 0.32f);

                bool showDome = unit.Shield > 0 || unit.IronArmorTimer > 0f || unit.FrenzyHitsLeft > 0
                             || unit.ThornsTimer > 0f || unit.ShieldBreakWeakTimer > 0f;
                if (_mechAuraRing.gameObject.activeSelf != showDome) _mechAuraRing.gameObject.SetActive(showDome);
                if (_mechAuraBack != null && _mechAuraBack.gameObject.activeSelf != showDome) _mechAuraBack.gameObject.SetActive(showDome);

                if (showDome)
                {
                    Color bCol, rCol, eCol, hCol;
                    float aMul = 1.0f;
                    float sc = 1.92f;
                    if (unit.Shield > 0)
                    {
                        bCol = ArtLib.Hex("FA7618"); rCol = ArtLib.Hex("FFF6BE"); eCol = ArtLib.Hex("541304"); hCol = ArtLib.Hex("FFC24A");
                        sc = 1.96f + 0.04f * Mathf.Sin(_idleTime * 7f);
                    }
                    else if (unit.IronArmorTimer > 0f)
                    {
                        bCol = ArtLib.Hex("2E84E6"); rCol = ArtLib.Hex("DDF4FF"); eCol = ArtLib.Hex("0C244A"); hCol = ArtLib.Hex("74CFFF");
                        sc = 1.92f + 0.04f * Mathf.Sin(_idleTime * 6f);
                    }
                    else if (unit.ThornsTimer > 0f)
                    {
                        bCol = ArtLib.Hex("4AD2FF"); rCol = ArtLib.Hex("EAFBFF"); eCol = ArtLib.Hex("0E3254"); hCol = ArtLib.Hex("98EEFF");
                        sc = 1.94f + 0.05f * Mathf.Sin(_idleTime * 9f);
                    }
                    else if (unit.FrenzyHitsLeft > 0)
                    {
                        bCol = ArtLib.Hex("E81E38"); rCol = ArtLib.Hex("FFD8DC"); eCol = ArtLib.Hex("4D0610"); hCol = ArtLib.Hex("FF5870");
                        sc = 1.98f + 0.06f * Mathf.Sin(_idleTime * 16f);
                    }
                    else
                    {
                        bCol = ArtLib.Hex("34CC64"); rCol = ArtLib.Hex("DCFFE6"); eCol = ArtLib.Hex("0D4A22"); hCol = ArtLib.Hex("76FF9B");
                        aMul = 0.45f;
                        sc = 1.84f;
                    }

                    void ApplyBossMat(Material m, float mul)
                    {
                        if (m == null) return;
                        m.SetColor(PropShieldBase, bCol);
                        m.SetColor(PropShieldRim, rCol);
                        m.SetColor(PropShieldEdge, eCol);
                        m.SetColor(PropShieldHex, hCol);
                        m.SetFloat(PropShieldPhase, _idleTime);
                        m.SetFloat(PropShieldHit, _bossShieldHitFlash);
                        m.SetVector(PropShieldHitDir, new Vector4(-0.56f, 0.08f, 0f, 0f));
                        m.SetFloat(PropShieldAlpha, aMul * mul);
                    }

                    ApplyBossMat(_mechShieldFrontMat, 0.82f);
                    ApplyBossMat(_mechShieldBackMat, 0.26f);
                    _mechAuraRing.transform.localScale = new Vector3(sc, sc * 0.94f, 1f);
                    if (_mechAuraBack != null)
                        _mechAuraBack.transform.localScale = new Vector3(sc * 1.01f, sc * 0.95f, 1f);
                }
            }

            _rigRoot.localPosition = new Vector3(rootX, rootY, 0f);
            _rigRoot.localScale = new Vector3(sx, sy, 1f);
            _rigRoot.localRotation = Quaternion.Euler(0f, 0f, rootRot);

            // 闪白与异常态体表材质反馈（命中闪白 > Boss蓄力/金身/破盾虚弱 > 墨焰灼烧青紫微光）
            if (_flashTimer > 0f)
            {
                _flashTimer = Mathf.Max(0f, _flashTimer - dt);
                _mat.SetFloat(PropFlashAmount, 0.72f * Mathf.SmoothStep(0f, 1f, _flashTimer / 0.10f));
            }
            else if (_telegraphing)
            {
                _mat.SetColor(PropFlashColor, new Color(1f, 0.42f, 0.14f, 1f));
                _mat.SetFloat(PropFlashAmount, 0.14f + 0.24f * teleU * (0.6f + 0.4f * Mathf.Sin(_telegraphElapsed * 22f)));
            }
            else if (unit.IronArmorTimer > 0f || unit.StoneSkinTimer > 0f)
            {
                _mat.SetColor(PropFlashColor, unit.StoneSkinTimer > 0f ? new Color(0.84f, 0.80f, 0.66f, 1f) : new Color(0.48f, 0.80f, 1f, 1f));
                _mat.SetFloat(PropFlashAmount, 0.20f + 0.08f * Mathf.Sin(_idleTime * 9f));
            }
            else if (unit.ThornsTimer > 0f)
            {
                _mat.SetColor(PropFlashColor, new Color(0.45f, 0.90f, 1f, 1f));
                _mat.SetFloat(PropFlashAmount, 0.22f + 0.10f * Mathf.Sin(_idleTime * 11f));
            }
            else if (unit.ShieldBreakWeakTimer > 0f)
            {
                _mat.SetColor(PropFlashColor, new Color(1f, 0.88f, 0.30f, 1f));
                _mat.SetFloat(PropFlashAmount, 0.16f + 0.12f * Mathf.Sin(_idleTime * 14f));
            }
            else if (unit.BurnStacks > 0)
            {
                _mat.SetColor(PropFlashColor, new Color(0.28f, 0.90f, 1f, 1f));
                _mat.SetFloat(PropFlashAmount, Mathf.Min(0.32f, 0.08f + unit.BurnStacks * 0.03f));
            }
            else
            {
                _mat.SetFloat(PropFlashAmount, 0f);
            }

            if (_hpFill != null)
            {
                float ratio = unit.MaxHp > 0 ? Mathf.Clamp01((float)((double)unit.Hp / unit.MaxHp)) : 0f;
                _hpFill.localScale = new Vector3(ratio, 1f, 1f);
            }

            return true;
        }

        /// <summary>
        /// 真实面朝左（-X）双相步态解算（彻底根治旧版正弦倒放太空步与浮空木棍腿）：
        /// - 摆动相 [0, 0.46)：腿抬离草皮（抛物线抬脚 + 膝弯压缩 scaleY），从后侧 +backDeg 干净向前摆至 -frontDeg（朝 -X 迈步）；
        /// - 支撑相 [0.46, 1.0)：脚掌牢牢踩实地面（lift=0），从前侧 -frontDeg 匀速向后蹬至 +backDeg 推动躯干前行，中段伴随承重微压！
        /// </summary>
        static void EvalLeftWalkLeg(float cycle01, float frontDeg, float backDeg, float liftH, float kneeTuck,
            out float rotDeg, out float liftY, out float scaleY, out float shiftX)
        {
            float u = cycle01 - Mathf.Floor(cycle01);
            const float swingFrac = 0.46f;
            if (u < swingFrac)
            {
                float t = u / swingFrac;
                float smooth = t * t * (3f - 2f * t);
                float arc = Mathf.Sin(t * Mathf.PI);
                rotDeg = Mathf.Lerp(backDeg, -frontDeg, smooth);
                liftY = arc * liftH;
                scaleY = 1f - arc * kneeTuck;
                shiftX = -arc * 0.022f;
            }
            else
            {
                float t = (u - swingFrac) / (1f - swingFrac);
                float weightArc = Mathf.Sin(t * Mathf.PI);
                rotDeg = Mathf.Lerp(-frontDeg, backDeg, t);
                liftY = 0f;
                scaleY = 1f - weightArc * 0.032f;
                shiftX = 0f;
            }
        }

        void ApplyArticulatedPose(float atkPhase, float teleU, ref float rootX, ref float rootY, ref float rootRot, ref float sx, ref float sy)
        {
            float breath = Mathf.Sin(_idleTime * 3.6f + _animSeed);
            float cyc = _walkPhase;
            float tau = cyc * Mathf.PI * 2f;

            // ---------- 1. 真实物理双相行走步态 + 待机呼吸（18 怪按职能与体型差异化驱动！） ----------
            float frontDeg, backDeg, liftH, kneeTuck, armWalkAmp, dipAmp, riseAmp, phaseOffsetBack;
            switch (Role)
            {
                case EnemyRole.Flanker:
                    // 狂啸影狼 / 鬼面夜叉：高速掠食疾奔步态
                    frontDeg = 32f; backDeg = 28f; liftH = 0.095f; kneeTuck = 0.13f;
                    armWalkAmp = 30f; dipAmp = 0.048f; riseAmp = 0.058f; phaseOffsetBack = 0.38f;
                    break;
                case EnemyRole.Ranged:
                case EnemyRole.Caster:
                case EnemyRole.Support:
                    // 骨弓 / 连弩 / 符箓妖道 / 招魂祭司：稳健潜行瞄步（上身平稳持弓/法器）
                    frontDeg = 22f; backDeg = 20f; liftH = 0.068f; kneeTuck = 0.09f;
                    armWalkAmp = 9f; dipAmp = 0.026f; riseAmp = 0.032f; phaseOffsetBack = 0.50f;
                    break;
                case EnemyRole.Tank:
                    // 掘墓铁卫 / 青石傀儡：重甲沉稳军步
                    frontDeg = 20f; backDeg = 18f; liftH = 0.058f; kneeTuck = 0.08f;
                    armWalkAmp = 12f; dipAmp = 0.040f; riseAmp = 0.028f; phaseOffsetBack = 0.50f;
                    break;
                case EnemyRole.BossMelee:
                case EnemyRole.BossRanged:
                    // 6 位大妖首领三类差异化顶级步态（彻底告别木僵平走！）：
                    // ① 血影妖狼王：低伏疾掠扑跃步态；
                    // ② 白骨毒巫王 / 玄冰剑傀主：御风悬浮滑翔（零僵硬剪刀腿！）；
                    // ③ 炎魔牛王 / 玄甲石魔将 / 九幽焚天魔尊：沉重巨兽踏地顿挫步态（配每步踏尘震地！）
                    if (Archetype == EnemyArchetype.BossBloodWolf)
                    {
                        frontDeg = 38f; backDeg = 34f; liftH = 0.118f; kneeTuck = 0.16f;
                        armWalkAmp = 34f; dipAmp = 0.056f; riseAmp = 0.072f; phaseOffsetBack = 0.36f;
                    }
                    else if (IsHoverBoss)
                    {
                        frontDeg = 8f; backDeg = 14f; liftH = 0.02f; kneeTuck = 0.02f;
                        armWalkAmp = 10f; dipAmp = 0.01f; riseAmp = 0.01f; phaseOffsetBack = 0.50f;
                    }
                    else
                    {
                        frontDeg = 27f; backDeg = 24f; liftH = 0.092f; kneeTuck = 0.14f;
                        armWalkAmp = 24f; dipAmp = 0.064f; riseAmp = 0.044f; phaseOffsetBack = 0.50f;
                    }
                    break;
                default:
                    // 近战群 / 中距长柄 / 毒瘴蟾妖
                    frontDeg = 26f; backDeg = 24f; liftH = 0.080f; kneeTuck = 0.11f;
                    armWalkAmp = 22f; dipAmp = 0.036f; riseAmp = 0.044f; phaseOffsetBack = 0.50f;
                    break;
            }

            EvalLeftWalkLeg(cyc, frontDeg, backDeg, liftH, kneeTuck,
                out float lfRotRaw, out float lfLiftRaw, out float lfSyRaw, out float lfShiftRaw);
            EvalLeftWalkLeg(cyc + phaseOffsetBack, frontDeg, backDeg, liftH, kneeTuck,
                out float lbRotRaw, out float lbLiftRaw, out float lbSyRaw, out float lbShiftRaw);

            float lfRot = lfRotRaw * _walkBlend;
            float lbRot = lbRotRaw * _walkBlend;
            float lfLift = lfLiftRaw * _walkBlend;
            float lbLift = lbLiftRaw * _walkBlend;
            float lfSy = Mathf.Lerp(1f, lfSyRaw, _walkBlend);
            float lbSy = Mathf.Lerp(1f, lbSyRaw, _walkBlend);
            float lfShiftX = lfShiftRaw * _walkBlend;
            float lbShiftX = lbShiftRaw * _walkBlend;

            // 法系/御剑悬浮首领（白骨毒巫王 / 玄冰剑傀主）：幽灵凌空浮游 + 衣摆/双腿柔和后飘，绝不机械迈步！
            if (IsHoverBoss)
            {
                float hoverWave = Mathf.Sin(_idleTime * 3.1f + _animSeed);
                rootY += 0.24f + hoverWave * 0.085f;
                float trail = 12f * _walkBlend + hoverWave * 5.5f;
                lfRot = trail + 4f;
                lbRot = trail + 11f;
                lfLift = 0f;
                lbLift = 0f;
                lfSy = 1f;
                lbSy = 1f;
                if (_shadow != null && !_bossIntroActive)
                {
                    float sh = 0.88f - hoverWave * 0.08f;
                    _shadow.localScale = new Vector3(2.45f * sh, 0.84f * sh, 1f);
                }
            }
            else if (Archetype == EnemyArchetype.BossBloodWolf && _walkBlend > 0.05f)
            {
                // 血影妖狼王疾奔腾跃感：每一步带弹性飞扑弧线！
                rootY += Mathf.Abs(Mathf.Sin(tau)) * 0.13f * _walkBlend;
            }

            // 骨盆上下律动（接触落脚期最低 contact dip，单腿过中期最高 passing rise；躯干与髋部同幅联动，严禁关节扯缝！）
            float bobWave = -Mathf.Cos(tau * 2f); // -1 at contact (0 / 0.5), +1 at passing (0.25 / 0.75)
            float pelvisY = IsHoverBoss ? 0f : (bobWave >= 0f ? bobWave * riseAmp : bobWave * dipAmp) * _walkBlend;

            // Boss 与重甲铁卫/石傀儡每一步落脚（bobWave < -0.55）附带真实重量微压扁！
            if ((IsBoss && !IsHoverBoss || Role == EnemyRole.Tank) && _walkBlend > 0.1f && bobWave < -0.45f)
            {
                float stomp = Mathf.Clamp01((-bobWave - 0.45f) / 0.55f) * _walkBlend;
                float stompAmp = IsBoss ? 0.072f : 0.028f;
                sx *= 1f + stomp * stompAmp;
                sy *= 1f - stomp * stompAmp;
            }

            float torsoY = breath * 0.018f + pelvisY;
            float torsoX = 0f;
            float forwardLean = Archetype == EnemyArchetype.BossBloodWolf ? 11.5f
                              : (IsHoverBoss ? 9.5f
                              : (Role == EnemyRole.Flanker ? 7.5f : (Role == EnemyRole.MeleeFront ? 6.0f : (IsBoss ? 6.2f : 3.8f))));
            float swayRot = Mathf.Sin(tau) * (IsHoverBoss ? 1.8f : (IsBoss ? 5.2f : 2.6f)) * _walkBlend;
            float torsoRot = forwardLean * _walkBlend + swayRot + breath * 1.3f;
            // 头部滞后二阶惯性跟动，视觉鲜活自然
            float headLag = Mathf.Sin(tau - 0.55f) * 3.0f * _walkBlend;
            float headRot = -torsoRot * 0.42f + headLag + Mathf.Sin(_idleTime * 3.6f + _animSeed - 0.55f) * 3.0f;

            // 双臂与腿严格反相自然摆动（前腿向前迈时，前臂自然向后摆保持人体力学平衡！）
            float armSwing = Mathf.Sin(tau) * armWalkAmp * _walkBlend;
            float afRot = armSwing + breath * 2.8f;
            float abRot = -armSwing * 0.92f - breath * 2.6f;
            Vector3 afOff = Vector3.zero;
            Vector3 abOff = Vector3.zero;
            float tailRot = Mathf.Sin(_idleTime * 4.8f + _animSeed) * 11f
                          + Mathf.Sin(tau - 0.85f) * ((Archetype == EnemyArchetype.Wolf || Archetype == EnemyArchetype.BossBloodWolf) ? 24f : 14f) * _walkBlend;

            // ---------- 2. Boss 差异化蓄力预警姿态（盾撞伏冲 / 浮空咏唱 / 双拳高举震颤！） ----------
            if (IsBoss && teleU > 0f)
            {
                float e = Mathf.SmoothStep(0f, 1f, teleU);
                if (_telegraphSkill == BossSkillKind.ShieldCharge || _telegraphSkill == BossSkillKind.BloodLeapClaw)
                {
                    // 盾撞 / 狼王扑杀：极致下蹲低伏蓄势，随时炮弹般暴射而出！
                    torsoY -= 0.11f * e;
                    torsoRot += 14f * e;
                    headRot -= 10f * e;
                    afRot = Mathf.Lerp(afRot, -48f, e);
                    abRot = Mathf.Lerp(abRot, 44f, e);
                    rootX += 0.24f * e;
                    lfRot = Mathf.Lerp(lfRot, 22f, e);
                    lbRot = Mathf.Lerp(lbRot, -24f, e);
                    lfSy = Mathf.Lerp(lfSy, 0.86f, e);
                    lbSy = Mathf.Lerp(lbSy, 0.86f, e);
                }
                else if (IsHoverBoss || _telegraphSkill == BossSkillKind.MeteorBarrage)
                {
                    // 毒巫王/剑傀主/魔尊陨火：凌空抬升张开双臂召唤天地法阵！
                    rootY += 0.22f * e;
                    torsoRot -= 9f * e;
                    headRot += 12f * e;
                    afRot = Mathf.Lerp(afRot, -66f, e);
                    abRot = Mathf.Lerp(abRot, 66f, e);
                    afOff += new Vector3(0.06f * e, 0.12f * e, 0f);
                    abOff += new Vector3(-0.06f * e, 0.12f * e, 0f);
                }
                else
                {
                    // 炎魔牛王 / 焚天魔斩：扎稳马步深蹲 + 双拳高举震颤！
                    torsoY -= 0.08f * e;
                    torsoRot -= 11f * e;
                    headRot += 13f * e;
                    afRot = Mathf.Lerp(afRot, -74f, e);
                    abRot = Mathf.Lerp(abRot, 70f, e);
                    afOff += new Vector3(0.05f * e, 0.11f * e, 0f);
                    abOff += new Vector3(-0.05f * e, 0.11f * e, 0f);
                    lfRot = Mathf.Lerp(lfRot, -16f, e);
                    lbRot = Mathf.Lerp(lbRot, 18f, e);
                    lfSy = Mathf.Lerp(lfSy, 0.92f, e);
                    lbSy = Mathf.Lerp(lbSy, 0.92f, e);
                }
            }

            // ---------- 3. 四拍扎地重量感攻击（蓄力 [0..1] → 爆发挥击 [1..1.55] → 打击滞留 [1.55..1.85] → 收招回位 [1.85..3]） ----------
            // 严禁过度偏移 torsoX 把躯干与双腿扯断：整体突进走 rootX/rootY，双腿扎稳弓步支撑，躯干围绕骨盆自然前倾发力！
            if (atkPhase > 0f)
            {
                float wind = 0f;
                float strike = 0f;
                if (atkPhase <= 1f)
                {
                    wind = EaseOutCubic(atkPhase);
                }
                else if (atkPhase <= 1.55f)
                {
                    float u = (atkPhase - 1f) / 0.55f;
                    float swing = EaseOutQuint(u);
                    wind = 1f - swing;
                    strike = swing;
                }
                else if (atkPhase <= 1.85f)
                {
                    // 短暂命中滞留（含轻微武器震颤，让玩家清晰读懂打击瞬间！）
                    float holdU = (atkPhase - 1.55f) / 0.30f;
                    strike = 1f - holdU * 0.08f;
                }
                else
                {
                    float rec = (atkPhase - 1.85f) / 1.15f;
                    strike = 0.92f * (1f - Mathf.SmoothStep(0f, 1f, rec));
                }

                // 攻击期间双腿立即切入弓步扎根态（压掉残余走路抬脚，避免边攻击边抬腿漂浮）
                lfLift *= (1f - Mathf.Max(wind, strike));
                lbLift *= (1f - Mathf.Max(wind, strike));

                if (Archetype == EnemyArchetype.Goblin || Archetype == EnemyArchetype.FlameBrute || Archetype == EnemyArchetype.StoneGolem)
                {
                    // 朽木矿工 / 赤焰力士 / 青石傀儡：沉身收步高举重锤/巨拳 → 弓步狠砸 + 顺势微压！
                    torsoRot += -15f * wind + 17f * strike;
                    torsoX += 0.025f * wind - 0.03f * strike;
                    torsoY += 0.02f * wind - 0.04f * strike;
                    afRot = Mathf.Lerp(afRot, -74f * wind + 58f * strike, Mathf.Clamp01(wind + strike));
                    abRot = Mathf.Lerp(abRot, 28f * wind - 34f * strike, Mathf.Clamp01(wind + strike));
                    headRot += -10f * wind + 13f * strike;
                    rootX += 0.08f * wind - 0.26f * strike;
                    lfRot = Mathf.Lerp(lfRot, 10f * wind - 22f * strike, Mathf.Clamp01(wind + strike));
                    lbRot = Mathf.Lerp(lbRot, -10f * wind + 24f * strike, Mathf.Clamp01(wind + strike));
                    sy *= 1f - 0.05f * wind - 0.04f * strike;
                    sx *= 1f + 0.04f * strike;
                }
                else if (Archetype == EnemyArchetype.Wolf || Archetype == EnemyArchetype.ShadowAssassin || Archetype == EnemyArchetype.BossBloodWolf)
                {
                    // 狂啸影狼 / 鬼面夜叉 / 血影狼王：低伏后坐蓄势 → 暴起腾空扑杀 + 甩尾！
                    float leapArc = Mathf.Sin(Mathf.Clamp01(strike) * Mathf.PI);
                    torsoY += -0.05f * wind + 0.04f * leapArc;
                    torsoRot += -12f * wind + 15f * strike;
                    headRot += -14f * wind + 18f * strike;
                    afRot = -56f * wind + 64f * strike;
                    abRot = 30f * wind - 38f * strike;
                    tailRot += -26f * wind + 36f * strike;
                    rootX += 0.14f * wind - 0.44f * strike;
                    rootY += leapArc * 0.22f;
                    lfRot = 18f * wind - 34f * strike;
                    lbRot = -16f * wind + 36f * strike;
                    sx *= 1f - 0.06f * wind + 0.08f * leapArc;
                    sy *= 1f - 0.08f * wind - 0.04f * leapArc;
                }
                else if (Archetype == EnemyArchetype.Archer || Archetype == EnemyArchetype.CrossbowGuard)
                {
                    // 沼泽骨弓 / 机关连弩手：稳踏马步拉弓/端弩瞄准 → 击发脆弹后坐！
                    torsoRot += -8f * wind + 4.5f * strike;
                    headRot += 5f * wind - 3.5f * strike;
                    afRot = -16f * wind + 7f * strike;
                    afOff += new Vector3(-0.035f * wind, 0.045f * wind, 0f);
                    abRot = -24f * wind + 16f * strike;
                    abOff += new Vector3(0.13f * wind - 0.025f * strike, 0.035f * wind, 0f);
                    rootX += 0.04f * wind + 0.05f * strike;
                    lfRot = Mathf.Lerp(lfRot, -16f, Mathf.Clamp01(wind + strike));
                    lbRot = Mathf.Lerp(lbRot, 16f, Mathf.Clamp01(wind + strike));
                }
                else if (Archetype == EnemyArchetype.TalismanMage || Archetype == EnemyArchetype.SoulShaman || Archetype == EnemyArchetype.BossBoneShaman || Archetype == EnemyArchetype.BossFrostPuppet)
                {
                    // 法系/辅助/御剑远程：高举法杖/符纸/剑诀聚气 → 向前挥袖弹射符球/毒雾/飞剑！
                    torsoRot += -10f * wind + 8f * strike;
                    torsoY += 0.03f * wind - 0.02f * strike;
                    headRot += 6f * wind - 5f * strike;
                    afRot = -34f * wind + 26f * strike;
                    afOff += new Vector3(0.04f * wind - 0.08f * strike, 0.06f * wind, 0f);
                    abRot = 24f * wind - 18f * strike;
                    rootX += 0.05f * wind - 0.06f * strike;
                    lfRot = Mathf.Lerp(lfRot, -12f, Mathf.Clamp01(wind + strike));
                    lbRot = Mathf.Lerp(lbRot, 14f, Mathf.Clamp01(wind + strike));
                }
                else if (Archetype == EnemyArchetype.VenomToad)
                {
                    // 毒瘴蟾妖：鼓囊蓄毒仰头 → 猛然前甩喷吐毒弹！
                    torsoRot += -14f * wind + 16f * strike;
                    headRot += -18f * wind + 22f * strike;
                    afRot = -26f * wind + 22f * strike;
                    sx *= 1f + 0.10f * wind - 0.05f * strike;
                    sy *= 1f - 0.06f * wind + 0.06f * strike;
                    rootX += 0.06f * wind - 0.14f * strike;
                }
                else if (Archetype == EnemyArchetype.Knight || Archetype == EnemyArchetype.BoneSpearman)
                {
                    // 掘墓铁卫 / 骨枪长矛卫：沉身拉枪 → 弓步突刺重戟/骨枪！
                    torsoRot += -13f * wind + 14f * strike;
                    torsoX += 0.025f * wind - 0.03f * strike;
                    torsoY += -0.025f * wind - 0.035f * strike;
                    afRot = -50f * wind + 40f * strike;
                    afOff += new Vector3(0.11f * wind - 0.24f * strike, 0.08f * wind - 0.03f * strike, 0f);
                    abRot = -26f * wind + 24f * strike;
                    rootX += 0.09f * wind - 0.34f * strike;
                    lfRot = Mathf.Lerp(lfRot, 12f * wind - 24f * strike, Mathf.Clamp01(wind + strike));
                    lbRot = Mathf.Lerp(lbRot, -8f * wind + 26f * strike, Mathf.Clamp01(wind + strike));
                }
                else // BossTreant / BossIronGolem / BossInfernoLord（重装近战首领）
                {
                    if (_atkIsBossSlam)
                    {
                        // 炎魔陨石重砸：高高跃起蓄力 → 双巨拳从天而降暴砸大地 + 重度压缩弹跳！
                        float hop = Mathf.Sin(Mathf.Clamp01(wind) * Mathf.PI * 0.5f) * 0.14f * (1f - strike);
                        torsoRot += -15f * wind + 20f * strike;
                        torsoY += 0.06f * wind - 0.08f * strike;
                        headRot += 14f * wind - 18f * strike;
                        afRot = -82f * wind + 60f * strike;
                        abRot = 78f * wind - 54f * strike;
                        rootX += -0.42f * strike;
                        rootY += hop;
                        lfRot = -18f * strike;
                        lbRot = 20f * strike;
                        sx *= 1f + 0.09f * strike;
                        sy *= 1f + 0.05f * wind - 0.09f * strike;
                    }
                    else
                    {
                        // 炎魔霸道重爪：后坐沉肩蓄焰 → 弓步踏前重爪横扫砸击！
                        torsoRot += -14f * wind + 18f * strike;
                        torsoY += -0.02f * wind - 0.04f * strike;
                        headRot += -9f * wind + 13f * strike;
                        afRot = -72f * wind + 58f * strike;
                        abRot = 28f * wind - 28f * strike;
                        rootX += 0.10f * wind - 0.40f * strike;
                        lfRot = 12f * wind - 22f * strike;
                        lbRot = -10f * wind + 24f * strike;
                        sx *= 1f + 0.05f * strike;
                        sy *= 1f - 0.05f * strike;
                    }
                }
            }

            // ---------- 4. 应用变换到全部解剖骨骼（髋部严格跟随骨盆，0 像素脱节缝隙！） ----------
            if (_torso != null)
            {
                _torso.localPosition = _torsoRest + new Vector3(torsoX, torsoY, 0f);
                _torso.localRotation = Quaternion.Euler(0f, 0f, torsoRot);
            }
            if (_head != null)
            {
                _head.localPosition = _headRelRest;
                _head.localRotation = Quaternion.Euler(0f, 0f, headRot);
            }
            if (_armFront != null)
            {
                _armFront.localPosition = _armFrontRelRest + afOff;
                _armFront.localRotation = Quaternion.Euler(0f, 0f, afRot);
            }
            if (_armBack != null)
            {
                _armBack.localPosition = _armBackRelRest + abOff;
                _armBack.localRotation = Quaternion.Euler(0f, 0f, abRot);
            }
            if (_tail != null)
            {
                _tail.localPosition = _tailRelRest;
                _tail.localRotation = Quaternion.Euler(0f, 0f, tailRot);
            }
            // 双腿髋点严格与骨盆垂直同步（摆动腿叠加膝抬离地，支撑腿压实地面且不扯开髋缝！）
            float hipCoupledY = torsoY * 0.65f;
            if (_legFront != null)
            {
                _legFront.localPosition = _legFrontRest + new Vector3(lfShiftX + torsoX * 0.4f, hipCoupledY + lfLift, 0f);
                _legFront.localRotation = Quaternion.Euler(0f, 0f, lfRot);
                _legFront.localScale = new Vector3(1f, lfSy, 1f);
            }
            if (_legBack != null)
            {
                _legBack.localPosition = _legBackRest + new Vector3(lbShiftX + torsoX * 0.4f, hipCoupledY + lbLift, 0f);
                _legBack.localRotation = Quaternion.Euler(0f, 0f, lbRot);
                _legBack.localScale = new Vector3(1f, lbSy, 1f);
            }
        }

        void ApplyFallbackPose(float atkPhase, ref float rootX, ref float rootY, ref float rootRot)
        {
            float bob = Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.12f * _walkBlend + Mathf.Sin(_idleTime * 4f + _animSeed) * 0.03f;
            float tilt = Mathf.Sin(_walkPhase) * 6f * _walkBlend;
            if (atkPhase > 0f && atkPhase <= 1f)
            {
                rootX += 0.10f * atkPhase;
                tilt -= 10f * atkPhase;
            }
            else if (atkPhase > 1f)
            {
                float s = Mathf.Sin(Mathf.Clamp01((atkPhase - 1f) / 2f) * Mathf.PI);
                rootX -= 0.36f * s;
                tilt += 14f * s;
            }
            rootY += bob;
            rootRot += tilt;
        }

        static float EaseOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        static float EaseOutQuint(float t)
        {
            t = Mathf.Clamp01(t);
            float inv = 1f - t;
            return 1f - inv * inv * inv * inv * inv;
        }
    }
}
